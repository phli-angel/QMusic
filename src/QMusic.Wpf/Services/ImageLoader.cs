using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace QMusic.Wpf.Services;

public static class ImageLoader
{
    private static readonly HttpClient Http = CreateHttpClient();
    private static readonly ConcurrentDictionary<string, BitmapImage> MemoryCache = [];
    private static readonly ConcurrentDictionary<string, Task<BitmapImage?>> InFlight = [];
    private static readonly SemaphoreSlim DownloadSlots = new(6, 6);
    private static readonly string CacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QMusic",
        "image-cache");

    public static async Task<BitmapImage?> LoadAsync(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return null;
        }

        if (!source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !source.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return LoadLocal(source);
        }

        if (MemoryCache.TryGetValue(source, out var cached))
        {
            return cached;
        }

        var task = InFlight.GetOrAdd(source, LoadRemoteAsync);
        try
        {
            return await task.ConfigureAwait(false);
        }
        finally
        {
            InFlight.TryRemove(source, out _);
        }
    }

    private static async Task<BitmapImage?> LoadRemoteAsync(string source)
    {
        var cachePath = Path.Combine(CacheDirectory, Hash(source) + ".img");
        try
        {
            if (File.Exists(cachePath))
            {
                try
                {
                    var cachedBytes = await File.ReadAllBytesAsync(cachePath).ConfigureAwait(false);
                    var cachedImage = Decode(cachedBytes);
                    if (cachedImage is not null)
                    {
                        MemoryCache[source] = cachedImage;
                        return cachedImage;
                    }

                    File.Delete(cachePath);
                }
                catch (IOException)
                {
                }
            }

            var bytes = await DownloadBytesAsync(source).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0)
            {
                return null;
            }

            var image = Decode(bytes);
            if (image is null)
            {
                return null;
            }

            MemoryCache[source] = image;
            _ = PersistAsync(cachePath, bytes);
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static async Task<byte[]?> DownloadBytesAsync(string source)
    {
        var curlPath = Path.Combine(Environment.SystemDirectory, "curl.exe");
        if (File.Exists(curlPath))
        {
            var bytes = await DownloadWithCurlAsync(curlPath, source).ConfigureAwait(false);
            if (bytes is not null)
            {
                return bytes;
            }
        }

        return await DownloadWithHttpAsync(source).ConfigureAwait(false);
    }

    private static async Task<byte[]?> DownloadWithCurlAsync(string curlPath, string source)
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), "QMusic");
        Directory.CreateDirectory(tempDirectory);
        var tempFile = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".img");

        await DownloadSlots.WaitAsync().ConfigureAwait(false);
        try
        {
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
            startInfo.ArgumentList.Add("--compressed");
            startInfo.ArgumentList.Add("--max-time");
            startInfo.ArgumentList.Add("25");
            startInfo.ArgumentList.Add("-H");
            startInfo.ArgumentList.Add("Referer: https://music.163.com/");
            startInfo.ArgumentList.Add("-H");
            startInfo.ArgumentList.Add(
                "User-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64) " +
                "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            startInfo.ArgumentList.Add("-o");
            startInfo.ArgumentList.Add(tempFile);
            startInfo.ArgumentList.Add(source);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var process = new Process { StartInfo = startInfo };

            try
            {
                process.Start();
                _ = process.StandardError.ReadToEndAsync(timeout.Token);
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                if (process.ExitCode == 0 && File.Exists(tempFile))
                {
                    var bytes = await File.ReadAllBytesAsync(tempFile).ConfigureAwait(false);
                    return bytes.Length > 0 ? bytes : null;
                }
            }
            catch (Exception)
            {
                TryKill(process);
            }
        }
        finally
        {
            DownloadSlots.Release();
            try
            {
                if (File.Exists(tempFile))
                {
                    File.Delete(tempFile);
                }
            }
            catch (IOException)
            {
            }
        }

        return null;
    }

    private static async Task<byte[]?> DownloadWithHttpAsync(string source)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, source);
            request.Headers.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
                "(KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            request.Headers.Referrer = new Uri("https://music.163.com/");
            using var response = await Http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            return null;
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

    private static BitmapImage? LoadLocal(string source)
    {
        try
        {
            var uri = source.StartsWith("pack:", StringComparison.OrdinalIgnoreCase)
                ? new Uri(source, UriKind.Absolute)
                : new Uri(source, UriKind.RelativeOrAbsolute);

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = uri;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.EndInit();
            if (bitmap.CanFreeze)
            {
                bitmap.Freeze();
            }

            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static BitmapImage? Decode(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 420;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            if (bitmap.CanFreeze)
            {
                bitmap.Freeze();
            }

            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static async Task PersistAsync(string cachePath, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(CacheDirectory);
            var temporaryFile = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(temporaryFile, bytes).ConfigureAwait(false);
            File.Move(temporaryFile, cachePath, true);
        }
        catch (Exception)
        {
        }
    }

    private static string Hash(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = true,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };

        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(25)
        };
    }
}