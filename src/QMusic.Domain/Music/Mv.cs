namespace QMusic.Domain.Music;

public sealed record MvClip(
    long Id,
    string Title,
    string Artist,
    string CoverUrl,
    long PlayCount,
    TimeSpan Duration,
    string PublishDate);

public sealed record MvSource(
    string Url,
    int Height,
    string Format,
    long SizeBytes);