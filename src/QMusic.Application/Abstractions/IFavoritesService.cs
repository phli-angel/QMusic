using QMusic.Domain.Music;

namespace QMusic.Application.Abstractions;

public interface IFavoritesService
{
    IReadOnlyList<Song> Songs { get; }

    event EventHandler? Changed;

    Task LoadAsync(CancellationToken cancellationToken = default);

    bool IsFavorite(long songId);

    Task<bool> ToggleAsync(Song song, CancellationToken cancellationToken = default);
}