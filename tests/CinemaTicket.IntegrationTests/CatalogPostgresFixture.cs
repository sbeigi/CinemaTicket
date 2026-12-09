using Catalog.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class CatalogPostgresCollection : ICollectionFixture<CatalogPostgresFixture>
{
    public const string Name = "Catalog PostgreSQL integration";
}

public sealed class CatalogPostgresFixture : IAsyncLifetime
{
    public const string TestDatabaseName = "cinematicket_task00641_test";
    private bool _databaseMayExist;

    public string ConnectionString { get; }
    public DbContextOptions<CatalogDbContext> Options { get; }

    public CatalogPostgresFixture()
    {
        ConnectionString = Environment.GetEnvironmentVariable("CINEMATICKET_TEST_CONNECTION_STRING")
            ?? throw new InvalidOperationException(
                $"Set CINEMATICKET_TEST_CONNECTION_STRING to a disposable database named '{TestDatabaseName}' before running integration tests.");

        var connection = new NpgsqlConnectionStringBuilder(ConnectionString);
        if (!string.Equals(connection.Database, TestDatabaseName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"PostgreSQL materialization tests require the isolated database named '{TestDatabaseName}'. The configured database was not accepted.");
        }

        Options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql(ConnectionString, postgres =>
                postgres.MigrationsHistoryTable(CatalogPersistenceRegistration.MigrationsHistoryTable, CatalogDbContext.Schema))
            .Options;
    }

    public async Task InitializeAsync()
    {
        _databaseMayExist = true;
        await using var dbContext = CreateContext();
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        if (!_databaseMayExist)
            return;

        await using var dbContext = CreateContext();
        await dbContext.Database.EnsureDeletedAsync();
    }

    public CatalogDbContext CreateContext(params IInterceptor[] interceptors)
    {
        if (interceptors.Length == 0)
            return new CatalogDbContext(Options);

        var options = new DbContextOptionsBuilder<CatalogDbContext>(Options)
            .AddInterceptors(interceptors)
            .Options;
        return new CatalogDbContext(options);
    }
}
