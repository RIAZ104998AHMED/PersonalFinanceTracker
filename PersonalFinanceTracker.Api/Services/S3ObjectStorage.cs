using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using PersonalFinanceTracker.BusinessLogic.Configuration;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using Amazon.S3.Util;

namespace PersonalFinanceTracker.Api.Services;

public sealed class S3ObjectStorage : IObjectStorage
{
    private readonly IAmazonS3 _s3Client;
    private readonly StorageOptions _options;

    public S3ObjectStorage(
        IAmazonS3 s3Client,
        IOptions<StorageOptions> options)
    {
        _s3Client = s3Client;
        _options = options.Value;
    }

    public async Task UploadAsync(
        string key,
        Stream stream,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await EnsureBucketExistsAsync(
            cancellationToken);

        var request =
            new PutObjectRequest
            {
                BucketName = _options.BucketName,
                Key = key,
                InputStream = stream,
                ContentType = contentType,
                AutoCloseStream = false
            };

        await _s3Client.PutObjectAsync(
            request,
            cancellationToken);
    }

    public async Task<Stream> DownloadAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        var response =
            await _s3Client.GetObjectAsync(
                new GetObjectRequest
                {
                    BucketName = _options.BucketName,
                    Key = key
                },
                cancellationToken);

        var memoryStream =
            new MemoryStream();

        await response.ResponseStream.CopyToAsync(
            memoryStream,
            cancellationToken);

        memoryStream.Position = 0;

        return memoryStream;
    }

    public async Task DeleteAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        await _s3Client.DeleteObjectAsync(
            new DeleteObjectRequest
            {
                BucketName = _options.BucketName,
                Key = key
            },
            cancellationToken);
    }

    private async Task EnsureBucketExistsAsync(
        CancellationToken cancellationToken)
    {
        var exists =
      await AmazonS3Util.DoesS3BucketExistV2Async(
          _s3Client,
          _options.BucketName);

        if (exists)
        {
            return;
        }

        await _s3Client.PutBucketAsync(
            new PutBucketRequest
            {
                BucketName =
                    _options.BucketName
            },
            cancellationToken);
    }
}