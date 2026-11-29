using CommunityToolkit.Mvvm.ComponentModel;
using QMusic.Application.Localization;
using QMusic.Domain.Downloads;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class DownloadRowViewModel : ObservableObject
{
    public DownloadRowViewModel(DownloadTaskSnapshot snapshot)
    {
        _snapshot = snapshot;
    }

    [ObservableProperty]
    private DownloadTaskSnapshot _snapshot;

    public void Update(DownloadTaskSnapshot snapshot) => Snapshot = snapshot;

    public string Id => Snapshot.Id;

    public string Title => Snapshot.Title;

    public string Artist => Snapshot.Artist;

    public string CoverUrl => Snapshot.CoverUrl;

    public string? FilePath => Snapshot.FilePath;

    public string QualityText => $"{UiText.AudioQualityShortLabel(Snapshot.Quality)} · MP3";

    public string StatusText => UiText.DownloadStatusLabel(Snapshot.Status);

    public string ProgressText => $"{Snapshot.Progress:0}%";

    public string SizeText => Snapshot.TotalBytes > 0
        ? $"{UiText.FileSize(Snapshot.ReceivedBytes)} / {UiText.FileSize(Snapshot.TotalBytes)}"
        : UiText.FileSize(Snapshot.ReceivedBytes);

    public string SpeedText => UiText.Speed(Snapshot.BytesPerSecond);

    public string DetailText => Snapshot.Status switch
    {
        DownloadStatus.Queued => L.T("等待下载…"),
        DownloadStatus.Downloading =>
            $"{SizeText}  ·  {SpeedText}",
        DownloadStatus.Paused =>
            L.F("已暂停  ·  {0}", SizeText),
        DownloadStatus.Completed =>
            $"{QualityText}  ·  {UiText.FileSize(Snapshot.TotalBytes)}",
        DownloadStatus.Failed =>
            string.IsNullOrWhiteSpace(Snapshot.Error) ? L.T("下载失败") : Snapshot.Error,
        DownloadStatus.Canceled =>
            L.T("已取消，可重新下载"),
        _ => string.Empty
    };

    public bool IsDownloading => Snapshot.Status == DownloadStatus.Downloading;

    public bool IsPaused => Snapshot.Status == DownloadStatus.Paused;

    public bool IsCompleted => Snapshot.Status == DownloadStatus.Completed;

    public bool IsFailed => Snapshot.Status == DownloadStatus.Failed;

    public bool IsCanceled => Snapshot.Status == DownloadStatus.Canceled;

    public bool CanPause =>
        Snapshot.Status is DownloadStatus.Queued or DownloadStatus.Downloading;

    public bool CanResume => Snapshot.Status == DownloadStatus.Paused;

    public bool CanCancel =>
        Snapshot.Status is DownloadStatus.Queued
            or DownloadStatus.Downloading
            or DownloadStatus.Paused;

    public bool CanRetry =>
        Snapshot.Status is DownloadStatus.Failed or DownloadStatus.Canceled;

    public bool CanPlay => Snapshot.Status == DownloadStatus.Completed;

    public bool CanReveal => Snapshot.Status == DownloadStatus.Completed;

    public bool ShowProgress => Snapshot.Status != DownloadStatus.Completed;

    partial void OnSnapshotChanged(DownloadTaskSnapshot value) =>
        OnPropertyChanged(string.Empty);
}