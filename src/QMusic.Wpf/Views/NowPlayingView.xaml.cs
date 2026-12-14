using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using QMusic.Wpf.Services;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf.Views;

public partial class NowPlayingView : UserControl
{
    private PlayerViewModel? _player;
    private ThemeService? _theme;
    private Window? _window;
    private AnimationClock? _discClock;
    private AnimationClock? _melodyClock;
    private bool _clockPaused;

    public NowPlayingView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachHost();
        ResetLayerCaches();
        EnsureDiscClock();
        UpdateRotation();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        PauseDisc();
        DetachHost();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) =>
        UpdateRotation();

    private void AttachHost()
    {
        DetachHost();
        if (DataContext is NowPlayingViewModel viewModel)
        {
            _player = viewModel.Player;
            _player.PropertyChanged += OnPlayerPropertyChanged;
            _theme = viewModel.Theme;
            _theme.ThemeChanged += OnThemeChanged;
        }

        _window = Window.GetWindow(this);
        if (_window is not null)
        {
            _window.StateChanged += OnWindowStateChanged;
        }
    }

    private void DetachHost()
    {
        if (_player is not null)
        {
            _player.PropertyChanged -= OnPlayerPropertyChanged;
            _player = null;
        }

        if (_theme is not null)
        {
            _theme.ThemeChanged -= OnThemeChanged;
            _theme = null;
        }

        if (_window is not null)
        {
            _window.StateChanged -= OnWindowStateChanged;
            _window = null;
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateRotation();

    private void OnThemeChanged(object? sender, EventArgs e) => ResetLayerCaches();

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.IsPlaying))
        {
            UpdateRotation();
        }
    }

    private void ResetLayerCaches()
    {
        ApplyLayerCache(DiscLayer);
        ApplyLayerCache(MelodyRingLayer);
        MelodyRingLayer.InvalidateVisual();
    }

    private void ApplyLayerCache(UIElement element)
    {
        element.CacheMode = null;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        element.CacheMode = new BitmapCache
        {
            RenderAtScale = scale > 0 ? scale : 1d,
            SnapsToDevicePixels = true,
            EnableClearType = false
        };
    }

    private void EnsureDiscClock()
    {
        var lowTier = (RenderCapability.Tier >> 16) < 2;
        var frameRate = lowTier ? 30 : 60;
        if (_discClock is null)
        {
            var animation = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(40))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            Timeline.SetDesiredFrameRate(animation, frameRate);
            var clock = animation.CreateClock();
            DiscRotate.ApplyAnimationClock(RotateTransform.AngleProperty, clock);
            _discClock = clock;
        }

        if (_melodyClock is null)
        {
            var animation = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(34))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            Timeline.SetDesiredFrameRate(animation, frameRate);
            var clock = animation.CreateClock();
            MelodyRotate.ApplyAnimationClock(RotateTransform.AngleProperty, clock);
            _melodyClock = clock;
        }
    }

    private void UpdateRotation()
    {
        if (_discClock is null || _melodyClock is null)
        {
            return;
        }

        var minimized = _window?.WindowState == WindowState.Minimized;
        var shouldSpin = IsVisible && !minimized && _player?.IsPlaying == true;
        ParticleHaloView.IsActive = shouldSpin;
        if (shouldSpin == !_clockPaused)
        {
            return;
        }

        try
        {
            if (shouldSpin)
            {
                _discClock.Controller.Resume();
                _melodyClock.Controller.Resume();
            }
            else
            {
                _discClock.Controller.Pause();
                _melodyClock.Controller.Pause();
            }

            _clockPaused = !shouldSpin;
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void PauseDisc()
    {
        ParticleHaloView.IsActive = false;
        if (_discClock is null || _clockPaused)
        {
            return;
        }

        try
        {
            _discClock.Controller.Pause();
            _melodyClock?.Controller.Pause();
            _clockPaused = true;
        }
        catch (InvalidOperationException)
        {
        }
    }
}
