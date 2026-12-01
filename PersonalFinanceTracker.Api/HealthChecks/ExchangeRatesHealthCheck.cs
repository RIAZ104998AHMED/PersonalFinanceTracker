using Microsoft.Extensions.Diagnostics.HealthChecks;
using PersonalFinanceTracker.BusinessLogic.Interfaces;

namespace PersonalFinanceTracker.Api.HealthChecks;

public sealed class ExchangeRatesHealthCheck
    : IHealthCheck
{
    private readonly IExchangeRateClient _exchangeRateClient;

    public ExchangeRatesHealthCheck(
        IExchangeRateClient exchangeRateClient)
    {
        _exchangeRateClient = exchangeRateClient;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var today =
                DateOnly.FromDateTime(
                    DateTime.UtcNow);

            await _exchangeRateClient.GetRatesAsync(
                today,
                cancellationToken);

            return HealthCheckResult.Healthy();
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Degraded(
                "Exchange-rate service is unavailable.",
                exception);
        }
    }
}