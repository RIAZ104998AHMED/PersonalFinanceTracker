using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PersonalFinanceTracker.DataAccess.Data;

namespace PersonalFinanceTracker.Api.HealthChecks;

public sealed class DatabaseHealthCheck
    : IHealthCheck
{
    private readonly FinanceTrackerDbContext _dbContext;

    public DatabaseHealthCheck(
        FinanceTrackerDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect =
                await _dbContext.Database.CanConnectAsync(
                    cancellationToken);

            return canConnect
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy(
                    "PostgreSQL database is unavailable.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(
                "PostgreSQL database is unavailable.",
                exception);
        }
    }
}