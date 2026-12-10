using Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class CatalogPersistenceTests
{
    private readonly CatalogPostgresFixture _fixture;

    public CatalogPersistenceTests(CatalogPostgresFixture fixture) => _fixture = fixture;

    [Fact]
    [Trait("Category", "Database")]
    public async Task Authenticated_database_health_check_connects_to_postgresql()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCatalogPersistence(Configuration(_fixture.ConnectionString));
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        Assert.Equal(HealthStatus.Healthy, report.Status);
        Assert.Equal(HealthStatus.Healthy, Assert.Single(report.Entries).Value.Status);
    }

    private static IConfiguration Configuration(string connectionString) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Catalog"] = connectionString
        }).Build();
}
