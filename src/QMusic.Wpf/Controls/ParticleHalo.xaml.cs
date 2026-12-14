using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace QMusic.Wpf.Controls;

public partial class ParticleHalo : UserControl
{
    private readonly List<ParticleVisual> _particles = [];
    private bool _built;
    private bool _isLoaded;

    public ParticleHalo()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(
            nameof(IsActive),
            typeof(bool),
            typeof(ParticleHalo),
            new PropertyMetadata(false, OnIsActiveChanged));

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    private static void OnIsActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ParticleHalo halo)
        {
            halo.UpdateAnimations();
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        EnsureParticles();
        UpdateAnimations();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = false;
        StopAnimations();
    }

    private void EnsureParticles()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        var size = ActualWidth > 0 ? ActualWidth : 304;
        var center = size / 2;
        var random = new Random(20260512);
        var tier = RenderCapability.Tier >> 16;
        var count = tier >= 2 ? 16 : tier == 1 ? 12 : 10;

        for (var index = 0; index < count; index++)
        {
            var angle = random.NextDouble() * Math.PI * 2;
            var radius = center - 4 - random.NextDouble() * 11;
            var coreSize = 0.9 + random.NextDouble() * 1.8;
            var haloSize = coreSize * 3.4;
            var useAccent = index % 4 != 0;

            var visual = new Grid
            {
                Width = haloSize,
                Height = haloSize,
                Opacity = 0.42,
                IsHitTestVisible = false
            };

            var glow = new Ellipse
            {
                Width = haloSize,
                Height = haloSize,
                Opacity = 0.18
            };
            glow.SetResourceReference(Shape.FillProperty, useAccent ? "AccentBrush" : "TextPrimaryBrush");

            var core = new Ellipse
            {
                Width = coreSize,
                Height = coreSize,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            core.SetResourceReference(Shape.FillProperty, useAccent ? "AccentBrush" : "TextPrimaryBrush");

            visual.Children.Add(glow);
            visual.Children.Add(core);
            Canvas.SetLeft(visual, center + Math.Cos(angle) * radius - haloSize / 2);
            Canvas.SetTop(visual, center + Math.Sin(angle) * radius - haloSize / 2);
            Field.Children.Add(visual);

            _particles.Add(new ParticleVisual(
                visual,
                PeakOpacity: 0.62 + random.NextDouble() * 0.34,
                Duration: TimeSpan.FromMilliseconds(random.Next(1100, 2500)),
                Delay: TimeSpan.FromMilliseconds(random.Next(0, 1800))));
        }
    }

    private void UpdateAnimations()
    {
        if (!_isLoaded)
        {
            return;
        }

        EnsureParticles();
        if (IsActive)
        {
            StartAnimations();
        }
        else
        {
            StopAnimations();
        }
    }

    private void StartAnimations()
    {
        foreach (var particle in _particles)
        {
            var opacity = new DoubleAnimation(0.1, particle.PeakOpacity, particle.Duration)
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                BeginTime = particle.Delay,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Timeline.SetDesiredFrameRate(opacity, 30);
            particle.Visual.BeginAnimation(OpacityProperty, opacity);
        }
    }

    private void StopAnimations()
    {
        foreach (var particle in _particles)
        {
            particle.Visual.BeginAnimation(OpacityProperty, null);
            particle.Visual.Opacity = 0.42;
        }
    }

    private sealed record ParticleVisual(
        Grid Visual,
        double PeakOpacity,
        TimeSpan Duration,
        TimeSpan Delay);
}
