using PersonalFinanceTracker.BusinessLogic.DTOs;

namespace PersonalFinanceTracker.BusinessLogic.Interfaces;

public interface IRecurringOperationService
{
    Task<IEnumerable<RecurringOperationDto>> GetAllAsync(
        Guid userId);

    Task<RecurringOperationDto> GetByIdAsync(
        Guid userId,
        Guid id);

    Task<RecurringOperationDto> CreateAsync(
        Guid userId,
        CreateRecurringOperationRequest request);

    Task<RecurringOperationDto> UpdateAsync(
        Guid userId,
        Guid id,
        UpdateRecurringOperationRequest request);

    Task<RecurringOperationDto> SetActiveAsync(
        Guid userId,
        Guid id,
        bool isActive);

    Task DeleteAsync(
        Guid userId,
        Guid id);
}