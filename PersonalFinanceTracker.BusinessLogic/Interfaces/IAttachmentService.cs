using PersonalFinanceTracker.BusinessLogic.DTOs;
using PersonalFinanceTracker.BusinessLogic.Models;

namespace PersonalFinanceTracker.BusinessLogic.Interfaces;

public interface IAttachmentService
{
    Task<IReadOnlyList<AttachmentDto>> GetAllAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    Task<AttachmentDto> UploadAsync(
        Guid userId,
        Guid operationId,
        string fileName,
        Stream stream,
        CancellationToken cancellationToken = default);

    Task<AttachmentDownload> DownloadAsync(
        Guid userId,
        Guid operationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid userId,
        Guid operationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);
}