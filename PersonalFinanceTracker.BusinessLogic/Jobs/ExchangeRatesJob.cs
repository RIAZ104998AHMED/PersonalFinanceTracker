using Microsoft.Extensions.Logging;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using Quartz;
using System.Diagnostics;

namespace PersonalFinanceTracker.BusinessLogic.Jobs;

[DisallowConcurrentExecution]
public sealed class ExchangeRatesJob : IJob
{
    public const string JobName = "exchange-rates";

    private readonly IExchangeRateService _exchangeRateService;
    private readonly ILogger<ExchangeRatesJob> _logger;

    public ExchangeRatesJob(
        IExchangeRateService exchangeRateService,
        ILogger<ExchangeRatesJob> logger)
    {
        _exchangeRateService = exchangeRateService;
        _logger = logger;
    }

    public async ValueTask Execute(
        IJobExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        using var scope =
            _logger.BeginScope(
                new Dictionary<string, object>
                {
                    ["JobName"] = JobName
                });

        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation(
            "Job {JobName} started",
            JobName);

        try
        {
            var today =
                DateOnly.FromDateTime(
                    DateTime.UtcNow);

            await _exchangeRateService.GetRatesAsync(
                today,
                cancellationToken);

            stopwatch.Stop();

            _logger.LogInformation(
                "Job {JobName} completed. Date: {Date}, DurationMs: {DurationMs}",
                JobName,
                today,
                stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Job {JobName} was cancelled",
                JobName);
        }
        catch (Exception exception)
        {
            stopwatch.Stop();

            _logger.LogError(
                exception,
                "Job {JobName} failed after {DurationMs} ms",
                JobName,
                stopwatch.ElapsedMilliseconds);
        }
    }
}