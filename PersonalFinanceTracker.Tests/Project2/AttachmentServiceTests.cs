using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PersonalFinanceTracker.BusinessLogic.Configuration;
using PersonalFinanceTracker.BusinessLogic.Exceptions;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.BusinessLogic.Services;
using PersonalFinanceTracker.DataAccess.Data;
using PersonalFinanceTracker.DataAccess.Entities;

namespace PersonalFinanceTracker.Tests.Project2;

public sealed class AttachmentServiceTests
{
    private static FinanceTrackerDbContext CreateDbContext()
    {
        var options =
            new DbContextOptionsBuilder<FinanceTrackerDbContext>()
                .UseInMemoryDatabase(
                    $"AttachmentTests-{Guid.NewGuid()}")
                .Options;

        return new FinanceTrackerDbContext(options);
    }

    private static IOptions<StorageOptions> CreateStorageOptions(
        int maxFiles = 5)
    {
        return Options.Create(
            new StorageOptions
            {
                MaxFileSizeBytes = 5_242_880,
                MaxFilesPerOperation = maxFiles
            });
    }

    private static async Task<(Guid UserId, Guid OperationId)>
        CreateOperationAsync(
            FinanceTrackerDbContext db)
    {
        var userId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var operationId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = accountId,
                UserId = userId,
                Name = "Test account",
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
                Name = "Test category",
                Type = OperationType.Expense
            });

        db.Operations.Add(
            new Operation
            {
                Id = operationId,
                AccountId = accountId,
                CategoryId = categoryId,
                Type = OperationType.Expense,
                Amount = 100m,
                Date = new DateOnly(2026, 10, 1),
                Comment = "Attachment test",
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        return (
            userId,
            operationId);
    }


    // ---------------------------------------------------------
    // R23 TEST 1
    //
    // File type must be determined from the SIGNATURE,
    // not from the .jpg extension.
    //
    // A text file renamed to fake.jpg must return 400.
    // ---------------------------------------------------------
    [Fact]
    public async Task R23_FakeJpeg_ShouldBeRejectedBySignature()
    {
        await using var db =
            CreateDbContext();

        var (userId, operationId) =
            await CreateOperationAsync(db);

        var storage =
            new FakeObjectStorage();

        var service =
            new AttachmentService(
                db,
                storage,
                CreateStorageOptions());

        var fakeJpegBytes =
            System.Text.Encoding.UTF8.GetBytes(
                "This is actually a text file.");

        await using var stream =
            new MemoryStream(fakeJpegBytes);

        await Assert.ThrowsAsync<BadRequestException>(
            () =>
                service.UploadAsync(
                    userId,
                    operationId,
                    "fake.jpg",
                    stream));

        // Invalid data must never reach object storage.
        Assert.Equal(
            0,
            storage.UploadCount);

        Assert.Empty(
            await db.Attachments.ToListAsync());
    }


    // ---------------------------------------------------------
    // R23 TEST 2
    //
    // A valid JPEG signature must be accepted.
    //
    // JPEG begins:
    // FF D8 FF
    // ---------------------------------------------------------
    [Fact]
    public async Task R23_ValidJpeg_ShouldBeAccepted()
    {
        await using var db =
            CreateDbContext();

        var (userId, operationId) =
            await CreateOperationAsync(db);

        var storage =
            new FakeObjectStorage();

        var service =
            new AttachmentService(
                db,
                storage,
                CreateStorageOptions());

        byte[] jpegBytes =
        [
            0xFF,
            0xD8,
            0xFF,
            0xE0,
            0x00,
            0x10,
            0x4A,
            0x46,
            0x49,
            0x46
        ];

        await using var stream =
            new MemoryStream(jpegBytes);

        var result =
            await service.UploadAsync(
                userId,
                operationId,
                "receipt.jpg",
                stream);

        Assert.Equal(
            operationId,
            result.OperationId);

        Assert.Equal(
            "receipt.jpg",
            result.FileName);

        Assert.Equal(
            "image/jpeg",
            result.ContentType);

        Assert.Equal(
            jpegBytes.Length,
            result.Size);

        Assert.Equal(
            1,
            storage.UploadCount);

        var attachment =
            await db.Attachments.SingleAsync();

        Assert.Equal(
            result.Id,
            attachment.Id);

        Assert.Equal(
            "image/jpeg",
            attachment.ContentType);

        // R24-related safety check:
        // original filename must not be part
        // of the server-generated storage key.
        Assert.DoesNotContain(
            "receipt.jpg",
            attachment.StorageKey,
            StringComparison.OrdinalIgnoreCase);
    }


    // ---------------------------------------------------------
    // R23 TEST 3
    //
    // An operation may have at most
    // MaxFilesPerOperation attachments.
    //
    // Trying to add another one must result in 409.
    // ---------------------------------------------------------
    [Fact]
    public async Task R23_AttachmentLimit_ShouldThrowConflict()
    {
        await using var db =
            CreateDbContext();

        var (userId, operationId) =
            await CreateOperationAsync(db);

        // For this test deliberately make the limit 2.
        const int maxFiles = 2;

        db.Attachments.AddRange(
            new Attachment
            {
                Id = Guid.NewGuid(),
                OperationId = operationId,
                FileName = "first.jpg",
                ContentType = "image/jpeg",
                Size = 10,
                StorageKey =
                    $"attachments/{operationId:N}/{Guid.NewGuid():N}",
                CreatedAt =
                    DateTime.UtcNow.AddMinutes(-2)
            },

            new Attachment
            {
                Id = Guid.NewGuid(),
                OperationId = operationId,
                FileName = "second.png",
                ContentType = "image/png",
                Size = 10,
                StorageKey =
                    $"attachments/{operationId:N}/{Guid.NewGuid():N}",
                CreatedAt =
                    DateTime.UtcNow.AddMinutes(-1)
            });

        await db.SaveChangesAsync();

        var storage =
            new FakeObjectStorage();

        var service =
            new AttachmentService(
                db,
                storage,
                CreateStorageOptions(maxFiles));

        byte[] jpegBytes =
        [
            0xFF,
            0xD8,
            0xFF,
            0xE0
        ];

        await using var stream =
            new MemoryStream(jpegBytes);

        await Assert.ThrowsAsync<ConflictException>(
            () =>
                service.UploadAsync(
                    userId,
                    operationId,
                    "third.jpg",
                    stream));

        Assert.Equal(
            0,
            storage.UploadCount);

        Assert.Equal(
            2,
            await db.Attachments.CountAsync(
                a =>
                    a.OperationId ==
                    operationId));
    }


    // ---------------------------------------------------------
    // Fake S3/RustFS implementation.
    //
    // Project 2 unit tests should not depend on a running
    // external object-storage server.
    // ---------------------------------------------------------
    private sealed class FakeObjectStorage
        : IObjectStorage
    {
        private readonly Dictionary<string, byte[]>
            _objects = new();

        public int UploadCount { get; private set; }

        public async Task UploadAsync(
            string key,
            Stream stream,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            await using var memory =
                new MemoryStream();

            await stream.CopyToAsync(
                memory,
                cancellationToken);

            _objects[key] =
                memory.ToArray();

            UploadCount++;
        }

        public Task<Stream> DownloadAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            if (!_objects.TryGetValue(
                    key,
                    out var bytes))
            {
                throw new InvalidOperationException(
                    "Object was not found.");
            }

            Stream stream =
                new MemoryStream(bytes);

            return Task.FromResult(
                stream);
        }

        public Task DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            _objects.Remove(key);

            return Task.CompletedTask;
        }
    }
}