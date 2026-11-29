using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Downloads;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class PlaylistViewModel : PageViewModel
{
    private readonly IMusicCatalogService _catalog;
    private readonly PlayerViewModel _player;
    private readonly IDownloadManager _downloads;
    private readonly IAppSettingsService _settings;
    private readonly IFavoritesService _favorites;
    private readonly IPlaylistFavoritesService _playlistFavorites;
    private readonly ToastService _toast;
    private PlaylistNavigationTarget? _target;

    public PlaylistViewModel(
        IMusicCatalogService catalog,
        PlayerViewModel player,
        IDownloadManager downloads,
        IAppSettingsService settings,
        IFavoritesService favorites,
        IPlaylistFavoritesService playlistFavorites,
        ToastService toast)
    {
        _catalog = catalog;
        _player = player;
        _downloads = downloads;
        _settings = settings;
        _favorites = favorites;
        _playlistFavorites = playlistFavorites;
        _toast = toast;
        _player.PropertyChanged += OnPlayerPropertyChanged;
        _favorites.Changed += OnFavoritesChanged;
        _playlistFavorites.Changed += OnPlaylistFavoritesChanged;
    }

    public override string Title => string.IsNullOrWhiteSpace(DisplayTitle) ? L.T("歌单") : DisplayTitle;

    public long CurrentSongId => _player.CurrentSong?.Id ?? 0;

    public bool IsPlaying => _player.IsPlaying;

    public IReadOnlyList<Song> FavoriteSongs => _favorites.Songs;

    public bool CanFavoritePlaylist => _target is { Id: > 0 };

    public bool IsPlaylistFavorite =>
        _target is { Id: > 0 } target && _playlistFavorites.IsFavorite(target.Id);

    public string PlaylistFavoriteActionText =>
        IsPlaylistFavorite ? L.T("已收藏") : L.T("收藏歌单");

    public bool CanLocateCurrentSong
    {
        get
        {
            var currentSongId = CurrentSongId;
            if (currentSongId <= 0)
            {
                return false;
            }

            foreach (var song in Songs)
            {
                if (song.Id == currentSongId)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public ObservableCollection<Song> Songs { get; } = [];

    [ObservableProperty]
    private string _displayTitle = string.Empty;

    [ObservableProperty]
    private string _coverUrl = string.Empty;

    [ObservableProperty]
    private string _creator = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _metaText = string.Empty;

    [ObservableProperty]
    private string _tagText = L.T("歌单");

    [ObservableProperty]
    private bool _isDaily;

    public bool HasSongs => Songs.Count > 0;

    partial void OnDisplayTitleChanged(string value) => OnPropertyChanged(nameof(Title));

    public void Prepare(PlaylistNavigationTarget target)
    {
        _target = target;
        DisplayTitle = target.Title;
        CoverUrl = target.CoverUrl;
        Creator = target.Creator;
        Description = target.Description;
        IsDaily = target.IsDaily;
        TagText = target.IsDaily
            ? L.T("每日推荐")
            : target.ChartKind is not null
                ? L.T("排行榜")
                : L.T("精选歌单");
        MetaText = target.PlayCount > 0
            ? L.F("{0} 次播放", UiText.FormatCount(target.PlayCount))
            : L.T("正在获取歌单信息…");
    }

    protected override async Task LoadCoreAsync()
    {
        var target = _target ?? throw new InvalidOperationException(L.T("未指定要打开的歌单。"));

        var detail = target.IsDaily
            ? await _catalog.GetDailyMixAsync()
            : await _catalog.GetPlaylistAsync(target.Id);

        DisplayTitle = target.IsDaily
            ? detail.Title
            : target.ChartKind is { } chartKind
                ? _catalog.ChartDefinitions
                    .FirstOrDefault(chart => chart.Kind == chartKind)?.Title ?? target.Title
                : detail.Title;
        CoverUrl = target.IsDaily || string.IsNullOrWhiteSpace(detail.CoverUrl)
            ? target.CoverUrl
            : detail.CoverUrl;
        Creator = string.IsNullOrWhiteSpace(detail.Creator) ? target.Creator : detail.Creator;
        Description = target.IsDaily
            ? detail.Description
            : string.IsNullOrWhiteSpace(detail.Description)
                ? target.Description
                : detail.Description;

        var totalText = detail.IsTruncated
            ? L.F("共 {0} 首 · 已加载前 {1} 首", detail.TotalTrackCount, detail.Songs.Count)
            : L.F("共 {0} 首", detail.Songs.Count);
        MetaText = detail.PlayCount > 0
            ? L.F("{0} 次播放 · {1}", UiText.FormatCount(detail.PlayCount), totalText)
            : totalText;

        Songs.Clear();
        foreach (var song in detail.Songs)
        {
            Songs.Add(song);
        }

        OnPropertyChanged(nameof(HasSongs));
        OnPropertyChanged(nameof(CanLocateCurrentSong));
    }

    protected override void OnDisposed()
    {
        _player.PropertyChanged -= OnPlayerPropertyChanged;
        _favorites.Changed -= OnFavoritesChanged;
        _playlistFavorites.Changed -= OnPlaylistFavoritesChanged;
        base.OnDisposed();
    }

    private void OnFavoritesChanged(object? sender, EventArgs e) =>
        OnPropertyChanged(nameof(FavoriteSongs));

    private void OnPlaylistFavoritesChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(IsPlaylistFavorite));
        OnPropertyChanged(nameof(PlaylistFavoriteActionText));
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.CurrentSong))
        {
            OnPropertyChanged(nameof(CurrentSongId));
            OnPropertyChanged(nameof(CanLocateCurrentSong));
        }
        else if (e.PropertyName == nameof(PlayerViewModel.IsPlaying))
        {
            OnPropertyChanged(nameof(IsPlaying));
        }
    }

    [RelayCommand]
    private async Task PlayAllAsync()
    {
        if (Songs.Count > 0)
        {
            await _player.PlaySongsAsync(Songs, 0);
        }
    }

    [RelayCommand]
    private async Task PlaySongAsync(Song? song)
    {
        if (song is null)
        {
            return;
        }

        var index = -1;
        for (var i = 0; i < Songs.Count; i++)
        {
            if (Songs[i].Id == song.Id)
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            await _player.PlaySongsAsync(Songs, index);
        }
    }

    [RelayCommand]
    private async Task TogglePlaylistFavoriteAsync()
    {
        if (_target is not { Id: > 0 } target)
        {
            return;
        }

        var favorite = new FavoritePlaylist(
            target.Id,
            string.IsNullOrWhiteSpace(DisplayTitle) ? target.Title : DisplayTitle,
            string.IsNullOrWhiteSpace(CoverUrl) ? target.CoverUrl : CoverUrl,
            string.IsNullOrWhiteSpace(Creator) ? target.Creator : Creator,
            string.IsNullOrWhiteSpace(Description) ? target.Description : Description,
            target.PlayCount,
            target.ChartKind);

        try
        {
            var isFavorite = await _playlistFavorites.ToggleAsync(favorite);
            OnPropertyChanged(nameof(IsPlaylistFavorite));
            OnPropertyChanged(nameof(PlaylistFavoriteActionText));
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
    private async Task DownloadSongAsync(Song? song)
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
    private async Task DownloadAllAsync()
    {
        if (Songs.Count == 0)
        {
            return;
        }

        try
        {
            await _downloads.EnqueueRangeAsync(Songs.ToArray(), _settings.Current.DownloadQuality);
            _toast.Show(L.F("已将 {0} 首歌曲加入下载队列", Songs.Count));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("批量下载失败：{0}", exception.Message), true);
        }
    }
}