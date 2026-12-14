using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using QMusic.Application.Models;

namespace QMusic.Wpf.Services;

public sealed partial class ThemeService : ObservableObject
{
    private static readonly IReadOnlyDictionary<string, string> DarkPalette =
        new Dictionary<string, string>
        {
            ["AccentBrush"] = "#31C27C",
            ["AccentHoverBrush"] = "#42D98D",
            ["AccentPressedBrush"] = "#25A768",
            ["AccentSoftBrush"] = "#2031C27C",
            ["WindowBackgroundBrush"] = "#0F1112",
            ["SidebarBrush"] = "#0A0C0D",
            ["HeaderBrush"] = "#111415",
            ["CardBrush"] = "#171A1C",
            ["CardHoverBrush"] = "#1E2224",
            ["ElevatedBrush"] = "#202427",
            ["DividerBrush"] = "#262B2E",
            ["TextPrimaryBrush"] = "#F3F6F4",
            ["TextSecondaryBrush"] = "#A5ADAA",
            ["TextTertiaryBrush"] = "#717A77",
            ["DangerBrush"] = "#FF7373",
            ["WarningBrush"] = "#FFB454",
            ["PlayerBarBrush"] = "#0C0E0F",
            ["OverlaySoftBrush"] = "#14FFFFFF",
            ["OverlayMediumBrush"] = "#25FFFFFF",
            ["OverlayStrongBrush"] = "#33FFFFFF",
            ["ChipSurfaceBrush"] = "#13FFFFFF",
            ["SubtleSurfaceBrush"] = "#0DFFFFFF",
            ["InputSurfaceBrush"] = "#13FFFFFF",
            ["InputBorderBrush"] = "#16FFFFFF",
            ["InputFocusSurfaceBrush"] = "#192B2629",
            ["MenuSurfaceBrush"] = "#F2181C1E",
            ["MenuBorderBrush"] = "#26FFFFFF",
            ["InfoSurfaceBrush"] = "#13241C",
            ["InfoBorderBrush"] = "#2931C27C",
            ["PromoSurfaceBrush"] = "#101A15",
            ["PromoBorderBrush"] = "#1C2A24",
            ["DialogSurfaceBrush"] = "#F21A1E20",
            ["DialogBorderBrush"] = "#2DFFFFFF",
            ["OverlayScrimBrush"] = "#B00F1112",
            ["ScrollThumbBrush"] = "#3D4447",
            ["ScrollThumbHoverBrush"] = "#697371",
            ["SliderTrackBrush"] = "#333638",
            ["ProgressTrackBrush"] = "#272B2E",
            ["ToastSurfaceBrush"] = "#F2262A2C",
            ["ToastBorderBrush"] = "#2DFFFFFF",
            ["QueueItemHoverBrush"] = "#10FFFFFF",
            ["QueueItemPressedBrush"] = "#1BFFFFFF",
            ["IconSurfaceBrush"] = "#14FFFFFF",
            ["SecondarySurfaceBrush"] = "#16FFFFFF",
            ["SecondarySurfaceHoverBrush"] = "#25FFFFFF",
            ["SecondarySurfacePressedBrush"] = "#30FFFFFF",
            ["SecondaryBorderBrush"] = "#20FFFFFF",
            ["CardBorderBrush"] = "#12FFFFFF",
            ["NowPlayingVeilBrush"] = "#B8070B09",
            ["BannerVeilBrush"] = "#7A060A08"
        };

    private static readonly IReadOnlyDictionary<string, string> LightPalette =
        new Dictionary<string, string>
        {
            ["AccentBrush"] = "#1FAE6D",
            ["AccentHoverBrush"] = "#2CC17D",
            ["AccentPressedBrush"] = "#168B57",
            ["AccentSoftBrush"] = "#1F1FAE6D",
            ["WindowBackgroundBrush"] = "#F4F7F5",
            ["SidebarBrush"] = "#EDF2EF",
            ["HeaderBrush"] = "#F8FAF9",
            ["CardBrush"] = "#FFFFFF",
            ["CardHoverBrush"] = "#F3F7F4",
            ["ElevatedBrush"] = "#FFFFFF",
            ["DividerBrush"] = "#DFE7E2",
            ["TextPrimaryBrush"] = "#17221C",
            ["TextSecondaryBrush"] = "#56635C",
            ["TextTertiaryBrush"] = "#88948E",
            ["DangerBrush"] = "#D94C4C",
            ["WarningBrush"] = "#A96B12",
            ["PlayerBarBrush"] = "#FFFFFF",
            ["OverlaySoftBrush"] = "#0D000000",
            ["OverlayMediumBrush"] = "#1A000000",
            ["OverlayStrongBrush"] = "#26000000",
            ["ChipSurfaceBrush"] = "#F0F5F2",
            ["SubtleSurfaceBrush"] = "#EFF4F1",
            ["InputSurfaceBrush"] = "#FFFFFF",
            ["InputBorderBrush"] = "#DCE5DF",
            ["InputFocusSurfaceBrush"] = "#FFFFFF",
            ["MenuSurfaceBrush"] = "#FFFFFF",
            ["MenuBorderBrush"] = "#DCE5DF",
            ["InfoSurfaceBrush"] = "#EAF6EF",
            ["InfoBorderBrush"] = "#BDE7D2",
            ["PromoSurfaceBrush"] = "#E3F4EA",
            ["PromoBorderBrush"] = "#C4E6D4",
            ["DialogSurfaceBrush"] = "#FFFFFF",
            ["DialogBorderBrush"] = "#DDE6E0",
            ["OverlayScrimBrush"] = "#B0F3F6F4",
            ["ScrollThumbBrush"] = "#C7D2CB",
            ["ScrollThumbHoverBrush"] = "#9AA79F",
            ["SliderTrackBrush"] = "#D7E0DB",
            ["ProgressTrackBrush"] = "#E5ECE7",
            ["ToastSurfaceBrush"] = "#FFFFFF",
            ["ToastBorderBrush"] = "#DDE6E0",
            ["QueueItemHoverBrush"] = "#0C000000",
            ["QueueItemPressedBrush"] = "#16000000",
            ["IconSurfaceBrush"] = "#EDF3EF",
            ["SecondarySurfaceBrush"] = "#F0F4F1",
            ["SecondarySurfaceHoverBrush"] = "#E8EFEA",
            ["SecondarySurfacePressedBrush"] = "#DDE7E1",
            ["SecondaryBorderBrush"] = "#DDE6E0",
            ["CardBorderBrush"] = "#E5ECE7",
            ["NowPlayingVeilBrush"] = "#D9F4F7F5",
            ["BannerVeilBrush"] = "#A6F4F7F5"
        };

    [ObservableProperty]
    private AppTheme _currentTheme = AppTheme.Dark;

    public event EventHandler? ThemeChanged;

    public bool IsDark => CurrentTheme == AppTheme.Dark;

    partial void OnCurrentThemeChanged(AppTheme value) =>
        OnPropertyChanged(nameof(IsDark));

    public void ApplyTheme(AppTheme theme)
    {
        var palette = theme == AppTheme.Dark ? DarkPalette : LightPalette;

        foreach (var (key, hex) in palette)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            if (System.Windows.Application.Current.TryFindResource(key) is SolidColorBrush brush &&
                !brush.IsFrozen)
            {
                brush.Color = color;
                continue;
            }

            System.Windows.Application.Current.Resources[key] = new SolidColorBrush(color);
        }

        CurrentTheme = theme;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleTheme() =>
        ApplyTheme(CurrentTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark);
}