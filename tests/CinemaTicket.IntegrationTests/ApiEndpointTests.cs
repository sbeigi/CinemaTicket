using System.Net;
using System.Text.Json;
using CinemaTicket.Application;
using FluentValidation;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CinemaTicket.IntegrationTests;

public sealed class ApiEndpointTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApiFactory _factory;

    public ApiEndpointTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("/health/live", HttpStatusCode.OK, "Healthy")]
    [InlineData("/health/ready", HttpStatusCode.ServiceUnavailable, "Unhealthy")]
    public async Task Health_endpoints_report_liveness_and_database_readiness(string path, HttpStatusCode status, string body)
    {
        using var response = await _client.GetAsync(path);
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(body, await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain("Password", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("127.0.0.1", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Catalog_status_is_registered_and_available()
    {
        using var response = await _client.GetAsync("/api/v1/catalog/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("available", json.RootElement.GetProperty("status").GetString());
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
        var before = _factory.Logs.Entries.Length;
        using var response = await _client.GetAsync("/__test/errors/throw");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("SENSITIVE", body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.Contains("traceId", body, StringComparison.Ordinal);
        AssertSingleUnexpectedLog(before, "SENSITIVE test exception details");
    }

    [Fact]
    public async Task Unsupported_accept_does_not_expose_exception_information()
    {
        var before = _factory.Logs.Entries.Length;
        using var request = new HttpRequestMessage(HttpMethod.Get, "/__test/errors/throw");
        request.Headers.Accept.ParseAdd("application/xml");
        using var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Null(response.Content.Headers.ContentType);
        Assert.Equal(0, response.Content.Headers.ContentLength);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        AssertSingleUnexpectedLog(before, "SENSITIVE test exception details");
    }

    [Fact]
    public async Task Production_flag_does_not_register_test_endpoints()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EnableErrorTestEndpoints"] = "true"
            }));
            builder.UseSetting("ConnectionStrings:Catalog", "Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Password=do-not-expose-this");
        });
        using var response = await factory.CreateClient().GetAsync("/__test/errors/throw");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Client_abort_is_not_converted_to_an_internal_server_error()
    {
        using var cancellation = new CancellationTokenSource();
        var before = _factory.Logs.Entries.Length;
        var request = _client.GetAsync("/__test/errors/client-cancel", cancellation.Token);
        await _factory.Services.GetRequiredService<RequestProbe>().Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await _factory.Logs.AbortLogged.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.DoesNotContain(_factory.Logs.Entries.Skip(before), entry => entry.Level >= LogLevel.Error && entry.Exception is not null);
    }

    [Fact]
    public async Task Multiple_validators_return_model_and_field_errors_as_http_400()
    {
        using var response = await _client.GetAsync("/__test/errors/validated-command");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        var errors = root.GetProperty("errors");
        Assert.Equal("Invalid combination.", errors.GetProperty("$model")[0].GetString());
        Assert.Equal(new[] { "Name is required.", "Name is disallowed." },
            errors.GetProperty("Name").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(new[] { "Test.Name.Required", "Application.Validation.Invalid" },
            root.GetProperty("validationCodes").GetProperty("Name").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(0, Volatile.Read(ref _factory.Services.GetRequiredService<RequestProbe>().HandlerCalls));
    }

    [Theory]
    [InlineData("unexpected-cancellation", HttpStatusCode.InternalServerError, "Unrelated cancellation")]
    [InlineData("aborted-fault/io", (HttpStatusCode)499, "Unrelated transport failure")]
    [InlineData("aborted-fault/foreign-token", (HttpStatusCode)499, "Cancellation with unrelated token")]
    public async Task Unrelated_exceptions_are_logged_even_when_request_is_aborted(string route, HttpStatusCode status, string message)
    {
        var before = _factory.Logs.Entries.Length;
        using var response = await _client.GetAsync($"/__test/errors/{route}");
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(message, body, StringComparison.Ordinal);
        if ((int)status == 499) Assert.Empty(body);
        AssertSingleUnexpectedLog(before, message);
    }

    [Fact]
    public async Task Started_response_cannot_be_replaced_with_problem_details()
    {
        var before = _factory.Logs.Entries.Length;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var response = await _client.GetAsync("/__test/errors/started", HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        _factory.Services.GetRequiredService<RequestProbe>().FailStartedResponse.SetResult();
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        var failure = await Record.ExceptionAsync(() => response.Content.ReadAsByteArrayAsync(deadline.Token));
        Assert.NotNull(failure);
        Assert.Contains("Started response failure", failure.ToString(), StringComparison.Ordinal);
        AssertSingleUnexpectedLog(before, "Started response failure");
    }

    private void AssertSingleUnexpectedLog(int before, string message) =>
        Assert.Single(_factory.Logs.Entries.Skip(before), entry => entry.Level >= LogLevel.Error && entry.Exception?.Message == message);

    private sealed record ProblemResponse(int? Status, string? Code, string? TraceId, string? Instance);
    private sealed record ValidationProblemResponse(string? Code, Dictionary<string, string[]> Errors);
}

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public RequestLogs Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:Catalog", "Host=127.0.0.1;Port=1;Database=unavailable;Username=test;Password=do-not-expose-this");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs).SetMinimumLevel(LogLevel.Debug));
        builder.ConfigureServices(services => services
            .AddSingleton<RequestProbe>()
            .AddCommandHandler<ValidationCommand, ValidationCommandHandler>()
            .AddScoped<IValidator<ValidationCommand>, ModelRules>()
            .AddScoped<IValidator<ValidationCommand>, FieldRules>()
            .AddSingleton<IStartupFilter, TestEndpointsStartupFilter>());
    }
}

internal sealed class TestEndpointsStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(endpoints => endpoints.MapErrorHandlingTestEndpoints());
    };
}
