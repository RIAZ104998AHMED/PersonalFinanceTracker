using PersonalFinanceTracker.BusinessLogic.Models;

namespace PersonalFinanceTracker.BusinessLogic.Interfaces;

public interface IRecurringOperationProcessor
{
    Task<RecurringProcessingResult> ProcessAsync(
        DateOnly currentDate,
        CancellationToken cancellationToken = default);
}