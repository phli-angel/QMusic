using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Application.Models;
using QMusic.Domain.Downloads;
using QMusic.Domain.Music;

namespace QMusic.Infrastructure.Downloads;

public sealed class DownloadManager : IDownloadManager
{
    private const int MaxConcurrentDownloads = 3;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IMusicCatalogService _catalog;
    private readonly IAppSettingsService _settings;
    private readonly HttpClient _http;
    private readonly SynchronizationContext? _uiContext;
    private readonly SemaphoreSlim _downloadSlots = new(MaxConcurrentDownloads, MaxConcurrentDownloads);
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private readonly object _sync = new();
    private readonly Dictionary<string, DownloadEntry> _entries = [];
    private readonly string _stateFile;

    private string _downloadDirectory;
    private bool _initialized;

    public DownloadManager(
        IMusicCatalogService catalog,
        IAppSettingsService settings,
        HttpClient http)
    {
        _catalog = catalog;
        _settings = settings;
        _http = http;
        _uiContext = SynchronizationContext.Current;
        _downloadDirectory = settings.Current.DownloadDirectory;

        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QMusic");
        _stateFile = Path.Combine(dataDirectory, "downloads.json");
    }

    public string DownloadDirectory
    {
        get
        {
            lock (_sync)
            {
                return _downloadDirectory;
            }
        }
    }

    public IReadOnlyList<DownloadTaskSnapshot> Snapshot
    {
        get
        {
            lock (_sync)
            {
                return _entries.Values
                    .OrderByDescending(entry => entry.CreatedAt)
                    .Select(ToSnapshot)
                    .ToArray();
            }
        }
    }

    public event EventHandler<DownloadTaskSnapshot>? TaskUpdated;

