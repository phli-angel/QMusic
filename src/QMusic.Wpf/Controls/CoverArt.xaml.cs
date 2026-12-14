using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using MaterialDesignThemes.Wpf;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.Controls;

public partial class CoverArt : UserControl
{
    private int _loadVersion;

    public static readonly DependencyProperty SourceProperty =
        DependencyProperty.Register(
            nameof(Source),
            typeof(string),
            typeof(CoverArt),
            new PropertyMetadata(string.Empty, OnSourceChanged));

    public static readonly DependencyProperty CornerRadiusProperty =
        DependencyProperty.Register(
            nameof(CornerRadius),
            typeof(CornerRadius),
            typeof(CoverArt),
            new PropertyMetadata(new CornerRadius(10)));

    public static readonly DependencyProperty PlaceholderIconProperty =
        DependencyProperty.Register(
            nameof(PlaceholderIcon),
            typeof(PackIconKind),
            typeof(CoverArt),
            new PropertyMetadata(PackIconKind.MusicNote));

    public static readonly DependencyProperty DecodeWidthProperty =
        DependencyProperty.Register(
            nameof(DecodeWidth),
            typeof(int),
            typeof(CoverArt),
            new PropertyMetadata(0, OnPresentationChanged));

    public static readonly DependencyProperty BackdropProperty =
        DependencyProperty.Register(
            nameof(Backdrop),
            typeof(bool),
            typeof(CoverArt),
            new PropertyMetadata(false, OnPresentationChanged));

    public static readonly DependencyProperty ShowPlaceholderProperty =
        DependencyProperty.Register(
            nameof(ShowPlaceholder),
            typeof(bool),
            typeof(CoverArt),
            new PropertyMetadata(true));

    public CoverArt()
    {
        InitializeComponent();
    }

    public string Source
    {
        get => (string)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public PackIconKind PlaceholderIcon
    {
        get => (PackIconKind)GetValue(PlaceholderIconProperty);
        set => SetValue(PlaceholderIconProperty, value);
    }

    public int DecodeWidth
    {
        get => (int)GetValue(DecodeWidthProperty);
        set => SetValue(DecodeWidthProperty, value);
    }

    public bool Backdrop
    {
        get => (bool)GetValue(BackdropProperty);
        set => SetValue(BackdropProperty, value);
    }

    public bool ShowPlaceholder
    {
        get => (bool)GetValue(ShowPlaceholderProperty);
        set => SetValue(ShowPlaceholderProperty, value);
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CoverArt cover)
        {
            _ = cover.LoadImageAsync(e.NewValue as string);
        }
    }

    private static void OnPresentationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CoverArt cover)
        {
            _ = cover.LoadImageAsync(cover.Source);
        }
    }

    private async Task LoadImageAsync(string? source)
    {
        var version = ++_loadVersion;
        ImageBrush.ImageSource = null;
        if (string.IsNullOrWhiteSpace(source))
        {
            return;
        }

        try
        {
            BitmapSource? image = Backdrop
                ? await ImageLoader.LoadBackdropAsync(source)
                : await ImageLoader.LoadAsync(source, ResolveDecodeWidth());
            if (version == _loadVersion && image is not null)
            {
                ImageBrush.ImageSource = image;
            }
        }
        catch (Exception)
        {
            if (version == _loadVersion)
            {
                ImageBrush.ImageSource = null;
            }
        }
    }

    private int ResolveDecodeWidth()
    {
        if (DecodeWidth > 0)
        {
            return DecodeWidth;
        }

        var maxSize = 0d;
        if (!double.IsNaN(Width) && !double.IsInfinity(Width) && Width > 0)
        {
            maxSize = Math.Max(maxSize, Width);
        }

        if (!double.IsNaN(Height) && !double.IsInfinity(Height) && Height > 0)
        {
            maxSize = Math.Max(maxSize, Height);
        }

        return maxSize > 0 ? (int)Math.Ceiling(maxSize * 2d) : 448;
    }
}
