using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Application.Models;
using QMusic.Domain.Downloads;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class PlayerViewModel : ObservableObject
{
    private readonly IMusicCatalogService _catalog;
    private readonly IMediaCacheService _mediaCache;
    private readonly IPlaybackEngine _engine;
    private readonly ToastService _toast;
    private readonly IAppSettingsService _settings;
    private readonly IFavoritesService _favorites;
    private readonly ObservableCollection<Song> _queue = [];
    private readonly HashSet<long> _playedQueueSongIds = [];

    private int _currentQueueIndex = -1;
    private int _loadVersion;
    private int _queueVersion;
    private bool _syncingPosition;
    private bool _isPrimingRandom;
    private bool _isContinuingRandom;
    private bool _isPreparingCurrent;
    private bool _playWhenReady;
    private int _prefetchedNextIndex = -1;
    private int _prefetchQueueVersion = -1;
    private long _prefetchSongId;
    private Task<string?>? _prefetchTask;
    private CancellationTokenSource? _prefetchCts;
    private CancellationTokenSource? _loadCts;
    private CancellationTokenSource? _volumeSaveCts;
    private double _volume;
    private bool _isMuted;

    public PlayerViewModel(
        IMusicCatalogService catalog,
        IMediaCacheService mediaCache,
        IPlaybackEngine engine,
        ToastService toast,
        IAppSettingsService settings,
        IFavoritesService favorites)
    {
        _catalog = catalog;
        _mediaCache = mediaCache;
        _engine = engine;
        _toast = toast;
        _settings = settings;
        _favorites = favorites;

        _volume = Math.Clamp(settings.Current.Volume, 0d, 1d);
        _engine.Volume = _volume;
        _engine.IsMuted = _isMuted;

        Queue = new ReadOnlyObservableCollection<Song>(_queue);
        _queue.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(QueueCount));
            OnPropertyChanged(nameof(HasQueue));
        };

        _engine.MediaOpened += OnMediaOpened;
        _engine.MediaEnded += OnMediaEnded;
        _engine.MediaFailed += OnMediaFailed;
        _engine.PositionChanged += OnPositionChanged;
        _engine.BufferingStarted += (_, _) => IsBuffering = true;
        _engine.BufferingEnded += (_, _) => IsBuffering = false;
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        _favorites.Changed += OnFavoritesChanged;
    }

    [ObservableProperty]
    private Song? _currentSong;

    [ObservableProperty]
    private MvClip? _currentMv;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isBuffering;

    [ObservableProperty]
    private bool _isVideoMode;

    [ObservableProperty]
    private bool _isQueueOpen;

    [ObservableProperty]
    private PlaybackMode _playMode = PlaybackMode.Shuffle;

    [ObservableProperty]
    private bool _isCurrentFavorite;

    [ObservableProperty]
    private double _durationSeconds;

    [ObservableProperty]
    private string _loadingMessage = string.Empty;

    private double _positionSeconds;

    public double PositionSeconds
    {
        get => _positionSeconds;
        set
        {
            if (!SetProperty(ref _positionSeconds, value))
            {
                return;
            }

            if (!_syncingPosition && _engine.IsReady && !double.IsNaN(value))
            {
                _engine.Position = TimeSpan.FromSeconds(Math.Max(0, value));
            }
        }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            var normalized = Math.Clamp(value, 0d, 1d);
            if (!SetProperty(ref _volume, normalized))
            {
                return;
            }

            _engine.Volume = normalized;
            if (normalized > 0 && IsMuted)
            {
                IsMuted = false;
            }

            ScheduleVolumeSave(normalized);
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            if (!SetProperty(ref _isMuted, value))
            {
                return;
            }

            _engine.IsMuted = value;
        }
    }

    public ReadOnlyObservableCollection<Song> Queue { get; }

    public int QueueCount => Queue.Count;

    public bool HasQueue => Queue.Count > 0;

    public bool HasCurrentSong => CurrentSong is not null;

    public string PlayModeText => UiText.PlaybackModeLabel(PlayMode);

    public string FavoriteActionText => IsCurrentFavorite ? L.T("取消喜欢") : L.T("喜欢");

    public string DisplayTitle => CurrentSong?.Title ?? L.T("选择一首喜欢的音乐");

    public string DisplayArtist => CurrentSong?.Artist ?? L.T("让好音乐陪你度过此刻");

    public string BackdropUrl => BuildBackdropUrl(CurrentSong?.CoverUrl);

    private static string BuildBackdropUrl(string? coverUrl)
    {
        if (string.IsNullOrWhiteSpace(coverUrl))
        {
            return string.Empty;
        }

        if (!coverUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return coverUrl;
        }

        if (coverUrl.Contains("param=", StringComparison.OrdinalIgnoreCase))
        {
            return coverUrl;
        }

        var separator = coverUrl.Contains('?') ? '&' : '?';
        return $"{coverUrl}{separator}param=1600y900";
    }

    partial void OnPlayModeChanged(PlaybackMode value)
    {
        OnPropertyChanged(nameof(PlayModeText));
        _playedQueueSongIds.Clear();
        if (CurrentSong is not null)
        {
            _playedQueueSongIds.Add(CurrentSong.Id);
        }

        SchedulePrefetchNext();
    }

    partial void OnCurrentSongChanged(Song? value)
    {
        OnPropertyChanged(nameof(HasCurrentSong));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(DisplayArtist));
        OnPropertyChanged(nameof(BackdropUrl));
        IsCurrentFavorite = value is not null && _favorites.IsFavorite(value.Id);
    }

    partial void OnIsCurrentFavoriteChanged(bool value) =>
        OnPropertyChanged(nameof(FavoriteActionText));

    public async Task PlaySongsAsync(IReadOnlyList<Song> songs, int startIndex)
    {
        if (songs.Count == 0)
        {
            return;
        }

        CancelPrefetch();
        _queueVersion++;
        _playedQueueSongIds.Clear();
        _queue.Clear();
        foreach (var song in songs)
        {
            _queue.Add(song);
        }

        await PlayQueueIndexAsync(Math.Clamp(startIndex, 0, songs.Count - 1));
    }

    public async Task PrimeRandomPlaybackAsync()
    {
        if (_isPrimingRandom || CurrentSong is not null || _queue.Count > 0)
        {
            return;
        }

        _isPrimingRandom = true;
        try
        {
            var pool = await _catalog.GetDiscoverySongsAsync(80);
            if (CurrentSong is not null || _queue.Count > 0)
            {
                return;
            }

            var songs = ShuffleSongs(pool)
                .GroupBy(song => song.Id)
                .Select(group => group.First())
                .Take(2)
                .ToArray();

            if (songs.Length == 0)
            {
                return;
            }

            _queueVersion++;
            _playedQueueSongIds.Clear();
            _queue.Clear();
            foreach (var song in songs)
            {
                _queue.Add(song);
            }

            _currentQueueIndex = 0;
            _playedQueueSongIds.Add(songs[0].Id);
            CurrentSong = songs[0];
            DurationSeconds = songs[0].Duration.TotalSeconds;
            SetPositionSilently(0);
            IsVideoMode = false;
            CurrentMv = null;
            IsPlaying = false;
            IsLoading = false;
            IsBuffering = false;
            LoadingMessage = string.Empty;
            _engine.Stop();
            _engine.Clear();
            await PrepareCurrentSongAsync();
        }
        catch (Exception)
        {
        }
        finally
        {
            _isPrimingRandom = false;
        }
    }

    private async Task PrepareCurrentSongAsync()
    {
        var song = CurrentSong;
        if (song is null)
        {
            return;
        }

        var version = BeginLoad(out var cancellationToken);
        _isPreparingCurrent = true;
        _playWhenReady = false;
        IsVideoMode = false;
        CurrentMv = null;
        IsPlaying = false;
        IsLoading = true;
        IsBuffering = false;
        LoadingMessage = L.T("正在缓冲音乐…");

        try
        {
            var progress = new Progress<MediaCacheProgress>(value =>
            {
                if (version == _loadVersion)
                {
                    IsLoading = true;
                    LoadingMessage = BuildLoadingMessage(L.T("正在缓冲音乐"), value);
                }
            });

            var localPath = await DownloadSongAudioAsync(song, progress, cancellationToken);
            if (version != _loadVersion)
            {
                return;
            }

            if (localPath is null)
            {
                IsLoading = false;
                LoadingMessage = string.Empty;
                _toast.Show(L.T("该歌曲暂无可用音源，可能受版权限制。"), true);
                return;
            }

            LoadingMessage = L.T("正在打开音源…");
            _engine.Load(new Uri(localPath, UriKind.Absolute));
            IsLoading = false;
            IsBuffering = false;
            LoadingMessage = string.Empty;
            _isPreparingCurrent = false;
            SchedulePrefetchNext();

            if (_playWhenReady)
            {
                _playWhenReady = false;
                _engine.Play();
                IsPlaying = true;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (version == _loadVersion)
            {
                IsLoading = false;
                IsPlaying = false;
                LoadingMessage = string.Empty;
                _toast.Show(L.F("播放失败：{0}", exception.Message), true);
            }
        }
        finally
        {
            if (version == _loadVersion)
            {
                _isPreparingCurrent = false;
                _playWhenReady = false;
            }
        }
    }

    public async Task PlayLocalFileAsync(Song song, string filePath)
    {
        if (!File.Exists(filePath))
        {
            _toast.Show(L.T("本地文件不存在。"), true);
            return;
        }

        BeginLoad(out _);
        CancelPrefetch();
        _queueVersion++;
        _playedQueueSongIds.Clear();
        _queue.Clear();
        _queue.Add(song);
        _playedQueueSongIds.Add(song.Id);
        _currentQueueIndex = 0;
        IsVideoMode = false;
        CurrentMv = null;
        CurrentSong = song;
        DurationSeconds = song.Duration.TotalSeconds;
        SetPositionSilently(0);
        IsLoading = true;
        IsPlaying = false;
        IsBuffering = false;
        LoadingMessage = L.T("正在打开本地文件…");
        _engine.Stop();

        try
        {
            _engine.Load(new Uri(filePath, UriKind.Absolute));
            _engine.Play();
            IsPlaying = true;
        }
        catch (Exception exception)
        {
            IsLoading = false;
            LoadingMessage = string.Empty;
            _toast.Show(L.F("无法播放本地文件：{0}", exception.Message), true);
        }

        await Task.CompletedTask;
    }

    public async Task PlayMvAsync(MvClip mv)
    {
        CancelPrefetch();
        _queueVersion++;
        var version = BeginLoad(out var cancellationToken);
        IsQueueOpen = false;
        IsVideoMode = true;
        CurrentMv = mv;
        IsLoading = true;
        IsPlaying = false;
        IsBuffering = false;
        LoadingMessage = L.T("正在解析 MV 播放源…");
        DurationSeconds = mv.Duration.TotalSeconds;
        SetPositionSilently(0);
        _engine.Stop();
        _engine.Clear();

        try
        {
            var cacheKey = $"mv-{mv.Id}";
            var localPath = _mediaCache.FindCached(cacheKey, ".mp4");

            if (localPath is null)
            {
                var sources = await _catalog.GetMvSourcesAsync(mv.Id, cancellationToken);
                if (version != _loadVersion)
                {
                    return;
                }

                var selected = sources
                    .Where(source => !source.Url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(source => Math.Abs(source.Height - 480))
                    .ThenByDescending(source => source.Height)
                    .FirstOrDefault();

                if (selected is null)
                {
                    throw new InvalidOperationException(L.T("该 MV 暂无可用播放源。"));
                }

                LoadingMessage = L.T("正在缓冲 MV…");
                var progress = new Progress<MediaCacheProgress>(value =>
                {
                    if (version == _loadVersion)
                    {
                        IsLoading = true;
                        LoadingMessage = BuildLoadingMessage(L.T("正在缓冲 MV"), value);
                    }
                });

                localPath = await _mediaCache.GetOrDownloadAsync(
                    selected.Url,
                    cacheKey,
                    ".mp4",
                    progress,
                    cancellationToken);
            }

            if (version != _loadVersion)
            {
                return;
            }

            LoadingMessage = L.T("正在打开 MV…");
            _engine.Load(new Uri(localPath, UriKind.Absolute));
            _engine.Play();
            IsPlaying = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (version != _loadVersion)
            {
                return;
            }

            IsLoading = false;
            IsPlaying = false;
            IsVideoMode = false;
            CurrentMv = null;
            LoadingMessage = string.Empty;
            _toast.Show(L.F("MV 播放失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private async Task TogglePlayPauseAsync()
    {
        if (IsLoading)
        {
            if (_isPreparingCurrent && !IsVideoMode && CurrentSong is not null)
            {
                _playWhenReady = true;
            }

            return;
        }

        if (!IsVideoMode && CurrentSong is not null && !_engine.IsReady)
        {
            if (_currentQueueIndex >= 0 && _currentQueueIndex < _queue.Count)
            {
                await PlayQueueIndexAsync(_currentQueueIndex);
            }

            return;
        }

        if (!IsVideoMode && CurrentSong is null)
        {
            if (_queue.Count > 0)
            {
                await PlayQueueIndexAsync(0);
            }

            return;
        }

        if (IsPlaying)
        {
            _engine.Pause();
            IsPlaying = false;
            return;
        }

        if (_engine.IsReady &&
            _engine.Duration > TimeSpan.Zero &&
            _engine.Position >= _engine.Duration - TimeSpan.FromMilliseconds(400))
        {
            _engine.Position = TimeSpan.Zero;
        }

        _engine.Play();
        IsPlaying = true;
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        if (IsVideoMode || _queue.Count == 0)
        {
            return;
        }

        var nextIndex = TakePrefetchedNextIndex();
        if (nextIndex < 0)
        {
            nextIndex = GetNextIndex();
        }

        if (nextIndex < 0)
        {
            await ContinueWithRandomSongsAsync();
            return;
        }

        await PlayQueueIndexAsync(nextIndex);
    }

    [RelayCommand]
    private async Task PreviousAsync()
    {
        if (IsVideoMode || _queue.Count == 0)
        {
            return;
        }

        if (_engine.Position > TimeSpan.FromSeconds(3))
        {
            _engine.Position = TimeSpan.Zero;
            SetPositionSilently(0);
            return;
        }

        var previousIndex = GetPreviousIndex();
        await PlayQueueIndexAsync(previousIndex);
    }

    [RelayCommand]
    private void TogglePlayMode()
    {
        PlayMode = PlayMode switch
        {
            PlaybackMode.ListLoop => PlaybackMode.RepeatOne,
            PlaybackMode.RepeatOne => PlaybackMode.Shuffle,
            _ => PlaybackMode.ListLoop
        };

        _toast.Show(L.F("已切换为{0}", PlayModeText));
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync()
    {
        if (CurrentSong is not { } song)
        {
            return;
        }

        try
        {
            var isFavorite = await _favorites.ToggleAsync(song);
            IsCurrentFavorite = isFavorite;
            _toast.Show(isFavorite ? L.T("已喜欢这首歌") : L.T("已取消喜欢"));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("收藏失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private void ToggleMute() => IsMuted = !IsMuted;

    [RelayCommand]
    private void ToggleQueue() => IsQueueOpen = !IsQueueOpen;

    [RelayCommand]
    private void CloseQueue() => IsQueueOpen = false;

    [RelayCommand]
    private async Task PlayQueueItemAsync(Song? song)
    {
        if (song is null)
        {
            return;
        }

        var index = -1;
        for (var i = 0; i < _queue.Count; i++)
        {
            if (_queue[i].Id == song.Id)
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            await PlayQueueIndexAsync(index);
        }
    }

    [RelayCommand]
    private void ClearQueue()
    {
        CancelPrefetch();
        _queueVersion++;
        _queue.Clear();
        _playedQueueSongIds.Clear();
        _currentQueueIndex = -1;
        OnPropertyChanged(nameof(QueueCount));
        OnPropertyChanged(nameof(HasQueue));
    }

    [RelayCommand]
    private async Task CloseVideoAsync()
    {
        if (!IsVideoMode)
        {
            return;
        }

        _loadCts?.Cancel();
        _loadVersion++;
        _engine.Stop();
        _engine.Clear();
        IsVideoMode = false;
        CurrentMv = null;
        IsLoading = false;
        IsBuffering = false;
        IsPlaying = false;
        LoadingMessage = string.Empty;
        DurationSeconds = CurrentSong?.Duration.TotalSeconds ?? 0;
        SetPositionSilently(0);

        if (CurrentSong is not null &&
            _currentQueueIndex >= 0 &&
            _currentQueueIndex < _queue.Count)
        {
            await PlayQueueIndexAsync(_currentQueueIndex);
        }
    }

    private async Task PlayQueueIndexAsync(int index)
    {
        if (index < 0 || index >= _queue.Count)
        {
            return;
        }

        _currentQueueIndex = index;
        var song = _queue[index];
        _playedQueueSongIds.Add(song.Id);
        var version = BeginLoad(out var cancellationToken);

        IsQueueOpen = false;
        IsVideoMode = false;
        CurrentMv = null;
        CurrentSong = song;
        DurationSeconds = song.Duration.TotalSeconds;
        SetPositionSilently(0);
        IsLoading = true;
        IsPlaying = false;
        IsBuffering = false;
        LoadingMessage = L.T("正在准备音乐…");
        _engine.Stop();

        try
        {
            var usePrefetch =
                _prefetchedNextIndex == index &&
                _prefetchQueueVersion == _queueVersion &&
                _prefetchSongId == song.Id &&
                _prefetchTask is not null;

            if (!usePrefetch)
            {
                CancelPrefetch();
            }

            var cacheKey = $"audio-{song.Id}";
            var localPath = _mediaCache.FindCached(cacheKey, ".mp3");

            if (localPath is null && usePrefetch)
            {
                try
                {
                    localPath = await _prefetchTask!.WaitAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    localPath = null;
                }

                if (version != _loadVersion)
                {
                    return;
                }

                if (localPath is not null && !File.Exists(localPath))
                {
                    localPath = null;
                }
            }

            if (localPath is null)
            {
                LoadingMessage = L.T("正在缓冲音乐…");
                var progress = new Progress<MediaCacheProgress>(value =>
                {
                    if (version == _loadVersion)
                    {
                        IsLoading = true;
                        LoadingMessage = BuildLoadingMessage(L.T("正在缓冲音乐"), value);
                    }
                });

                localPath = await DownloadSongAudioAsync(song, progress, cancellationToken);
                if (version != _loadVersion)
                {
                    return;
                }

                if (localPath is null)
                {
                    IsLoading = false;
                    IsPlaying = false;
                    LoadingMessage = string.Empty;
                    _toast.Show(L.T("该歌曲暂无可用音源，可能受版权限制。"), true);
                    return;
                }
            }

            LoadingMessage = L.T("正在打开音源…");
            _engine.Load(new Uri(localPath, UriKind.Absolute));
            _engine.Play();
            IsPlaying = true;
            SchedulePrefetchNext();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (version != _loadVersion)
            {
                return;
            }

            IsLoading = false;
            IsPlaying = false;
            LoadingMessage = string.Empty;
            _toast.Show(L.F("播放失败：{0}", exception.Message), true);
        }
    }

    private async Task<string?> DownloadSongAudioAsync(
        Song song,
        IProgress<MediaCacheProgress>? progress,
        CancellationToken cancellationToken)
    {
        var cacheKey = $"audio-{song.Id}";
        var localPath = _mediaCache.FindCached(cacheKey, ".mp3");
        if (localPath is not null)
        {
            return localPath;
        }

        var stream = await _catalog.GetAudioStreamAsync(
            song.Id,
            AudioQuality.VeryHigh,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (stream is null || string.IsNullOrWhiteSpace(stream.Url))
        {
            return null;
        }

        return await _mediaCache.GetOrDownloadAsync(
            stream.Url,
            cacheKey,
            ".mp3",
            progress,
            cancellationToken);
    }

    private void SchedulePrefetchNext()
    {
        if (IsVideoMode || _queue.Count <= 1 || CurrentSong is null)
        {
            CancelPrefetch();
            return;
        }

        var nextIndex = ChooseNextIndexForPrefetch();
        if (nextIndex < 0 || nextIndex == _currentQueueIndex)
        {
            CancelPrefetch();
            return;
        }

        var queueVersion = _queueVersion;
        var song = _queue[nextIndex];
        if (_prefetchedNextIndex == nextIndex &&
            _prefetchQueueVersion == queueVersion &&
            _prefetchSongId == song.Id &&
            _prefetchTask is not null)
        {
            return;
        }

        CancelPrefetch();
        var cancellation = new CancellationTokenSource();
        _prefetchCts = cancellation;
        _prefetchedNextIndex = nextIndex;
        _prefetchQueueVersion = queueVersion;
        _prefetchSongId = song.Id;
        _prefetchTask = PrefetchSongAudioAsync(song, cancellation.Token);
        _ = _prefetchTask.ContinueWith(
            _ => cancellation.Dispose(),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private int ChooseNextIndexForPrefetch()
    {
        if (PlayMode == PlaybackMode.RepeatOne || _queue.Count <= 1)
        {
            return -1;
        }

        if (PlayMode == PlaybackMode.Shuffle)
        {
            var candidates = Enumerable.Range(0, _queue.Count)
                .Where(index =>
                    index != _currentQueueIndex &&
                    !_playedQueueSongIds.Contains(_queue[index].Id))
                .ToArray();

            return candidates.Length == 0
                ? -1
                : candidates[Random.Shared.Next(candidates.Length)];
        }

        return (_currentQueueIndex + 1) % _queue.Count;
    }

    private int TakePrefetchedNextIndex()
    {
        if (_prefetchedNextIndex >= 0 &&
            _prefetchQueueVersion == _queueVersion &&
            _prefetchedNextIndex < _queue.Count)
        {
            return _prefetchedNextIndex;
        }

        return -1;
    }

    private async Task<string?> PrefetchSongAudioAsync(
        Song song,
        CancellationToken cancellationToken)
    {
        try
        {
            return await DownloadSongAudioAsync(song, null, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private void CancelPrefetch()
    {
        var cancellation = _prefetchCts;
        _prefetchCts = null;
        _prefetchTask = null;
        _prefetchedNextIndex = -1;
        _prefetchQueueVersion = -1;
        _prefetchSongId = 0;
        try
        {
            cancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private int BeginLoad(out CancellationToken cancellationToken)
    {
        _isPreparingCurrent = false;
        _playWhenReady = false;
        _loadCts?.Cancel();
        _loadCts = new CancellationTokenSource();
        cancellationToken = _loadCts.Token;
        return ++_loadVersion;
    }

    private static string BuildLoadingMessage(string prefix, MediaCacheProgress progress)
    {
        if (progress.TotalBytes <= 0)
        {
            return progress.ReceivedBytes > 0
                ? $"{prefix} {UiText.FileSize(progress.ReceivedBytes)}"
                : $"{prefix}…";
        }

        return $"{prefix} {progress.Percent:0}% · " +
               $"{UiText.FileSize(progress.ReceivedBytes)} / {UiText.FileSize(progress.TotalBytes)}";
    }

    private int GetNextIndex()
    {
        if (_queue.Count == 0)
        {
            return -1;
        }

        if (PlayMode == PlaybackMode.Shuffle)
        {
            var candidates = Enumerable.Range(0, _queue.Count)
                .Where(index => !_playedQueueSongIds.Contains(_queue[index].Id))
                .ToArray();

            return candidates.Length == 0
                ? -1
                : candidates[Random.Shared.Next(candidates.Length)];
        }

        return (_currentQueueIndex + 1 + _queue.Count) % _queue.Count;
    }

    private int GetPreviousIndex()
    {
        if (_queue.Count == 0)
        {
            return -1;
        }

        if (PlayMode == PlaybackMode.Shuffle)
        {
            var candidates = Enumerable.Range(0, _queue.Count)
                .Where(index => index != _currentQueueIndex)
                .ToArray();

            if (candidates.Length == 0)
            {
                return _currentQueueIndex;
            }

            return candidates[Random.Shared.Next(candidates.Length)];
        }

        return (_currentQueueIndex - 1 + _queue.Count) % _queue.Count;
    }

    private async Task ContinueWithRandomSongsAsync()
    {
        if (_isContinuingRandom || PlayMode != PlaybackMode.Shuffle)
        {
            return;
        }

        _isContinuingRandom = true;
        var queueVersion = _queueVersion;
        try
        {
            var pool = await _catalog.GetDiscoverySongsAsync(80);
            if (queueVersion != _queueVersion || PlayMode != PlaybackMode.Shuffle)
            {
                return;
            }

            var excluded = _queue.Select(song => song.Id).ToHashSet();
            if (CurrentSong is not null)
            {
                excluded.Add(CurrentSong.Id);
            }

            var candidates = pool
                .Where(song => !excluded.Contains(song.Id))
                .ToArray();

            if (candidates.Length == 0)
            {
                candidates = pool
                    .Where(song => CurrentSong is null || song.Id != CurrentSong.Id)
                    .ToArray();
            }

            if (candidates.Length == 0)
            {
                IsPlaying = false;
                _toast.Show(L.T("没有获取到更多推荐歌曲。"), true);
                return;
            }

            var songs = ShuffleSongs(candidates)
                .GroupBy(song => song.Id)
                .Select(group => group.First())
                .Take(30)
                .ToArray();

            _toast.Show(L.T("播放完毕，继续为你随机推荐。"));
            await PlaySongsAsync(songs, 0);
        }
        catch (Exception)
        {
            IsPlaying = false;
        }
        finally
        {
            _isContinuingRandom = false;
        }
    }

    private static IEnumerable<Song> ShuffleSongs(IEnumerable<Song> songs)
    {
        var items = songs.ToArray();
        for (var index = items.Length - 1; index > 0; index--)
        {
            var swapIndex = Random.Shared.Next(index + 1);
            (items[index], items[swapIndex]) = (items[swapIndex], items[index]);
        }

        return items;
    }

    private void OnMediaOpened(object? sender, EventArgs e)
    {
        IsLoading = false;
        IsBuffering = false;
        LoadingMessage = string.Empty;

        var actualDuration = _engine.Duration.TotalSeconds;
        if (actualDuration > 0)
        {
            DurationSeconds = actualDuration;
        }

        if (PositionSeconds > DurationSeconds)
        {
            SetPositionSilently(0);
        }
    }

    private async void OnMediaEnded(object? sender, EventArgs e)
    {
        if (IsVideoMode)
        {
            IsPlaying = false;
            return;
        }

        if (PlayMode == PlaybackMode.RepeatOne && CurrentSong is not null)
        {
            _engine.Position = TimeSpan.Zero;
            _engine.Play();
            IsPlaying = true;
            return;
        }

        if (_queue.Count == 0)
        {
            IsPlaying = false;
            return;
        }

        await NextAsync();
    }

    private void OnMediaFailed(object? sender, PlaybackFailureEventArgs e)
    {
        IsLoading = false;
        IsPlaying = false;
        IsBuffering = false;
        LoadingMessage = string.Empty;

        if (IsVideoMode)
        {
            _loadVersion++;
            _engine.Clear();
            IsVideoMode = false;
            CurrentMv = null;
        }

        _toast.Show(L.F("播放失败：{0}", e.Message), true);
    }

    private void OnPositionChanged(object? sender, EventArgs e)
    {
        var duration = _engine.Duration.TotalSeconds;
        if (duration > 0 && Math.Abs(duration - DurationSeconds) > 0.2)
        {
            DurationSeconds = duration;
        }

        _syncingPosition = true;
        PositionSeconds = _engine.Position.TotalSeconds;
        _syncingPosition = false;
    }

    private void SetPositionSilently(double seconds)
    {
        _syncingPosition = true;
        PositionSeconds = Math.Max(0, seconds);
        _syncingPosition = false;
    }

    private void OnLanguageChanged(object? sender, string language)
    {
        OnPropertyChanged(nameof(PlayModeText));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(DisplayArtist));
        OnPropertyChanged(nameof(FavoriteActionText));
    }

    private void OnFavoritesChanged(object? sender, EventArgs e)
    {
        if (CurrentSong is { } song)
        {
            IsCurrentFavorite = _favorites.IsFavorite(song.Id);
        }
    }

    private void ScheduleVolumeSave(double volume)
    {
        _volumeSaveCts?.Cancel();
        var cancellation = new CancellationTokenSource();
        _volumeSaveCts = cancellation;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(600, cancellation.Token);
                await _settings.UpdateAsync(
                    settings => settings with { Volume = volume },
                    CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception)
            {
            }
            finally
            {
                cancellation.Dispose();
            }
        });
    }
}