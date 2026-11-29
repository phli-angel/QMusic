namespace QMusic.Domain.Music;

public sealed record SearchResults(
    string Query,
    IReadOnlyList<Song> Songs,
    int TotalSongCount,
    IReadOnlyList<PlaylistSummary> Playlists,
    int TotalPlaylistCount);