using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.BusinessLogic.Models;
using PersonalFinanceTracker.DataAccess.Data;
using PersonalFinanceTracker.DataAccess.Entities;

namespace PersonalFinanceTracker.BusinessLogic.Services;

public sealed class RecurringOperationProcessor
    : IRecurringOperationProcessor
{
    private readonly FinanceTrackerDbContext _dbContext;
    private readonly ILogger<RecurringOperationProcessor> _logger;

    public RecurringOperationProcessor(
        FinanceTrackerDbContext dbContext,
        ILogger<RecurringOperationProcessor> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<RecurringProcessingResult> ProcessAsync(
        DateOnly currentDate,
        CancellationToken cancellationToken = default)
    {
        var created = 0;
        var skipped = 0;

        var recurringOperations =
            await _dbContext.RecurringOperations
                .Where(r =>
                    r.IsActive &&
                    r.NextRunDate <= currentDate)
                .OrderBy(r => r.NextRunDate)
                .ToListAsync(cancellationToken);

        foreach (var recurring in recurringOperations)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var account =
                await _dbContext.Accounts
                    .FirstOrDefaultAsync(
                        a => a.Id == recurring.AccountId,
                        cancellationToken);

            if (account is null)
            {
                _logger.LogWarning(
                    "Recurring operation {RecurringOperationId} references missing account {AccountId}",
                    recurring.Id,
                    recurring.AccountId);

                continue;
            }

            while (recurring.IsActive &&
                   recurring.NextRunDate <= currentDate)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var occurrenceDate =
                    recurring.NextRunDate;

                // R20: occurrences after EndDate do not exist.
                if (recurring.EndDate.HasValue &&
                    occurrenceDate > recurring.EndDate.Value)
                {
                    recurring.IsActive = false;
                    break;
                }

                var alreadyCreated =
                    await _dbContext.Operations
                        .AnyAsync(
                            o =>
                                o.RecurringOperationId ==
                                    recurring.Id &&
                                o.Date == occurrenceDate,
                            cancellationToken);

                if (alreadyCreated)
                {
                    skipped++;
                }
                else if (account.IsArchived)
                {
                    // R21: archived account means this
                    // occurrence is skipped.
                    skipped++;

                    _logger.LogWarning(
                        "Skipped recurring operation {RecurringOperationId} occurrence {OccurrenceDate} because account {AccountId} is archived",
                        recurring.Id,
                        occurrenceDate,
                        account.Id);
                }
                else
                {
                    _dbContext.Operations.Add(
                        new Operation
                        {
                            Id = Guid.NewGuid(),
                            AccountId =
                                recurring.AccountId,

                            CategoryId =
                                recurring.CategoryId,

                            RecurringOperationId =
                                recurring.Id,

                            Type =
                                recurring.Type,

                            Amount =
                                recurring.Amount,

                            Date =
                                occurrenceDate,

                            Comment =
                                recurring.Comment,

                            CreatedAt =
                                DateTime.UtcNow
                        });

                    created++;
                }

                var nextOccurrence =
                    GetNextOccurrence(
                        recurring.StartDate,
                        occurrenceDate,
                        recurring.Frequency);

                recurring.NextRunDate =
                    nextOccurrence;

                // If no occurrence exists after the one
                // just processed, deactivate the schedule.
                if (recurring.EndDate.HasValue &&
                    nextOccurrence >
                        recurring.EndDate.Value)
                {
                    recurring.IsActive = false;
                }
            }
        }

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        return new RecurringProcessingResult(
            created,
            skipped);
    }

    private static DateOnly GetNextOccurrence(
        DateOnly startDate,
        DateOnly currentOccurrence,
        Frequency frequency)
    {
        return frequency switch
        {
            Frequency.Daily =>
                currentOccurrence.AddDays(1),

            Frequency.Weekly =>
                currentOccurrence.AddDays(7),

            Frequency.Monthly =>
                GetNextMonthlyOccurrence(
                    startDate,
                    currentOccurrence),

            _ =>
                throw new InvalidOperationException(
                    "Unsupported recurring frequency.")
        };
    }

    private static DateOnly GetNextMonthlyOccurrence(
        DateOnly startDate,
        DateOnly currentOccurrence)
    {
        var nextMonth =
            currentOccurrence.AddMonths(1);

        var day =
            Math.Min(
                startDate.Day,
                DateTime.DaysInMonth(
                    nextMonth.Year,
                    nextMonth.Month));

        return new DateOnly(
            nextMonth.Year,
            nextMonth.Month,
            day);
    }
}