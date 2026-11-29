using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Downloads;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public enum DownloadFilter
{
    All,
    Active,
    Completed
}

public sealed record QualityOption(AudioQuality Value, string Label);

public sealed partial class DownloadsViewModel : PageViewModel
{
    private readonly IDownloadManager _downloads;
    private readonly IAppSettingsService _settings;
    private readonly DialogService _dialogs;
    private readonly ToastService _toast;
    private readonly PlayerViewModel _player;
    private readonly Dictionary<string, DownloadRowViewModel> _rows = [];
    private bool _suppressQualitySave;

    public DownloadsViewModel(
        IDownloadManager downloads,
        IAppSettingsService settings,
        DialogService dialogs,
        ToastService toast,
        PlayerViewModel player)
    {
        _downloads = downloads;
        _settings = settings;
        _dialogs = dialogs;
        _toast = toast;
        _player = player;

        QualityOptions =
        [
            new QualityOption(
                AudioQuality.Standard,
                $"{UiText.AudioQualityLabel(AudioQuality.Standard)} · 128K"),
            new QualityOption(
                AudioQuality.High,
                $"{UiText.AudioQualityLabel(AudioQuality.High)} · 192K"),
            new QualityOption(
                AudioQuality.VeryHigh,
                $"{UiText.AudioQualityLabel(AudioQuality.VeryHigh)} · 320K")
        ];

        _downloads.TaskUpdated += OnTaskUpdated;
        _downloads.TasksChanged += OnTasksChanged;
    }

    public override string Title => L.T("下载管理");

    public ObservableCollection<DownloadRowViewModel> VisibleItems { get; } = [];

    public IReadOnlyList<QualityOption> QualityOptions { get; }

    [ObservableProperty]
    private DownloadFilter _selectedFilter = DownloadFilter.All;

    [ObservableProperty]
    private QualityOption? _selectedQuality;

    [ObservableProperty]
    private string _downloadDirectory = string.Empty;

    [ObservableProperty]
    private int _activeCount;

    [ObservableProperty]
    private int _completedCount;

    [ObservableProperty]
    private string _totalSpeedText = "0 KB/s";

    public bool IsAllFilter => SelectedFilter == DownloadFilter.All;

    public bool IsActiveFilter => SelectedFilter == DownloadFilter.Active;

    public bool IsCompletedFilter => SelectedFilter == DownloadFilter.Completed;

    public bool HasVisibleItems => VisibleItems.Count > 0;

    public bool IsEmpty => VisibleItems.Count == 0;

    public bool HasActiveDownloads => ActiveCount > 0;

    public bool HasCompletedDownloads => CompletedCount > 0;

    public string EmptyMessage => SelectedFilter switch
    {
        DownloadFilter.Active => L.T("当前没有进行中的下载任务"),
        DownloadFilter.Completed => L.T("还没有下载完成的歌曲"),
        _ => L.T("下载队列还是空的，去挑几首歌吧")
    };

    partial void OnSelectedFilterChanged(DownloadFilter value)
    {
        OnPropertyChanged(nameof(IsAllFilter));
        OnPropertyChanged(nameof(IsActiveFilter));
        OnPropertyChanged(nameof(IsCompletedFilter));
        OnPropertyChanged(nameof(EmptyMessage));
        ApplyFilter();
    }

    partial void OnSelectedQualityChanged(QualityOption? value)
    {
        if (_suppressQualitySave || value is null)
        {
            return;
        }

        _ = SaveQualityAsync(value);
    }

    protected override async Task LoadCoreAsync()
    {
        await _downloads.InitializeAsync();
        DownloadDirectory = _downloads.DownloadDirectory;

        _suppressQualitySave = true;
        SelectedQuality = QualityOptions.FirstOrDefault(
            option => option.Value == _settings.Current.DownloadQuality) ?? QualityOptions[^1];
        _suppressQualitySave = false;

        RebuildAll();
    }

    protected override void OnDisposed()
    {
        _downloads.TaskUpdated -= OnTaskUpdated;
        _downloads.TasksChanged -= OnTasksChanged;
        base.OnDisposed();
    }

