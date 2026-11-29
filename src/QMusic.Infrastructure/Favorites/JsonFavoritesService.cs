using System.Text.Json;
using QMusic.Application.Abstractions;
using QMusic.Domain.Music;

namespace QMusic.Infrastructure.Favorites;

public sealed class JsonFavoritesService : IFavoritesService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _favoritesFile;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private List<Song> _songs = [];

    public JsonFavoritesService()
    {
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QMusic");
        _favoritesFile = Path.Combine(dataDirectory, "favorites.json");
    }

    public IReadOnlyList<Song> Songs => _songs;

    public event EventHandler? Changed;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_favoritesFile))
            {
                _songs = [];
                return;
            }

            try
            {
                await using var stream = File.OpenRead(_favoritesFile);
                var loaded = await JsonSerializer.DeserializeAsync<List<Song>>(
                    stream,
                    JsonOptions,
                    cancellationToken);
                _songs = loaded is null
                    ? []
                    : loaded
                        .Where(song => song.Id > 0 && !string.IsNullOrWhiteSpace(song.Title))
                        .GroupBy(song => song.Id)
                        .Select(group => group.First())
                        .ToList();
            }
            catch (Exception)
            {
                _songs = [];
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public bool IsFavorite(long songId) =>
        _songs.Any(song => song.Id == songId);

    public async Task<bool> ToggleAsync(
        Song song,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var isFavorite = _songs.Any(item => item.Id == song.Id);
            var next = _songs
                .Where(item => item.Id != song.Id)
                .ToList();

            if (!isFavorite)
            {
                next.Insert(0, song);
            }

            await SaveCoreAsync(next, cancellationToken);
            _songs = next;
            Changed?.Invoke(this, EventArgs.Empty);
            return !isFavorite;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveCoreAsync(
        IReadOnlyList<Song> songs,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_favoritesFile)!;
        Directory.CreateDirectory(directory);

        var temporaryFile = _favoritesFile + ".tmp";
        await using (var stream = File.Create(temporaryFile))
        {
            await JsonSerializer.SerializeAsync(stream, songs, JsonOptions, cancellationToken);
        }

        File.Move(temporaryFile, _favoritesFile, true);
    }
}