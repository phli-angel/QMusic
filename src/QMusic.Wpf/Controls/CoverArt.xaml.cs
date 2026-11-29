using System.Windows;
using System.Windows.Controls;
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

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CoverArt cover)
        {
            _ = cover.LoadImageAsync(e.NewValue as string);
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
            var image = await ImageLoader.LoadAsync(source);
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
}