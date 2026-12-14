using System.Globalization;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Downloads;
using QMusic.Domain.Music;

namespace QMusic.Application.Services;

public sealed class MusicCatalogService : IMusicCatalogService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);
    private const int MaxCachedPlaylists = 12;
    private const int MaxCachedLyrics = 200;

    private readonly IMusicApiClient _api;
    private readonly SemaphoreSlim _homeGate = new(1, 1);
    private readonly SemaphoreSlim _chartGate = new(1, 1);
    private readonly SemaphoreSlim _dailyGate = new(1, 1);
    private readonly SemaphoreSlim _playlistGate = new(1, 1);
    private readonly SemaphoreSlim _lyricsGate = new(1, 1);
    private readonly SemaphoreSlim _discoveryGate = new(1, 1);
    private readonly SemaphoreSlim _hotSongsGate = new(1, 1);
    private readonly Dictionary<long, CacheEntry<PlaylistDetail>> _playlists = [];
    private readonly Dictionary<long, CacheEntry<LyricsDocument>> _lyrics = [];

    private HomeFeed? _home;
    private DateTimeOffset _homeLoadedAt;
    private string _homeLanguage = string.Empty;
    private IReadOnlyList<ChartPreview>? _charts;
    private DateTimeOffset _chartsLoadedAt;
    private string _chartsLanguage = string.Empty;
    private PlaylistDetail? _daily;
    private DateOnly _dailyDate;
    private string _dailyLanguage = string.Empty;
    private IReadOnlyList<Song>? _discovery;
    private DateTimeOffset _discoveryLoadedAt;
    private IReadOnlyList<Song>? _hotSongs;
    private DateTimeOffset _hotSongsLoadedAt;

    public MusicCatalogService(IMusicApiClient api)
    {
        _api = api;
    }

    public IReadOnlyList<ChartDefinition> ChartDefinitions => ChartCatalog.All;

    public async Task<HomeFeed> GetHomeAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        await _homeGate.WaitAsync(cancellationToken);
        try
        {
            if (!forceRefresh &&
                _home is not null &&
                IsFresh(_homeLoadedAt) &&
                _homeLanguage == LocalizationService.Instance.CurrentLanguage)
            {
                return _home;
            }

            var playlistsTask = _api.GetRecommendedPlaylistsAsync(10, cancellationToken);
            var chartsTask = GetChartPreviewsAsync(forceRefresh, cancellationToken);
            var newSongsTask = _api.GetNewSongsAsync(12, cancellationToken);
            var mvsTask = _api.GetTopMvsAsync(8, cancellationToken);

            await Task.WhenAll(playlistsTask, chartsTask, newSongsTask, mvsTask);

            _home = new HomeFeed(
                playlistsTask.Result,
                chartsTask.Result,
                newSongsTask.Result,
                mvsTask.Result);
            _homeLoadedAt = DateTimeOffset.UtcNow;
            _homeLanguage = LocalizationService.Instance.CurrentLanguage;
            return _home;
        }
        finally
        {
            _homeGate.Release();
        }
    }

    public async Task<IReadOnlyList<ChartPreview>> GetChartPreviewsAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        await _chartGate.WaitAsync(cancellationToken);
        try
        {
            if (!forceRefresh &&
                _charts is not null &&
                IsFresh(_chartsLoadedAt) &&
                _chartsLanguage == LocalizationService.Instance.CurrentLanguage)
            {
                return _charts;
            }

            var tasks = ChartDefinitions
                .Select(definition => LoadChartPreviewAsync(definition, cancellationToken))
                .ToArray();

            var previews = await Task.WhenAll(tasks);
            _charts = previews;
            _chartsLoadedAt = DateTimeOffset.UtcNow;
            _chartsLanguage = LocalizationService.Instance.CurrentLanguage;
            return _charts;
        }
        finally
        {
            _chartGate.Release();
        }
    }

    public async Task<PlaylistDetail> GetPlaylistAsync(
        long playlistId,
        CancellationToken cancellationToken = default)
    {
        await _playlistGate.WaitAsync(cancellationToken);
        try
        {
            if (_playlists.TryGetValue(playlistId, out var cached) && IsFresh(cached.LoadedAt))
            {
                return cached.Value;
            }

            var playlist = await _api.GetPlaylistAsync(
                playlistId,
                int.MaxValue,
                cancellationToken);

            _playlists[playlistId] = new CacheEntry<PlaylistDetail>(playlist, DateTimeOffset.UtcNow);
            TrimCache(_playlists, MaxCachedPlaylists);
            return playlist;
        }
        finally
        {
            _playlistGate.Release();
        }
    }

    public async Task<PlaylistDetail> GetDailyMixAsync(CancellationToken cancellationToken = default)
    {
        await _dailyGate.WaitAsync(cancellationToken);
        try
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (_daily is not null &&
                _dailyDate == today &&
                _dailyLanguage == LocalizationService.Instance.CurrentLanguage)
            {
                return _daily;
            }

            var chartPlaylists = await Task.WhenAll(ChartDefinitions
                .Select(definition => _api.GetPlaylistAsync(
                    definition.PlaylistId,
                    10,
                    cancellationToken)));

            var pools = chartPlaylists
                .Select(playlist => playlist.Songs)
                .Where(songs => songs.Count > 0)
                .ToArray();

            var songs = BuildDailySelection(pools, today);
            var cover = chartPlaylists
                .Select(playlist => playlist.CoverUrl)
                .FirstOrDefault(url => !string.IsNullOrWhiteSpace(url)) ?? string.Empty;

            var localization = LocalizationService.Instance;
            var dateText = DateTime.Today.ToString(
                localization.IsEnglish ? "MMMM d" : "M月d日",
                localization.Culture);

            _daily = new PlaylistDetail(
                0,
                L.T("每日30首"),
                cover,
                L.T("QMusic 编辑部"),
                L.F("{0} 为你新鲜挑选，每天都有不一样的好音乐。", dateText),
                0,
                songs,
                songs.Count);
            _dailyDate = today;
            _dailyLanguage = LocalizationService.Instance.CurrentLanguage;
            return _daily;
        }
        finally
        {
            _dailyGate.Release();
        }
    }

    public async Task<SearchResults> SearchAsync(
        string query,
        int songOffset,
        int songLimit,
        int playlistOffset,
        int playlistLimit,
        CancellationToken cancellationToken = default)
    {
        query = query.Trim();
        if (query.Length == 0)
        {
            return new SearchResults(string.Empty, [], 0, [], 0);
        }

        return await _api.SearchAsync(
            query,
            songOffset,
            songLimit,
            playlistOffset,
            playlistLimit,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Song>> GetDiscoverySongsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 100);

        await _discoveryGate.WaitAsync(cancellationToken);
        try
        {
            if (_discovery is not null &&
                IsFresh(_discoveryLoadedAt) &&
                _discovery.Count >= limit)
            {
                return _discovery.Take(limit).ToArray();
            }

            var songs = await _api.GetNewSongsAsync(Math.Max(limit, 80), cancellationToken);
            _discovery = songs
                .Where(song => song.Id > 0)
                .GroupBy(song => song.Id)
                .Select(group => group.First())
                .ToArray();
            _discoveryLoadedAt = DateTimeOffset.UtcNow;
            return _discovery.Take(limit).ToArray();
        }
        finally
        {
            _discoveryGate.Release();
        }
    }

    public async Task<IReadOnlyList<Song>> GetHotSongsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 100);

        await _hotSongsGate.WaitAsync(cancellationToken);
        try
        {
            if (_hotSongs is not null &&
                IsFresh(_hotSongsLoadedAt) &&
                _hotSongs.Count >= limit)
            {
                return _hotSongs.Take(limit).ToArray();
            }

            var hotPlaylistId = ChartCatalog.All
                .FirstOrDefault(chart => chart.Kind == ChartKind.Hot)
                ?.PlaylistId ?? 0;
            if (hotPlaylistId <= 0)
            {
                return [];
            }

            var playlist = await _api.GetPlaylistAsync(
                hotPlaylistId,
                Math.Max(limit, 60),
                cancellationToken);
            _hotSongs = playlist.Songs
                .Where(song => song.Id > 0)
                .ToArray();
            _hotSongsLoadedAt = DateTimeOffset.UtcNow;
            return _hotSongs.Take(limit).ToArray();
        }
        finally
        {
            _hotSongsGate.Release();
        }
    }

    public Task<AudioStream?> GetAudioStreamAsync(
        long songId,
        AudioQuality quality,
        CancellationToken cancellationToken = default) =>
        _api.GetAudioStreamAsync(songId, quality, cancellationToken);

    public Task<IReadOnlyList<MvSource>> GetMvSourcesAsync(
        long mvId,
        CancellationToken cancellationToken = default) =>
        _api.GetMvSourcesAsync(mvId, cancellationToken);

    public async Task<LyricsDocument> GetLyricsAsync(
        long songId,
        CancellationToken cancellationToken = default)
    {
        await _lyricsGate.WaitAsync(cancellationToken);
        try
        {
            if (_lyrics.TryGetValue(songId, out var cached) &&
                DateTimeOffset.UtcNow - cached.LoadedAt < TimeSpan.FromHours(1))
            {
                return cached.Value;
            }

            var lyrics = await _api.GetLyricsAsync(songId, cancellationToken);
            _lyrics[songId] = new CacheEntry<LyricsDocument>(lyrics, DateTimeOffset.UtcNow);
            TrimCache(_lyrics, MaxCachedLyrics);
            return lyrics;
        }
        finally
        {
            _lyricsGate.Release();
        }
    }

    private async Task<ChartPreview> LoadChartPreviewAsync(
        ChartDefinition definition,
        CancellationToken cancellationToken)
    {
        var playlist = await _api.GetPlaylistAsync(
            definition.PlaylistId,
            3,
            cancellationToken);

        return new ChartPreview(
            definition,
            playlist.CoverUrl,
            playlist.Songs.Take(3).ToArray());
    }

    private static IReadOnlyList<Song> BuildDailySelection(
        IReadOnlyList<Song>[] pools,
        DateOnly date)
    {
        var selected = new List<Song>(30);
        var seen = new HashSet<long>();
        var offset = date.DayNumber;

        for (var round = 0; round < 10 && selected.Count < 30; round++)
        {
            for (var poolIndex = 0; poolIndex < pools.Length && selected.Count < 30; poolIndex++)
            {
                var pool = pools[poolIndex];
                var index = (round + offset + poolIndex * 3) % pool.Count;
                var song = pool[index];
                if (seen.Add(song.Id))
                {
                    selected.Add(song);
                }
            }
        }

        if (selected.Count < 30)
        {
            foreach (var song in pools.SelectMany(pool => pool))
            {
                if (seen.Add(song.Id))
                {
                    selected.Add(song);
                }

                if (selected.Count == 30)
                {
                    break;
                }
            }
        }

        return selected;
    }

    private static bool IsFresh(DateTimeOffset loadedAt) =>
        DateTimeOffset.UtcNow - loadedAt < CacheLifetime;

    private static void TrimCache<T>(Dictionary<long, CacheEntry<T>> cache, int maxCount)
    {
        if (cache.Count <= maxCount)
        {
            return;
        }

        var expiredKeys = cache
            .OrderBy(pair => pair.Value.LoadedAt)
            .Take(cache.Count - maxCount)
            .Select(pair => pair.Key)
            .ToArray();
        foreach (var key in expiredKeys)
        {
            cache.Remove(key);
        }
    }

    private sealed record CacheEntry<T>(T Value, DateTimeOffset LoadedAt);
}