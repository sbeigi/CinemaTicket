using CinemaTicket.Infrastructure.Messaging;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Trait("Category", "Database")]
public sealed class PublishedOutboxRetentionTests : IAsyncLifetime
{
    private readonly CatalogPostgresFixture _database = new();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await using var harness = new BookingPostgresTestHarness(_database);
        await harness.MigrateAsync();
    }

    public Task DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Retention_removes_only_expired_published_rows_in_bounded_repeatable_batches()
    {
        var oldPublished = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();
        var recentPublished = Enumerable.Range(0, 2).Select(_ => Guid.NewGuid()).ToArray();
        var pending = Guid.NewGuid();
        var processing = Guid.NewGuid();
        var failed = Guid.NewGuid();
        foreach (var id in oldPublished)
            await InsertAsync(id, "published", DateTimeOffset.UtcNow.AddDays(-40));
        foreach (var id in recentPublished)
            await InsertAsync(id, "published", DateTimeOffset.UtcNow.AddDays(-2));
        await InsertAsync(pending, "pending", null);
        await InsertAsync(processing, "processing", null);
        await InsertAsync(failed, "failed", null);
        await InsertInboxAsync(Guid.NewGuid());

        var store = new PostgresOutbox(_database.ConnectionString, "scheduling");
        var horizon = TimeSpan.FromDays(30);
        Assert.Equal(2, await store.DeletePublishedBeforeAsync(horizon, 2, default));
        Assert.Equal(3L, await CountAsync(oldPublished));
        Assert.Equal(2, await store.DeletePublishedBeforeAsync(horizon, 2, default));
        Assert.Equal(1, await store.DeletePublishedBeforeAsync(horizon, 2, default));
        Assert.Equal(0, await store.DeletePublishedBeforeAsync(horizon, 2, default));

        Assert.Equal(0L, await CountAsync(oldPublished));
        Assert.Equal(2L, await CountAsync(recentPublished));
        Assert.Equal(3L, await CountAsync([pending, processing, failed]));
        Assert.Equal(1L, await QueryLongAsync("SELECT count(*) FROM booking.inbox_messages"));
    }

    private async Task InsertAsync(Guid id, string state, DateTimeOffset? publishedAt)
    {
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scheduling.outbox_messages
                (message_id, event_type, contract_version, payload, occurred_at_utc, correlation_id,
                 state, attempt_count, next_attempt_at_utc, published_at_utc, lease_owner,
                 lease_expires_at_utc, fencing_token)
            VALUES (@id, 'Retention.Test', 1, '{}'::jsonb, clock_timestamp(), @correlation,
                @state, 0, clock_timestamp(), @published,
                CASE WHEN @state = 'processing' THEN @owner ELSE NULL END,
                CASE WHEN @state = 'processing' THEN clock_timestamp() + interval '1 minute' ELSE NULL END,
                0)
            """, connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("correlation", Guid.NewGuid());
        command.Parameters.AddWithValue("state", state);
        command.Parameters.AddWithValue("published", (object?)publishedAt ?? DBNull.Value);
        command.Parameters.AddWithValue("owner", Guid.NewGuid());
        await command.ExecuteNonQueryAsync();
    }

    private async Task<long> CountAsync(IEnumerable<Guid> ids)
    {
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM scheduling.outbox_messages WHERE message_id = ANY(@ids)", connection);
        command.Parameters.AddWithValue("ids", ids.ToArray());
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private async Task<long> QueryLongAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private async Task InsertInboxAsync(Guid messageId)
    {
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO booking.inbox_messages
                (consumer, message_id, event_type, contract_version, payload_fingerprint, received_at_utc)
            VALUES ('Retention.TestConsumer', @id, 'Retention.Test', 1, @fingerprint, clock_timestamp())
            """, connection);
        command.Parameters.AddWithValue("id", messageId);
        command.Parameters.AddWithValue("fingerprint", new byte[32]);
        await command.ExecuteNonQueryAsync();
    }
}