    [RelayCommand]
    private void SetAllFilter() => SelectedFilter = DownloadFilter.All;

    [RelayCommand]
    private void SetActiveFilter() => SelectedFilter = DownloadFilter.Active;

    [RelayCommand]
    private void SetCompletedFilter() => SelectedFilter = DownloadFilter.Completed;

    [RelayCommand]
    private void SelectQuality(QualityOption? option)
    {
        if (option is not null)
        {
            SelectedQuality = option;
        }
    }

    [RelayCommand]
    private async Task BrowseDirectoryAsync()
    {
        try
        {
            var selected = _dialogs.PickFolder(_downloads.DownloadDirectory);
            if (string.IsNullOrWhiteSpace(selected))
            {
                return;
            }

            await _downloads.SetDownloadDirectoryAsync(selected);
            DownloadDirectory = _downloads.DownloadDirectory;
            _toast.Show(L.T("下载目录已更新"));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("无法更改下载目录：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private void OpenDirectory()
    {
        try
        {
            _dialogs.OpenFolder(_downloads.DownloadDirectory);
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("无法打开下载目录：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private void PauseAll() => _downloads.PauseAll();

    [RelayCommand]
    private void ResumeAll() => _downloads.ResumeAll();

    [RelayCommand]
    private async Task ClearCompletedAsync()
    {
        if (!_dialogs.Confirm(
                L.T("清除已完成任务"),
                L.T("将清除已完成任务的记录，已下载的音乐文件会保留。是否继续？")))
        {
            return;
        }

        try
        {
            await _downloads.ClearCompletedAsync(deleteFiles: false);
            _toast.Show(L.T("已清除完成记录"));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("清除失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private void Pause(DownloadRowViewModel? row)
    {
        if (row is not null)
        {
            _downloads.Pause(row.Id);
        }
    }

    [RelayCommand]
    private void Resume(DownloadRowViewModel? row)
    {
        if (row is not null)
        {
            _downloads.Resume(row.Id);
        }
    }

    [RelayCommand]
    private void Cancel(DownloadRowViewModel? row)
    {
        if (row is not null)
        {
            _downloads.Cancel(row.Id);
        }
    }

    [RelayCommand]
    private void Retry(DownloadRowViewModel? row)
    {
        if (row is not null)
        {
            _downloads.Retry(row.Id);
        }
    }

    [RelayCommand]
    private async Task RemoveAsync(DownloadRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        var message = row.IsCompleted
            ? L.F("将删除“{0}”的本地文件和下载记录，此操作无法撤销。是否继续？", row.Title)
            : L.F("将移除“{0}”的下载任务并清理临时文件。是否继续？", row.Title);

        if (!_dialogs.Confirm(L.T("删除下载"), message))
        {
            return;
        }

        try
        {
            await _downloads.RemoveAsync(row.Id, deleteFile: true);
            _toast.Show(L.T("下载任务已删除"));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("删除失败：{0}", exception.Message), true);
        }
    }

    [RelayCommand]
    private async Task PlayDownloadedAsync(DownloadRowViewModel? row)
    {
        if (row?.FilePath is null || !File.Exists(row.FilePath))
        {
            _toast.Show(L.T("本地文件不存在，可能已被移动。"), true);
            return;
        }

        var song = new Song(
            row.Snapshot.SongId,
            row.Title,
            row.Artist,
            string.Empty,
            row.CoverUrl,
            TimeSpan.Zero);

        await _player.PlayLocalFileAsync(song, row.FilePath);
    }

    [RelayCommand]
    private void Reveal(DownloadRowViewModel? row)
    {
        try
        {
            if (row?.FilePath is not null && File.Exists(row.FilePath))
            {
                _dialogs.RevealFile(row.FilePath);
            }
            else
            {
                _dialogs.OpenFolder(_downloads.DownloadDirectory);
            }
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("无法打开目录：{0}", exception.Message), true);
        }
    }

    private void OnTaskUpdated(object? sender, DownloadTaskSnapshot snapshot)
    {
        if (!System.Windows.Application.Current.Dispatcher.CheckAccess())
        {
            System.Windows.Application.Current.Dispatcher.BeginInvoke(() => ApplyUpdate(snapshot));
            return;
        }

        ApplyUpdate(snapshot);
    }

    private void OnTasksChanged(object? sender, EventArgs e)
    {
        if (!System.Windows.Application.Current.Dispatcher.CheckAccess())
        {
            System.Windows.Application.Current.Dispatcher.BeginInvoke(RebuildAll);
            return;
        }

        RebuildAll();
    }

    private void ApplyUpdate(DownloadTaskSnapshot snapshot)
    {
        if (!_rows.TryGetValue(snapshot.Id, out var row))
        {
            RebuildAll();
            return;
        }

        var oldFilter = FilterOf(row.Snapshot.Status);
        row.Update(snapshot);
        var newFilter = FilterOf(snapshot.Status);

        UpdateSummary();
        if (SelectedFilter != DownloadFilter.All &&
            (oldFilter != newFilter || row.IsCompleted || row.IsCanceled))
        {
            ApplyFilter();
        }
    }

    private void RebuildAll()
    {
        var snapshots = _downloads.Snapshot;
        var activeIds = snapshots.Select(snapshot => snapshot.Id).ToHashSet();

        foreach (var staleId in _rows.Keys.Where(id => !activeIds.Contains(id)).ToArray())
        {
            _rows.Remove(staleId);
        }

        foreach (var snapshot in snapshots)
        {
            if (_rows.TryGetValue(snapshot.Id, out var existing))
            {
                existing.Update(snapshot);
            }
            else
            {
                _rows[snapshot.Id] = new DownloadRowViewModel(snapshot);
            }
        }

        ApplyFilter();
        UpdateSummary();
    }

    private void ApplyFilter()
    {
        var rows = _rows.Values
            .Where(row => SelectedFilter switch
            {
                DownloadFilter.Active => FilterOf(row.Snapshot.Status) == DownloadFilter.Active,
                DownloadFilter.Completed => FilterOf(row.Snapshot.Status) == DownloadFilter.Completed,
                _ => true
            })
            .OrderByDescending(row => row.Snapshot.CreatedAt)
            .ToArray();

        VisibleItems.Clear();
        foreach (var row in rows)
        {
            VisibleItems.Add(row);
        }

        OnPropertyChanged(nameof(HasVisibleItems));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void UpdateSummary()
    {
        var snapshots = _rows.Values.Select(row => row.Snapshot).ToArray();
        ActiveCount = snapshots.Count(snapshot =>
            snapshot.Status is DownloadStatus.Queued
                or DownloadStatus.Downloading
                or DownloadStatus.Paused);
        CompletedCount = snapshots.Count(snapshot => snapshot.Status == DownloadStatus.Completed);
        var speed = snapshots
            .Where(snapshot => snapshot.Status == DownloadStatus.Downloading)
            .Sum(snapshot => snapshot.BytesPerSecond);
        TotalSpeedText = UiText.Speed(speed);

        OnPropertyChanged(nameof(HasActiveDownloads));
        OnPropertyChanged(nameof(HasCompletedDownloads));
    }

    private async Task SaveQualityAsync(QualityOption option)
    {
        try
        {
            await _settings.UpdateAsync(settings => settings with
            {
                DownloadQuality = option.Value
            });
            _toast.Show(L.F("后续下载将使用{0}", UiText.AudioQualityLabel(option.Value)));
        }
        catch (Exception exception)
        {
            _toast.Show(L.F("保存音质设置失败：{0}", exception.Message), true);
        }
    }

    private static DownloadFilter FilterOf(DownloadStatus status) => status switch
    {
        DownloadStatus.Queued or DownloadStatus.Downloading or DownloadStatus.Paused =>
            DownloadFilter.Active,
        DownloadStatus.Completed => DownloadFilter.Completed,
        _ => DownloadFilter.All
    };
}