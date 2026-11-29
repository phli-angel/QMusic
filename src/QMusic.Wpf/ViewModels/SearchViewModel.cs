using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class SearchViewModel : PageViewModel
{
    private const int SongPageSize = 30;
    private const int PlaylistPageSize = 12;

    private readonly IMusicCatalogService _catalog;
    private readonly NavigationService _navigation;
    private readonly PlayerViewModel _player;
    private readonly IDownloadManager _downloads;
    private readonly IAppSettingsService _settings;
    private readonly IFavoritesService _favorites;
    private readonly IPlaylistFavoritesService _playlistFavorites;
    private readonly ToastService _toast;

    private string _activeQuery = string.Empty;
    private int _pageRequestVersion;

    public SearchViewModel(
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
    }

    public override string Title => L.T("搜索");

    public IReadOnlyList<Song> FavoriteSongs => _favorites.Songs;

    public IReadOnlyList<FavoritePlaylist> FavoritePlaylists => _playlistFavorites.Playlists;

    public ObservableCollection<Song> Songs { get; } = [];

    public ObservableCollection<PlaylistSummary> Playlists { get; } = [];

    [ObservableProperty]
    private string _queryText = string.Empty;

    [ObservableProperty]
    private string _resultSummary = string.Empty;

    [ObservableProperty]
    private bool _isSongsTab = true;

    [ObservableProperty]
    private bool _isPageLoading;

    [ObservableProperty]
    private int _songPage = 1;

    [ObservableProperty]
    private int _songTotalPages = 1;

    [ObservableProperty]
    private int _songTotalCount;

    [ObservableProperty]
    private int _playlistPage = 1;

    [ObservableProperty]
    private int _playlistTotalPages = 1;

    [ObservableProperty]
    private int _playlistTotalCount;

    public bool IsPlaylistsTab => !IsSongsTab;

    public bool HasSongs => Songs.Count > 0;

    public bool HasPlaylists => Playlists.Count > 0;

    public bool IsEmptyResult => SongTotalCount == 0 && PlaylistTotalCount == 0;

    public bool ShowSongsPager => SongTotalPages > 1;

    public bool ShowPlaylistsPager => PlaylistTotalPages > 1;

    public bool IsPagerEnabled => !IsPageLoading;

    public bool CanGoPreviousSongPage => SongPage > 1;

    public bool CanGoNextSongPage => SongPage < SongTotalPages;

    public bool CanGoPreviousPlaylistPage => PlaylistPage > 1;

    public bool CanGoNextPlaylistPage => PlaylistPage < PlaylistTotalPages;

    public string SongPageText =>
        L.F("第 {0} / {1} 页", SongPage, Math.Max(1, SongTotalPages));

    public string PlaylistPageText =>
        L.F("第 {0} / {1} 页", PlaylistPage, Math.Max(1, PlaylistTotalPages));

    partial void OnIsSongsTabChanged(bool value) =>
        OnPropertyChanged(nameof(IsPlaylistsTab));

    partial void OnIsPageLoadingChanged(bool value) =>
        OnPropertyChanged(nameof(IsPagerEnabled));

    partial void OnSongPageChanged(int value)
    {
        OnPropertyChanged(nameof(CanGoPreviousSongPage));
        OnPropertyChanged(nameof(CanGoNextSongPage));
        OnPropertyChanged(nameof(SongPageText));
    }

    partial void OnSongTotalPagesChanged(int value)
    {
        OnPropertyChanged(nameof(ShowSongsPager));
        OnPropertyChanged(nameof(CanGoPreviousSongPage));
        OnPropertyChanged(nameof(CanGoNextSongPage));
        OnPropertyChanged(nameof(SongPageText));
    }

    partial void OnPlaylistPageChanged(int value)
    {
        OnPropertyChanged(nameof(CanGoPreviousPlaylistPage));
        OnPropertyChanged(nameof(CanGoNextPlaylistPage));
        OnPropertyChanged(nameof(PlaylistPageText));
    }

    partial void OnPlaylistTotalPagesChanged(int value)
    {
        OnPropertyChanged(nameof(ShowPlaylistsPager));
        OnPropertyChanged(nameof(CanGoPreviousPlaylistPage));
        OnPropertyChanged(nameof(CanGoNextPlaylistPage));
        OnPropertyChanged(nameof(PlaylistPageText));
    }

    public void Prepare(string query)
    {
        QueryText = query;
    }

    protected override async Task LoadCoreAsync()
    {
        var query = QueryText.Trim();
        _activeQuery = query;
        Songs.Clear();
        Playlists.Clear();
        SongPage = 1;
        PlaylistPage = 1;
        SongTotalPages = 1;
        PlaylistTotalPages = 1;
        SongTotalCount = 0;
        PlaylistTotalCount = 0;
        ResultSummary = string.Empty;

        if (query.Length == 0)
        {
            ResultSummary = L.T("输入关键词，搜索音乐和歌单。");
            NotifyResultState();
            return;
        }

        await FetchResultsAsync(1, 1, reportErrors: true);
    }

    [RelayCommand]
    private async Task SearchAgainAsync()
    {
        if (string.IsNullOrWhiteSpace(QueryText))
        {
            _toast.Show(L.T("请输入搜索关键词。"), true);
            return;
        }

        await LoadAsync(force: true);
    }

    [RelayCommand]
    private void SelectSongsTab() => IsSongsTab = true;

    [RelayCommand]
    private void SelectPlaylistsTab() => IsSongsTab = false;

    [RelayCommand]
    private Task PreviousSongPageAsync() => ChangeSongPageAsync(-1);

    [RelayCommand]
    private Task NextSongPageAsync() => ChangeSongPageAsync(1);

    [RelayCommand]
    private Task PreviousPlaylistPageAsync() => ChangePlaylistPageAsync(-1);

    [RelayCommand]
    private Task NextPlaylistPageAsync() => ChangePlaylistPageAsync(1);

    [RelayCommand]
    private async Task OpenPlaylistAsync(PlaylistSummary? playlist)
    {
        if (playlist is not null)
        {
            await _navigation.GoPlaylistAsync(PlaylistNavigationTarget.From(playlist));
        }
    }

    [RelayCommand]
    private async Task PlaySongAsync(Song? song)
    {
        if (song is null)
        {
            return;
        }

        var index = IndexOf(song);
        if (index >= 0)
        {
            await _player.PlaySongsAsync(Songs, index);
        }
    }

    [RelayCommand]
    private async Task TogglePlaylistFavoriteAsync(object? item)
    {
        var playlist = item switch
        {
            PlaylistSummary summary => FavoritePlaylist.From(summary),
            FavoritePlaylist favorite => favorite,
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

    private async Task ChangeSongPageAsync(int delta)
    {
        if (IsPageLoading || string.IsNullOrWhiteSpace(_activeQuery))
        {
            return;
        }

        var target = Math.Clamp(SongPage + delta, 1, SongTotalPages);
        if (target == SongPage)
        {
            return;
        }

        await FetchResultsAsync(target, PlaylistPage, reportErrors: false);
    }

    private async Task ChangePlaylistPageAsync(int delta)
    {
        if (IsPageLoading || string.IsNullOrWhiteSpace(_activeQuery))
        {
            return;
        }

        var target = Math.Clamp(PlaylistPage + delta, 1, PlaylistTotalPages);
        if (target == PlaylistPage)
        {
            return;
        }

        await FetchResultsAsync(SongPage, target, reportErrors: false);
    }

    private async Task FetchResultsAsync(int songPage, int playlistPage, bool reportErrors)
    {
        var query = _activeQuery;
        var requestVersion = ++_pageRequestVersion;
        IsPageLoading = true;

        try
        {
            var results = await _catalog.SearchAsync(
                query,
                (songPage - 1) * SongPageSize,
                SongPageSize,
                (playlistPage - 1) * PlaylistPageSize,
                PlaylistPageSize);

            if (requestVersion != _pageRequestVersion ||
                !string.Equals(query, _activeQuery, StringComparison.Ordinal))
            {
                return;
            }

            Replace(Songs, results.Songs);
            Replace(Playlists, results.Playlists);

            SongTotalCount = results.TotalSongCount;
            PlaylistTotalCount = results.TotalPlaylistCount;
            SongTotalPages = Math.Max(1, (SongTotalCount + SongPageSize - 1) / SongPageSize);
            PlaylistTotalPages = Math.Max(
                1,
                (PlaylistTotalCount + PlaylistPageSize - 1) / PlaylistPageSize);
            SongPage = Math.Clamp(songPage, 1, SongTotalPages);
            PlaylistPage = Math.Clamp(playlistPage, 1, PlaylistTotalPages);

            ResultSummary = L.F(
                "“{0}” 的搜索结果 · {1} 首单曲 · {2} 个歌单",
                query,
                SongTotalCount,
                PlaylistTotalCount);
            NotifyResultState();
        }
        catch (Exception) when (!reportErrors)
        {
            _toast.Show(L.T("加载失败，请稍后重试。"), true);
        }
        finally
        {
            if (requestVersion == _pageRequestVersion)
            {
                IsPageLoading = false;
            }
        }
    }

    private static void Replace<T>(ObservableCollection<T> target, IReadOnlyList<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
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

    private int IndexOf(Song song)
    {
        for (var index = 0; index < Songs.Count; index++)
        {
            if (Songs[index].Id == song.Id)
            {
                return index;
            }
        }

        return -1;
    }

    private void NotifyResultState()
    {
        OnPropertyChanged(nameof(HasSongs));
        OnPropertyChanged(nameof(HasPlaylists));
        OnPropertyChanged(nameof(IsEmptyResult));
    }
}