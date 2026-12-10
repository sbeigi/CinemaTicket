using System.Net;
using System.Net.Http.Json;
using Catalog.Domain.Auditoriums;
using Catalog.Domain.Cinemas;
using Catalog.Domain.Identifiers;
using Catalog.Domain.Movies;
using Catalog.Domain.ValueObjects;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Scheduling.Application;
using Scheduling.Infrastructure;
using Xunit;

namespace CinemaTicket.IntegrationTests;

public sealed class SchedulingValidationTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    public SchedulingValidationTests(ApiFactory factory) => _client = factory.CreateClient();
    [Fact]
    public async Task Invalid_command_is_rejected_by_pipeline_without_database_access()
    {
        using var response = await _client.PostAsJsonAsync("/api/v1/scheduling/screenings", new CreateScreeningCommand(Guid.Empty, Guid.Empty, Guid.Empty, default));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Scheduling.CinemaId.Required", body);
        Assert.Contains("Scheduling.StartTime.Invalid", body);
    }
}

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class SchedulingDatabaseTests(CatalogPostgresFixture fixture)
{
    private SchedulingDbContext CreateSchedulingContext() => new(new DbContextOptionsBuilder<SchedulingDbContext>()
        .UseNpgsql(fixture.ConnectionString, p => p.MigrationsHistoryTable(SchedulingRegistration.MigrationsHistoryTable, SchedulingDbContext.Schema)).Options);
    private async Task MigrateAsync()
    {
        await using var db = CreateSchedulingContext();
        await db.Database.MigrateAsync();
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }
    private WebApplicationFactory<Program> CreateFactory() => new WebApplicationFactory<Program>().WithWebHostBuilder(builder => {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Catalog", fixture.ConnectionString);
        builder.UseSetting("ConnectionStrings:Scheduling", fixture.ConnectionString);
    });
    [Fact]
    public async Task Api_creates_persists_and_retrieves_detached_enabled_seat_snapshot_after_layout_changes()
    {
        await MigrateAsync();
        var graph = await SeedAsync();
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var command = new CreateScreeningCommand(graph.Cinema.Id.Value, graph.Auditorium.Id.Value, graph.Movie.Id.Value, DateTimeOffset.UtcNow);
        using var response = await client.PostAsJsonAsync("/api/v1/scheduling/screenings", command);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<ScreeningDto>())!;
        Assert.Equal(1, created.LayoutVersion);
        var seat = Assert.Single(created.Seats);
        Assert.Equal(graph.Enabled.Id.Value, seat.SeatId);
        Assert.Equal(("A1", 1, 1, "VIP"), (seat.Number, seat.Row, seat.Position, seat.Category));
        Assert.Equal($"/api/v1/scheduling/screenings/{created.Id}", response.Headers.Location!.OriginalString);
        await using (var catalog = fixture.CreateContext())
        {
            var auditorium = await catalog.Auditoriums.Include(x => x.Seats).SingleAsync(x => x.Id == graph.Auditorium.Id);
            auditorium.Deactivate(DateTimeOffset.UtcNow);
            Assert.Equal(AuditoriumOutcome.Changed, auditorium.ConfigureLayout([new(graph.Enabled.Id, SeatNumber.Create("B2"), 2, 2, SeatType.Standard)], DateTimeOffset.UtcNow));
            await catalog.SaveChangesAsync();
        }
        await using (var fresh = CreateSchedulingContext())
        {
            var stored = await fresh.Screenings.Include(x => x.Seats).SingleAsync(x => x.Id == Scheduling.Domain.ScreeningId.From(created.Id));
            Assert.Equal(1, stored.LayoutVersion);
            Assert.Equal("A1", Assert.Single(stored.Seats).Number);
        }
        var loaded = await client.GetFromJsonAsync<ScreeningDto>(response.Headers.Location);
        Assert.Equal(created.Id, loaded!.Id);
        Assert.Equal("A1", Assert.Single(loaded.Seats).Number);
    }
    [Fact]
    public async Task Api_rejects_missing_ineligible_and_wrong_owner_references()
    {
        await MigrateAsync();
        var graph = await SeedAsync();
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var command = new CreateScreeningCommand(graph.Cinema.Id.Value, graph.Auditorium.Id.Value, graph.Movie.Id.Value, DateTimeOffset.UtcNow);
        async Task Check(CreateScreeningCommand value, HttpStatusCode status, string code)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/scheduling/screenings", value);
            Assert.Equal(status, response.StatusCode);
            Assert.Contains(code, await response.Content.ReadAsStringAsync());
        }
        await Check(command with { CinemaId = Guid.NewGuid() }, HttpStatusCode.NotFound, "Scheduling.Catalog.CinemaMissing");
        await Check(command with { AuditoriumId = Guid.NewGuid() }, HttpStatusCode.NotFound, "Scheduling.Catalog.AuditoriumMissing");
        await Check(command with { MovieId = Guid.NewGuid() }, HttpStatusCode.NotFound, "Scheduling.Catalog.MovieMissing");
        var other = Cinema.Create(CinemaId.New(), CinemaName.Create("Other"), Address.Create("Iran", "Tehran", "Road"), DateTimeOffset.UtcNow); other.Activate();
        await using (var db = fixture.CreateContext()) { db.Cinemas.Add(other); await db.SaveChangesAsync(); }
        await Check(command with { CinemaId = other.Id.Value }, (HttpStatusCode)422, "Scheduling.Catalog.OwnershipMismatch");
        await using (var db = fixture.CreateContext()) { var movie = await db.Movies.SingleAsync(x => x.Id == graph.Movie.Id); movie.Archive(DateTimeOffset.UtcNow); await db.SaveChangesAsync(); }
        await Check(command, (HttpStatusCode)422, "Scheduling.Catalog.MovieInactive");
        await using (var db = fixture.CreateContext()) { var hall = await db.Auditoriums.SingleAsync(x => x.Id == graph.Auditorium.Id); hall.Deactivate(DateTimeOffset.UtcNow); await db.SaveChangesAsync(); }
        await Check(command, (HttpStatusCode)422, "Scheduling.Catalog.AuditoriumInactive");
        await using (var db = fixture.CreateContext()) { var cinema = await db.Cinemas.SingleAsync(x => x.Id == graph.Cinema.Id); cinema.Deactivate(DateTimeOffset.UtcNow); await db.SaveChangesAsync(); }
        await Check(command, (HttpStatusCode)422, "Scheduling.Catalog.CinemaInactive");
    }
    private async Task<(Cinema Cinema, Auditorium Auditorium, Movie Movie, SeatSpecification Enabled)> SeedAsync()
    {
        var cinema = Cinema.Create(CinemaId.New(), CinemaName.Create("Slice Cinema"), Address.Create("Iran", "Tehran", "Road"), DateTimeOffset.UtcNow); cinema.Activate();
        var hall = Auditorium.Create(AuditoriumId.New(), cinema.Id, AuditoriumName.Create("Hall"), DateTimeOffset.UtcNow);
        var enabled = new SeatSpecification(SeatId.New(), SeatNumber.Create("A1"), 1, 1, SeatType.VIP);
        var disabled = new SeatSpecification(SeatId.New(), SeatNumber.Create("A2"), 1, 2, SeatType.Standard, false);
        hall.ConfigureLayout([enabled, disabled], DateTimeOffset.UtcNow); hall.Activate();
        var movie = Movie.Create(MovieId.New(), "Movie", TimeSpan.FromMinutes(90), "PG", null, DateTimeOffset.UtcNow); movie.Activate();
        await using var db = fixture.CreateContext(); db.Cinemas.Add(cinema); db.Auditoriums.Add(hall); db.Movies.Add(movie); await db.SaveChangesAsync();
        return (cinema, hall, movie, enabled);
    }
}
