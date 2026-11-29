using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace QMusic.Wpf.Controls;

public partial class NowPlayingBars : UserControl
{
    public static readonly DependencyProperty IsCurrentProperty =
        DependencyProperty.Register(
            nameof(IsCurrent),
            typeof(bool),
            typeof(NowPlayingBars),
            new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty IsPlayingProperty =
        DependencyProperty.Register(
            nameof(IsPlaying),
            typeof(bool),
            typeof(NowPlayingBars),
            new PropertyMetadata(false, OnStateChanged));

    public NowPlayingBars()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateState();
        Unloaded += (_, _) => StopAnimations(reset: true);
    }

    public bool IsCurrent
    {
        get => (bool)GetValue(IsCurrentProperty);
        set => SetValue(IsCurrentProperty, value);
    }

    public bool IsPlaying
    {
        get => (bool)GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NowPlayingBars bars)
        {
            bars.UpdateState();
        }
    }

    private void UpdateState()
    {
        Visibility = IsCurrent ? Visibility.Visible : Visibility.Collapsed;
        if (!IsCurrent || !IsLoaded)
        {
            StopAnimations(reset: true);
            return;
        }

        if (IsPlaying)
        {
            StartAnimations();
        }
        else
        {
            StopAnimations(reset: true);
        }
    }

    private void StartAnimations()
    {
        Animate(BarScale1, 0.3, 0.62, TimeSpan.Zero);
        Animate(BarScale2, 0.42, 0.82, TimeSpan.FromMilliseconds(110));
        Animate(BarScale3, 0.25, 0.56, TimeSpan.FromMilliseconds(60));
    }

    private static void Animate(
        ScaleTransform transform,
        double from,
        double to,
        TimeSpan beginTime)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromSeconds(0.55))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            BeginTime = beginTime,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };

        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void StopAnimations(bool reset)
    {
        BarScale1.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        BarScale2.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        BarScale3.BeginAnimation(ScaleTransform.ScaleYProperty, null);

        if (reset)
        {
            BarScale1.ScaleY = 0.45;
            BarScale2.ScaleY = 0.8;
            BarScale3.ScaleY = 0.6;
        }
    }
}