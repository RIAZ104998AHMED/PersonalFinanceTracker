using Microsoft.Extensions.Logging;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using Quartz;
using System.Diagnostics;

namespace PersonalFinanceTracker.BusinessLogic.Jobs;

[DisallowConcurrentExecution]
public sealed class RecurringOperationsJob : IJob
{
    public const string JobName =
        "recurring-operations";

    private readonly IRecurringOperationProcessor _processor;
    private readonly ILogger<RecurringOperationsJob> _logger;

    public RecurringOperationsJob(
        IRecurringOperationProcessor processor,
        ILogger<RecurringOperationsJob> logger)
    {
        _processor = processor;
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

        var stopwatch =
            Stopwatch.StartNew();

        _logger.LogInformation(
            "Job {JobName} started",
            JobName);

        try
        {
            var today =
                DateOnly.FromDateTime(
                    DateTime.UtcNow);

            var result =
                await _processor.ProcessAsync(
                    today,
                    cancellationToken);

            stopwatch.Stop();

            _logger.LogInformation(
                "Job {JobName} completed. Created: {Created}, Skipped: {Skipped}, DurationMs: {DurationMs}",
                JobName,
                result.Created,
                result.Skipped,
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