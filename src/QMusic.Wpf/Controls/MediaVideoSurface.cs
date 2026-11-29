using System.Windows;
using System.Windows.Media;

namespace QMusic.Wpf.Controls;

public sealed class MediaVideoSurface : FrameworkElement
{
    public static readonly DependencyProperty PlayerProperty =
        DependencyProperty.Register(
            nameof(Player),
            typeof(MediaPlayer),
            typeof(MediaVideoSurface),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _isRenderingHookAttached;

    public MediaVideoSurface()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnIsVisibleChanged;
    }

    public MediaPlayer? Player
    {
        get => (MediaPlayer?)GetValue(PlayerProperty);
        set => SetValue(PlayerProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsNaN(availableSize.Width) || double.IsInfinity(availableSize.Width)
            ? 0d
            : availableSize.Width;
        var height = double.IsNaN(availableSize.Height) || double.IsInfinity(availableSize.Height)
            ? 0d
            : availableSize.Height;
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var bounds = new Rect(0, 0, Math.Max(0, ActualWidth), Math.Max(0, ActualHeight));
        drawingContext.DrawRectangle(Brushes.Black, null, bounds);

        var player = Player;
        if (player is null || !player.HasVideo)
        {
            return;
        }

        var videoWidth = player.NaturalVideoWidth;
        var videoHeight = player.NaturalVideoHeight;
        if (videoWidth <= 0 || videoHeight <= 0)
        {
            return;
        }

        var scale = Math.Min(bounds.Width / videoWidth, bounds.Height / videoHeight);
        var width = videoWidth * scale;
        var height = videoHeight * scale;
        var destination = new Rect(
            (bounds.Width - width) / 2,
            (bounds.Height - height) / 2,
            width,
            height);

        drawingContext.DrawVideo(player, destination);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_isRenderingHookAttached)
        {
            CompositionTarget.Rendering += OnRendering;
            _isRenderingHookAttached = true;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_isRenderingHookAttached)
        {
            CompositionTarget.Rendering -= OnRendering;
            _isRenderingHookAttached = false;
        }
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            InvalidateVisual();
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        if (IsVisible && Player is not null)
        {
            InvalidateVisual();
        }
    }
}