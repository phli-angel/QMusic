using QMusic.Application.Models;

namespace QMusic.Application.Abstractions;

public interface IMediaCacheService
{
    string? FindCached(string cacheKey, string extension);

    Task<string> GetOrDownloadAsync(
        string sourceUrl,
        string cacheKey,
        string extension,
        IProgress<MediaCacheProgress>? progress = null,
        CancellationToken cancellationToken = default);
}