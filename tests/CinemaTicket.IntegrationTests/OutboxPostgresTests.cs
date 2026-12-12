using CinemaTicket.Infrastructure.Messaging;
using Npgsql;
using Xunit;

namespace CinemaTicket.IntegrationTests;

[Trait("Category", "Database")]
public sealed class OutboxPostgresTests : IAsyncLifetime
{
    private readonly CatalogPostgresFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task Expired_claim_is_recovered_with_a_new_fencing_token_and_rejects_stale_owner_updates()
    {
        await using var harness = new BookingPostgresTestHarness(_fixture);
        await harness.MigrateAsync();
        var messageId = await InsertMessageAsync();
        var outbox = new PostgresOutbox(_fixture.ConnectionString, "scheduling");
        var oldOwner = Guid.NewGuid();
        var oldClaim = Assert.Single(await outbox.ClaimAsync(oldOwner, 1, TimeSpan.FromMinutes(1), default));

        await ExpireLeaseAsync(messageId);
        var newOwner = Guid.NewGuid();
        var newClaim = Assert.Single(await outbox.ClaimAsync(newOwner, 1, TimeSpan.FromMinutes(1), default));

        Assert.Equal(messageId, newClaim.MessageId);
        Assert.Equal(oldClaim.FencingToken + 1, newClaim.FencingToken);
        Assert.False(await outbox.MarkPublishedAsync(oldClaim, default));
        Assert.False(await outbox.RecordFailureAsync(oldClaim, OutboxFailure.Transport, default));
        Assert.False(await outbox.RenewAsync(oldClaim, TimeSpan.FromMinutes(1), default));
        Assert.True(await outbox.MarkPublishedAsync(newClaim, default));
        Assert.Equal("published", await ReadStateAsync(messageId));
    }

    [Fact]
    public async Task Concurrent_publishers_claim_each_pending_message_once_and_within_their_batch_limit()
    {
        await using var harness = new BookingPostgresTestHarness(_fixture);
        await harness.MigrateAsync();
        const int messageCount = 32;
        var ids = new Guid[messageCount];
        for (var index = 0; index < ids.Length; index++)
            ids[index] = await InsertMessageAsync();

        var outbox = new PostgresOutbox(_fixture.ConnectionString, "scheduling");
        var firstOwner = Guid.NewGuid();
        var secondOwner = Guid.NewGuid();
        var claimResults = await Task.WhenAll(
            outbox.ClaimAsync(firstOwner, 16, TimeSpan.FromMinutes(1), default),
            outbox.ClaimAsync(secondOwner, 16, TimeSpan.FromMinutes(1), default));
        var claims = claimResults.SelectMany(result => result).ToArray();

        Assert.All(claimResults, result => Assert.InRange(result.Count, 0, 16));
        Assert.Equal(messageCount, claims.Length);
        Assert.Equal(messageCount, claims.Select(claim => claim.MessageId).Distinct().Count());
        Assert.Equal(ids.Order().ToArray(), claims.Select(claim => claim.MessageId).Order().ToArray());
        Assert.All(claims, claim => Assert.True(claim.Owner == firstOwner || claim.Owner == secondOwner));

        var completions = await Task.WhenAll(claims.Select(claim => outbox.MarkPublishedAsync(claim, default)));
        Assert.All(completions, Assert.True);
        Assert.Equal(messageCount, await CountStateAsync("published", ids));
    }

    private async Task<Guid> InsertMessageAsync()
    {
        var messageId = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scheduling.outbox_messages
                (message_id, event_type, contract_version, payload, occurred_at_utc, correlation_id,
                 state, attempt_count, fencing_token)
            VALUES (@id, 'Test.OutboxProbe', 1, '{}'::jsonb, clock_timestamp(), @correlation,
                    'pending', 0, 0)
            """, connection);
        command.Parameters.AddWithValue("id", messageId);
        command.Parameters.AddWithValue("correlation", Guid.NewGuid());
        await command.ExecuteNonQueryAsync();
        return messageId;
    }

    private async Task ExpireLeaseAsync(Guid messageId)
    {
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE scheduling.outbox_messages
            SET lease_expires_at_utc = clock_timestamp() - interval '1 second'
            WHERE message_id = @id AND state = 'processing'
            """, connection);
        command.Parameters.AddWithValue("id", messageId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private async Task<string> ReadStateAsync(Guid messageId)
    {
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT state FROM scheduling.outbox_messages WHERE message_id = @id", connection);
        command.Parameters.AddWithValue("id", messageId);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private async Task<long> CountStateAsync(string state, Guid[] messageIds)
    {
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM scheduling.outbox_messages WHERE state = @state AND message_id = ANY (@ids)", connection);
        command.Parameters.AddWithValue("state", state);
        command.Parameters.AddWithValue("ids", messageIds);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
