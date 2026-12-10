using System.Text.RegularExpressions;
using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class AuditoriumConcurrencyTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Concurrent_layout_changes_use_original_revision_and_stale_save_conflicts()
    {
        var graph = await CreateGraphAsync();
        var sql = new SqlCaptureInterceptor();
        await using var first = fixture.CreateContext(sql);
        await using var stale = fixture.CreateContext();
        var firstRoot = await LoadAsync(first, graph.AuditoriumId);
        var staleRoot = await LoadAsync(stale, graph.AuditoriumId);
        Assert.Equal(firstRoot.Revision, staleRoot.Revision);
        var originalRevision = firstRoot.Revision;

        Assert.Equal(AuditoriumOutcome.Changed, firstRoot.ConfigureLayout(
            Current(firstRoot).Select(seat => seat.Id == graph.Seats[0].Id
                ? seat with { Number = SeatNumber.Create("FIRST") } : seat), DateTimeOffset.UtcNow));
        Assert.Equal(AuditoriumOutcome.Changed, staleRoot.ConfigureLayout(
            Current(staleRoot).Select(seat => seat.Id == graph.Seats[1].Id
                ? seat with { Number = SeatNumber.Create("STALE") } : seat), DateTimeOffset.UtcNow));

        await first.SaveChangesAsync();
        var rootUpdate = Assert.Single(sql.Commands, command => command.CommandText.Contains("UPDATE catalog.auditoriums", StringComparison.OrdinalIgnoreCase));
        AssertRevisionPredicate(rootUpdate.CommandText);
        Assert.Contains("revision =", rootUpdate.CommandText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("@p", rootUpdate.CommandText);
        Assert.Equal(originalRevision, graph.InitialRevision);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());

        await using var verify = fixture.CreateContext();
        var current = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(originalRevision + 1, current.Revision);
        Assert.Equal(2, current.LayoutVersion);
        Assert.Contains(current.Seats, seat => seat.Id == graph.Seats[0].Id && seat.Number.Value == "FIRST");
        Assert.Contains(current.Seats, seat => seat.Id == graph.Seats[1].Id && seat.Number.Value == "A2");
    }

    [Fact]
    public async Task Activation_saved_first_makes_stale_layout_save_conflict()
    {
        var graph = await CreateGraphAsync();
        await using var layoutContext = fixture.CreateContext();
        await using var activationContext = fixture.CreateContext();
        var layout = await LoadAsync(layoutContext, graph.AuditoriumId);
        var activation = await LoadAsync(activationContext, graph.AuditoriumId);
        var noEnabledSeats = Current(layout).Select(seat => seat with { Enabled = false }).ToArray();
        Assert.Equal(AuditoriumOutcome.Changed, layout.ConfigureLayout(noEnabledSeats, DateTimeOffset.UtcNow));
        Assert.Equal(AuditoriumOutcome.Changed, activation.Activate());

        await activationContext.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => layoutContext.SaveChangesAsync());

        await using var verify = fixture.CreateContext();
        var current = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(AuditoriumStatus.Active, current.Status);
        Assert.All(current.Seats, seat => Assert.True(seat.Enabled));
        Assert.Equal(graph.InitialRevision + 1, current.Revision);
        Assert.Equal(graph.InitialLayoutVersion, current.LayoutVersion);
    }

    [Fact]
    public async Task Layout_saved_first_makes_stale_activation_save_conflict()
    {
        var graph = await CreateGraphAsync();
        await using var layoutContext = fixture.CreateContext();
        await using var activationContext = fixture.CreateContext();
        var layout = await LoadAsync(layoutContext, graph.AuditoriumId);
        var activation = await LoadAsync(activationContext, graph.AuditoriumId);
        Assert.Equal(AuditoriumOutcome.Changed, layout.ConfigureLayout(
            Current(layout).Select(seat => seat with { Enabled = false }), DateTimeOffset.UtcNow));
        Assert.Equal(AuditoriumOutcome.Changed, activation.Activate());

        await layoutContext.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => activationContext.SaveChangesAsync());

        await using var verify = fixture.CreateContext();
        var current = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(AuditoriumStatus.Inactive, current.Status);
        Assert.All(current.Seats, seat => Assert.False(seat.Enabled));
        Assert.Equal(graph.InitialRevision + 1, current.Revision);
        Assert.Equal(graph.InitialLayoutVersion + 1, current.LayoutVersion);
    }

    [Fact]
    public async Task Rename_and_layout_mutations_conflict_even_when_their_columns_are_disjoint()
    {
        var graph = await CreateGraphAsync();
        await using var renameContext = fixture.CreateContext();
        await using var layoutContext = fixture.CreateContext();
        var rename = await LoadAsync(renameContext, graph.AuditoriumId);
        var layout = await LoadAsync(layoutContext, graph.AuditoriumId);
        rename.Rename(AuditoriumName.Create("Renamed Hall"));
        Assert.Equal(AuditoriumOutcome.Changed, layout.ConfigureLayout(
            Current(layout).Select(seat => seat with { Type = SeatType.Accessible }), DateTimeOffset.UtcNow));

        await renameContext.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => layoutContext.SaveChangesAsync());

        await using var verify = fixture.CreateContext();
        var current = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal("Renamed Hall", current.Name.Value);
        Assert.All(current.Seats, seat => Assert.Equal(SeatType.Standard, seat.Type));
        Assert.Equal(graph.InitialRevision + 1, current.Revision);
        Assert.Equal(graph.InitialLayoutVersion, current.LayoutVersion);
    }

    [Fact]
    public async Task Losing_mixed_layout_rolls_back_all_seat_add_update_and_delete_changes()
    {
        var graph = await CreateGraphAsync();
        await using var winnerContext = fixture.CreateContext();
        await using var loserContext = fixture.CreateContext();
        var winner = await LoadAsync(winnerContext, graph.AuditoriumId);
        var loser = await LoadAsync(loserContext, graph.AuditoriumId);
        winner.Rename(AuditoriumName.Create("Winner"));

        var kept = graph.Seats[0];
        var changed = graph.Seats[1];
        var removed = graph.Seats[2];
        var added = new SeatSpecification(SeatId.New(), SeatNumber.Create("NEW"), 2, 1, SeatType.Accessible);
        var proposed = Current(loser)
            .Where(seat => seat.Id != removed.Id)
            .Select(seat => seat.Id == changed.Id ? seat with { Number = SeatNumber.Create("CHANGED") } : seat)
            .Append(added)
            .ToArray();
        Assert.Equal(AuditoriumOutcome.Changed, loser.ConfigureLayout(proposed, DateTimeOffset.UtcNow));
        loserContext.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Added, loserContext.ChangeTracker.Entries<Seat>().Single(entry => entry.Entity.Id == added.Id).State);
        Assert.Equal(EntityState.Modified, loserContext.ChangeTracker.Entries<Seat>().Single(entry => entry.Entity.Id == changed.Id).State);
        Assert.Equal(EntityState.Deleted, loserContext.ChangeTracker.Entries<Seat>().Single(entry => entry.Entity.Id == removed.Id).State);
        await winnerContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => loserContext.SaveChangesAsync());

        await using var verify = fixture.CreateContext();
        var current = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal("Winner", current.Name.Value);
        Assert.Equal(graph.InitialRevision + 1, current.Revision);
        Assert.Equal(graph.InitialLayoutVersion, current.LayoutVersion);
        Assert.Equal(3, current.PhysicalCapacity);
        Assert.Equal(3, current.EnabledCapacity);
        Assert.Contains(current.Seats, seat => seat.Id == kept.Id && seat.Number.Value == "A1");
        Assert.Contains(current.Seats, seat => seat.Id == changed.Id && seat.Number.Value == "A2");
        Assert.Contains(current.Seats, seat => seat.Id == removed.Id && seat.Number.Value == "A3");
        Assert.DoesNotContain(current.Seats, seat => seat.Id == added.Id);
    }

    [Fact]
    public async Task Independent_auditoriums_can_be_mutated_without_conflicting()
    {
        var firstGraph = await CreateGraphAsync();
        var secondGraph = await CreateGraphAsync();
        await using var firstContext = fixture.CreateContext();
        await using var secondContext = fixture.CreateContext();
        var first = await LoadAsync(firstContext, firstGraph.AuditoriumId);
        var second = await LoadAsync(secondContext, secondGraph.AuditoriumId);
        first.Rename(AuditoriumName.Create("First Updated"));
        second.Rename(AuditoriumName.Create("Second Updated"));

        await firstContext.SaveChangesAsync();
        await secondContext.SaveChangesAsync();

        await using var verify = fixture.CreateContext();
        Assert.Equal("First Updated", (await LoadAsync(verify, firstGraph.AuditoriumId)).Name.Value);
        Assert.Equal("Second Updated", (await LoadAsync(verify, secondGraph.AuditoriumId)).Name.Value);
    }

    [Fact]
    public async Task No_op_layout_does_not_generate_sql_or_check_revision_on_save()
    {
        var graph = await CreateGraphAsync();
        var capture = new SqlCaptureInterceptor();
        await using var context = fixture.CreateContext(capture);
        var auditorium = await LoadAsync(context, graph.AuditoriumId);
        Assert.Equal(AuditoriumOutcome.Unchanged, auditorium.ConfigureLayout(Current(auditorium), DateTimeOffset.UtcNow));
        capture.Clear();
        await context.SaveChangesAsync();
        Assert.Empty(capture.Commands);
    }

    [Fact]
    public async Task Layout_only_child_changes_generate_root_revision_update_with_original_revision_predicate()
    {
        var graph = await CreateGraphAsync();
        var capture = new SqlCaptureInterceptor();
        await using var context = fixture.CreateContext(capture);
        var auditorium = await LoadAsync(context, graph.AuditoriumId);
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(
            Current(auditorium).Select(seat => seat with { Number = SeatNumber.Create("SQL-" + seat.Number.Value) }),
            DateTimeOffset.UtcNow));
        capture.Clear();
        await context.SaveChangesAsync();

        var rootUpdate = Assert.Single(capture.Commands, command => command.CommandText.Contains("UPDATE catalog.auditoriums", StringComparison.OrdinalIgnoreCase));
        AssertRevisionPredicate(rootUpdate.CommandText);
        Assert.Contains("revision =", rootUpdate.CommandText, StringComparison.OrdinalIgnoreCase);
        var seatUpdates = string.Join(Environment.NewLine, capture.Commands.Select(command => command.CommandText));
        Assert.Equal(3, Regex.Matches(seatUpdates, @"UPDATE\s+catalog\.seats", RegexOptions.IgnoreCase).Count);
    }

    private async Task<Graph> CreateGraphAsync()
    {
        var cinema = Cinema.Create(CinemaId.New(), CinemaName.Create("Concurrency Cinema"),
            Address.Create("Iran", "Tehran", "Test Road"), DateTimeOffset.UtcNow);
        var auditorium = Auditorium.Create(AuditoriumId.New(), cinema.Id, AuditoriumName.Create("Concurrency Hall"), DateTimeOffset.UtcNow);
        var seats = new[]
        {
            new SeatSpecification(SeatId.New(), SeatNumber.Create("A1"), 1, 1, SeatType.Standard),
            new SeatSpecification(SeatId.New(), SeatNumber.Create("A2"), 1, 2, SeatType.Standard),
            new SeatSpecification(SeatId.New(), SeatNumber.Create("A3"), 1, 3, SeatType.Standard)
        };
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(seats, DateTimeOffset.UtcNow));
        var revision = auditorium.Revision;
        var layoutVersion = auditorium.LayoutVersion;
        await using var context = fixture.CreateContext();
        context.Cinemas.Add(cinema);
        context.Auditoriums.Add(auditorium);
        await context.SaveChangesAsync();
        return new Graph(auditorium.Id, seats, revision, layoutVersion);
    }

    private static Task<Auditorium> LoadAsync(CatalogDbContext context, AuditoriumId id) =>
        context.Auditoriums.Include(auditorium => auditorium.Seats).SingleAsync(auditorium => auditorium.Id == id);

    private static SeatSpecification[] Current(Auditorium auditorium) => auditorium.Seats
        .Select(seat => new SeatSpecification(seat.Id, seat.Number, seat.Row, seat.Position, seat.Type, seat.Enabled))
        .ToArray();

    private static void AssertRevisionPredicate(string sql)
    {
        Assert.Matches(new Regex(@"UPDATE\s+catalog\.auditoriums\s+SET\s+[^;]*\brevision\s*=\s*@p\d+", RegexOptions.IgnoreCase), sql);
        Assert.Matches(new Regex(@"WHERE\s+id\s*=\s*@p\d+\s+AND\s+revision\s*=\s*@p\d+", RegexOptions.IgnoreCase), sql);
    }

    private sealed record Graph(AuditoriumId AuditoriumId, SeatSpecification[] Seats, long InitialRevision, int InitialLayoutVersion);
}
