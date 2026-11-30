using Microsoft.EntityFrameworkCore;
using PersonalFinanceTracker.BusinessLogic.DTOs;
using PersonalFinanceTracker.BusinessLogic.Exceptions;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.DataAccess.Data;
using PersonalFinanceTracker.DataAccess.Entities;

namespace PersonalFinanceTracker.BusinessLogic.Services;

public sealed class RecurringOperationService
    : IRecurringOperationService
{
    private readonly FinanceTrackerDbContext _dbContext;

    public RecurringOperationService(
        FinanceTrackerDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IEnumerable<RecurringOperationDto>> GetAllAsync(
        Guid userId)
    {
        return await (
            from recurring in _dbContext.RecurringOperations.AsNoTracking()
            join account in _dbContext.Accounts
                on recurring.AccountId equals account.Id
            join category in _dbContext.Categories
                on recurring.CategoryId equals category.Id
            where account.UserId == userId
            orderby recurring.CreatedAt
            select new RecurringOperationDto(
                recurring.Id,
                recurring.AccountId,
                account.Name,
                recurring.CategoryId,
                category.Name,
                recurring.Type,
                recurring.Amount,
                recurring.Comment,
                recurring.Frequency,
                recurring.StartDate,
                recurring.EndDate,
                recurring.NextRunDate,
                recurring.IsActive,
                recurring.CreatedAt))
            .ToListAsync();
    }

    public async Task<RecurringOperationDto> GetByIdAsync(
        Guid userId,
        Guid id)
    {
        var recurring =
            await _dbContext.RecurringOperations
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id);

        if (recurring is null)
        {
            throw new NotFoundException(
                "Recurring operation was not found.");
        }

        var account =
            await _dbContext.Accounts
                .AsNoTracking()
                .FirstOrDefaultAsync(a =>
                    a.Id == recurring.AccountId);

        if (account is null)
        {
            throw new NotFoundException(
                "Account was not found.");
        }

        if (account.UserId != userId)
        {
            throw new ForbiddenException(
                "You do not have access to this recurring operation.");
        }

        return await MapAsync(recurring);
    }

    public async Task<RecurringOperationDto> CreateAsync(
        Guid userId,
        CreateRecurringOperationRequest request)
    {
        ValidateRequest(
            request.Amount,
            request.StartDate,
            request.EndDate);

        var account =
            await GetOwnedAccountAsync(
                userId,
                request.AccountId!.Value);

        if (account.IsArchived)
        {
            throw new ConflictException(
                "Recurring operation cannot use an archived account.");
        }

        var category =
            await GetOwnedOrSystemCategoryAsync(
                userId,
                request.CategoryId!.Value);

        if (category.Type != request.Type!.Value)
        {
            throw new BadRequestException(
                "Category type must match operation type.");
        }

        var entity =
            new RecurringOperation
            {
                Id = Guid.NewGuid(),
                AccountId = account.Id,
                CategoryId = category.Id,
                Type = request.Type.Value,
                Amount = request.Amount,
                Comment = request.Comment?.Trim(),
                Frequency = request.Frequency!.Value,
                StartDate = request.StartDate!.Value,
                EndDate = request.EndDate,
                NextRunDate = request.StartDate.Value,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

        _dbContext.RecurringOperations.Add(entity);

        await _dbContext.SaveChangesAsync();

        return await MapAsync(entity);
    }

    public async Task<RecurringOperationDto> UpdateAsync(
        Guid userId,
        Guid id,
        UpdateRecurringOperationRequest request)
    {
        var entity =
            await GetOwnedRecurringAsync(
                userId,
                id);

        ValidateRequest(
            request.Amount,
            request.StartDate,
            request.EndDate);

        var account =
            await GetOwnedAccountAsync(
                userId,
                request.AccountId!.Value);

        if (account.IsArchived)
        {
            throw new ConflictException(
                "Recurring operation cannot use an archived account.");
        }

        var category =
            await GetOwnedOrSystemCategoryAsync(
                userId,
                request.CategoryId!.Value);

        if (category.Type != request.Type!.Value)
        {
            throw new BadRequestException(
                "Category type must match operation type.");
        }

        entity.AccountId = account.Id;
        entity.CategoryId = category.Id;
        entity.Type = request.Type.Value;
        entity.Amount = request.Amount;
        entity.Comment = request.Comment?.Trim();
        entity.Frequency = request.Frequency!.Value;
        entity.StartDate = request.StartDate!.Value;
        entity.EndDate = request.EndDate;

        if (entity.NextRunDate < entity.StartDate)
        {
            entity.NextRunDate = entity.StartDate;
        }

        await _dbContext.SaveChangesAsync();

        return await MapAsync(entity);
    }

    public async Task<RecurringOperationDto> SetActiveAsync(
        Guid userId,
        Guid id,
        bool isActive)
    {
        var entity =
            await GetOwnedRecurringAsync(
                userId,
                id);

        entity.IsActive = isActive;

        if (isActive)
        {
            var today =
                DateOnly.FromDateTime(
                    DateTime.UtcNow);

            entity.NextRunDate =
                GetFirstOccurrenceNotBefore(
                    entity,
                    today);
        }

        await _dbContext.SaveChangesAsync();

        return await MapAsync(entity);
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid id)
    {
        var entity =
            await GetOwnedRecurringAsync(
                userId,
                id);

        _dbContext.RecurringOperations.Remove(entity);

        await _dbContext.SaveChangesAsync();
    }

    private void ValidateRequest(
        decimal amount,
        DateOnly? startDate,
        DateOnly? endDate)
    {
        if (amount <= 0)
        {
            throw new BadRequestException(
                "Amount must be greater than zero.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new BadRequestException(
                "Amount must have at most two decimal places.");
        }

        if (startDate is null)
        {
            throw new BadRequestException(
                "StartDate is required.");
        }

        var today =
            DateOnly.FromDateTime(
                DateTime.UtcNow);

        if (startDate.Value < today)
        {
            throw new BadRequestException(
                "StartDate cannot be earlier than the current date.");
        }

        if (endDate.HasValue &&
            endDate.Value < startDate.Value)
        {
            throw new BadRequestException(
                "EndDate cannot be earlier than StartDate.");
        }
    }

    private async Task<Account> GetOwnedAccountAsync(
        Guid userId,
        Guid accountId)
    {
        var account =
            await _dbContext.Accounts
                .FirstOrDefaultAsync(a =>
                    a.Id == accountId);

        if (account is null)
        {
            throw new NotFoundException(
                "Account was not found.");
        }

        if (account.UserId != userId)
        {
            throw new ForbiddenException(
                "You do not have access to this account.");
        }

        return account;
    }

    private async Task<Category> GetOwnedOrSystemCategoryAsync(
        Guid userId,
        Guid categoryId)
    {
        var category =
            await _dbContext.Categories
                .FirstOrDefaultAsync(c =>
                    c.Id == categoryId);

        if (category is null)
        {
            throw new NotFoundException(
                "Category was not found.");
        }

        if (category.UserId.HasValue &&
            category.UserId.Value != userId)
        {
            throw new ForbiddenException(
                "You do not have access to this category.");
        }

        return category;
    }

    private async Task<RecurringOperation> GetOwnedRecurringAsync(
        Guid userId,
        Guid id)
    {
        var entity =
            await _dbContext.RecurringOperations
                .FirstOrDefaultAsync(r =>
                    r.Id == id);

        if (entity is null)
        {
            throw new NotFoundException(
                "Recurring operation was not found.");
        }

        var account =
            await _dbContext.Accounts
                .AsNoTracking()
                .FirstOrDefaultAsync(a =>
                    a.Id == entity.AccountId);

        if (account is null)
        {
            throw new NotFoundException(
                "Account was not found.");
        }

        if (account.UserId != userId)
        {
            throw new ForbiddenException(
                "You do not have access to this recurring operation.");
        }

        return entity;
    }

    private async Task<RecurringOperationDto> MapAsync(
        RecurringOperation entity)
    {
        var account =
            await _dbContext.Accounts
                .AsNoTracking()
                .FirstAsync(a =>
                    a.Id == entity.AccountId);

        var category =
            await _dbContext.Categories
                .AsNoTracking()
                .FirstAsync(c =>
                    c.Id == entity.CategoryId);

        return new RecurringOperationDto(
            entity.Id,
            entity.AccountId,
            account.Name,
            entity.CategoryId,
            category.Name,
            entity.Type,
            entity.Amount,
            entity.Comment,
            entity.Frequency,
            entity.StartDate,
            entity.EndDate,
            entity.NextRunDate,
            entity.IsActive,
            entity.CreatedAt);
    }

    private static DateOnly GetFirstOccurrenceNotBefore(
        RecurringOperation recurring,
        DateOnly date)
    {
        var occurrence = recurring.StartDate;

        while (occurrence < date)
        {
            occurrence =
                recurring.Frequency switch
                {
                    Frequency.Daily =>
                        occurrence.AddDays(1),

                    Frequency.Weekly =>
                        occurrence.AddDays(7),

                    Frequency.Monthly =>
                        AddMonthPreservingDay(
                            recurring.StartDate,
                            occurrence),

                    _ => occurrence
                };
        }

        return occurrence;
    }

    private static DateOnly AddMonthPreservingDay(
        DateOnly startDate,
        DateOnly current)
    {
        var nextMonth =
            current.AddMonths(1);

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