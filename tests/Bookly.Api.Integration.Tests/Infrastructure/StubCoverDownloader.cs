using Bookly.Core.Services;

namespace Bookly.Api.Integration.Tests.Infrastructure;

/// <summary>Delivers a fixed image and counts how often it was fetched from outside.</summary>
internal sealed class StubCoverDownloader : ICoverDownloader
{
    public static readonly byte[] Image = [0xFF, 0xD8, 0xFF, 0xE0];
    private int _downloads;

    public int Downloads => _downloads;

    public Task<CoverFile?> DownloadAsync(string url, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _downloads);
        return Task.FromResult<CoverFile?>(new CoverFile(Image, "image/jpeg"));
    }
}
