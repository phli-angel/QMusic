using QMusic.Domain.Downloads;
using QMusic.Domain.Music;

namespace QMusic.Application.Abstractions;

public interface IDownloadManager
{
    string DownloadDirectory { get; }

    IReadOnlyList<DownloadTaskSnapshot> Snapshot { get; }

    event EventHandler<DownloadTaskSnapshot>? TaskUpdated;

    event EventHandler? TasksChanged;

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task<DownloadTaskSnapshot> EnqueueAsync(
        Song song,
        AudioQuality quality,
        CancellationToken cancellationToken = default);

    Task EnqueueRangeAsync(
        IEnumerable<Song> songs,
        AudioQuality quality,
        CancellationToken cancellationToken = default);

    void Pause(string taskId);

    void Resume(string taskId);

    void Cancel(string taskId);

    void Retry(string taskId);

    void PauseAll();

    void ResumeAll();

    Task RemoveAsync(
        string taskId,
        bool deleteFile,
        CancellationToken cancellationToken = default);

    Task ClearCompletedAsync(
        bool deleteFiles,
        CancellationToken cancellationToken = default);

    Task SetDownloadDirectoryAsync(
        string directoryPath,
        CancellationToken cancellationToken = default);
}