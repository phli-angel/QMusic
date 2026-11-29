namespace QMusic.Domain.Music;

public sealed record PlaylistSummary(
    long Id,
    string Title,
    string CoverUrl,
    string Creator,
    string Description,
    long PlayCount);

public sealed record PlaylistDetail(
    long Id,
    string Title,
    string CoverUrl,
    string Creator,
    string Description,
    long PlayCount,
    IReadOnlyList<Song> Songs,
    int TotalTrackCount,
    bool IsTruncated = false);

public enum ChartKind
{
    Rising,
    Hot,
    New,
    Original
}

public sealed record ChartDefinition(
    ChartKind Kind,
    long PlaylistId,
    string Title,
    string Subtitle);

public sealed record ChartPreview(
    ChartDefinition Definition,
    string CoverUrl,
    IReadOnlyList<Song> TopTracks);