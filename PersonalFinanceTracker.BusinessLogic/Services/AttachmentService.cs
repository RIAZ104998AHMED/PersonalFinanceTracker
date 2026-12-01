using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PersonalFinanceTracker.BusinessLogic.Configuration;
using PersonalFinanceTracker.BusinessLogic.DTOs;
using PersonalFinanceTracker.BusinessLogic.Exceptions;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.BusinessLogic.Models;
using PersonalFinanceTracker.DataAccess.Data;
using PersonalFinanceTracker.DataAccess.Entities;

namespace PersonalFinanceTracker.BusinessLogic.Services;

public sealed class AttachmentService : IAttachmentService
{
    private readonly FinanceTrackerDbContext _dbContext;
    private readonly IObjectStorage _objectStorage;
    private readonly StorageOptions _storageOptions;

    public AttachmentService(
        FinanceTrackerDbContext dbContext,
        IObjectStorage objectStorage,
        IOptions<StorageOptions> storageOptions)
    {
        _dbContext = dbContext;
        _objectStorage = objectStorage;
        _storageOptions = storageOptions.Value;
    }

    public async Task<IReadOnlyList<AttachmentDto>> GetAllAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default)
    {
        await EnsureOperationAccessAsync(
            userId,
            operationId,
            cancellationToken);

        return await _dbContext.Attachments
            .AsNoTracking()
            .Where(a => a.OperationId == operationId)
            .OrderBy(a => a.CreatedAt)
            .Select(a => new AttachmentDto(
                a.Id,
                a.OperationId,
                a.FileName,
                a.ContentType,
                a.Size,
                a.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<AttachmentDto> UploadAsync(
        Guid userId,
        Guid operationId,
        string fileName,
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        await EnsureOperationAccessAsync(
            userId,
            operationId,
            cancellationToken);

        var attachmentCount =
            await _dbContext.Attachments.CountAsync(
                a => a.OperationId == operationId,
                cancellationToken);

        if (attachmentCount >=
            _storageOptions.MaxFilesPerOperation)
        {
            throw new ConflictException(
                $"The operation already has the maximum number of attachments ({_storageOptions.MaxFilesPerOperation}).");
        }

        await using var memoryStream =
            new MemoryStream();

        await stream.CopyToAsync(
            memoryStream,
            cancellationToken);

        var size = memoryStream.Length;

        if (size < 1)
        {
            throw new BadRequestException(
                "The uploaded file must not be empty.");
        }

        if (size > _storageOptions.MaxFileSizeBytes)
        {
            throw new BadRequestException(
                $"The uploaded file must not exceed {_storageOptions.MaxFileSizeBytes} bytes.");
        }

        memoryStream.Position = 0;

        var contentType =
            DetectContentType(memoryStream);

        memoryStream.Position = 0;

        var attachmentId =
            Guid.NewGuid();

        // Server-generated key.
        // Original file name is deliberately NOT included.
        var storageKey =
            $"attachments/{operationId:N}/{attachmentId:N}";

        var safeFileName =
            Path.GetFileName(fileName);

        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            throw new BadRequestException(
                "The file name is required.");
        }

        await _objectStorage.UploadAsync(
            storageKey,
            memoryStream,
            contentType,
            cancellationToken);

        var attachment =
            new Attachment
            {
                Id = attachmentId,
                OperationId = operationId,
                FileName = safeFileName,
                ContentType = contentType,
                Size = size,
                StorageKey = storageKey,
                CreatedAt = DateTime.UtcNow
            };

        _dbContext.Attachments.Add(
            attachment);

        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }
        catch
        {
            // Do not leave an orphaned object in RustFS
            // if database persistence fails.
            await _objectStorage.DeleteAsync(
                storageKey,
                CancellationToken.None);

            throw;
        }

        return Map(attachment);
    }

    public async Task<AttachmentDownload> DownloadAsync(
        Guid userId,
        Guid operationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        await EnsureOperationAccessAsync(
            userId,
            operationId,
            cancellationToken);

        var attachment =
            await _dbContext.Attachments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == attachmentId &&
                        a.OperationId == operationId,
                    cancellationToken);

        if (attachment is null)
        {
            throw new NotFoundException(
                "Attachment was not found.");
        }

        var stream =
            await _objectStorage.DownloadAsync(
                attachment.StorageKey,
                cancellationToken);

        return new AttachmentDownload(
            stream,
            attachment.FileName,
            attachment.ContentType);
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid operationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        await EnsureOperationAccessAsync(
            userId,
            operationId,
            cancellationToken);

        var attachment =
            await _dbContext.Attachments
                .FirstOrDefaultAsync(
                    a =>
                        a.Id == attachmentId &&
                        a.OperationId == operationId,
                    cancellationToken);

        if (attachment is null)
        {
            throw new NotFoundException(
                "Attachment was not found.");
        }

        await _objectStorage.DeleteAsync(
            attachment.StorageKey,
            cancellationToken);

        _dbContext.Attachments.Remove(
            attachment);

        await _dbContext.SaveChangesAsync(
            cancellationToken);
    }

    private async Task EnsureOperationAccessAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        var operation =
            await _dbContext.Operations
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    o => o.Id == operationId,
                    cancellationToken);

        if (operation is null)
        {
            throw new NotFoundException(
                "Operation was not found.");
        }

        var account =
            await _dbContext.Accounts
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == operation.AccountId,
                    cancellationToken);

        if (account is null)
        {
            throw new NotFoundException(
                "Account was not found.");
        }

        if (account.UserId != userId)
        {
            throw new ForbiddenException(
                "You do not have access to this operation.");
        }
    }

    private static string DetectContentType(
        Stream stream)
    {
        Span<byte> header =
            stackalloc byte[8];

        var bytesRead =
            stream.Read(header);

        stream.Position = 0;

        // JPEG: FF D8 FF
        if (bytesRead >= 3 &&
            header[0] == 0xFF &&
            header[1] == 0xD8 &&
            header[2] == 0xFF)
        {
            return "image/jpeg";
        }

        // PNG:
        // 89 50 4E 47 0D 0A 1A 0A
        if (bytesRead >= 8 &&
            header[0] == 0x89 &&
            header[1] == 0x50 &&
            header[2] == 0x4E &&
            header[3] == 0x47 &&
            header[4] == 0x0D &&
            header[5] == 0x0A &&
            header[6] == 0x1A &&
            header[7] == 0x0A)
        {
            return "image/png";
        }

        // PDF: %PDF-
        if (bytesRead >= 5 &&
            header[0] == 0x25 &&
            header[1] == 0x50 &&
            header[2] == 0x44 &&
            header[3] == 0x46 &&
            header[4] == 0x2D)
        {
            return "application/pdf";
        }

        throw new BadRequestException(
            "Only JPEG, PNG and PDF files are allowed.");
    }

    private static AttachmentDto Map(
        Attachment attachment)
    {
        return new AttachmentDto(
            attachment.Id,
            attachment.OperationId,
            attachment.FileName,
            attachment.ContentType,
            attachment.Size,
            attachment.CreatedAt);
    }
}