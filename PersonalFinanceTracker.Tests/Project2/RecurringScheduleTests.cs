using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PersonalFinanceTracker.BusinessLogic.Models;
using PersonalFinanceTracker.BusinessLogic.Services;
using PersonalFinanceTracker.DataAccess.Data;
using PersonalFinanceTracker.DataAccess.Entities;

namespace PersonalFinanceTracker.Tests.Project2;

public sealed class RecurringScheduleTests
{
    private static FinanceTrackerDbContext CreateDbContext()
    {
        var options =
            new DbContextOptionsBuilder<FinanceTrackerDbContext>()
                .UseInMemoryDatabase(
                    $"RecurringTests-{Guid.NewGuid()}")
                .Options;

        return new FinanceTrackerDbContext(options);
    }

    // R20:
    // Daily recurrence occurs every next day.
    [Fact]
    public async Task R20_Daily_ShouldCreateOccurrenceOnNextDay()
    {
        await using var db = CreateDbContext();

        var accountId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var recurringId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = accountId,
                UserId = userId,
                Name = "Daily account",
                Currency = "RUB",
                StartAmount = 0m,
                IsArchived = false,
                CreatedAt = DateTime.UtcNow
            });

        db.Categories.Add(
            new Category
            {
                Id = categoryId,
                UserId = userId,
                Name = "Daily category",
                Type = OperationType.Expense
            });

        db.RecurringOperations.Add(
            new RecurringOperation
            {
                Id = recurringId,
                AccountId = accountId,
                CategoryId = categoryId,
                Type = OperationType.Expense,
                Amount = 100m,
                Comment = "Daily test",
                Frequency = Frequency.Daily,

                StartDate =
                    new DateOnly(2026, 10, 1),

                // Pretend October 1 has already been handled.
                NextRunDate =
                    new DateOnly(2026, 10, 2),

                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var processor =
            new RecurringOperationProcessor(
                db,
                NullLogger<RecurringOperationProcessor>.Instance);

        var result =
            await processor.ProcessAsync(
                new DateOnly(2026, 10, 2));

        var operations =
            await db.Operations
                .Where(o =>
                    o.RecurringOperationId == recurringId)
                .ToListAsync();

        Assert.Equal(1, result.Created);
        Assert.Single(operations);

        Assert.Equal(
            new DateOnly(2026, 10, 2),
            operations[0].Date);

        var recurring =
            await db.RecurringOperations
                .SingleAsync(r => r.Id == recurringId);

        Assert.Equal(
            new DateOnly(2026, 10, 3),
            recurring.NextRunDate);
    }

    // R20:
    // Weekly recurrence occurs every seventh day.
    [Fact]
    public async Task R20_Weekly_ShouldAdvanceBySevenDays()
    {
        await using var db = CreateDbContext();

        var accountId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var recurringId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = accountId,
                UserId = userId,
                Name = "Weekly account",
                Currency = "RUB",
                StartAmount = 0m,
                IsArchived = false,
                CreatedAt = DateTime.UtcNow
            });

        db.Categories.Add(
            new Category
            {
                Id = categoryId,
                UserId = userId,
                Name = "Weekly category",
                Type = OperationType.Expense
            });

        db.RecurringOperations.Add(
            new RecurringOperation
            {
                Id = recurringId,
                AccountId = accountId,
                CategoryId = categoryId,
                Type = OperationType.Expense,
                Amount = 200m,
                Comment = "Weekly test",
                Frequency = Frequency.Weekly,

                StartDate =
                    new DateOnly(2026, 10, 1),

                NextRunDate =
                    new DateOnly(2026, 10, 8),

                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var processor =
            new RecurringOperationProcessor(
                db,
                NullLogger<RecurringOperationProcessor>.Instance);

        var result =
            await processor.ProcessAsync(
                new DateOnly(2026, 10, 8));

        var operation =
            await db.Operations
                .SingleAsync(
                    o => o.RecurringOperationId == recurringId);

        Assert.Equal(1, result.Created);

        Assert.Equal(
            new DateOnly(2026, 10, 8),
            operation.Date);

        var recurring =
            await db.RecurringOperations
                .SingleAsync(r => r.Id == recurringId);

        Assert.Equal(
            new DateOnly(2026, 10, 15),
            recurring.NextRunDate);
    }

    // R20:
    // Monthly recurrence keeps the original day when possible.
    // If the month is shorter, it uses the last day.
    [Fact]
    public async Task R20_Monthly_ShouldUseLastDayOfShorterMonth()
    {
        await using var db = CreateDbContext();

        var accountId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var recurringId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = accountId,
                UserId = userId,
                Name = "Monthly account",
                Currency = "RUB",
                StartAmount = 0m,
                IsArchived = false,
                CreatedAt = DateTime.UtcNow
            });

        db.Categories.Add(
            new Category
            {
                Id = categoryId,
                UserId = userId,
                Name = "Monthly category",
                Type = OperationType.Expense
            });

        db.RecurringOperations.Add(
            new RecurringOperation
            {
                Id = recurringId,
                AccountId = accountId,
                CategoryId = categoryId,
                Type = OperationType.Expense,
                Amount = 300m,
                Comment = "Monthly test",
                Frequency = Frequency.Monthly,

                // January has day 31.
                StartDate =
                    new DateOnly(2026, 1, 31),

                // Test February occurrence directly.
                NextRunDate =
                    new DateOnly(2026, 2, 28),

                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var processor =
            new RecurringOperationProcessor(
                db,
                NullLogger<RecurringOperationProcessor>.Instance);

        var result =
            await processor.ProcessAsync(
                new DateOnly(2026, 2, 28));

        var operation =
            await db.Operations
                .SingleAsync(
                    o => o.RecurringOperationId == recurringId);

        Assert.Equal(1, result.Created);

        Assert.Equal(
            new DateOnly(2026, 2, 28),
            operation.Date);

        var recurring =
            await db.RecurringOperations
                .SingleAsync(r => r.Id == recurringId);

        // March has a 31st, so it returns to the original
        // day-of-month instead of staying on the 28th.
        Assert.Equal(
            new DateOnly(2026, 3, 31),
            recurring.NextRunDate);
    }
    // R21:
    // All missed occurrences up to the current date
    // must be created.
    [Fact]
    public async Task R21_MissedOccurrences_ShouldBeCaughtUp()
    {
        await using var db = CreateDbContext();

        var accountId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var recurringId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = accountId,
                UserId = userId,
                Name = "Catch-up account",
                Currency = "RUB",
                StartAmount = 0m,
                IsArchived = false,
                CreatedAt = DateTime.UtcNow
            });

        db.Categories.Add(
            new Category
            {
                Id = categoryId,
                UserId = userId,
                Name = "Catch-up category",
                Type = OperationType.Expense
            });

        db.RecurringOperations.Add(
            new RecurringOperation
            {
                Id = recurringId,
                AccountId = accountId,
                CategoryId = categoryId,
                Type = OperationType.Expense,
                Amount = 100m,
                Comment = "Catch-up",
                Frequency = Frequency.Daily,

                StartDate =
                    new DateOnly(2026, 10, 1),

                NextRunDate =
                    new DateOnly(2026, 10, 1),

                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var processor =
            new RecurringOperationProcessor(
                db,
                NullLogger<RecurringOperationProcessor>.Instance);

        var result =
            await processor.ProcessAsync(
                new DateOnly(2026, 10, 3));

        var operations =
            await db.Operations
                .Where(
                    o => o.RecurringOperationId == recurringId)
                .OrderBy(o => o.Date)
                .ToListAsync();

        Assert.Equal(3, result.Created);
        Assert.Equal(0, result.Skipped);
        Assert.Equal(3, operations.Count);

        Assert.Equal(
            new DateOnly(2026, 10, 1),
            operations[0].Date);

        Assert.Equal(
            new DateOnly(2026, 10, 2),
            operations[1].Date);

        Assert.Equal(
            new DateOnly(2026, 10, 3),
            operations[2].Date);

        var recurring =
            await db.RecurringOperations
                .SingleAsync(r => r.Id == recurringId);

        Assert.Equal(
            new DateOnly(2026, 10, 4),
            recurring.NextRunDate);
    }


    // R21:
    // The same occurrence must never create a second
    // operation.
    [Fact]
    public async Task R21_ExistingOccurrence_ShouldNotBeCreatedAgain()
    {
        await using var db = CreateDbContext();

        var accountId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var recurringId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = accountId,
                UserId = userId,
                Name = "Duplicate account",
                Currency = "RUB",
                StartAmount = 0m,
                IsArchived = false,
                CreatedAt = DateTime.UtcNow
            });

        db.Categories.Add(
            new Category
            {
                Id = categoryId,
                UserId = userId,
                Name = "Duplicate category",
                Type = OperationType.Expense
            });

        db.RecurringOperations.Add(
            new RecurringOperation
            {
                Id = recurringId,
                AccountId = accountId,
                CategoryId = categoryId,
                Type = OperationType.Expense,
                Amount = 500m,
                Comment = "Duplicate test",
                Frequency = Frequency.Daily,

                StartDate =
                    new DateOnly(2026, 10, 1),

                NextRunDate =
                    new DateOnly(2026, 10, 1),

                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

        // This occurrence was already processed.
        db.Operations.Add(
            new Operation
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                CategoryId = categoryId,
                RecurringOperationId = recurringId,
                Type = OperationType.Expense,
                Amount = 500m,
                Date = new DateOnly(2026, 10, 1),
                Comment = "Already created",
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var processor =
            new RecurringOperationProcessor(
                db,
                NullLogger<RecurringOperationProcessor>.Instance);

        var result =
            await processor.ProcessAsync(
                new DateOnly(2026, 10, 1));

        var operations =
            await db.Operations
                .Where(
                    o => o.RecurringOperationId == recurringId)
                .ToListAsync();

        Assert.Equal(0, result.Created);
        Assert.Equal(1, result.Skipped);

        // Still only the original operation.
        Assert.Single(operations);

        var recurring =
            await db.RecurringOperations
                .SingleAsync(r => r.Id == recurringId);

        Assert.Equal(
            new DateOnly(2026, 10, 2),
            recurring.NextRunDate);
    }


    // R21:
    // If the account is archived at execution time,
    // the occurrence must be skipped.
    [Fact]
    public async Task R21_ArchivedAccount_ShouldSkipOccurrence()
    {
        await using var db = CreateDbContext();

        var accountId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var recurringId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = accountId,
                UserId = userId,
                Name = "Archived account",
                Currency = "RUB",
                StartAmount = 0m,

                // Important for this test.
                IsArchived = true,

                CreatedAt = DateTime.UtcNow
            });

        db.Categories.Add(
            new Category
            {
                Id = categoryId,
                UserId = userId,
                Name = "Archived test category",
                Type = OperationType.Expense
            });

        db.RecurringOperations.Add(
            new RecurringOperation
            {
                Id = recurringId,
                AccountId = accountId,
                CategoryId = categoryId,
                Type = OperationType.Expense,
                Amount = 750m,
                Comment = "Archived account test",
                Frequency = Frequency.Daily,

                StartDate =
                    new DateOnly(2026, 10, 1),

                NextRunDate =
                    new DateOnly(2026, 10, 1),

                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var processor =
            new RecurringOperationProcessor(
                db,
                NullLogger<RecurringOperationProcessor>.Instance);

        var result =
            await processor.ProcessAsync(
                new DateOnly(2026, 10, 1));

        var operationCount =
            await db.Operations.CountAsync(
                o => o.RecurringOperationId == recurringId);

        Assert.Equal(0, result.Created);
        Assert.Equal(1, result.Skipped);
        Assert.Equal(0, operationCount);

        var recurring =
            await db.RecurringOperations
                .SingleAsync(r => r.Id == recurringId);

        // The skipped occurrence has still been processed,
        // therefore NextRunDate advances.
        Assert.Equal(
            new DateOnly(2026, 10, 2),
            recurring.NextRunDate);
    }
}