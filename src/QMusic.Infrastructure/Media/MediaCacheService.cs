using System.Diagnostics;
using System.IO;
using System.Net.Http;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Application.Models;

namespace QMusic.Infrastructure.Media;

public sealed class MediaCacheService : IMediaCacheService
{
    private const long MaxCacheBytes = 1_200L * 1024 * 1024;

    private readonly HttpClient _http;
    private readonly string _cacheDirectory;

    public MediaCacheService(HttpClient http)
    {
        _http = http;
        _cacheDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QMusic",
            "media-cache");
    }

    public string? FindCached(string cacheKey, string extension)
    {
        var path = BuildPath(cacheKey, extension);
        return File.Exists(path) && new FileInfo(path).Length > 0 ? path : null;
    }

    public async Task<string> GetOrDownloadAsync(
        string sourceUrl,
        string cacheKey,
        string extension,
        IProgress<MediaCacheProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var targetPath = BuildPath(cacheKey, extension);
        if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 0)
        {
            var existingLength = new FileInfo(targetPath).Length;
            progress?.Report(new MediaCacheProgress(existingLength, existingLength, 0));
            return targetPath;
        }

        Directory.CreateDirectory(_cacheDirectory);
        var partPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".part";

        try
        {
            if (!await DownloadAsync(sourceUrl, partPath, progress, cancellationToken))
            {
                throw new IOException(L.T("媒体下载失败。"));
            }

            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            File.Move(partPath, targetPath);
            var length = new FileInfo(targetPath).Length;
            progress?.Report(new MediaCacheProgress(length, length, 0));
            TrimCache(targetPath);
            return targetPath;
        }
        catch
        {
            TryDelete(partPath);
            throw;
        }
    }

    private async Task<bool> DownloadAsync(
        string sourceUrl,
        string partPath,
        IProgress<MediaCacheProgress>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, sourceUrl);
            request.Headers.Referrer = new Uri("https://music.163.com/");
            request.Headers.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
                "(KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");

            using var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? 0;
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var target = new FileStream(
                partPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.Read,
                128 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            var buffer = new byte[128 * 1024];
            var receivedBytes = 0L;
            var speedBytes = 0L;
            var speedWindow = Stopwatch.StartNew();
            progress?.Report(new MediaCacheProgress(0, totalBytes, 0));

            while (true)
            {
                var read = await source.ReadAsync(buffer, cancellationToken);
                if (read == 0)
                {
                    break;
                }

                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                receivedBytes += read;

                if (speedWindow.ElapsedMilliseconds >= 300)
                {
                    var speed = (receivedBytes - speedBytes) / speedWindow.Elapsed.TotalSeconds;
                    speedBytes = receivedBytes;
                    speedWindow.Restart();
                    progress?.Report(new MediaCacheProgress(receivedBytes, totalBytes, speed));
                }
            }

            await target.FlushAsync(cancellationToken);
            if (totalBytes > 0 && receivedBytes < totalBytes)
            {
                throw new IOException(L.T("媒体连接提前结束。"));
            }

            progress?.Report(new MediaCacheProgress(receivedBytes, receivedBytes, 0));
            return receivedBytes > 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return await DownloadWithSystemCurlAsync(sourceUrl, partPath, progress, cancellationToken);
        }
    }

    private static async Task<bool> DownloadWithSystemCurlAsync(
        string sourceUrl,
        string partPath,
        IProgress<MediaCacheProgress>? progress,
        CancellationToken cancellationToken)
    {
        var curlPath = Path.Combine(Environment.SystemDirectory, "curl.exe");
        if (!File.Exists(curlPath))
        {
            return false;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = curlPath,
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add("-sS");
        startInfo.ArgumentList.Add("--fail");
        startInfo.ArgumentList.Add("--location");
        startInfo.ArgumentList.Add("--max-time");
        startInfo.ArgumentList.Add("300");
        startInfo.ArgumentList.Add("-H");
        startInfo.ArgumentList.Add("Referer: https://music.163.com/");
        startInfo.ArgumentList.Add("-H");
        startInfo.ArgumentList.Add("User-Agent: Mozilla/5.0");
        startInfo.ArgumentList.Add("-o");
        startInfo.ArgumentList.Add(partPath);
        startInfo.ArgumentList.Add(sourceUrl);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(320));
        using var process = new Process { StartInfo = startInfo };

        try
        {
            process.Start();
            _ = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            if (process.ExitCode != 0 || !File.Exists(partPath))
            {
                return false;
            }

            var length = new FileInfo(partPath).Length;
            progress?.Report(new MediaCacheProgress(length, length, 0));
            return length > 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            throw;
        }
        catch (Exception)
        {
            TryKill(process);
            return false;
        }
    }

    private string BuildPath(string cacheKey, string extension)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safeKey = new string(cacheKey
            .Where(character => !invalid.Contains(character))
            .ToArray());
        var safeExtension = extension.StartsWith('.') ? extension : "." + extension;
        return Path.Combine(_cacheDirectory, safeKey + safeExtension);
    }

    private void TrimCache(string keepPath)
    {
        try
        {
            if (!Directory.Exists(_cacheDirectory))
            {
                return;
            }

            var files = new DirectoryInfo(_cacheDirectory)
                .GetFiles()
                .Where(file => !file.FullName.Equals(keepPath, StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => file.LastWriteTimeUtc)
                .ToList();

            var total = files.Sum(file => file.Length) + new FileInfo(keepPath).Length;
            foreach (var file in files)
            {
                if (total <= MaxCacheBytes)
                {
                    break;
                }

                total -= file.Length;
                TryDelete(file.FullName);
            }
        }
        catch (Exception)
        {
        }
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
        catch (Exception)
        {
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(true);
            }
        }
        catch (Exception)
        {
        }
    }
}