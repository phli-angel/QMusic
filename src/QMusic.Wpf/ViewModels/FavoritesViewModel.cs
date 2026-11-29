using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class FavoritesViewModel : PageViewModel
{
    private readonly IFavoritesService _favorites;
    private readonly IPlaylistFavoritesService _playlistFavorites;
    private readonly NavigationService _navigation;
    private readonly PlayerViewModel _player;
    private readonly IDownloadManager _downloads;
    private readonly IAppSettingsService _settings;
    private readonly ToastService _toast;

    public FavoritesViewModel(
        IFavoritesService favorites,
        IPlaylistFavoritesService playlistFavorites,
        NavigationService navigation,
        PlayerViewModel player,
        IDownloadManager downloads,
        IAppSettingsService settings,
        ToastService toast)
    {
        _favorites = favorites;
        _playlistFavorites = playlistFavorites;
        _navigation = navigation;
        _player = player;
        _downloads = downloads;
        _settings = settings;
        _toast = toast;

        _favorites.Changed += OnFavoritesChanged;
        _playlistFavorites.Changed += OnPlaylistFavoritesChanged;
        _player.PropertyChanged += OnPlayerPropertyChanged;
    }

    public override string Title => L.T("我喜欢的音乐");

    public ObservableCollection<Song> Songs { get; } = [];

    public ObservableCollection<FavoritePlaylist> Playlists { get; } = [];

    public IReadOnlyList<Song> FavoriteSongs => _favorites.Songs;

    public IReadOnlyList<FavoritePlaylist> FavoritePlaylists => _playlistFavorites.Playlists;

    public string CountText => L.F("共 {0} 首", Songs.Count);

    public string PlaylistCountText => L.F("共 {0} 个歌单", Playlists.Count);

    public bool HasSongs => Songs.Count > 0;

    public bool HasPlaylists => Playlists.Count > 0;

    public long CurrentSongId => _player.CurrentSong?.Id ?? 0;

    public bool IsPlaying => _player.IsPlaying;

    protected override Task LoadCoreAsync()
    {
        Refresh();
        RefreshPlaylists();
        return Task.CompletedTask;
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
    private async Task OpenPlaylistAsync(FavoritePlaylist? playlist)
    {
        if (playlist is null)
        {
            return;
        }

        await _navigation.GoPlaylistAsync(new PlaylistNavigationTarget(
            playlist.Id,
            playlist.Title,
            playlist.CoverUrl,
            playlist.Creator,
            playlist.Description,
            playlist.PlayCount,
            ChartKind: playlist.ChartKind));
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

        var index = IndexOf(song);
        if (index >= 0)
        {
            await _player.PlaySongsAsync(Songs, index);
        }
    }

    [RelayCommand]
    private async Task RemoveFavoriteAsync(Song? song)
    {
        if (song is null || !_favorites.IsFavorite(song.Id))
        {
            return;
        }

        try
        {
            await _favorites.ToggleAsync(song);
            _toast.Show(L.T("已取消喜欢"));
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

    protected override void OnDisposed()
    {
        _favorites.Changed -= OnFavoritesChanged;
        _playlistFavorites.Changed -= OnPlaylistFavoritesChanged;
        _player.PropertyChanged -= OnPlayerPropertyChanged;
        base.OnDisposed();
    }

    private void OnFavoritesChanged(object? sender, EventArgs e) => Refresh();

    private void OnPlaylistFavoritesChanged(object? sender, EventArgs e) => RefreshPlaylists();

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.CurrentSong))
        {
            OnPropertyChanged(nameof(CurrentSongId));
        }
        else if (e.PropertyName == nameof(PlayerViewModel.IsPlaying))
        {
            OnPropertyChanged(nameof(IsPlaying));
        }
    }

    private void Refresh()
    {
        Songs.Clear();
        foreach (var song in _favorites.Songs)
        {
            Songs.Add(song);
        }

        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(HasSongs));
        OnPropertyChanged(nameof(FavoriteSongs));
    }

    private void RefreshPlaylists()
    {
        Playlists.Clear();
        foreach (var playlist in _playlistFavorites.Playlists)
        {
            Playlists.Add(playlist);
        }

        OnPropertyChanged(nameof(PlaylistCountText));
        OnPropertyChanged(nameof(HasPlaylists));
        OnPropertyChanged(nameof(FavoritePlaylists));
    }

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
}