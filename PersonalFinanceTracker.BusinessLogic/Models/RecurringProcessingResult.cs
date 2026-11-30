namespace PersonalFinanceTracker.BusinessLogic.Models;

public sealed record RecurringProcessingResult(
    int Created,
    int Skipped);