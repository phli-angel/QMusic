using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class NowPlayingViewModel : ObservableObject, IDisposable
{
    private readonly IMusicCatalogService _catalog;
    private readonly ToastService _toast;
    private CancellationTokenSource? _lyricsCts;
    private long? _lyricsLoadedSongId;
    private long? _lyricsLoadingSongId;
    private bool _lyricsLoadFailed;
    private int _lyricsVersion;

    public NowPlayingViewModel(
        PlayerViewModel player,
        IMusicCatalogService catalog,
        ToastService toast,
        ThemeService theme)
    {
        Player = player;
        _catalog = catalog;
        _toast = toast;
        Theme = theme;
        Player.PropertyChanged += OnPlayerPropertyChanged;
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
    }

    public PlayerViewModel Player { get; }

    public ThemeService Theme { get; }

    public ObservableCollection<LyricLineViewModel> Lyrics { get; } = [];

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private int _currentLyricIndex = -1;

    [ObservableProperty]
    private bool _isLoadingLyrics;

    [ObservableProperty]
    private string _lyricsMessage = string.Empty;

    public bool HasLyrics => Lyrics.Count > 0;

    public string CurrentLineText
    {
        get
        {
            if (CurrentLyricIndex >= 0 && CurrentLyricIndex < Lyrics.Count)
            {
                return Lyrics[CurrentLyricIndex].Text;
            }

            if (IsLoadingLyrics)
            {
                return L.T("正在获取歌词…");
            }

            if (HasLyrics)
            {
                return Lyrics[0].Text;
            }

            return string.IsNullOrWhiteSpace(LyricsMessage) ? "♪" : LyricsMessage;
        }
    }

    partial void OnCurrentLyricIndexChanged(int value) => NotifyCurrentLineChanged();

    partial void OnIsLoadingLyricsChanged(bool value) => NotifyCurrentLineChanged();

    partial void OnLyricsMessageChanged(string value) => NotifyCurrentLineChanged();

    [RelayCommand]
    private async Task ToggleAsync()
    {
        if (IsOpen)
        {
            IsOpen = false;
            return;
        }

        if (Player.CurrentSong is null)
        {
            _toast.Show(L.T("先播放一首歌曲，再打开歌曲播放页。"), true);
            return;
        }

        Player.IsQueueOpen = false;
        IsOpen = true;
        UpdateCurrentLyric();

        if (_lyricsLoadedSongId != Player.CurrentSong.Id)
        {
            await LoadLyricsAsync(Player.CurrentSong);
        }
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private void SeekToLyric(LyricLineViewModel? line)
    {
        if (line is null)
        {
            return;
        }

        var index = Lyrics.IndexOf(line);
        if (index >= 0)
        {
            CurrentLyricIndex = index;
        }

        Player.PositionSeconds = line.Seconds;
    }

    [RelayCommand]
    private async Task ReloadLyricsAsync()
    {
        if (Player.CurrentSong is { } song)
        {
            await LoadLyricsAsync(song, force: true);
        }
    }

    public void Dispose()
    {
        Player.PropertyChanged -= OnPlayerPropertyChanged;
        LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
        _lyricsCts?.Cancel();
        _lyricsCts?.Dispose();
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.CurrentSong))
        {
            ResetLyricsForSongChange();
        }
        else if (e.PropertyName == nameof(PlayerViewModel.PositionSeconds))
        {
            UpdateCurrentLyric();
        }
    }

    private void ResetLyricsForSongChange()
    {
        _lyricsCts?.Cancel();
        _lyricsVersion++;
        _lyricsLoadedSongId = null;
        _lyricsLoadingSongId = null;
        _lyricsLoadFailed = false;
        IsLoadingLyrics = false;
        CurrentLyricIndex = -1;
        LyricsMessage = string.Empty;
        Lyrics.Clear();
        OnPropertyChanged(nameof(HasLyrics));
        NotifyCurrentLineChanged();

        if (Player.CurrentSong is { } song)
        {
            _ = LoadLyricsAsync(song);
        }
    }

    private async Task LoadLyricsAsync(Song song, bool force = false)
    {
        if (!force &&
            (_lyricsLoadedSongId == song.Id || _lyricsLoadingSongId == song.Id))
        {
            return;
        }

        _lyricsCts?.Cancel();
        _lyricsCts?.Dispose();
        _lyricsCts = new CancellationTokenSource();
        var cancellation = _lyricsCts;
        var version = ++_lyricsVersion;
        _lyricsLoadingSongId = song.Id;

        IsLoadingLyrics = true;
        _lyricsLoadFailed = false;
        LyricsMessage = L.T("正在获取歌词…");

        try
        {
            var document = await _catalog.GetLyricsAsync(song.Id, cancellation.Token);
            if (version != _lyricsVersion || cancellation.IsCancellationRequested)
            {
                return;
            }

            _lyricsLoadedSongId = song.Id;
            _lyricsLoadFailed = false;
            Lyrics.Clear();
            foreach (var line in document.Lines)
            {
                Lyrics.Add(new LyricLineViewModel(line));
            }

            OnPropertyChanged(nameof(HasLyrics));
            LyricsMessage = document.HasLyrics
                ? string.Empty
                : L.T("暂无歌词，静享此刻的音乐");
            UpdateCurrentLyric();
            NotifyCurrentLineChanged();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            if (version == _lyricsVersion)
            {
                _lyricsLoadedSongId = null;
                _lyricsLoadFailed = true;
                Lyrics.Clear();
                OnPropertyChanged(nameof(HasLyrics));
                LyricsMessage = L.T("歌词加载失败，请点击重试。");
                NotifyCurrentLineChanged();
            }
        }
        finally
        {
            if (version == _lyricsVersion)
            {
                IsLoadingLyrics = false;
                _lyricsLoadingSongId = null;
            }
        }
    }

    private void NotifyCurrentLineChanged() =>
        OnPropertyChanged(nameof(CurrentLineText));

    private void OnLanguageChanged(object? sender, string language)
    {
        if (IsLoadingLyrics)
        {
            LyricsMessage = L.T("正在获取歌词…");
        }
        else if (!HasLyrics)
        {
            LyricsMessage = _lyricsLoadFailed
                ? L.T("歌词加载失败，请点击重试。")
                : _lyricsLoadedSongId is not null
                    ? L.T("暂无歌词，静享此刻的音乐")
                    : string.Empty;
        }

        NotifyCurrentLineChanged();
    }

    private void UpdateCurrentLyric()
    {
        if (!HasLyrics)
        {
            if (CurrentLyricIndex != -1)
            {
                CurrentLyricIndex = -1;
            }

            return;
        }

        var position = Player.PositionSeconds;
        var low = 0;
        var high = Lyrics.Count - 1;
        var activeIndex = -1;

        while (low <= high)
        {
            var middle = low + (high - low) / 2;
            if (Lyrics[middle].Seconds <= position)
            {
                activeIndex = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        if (CurrentLyricIndex != activeIndex)
        {
            CurrentLyricIndex = activeIndex;
        }
    }
}