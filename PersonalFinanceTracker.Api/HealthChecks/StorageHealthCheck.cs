using Amazon.S3;
using Amazon.S3.Util;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using PersonalFinanceTracker.BusinessLogic.Configuration;

namespace PersonalFinanceTracker.Api.HealthChecks;

public sealed class StorageHealthCheck
    : IHealthCheck
{
    private readonly IAmazonS3 _s3Client;
    private readonly StorageOptions _options;

    public StorageHealthCheck(
        IAmazonS3 s3Client,
        IOptions<StorageOptions> options)
    {
        _s3Client = s3Client;
        _options = options.Value;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var exists =
                await AmazonS3Util.DoesS3BucketExistV2Async(
                    _s3Client,
                    _options.BucketName);

            return exists
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy(
                    "The object-storage bucket is unavailable.");
        }
        catch (Exception exception)
        {
            return HealthCheckResult.Unhealthy(
                "Object storage is unavailable.",
                exception);
        }
    }
}