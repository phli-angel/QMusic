using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace QMusic.Wpf.Controls;

public partial class PageStateOverlay : UserControl
{
    private AnimationClock? _spinnerClock;
    private bool _spinnerPaused;

    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(
            nameof(IsLoading),
            typeof(bool),
            typeof(PageStateOverlay),
            new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(
            nameof(ErrorMessage),
            typeof(string),
            typeof(PageStateOverlay),
            new PropertyMetadata(string.Empty, OnStateChanged));

    public static readonly DependencyProperty ReloadCommandProperty =
        DependencyProperty.Register(
            nameof(ReloadCommand),
            typeof(ICommand),
            typeof(PageStateOverlay),
            new PropertyMetadata(null));

    public PageStateOverlay()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateSpinner();
        Unloaded += (_, _) => PauseSpinner();
        UpdateState();
    }

    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    public string ErrorMessage
    {
        get => (string)GetValue(ErrorMessageProperty);
        set => SetValue(ErrorMessageProperty, value);
    }

    public ICommand? ReloadCommand
    {
        get => (ICommand?)GetValue(ReloadCommandProperty);
        set => SetValue(ReloadCommandProperty, value);
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PageStateOverlay overlay)
        {
            overlay.UpdateState();
        }
    }

    private void UpdateState()
    {
        var hasError = !string.IsNullOrWhiteSpace(ErrorMessage);
        Visibility = IsLoading || hasError ? Visibility.Visible : Visibility.Collapsed;
        LoadingPanel.Visibility = IsLoading ? Visibility.Visible : Visibility.Collapsed;
        ErrorPanel.Visibility = !IsLoading && hasError ? Visibility.Visible : Visibility.Collapsed;
        ErrorText.Text = ErrorMessage;
        UpdateSpinner();
    }

    private void UpdateSpinner()
    {
        var shouldSpin = IsLoading && IsLoaded;
        if (shouldSpin && _spinnerClock is null)
        {
            var animation = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9))
            {
                RepeatBehavior = RepeatBehavior.Forever
            };
            Timeline.SetDesiredFrameRate(animation, 30);
            var clock = animation.CreateClock();
            SpinnerRotate.ApplyAnimationClock(RotateTransform.AngleProperty, clock);
            _spinnerClock = clock;
            _spinnerPaused = false;
            return;
        }

        if (_spinnerClock is null || shouldSpin == !_spinnerPaused)
        {
            return;
        }

        try
        {
            if (shouldSpin)
            {
                _spinnerClock.Controller.Resume();
            }
            else
            {
                _spinnerClock.Controller.Pause();
            }

            _spinnerPaused = !shouldSpin;
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void PauseSpinner()
    {
        if (_spinnerClock is null || _spinnerPaused)
        {
            return;
        }

        try
        {
            _spinnerClock.Controller.Pause();
            _spinnerPaused = true;
        }
        catch (InvalidOperationException)
        {
        }
    }
}
