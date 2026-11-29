namespace QMusic.Domain.Music;

public sealed record FavoritePlaylist(
    long Id,
    string Title,
    string CoverUrl,
    string Creator,
    string Description,
    long PlayCount,
    ChartKind? ChartKind = null)
{
    public static FavoritePlaylist From(PlaylistSummary playlist) => new(
        playlist.Id,
        playlist.Title,
        playlist.CoverUrl,
        playlist.Creator,
        playlist.Description,
        playlist.PlayCount);
}