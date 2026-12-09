using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Catalog.Infrastructure;

internal sealed class CatalogDatabaseHealthCheck(CatalogDbContext dbContext) : IHealthCheck
{
    private const string UnavailableMessage = "Catalog database is unavailable.";

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await dbContext.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("Catalog database is available.")
                : HealthCheckResult.Unhealthy(UnavailableMessage);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy(UnavailableMessage);
        }
    }
}
