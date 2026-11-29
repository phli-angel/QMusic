using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class ChartsViewModel : PageViewModel
{
    private readonly IMusicCatalogService _catalog;
    private readonly NavigationService _navigation;
    private readonly IPlaylistFavoritesService _playlistFavorites;
    private readonly ToastService _toast;

    public ChartsViewModel(
        IMusicCatalogService catalog,
        NavigationService navigation,
        IPlaylistFavoritesService playlistFavorites,
        ToastService toast)
    {
        _catalog = catalog;
        _navigation = navigation;
        _playlistFavorites = playlistFavorites;
        _toast = toast;
        _playlistFavorites.Changed += OnPlaylistFavoritesChanged;
    }

    public override string Title => L.T("排行榜");

    public ObservableCollection<ChartPreview> Charts { get; } = [];

    public IReadOnlyList<FavoritePlaylist> FavoritePlaylists => _playlistFavorites.Playlists;

    protected override async Task LoadCoreAsync()
    {
        var charts = await _catalog.GetChartPreviewsAsync();

        Charts.Clear();
        foreach (var chart in charts)
        {
            Charts.Add(chart);
        }
    }

    [RelayCommand]
    private async Task OpenChartAsync(ChartPreview? chart)
    {
        if (chart is not null)
        {
            await _navigation.GoPlaylistAsync(PlaylistNavigationTarget.FromChart(chart));
        }
    }

    [RelayCommand]
    private async Task TogglePlaylistFavoriteAsync(object? item)
    {
        var playlist = item switch
        {
            PlaylistSummary summary => FavoritePlaylist.From(summary),
            FavoritePlaylist favorite => favorite,
            ChartPreview chart => new FavoritePlaylist(
                chart.Definition.PlaylistId,
                chart.Definition.Title,
                chart.CoverUrl,
                L.T("网易云音乐"),
                chart.Definition.Subtitle,
                0,
                chart.Definition.Kind),
            _ => null
        };
        if (playlist is null)
        {
            return;
        }

        try
        {
            var isFavorite = await _playlistFavorites.ToggleAsync(playlist);
            _toast.Show(isFavorite ? L.T("已收藏歌单") : L.T("已取消收藏歌单"));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("收藏失败：{0}", exception.Message), true);
        }
    }

    protected override void OnDisposed()
    {
        _playlistFavorites.Changed -= OnPlaylistFavoritesChanged;
        base.OnDisposed();
    }

    private void OnPlaylistFavoritesChanged(object? sender, EventArgs e) =>
        OnPropertyChanged(nameof(FavoritePlaylists));
}