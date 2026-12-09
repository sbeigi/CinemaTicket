using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace CinemaTicket.IntegrationTests;

public sealed class ApiEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ApiEndpointTests(WebApplicationFactory<Program> factory) => _client = factory.CreateClient();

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
}
