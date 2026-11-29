using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly IAppSettingsService _settings;

    public MainViewModel(
        NavigationService navigation,
        PlayerViewModel player,
        NowPlayingViewModel nowPlaying,
        DesktopLyricsService desktopLyrics,
        ThemeService theme,
        IAppSettingsService settings,
        ToastService toast)
    {
        Navigation = navigation;
        Player = player;
        NowPlaying = nowPlaying;
        DesktopLyrics = desktopLyrics;
        Theme = theme;
        _settings = settings;
        Toast = toast;

        Navigation.PropertyChanged += OnNavigationPropertyChanged;
    }

    public NavigationService Navigation { get; }

    public PlayerViewModel Player { get; }

    public NowPlayingViewModel NowPlaying { get; }

    public DesktopLyricsService DesktopLyrics { get; }

    public ThemeService Theme { get; }

    public ToastService Toast { get; }

    public string LanguageSwitchLabel =>
        LocalizationService.Instance.IsEnglish ? "中文" : "EN";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            Toast.Show(L.T("请输入要搜索的音乐或歌单"), true);
            return;
        }

        await Navigation.GoSearchAsync(SearchText);
    }

    [RelayCommand]
    private async Task ToggleThemeAsync()
    {
        Theme.ToggleTheme();

        try
        {
            await _settings.UpdateAsync(settings => settings with
            {
                Theme = Theme.CurrentTheme
            });
        }
        catch (Exception exception)
        {
            Toast.Show(L.F("保存界面设置失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private async Task ToggleLanguageAsync()
    {
        var nextLanguage = LocalizationService.Instance.IsEnglish
            ? LocalizationService.ChineseSimplified
            : LocalizationService.English;

        LocalizationService.Instance.SetLanguage(nextLanguage);
        OnPropertyChanged(nameof(LanguageSwitchLabel));

        try
        {
            await _settings.UpdateAsync(settings => settings with
            {
                Language = nextLanguage
            });
        }
        catch (Exception exception)
        {
            Toast.Show(L.F("保存界面设置失败：{0}", exception.Message), true);
        }

        await Navigation.RefreshCurrentPageAsync();
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task BackAsync() => Navigation.GoBackAsync();

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private Task ForwardAsync() => Navigation.GoForwardAsync();

    [RelayCommand]
    private Task GoHomeAsync() => Navigation.GoHomeAsync();

    [RelayCommand]
    private Task GoDailyAsync() => Navigation.GoDailyAsync();

    [RelayCommand]
    private Task GoChartsAsync() => Navigation.GoChartsAsync();

    [RelayCommand]
    private Task GoMvAsync() => Navigation.GoMvAsync();

    [RelayCommand]
    private Task GoFavoritesAsync() => Navigation.GoFavoritesAsync();

    [RelayCommand]
    private Task GoDownloadsAsync() => Navigation.GoDownloadsAsync();

    private bool CanGoBack() => Navigation.CanGoBack;

    private bool CanGoForward() => Navigation.CanGoForward;

    private void OnNavigationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NavigationService.CanGoBack))
        {
            BackCommand.NotifyCanExecuteChanged();
        }
        else if (e.PropertyName == nameof(NavigationService.CanGoForward))
        {
            ForwardCommand.NotifyCanExecuteChanged();
        }
        else if (e.PropertyName == nameof(NavigationService.CurrentPage) &&
                 Navigation.CurrentPage is not null &&
                 !Navigation.IsRefreshing &&
                 NowPlaying.IsOpen)
        {
            NowPlaying.IsOpen = false;
        }
    }
}