using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quartz;

namespace PersonalFinanceTracker.Api.Controllers;

[ApiController]
[Route("api/jobs")]
[Authorize]
public sealed class JobsController : ControllerBase
{
    private readonly ISchedulerFactory _schedulerFactory;

    public JobsController(
        ISchedulerFactory schedulerFactory)
    {
        _schedulerFactory = schedulerFactory;
    }

    // GET /api/jobs
    [HttpGet]
    [ProducesResponseType(
        typeof(IEnumerable<JobInfoDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IEnumerable<JobInfoDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        var scheduler =
            await _schedulerFactory.GetScheduler(
                cancellationToken);

        var result =
            new List<JobInfoDto>();

        var jobNames =
            new[]
            {
                "recurring-operations",
                "exchange-rates"
            };

        foreach (var jobName in jobNames)
        {
            var jobKey =
                new JobKey(jobName);

            if (!await scheduler.Exists(
                    jobKey,
                    cancellationToken))
            {
                continue;
            }

            var triggers =
                await scheduler.GetTriggersOfJob(
                    jobKey,
                    cancellationToken);

            var trigger =
                triggers
                    .OfType<ICronTrigger>()
                    .FirstOrDefault();

            if (trigger is null)
            {
                continue;
            }

            result.Add(
                new JobInfoDto(
                    jobName,
                    trigger.CronExpressionString ?? string.Empty,
                    trigger.PreviousFireTimeUtc
                        ?.UtcDateTime,
                    trigger.NextFireTimeUtc
                        ?.UtcDateTime));
        }

        return Ok(result);
    }

    // POST /api/jobs/{name}/trigger
    [HttpPost("{name}/trigger")]
    [ProducesResponseType(
        StatusCodes.Status202Accepted)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Trigger(
        string name,
        CancellationToken cancellationToken)
    {
        var scheduler =
            await _schedulerFactory.GetScheduler(
                cancellationToken);

        var jobKey =
            new JobKey(name);

        if (!await scheduler.Exists(
                jobKey,
                cancellationToken))
        {
            return Problem(
                statusCode:
                    StatusCodes.Status404NotFound,
                title:
                    "Job not found",
                detail:
                    $"Scheduled job '{name}' was not found.");
        }

        await scheduler.TriggerJob(
            jobKey,
            cancellationToken);

        return Accepted();
    }
}

public sealed record JobInfoDto(
    string Name,
    string Cron,
    DateTime? PreviousFireTimeUtc,
    DateTime? NextFireTimeUtc);