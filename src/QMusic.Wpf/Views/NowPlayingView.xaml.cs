using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf.Views;

public partial class NowPlayingView : UserControl
{
    private PlayerViewModel? _player;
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
        AttachPlayer();
        EnsureDiscClock();
        UpdateRotation();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        PauseDisc();
        DetachPlayer();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) =>
        UpdateRotation();

    private void AttachPlayer()
    {
        DetachPlayer();
        if (DataContext is NowPlayingViewModel viewModel)
        {
            _player = viewModel.Player;
            _player.PropertyChanged += OnPlayerPropertyChanged;
        }
    }

    private void DetachPlayer()
    {
        if (_player is not null)
        {
            _player.PropertyChanged -= OnPlayerPropertyChanged;
            _player = null;
        }
    }

    private void OnPlayerPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.IsPlaying))
        {
            UpdateRotation();
        }
    }

    private void EnsureDiscClock()
    {
        if (_discClock is null)
        {
            var animation = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(40))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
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

        var shouldSpin = IsVisible && _player?.IsPlaying == true;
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