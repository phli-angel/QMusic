using QMusic.Domain.Downloads;
using QMusic.Domain.Music;

namespace QMusic.Application.Abstractions;

public interface IMusicCatalogService
{
    IReadOnlyList<ChartDefinition> ChartDefinitions { get; }

    Task<HomeFeed> GetHomeAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default);

    Task<PlaylistDetail> GetPlaylistAsync(
        long playlistId,
        CancellationToken cancellationToken = default);

    Task<PlaylistDetail> GetDailyMixAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPreview>> GetChartPreviewsAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default);

    Task<SearchResults> SearchAsync(
        string query,
        int songOffset,
        int songLimit,
        int playlistOffset,
        int playlistLimit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Song>> GetDiscoverySongsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Song>> GetHotSongsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<AudioStream?> GetAudioStreamAsync(
        long songId,
        AudioQuality quality,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MvSource>> GetMvSourcesAsync(
        long mvId,
        CancellationToken cancellationToken = default);

    Task<LyricsDocument> GetLyricsAsync(
        long songId,
        CancellationToken cancellationToken = default);
}