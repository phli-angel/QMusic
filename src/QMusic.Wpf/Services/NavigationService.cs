using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf.Services;

public enum AppPageKind
{
    Home,
    Daily,
    Playlist,
    Charts,
    Search,
    Mv,
    Favorites,
    Downloads
}

public sealed class NavigationService : ObservableObject, IDisposable
{
    private readonly IServiceProvider _services;
    private readonly Stack<NavigationRequest> _backStack = [];
    private readonly Stack<NavigationRequest> _forwardStack = [];
    private NavigationRequest? _currentRequest;
    private PageViewModel? _currentPage;

    public NavigationService(IServiceProvider services)
    {
        _services = services;
    }

    public PageViewModel? CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (SetProperty(ref _currentPage, value))
            {
                NotifyNavigationState();
            }
        }
    }

    public bool CanGoBack => _backStack.Count > 0;

    public bool CanGoForward => _forwardStack.Count > 0;

    public bool IsHomeActive => _currentRequest?.Kind == AppPageKind.Home;

    public bool IsDailyActive => _currentRequest?.Kind == AppPageKind.Daily;

    public bool IsChartsActive => _currentRequest?.Kind == AppPageKind.Charts;

    public bool IsMvActive => _currentRequest?.Kind == AppPageKind.Mv;

    public bool IsFavoritesActive => _currentRequest?.Kind == AppPageKind.Favorites;

    public bool IsDownloadsActive => _currentRequest?.Kind == AppPageKind.Downloads;

    public Task GoHomeAsync() =>
        NavigateAsync(new NavigationRequest(AppPageKind.Home), addToHistory: true);

    public Task GoDailyAsync() =>
        NavigateAsync(
            new NavigationRequest(AppPageKind.Daily, PlaylistTarget: PlaylistNavigationTarget.Daily()),
            addToHistory: true);

    public Task GoPlaylistAsync(PlaylistNavigationTarget target) =>
        NavigateAsync(
            new NavigationRequest(AppPageKind.Playlist, PlaylistTarget: target),
            addToHistory: true);

    public Task GoChartsAsync() =>
        NavigateAsync(new NavigationRequest(AppPageKind.Charts), addToHistory: true);

    public Task GoSearchAsync(string query)
    {
        query = query.Trim();
        return query.Length == 0
            ? Task.CompletedTask
            : NavigateAsync(new NavigationRequest(AppPageKind.Search, Query: query), addToHistory: true);
    }

    public Task GoMvAsync() =>
        NavigateAsync(new NavigationRequest(AppPageKind.Mv), addToHistory: true);

    public Task GoFavoritesAsync() =>
        NavigateAsync(new NavigationRequest(AppPageKind.Favorites), addToHistory: true);

    public Task GoDownloadsAsync() =>
        NavigateAsync(new NavigationRequest(AppPageKind.Downloads), addToHistory: true);

    public bool IsRefreshing { get; private set; }

    public async Task RefreshCurrentPageAsync()
    {
        if (_currentRequest is null)
        {
            return;
        }

        IsRefreshing = true;
        try
        {
            await NavigateAsync(_currentRequest, addToHistory: false, force: true);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    public async Task GoBackAsync()
    {
        if (_backStack.Count == 0 || _currentRequest is null)
        {
            return;
        }

        var target = _backStack.Pop();
        _forwardStack.Push(_currentRequest);
        await NavigateAsync(target, addToHistory: false);
    }

    public async Task GoForwardAsync()
    {
        if (_forwardStack.Count == 0 || _currentRequest is null)
        {
            return;
        }

        var target = _forwardStack.Pop();
        _backStack.Push(_currentRequest);
        await NavigateAsync(target, addToHistory: false);
    }

    public void Dispose()
    {
        CurrentPage?.Dispose();
        _currentPage = null;
    }

    private async Task NavigateAsync(
        NavigationRequest request,
        bool addToHistory,
        bool force = false)
    {
        if (!force && addToHistory && Equals(_currentRequest, request) && CurrentPage is not null)
        {
            return;
        }

        var page = CreatePage(request);
        if (page is null)
        {
            return;
        }

        if (addToHistory)
        {
            if (_currentRequest is not null)
            {
                _backStack.Push(_currentRequest);
            }

            _forwardStack.Clear();
        }

        var previousPage = _currentPage;
        _currentRequest = request;
        CurrentPage = page;
        previousPage?.Dispose();
        NotifyNavigationState();

        await page.LoadAsync();
    }

    private PageViewModel? CreatePage(NavigationRequest request)
    {
        switch (request.Kind)
        {
            case AppPageKind.Home:
                return _services.GetRequiredService<HomeViewModel>();
            case AppPageKind.Daily:
                return PreparePlaylist(request.PlaylistTarget ?? PlaylistNavigationTarget.Daily());
            case AppPageKind.Playlist when request.PlaylistTarget is not null:
                return PreparePlaylist(request.PlaylistTarget);
            case AppPageKind.Charts:
                return _services.GetRequiredService<ChartsViewModel>();
            case AppPageKind.Search:
                var search = _services.GetRequiredService<SearchViewModel>();
                search.Prepare(request.Query ?? string.Empty);
                return search;
            case AppPageKind.Mv:
                return _services.GetRequiredService<MvViewModel>();
            case AppPageKind.Favorites:
                return _services.GetRequiredService<FavoritesViewModel>();
            case AppPageKind.Downloads:
                return _services.GetRequiredService<DownloadsViewModel>();
            default:
                return null;
        }
    }

    private PlaylistViewModel PreparePlaylist(PlaylistNavigationTarget target)
    {
        var playlist = _services.GetRequiredService<PlaylistViewModel>();
        playlist.Prepare(target);
        return playlist;
    }

    private void NotifyNavigationState()
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(IsHomeActive));
        OnPropertyChanged(nameof(IsDailyActive));
        OnPropertyChanged(nameof(IsChartsActive));
        OnPropertyChanged(nameof(IsMvActive));
        OnPropertyChanged(nameof(IsFavoritesActive));
        OnPropertyChanged(nameof(IsDownloadsActive));
    }

    private sealed record NavigationRequest(
        AppPageKind Kind,
        PlaylistNavigationTarget? PlaylistTarget = null,
        string? Query = null);
}