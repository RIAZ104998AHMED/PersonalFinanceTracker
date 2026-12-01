namespace PersonalFinanceTracker.BusinessLogic.Configuration;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string ServiceUrl { get; set; } = string.Empty;

    public string BucketName { get; set; } = string.Empty;

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    public bool ForcePathStyle { get; set; } = true;

    public long MaxFileSizeBytes { get; set; } = 5_242_880;

    public int MaxFilesPerOperation { get; set; } = 5;
}