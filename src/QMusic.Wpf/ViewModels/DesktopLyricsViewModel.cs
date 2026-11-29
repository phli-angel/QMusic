using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Localization;

namespace QMusic.Wpf.ViewModels;

public enum DesktopLyricsBackground
{
    Transparent,
    Frosted,
    Dark
}

public enum DesktopLyricsColor
{
    Mint,
    White,
    Amber,
    Pink
}

public sealed partial class DesktopLyricsViewModel : ObservableObject
{
    private static readonly Brush TransparentBrush = CreateBrush(Colors.Transparent);
    private static readonly Brush FrostedBackgroundBrush = CreateGradientBrush(
        Color.FromArgb(0xB8, 0x0D, 0x13, 0x10),
        Color.FromArgb(0x98, 0x06, 0x0A, 0x08));
    private static readonly Brush DarkBackgroundBrush = CreateBrush(
        Color.FromArgb(0xE8, 0x08, 0x0C, 0x0A));
    private static readonly Brush FrostedBorderBrush = CreateBrush(
        Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF));
    private static readonly Brush DarkBorderBrush = CreateBrush(
        Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF));

    private static readonly Brush MintBrush = CreateBrush(
        Color.FromRgb(0x7C, 0xF2, 0xB9));
    private static readonly Brush WhiteBrush = CreateBrush(Colors.White);
    private static readonly Brush AmberBrush = CreateBrush(
        Color.FromRgb(0xFF, 0xD2, 0x7A));
    private static readonly Brush PinkBrush = CreateBrush(
        Color.FromRgb(0xFF, 0xA3, 0xC2));

    public DesktopLyricsViewModel(NowPlayingViewModel nowPlaying)
    {
        NowPlaying = nowPlaying;
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
    }

    public NowPlayingViewModel NowPlaying { get; }

    [ObservableProperty]
    private bool _isPinned;

    [ObservableProperty]
    private DesktopLyricsBackground _backgroundMode = DesktopLyricsBackground.Frosted;

    [ObservableProperty]
    private DesktopLyricsColor _colorMode = DesktopLyricsColor.Mint;

    public Brush BackgroundBrush => BackgroundMode switch
    {
        DesktopLyricsBackground.Transparent => TransparentBrush,
        DesktopLyricsBackground.Dark => DarkBackgroundBrush,
        _ => FrostedBackgroundBrush
    };

    public Brush BorderBrush => BackgroundMode switch
    {
        DesktopLyricsBackground.Transparent => TransparentBrush,
        DesktopLyricsBackground.Dark => DarkBorderBrush,
        _ => FrostedBorderBrush
    };

    public Brush LyricBrush => ColorMode switch
    {
        DesktopLyricsColor.White => WhiteBrush,
        DesktopLyricsColor.Amber => AmberBrush,
        DesktopLyricsColor.Pink => PinkBrush,
        _ => MintBrush
    };

    public string PinLabel => IsPinned ? L.T("已固定") : L.T("固定");

    public string BackgroundLabel => BackgroundMode switch
    {
        DesktopLyricsBackground.Transparent => L.T("背景·透明"),
        DesktopLyricsBackground.Dark => L.T("背景·深色"),
        _ => L.T("背景·毛玻璃")
    };

    public string ColorLabel => ColorMode switch
    {
        DesktopLyricsColor.White => L.T("颜色·白色"),
        DesktopLyricsColor.Amber => L.T("颜色·暖黄"),
        DesktopLyricsColor.Pink => L.T("颜色·樱花"),
        _ => L.T("颜色·薄荷")
    };

    partial void OnIsPinnedChanged(bool value) =>
        OnPropertyChanged(nameof(PinLabel));

    partial void OnBackgroundModeChanged(DesktopLyricsBackground value)
    {
        OnPropertyChanged(nameof(BackgroundBrush));
        OnPropertyChanged(nameof(BorderBrush));
        OnPropertyChanged(nameof(BackgroundLabel));
    }

    partial void OnColorModeChanged(DesktopLyricsColor value)
    {
        OnPropertyChanged(nameof(LyricBrush));
        OnPropertyChanged(nameof(ColorLabel));
    }

    [RelayCommand]
    private void TogglePin() => IsPinned = !IsPinned;

    [RelayCommand]
    private void CycleBackground()
    {
        BackgroundMode = BackgroundMode switch
        {
            DesktopLyricsBackground.Transparent => DesktopLyricsBackground.Frosted,
            DesktopLyricsBackground.Frosted => DesktopLyricsBackground.Dark,
            _ => DesktopLyricsBackground.Transparent
        };
    }

    [RelayCommand]
    private void CycleLyricColor()
    {
        ColorMode = ColorMode switch
        {
            DesktopLyricsColor.Mint => DesktopLyricsColor.White,
            DesktopLyricsColor.White => DesktopLyricsColor.Amber,
            DesktopLyricsColor.Amber => DesktopLyricsColor.Pink,
            _ => DesktopLyricsColor.Mint
        };
    }

    private void OnLanguageChanged(object? sender, string language)
{
    OnPropertyChanged(nameof(PinLabel));
    OnPropertyChanged(nameof(BackgroundLabel));
    OnPropertyChanged(nameof(ColorLabel));
}

    private static Brush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Brush CreateGradientBrush(Color start, Color end)
    {
        var brush = new LinearGradientBrush(start, end, new System.Windows.Point(0, 0), new System.Windows.Point(1, 1));
        brush.Freeze();
        return brush;
    }
}