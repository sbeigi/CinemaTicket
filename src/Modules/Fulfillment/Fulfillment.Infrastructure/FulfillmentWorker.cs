using CinemaTicket.Application.Cqrs;
using Fulfillment.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Fulfillment.Infrastructure;

internal sealed class FulfillmentWorker(IServiceScopeFactory scopes, ILogger<FulfillmentWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);
    private readonly Guid _owner = Guid.NewGuid();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                for (var job = 0; job < 25; job++)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    await using var scope = scopes.CreateAsyncScope();
                    var dispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();
                    var result = await dispatcher.DispatchAsync(new RunNextFulfillmentEffect(_owner, Lease), stoppingToken);
                    if (result.IsFailure)
                    {
                        logger.LogWarning("Fulfillment effect rejected with code {Code}", result.Error!.Code);
                        break;
                    }
                    if (result.Value == Guid.Empty)
                        break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Fulfillment work failed for lease owner {Owner}", _owner);
            }

            try
            {
                await Task.Delay(Poll, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
