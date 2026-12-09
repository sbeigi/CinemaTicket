using Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
public sealed class CatalogPersistenceTests
{
    private readonly CatalogPostgresFixture _fixture;

    public CatalogPersistenceTests(CatalogPostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public void Persistence_registration_is_scoped_and_uses_the_catalog_default_schema()
    {
        var services = new ServiceCollection();
        services.AddCatalogPersistence(Configuration("Host=127.0.0.1;Port=5432;Database=test;Username=test;Password=test"));

        var descriptor = Assert.Single(services, service => service.ServiceType == typeof(CatalogDbContext));
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var firstScope = provider.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Assert.Same(first, firstScope.ServiceProvider.GetRequiredService<CatalogDbContext>());
        Assert.Equal("catalog", first.Model.GetDefaultSchema());

        using var secondScope = provider.CreateScope();
        Assert.NotSame(first, secondScope.ServiceProvider.GetRequiredService<CatalogDbContext>());
    }

    [Fact]
    public void Missing_connection_string_fails_with_the_required_configuration_key()
    {
        var services = new ServiceCollection();
        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCatalogPersistence(new ConfigurationBuilder().Build()));

        Assert.Contains("ConnectionStrings:Catalog", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Password", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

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
