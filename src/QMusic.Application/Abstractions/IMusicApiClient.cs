using QMusic.Domain.Downloads;
using QMusic.Domain.Music;

namespace QMusic.Application.Abstractions;

public interface IMusicApiClient
{
    Task<IReadOnlyList<PlaylistSummary>> GetRecommendedPlaylistsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<PlaylistDetail> GetPlaylistAsync(
        long playlistId,
        int trackLimit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Song>> GetNewSongsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MvClip>> GetTopMvsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<SearchResults> SearchAsync(
        string keyword,
        int songOffset,
        int songLimit,
        int playlistOffset,
        int playlistLimit,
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