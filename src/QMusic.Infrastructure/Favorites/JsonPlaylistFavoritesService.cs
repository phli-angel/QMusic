using System.Text.Json;
using QMusic.Application.Abstractions;
using QMusic.Domain.Music;

namespace QMusic.Infrastructure.Favorites;

public sealed class JsonPlaylistFavoritesService : IPlaylistFavoritesService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _favoritesFile;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<FavoritePlaylist> _playlists = [];

    public JsonPlaylistFavoritesService()
    {
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QMusic");
        _favoritesFile = Path.Combine(dataDirectory, "playlist-favorites.json");
    }

    public IReadOnlyList<FavoritePlaylist> Playlists => _playlists;

    public event EventHandler? Changed;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_favoritesFile))
            {
                _playlists = [];
                return;
            }

            try
            {
                await using var stream = File.OpenRead(_favoritesFile);
                var loaded = await JsonSerializer.DeserializeAsync<List<FavoritePlaylist>>(
                    stream,
                    JsonOptions,
                    cancellationToken);
                _playlists = loaded is null
                    ? []
                    : loaded
                        .Where(playlist =>
                            playlist.Id > 0 &&
                            !string.IsNullOrWhiteSpace(playlist.Title))
                        .GroupBy(playlist => playlist.Id)
                        .Select(group => group.First())
                        .ToList();
            }
            catch (Exception)
            {
                _playlists = [];
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public bool IsFavorite(long playlistId) =>
        _playlists.Any(playlist => playlist.Id == playlistId);

    public async Task<bool> ToggleAsync(
        FavoritePlaylist playlist,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var isFavorite = _playlists.Any(item => item.Id == playlist.Id);
            var next = _playlists
                .Where(item => item.Id != playlist.Id)
                .ToList();

            if (!isFavorite)
            {
                next.Insert(0, playlist);
            }

            await SaveCoreAsync(next, cancellationToken);
            _playlists = next;
            Changed?.Invoke(this, EventArgs.Empty);
            return !isFavorite;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveCoreAsync(
        IReadOnlyList<FavoritePlaylist> playlists,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_favoritesFile)!;
        Directory.CreateDirectory(directory);

        var temporaryFile = _favoritesFile + ".tmp";
        await using (var stream = File.Create(temporaryFile))
        {
            await JsonSerializer.SerializeAsync(stream, playlists, JsonOptions, cancellationToken);
        }

        File.Move(temporaryFile, _favoritesFile, true);
    }
}