    public event EventHandler? TasksChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_initialized)
        {
            return;
        }

        Directory.CreateDirectory(_downloadDirectory);
        if (!File.Exists(_stateFile))
        {
            _initialized = true;
            return;
        }

        try
        {
            await using var stream = File.OpenRead(_stateFile);
            var records = await JsonSerializer.DeserializeAsync<List<DownloadRecord>>(
                stream,
                JsonOptions,
                cancellationToken) ?? [];

            lock (_sync)
            {
                foreach (var record in records)
                {
                    var entry = DownloadEntry.FromRecord(record);
                    var partPath = entry.PartFilePath;

                    if (record.Status == DownloadStatus.Completed)
                    {
                        if (string.IsNullOrWhiteSpace(entry.FilePath) || !File.Exists(entry.FilePath))
                        {
                            entry.Status = DownloadStatus.Failed;
                            entry.Error = L.T("本地文件已被移动或删除。");
                            entry.ReceivedBytes = 0;
                            entry.TotalBytes = 0;
                        }
                    }
                    else if (record.Status is DownloadStatus.Downloading or DownloadStatus.Queued)
                    {
                        entry.Status = DownloadStatus.Paused;
                        entry.ReceivedBytes = partPath is not null && File.Exists(partPath)
                            ? new FileInfo(partPath).Length
                            : 0;
                    }
                    else if (record.Status == DownloadStatus.Paused &&
                             (partPath is null || !File.Exists(partPath)))
                    {
                        entry.ReceivedBytes = 0;
                    }
                    else if (record.Status == DownloadStatus.Canceled)
                    {
                        entry.ReceivedBytes = 0;
                    }

                    _entries[entry.Id] = entry;
                }
            }
        }
        catch (JsonException)
        {
            // A damaged state file should not prevent the application from starting.
        }

        _initialized = true;
        Post(() => TasksChanged?.Invoke(this, EventArgs.Empty));
    }

    public async Task<DownloadTaskSnapshot> EnqueueAsync(
        Song song,
        AudioQuality quality,
        CancellationToken cancellationToken = default)
    {
        if (song.Id <= 0)
        {
            throw new ArgumentException(L.T("歌曲信息无效。"), nameof(song));
        }

        DownloadEntry entry;
        bool added = false;

        lock (_sync)
        {
            var existing = _entries.Values.FirstOrDefault(item =>
                item.Song.Id == song.Id &&
                item.Quality == quality &&
                item.Status != DownloadStatus.Failed &&
                item.Status != DownloadStatus.Canceled);

            if (existing is not null)
            {
                return ToSnapshot(existing);
            }

            Directory.CreateDirectory(_downloadDirectory);
            var paths = BuildUniquePaths(_downloadDirectory, song, quality);
            entry = new DownloadEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                Song = song,
                Quality = quality,
                Status = DownloadStatus.Queued,
                FilePath = paths.TargetPath,
                PartFilePath = paths.PartPath,
                CreatedAt = DateTimeOffset.Now
            };
            _entries[entry.Id] = entry;
            added = true;
        }

        if (added)
        {
            var snapshot = SnapshotOf(entry);
            Post(() =>
            {
                TasksChanged?.Invoke(this, EventArgs.Empty);
                TaskUpdated?.Invoke(this, snapshot);
            });
            await PersistAsync(cancellationToken).ConfigureAwait(false);
            StartWorker(entry);
        }

        return SnapshotOf(entry);
    }

    public async Task EnqueueRangeAsync(
        IEnumerable<Song> songs,
        AudioQuality quality,
        CancellationToken cancellationToken = default)
    {
        foreach (var song in songs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await EnqueueAsync(song, quality, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Pause(string taskId)
    {
        DownloadEntry? entry;
        CancellationTokenSource? cts = null;

        lock (_sync)
        {
            if (!_entries.TryGetValue(taskId, out entry))
            {
                return;
            }

            if (entry.Status is not (DownloadStatus.Queued or DownloadStatus.Downloading))
            {
                return;
            }

            entry.Status = DownloadStatus.Paused;
            entry.BytesPerSecond = 0;
            cts = entry.Cancellation;
        }

        cts?.Cancel();
        PublishUpdate(entry);
        ScheduleSave();
    }

    public void Resume(string taskId)
    {
        DownloadEntry? entry;

        lock (_sync)
        {
            if (!_entries.TryGetValue(taskId, out entry) ||
                entry.Status is not (DownloadStatus.Paused or DownloadStatus.Failed) ||
                entry.Worker is { IsCompleted: false })
            {
                return;
            }

            entry.Status = DownloadStatus.Queued;
            entry.Error = null;
            entry.BytesPerSecond = 0;
        }

        PublishUpdate(entry);
        ScheduleSave();
        StartWorker(entry);
    }

    public void Cancel(string taskId)
    {
        DownloadEntry? entry;
        CancellationTokenSource? cts = null;

        lock (_sync)
        {
            if (!_entries.TryGetValue(taskId, out entry) || entry.Status == DownloadStatus.Completed)
            {
                return;
            }

            entry.Status = DownloadStatus.Canceled;
            entry.BytesPerSecond = 0;
            entry.Error = null;
            cts = entry.Cancellation;
        }

        cts?.Cancel();
        PublishUpdate(entry);
        ScheduleSave();
    }

    public void Retry(string taskId)
    {
        DownloadEntry? entry;

        lock (_sync)
        {
            if (!_entries.TryGetValue(taskId, out entry) ||
                entry.Status is not (DownloadStatus.Failed or DownloadStatus.Canceled) ||
                entry.Worker is { IsCompleted: false })
            {
                return;
            }

            entry.Status = DownloadStatus.Queued;
            entry.Error = null;
            entry.BytesPerSecond = 0;
        }

        PublishUpdate(entry);
        ScheduleSave();
        StartWorker(entry);
    }

    public void PauseAll()
    {
        string[] taskIds;
        lock (_sync)
        {
            taskIds = _entries.Values
                .Where(entry => entry.Status is DownloadStatus.Queued or DownloadStatus.Downloading)
                .Select(entry => entry.Id)
                .ToArray();
        }

        foreach (var taskId in taskIds)
        {
            Pause(taskId);
        }
    }

    public void ResumeAll()
    {
        string[] taskIds;
        lock (_sync)
        {
            taskIds = _entries.Values
                .Where(entry => entry.Status == DownloadStatus.Paused)
                .Select(entry => entry.Id)
                .ToArray();
        }

        foreach (var taskId in taskIds)
        {
            Resume(taskId);
        }
    }

    public async Task RemoveAsync(
        string taskId,
        bool deleteFile,
        CancellationToken cancellationToken = default)
    {
        DownloadEntry? entry;
        Task? worker = null;
        CancellationTokenSource? cts = null;

        lock (_sync)
        {
            if (!_entries.TryGetValue(taskId, out entry))
            {
                return;
            }

            cts = entry.Cancellation;
            worker = entry.Worker;
            entry.Removed = true;
            entry.Status = DownloadStatus.Canceled;
            entry.BytesPerSecond = 0;
        }

        cts?.Cancel();
        if (worker is not null)
        {
            try
            {
                await worker.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        string[] paths;
        lock (_sync)
        {
            paths = new[] { entry.FilePath, entry.PartFilePath }
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct()
                .ToArray()!;
            _entries.Remove(taskId);
        }

        if (deleteFile)
        {
            foreach (var path in paths)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        await PersistAsync(cancellationToken).ConfigureAwait(false);
        Post(() =>
        {
            TasksChanged?.Invoke(this, EventArgs.Empty);
            TaskUpdated?.Invoke(this, ToSnapshot(entry));
        });
    }

    public async Task ClearCompletedAsync(
        bool deleteFiles,
        CancellationToken cancellationToken = default)
    {
        DownloadEntry[] completed;
        lock (_sync)
        {
            completed = _entries.Values
                .Where(entry => entry.Status == DownloadStatus.Completed)
                .ToArray();

            foreach (var entry in completed)
            {
                _entries.Remove(entry.Id);
            }
        }

        if (deleteFiles)
        {
            foreach (var entry in completed)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!string.IsNullOrWhiteSpace(entry.FilePath) && File.Exists(entry.FilePath))
                {
                    try
                    {
                        File.Delete(entry.FilePath);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
            }
        }

        await PersistAsync(cancellationToken).ConfigureAwait(false);
        Post(() => TasksChanged?.Invoke(this, EventArgs.Empty));
    }

    public async Task SetDownloadDirectoryAsync(
        string directoryPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new ArgumentException(L.T("下载目录不能为空。"), nameof(directoryPath));
        }

        var fullPath = Path.GetFullPath(directoryPath.Trim());
        Directory.CreateDirectory(fullPath);

        await _settings.UpdateAsync(
            current => current with { DownloadDirectory = fullPath },
            cancellationToken).ConfigureAwait(false);

        lock (_sync)
        {
            _downloadDirectory = fullPath;
        }
    }

    private void StartWorker(DownloadEntry entry)
    {
        CancellationTokenSource cancellation;

        lock (_sync)
        {
            if (entry.Removed ||
                entry.Status != DownloadStatus.Queued ||
                entry.Worker is { IsCompleted: false })
            {
                return;
            }

            cancellation = new CancellationTokenSource();
            entry.Cancellation = cancellation;
            entry.Worker = Task.Run(() => RunWorkerAsync(entry, cancellation));
        }
    }

    private async Task RunWorkerAsync(
        DownloadEntry entry,
        CancellationTokenSource cancellation)
    {
        var token = cancellation.Token;
        var acquiredSlot = false;

        try
        {
            await _downloadSlots.WaitAsync(token).ConfigureAwait(false);
            acquiredSlot = true;

            lock (_sync)
            {
                if (entry.Removed ||
                    entry.Status == DownloadStatus.Paused ||
                    entry.Status == DownloadStatus.Canceled ||
                    entry.Status == DownloadStatus.Completed)
                {
                    return;
                }

                entry.Status = DownloadStatus.Downloading;
                entry.Error = null;
                entry.BytesPerSecond = 0;
            }

            PublishUpdate(entry);

            var stream = await _catalog
                .GetAudioStreamAsync(entry.Song.Id, entry.Quality, token)
                .ConfigureAwait(false);

            if (stream is null || string.IsNullOrWhiteSpace(stream.Url))
            {
                throw new InvalidOperationException(L.T("该歌曲暂无可用下载地址，可能受版权限制。"));
            }

            var targetPath = entry.FilePath
                ?? throw new InvalidOperationException(L.T("下载文件路径无效。"));
            var partPath = entry.PartFilePath
                ?? throw new InvalidOperationException(L.T("下载临时文件路径无效。"));

            var targetDirectory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrWhiteSpace(targetDirectory))
            {
                Directory.CreateDirectory(targetDirectory);
            }

            var existingLength = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
            using var request = new HttpRequestMessage(HttpMethod.Get, stream.Url);
            request.Headers.Referrer = new Uri("https://music.163.com/");
            if (existingLength > 0)
            {
                request.Headers.Range = new RangeHeaderValue(existingLength, null);
            }

            using var response = await _http.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    token)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable &&
                existingLength > 0)
            {
                lock (_sync)
                {
                    entry.ReceivedBytes = existingLength;
                    entry.TotalBytes = Math.Max(stream.SizeBytes, existingLength);
                }

                FinalizeFile(entry, existingLength);
                return;
            }

            response.EnsureSuccessStatusCode();

            var append = existingLength > 0 && response.StatusCode == HttpStatusCode.PartialContent;
            if (!append)
            {
                existingLength = 0;
            }

            var totalBytes = ResolveTotalBytes(response, existingLength, stream.SizeBytes);
            lock (_sync)
            {
                entry.TotalBytes = totalBytes;
                entry.ReceivedBytes = existingLength;
            }

            PublishUpdate(entry);

            await using var responseStream = await response.Content
                .ReadAsStreamAsync(token)
                .ConfigureAwait(false);

            var received = existingLength;

            await using (var fileStream = new FileStream(
                             partPath,
                             append ? FileMode.Append : FileMode.Create,
                             FileAccess.Write,
                             FileShare.Read,
                             128 * 1024,
                             useAsync: true))
            {
                var buffer = new byte[128 * 1024];
                var speedWindowBytes = received;
                var speedWindow = Stopwatch.StartNew();

                while (true)
                {
                    var read = await responseStream.ReadAsync(buffer, token).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }

                    await fileStream.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                    received += read;

                    if (speedWindow.ElapsedMilliseconds >= 300)
                    {
                        var speed = (received - speedWindowBytes) / speedWindow.Elapsed.TotalSeconds;
                        speedWindowBytes = received;
                        speedWindow.Restart();

                        lock (_sync)
                        {
                            entry.ReceivedBytes = received;
                            entry.BytesPerSecond = Math.Max(0, speed);
                        }

                        PublishUpdate(entry);
                    }
                }

                await fileStream.FlushAsync(token).ConfigureAwait(false);
            }

            if (totalBytes > 0 && received < totalBytes)
            {
                throw new IOException(L.T("连接中断，文件尚未下载完整，可稍后继续。"));
            }

            FinalizeFile(entry, received);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            lock (_sync)
            {
                entry.BytesPerSecond = 0;
                if (entry.Status is not (DownloadStatus.Paused or DownloadStatus.Canceled))
                {
                    entry.Status = DownloadStatus.Paused;
                }
            }
        }
        catch (Exception exception)
        {
            lock (_sync)
            {
                entry.BytesPerSecond = 0;
                if (entry.Status is not (DownloadStatus.Paused or DownloadStatus.Canceled))
                {
                    entry.Status = DownloadStatus.Failed;
                    entry.Error = exception.Message;
                }
            }
        }
        finally
        {
            if (acquiredSlot)
            {
                _downloadSlots.Release();
            }

            var shouldDeletePart = false;
            lock (_sync)
            {
                if (entry.Status == DownloadStatus.Canceled && !string.IsNullOrWhiteSpace(entry.PartFilePath))
                {
                    shouldDeletePart = true;
                }

                if (ReferenceEquals(entry.Cancellation, cancellation))
                {
                    entry.Cancellation = null;
                }

                entry.Worker = null;
            }

            if (shouldDeletePart && entry.PartFilePath is not null)
            {
                TryDelete(entry.PartFilePath);
            }

            cancellation.Dispose();
            PublishUpdate(entry);
            ScheduleSave();
        }
    }

    private void FinalizeFile(DownloadEntry entry, long received)
    {
        var partPath = entry.PartFilePath!;
        var targetPath = entry.FilePath!;

        if (File.Exists(targetPath))
        {
            targetPath = BuildAlternateTargetPath(targetPath);
            lock (_sync)
            {
                entry.FilePath = targetPath;
            }
        }

        File.Move(partPath, targetPath, true);

        lock (_sync)
        {
            entry.Status = DownloadStatus.Completed;
            entry.ReceivedBytes = received;
            entry.TotalBytes = received;
            entry.BytesPerSecond = 0;
            entry.Error = null;
            entry.CompletedAt = DateTimeOffset.Now;
        }

        PublishUpdate(entry);
        ScheduleSave();
    }

    private static long ResolveTotalBytes(
        HttpResponseMessage response,
        long existingLength,
        long fallbackSize)
    {
        if (response.Content.Headers.ContentRange?.Length is { } rangeLength)
        {
            return rangeLength;
        }

        if (response.Content.Headers.ContentLength is { } contentLength)
        {
            return existingLength + contentLength;
        }

        return fallbackSize;
    }

    private static (string TargetPath, string PartPath) BuildUniquePaths(
        string directory,
        Song song,
        AudioQuality quality)
    {
        var baseName = SanitizeFileName($"{song.Artist} - {song.Title}");
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = $"track-{song.Id}";
        }

        var qualityTag = quality switch
        {
            AudioQuality.Standard => L.T("标准"),
            AudioQuality.High => L.T("较高"),
            _ => L.T("高品质")
        };

        baseName = $"{baseName} [{qualityTag}]";

        var candidate = Path.Combine(directory, $"{baseName}.mp3");
        var index = 1;
        while (File.Exists(candidate) || File.Exists(candidate + ".part"))
        {
            candidate = Path.Combine(directory, $"{baseName} ({index}).mp3");
            index++;
        }

        return (candidate, candidate + ".part");
    }

    private static string BuildAlternateTargetPath(string desiredPath)
    {
        var directory = Path.GetDirectoryName(desiredPath) ?? string.Empty;
        var name = Path.GetFileNameWithoutExtension(desiredPath);
        var extension = Path.GetExtension(desiredPath);

        for (var index = 1; index < 1000; index++)
        {
            var candidate = Path.Combine(directory, $"{name} ({index}){extension}");
            if (!File.Exists(candidate) && !File.Exists(candidate + ".part"))
            {
                return candidate;
            }
        }

        return desiredPath;
    }

    private static string SanitizeFileName(string fileName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = fileName
            .Select(character => invalid.Contains(character) ? '_' : character)
            .ToArray();
        var safe = new string(chars).Trim().TrimEnd('.');
        return safe.Length > 120 ? safe[..120] : safe;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private async Task PersistAsync(CancellationToken cancellationToken = default)
    {
        List<DownloadRecord> records;
        lock (_sync)
        {
            records = _entries.Values
                .Select(DownloadEntry.ToRecord)
                .ToList();
        }

        await _saveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_stateFile)!);
            var tempFile = _stateFile + ".tmp";
            await using (var stream = File.Create(tempFile))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    records,
                    JsonOptions,
                    cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempFile, _stateFile, true);
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private void ScheduleSave()
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await PersistAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Download progress remains usable even if the state file cannot be written.
            }
        });
    }

    private DownloadTaskSnapshot SnapshotOf(DownloadEntry entry)
    {
        lock (_sync)
        {
            return ToSnapshot(entry);
        }
    }

    private static DownloadTaskSnapshot ToSnapshot(DownloadEntry entry) =>
        new(
            entry.Id,
            entry.Song.Id,
            entry.Song.Title,
            entry.Song.Artist,
            entry.Song.CoverUrl,
            entry.Quality,
            entry.Status,
            entry.ReceivedBytes,
            entry.TotalBytes,
            entry.BytesPerSecond,
            entry.Status == DownloadStatus.Completed ? entry.FilePath : null,
            entry.Error,
            entry.CreatedAt,
            entry.CompletedAt);

    private void PublishUpdate(DownloadEntry entry)
    {
        var snapshot = SnapshotOf(entry);
        Post(() => TaskUpdated?.Invoke(this, snapshot));
    }

    private void Post(Action action)
    {
        if (_uiContext is null || SynchronizationContext.Current == _uiContext)
        {
            action();
            return;
        }

        _uiContext.Post(_ => action(), null);
    }

    private sealed class DownloadEntry
    {
        public required string Id { get; init; }
        public required Song Song { get; init; }
        public required AudioQuality Quality { get; init; }
        public required string? FilePath { get; set; }
        public required string? PartFilePath { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
        public DownloadStatus Status { get; set; }
        public long ReceivedBytes { get; set; }
        public long TotalBytes { get; set; }
        public double BytesPerSecond { get; set; }
        public string? Error { get; set; }
        public DateTimeOffset? CompletedAt { get; set; }
        public bool Removed { get; set; }
        public CancellationTokenSource? Cancellation { get; set; }
        public Task? Worker { get; set; }

        public static DownloadEntry FromRecord(DownloadRecord record) => new()
        {
            Id = record.Id,
            Song = new Song(
                record.SongId,
                record.Title,
                record.Artist,
                record.Album,
                record.CoverUrl,
                TimeSpan.FromTicks(record.DurationTicks)),
            Quality = record.Quality,
            FilePath = record.FilePath,
            PartFilePath = record.PartFilePath,
            Status = record.Status,
            ReceivedBytes = record.ReceivedBytes,
            TotalBytes = record.TotalBytes,
            Error = record.Error,
            CreatedAt = record.CreatedAt,
            CompletedAt = record.CompletedAt
        };

        public static DownloadRecord ToRecord(DownloadEntry entry) => new(
            entry.Id,
            entry.Song.Id,
            entry.Song.Title,
            entry.Song.Artist,
            entry.Song.Album,
            entry.Song.CoverUrl,
            entry.Song.Duration.Ticks,
            entry.Quality,
            entry.Status,
            entry.ReceivedBytes,
            entry.TotalBytes,
            entry.FilePath,
            entry.PartFilePath,
            entry.Error,
            entry.CreatedAt,
            entry.CompletedAt);
    }

    private sealed record DownloadRecord(
        string Id,
        long SongId,
        string Title,
        string Artist,
        string Album,
        string CoverUrl,
        long DurationTicks,
        AudioQuality Quality,
        DownloadStatus Status,
        long ReceivedBytes,
        long TotalBytes,
        string? FilePath,
        string? PartFilePath,
        string? Error,
        DateTimeOffset CreatedAt,
        DateTimeOffset? CompletedAt);
}