using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Trait("Category", "Database")]
public sealed class CatalogPostgresFixtureIsolationTests
{
    [Fact]
    public async Task Independent_fixtures_own_distinct_databases_and_cleanup_only_their_own()
    {
        var connectionString = Environment.GetEnvironmentVariable("CINEMATICKET_TEST_CONNECTION_STRING");
        await using var first = new CatalogPostgresFixture(connectionString);
        await using var second = new CatalogPostgresFixture(connectionString);
        Assert.StartsWith($"{CatalogPostgresFixture.TestDatabasePrefix}_", first.DatabaseName, StringComparison.Ordinal);
        Assert.StartsWith($"{CatalogPostgresFixture.TestDatabasePrefix}_", second.DatabaseName, StringComparison.Ordinal);
        Assert.NotEqual(first.DatabaseName, second.DatabaseName);

        try
        {
            await first.InitializeAsync();
            await second.InitializeAsync();
            Assert.True(await DatabaseExistsAsync(first, first.DatabaseName));
            Assert.True(await DatabaseExistsAsync(second, second.DatabaseName));

            await first.DisposeAsync();
            Assert.False(await DatabaseExistsAsync(second, first.DatabaseName));
            Assert.True(await DatabaseExistsAsync(second, second.DatabaseName));
            await using var secondConnection = new NpgsqlConnection(second.ConnectionString);
            await secondConnection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT current_database();", secondConnection);
            Assert.Equal(second.DatabaseName, await command.ExecuteScalarAsync());
        }
        finally
        {
            await first.DisposeAsync();
            await second.DisposeAsync();
        }

        Assert.False(await DatabaseExistsAsync(second, first.DatabaseName));
        Assert.False(await DatabaseExistsAsync(second, second.DatabaseName));
    }

    private static async Task<bool> DatabaseExistsAsync(CatalogPostgresFixture fixture, string databaseName)
    {
        await using var connection = new NpgsqlConnection(fixture.MaintenanceConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname = @name);", connection);
        command.Parameters.AddWithValue("name", databaseName);
        return (bool)(await command.ExecuteScalarAsync())!;
    }
}
