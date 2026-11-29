using QMusic.Domain.Music;

namespace QMusic.Application.Abstractions;

public interface IPlaylistFavoritesService
{
    IReadOnlyList<FavoritePlaylist> Playlists { get; }

    event EventHandler? Changed;

    Task LoadAsync(CancellationToken cancellationToken = default);

    bool IsFavorite(long playlistId);

    Task<bool> ToggleAsync(
        FavoritePlaylist playlist,
        CancellationToken cancellationToken = default);
}