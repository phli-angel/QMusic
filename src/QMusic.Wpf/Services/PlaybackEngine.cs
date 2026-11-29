using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using QMusic.Application.Localization;

namespace QMusic.Wpf.Services;

public sealed class PlaybackFailureEventArgs(string message) : EventArgs
{
    public string Message { get; } = message;
}

public interface IPlaybackEngine
{
    MediaPlayer MediaPlayer { get; }

    bool IsReady { get; }

    TimeSpan Position { get; set; }

    TimeSpan Duration { get; }

    double Volume { get; set; }

    bool IsMuted { get; set; }

    event EventHandler? MediaOpened;

    event EventHandler? MediaEnded;

    event EventHandler? PositionChanged;

    event EventHandler? BufferingStarted;

    event EventHandler? BufferingEnded;

    event EventHandler<PlaybackFailureEventArgs>? MediaFailed;

    void Load(Uri source);

    void Play();

    void Pause();

    void Stop();

    void Clear();
}

public sealed class MediaPlaybackEngine : IPlaybackEngine
{
    private readonly DispatcherTimer _positionTimer;
    private bool _hasSource;
    private double _volume = 0.72;
    private bool _isMuted;

    public MediaPlaybackEngine()
    {
        MediaPlayer = new MediaPlayer
        {
            Volume = _volume,
            IsMuted = _isMuted
        };
        MediaPlayer.MediaOpened += OnMediaOpened;
        MediaPlayer.MediaEnded += OnMediaEnded;
        MediaPlayer.MediaFailed += OnMediaFailed;
        MediaPlayer.BufferingStarted += OnBufferingStarted;
        MediaPlayer.BufferingEnded += OnBufferingEnded;

        _positionTimer = new DispatcherTimer(
            TimeSpan.FromMilliseconds(250),
            DispatcherPriority.Background,
            OnPositionTick,
            Dispatcher.CurrentDispatcher);
        _positionTimer.Start();
    }

    public MediaPlayer MediaPlayer { get; }

    public bool IsReady => _hasSource;

    public TimeSpan Position
    {
        get => _hasSource ? MediaPlayer.Position : TimeSpan.Zero;
        set
        {
            if (!_hasSource)
            {
                return;
            }

            try
            {
                MediaPlayer.Position = value < TimeSpan.Zero ? TimeSpan.Zero : value;
            }
            catch (Exception)
            {
            }
        }
    }

    public TimeSpan Duration
    {
        get
        {
            var naturalDuration = MediaPlayer.NaturalDuration;
            return naturalDuration.HasTimeSpan ? naturalDuration.TimeSpan : TimeSpan.Zero;
        }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0d, 1d);
            MediaPlayer.Volume = _volume;
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            _isMuted = value;
            MediaPlayer.IsMuted = _isMuted;
        }
    }

    public event EventHandler? MediaOpened;

    public event EventHandler? MediaEnded;

    public event EventHandler? PositionChanged;

    public event EventHandler? BufferingStarted;

    public event EventHandler? BufferingEnded;

    public event EventHandler<PlaybackFailureEventArgs>? MediaFailed;

    public void Load(Uri source)
    {
        MediaPlayer.Close();
        MediaPlayer.Open(source);
        _hasSource = true;
    }

    public void Play() => MediaPlayer.Play();

    public void Pause() => MediaPlayer.Pause();

    public void Stop() => MediaPlayer.Stop();

    public void Clear()
    {
        _hasSource = false;
        MediaPlayer.Close();
    }

    private void OnMediaOpened(object? sender, EventArgs e) =>
        MediaOpened?.Invoke(this, EventArgs.Empty);

    private void OnMediaEnded(object? sender, EventArgs e) =>
        MediaEnded?.Invoke(this, EventArgs.Empty);

    private void OnBufferingStarted(object? sender, EventArgs e) =>
        BufferingStarted?.Invoke(this, EventArgs.Empty);

    private void OnBufferingEnded(object? sender, EventArgs e) =>
        BufferingEnded?.Invoke(this, EventArgs.Empty);

    private void OnMediaFailed(object? sender, ExceptionEventArgs e)
    {
        MediaFailed?.Invoke(
            this,
            new PlaybackFailureEventArgs(e.ErrorException?.Message ?? L.T("媒体无法播放。")));
    }

    private void OnPositionTick(object? sender, EventArgs e)
    {
        if (_hasSource)
        {
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}