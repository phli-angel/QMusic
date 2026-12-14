using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QMusic.Wpf.Services;

public static class ImageLoader
{
    private static readonly int[] DecodeWidths = [96, 160, 256, 384, 512, 768, 1024];
    private const int BackdropSourceWidth = 160;
    private const long MemoryBudgetBytes = 96L * 1024 * 1024;
    private const int MaxMemoryEntries = 1200;
    private const long DiskBudgetBytes = 384L * 1024 * 1024;
    private const int MaxDiskFiles = 1600;

    private static readonly HttpClient Http = CreateHttpClient();
    private static readonly object CacheLock = new();
    private static readonly Dictionary<string, LinkedListNode<CacheEntry>> CacheIndex = new(StringComparer.Ordinal);
    private static readonly LinkedList<CacheEntry> CacheOrder = new();
    private static readonly ConcurrentDictionary<string, Task<BitmapSource?>> InFlight = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim DownloadSlots = new(6, 6);
    private static readonly string CacheDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "QMusic",
        "image-cache");
    private static long _cacheBytes;
    private static int _persistCount;
    private static int _trimScheduled;

    static ImageLoader()
    {
        ScheduleDiskTrim();
    }

    public static async Task<BitmapSource?> LoadAsync(string? source, int decodeWidth = 448)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return null;
        }

        var bucket = Bucketize(decodeWidth);
        var key = $"{bucket}|{source}";
        if (TryGetCached(key, out var cached))
        {
            return cached;
        }

        if (!IsRemote(source))
        {
            var local = DecodeLocal(source, bucket);
            if (local is not null)
            {
                AddToCache(key, local);
            }

            return local;
        }

        var task = InFlight.GetOrAdd(key, _ => LoadRemoteAsync(source, bucket, key));
        try
        {
            return await task.ConfigureAwait(false);
        }
        finally
        {
            RemoveInFlight(key, task);
        }
    }

    public static async Task<BitmapSource?> LoadBackdropAsync(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return null;
        }

        var key = "backdrop|" + source;
        if (TryGetCached(key, out var cached))
        {
            return cached;
        }

        var task = InFlight.GetOrAdd(key, _ => CreateBackdropAsync(source, key));
        try
        {
            return await task.ConfigureAwait(false);
        }
        finally
        {
            RemoveInFlight(key, task);
        }
    }

    private static async Task<BitmapSource?> CreateBackdropAsync(string source, string key)
    {
        var small = await LoadAsync(source, BackdropSourceWidth).ConfigureAwait(false);
        if (small is null)
        {
            return null;
        }

        var blurred = await Task.Run(() => Blur(small, radius: 9, passes: 3)).ConfigureAwait(false);
        if (blurred is not null)
        {
            AddToCache(key, blurred);
        }

        return blurred;
    }

    private static async Task<BitmapSource?> LoadRemoteAsync(string source, int decodeWidth, string key)
    {
        var cachePath = Path.Combine(CacheDirectory, Hash(source) + ".img");
        try
        {
            if (File.Exists(cachePath))
            {
                try
                {
                    var cachedBytes = await File.ReadAllBytesAsync(cachePath).ConfigureAwait(false);
                    var cachedImage = Decode(cachedBytes, decodeWidth);
                    if (cachedImage is not null)
                    {
                        AddToCache(key, cachedImage);
                        return cachedImage;
                    }

                    File.Delete(cachePath);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }

            var bytes = await DownloadBytesAsync(source).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0)
            {
                return null;
            }

            var image = Decode(bytes, decodeWidth);
            if (image is null)
            {
                return null;
            }

            AddToCache(key, image);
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

    private static BitmapSource? DecodeLocal(string source, int decodeWidth)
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
            bitmap.DecodePixelWidth = decodeWidth;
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

    private static BitmapImage? Decode(byte[] bytes, int decodeWidth)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = decodeWidth;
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

    private static BitmapSource? Blur(BitmapSource source, int radius, int passes)
    {
        try
        {
            BitmapSource pixelsSource = source.Format == PixelFormats.Bgra32
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            var width = pixelsSource.PixelWidth;
            var height = pixelsSource.PixelHeight;
            if (width <= 0 || height <= 0)
            {
                return null;
            }

            var stride = width * 4;
            var pixels = new byte[stride * height];
            pixelsSource.CopyPixels(pixels, stride, 0);
            var temp = new byte[pixels.Length];
            var effectiveRadius = Math.Min(radius, Math.Max(1, Math.Min(width, height) / 4));

            for (var pass = 0; pass < passes; pass++)
            {
                BlurHorizontal(pixels, temp, width, height, effectiveRadius);
                BlurVertical(temp, pixels, width, height, effectiveRadius);
            }

            var result = BitmapSource.Create(
                width,
                height,
                96,
                96,
                PixelFormats.Bgra32,
                null,
                pixels,
                stride);
            result.Freeze();
            return result;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void BlurHorizontal(byte[] source, byte[] target, int width, int height, int radius)
    {
        var stride = width * 4;
        var window = radius * 2 + 1;
        for (var y = 0; y < height; y++)
        {
            var row = y * stride;
            for (var x = 0; x < width; x++)
            {
                int blue = 0, green = 0, red = 0, alpha = 0;
                for (var offset = -radius; offset <= radius; offset++)
                {
                    var sampleX = Math.Clamp(x + offset, 0, width - 1);
                    var index = row + sampleX * 4;
                    blue += source[index];
                    green += source[index + 1];
                    red += source[index + 2];
                    alpha += source[index + 3];
                }

                var output = row + x * 4;
                target[output] = (byte)(blue / window);
                target[output + 1] = (byte)(green / window);
                target[output + 2] = (byte)(red / window);
                target[output + 3] = (byte)(alpha / window);
            }
        }
    }

    private static void BlurVertical(byte[] source, byte[] target, int width, int height, int radius)
    {
        var stride = width * 4;
        var window = radius * 2 + 1;
        for (var y = 0; y < height; y++)
        {
            var outputRow = y * stride;
            for (var x = 0; x < width; x++)
            {
                int blue = 0, green = 0, red = 0, alpha = 0;
                for (var offset = -radius; offset <= radius; offset++)
                {
                    var sampleY = Math.Clamp(y + offset, 0, height - 1);
                    var index = sampleY * stride + x * 4;
                    blue += source[index];
                    green += source[index + 1];
                    red += source[index + 2];
                    alpha += source[index + 3];
                }

                var output = outputRow + x * 4;
                target[output] = (byte)(blue / window);
                target[output + 1] = (byte)(green / window);
                target[output + 2] = (byte)(red / window);
                target[output + 3] = (byte)(alpha / window);
            }
        }
    }

    private static bool IsRemote(string source) =>
        source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        source.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static int Bucketize(int decodeWidth)
    {
        if (decodeWidth <= 0)
        {
            decodeWidth = 448;
        }

        foreach (var bucket in DecodeWidths)
        {
            if (decodeWidth <= bucket)
            {
                return bucket;
            }
        }

        return DecodeWidths[^1];
    }

    private static bool TryGetCached(string key, out BitmapSource? image)
    {
        lock (CacheLock)
        {
            if (CacheIndex.TryGetValue(key, out var node))
            {
                if (!ReferenceEquals(CacheOrder.First, node))
                {
                    CacheOrder.Remove(node);
                    CacheOrder.AddFirst(node);
                }

                image = node.Value.Image;
                return true;
            }
        }

        image = null;
        return false;
    }

    private static void AddToCache(string key, BitmapSource image)
    {
        var bytes = Math.Max(1L, (long)image.PixelWidth * image.PixelHeight * 4 + 256);
        lock (CacheLock)
        {
            if (CacheIndex.TryGetValue(key, out var existing))
            {
                _cacheBytes -= existing.Value.Bytes;
                CacheOrder.Remove(existing);
                CacheIndex.Remove(key);
            }

            var node = new LinkedListNode<CacheEntry>(new CacheEntry(key, image, bytes));
            CacheOrder.AddFirst(node);
            CacheIndex[key] = node;
            _cacheBytes += bytes;

            while ((_cacheBytes > MemoryBudgetBytes || CacheIndex.Count > MaxMemoryEntries) &&
                   CacheOrder.Last is { } last)
            {
                CacheOrder.RemoveLast();
                CacheIndex.Remove(last.Value.Key);
                _cacheBytes -= last.Value.Bytes;
            }
        }
    }

    private static void RemoveInFlight(string key, Task<BitmapSource?> task) =>
        ((ICollection<KeyValuePair<string, Task<BitmapSource?>>>)InFlight).Remove(
            new KeyValuePair<string, Task<BitmapSource?>>(key, task));

    private static async Task PersistAsync(string cachePath, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(CacheDirectory);
            var temporaryFile = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllBytesAsync(temporaryFile, bytes).ConfigureAwait(false);
            File.Move(temporaryFile, cachePath, true);
            if (Interlocked.Increment(ref _persistCount) % 64 == 1)
            {
                ScheduleDiskTrim();
            }
        }
        catch (Exception)
        {
        }
    }

    private static void ScheduleDiskTrim()
    {
        if (Interlocked.Exchange(ref _trimScheduled, 1) == 1)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            try
            {
                TrimDiskCache();
            }
            finally
            {
                Interlocked.Exchange(ref _trimScheduled, 0);
            }
        });
    }

    private static void TrimDiskCache()
    {
        try
        {
            if (!Directory.Exists(CacheDirectory))
            {
                return;
            }

            var files = new DirectoryInfo(CacheDirectory).GetFiles("*.img");
            var totalBytes = 0L;
            foreach (var file in files)
            {
                totalBytes += file.Length;
            }

            if (totalBytes <= DiskBudgetBytes && files.Length <= MaxDiskFiles)
            {
                return;
            }

            Array.Sort(files, static (left, right) => left.LastWriteTimeUtc.CompareTo(right.LastWriteTimeUtc));
            var remaining = files.Length;
            foreach (var file in files)
            {
                if (totalBytes <= DiskBudgetBytes && remaining <= MaxDiskFiles)
                {
                    break;
                }

                try
                {
                    totalBytes -= file.Length;
                    file.Delete();
                    remaining--;
                }
                catch (Exception)
                {
                }
            }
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

    private sealed record CacheEntry(string Key, BitmapSource Image, long Bytes);
}
