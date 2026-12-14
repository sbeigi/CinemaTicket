using Npgsql;

namespace CinemaTicket.Infrastructure.Messaging;

public sealed record OutboxClaim(Guid MessageId, string EventType, int ContractVersion, string Payload,
    DateTimeOffset OccurredAtUtc, Guid CorrelationId, Guid? CausationId, Guid Owner, long FencingToken,
    int AttemptCount);

public sealed record OutboxBacklog(long Count, double OldestAgeSeconds);

public enum OutboxFailure { Timeout, Transport, Rejected, InvalidContract }

public sealed class PostgresOutbox
{
    public const int MaximumAttempts = 10;

    private readonly string _connectionString;
    private readonly string _table;

    public PostgresOutbox(string connectionString, string schema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        _connectionString = connectionString;
        // PostgreSQL identifiers cannot be parameters. Quote the configured identifier.
        _table = $"\"{schema.Replace("\"", "\"\"")}\".outbox_messages";
        Schema = schema;
    }

    public string Schema { get; }

    public async Task<OutboxBacklog> ReadBacklogAsync(CancellationToken token)
    {
        await using var connection = await OpenAsync(token);
        await using var command = new NpgsqlCommand($"""
            SELECT count(*), COALESCE(EXTRACT(EPOCH FROM (clock_timestamp() - min(occurred_at_utc)))::double precision, 0)
            FROM {_table} WHERE state IN ('pending', 'processing', 'failed')
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        await reader.ReadAsync(token);
        return new OutboxBacklog(reader.GetInt64(0), reader.GetDouble(1));
    }

    public async Task<int> DeletePublishedBeforeAsync(TimeSpan retentionHorizon, int batchSize, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(retentionHorizon, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, 10_000);
        await using var connection = await OpenAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        await using var command = new NpgsqlCommand($"""
            WITH expired AS (
                SELECT ctid FROM {_table}
                WHERE state = 'published' AND published_at_utc < clock_timestamp() - @horizon
                ORDER BY published_at_utc, message_id
                LIMIT @batch
                FOR UPDATE SKIP LOCKED
            )
            DELETE FROM {_table} AS message
            USING expired
            WHERE message.ctid = expired.ctid
            """, connection, transaction);
        command.Parameters.AddWithValue("horizon", retentionHorizon);
        command.Parameters.AddWithValue("batch", batchSize);
        var deleted = await command.ExecuteNonQueryAsync(token);
        await transaction.CommitAsync(token);
        return deleted;
    }

    public async Task<IReadOnlyList<OutboxClaim>> ClaimAsync(Guid owner, int batchSize, TimeSpan leaseDuration,
        CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, 200);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);
        await using var connection = await OpenAsync(token);
        await using var retire = new NpgsqlCommand($"""
            WITH exhausted AS (
                SELECT message_id FROM {_table}
                WHERE state = 'processing' AND lease_expires_at_utc <= statement_timestamp()
                    AND attempt_count >= @maximum
                ORDER BY lease_expires_at_utc, message_id
                LIMIT @batch
                FOR UPDATE SKIP LOCKED
            )
            UPDATE {_table} AS message
            SET state = 'failed', last_failure = 'lease-expired', lease_owner = NULL, lease_expires_at_utc = NULL
            FROM exhausted WHERE message.message_id = exhausted.message_id
            """, connection);
        retire.Parameters.AddWithValue("maximum", MaximumAttempts);
        retire.Parameters.AddWithValue("batch", batchSize);
        await retire.ExecuteNonQueryAsync(token);

        await using var command = new NpgsqlCommand($"""
            WITH candidates AS (
                SELECT message_id FROM {_table}
                WHERE attempt_count < @maximum AND (
                    (state = 'pending' AND next_attempt_at_utc <= statement_timestamp())
                    OR (state = 'processing' AND lease_expires_at_utc <= statement_timestamp())
                )
                ORDER BY CASE WHEN state = 'pending' THEN next_attempt_at_utc ELSE lease_expires_at_utc END, message_id
                LIMIT @batch
                FOR UPDATE SKIP LOCKED
            )
            UPDATE {_table} AS message
            SET state = 'processing', lease_owner = @owner, lease_expires_at_utc = clock_timestamp() + @lease,
                attempt_count = attempt_count + 1, fencing_token = fencing_token + 1
            FROM candidates WHERE message.message_id = candidates.message_id
            RETURNING message.message_id, event_type, contract_version, payload::text, occurred_at_utc,
                correlation_id, causation_id, fencing_token, attempt_count
            """, connection);
        command.Parameters.AddWithValue("maximum", MaximumAttempts);
        command.Parameters.AddWithValue("batch", batchSize);
        command.Parameters.AddWithValue("owner", owner);
        command.Parameters.AddWithValue("lease", leaseDuration);

        var claims = new List<OutboxClaim>(batchSize);
        // An explicit commit makes the network boundary unambiguous. Cancellation during commit
        // leaves any committed claims recoverable by lease expiry.
        await using var transaction = await connection.BeginTransactionAsync(token);
        command.Transaction = transaction;
        await using (var reader = await command.ExecuteReaderAsync(token))
        {
            while (await reader.ReadAsync(token))
            {
                claims.Add(new OutboxClaim(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2),
                    reader.GetString(3), reader.GetFieldValue<DateTimeOffset>(4), reader.GetGuid(5),
                    reader.IsDBNull(6) ? null : reader.GetGuid(6), owner, reader.GetInt64(7), reader.GetInt32(8)));
            }
        }

        await transaction.CommitAsync(token);
        return claims;
    }

    public Task<bool> MarkPublishedAsync(OutboxClaim claim, CancellationToken token) =>
        UpdateOwnedAsync(claim, """
            state = 'published', published_at_utc = clock_timestamp(), last_failure = NULL,
            lease_owner = NULL, lease_expires_at_utc = NULL
            """, configure: null, token);

    public Task<bool> RecordFailureAsync(OutboxClaim claim, OutboxFailure failure, CancellationToken token)
    {
        var code = failure switch
        {
            OutboxFailure.Timeout => "publish-timeout",
            OutboxFailure.Transport => "transport-failure",
            OutboxFailure.Rejected => "broker-rejected",
            OutboxFailure.InvalidContract => "invalid-contract",
            _ => throw new ArgumentOutOfRangeException(nameof(failure))
        };
        var delay = TimeSpan.FromSeconds(Math.Min(120, Math.Pow(2, claim.AttemptCount)) *
            (0.75 + Random.Shared.NextDouble() * 0.5));
        return UpdateOwnedAsync(claim, """
            state = CASE WHEN attempt_count >= @maximum OR @permanent THEN 'failed' ELSE 'pending' END,
            next_attempt_at_utc = clock_timestamp() + @delay, last_failure = @code,
            lease_owner = NULL, lease_expires_at_utc = NULL
            """, parameters =>
        {
            parameters.AddWithValue("maximum", MaximumAttempts);
            parameters.AddWithValue("permanent", failure == OutboxFailure.InvalidContract);
            parameters.AddWithValue("delay", delay);
            parameters.AddWithValue("code", code);
        }, token);
    }

    public Task<bool> RenewAsync(OutboxClaim claim, TimeSpan leaseDuration, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);
        return UpdateOwnedAsync(claim,
            "lease_expires_at_utc = GREATEST(lease_expires_at_utc, clock_timestamp() + @lease)",
            parameters => parameters.AddWithValue("lease", leaseDuration), token);
    }

    public async Task<bool> RequeueAsync(Guid messageId, long fencingToken, CancellationToken token)
    {
        await using var connection = await OpenAsync(token);
        await using var command = new NpgsqlCommand($"""
            UPDATE {_table}
            SET state = 'pending', attempt_count = 0, next_attempt_at_utc = clock_timestamp()
            WHERE message_id = @id AND fencing_token = @fence AND state = 'failed'
            """, connection);
        command.Parameters.AddWithValue("id", messageId);
        command.Parameters.AddWithValue("fence", fencingToken);
        return await command.ExecuteNonQueryAsync(token) == 1;
    }

    private async Task<bool> UpdateOwnedAsync(OutboxClaim claim, string set,
        Action<NpgsqlParameterCollection>? configure, CancellationToken token)
    {
        await using var connection = await OpenAsync(token);
        await using var command = new NpgsqlCommand($"""
            WITH owned AS MATERIALIZED (
                SELECT message_id, lease_expires_at_utc FROM {_table}
                WHERE message_id = @id AND lease_owner = @owner AND fencing_token = @fence AND state = 'processing'
                FOR UPDATE
            ), valid AS MATERIALIZED (
                SELECT message_id FROM owned WHERE lease_expires_at_utc > clock_timestamp()
            )
            UPDATE {_table} AS message
            SET {set}
            WHERE message.message_id IN (SELECT message_id FROM valid)
            """, connection);
        command.Parameters.AddWithValue("id", claim.MessageId);
        command.Parameters.AddWithValue("owner", claim.Owner);
        command.Parameters.AddWithValue("fence", claim.FencingToken);
        configure?.Invoke(command.Parameters);
        return await command.ExecuteNonQueryAsync(token) == 1;
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken token)
    {
        var connection = new NpgsqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(token);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
