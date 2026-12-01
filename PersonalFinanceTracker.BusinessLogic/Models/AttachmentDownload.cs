namespace PersonalFinanceTracker.BusinessLogic.Models;

public sealed record AttachmentDownload(
    Stream Content,
    string FileName,
    string ContentType);