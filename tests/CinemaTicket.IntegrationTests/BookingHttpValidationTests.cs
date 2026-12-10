using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace CinemaTicket.IntegrationTests;

public sealed class BookingHttpValidationTests : IClassFixture<BookingValidationApiFactory>
{
    private readonly HttpClient _client;

    public BookingHttpValidationTests(BookingValidationApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Empty_screening_id_is_rejected_before_database_access()
    {
        using var response = await _client.PostAsync("/api/v1/booking/screenings/00000000-0000-0000-0000-000000000000/inventory", null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Booking.ScreeningId.Required", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reservation_validation_rejects_missing_actor_empty_and_duplicate_seats()
    {
        var seat = Guid.NewGuid();
        using (var missingActor = await _client.PostAsJsonAsync($"/api/v1/booking/screenings/{Guid.NewGuid()}/reservations", new { seatIds = new[] { seat } }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, missingActor.StatusCode);
            Assert.Contains("Booking.ActorId.Invalid", await missingActor.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var emptySeats = await SendReservationAsync(Guid.NewGuid(), new[] { Guid.Empty }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, emptySeats.StatusCode);
            Assert.Contains("Booking.Seats.Invalid", await emptySeats.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var duplicateSeats = await SendReservationAsync(Guid.NewGuid(), new[] { seat, seat }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, duplicateSeats.StatusCode);
            Assert.Contains("Booking.Seats.Duplicate", await duplicateSeats.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Idempotency_key_validation_rejects_missing_duplicate_malformed_and_oversized_values()
    {
        var uri = $"/api/v1/booking/screenings/{Guid.NewGuid()}/reservations";
        using (var missing = await SendReservationAsync(uri, [Guid.NewGuid()], []))
        {
            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
            Assert.Contains("Booking.IdempotencyKey.Required", await missing.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var duplicate = await SendReservationAsync(uri, [Guid.NewGuid()], ["first", "second"]))
        {
            Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
            Assert.Contains("Booking.IdempotencyKey.Invalid", await duplicate.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var malformed = await SendReservationAsync(uri, [Guid.NewGuid()], ["bad key"]))
        {
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            Assert.Contains("Booking.IdempotencyKey.Invalid", await malformed.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var oversized = await SendReservationAsync(uri, [Guid.NewGuid()], [new string('x', 65)]))
        {
            Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
            Assert.Contains("Booking.IdempotencyKey.Invalid", await oversized.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Reservation_validation_rejects_empty_and_oversized_seat_lists()
    {
        using (var empty = await SendReservationAsync(Guid.NewGuid(), []))
        {
            Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
            Assert.Contains("Booking.Seats.CountInvalid", await empty.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var oversized = await SendReservationAsync(Guid.NewGuid(), Enumerable.Range(0, 21).Select(_ => Guid.NewGuid()).ToArray()))
        {
            Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
            Assert.Contains("Booking.Seats.CountInvalid", await oversized.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Malformed_and_oversized_reservation_bodies_have_safe_client_errors()
    {
        using (var malformed = await _client.PostAsync($"/api/v1/booking/screenings/{Guid.NewGuid()}/reservations", new StringContent("{", System.Text.Encoding.UTF8, "application/json")))
        {
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            Assert.Contains("Booking.RequestBody.Malformed", await malformed.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        var oversizedContent = new StringContent("{\"seatIds\":\"" + new string('x', 17 * 1024) + "\"}", System.Text.Encoding.UTF8, "application/json");
        using (var oversized = await _client.PostAsync($"/api/v1/booking/screenings/{Guid.NewGuid()}/reservations", oversizedContent))
        {
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
            Assert.Contains("Booking.RequestBody.TooLarge", await oversized.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    private Task<HttpResponseMessage> SendReservationAsync(Guid screeningId, IReadOnlyCollection<Guid> seatIds)
        => SendReservationAsync($"/api/v1/booking/screenings/{screeningId}/reservations", seatIds, [Guid.NewGuid().ToString("N")]);

    private Task<HttpResponseMessage> SendReservationAsync(string uri, IReadOnlyCollection<Guid> seatIds, IReadOnlyCollection<string> idempotencyKeys)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(new { seatIds })
        };
        request.Headers.Add("X-Actor-Id", "booking-validation-test");
        foreach (var key in idempotencyKeys) request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        return _client.SendAsync(request);
    }
}

public sealed class BookingValidationApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Catalog", "Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Password=do-not-expose-this");
        builder.UseSetting("ConnectionStrings:Scheduling", "Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Password=do-not-expose-this");
        builder.UseSetting("ConnectionStrings:Booking", "Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Password=do-not-expose-this");
    }
}
