namespace QMusic.Domain.Downloads;

public enum AudioQuality
{
    Standard = 128000,
    High = 192000,
    VeryHigh = 320000
}

public enum DownloadStatus
{
    Queued,
    Downloading,
    Paused,
    Completed,
    Failed,
    Canceled
}

public sealed record DownloadTaskSnapshot(
    string Id,
    long SongId,
    string Title,
    string Artist,
    string CoverUrl,
    AudioQuality Quality,
    DownloadStatus Status,
    long ReceivedBytes,
    long TotalBytes,
    double BytesPerSecond,
    string? FilePath,
    string? Error,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt)
{
    public double Progress => TotalBytes > 0
        ? Math.Clamp(ReceivedBytes * 100d / TotalBytes, 0d, 100d)
        : 0d;

    public bool IsActive => Status is DownloadStatus.Queued
        or DownloadStatus.Downloading
        or DownloadStatus.Paused;
}