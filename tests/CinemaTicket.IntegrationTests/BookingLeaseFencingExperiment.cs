using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingLeaseFencingExperiment(CatalogPostgresFixture database, ITestOutputHelper output)
{
    private const int Contenders = 8;

    [Fact]
    public async Task Durable_processing_claim_recovers_after_crash_and_fences_stale_owner()
    {
        var schema = $"lease_lab_{Guid.NewGuid():N}";
        await ExecuteSqlAsync($"CREATE SCHEMA \"{schema}\";");
        try
        {
            await ExecuteSqlAsync($"""
                CREATE TABLE "{schema}".work_item (
                    work_key text PRIMARY KEY,
                    owner_id text NOT NULL,
                    lease_expires_at timestamptz NOT NULL,
                    fencing_token bigint NOT NULL CHECK (fencing_token > 0),
                    state text NOT NULL CHECK (state IN ('processing', 'completed')),
                    completed_at timestamptz NULL
                );
                """);

            var initial = await RaceClaimsWithStagedWinnerAsync(schema, "work-initial");
            Assert.Single(initial);
            var initialState = await ReadStateAsync(schema, "work-initial");
            Assert.Equal("processing", initialState.State);
            Assert.Equal(initial[0].OwnerId, initialState.OwnerId);
            Assert.Equal(initial[0].FencingToken, initialState.FencingToken);
            Assert.Equal(1L, initial[0].FencingToken);

            // This row is already committed by AcquireAsync. Disposing every worker's
            // connection before any completion simulates a process crash after the marker.
            await PrepareExpiredLeaseAsync(schema, "work-initial");
            var recoveredState = await ReadStateAsync(schema, "work-initial");
            Assert.Equal("processing", recoveredState.State);
            Assert.Equal(initial[0].OwnerId, recoveredState.OwnerId);

            var takeovers = await RaceClaimsWithStagedWinnerAsync(schema, "work-initial");
            Assert.Single(takeovers);
            Assert.NotEqual(initial[0].OwnerId, takeovers[0].OwnerId);
            Assert.Equal(initial[0].FencingToken + 1, takeovers[0].FencingToken);

            var staleCompletion = await CompleteAsync(schema, "work-initial", initial[0]);
            var staleRenewal = await RenewAsync(schema, "work-initial", initial[0]);
            Assert.Equal(0, staleCompletion);
            Assert.Equal(0, staleRenewal);

            var currentRenewal = await RenewAsync(schema, "work-initial", takeovers[0]);
            var currentCompletion = await CompleteAsync(schema, "work-initial", takeovers[0]);
            Assert.Equal(1, currentRenewal);
            Assert.Equal(1, currentCompletion);
            var completedState = await ReadStateAsync(schema, "work-initial");
            Assert.Equal("completed", completedState.State);
            Assert.Equal(takeovers[0].OwnerId, completedState.OwnerId);
            Assert.Equal(takeovers[0].FencingToken, completedState.FencingToken);

            output.WriteLine($"Lease experiment: ContendersPerRace={Contenders}; InitialWinners={initial.Length}; InitialFence={initial[0].FencingToken}; PersistedProcessingSurvivedConnectionDisposal=true; TakeoverWinners={takeovers.Length}; TakeoverFence={takeovers[0].FencingToken}; StaleCompleteAffectedRows={staleCompletion}; StaleRenewalAffectedRows={staleRenewal}; CurrentOwnerRenewAffectedRows={currentRenewal}; CurrentOwnerCompleteAffectedRows={currentCompletion}; FinalState={completedState.State}.");
            output.WriteLine("All lease timestamps were generated or prepared with PostgreSQL clock_timestamp(); claim contenders used independent Npgsql connections. pg_stat_activity/pg_blocking_pids confirmed every contender was blocked behind the staged owner before release; no timing sleeps were used for lease behavior.");
        }
        finally
        {
            await ExecuteSqlAsync($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE;");
        }
    }

    private async Task<Claim[]> RaceClaimsWithStagedWinnerAsync(string schema, string workKey)
    {
        var applicationName = $"lease_race_{Guid.NewGuid():N}";
        var workerBuilder = new NpgsqlConnectionStringBuilder(database.ConnectionString)
        {
            ApplicationName = applicationName,
            MaxPoolSize = Math.Max(Contenders + 2, new NpgsqlConnectionStringBuilder(database.ConnectionString).MaxPoolSize)
        };
        await using var winnerConnection = new NpgsqlConnection(database.ConnectionString);
        await winnerConnection.OpenAsync();
        await using var winnerTransaction = await winnerConnection.BeginTransactionAsync();
        var stagedWinner = await TryAcquireAsync(winnerConnection, schema, workKey, $"owner-{Guid.NewGuid():N}", CancellationToken.None, winnerTransaction);
        Assert.NotNull(stagedWinner);

        var allConnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connected = 0;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var workers = Enumerable.Range(0, Contenders).Select(async _ =>
        {
            await using var connection = new NpgsqlConnection(workerBuilder.ConnectionString);
            await connection.OpenAsync(timeout.Token);
            if (Interlocked.Increment(ref connected) == Contenders)
                allConnected.TrySetResult();
            await release.Task.WaitAsync(timeout.Token);
            return await TryAcquireAsync(connection, schema, workKey, $"owner-{Guid.NewGuid():N}", timeout.Token);
        }).ToArray();

        try
        {
            await allConnected.Task.WaitAsync(timeout.Token);
            release.TrySetResult();
            await WaitForBlockedWorkersAsync(applicationName, timeout.Token);
            await winnerTransaction.CommitAsync(timeout.Token);
        }
        catch
        {
            await timeout.CancelAsync();
            release.TrySetResult();
            try { await Task.WhenAll(workers); }
            catch { }
            throw;
        }

        return (await Task.WhenAll(workers)).OfType<Claim>().Append(stagedWinner).ToArray();
    }

    private async Task WaitForBlockedWorkersAsync(string applicationName, CancellationToken token)
    {
        await using var monitor = new NpgsqlConnection(database.ConnectionString);
        await monitor.OpenAsync(token);
        await using var command = new NpgsqlCommand("""
            SELECT count(*)
            FROM pg_stat_activity
            WHERE application_name = @application_name
              AND cardinality(pg_blocking_pids(pid)) > 0
            """, monitor);
        command.Parameters.AddWithValue("application_name", applicationName);
        while (true)
        {
            var blocked = Convert.ToInt32(await command.ExecuteScalarAsync(token), System.Globalization.CultureInfo.InvariantCulture);
            if (blocked == Contenders) return;
            await Task.Delay(TimeSpan.FromMilliseconds(10), token);
        }
    }

    private async Task ExecuteSqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<Claim?> TryAcquireAsync(NpgsqlConnection connection, string schema, string workKey, string ownerId, CancellationToken token, NpgsqlTransaction? transaction = null)
    {
        await using var command = new NpgsqlCommand($"""
            INSERT INTO "{schema}".work_item (work_key, owner_id, lease_expires_at, fencing_token, state)
            VALUES (@work_key, @owner_id, clock_timestamp() + interval '30 minutes', 1, 'processing')
            ON CONFLICT (work_key) DO UPDATE
            SET owner_id = EXCLUDED.owner_id,
                lease_expires_at = clock_timestamp() + interval '30 minutes',
                fencing_token = "{schema}".work_item.fencing_token + 1
            WHERE "{schema}".work_item.state = 'processing'
              AND "{schema}".work_item.lease_expires_at <= clock_timestamp()
            RETURNING owner_id, fencing_token
            """, connection, transaction);
        command.Parameters.AddWithValue("work_key", workKey);
        command.Parameters.AddWithValue("owner_id", ownerId);
        await using var reader = await command.ExecuteReaderAsync(token);
        return await reader.ReadAsync(token) ? new Claim(reader.GetString(0), reader.GetInt64(1)) : null;
    }

    private Task<int> CompleteAsync(string schema, string workKey, Claim claim) => ExecuteConditionalAsync(schema, workKey, claim, """
        UPDATE "{0}".work_item
        SET state = 'completed', completed_at = clock_timestamp()
        WHERE work_key = @work_key AND owner_id = @owner_id AND fencing_token = @fencing_token
          AND state = 'processing' AND lease_expires_at > clock_timestamp()
        """);

    private Task<int> RenewAsync(string schema, string workKey, Claim claim) => ExecuteConditionalAsync(schema, workKey, claim, """
        UPDATE "{0}".work_item
        SET lease_expires_at = clock_timestamp() + interval '30 minutes'
        WHERE work_key = @work_key AND owner_id = @owner_id AND fencing_token = @fencing_token
          AND state = 'processing' AND lease_expires_at > clock_timestamp()
        """);

    private async Task<int> ExecuteConditionalAsync(string schema, string workKey, Claim claim, string sqlTemplate)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(string.Format(System.Globalization.CultureInfo.InvariantCulture, sqlTemplate, schema), connection);
        command.Parameters.AddWithValue("work_key", workKey);
        command.Parameters.AddWithValue("owner_id", claim.OwnerId);
        command.Parameters.AddWithValue("fencing_token", claim.FencingToken);
        return await command.ExecuteNonQueryAsync();
    }

    private async Task PrepareExpiredLeaseAsync(string schema, string workKey)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            UPDATE "{schema}".work_item
            SET lease_expires_at = clock_timestamp() - interval '1 second'
            WHERE work_key = @work_key AND state = 'processing'
            """, connection);
        command.Parameters.AddWithValue("work_key", workKey);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private async Task<(string State, string OwnerId, long FencingToken)> ReadStateAsync(string schema, string workKey)
    {
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"SELECT state, owner_id, fencing_token FROM \"{schema}\".work_item WHERE work_key = @work_key", connection);
        command.Parameters.AddWithValue("work_key", workKey);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetString(0), reader.GetString(1), reader.GetInt64(2));
    }

    private sealed record Claim(string OwnerId, long FencingToken);
}
