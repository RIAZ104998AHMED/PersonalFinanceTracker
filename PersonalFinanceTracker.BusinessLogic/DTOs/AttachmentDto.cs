namespace PersonalFinanceTracker.BusinessLogic.DTOs;

public sealed record AttachmentDto(
    Guid Id,
    Guid OperationId,
    string FileName,
    string ContentType,
    long Size,
    DateTime CreatedAt);