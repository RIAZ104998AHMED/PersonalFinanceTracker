using PersonalFinanceTracker.BusinessLogic.Interfaces;

namespace PersonalFinanceTracker.Tests.Helpers;

public sealed class FakeObjectStorage : IObjectStorage
{
    private readonly Dictionary<string, byte[]> _files =
        new();

    public async Task UploadAsync(
        string key,
        Stream stream,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var memoryStream =
            new MemoryStream();

        await stream.CopyToAsync(
            memoryStream,
            cancellationToken);

        _files[key] =
            memoryStream.ToArray();
    }

    public Task<Stream> DownloadAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        if (!_files.TryGetValue(
                key,
                out var bytes))
        {
            throw new FileNotFoundException(
                $"Object '{key}' was not found.");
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
        _files.Remove(key);

        return Task.CompletedTask;
    }
}