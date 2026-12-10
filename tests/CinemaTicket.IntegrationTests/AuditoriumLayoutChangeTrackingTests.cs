using System.Text.RegularExpressions;
using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.ValueObjects;
using Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class AuditoriumLayoutChangeTrackingTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task Retained_seats_can_exchange_complete_number_and_position_attributes()
    {
        var firstId = SeatId.New();
        var secondId = SeatId.New();
        var graph = await CreatePersistedGraphAsync(
        [
            new(firstId, SeatNumber.Create("S1"), 1, 1, SeatType.Standard),
            new(secondId, SeatNumber.Create("S2"), 1, 2, SeatType.VIP)
        ]);
        var capture = new SqlCaptureInterceptor();
        Seat first;
        Seat second;
        int previousVersion;
        int previousEvents;

        await using (var dbContext = fixture.CreateContext(capture))
        {
            var auditorium = await LoadAsync(dbContext, graph.AuditoriumId);
            first = auditorium.Seats.Single(seat => seat.Id == firstId);
            second = auditorium.Seats.Single(seat => seat.Id == secondId);
            previousVersion = auditorium.LayoutVersion;
            previousEvents = auditorium.PendingEvents.Count;
            Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(
            [
                new(first.Id, second.Number, second.Row, second.Position, first.Type, first.Enabled),
                new(second.Id, first.Number, first.Row, first.Position, second.Type, second.Enabled)
            ], DateTimeOffset.UtcNow));

            Assert.Same(first, auditorium.Seats.Single(seat => seat.Id == firstId));
            Assert.Same(second, auditorium.Seats.Single(seat => seat.Id == secondId));
            Assert.Equal(previousVersion + 1, auditorium.LayoutVersion);
            Assert.Equal(previousEvents + 1, auditorium.PendingEvents.Count);
            Assert.Single(auditorium.PendingEvents.Skip(previousEvents), item => item is AuditoriumLayoutChanged);
            Assert.Equal(2, auditorium.PhysicalCapacity);
            Assert.Equal(2, auditorium.EnabledCapacity);

            dbContext.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Modified, dbContext.Entry(first).State);
            Assert.Equal(EntityState.Modified, dbContext.Entry(second).State);
            capture.Clear();
            await dbContext.SaveChangesAsync();
            AssertSeatSql(capture.Commands, updateIds: [firstId.Value, secondId.Value]);
        }

        await using var verify = fixture.CreateContext();
        var loaded = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(2, loaded.PhysicalCapacity);
        Assert.Equal(2, loaded.EnabledCapacity);
        Assert.Equal(previousVersion + 1, loaded.LayoutVersion);
        var firstLoaded = Assert.Single(loaded.Seats, seat => seat.Id == firstId);
        var secondLoaded = Assert.Single(loaded.Seats, seat => seat.Id == secondId);
        Assert.Equal("S2", firstLoaded.Number.Value);
        Assert.Equal((1, 2), (firstLoaded.Row, firstLoaded.Position));
        Assert.Equal("S1", secondLoaded.Number.Value);
        Assert.Equal((1, 1), (secondLoaded.Row, secondLoaded.Position));
    }

    [Fact]
    public async Task Modifying_one_seat_updates_only_its_row_and_preserves_its_instance()
    {
        var graph = await CreatePersistedGraphAsync();
        var capture = new SqlCaptureInterceptor();
        Seat modified;
        Seat unchanged;
        await using (var dbContext = fixture.CreateContext(capture))
        {
            var auditorium = await LoadAsync(dbContext, graph.AuditoriumId);
            modified = auditorium.Seats.Single(seat => seat.Id == graph.Initial[0].Id);
            unchanged = auditorium.Seats.Single(seat => seat.Id == graph.Initial[2].Id);
            var proposed = CurrentLayout(auditorium)
                .Select(specification => specification.Id == modified.Id
                    ? specification with { Number = SeatNumber.Create("A1-NEW"), Type = SeatType.VIP, Enabled = false }
                    : specification)
                .ToArray();

            Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(proposed, DateTimeOffset.UtcNow));
            Assert.Same(modified, auditorium.Seats.Single(seat => seat.Id == modified.Id));

            dbContext.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Modified, dbContext.Entry(modified).State);
            Assert.Equal(EntityState.Unchanged, dbContext.Entry(unchanged).State);
            Assert.Equal(EntityState.Modified, dbContext.Entry(auditorium).State);
            capture.Clear();
            await dbContext.SaveChangesAsync();

            AssertSeatSql(capture.Commands, updateIds: [modified.Id.Value]);
        }

        await using var verify = fixture.CreateContext();
        var persisted = await LoadAsync(verify, graph.AuditoriumId);
        var changed = Assert.Single(persisted.Seats, seat => seat.Id == modified.Id);
        Assert.Equal("A1-NEW", changed.Number.Value);
        Assert.Equal(SeatType.VIP, changed.Type);
        Assert.False(changed.Enabled);
        Assert.Equal(graph.Initial.Length, persisted.PhysicalCapacity);
        Assert.Equal(2, persisted.EnabledCapacity);
        Assert.Equal(2, persisted.LayoutVersion);
        Assert.Contains(persisted.Seats, seat => seat.Id == unchanged.Id);
    }

    [Fact]
    public async Task Adding_a_seat_tracks_only_the_new_entity_as_added()
    {
        var graph = await CreatePersistedGraphAsync();
        var capture = new SqlCaptureInterceptor();
        var addedSpecification = new SeatSpecification(SeatId.New(), SeatNumber.Create("E1"), 1, 5, SeatType.Accessible);

        await using (var dbContext = fixture.CreateContext(capture))
        {
            var auditorium = await LoadAsync(dbContext, graph.AuditoriumId);
            var existing = auditorium.Seats.ToDictionary(seat => seat.Id);
            Assert.Equal(AuditoriumOutcome.Changed,
                auditorium.ConfigureLayout(CurrentLayout(auditorium).Append(addedSpecification), DateTimeOffset.UtcNow));
            dbContext.ChangeTracker.DetectChanges();

            Assert.Equal(EntityState.Added, dbContext.ChangeTracker.Entries<Seat>().Single(entry => entry.Entity.Id == addedSpecification.Id).State);
            Assert.All(existing.Values, seat => Assert.Equal(EntityState.Unchanged, dbContext.Entry(seat).State));
            capture.Clear();
            await dbContext.SaveChangesAsync();
            AssertSeatSql(capture.Commands, insertIds: [addedSpecification.Id.Value]);
        }

        await using var verify = fixture.CreateContext();
        var persisted = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(graph.Initial.Length + 1, persisted.PhysicalCapacity);
        Assert.Equal(4, persisted.EnabledCapacity);
        Assert.Equal(2, persisted.LayoutVersion);
        Assert.Contains(persisted.Seats, seat => seat.Id == addedSpecification.Id && seat.Number == addedSpecification.Number);
    }

    [Fact]
    public async Task Removing_a_seat_tracks_only_that_entity_as_deleted()
    {
        var graph = await CreatePersistedGraphAsync();
        var capture = new SqlCaptureInterceptor();
        var removedId = graph.Initial[3].Id;

        await using (var dbContext = fixture.CreateContext(capture))
        {
            var auditorium = await LoadAsync(dbContext, graph.AuditoriumId);
            var removed = auditorium.Seats.Single(seat => seat.Id == removedId);
            var retained = auditorium.Seats.Where(seat => seat.Id != removedId).ToArray();
            var proposed = CurrentLayout(auditorium).Where(specification => specification.Id != removedId).ToArray();

            Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(proposed, DateTimeOffset.UtcNow));
            dbContext.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Deleted, dbContext.Entry(removed).State);
            Assert.All(retained, seat => Assert.Equal(EntityState.Unchanged, dbContext.Entry(seat).State));
            capture.Clear();
            await dbContext.SaveChangesAsync();
            AssertSeatSql(capture.Commands, deleteIds: [removedId.Value]);
        }

        await using var verify = fixture.CreateContext();
        var persisted = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(graph.Initial.Length - 1, persisted.PhysicalCapacity);
        Assert.Equal(2, persisted.EnabledCapacity);
        Assert.Equal(2, persisted.LayoutVersion);
        Assert.DoesNotContain(persisted.Seats, seat => seat.Id == removedId);
    }

    [Fact]
    public async Task Combined_layout_change_tracks_only_added_modified_deleted_and_unchanged_seats()
    {
        var graph = await CreatePersistedGraphAsync();
        var capture = new SqlCaptureInterceptor();
        var changedId = graph.Initial[0].Id;
        var removedId = graph.Initial[3].Id;
        var added = new SeatSpecification(SeatId.New(), SeatNumber.Create("E2"), 1, 5, SeatType.VIP, Enabled: false);

        await using (var dbContext = fixture.CreateContext(capture))
        {
            var auditorium = await LoadAsync(dbContext, graph.AuditoriumId);
            var changed = auditorium.Seats.Single(seat => seat.Id == changedId);
            var removed = auditorium.Seats.Single(seat => seat.Id == removedId);
            var unchanged = auditorium.Seats.Single(seat => seat.Id == graph.Initial[2].Id);
            var proposed = CurrentLayout(auditorium)
                .Where(specification => specification.Id != removedId)
                .Select(specification => specification.Id == changedId
                    ? specification with { Number = SeatNumber.Create("A1-MIX"), Type = SeatType.VIP }
                    : specification)
                .Append(added)
                .ToArray();

            Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(proposed, DateTimeOffset.UtcNow));
            Assert.Same(changed, auditorium.Seats.Single(seat => seat.Id == changedId));
            dbContext.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Modified, dbContext.Entry(changed).State);
            Assert.Equal(EntityState.Deleted, dbContext.Entry(removed).State);
            Assert.Equal(EntityState.Added, dbContext.ChangeTracker.Entries<Seat>().Single(entry => entry.Entity.Id == added.Id).State);
            Assert.Equal(EntityState.Unchanged, dbContext.Entry(unchanged).State);
            capture.Clear();
            await dbContext.SaveChangesAsync();

            AssertSeatSql(capture.Commands,
                insertIds: [added.Id.Value],
                updateIds: [changedId.Value],
                deleteIds: [removedId.Value],
                untouchedIds: [graph.Initial[1].Id.Value, graph.Initial[2].Id.Value]);
        }

        await using var verify = fixture.CreateContext();
        var persisted = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(graph.Initial.Length, persisted.PhysicalCapacity);
        Assert.Equal(2, persisted.EnabledCapacity);
        Assert.Equal(2, persisted.LayoutVersion);
        Assert.Contains(persisted.Seats, seat => seat.Id == changedId && seat.Number.Value == "A1-MIX");
        Assert.Contains(persisted.Seats, seat => seat.Id == added.Id && !seat.Enabled);
        Assert.DoesNotContain(persisted.Seats, seat => seat.Id == removedId);
        Assert.Contains(persisted.Seats, seat => seat.Id == graph.Initial[2].Id);
    }

    [Fact]
    public async Task Identical_layout_after_materialization_is_a_no_op_with_no_sql_or_entity_changes()
    {
        var graph = await CreatePersistedGraphAsync();
        var capture = new SqlCaptureInterceptor();

        await using (var dbContext = fixture.CreateContext(capture))
        {
            var auditorium = await dbContext.Auditoriums
                .Include(value => value.Seats.OrderByDescending(seat => seat.Position))
                .SingleAsync(value => value.Id == graph.AuditoriumId);
            Assert.Equal(4, auditorium.Seats.First().Position);
            var refs = auditorium.Seats.ToDictionary(seat => seat.Id);
            var events = auditorium.PendingEvents.ToArray();

            Assert.Equal(AuditoriumOutcome.Unchanged,
                auditorium.ConfigureLayout(graph.Initial.Reverse(), DateTimeOffset.UtcNow));
            Assert.Equal(1, auditorium.LayoutVersion);
            Assert.Equal(events, auditorium.PendingEvents);
            Assert.All(auditorium.Seats, seat => Assert.Same(refs[seat.Id], seat));

            dbContext.ChangeTracker.DetectChanges();
            Assert.All(dbContext.ChangeTracker.Entries(), entry => Assert.Equal(EntityState.Unchanged, entry.State));
            capture.Clear();
            await dbContext.SaveChangesAsync();
            Assert.Empty(capture.Commands);
        }

        await using var verify = fixture.CreateContext();
        var persisted = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(1, persisted.LayoutVersion);
        Assert.Equal(graph.Initial.Length, persisted.PhysicalCapacity);
        Assert.Equal(graph.Initial.Select(specification => specification.Id).ToHashSet(),
            persisted.Seats.Select(seat => seat.Id).ToHashSet());
    }

    [Fact]
    public async Task Rejected_identity_replacement_leaves_tracked_and_persisted_layout_unchanged()
    {
        var graph = await CreatePersistedGraphAsync();
        var capture = new SqlCaptureInterceptor();
        var replaced = graph.Initial[0];
        var replacement = replaced with { Id = SeatId.New() };

        await using (var dbContext = fixture.CreateContext(capture))
        {
            var auditorium = await LoadAsync(dbContext, graph.AuditoriumId);
            var refs = auditorium.Seats.ToDictionary(seat => seat.Id);
            var events = auditorium.PendingEvents.ToArray();
            var capacity = auditorium.PhysicalCapacity;
            var enabled = auditorium.EnabledCapacity;

            Assert.Equal(AuditoriumOutcome.SeatIdentityReplacement,
                auditorium.ConfigureLayout([replacement], DateTimeOffset.UtcNow));
            Assert.Equal(1, auditorium.LayoutVersion);
            Assert.Equal(capacity, auditorium.PhysicalCapacity);
            Assert.Equal(enabled, auditorium.EnabledCapacity);
            Assert.Equal(events, auditorium.PendingEvents);
            Assert.All(auditorium.Seats, seat => Assert.Same(refs[seat.Id], seat));

            dbContext.ChangeTracker.DetectChanges();
            Assert.All(dbContext.ChangeTracker.Entries(), entry => Assert.Equal(EntityState.Unchanged, entry.State));
            capture.Clear();
            await dbContext.SaveChangesAsync();
            Assert.Empty(capture.Commands);
        }

        await using var verify = fixture.CreateContext();
        var persisted = await LoadAsync(verify, graph.AuditoriumId);
        Assert.Equal(1, persisted.LayoutVersion);
        Assert.Equal(graph.Initial.Length, persisted.PhysicalCapacity);
        Assert.Equal(graph.Initial.Select(specification => specification.Id).ToHashSet(),
            persisted.Seats.Select(seat => seat.Id).ToHashSet());
    }

    private async Task<PersistedGraph> CreatePersistedGraphAsync(SeatSpecification[]? initial = null)
    {
        var cinema = Cinema.Create(
            CinemaId.New(),
            CinemaName.Create("Layout Change Cinema"),
            Address.Create("Iran", "Tehran", "Test Road"),
            DateTimeOffset.UtcNow);
        var auditorium = Auditorium.Create(
            AuditoriumId.New(), cinema.Id, AuditoriumName.Create("Layout Change Hall"), DateTimeOffset.UtcNow);
        initial ??= new[]
        {
            new SeatSpecification(SeatId.New(), SeatNumber.Create("A1"), 1, 1, SeatType.Standard),
            new SeatSpecification(SeatId.New(), SeatNumber.Create("A2"), 1, 2, SeatType.VIP),
            new SeatSpecification(SeatId.New(), SeatNumber.Create("A3"), 1, 3, SeatType.Accessible, Enabled: false),
            new SeatSpecification(SeatId.New(), SeatNumber.Create("A4"), 1, 4, SeatType.Standard)
        };
        Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout(initial, DateTimeOffset.UtcNow));

        await using var dbContext = fixture.CreateContext();
        dbContext.Cinemas.Add(cinema);
        dbContext.Auditoriums.Add(auditorium);
        await dbContext.SaveChangesAsync();
        return new PersistedGraph(auditorium.Id, initial);
    }

    private static Task<Auditorium> LoadAsync(CatalogDbContext dbContext, AuditoriumId id) =>
        dbContext.Auditoriums.Include(value => value.Seats).SingleAsync(value => value.Id == id);

    private static SeatSpecification[] CurrentLayout(Auditorium auditorium) => auditorium.Seats
        .Select(seat => new SeatSpecification(seat.Id, seat.Number, seat.Row, seat.Position, seat.Type, seat.Enabled))
        .ToArray();

    private static void AssertSeatSql(
        IReadOnlyList<CapturedCommand> captured,
        IReadOnlyCollection<Guid>? insertIds = null,
        IReadOnlyCollection<Guid>? updateIds = null,
        IReadOnlyCollection<Guid>? deleteIds = null,
        IReadOnlyCollection<Guid>? untouchedIds = null)
    {
        var commands = captured.Where(command => command.CommandText.Contains("catalog.seats", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.True(commands.Length > 0,
            $"No Seat table command was captured. Captured SQL:{Environment.NewLine}{string.Join(Environment.NewLine, captured.Select(command => command.CommandText))}");
        var sql = string.Join(Environment.NewLine, commands.Select(command => command.CommandText));

        AssertOperation(sql, "INSERT", insertIds);
        AssertOperation(sql, "UPDATE", updateIds);
        AssertOperation(sql, "DELETE", deleteIds);

        var persistedSeatIds = commands.SelectMany(command => command.GuidParameters).Distinct().ToHashSet();
        foreach (var id in insertIds ?? []) Assert.Contains(id, persistedSeatIds);
        foreach (var id in updateIds ?? []) Assert.Contains(id, persistedSeatIds);
        foreach (var id in deleteIds ?? []) Assert.Contains(id, persistedSeatIds);
        foreach (var id in untouchedIds ?? []) Assert.DoesNotContain(id, persistedSeatIds);
    }

    private static void AssertOperation(string sql, string operation, IReadOnlyCollection<Guid>? expectedIds)
    {
        var tableOperation = operation switch
        {
            "INSERT" => @"\bINSERT\s+INTO\s+catalog\.seats\b",
            "UPDATE" => @"\bUPDATE\s+catalog\.seats\b",
            "DELETE" => @"\bDELETE\s+FROM\s+catalog\.seats\b",
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        var actualCount = Regex.Matches(sql, tableOperation, RegexOptions.IgnoreCase).Count;
        var expectedCount = expectedIds?.Count ?? 0;
        Assert.True(actualCount == expectedCount,
            $"Expected {expectedCount} {operation} operation(s) on catalog.seats, found {actualCount}. Captured:{Environment.NewLine}{sql}");
    }

    private sealed record PersistedGraph(AuditoriumId AuditoriumId, SeatSpecification[] Initial);
}
