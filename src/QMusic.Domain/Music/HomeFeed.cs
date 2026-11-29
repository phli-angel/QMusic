namespace QMusic.Domain.Music;

public sealed record HomeFeed(
    IReadOnlyList<PlaylistSummary> Playlists,
    IReadOnlyList<ChartPreview> Charts,
    IReadOnlyList<Song> NewSongs,
    IReadOnlyList<MvClip> Mvs);