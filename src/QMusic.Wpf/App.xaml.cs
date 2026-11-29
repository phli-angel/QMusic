using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Application.Services;
using QMusic.Infrastructure.Api;
using QMusic.Infrastructure.Downloads;
using QMusic.Infrastructure.Favorites;
using QMusic.Infrastructure.Media;
using QMusic.Infrastructure.Settings;
using QMusic.Wpf.Services;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;
    private HttpClient? _apiHttpClient;
    private HttpClient? _downloadHttpClient;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _apiHttpClient = CreateHttpClient(TimeSpan.FromSeconds(25));
        _downloadHttpClient = CreateHttpClient(Timeout.InfiniteTimeSpan);

        var services = new ServiceCollection();
        ConfigureServices(services);
        _services = services.BuildServiceProvider();

        var startupWarning = string.Empty;
        var settingsService = _services.GetRequiredService<IAppSettingsService>();
        Exception? settingsError = null;

        try
        {
            await settingsService.LoadAsync();
        }
        catch (Exception exception)
        {
            settingsError = exception;
        }

        LocalizationService.Instance.SetLanguage(settingsService.Current.Language);
        _services.GetRequiredService<ThemeService>().ApplyTheme(settingsService.Current.Theme);

        if (settingsError is not null)
        {
            startupWarning = L.F("设置加载失败：{0}", settingsError.Message);
        }

        try
        {
            await _services.GetRequiredService<IDownloadManager>().InitializeAsync();
        }
        catch (Exception exception)
        {
            startupWarning = L.F("下载记录加载失败：{0}", exception.Message);
        }

        try
        {
            await _services.GetRequiredService<IFavoritesService>().LoadAsync();
        }
        catch (Exception exception)
        {
            startupWarning = L.F("收藏加载失败：{0}", exception.Message);
        }

        try
        {
            await _services.GetRequiredService<IPlaylistFavoritesService>().LoadAsync();
        }
        catch (Exception exception)
        {
            startupWarning = L.F("歌单收藏加载失败：{0}", exception.Message);
        }

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        _ = _services.GetRequiredService<PlayerViewModel>().PrimeRandomPlaybackAsync();

        if (!string.IsNullOrWhiteSpace(startupWarning))
        {
            _services.GetRequiredService<ToastService>().Show(startupWarning, true);
        }

        await _services.GetRequiredService<NavigationService>().GoHomeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        _apiHttpClient?.Dispose();
        _downloadHttpClient?.Dispose();
        base.OnExit(e);
    }

    private void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IAppSettingsService, JsonAppSettingsService>();
        services.AddSingleton<IFavoritesService, JsonFavoritesService>();
        services.AddSingleton<IPlaylistFavoritesService, JsonPlaylistFavoritesService>();
        services.AddSingleton<IMusicApiClient>(
            _ => new NeteaseMusicApiClient(_apiHttpClient!));
        services.AddSingleton<IMusicCatalogService, MusicCatalogService>();
        services.AddSingleton<IDownloadManager>(serviceProvider =>
            new DownloadManager(
                serviceProvider.GetRequiredService<IMusicCatalogService>(),
                serviceProvider.GetRequiredService<IAppSettingsService>(),
                _downloadHttpClient!));
        services.AddSingleton<IMediaCacheService>(
            _ => new MediaCacheService(_downloadHttpClient!));
        

        services.AddSingleton<ToastService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IPlaybackEngine, MediaPlaybackEngine>();
        services.AddSingleton<PlayerViewModel>();
        services.AddSingleton<NowPlayingViewModel>();
        services.AddSingleton<DesktopLyricsViewModel>();
        services.AddSingleton<DesktopLyricsService>();
        services.AddSingleton<NavigationService>();
        services.AddSingleton<MainViewModel>();

        services.AddTransient<HomeViewModel>();
        services.AddTransient<PlaylistViewModel>();
        services.AddTransient<ChartsViewModel>();
        services.AddTransient<SearchViewModel>();
        services.AddTransient<MvViewModel>();
        services.AddTransient<FavoritesViewModel>();
        services.AddTransient<DownloadsViewModel>();

        services.AddSingleton<MainWindow>();
    }

    private void OnDispatcherUnhandledException(
        object sender,
        System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        try
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QMusic");
            Directory.CreateDirectory(logDirectory);
            File.AppendAllText(
                Path.Combine(logDirectory, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}{Environment.NewLine}");
        }
        catch (Exception)
        {
        }

        _services?.GetService<ToastService>()?.Show(
            L.T("操作遇到异常，请重试或切换页面。"),
            true);
    }

    private static HttpClient CreateHttpClient(TimeSpan timeout)
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = true,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(12),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };

        return new HttpClient(handler)
        {
            Timeout = timeout
        };
    }
}