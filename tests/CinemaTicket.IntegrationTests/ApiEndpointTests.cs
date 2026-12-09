using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CinemaTicket.IntegrationTests;

public sealed class ApiEndpointTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public ApiEndpointTests(ApiFactory factory) => _client = factory.CreateClient();

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_return_healthy(string path)
    {
        using var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Catalog_status_is_registered_and_available()
    {
        using var response = await _client.GetAsync("/api/v1/catalog/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"status\":\"available\"}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Openapi_document_contains_catalog_status()
    {
        using var response = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/v1/catalog/status", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not-found", HttpStatusCode.NotFound, "Catalog.Cinema.NotFound")]
    [InlineData("conflict", HttpStatusCode.Conflict, "Booking.Seat.AlreadyReserved")]
    [InlineData("forbidden", HttpStatusCode.Forbidden, "Catalog.Cinema.Forbidden")]
    [InlineData("business", (HttpStatusCode)422, "Catalog.Cinema.RuleRejected")]
    [InlineData("failure", HttpStatusCode.InternalServerError, "Catalog.Operation.Failed")]
    public async Task Expected_errors_use_problem_details_and_stable_codes(string name, HttpStatusCode status, string code)
    {
        using var response = await _client.GetAsync($"/__test/errors/{name}");
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
        Assert.Equal((int)status, problem!.Status);
        Assert.Equal(code, problem.Code);
        Assert.False(string.IsNullOrWhiteSpace(problem.TraceId));
        Assert.NotNull(problem.Instance);
    }

    [Fact]
    public async Task Validation_problem_contains_field_errors()
    {
        using var response = await _client.GetAsync("/__test/errors/validation");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>();
        Assert.Equal("Catalog.Cinema.InvalidName", body!.Code);
        Assert.Contains("name", body.Errors.Keys);
        Assert.Contains("Name is required.", body.Errors["name"]);
    }

    [Fact]
    public async Task Unauthorized_problem_preserves_authentication_challenge()
    {
        using var response = await _client.GetAsync("/__test/errors/unauthorized");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
    }

    [Fact]
    public async Task Unexpected_exception_is_logged_as_safe_production_problem()
    {
        using var response = await _client.GetAsync("/__test/errors/throw");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("SENSITIVE", body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.Contains("traceId", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Client_abort_is_not_converted_to_an_internal_server_error()
    {
        using var cancellation = new CancellationTokenSource();
        var request = _client.GetAsync("/__test/errors/client-cancel", cancellation.Token);
        await CancellationProbe.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
    }

    private sealed record ProblemResponse(int? Status, string? Code, string? TraceId, string? Instance);
    private sealed record ValidationProblemResponse(string? Code, Dictionary<string, string[]> Errors);
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EnableErrorTestEndpoints"] = "true"
        }));
    }
}
