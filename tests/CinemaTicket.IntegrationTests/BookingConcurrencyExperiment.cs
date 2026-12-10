using System.Collections.Concurrent;
using System.Diagnostics;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace CinemaTicket.IntegrationTests;

[Collection(CatalogPostgresCollection.Name)]
[Trait("Category", "Database")]
public sealed class BookingConcurrencyExperiment(CatalogPostgresFixture database, ITestOutputHelper output)
{
    private const int Contenders = 12;
    private const int Waves = 5;

    [Fact]
    public async Task Compare_test_only_reservation_strategies_under_bounded_contention()
    {
        var schema = $"booking_lab_{Guid.NewGuid():N}";
        var builder = new NpgsqlConnectionStringBuilder(database.ConnectionString);
        var serverInfo = await ReadServerInfoAsync();
        output.WriteLine("Educational PostgreSQL contention experiment; test-only table and SQL, no production strategy switch.");
        output.WriteLine($"Environment={serverInfo}; Runtime={Environment.Version}; OS={Environment.OSVersion}; ProcessorCount={Environment.ProcessorCount}; MaxPoolSize={builder.MaxPoolSize}; Contenders={Contenders}; Waves={Waves}; SamplesPerStrategy={Contenders * Waves}.");
        await ExecuteAsync($"CREATE SCHEMA \"{schema}\"; CREATE TABLE \"{schema}\".seat (id integer PRIMARY KEY, availability smallint NOT NULL, version integer NOT NULL); INSERT INTO \"{schema}\".seat VALUES (1, 0, 0);");
        try
        {
            foreach (var strategy in new[] { Strategy.NaiveReadThenWrite, Strategy.OptimisticToken, Strategy.RowLock, Strategy.AtomicConditional })
            {
                var result = await RunStrategyAsync(schema, strategy);
                Assert.Equal(Waves, result.FinalStates.Sum(state => state == 1 ? 1 : 0));
                if (strategy != Strategy.NaiveReadThenWrite)
                    Assert.All(result.SuccessesByWave, successes => Assert.Equal(1, successes));
                else
                    Assert.All(result.SuccessesByWave, successes => Assert.Equal(Contenders, successes));
                Assert.Equal(0, result.UnexpectedFailures);
                output.WriteLine($"Strategy={strategy}; AcknowledgedSuccesses={result.Successes}; ExpectedConflicts={result.ExpectedConflicts}; UnexpectedFailures={result.UnexpectedFailures}; WallMs={result.Wall.TotalMilliseconds:F2}; ThroughputRequestsPerSec={result.Requests / result.Wall.TotalSeconds:F1}; LatencyP50Ms={Percentile(result.LatenciesMs, .50):F2}; LatencyP95Ms={Percentile(result.LatenciesMs, .95):F2}; LatencyP99Ms={Percentile(result.LatenciesMs, .99):F2}; ObservedLockWaitSamples={result.LockWaitSamples}; DeadlockOrSerializationFailures={result.DeadlockOrSerializationFailures}.");
            }
        }
        finally
        {
            await ExecuteAsync($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE;");
        }

        async Task<RunResult> RunStrategyAsync(string targetSchema, Strategy strategy)
        {
            var durations = new ConcurrentBag<double>();
            var successCounts = new List<int>(Waves);
            var finalStates = new List<int>(Waves);
            var unexpected = 0;
            var deadlocks = 0;
            var lockWaitSamples = 0;
            var totalWatch = Stopwatch.StartNew();
            using var monitorCancellation = new CancellationTokenSource();
            var monitor = MonitorLockWaitsAsync(targetSchema, monitorCancellation.Token, count => Interlocked.Add(ref lockWaitSamples, count));
            try
            {
                for (var wave = 0; wave < Waves; wave++)
                {
                    await ExecuteAsync($"UPDATE \"{targetSchema}\".seat SET availability = 0, version = 0 WHERE id = 1;");
                    var gate = new AsyncCountdown(Contenders);
                    using var waveCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                    var acknowledged = 0;
                    var tasks = Enumerable.Range(0, Contenders).Select(async _ =>
                    {
                        var watch = Stopwatch.StartNew();
                        try
                        {
                            await using var connection = new NpgsqlConnection(database.ConnectionString);
                            await connection.OpenAsync(waveCancellation.Token);
                            var claimed = await AttemptAsync(connection, targetSchema, strategy, gate, waveCancellation.Token);
                            if (claimed) Interlocked.Increment(ref acknowledged);
                        }
                        catch (NpgsqlException exception)
                        {
                            Interlocked.Increment(ref unexpected);
                            if (exception.SqlState is "40P01" or "40001") Interlocked.Increment(ref deadlocks);
                            await waveCancellation.CancelAsync();
                        }
                        catch
                        {
                            Interlocked.Increment(ref unexpected);
                            await waveCancellation.CancelAsync();
                        }
                        finally
                        {
                            durations.Add(watch.Elapsed.TotalMilliseconds);
                        }
                    });
                    await Task.WhenAll(tasks);
                    successCounts.Add(acknowledged);
                    finalStates.Add(await ReadFinalStateAsync(targetSchema));
                }
            }
            finally
            {
                totalWatch.Stop();
                await monitorCancellation.CancelAsync();
                await monitor;
            }
            var requests = Contenders * Waves;
            return new RunResult(requests, successCounts.Sum(), requests - successCounts.Sum() - unexpected, unexpected, deadlocks, lockWaitSamples, durations.ToArray(), successCounts, finalStates, totalWatch.Elapsed);
        }

        async Task<bool> AttemptAsync(NpgsqlConnection connection, string targetSchema, Strategy strategy, AsyncCountdown gate, CancellationToken token)
        {
            if (strategy == Strategy.NaiveReadThenWrite)
            {
                await using var read = new NpgsqlCommand($"SELECT availability FROM \"{targetSchema}\".seat WHERE id = 1", connection);
                var previouslyObserved = (short)(await read.ExecuteScalarAsync(token))!;
                await gate.SignalAndWaitAsync(token);
                if (previouslyObserved != 0) return false;
                await using var write = new NpgsqlCommand($"UPDATE \"{targetSchema}\".seat SET availability = 1 WHERE id = 1", connection);
                await write.ExecuteNonQueryAsync(token);
                return true; // Every contender reports success from the same stale Available observation.
            }

            if (strategy == Strategy.OptimisticToken)
            {
                await using var read = new NpgsqlCommand($"SELECT availability, version FROM \"{targetSchema}\".seat WHERE id = 1", connection);
                short previousState;
                int previousVersion;
                await using (var reader = await read.ExecuteReaderAsync(token))
                {
                    if (!await reader.ReadAsync(token))
                        throw new InvalidOperationException("The experiment seat was missing.");
                    previousState = reader.GetInt16(0);
                    previousVersion = reader.GetInt32(1);
                }
                await gate.SignalAndWaitAsync(token);
                if (previousState != 0) return false;
                await using var update = new NpgsqlCommand($"UPDATE \"{targetSchema}\".seat SET availability = 1, version = version + 1 WHERE id = 1 AND availability = 0 AND version = @previousVersion", connection);
                update.Parameters.AddWithValue("previousVersion", previousVersion);
                return await update.ExecuteNonQueryAsync(token) == 1;
            }

            await gate.SignalAndWaitAsync(token);
            if (strategy == Strategy.AtomicConditional)
            {
                await using var update = new NpgsqlCommand($"UPDATE \"{targetSchema}\".seat SET availability = 1 WHERE id = 1 AND availability = 0", connection);
                return await update.ExecuteNonQueryAsync(token) == 1;
            }

            await using var transaction = await connection.BeginTransactionAsync(token);
            await using var select = new NpgsqlCommand($"SELECT availability FROM \"{targetSchema}\".seat WHERE id = 1 FOR UPDATE", connection, transaction);
            var observed = (short)(await select.ExecuteScalarAsync(token))!;
            if (observed != 0)
            {
                await transaction.CommitAsync(token);
                return false;
            }
            await using (var update = new NpgsqlCommand($"UPDATE \"{targetSchema}\".seat SET availability = 1 WHERE id = 1", connection, transaction))
                await update.ExecuteNonQueryAsync(token);
            await transaction.CommitAsync(token);
            return true;
        }

        async Task<int> ReadFinalStateAsync(string targetSchema)
        {
            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"SELECT availability FROM \"{targetSchema}\".seat WHERE id = 1", connection);
            return (int)(short)(await command.ExecuteScalarAsync())!;
        }

        async Task MonitorLockWaitsAsync(string targetSchema, CancellationToken token, Action<int> record)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await using var connection = new NpgsqlConnection(database.ConnectionString);
                    await connection.OpenAsync(token);
                    await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE @schema", connection);
                    command.Parameters.AddWithValue("schema", $"%{targetSchema}%");
                    record(Convert.ToInt32(await command.ExecuteScalarAsync(token)));
                    await Task.Delay(10, token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }

        async Task ExecuteAsync(string sql)
        {
            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync();
        }

        async Task<string> ReadServerInfoAsync()
        {
            await using var connection = new NpgsqlConnection(database.ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("SELECT version()", connection);
            return ((string)(await command.ExecuteScalarAsync())!).Split(',')[0];
        }
    }

    private static double Percentile(IReadOnlyCollection<double> values, double percentile)
    {
        var sorted = values.Order().ToArray();
        var index = Math.Clamp((int)Math.Ceiling(percentile * sorted.Length) - 1, 0, sorted.Length - 1);
        return sorted[index];
    }

    private enum Strategy { NaiveReadThenWrite, OptimisticToken, RowLock, AtomicConditional }
    private sealed record RunResult(int Requests, int Successes, int ExpectedConflicts, int UnexpectedFailures,
        int DeadlockOrSerializationFailures, int LockWaitSamples, IReadOnlyCollection<double> LatenciesMs, IReadOnlyList<int> SuccessesByWave,
        IReadOnlyList<int> FinalStates, TimeSpan Wall);

    private sealed class AsyncCountdown(int participants)
    {
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _remaining = participants;

        public async Task SignalAndWaitAsync(CancellationToken token)
        {
            if (Interlocked.Decrement(ref _remaining) == 0) _released.TrySetResult();
            await _released.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
        }
    }
}
