using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Downloads;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class HomeViewModel : PageViewModel
{
    private readonly IMusicCatalogService _catalog;
    private readonly NavigationService _navigation;
    private readonly PlayerViewModel _player;
    private readonly IDownloadManager _downloads;
    private readonly IAppSettingsService _settings;
    private readonly IFavoritesService _favorites;
    private readonly IPlaylistFavoritesService _playlistFavorites;
    private readonly ToastService _toast;

    public HomeViewModel(
        IMusicCatalogService catalog,
        NavigationService navigation,
        PlayerViewModel player,
        IDownloadManager downloads,
        IAppSettingsService settings,
        IFavoritesService favorites,
        IPlaylistFavoritesService playlistFavorites,
        ToastService toast)
    {
        _catalog = catalog;
        _navigation = navigation;
        _player = player;
        _downloads = downloads;
        _settings = settings;
        _favorites = favorites;
        _playlistFavorites = playlistFavorites;
        _toast = toast;
        _favorites.Changed += OnFavoritesChanged;
        _playlistFavorites.Changed += OnPlaylistFavoritesChanged;

        Greeting = BuildGreeting();
        TodayLabel = BuildTodayLabel();
        Banners = BuildFeaturedBanners();
    }

    public override string Title => L.T("推荐");

    [ObservableProperty]
    private IReadOnlyList<HomeBanner> _banners = [];

    public ObservableCollection<PlaylistSummary> Playlists { get; } = [];

    public ObservableCollection<ChartPreview> Charts { get; } = [];

    public ObservableCollection<Song> NewSongs { get; } = [];

    public ObservableCollection<MvClip> Mvs { get; } = [];

    public IReadOnlyList<Song> FavoriteSongs => _favorites.Songs;

    public IReadOnlyList<FavoritePlaylist> FavoritePlaylists => _playlistFavorites.Playlists;

    [ObservableProperty]
    private string _greeting = string.Empty;

    [ObservableProperty]
    private string _todayLabel = string.Empty;

    protected override async Task LoadCoreAsync()
    {
        var hotSongsTask = LoadHotSongsSafeAsync();
        var feed = await _catalog.GetHomeAsync();

        Replace(Playlists, feed.Playlists);
        Replace(Charts, feed.Charts);
        Replace(NewSongs, feed.NewSongs);
        Replace(Mvs, feed.Mvs);
        ApplySongBanners(await hotSongsTask, feed.NewSongs);
    }

    private async Task<IReadOnlyList<Song>> LoadHotSongsSafeAsync()
    {
        try
        {
            return await _catalog.GetHotSongsAsync(80);
        }
        catch (Exception)
        {
            return [];
        }
    }

    private void ApplySongBanners(
        IReadOnlyList<Song> hotSongs,
        IReadOnlyList<Song> newSongs)
    {
        var banners = new List<HomeBanner>(6);
        var seen = new HashSet<long>();

        AddPicks(hotSongs, L.T("热门歌曲"), 3);
        AddPicks(newSongs, L.T("新歌速递"), 3);
        AddPicks(hotSongs, L.T("热门歌曲"), 6);
        AddPicks(newSongs, L.T("新歌速递"), 6);

        if (banners.Count > 0)
        {
            Banners = banners
                .OrderBy(_ => Random.Shared.Next())
                .ToArray();
        }

        void AddPicks(IReadOnlyList<Song> songs, string tag, int maxCount)
        {
            var added = 0;
            foreach (var song in songs.OrderBy(_ => Random.Shared.Next()))
            {
                if (added >= maxCount || banners.Count >= 6)
                {
                    break;
                }

                if (song.Id <= 0 ||
                    string.IsNullOrWhiteSpace(song.Title) ||
                    string.IsNullOrWhiteSpace(song.CoverUrl) ||
                    !seen.Add(song.Id))
                {
                    continue;
                }

                banners.Add(new HomeBanner(
                    tag,
                    song.Title,
                    string.IsNullOrWhiteSpace(song.Artist) ? L.T("未知歌手") : song.Artist,
                    L.T("立即播放"),
                    song.CoverUrl,
                    HomeBannerAction.PlaySong,
                    song));
                added++;
            }
        }
    }

    private static IReadOnlyList<HomeBanner> BuildFeaturedBanners() =>
    [
        new HomeBanner(
            L.T("每日推荐"),
            L.T("每日30首"),
            L.T("今天的好音乐，已经为你挑好。"),
            L.T("立即收听"),
            "pack://application:,,,/Assets/Banners/daily.png",
            HomeBannerAction.Daily),
        new HomeBanner(
            L.T("热歌风向标"),
            L.T("热歌榜"),
            L.T("全站热度最高的声音，一次听够。"),
            L.T("查看榜单"),
            "pack://application:,,,/Assets/Banners/hot.png",
            HomeBannerAction.HotChart),
        new HomeBanner(
            L.T("音乐现场"),
            L.T("MV 精选"),
            L.T("把喜欢的画面与旋律一起收藏。"),
            L.T("进入 MV"),
            "pack://application:,,,/Assets/Banners/mv.png",
            HomeBannerAction.Mv),
        new HomeBanner(
            L.T("新歌首发"),
            L.T("新歌速递"),
            L.T("本周新作，抢先聆听。"),
            L.T("去听新歌"),
            "pack://application:,,,/Assets/Banners/new.png",
            HomeBannerAction.NewSongs)
    ];

    [RelayCommand]
    private async Task OpenBannerAsync(HomeBanner? banner)
    {
        if (banner is null)
        {
            return;
        }

        switch (banner.Action)
        {
            case HomeBannerAction.Daily:
                await _navigation.GoDailyAsync();
                break;
            case HomeBannerAction.Mv:
                await _navigation.GoMvAsync();
                break;
            case HomeBannerAction.HotChart:
                await OpenChartByKindAsync(ChartKind.Hot);
                break;
            case HomeBannerAction.NewSongs:
                await OpenChartByKindAsync(ChartKind.New);
                break;
            case HomeBannerAction.PlaySong when banner.Song is not null:
                var queue = Banners
                    .Where(item => item.Song is not null)
                    .Select(item => item.Song!)
                    .ToArray();
                if (queue.Length == 0)
                {
                    queue = [banner.Song];
                }

                var index = Array.FindIndex(queue, song => song.Id == banner.Song.Id);
                await _player.PlaySongsAsync(queue, Math.Max(0, index));
                break;
        }
    }

    [RelayCommand]
    private async Task OpenPlaylistAsync(PlaylistSummary? playlist)
    {
        if (playlist is not null)
        {
            await _navigation.GoPlaylistAsync(PlaylistNavigationTarget.From(playlist));
        }
    }

    [RelayCommand]
    private async Task OpenChartAsync(ChartPreview? chart)
    {
        if (chart is not null)
        {
            await _navigation.GoPlaylistAsync(PlaylistNavigationTarget.FromChart(chart));
        }
    }

    [RelayCommand]
    private async Task PlayMvAsync(MvClip? mv)
    {
        if (mv is not null)
        {
            await _player.PlayMvAsync(mv);
        }
    }

    [RelayCommand]
    private async Task PlayNewSongAsync(Song? song)
    {
        if (song is null)
        {
            return;
        }

        var index = IndexOf(NewSongs, song);
        await _player.PlaySongsAsync(NewSongs, Math.Max(0, index));
    }

    [RelayCommand]
    private async Task TogglePlaylistFavoriteAsync(object? item)
    {
        var playlist = item switch
        {
            PlaylistSummary summary => FavoritePlaylist.From(summary),
            FavoritePlaylist favorite => favorite,
            ChartPreview chart => new FavoritePlaylist(
                chart.Definition.PlaylistId,
                chart.Definition.Title,
                chart.CoverUrl,
                L.T("网易云音乐"),
                chart.Definition.Subtitle,
                0,
                chart.Definition.Kind),
            _ => null
        };
        if (playlist is null)
        {
            return;
        }

        try
        {
            var isFavorite = await _playlistFavorites.ToggleAsync(playlist);
            _toast.Show(isFavorite ? L.T("已收藏歌单") : L.T("已取消收藏歌单"));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("收藏失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(Song? song)
    {
        if (song is null)
        {
            return;
        }

        try
        {
            var isFavorite = await _favorites.ToggleAsync(song);
            _toast.Show(isFavorite ? L.T("已喜欢这首歌") : L.T("已取消喜欢"));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("收藏失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private async Task DownloadNewSongAsync(Song? song)
    {
        if (song is null)
        {
            return;
        }

        try
        {
            await _downloads.EnqueueAsync(song, _settings.Current.DownloadQuality);
            _toast.Show(L.F("已加入下载队列：{0}", song.Title));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("添加下载失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private Task OpenGenreAsync(string? genre) =>
        string.IsNullOrWhiteSpace(genre)
            ? Task.CompletedTask
            : _navigation.GoSearchAsync(genre);

    [RelayCommand]
    private Task OpenChartsAsync() => _navigation.GoChartsAsync();

    [RelayCommand]
    private Task OpenMvPageAsync() => _navigation.GoMvAsync();

    private async Task OpenChartByKindAsync(ChartKind kind)
    {
        var chart = Charts.FirstOrDefault(item => item.Definition.Kind == kind);
        if (chart is not null)
        {
            await _navigation.GoPlaylistAsync(PlaylistNavigationTarget.FromChart(chart));
            return;
        }

        await _navigation.GoChartsAsync();
    }

    protected override void OnDisposed()
    {
        _favorites.Changed -= OnFavoritesChanged;
        _playlistFavorites.Changed -= OnPlaylistFavoritesChanged;
        base.OnDisposed();
    }

    private void OnFavoritesChanged(object? sender, EventArgs e) =>
        OnPropertyChanged(nameof(FavoriteSongs));

    private void OnPlaylistFavoritesChanged(object? sender, EventArgs e) =>
        OnPropertyChanged(nameof(FavoritePlaylists));

    private static int IndexOf(IReadOnlyList<Song> songs, Song song)
    {
        for (var index = 0; index < songs.Count; index++)
        {
            if (songs[index].Id == song.Id)
            {
                return index;
            }
        }

        return -1;
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source)
        {
            target.Add(item);
        }
    }

    private static string BuildGreeting() => DateTime.Now.Hour switch
    {
        < 6 => L.T("夜深了，来点音乐"),
        < 12 => L.T("早上好，愿你今天有好心情"),
        < 18 => L.T("下午好，听点喜欢的歌吧"),
        _ => L.T("晚上好，音乐与你相伴")
    };

    private static string BuildTodayLabel() =>
        LocalizationService.Instance.IsEnglish
            ? DateTime.Now.ToString("MMM d · dddd", LocalizationService.Instance.Culture)
            : DateTime.Now.ToString("M月d日 · dddd", LocalizationService.Instance.Culture);
}