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
    public const string TestDatabasePrefix = "cinematicket_test";
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private bool _ownsDatabase;
    private bool _initialized;

    public string DatabaseName { get; }
    public string ConnectionString { get; }
    internal string MaintenanceConnectionString { get; }
    public DbContextOptions<CatalogDbContext> Options { get; }

    public CatalogPostgresFixture()
        : this(Environment.GetEnvironmentVariable("CINEMATICKET_TEST_CONNECTION_STRING")) { }

    internal CatalogPostgresFixture(string? testServerConnectionString)
    {
        var configuredConnectionString = testServerConnectionString
            ?? throw new InvalidOperationException(
                "Set CINEMATICKET_TEST_CONNECTION_STRING to a dedicated PostgreSQL test server connection string before running database integration tests.");

        DatabaseName = $"{TestDatabasePrefix}_{Guid.NewGuid():N}";
        var serverConnection = new NpgsqlConnectionStringBuilder(configuredConnectionString);
        var maintenanceConnection = new NpgsqlConnectionStringBuilder(serverConnection.ConnectionString)
        {
            Database = "postgres"
        };
        MaintenanceConnectionString = maintenanceConnection.ConnectionString;
        var databaseConnection = new NpgsqlConnectionStringBuilder(serverConnection.ConnectionString)
        {
            Database = DatabaseName
        };
        ConnectionString = databaseConnection.ConnectionString;

        Options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql(ConnectionString, postgres =>
                postgres.MigrationsHistoryTable(CatalogPersistenceRegistration.MigrationsHistoryTable, CatalogDbContext.Schema))
            .Options;
    }

    public async Task InitializeAsync()
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            if (_initialized)
                return;

            try
            {
                await using (var maintenance = new NpgsqlConnection(MaintenanceConnectionString))
                {
                    await maintenance.OpenAsync();
                    await using var createDatabase = maintenance.CreateCommand();
                    createDatabase.CommandText = $"CREATE DATABASE {QuoteIdentifier(DatabaseName)};";
                    await createDatabase.ExecuteNonQueryAsync();
                    _ownsDatabase = true;
                }

                await using var dbContext = CreateContext();
                await dbContext.Database.MigrateAsync();
                _initialized = true;
            }
            catch (Exception initializationFailure)
            {
                var cleanupFailure = await DropOwnedDatabaseAsync();
                if (cleanupFailure is not null)
                {
                    throw new AggregateException(
                        "PostgreSQL test database initialization failed, and cleanup of its owned database also failed.",
                        initializationFailure,
                        cleanupFailure);
                }

                throw new InvalidOperationException("Failed to initialize the isolated PostgreSQL test database.", initializationFailure);
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task DisposeAsync()
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            var cleanupFailure = await DropOwnedDatabaseAsync();
            if (cleanupFailure is not null)
                throw new InvalidOperationException("Failed to clean up the PostgreSQL test database owned by this fixture.", cleanupFailure);

            _initialized = false;
        }
        finally
        {
            _lifecycleLock.Release();
        }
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

    private async Task<Exception?> DropOwnedDatabaseAsync()
    {
        if (!_ownsDatabase)
            return null;

        try
        {
            await using var maintenance = new NpgsqlConnection(MaintenanceConnectionString);
            await maintenance.OpenAsync();
            await using var dropDatabase = maintenance.CreateCommand();
            dropDatabase.CommandText = $"DROP DATABASE {QuoteIdentifier(DatabaseName)} WITH (FORCE);";
            await dropDatabase.ExecuteNonQueryAsync();
            _ownsDatabase = false;
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static string QuoteIdentifier(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
