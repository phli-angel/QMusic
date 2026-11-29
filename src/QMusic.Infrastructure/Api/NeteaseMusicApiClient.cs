using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Downloads;
using QMusic.Domain.Music;

namespace QMusic.Infrastructure.Api;

public sealed class NeteaseMusicApiClient : IMusicApiClient
{
    private static readonly Uri BaseUri = new("https://music.163.com/");
    private static readonly Uri Referer = new("https://music.163.com/");
    private static readonly Regex LrcTimestampRegex = new(
        @"\[(?<minutes>\d{1,3}):(?<seconds>\d{2})(?:[.:](?<fraction>\d{1,3}))?\]",
        RegexOptions.Compiled);
    private static readonly Regex LrcOffsetRegex = new(
        @"\[offset:(?<offset>-?\d+)\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly HttpClient _http;

    public NeteaseMusicApiClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<IReadOnlyList<PlaylistSummary>> GetRecommendedPlaylistsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        using var document = await GetJsonAsync(
            $"/api/personalized/playlist?limit={limit}&total=true&n=1000",
            cancellationToken);

        if (!TryGetArray(document.RootElement, "result", out var result))
        {
            return [];
        }

        return result
            .EnumerateArray()
            .Select(MapPlaylistSummary)
            .Where(playlist => playlist.Id > 0 && !string.IsNullOrWhiteSpace(playlist.Title))
            .Take(limit)
            .ToArray();
    }

    public async Task<PlaylistDetail> GetPlaylistAsync(
        long playlistId,
        int trackLimit,
        CancellationToken cancellationToken = default)
    {
        trackLimit = Math.Max(trackLimit, 1);

        using var document = await GetJsonAsync(
            $"/api/v6/playlist/detail?id={playlistId}",
            cancellationToken);

        if (!document.RootElement.TryGetProperty("playlist", out var playlist))
        {
            throw new InvalidOperationException(L.T("歌单不存在或接口返回异常。"));
        }

        var title = ReadString(playlist, "name");
        var cover = UpgradeUrl(ReadString(playlist, "coverImgUrl"));
        var description = ReadString(playlist, "description")
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();
        var creator = ReadNestedString(playlist, "creator", "nickname");
        var playCount = ReadInt64(playlist, "playCount");
        var totalTracks = (int)ReadInt64(playlist, "trackCount");

        var initialTracks = TryGetArray(playlist, "tracks", out var tracksElement)
            ? tracksElement.EnumerateArray()
                .Select(MapSong)
                .Where(song => song.Id > 0)
                .ToArray()
            : [];

        var trackIds = TryGetArray(playlist, "trackIds", out var trackIdsElement)
            ? trackIdsElement.EnumerateArray()
                .Select(item => ReadInt64(item, "id"))
                .Where(id => id > 0)
                .Take(trackLimit)
                .ToArray()
            : [];

        IReadOnlyList<Song> songs;
        if (trackLimit <= initialTracks.Length)
        {
            songs = initialTracks.Take(trackLimit).ToArray();
        }
        else if (trackIds.Length > 0)
        {
            songs = await GetSongDetailsAsync(trackIds, cancellationToken);
        }
        else
        {
            songs = initialTracks;
        }

        var truncated = totalTracks > songs.Count;
        return new PlaylistDetail(
            playlistId,
            title,
            cover,
            string.IsNullOrWhiteSpace(creator) ? L.T("网易云音乐") : creator,
            description,
            playCount,
            songs,
            totalTracks,
            truncated);
    }

    public async Task<IReadOnlyList<Song>> GetNewSongsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        using var document = await GetJsonAsync(
            $"/api/personalized/newsong?type=recommend&limit={limit}",
            cancellationToken);

        if (!TryGetArray(document.RootElement, "result", out var result))
        {
            return [];
        }

        var songs = new List<Song>(limit);
        foreach (var item in result.EnumerateArray().Take(limit))
        {
            var songElement = item.TryGetProperty("song", out var innerSong) ? innerSong : item;
            var song = MapSong(songElement);
            if (song.Id <= 0)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(song.CoverUrl))
            {
                song = song with { CoverUrl = UpgradeUrl(ReadString(item, "picUrl")) };
            }

            songs.Add(song);
        }

        return songs;
    }

    public async Task<IReadOnlyList<MvClip>> GetTopMvsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        using var document = await GetJsonAsync(
            "/api/mv/toplist?id=108",
            cancellationToken);

        if (!TryGetArray(document.RootElement, "data", out var data))
        {
            return [];
        }

        return data
            .EnumerateArray()
            .Select(item => new MvClip(
                ReadInt64(item, "id"),
                ReadString(item, "name"),
                ReadString(item, "artistName"),
                UpgradeUrl(ReadString(item, "cover")),
                ReadInt64(item, "playCount"),
                TimeSpan.FromMilliseconds(Math.Max(0, ReadDouble(item, "duration"))),
                ReadString(item, "publishTime")))
            .Where(mv => mv.Id > 0 && !string.IsNullOrWhiteSpace(mv.Title))
            .Take(limit)
            .ToArray();
    }

    public async Task<SearchResults> SearchAsync(
        string keyword,
        int songOffset,
        int songLimit,
        int playlistOffset,
        int playlistLimit,
        CancellationToken cancellationToken = default)
    {
        var encodedKeyword = Uri.EscapeDataString(keyword);
        var songsTask = SearchSongsAsync(encodedKeyword, songOffset, songLimit, cancellationToken);
        var playlistsTask = SearchPlaylistsAsync(encodedKeyword, playlistOffset, playlistLimit, cancellationToken);

        await Task.WhenAll(songsTask, playlistsTask);
        var songs = songsTask.Result;
        var playlists = playlistsTask.Result;
        return new SearchResults(
            keyword,
            songs.Items,
            songs.TotalCount,
            playlists.Items,
            playlists.TotalCount);
    }

    public async Task<AudioStream?> GetAudioStreamAsync(
        long songId,
        AudioQuality quality,
        CancellationToken cancellationToken = default)
    {
        var attempts = new[] { (int)quality, 192000, 128000 }
            .Distinct()
            .Where(bitrate => bitrate <= (int)quality)
            .ToArray();

        foreach (var bitrate in attempts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var direct = await TryGetDirectStreamAsync(songId, bitrate, cancellationToken);
                if (direct is not null)
                {
                    return direct;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                break;
            }
        }

        var curlStream = await TryGetStreamWithSystemCurlAsync(
            songId,
            quality,
            cancellationToken);
        if (curlStream is not null)
        {
            return curlStream;
        }

        return await TryGetOuterStreamAsync(songId, cancellationToken);
    }

    public async Task<IReadOnlyList<MvSource>> GetMvSourcesAsync(
        long mvId,
        CancellationToken cancellationToken = default)
    {
        using var document = await GetJsonAsync(
            $"/api/mv/detail?id={mvId}",
            cancellationToken);

        var sources = ParseMvSources(document.RootElement);
        if (sources.Count > 0)
        {
            return sources;
        }

        var json = await GetWithSystemCurlAsync(
            $"https://music.163.com/api/mv/detail?id={mvId}",
            cancellationToken);

        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var fallbackDocument = JsonDocument.Parse(json);
            return ParseMvSources(fallbackDocument.RootElement);
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async Task<AudioStream?> TryGetDirectStreamAsync(
        long songId,
        int bitrate,
        CancellationToken cancellationToken)
    {
        var ids = Uri.EscapeDataString($"[{songId}]");
        using var document = await GetJsonAsync(
            $"/api/song/enhance/player/url?ids={ids}&br={bitrate}",
            cancellationToken);

        return ParseAudioStream(document.RootElement, bitrate);
    }

    private async Task<AudioStream?> TryGetStreamWithSystemCurlAsync(
        long songId,
        AudioQuality quality,
        CancellationToken cancellationToken)
    {
        var ids = Uri.EscapeDataString($"[{songId}]");
        var json = await GetWithSystemCurlAsync(
            $"https://music.163.com/api/song/enhance/player/url?ids={ids}&br={(int)quality}",
            cancellationToken);

        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return ParseAudioStream(document.RootElement, (int)quality);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<AudioStream?> TryGetOuterStreamAsync(
        long songId,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://music.163.com/song/media/outer/url?id={songId}.mp3");
            request.Headers.Referrer = Referer;
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");

            using var response = await _http.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            var location = response.Headers.Location;
            if (location is not null)
            {
                var resolved = location.IsAbsoluteUri
                    ? location
                    : new Uri(BaseUri, location);

                if (!resolved.Host.Equals("music.163.com", StringComparison.OrdinalIgnoreCase) &&
                    resolved.AbsoluteUri.Contains(".mp3", StringComparison.OrdinalIgnoreCase))
                {
                    return new AudioStream(
                        resolved.ToString(),
                        128000,
                        "audio/mpeg",
                        0,
                        DateTimeOffset.UtcNow.AddMinutes(10));
                }
            }

            if (response.IsSuccessStatusCode &&
                response.RequestMessage?.RequestUri is { } finalUri &&
                !finalUri.Host.Equals("music.163.com", StringComparison.OrdinalIgnoreCase) &&
                (response.Content.Headers.ContentType?.MediaType?
                    .StartsWith("audio", StringComparison.OrdinalIgnoreCase) ?? false))
            {
                return new AudioStream(
                    finalUri.ToString(),
                    128000,
                    response.Content.Headers.ContentType?.MediaType ?? "audio/mpeg",
                    response.Content.Headers.ContentLength ?? 0,
                    DateTimeOffset.UtcNow.AddMinutes(10));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
        }

        return null;
    }

    private static AudioStream? ParseAudioStream(JsonElement root, int requestedBitrate)
    {
        if (!TryGetArray(root, "data", out var data))
        {
            return null;
        }

        var item = data.EnumerateArray().FirstOrDefault();
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var url = ReadString(item, "url");
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var expireSeconds = ReadInt64(item, "expi");
        var type = ReadString(item, "type");
        var actualBitrate = (int)ReadInt64(item, "br");
        return new AudioStream(
            url,
            actualBitrate > 0 ? actualBitrate : requestedBitrate,
            string.IsNullOrWhiteSpace(type) ? "audio/mpeg" : type,
            ReadInt64(item, "size"),
            DateTimeOffset.UtcNow.AddSeconds(expireSeconds > 0 ? expireSeconds : 1200));
    }

    private static IReadOnlyList<MvSource> ParseMvSources(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("brs", out var qualities) ||
            qualities.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var sources = new List<MvSource>();
        foreach (var property in qualities.EnumerateObject())
        {
            if (!int.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var height) ||
                property.Value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var url = property.Value.GetString();
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out _))
            {
                continue;
            }

            var format = url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) ? "hls" : "mp4";
            sources.Add(new MvSource(url, height, format, 0));
        }

        return sources
            .OrderByDescending(source => source.Height)
            .ThenBy(source => source.Format == "hls" ? 1 : 0)
            .ToArray();
    }

    public async Task<LyricsDocument> GetLyricsAsync(
        long songId,
        CancellationToken cancellationToken = default)
    {
        var relativeUrl = $"/api/song/lyric?id={songId}&lv=-1&kv=-1&tv=-1";
        var json = await GetWithSystemCurlAsync(
            $"https://music.163.com{relativeUrl}",
            cancellationToken);

        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                return ParseLyricsDocument(songId, document.RootElement);
            }
            catch (JsonException)
            {
            }
        }

        try
        {
            using var document = await GetJsonAsync(relativeUrl, cancellationToken);
            return ParseLyricsDocument(songId, document.RootElement);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
        }

        return new LyricsDocument(songId, []);
    }

    private static LyricsDocument ParseLyricsDocument(long songId, JsonElement root)
    {
        var lrc = ReadNestedString(root, "lrc", "lyric");
        if (string.IsNullOrWhiteSpace(lrc))
        {
            lrc = ReadNestedString(root, "klyric", "lyric");
        }

        if (string.IsNullOrWhiteSpace(lrc))
        {
            return new LyricsDocument(songId, []);
        }

        var translationText = ReadNestedString(root, "tlyric", "lyric");
        var (offsetMilliseconds, mainLines) = ParseLrc(lrc);
        var translations = string.IsNullOrWhiteSpace(translationText)
            ? new Dictionary<long, string>()
            : ParseLrc(translationText).Lines
                .GroupBy(line => line.Milliseconds)
                .ToDictionary(group => group.Key, group => group.First().Text);

        var merged = new List<LyricLine>(mainLines.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in mainLines.OrderBy(item => item.Milliseconds))
        {
            var text = line.Text.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            var key = $"{line.Milliseconds}\u001F{text}";
            if (!seen.Add(key))
            {
                continue;
            }

            var milliseconds = Math.Max(0, line.Milliseconds + offsetMilliseconds);
            translations.TryGetValue(line.Milliseconds, out var translation);
            merged.Add(new LyricLine(
                TimeSpan.FromMilliseconds(milliseconds),
                text,
                translation?.Trim() ?? string.Empty));
        }

        return new LyricsDocument(songId, merged);
    }

    private static (int OffsetMilliseconds, List<(long Milliseconds, string Text)> Lines) ParseLrc(
        string content)
    {
        var offsetMilliseconds = 0;
        var offsetMatch = LrcOffsetRegex.Match(content);
        if (offsetMatch.Success &&
            int.TryParse(
                offsetMatch.Groups["offset"].Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var offset))
        {
            offsetMilliseconds = offset;
        }

        var lines = new List<(long Milliseconds, string Text)>();
        foreach (var rawLine in content.Split('\n'))
        {
            var matches = LrcTimestampRegex.Matches(rawLine);
            if (matches.Count == 0)
            {
                continue;
            }

            var text = LrcTimestampRegex.Replace(rawLine, string.Empty).Trim();
            if (text.Length == 0)
            {
                continue;
            }

            foreach (Match match in matches)
            {
                if (!int.TryParse(match.Groups["minutes"].Value, out var minutes) ||
                    !int.TryParse(match.Groups["seconds"].Value, out var seconds))
                {
                    continue;
                }

                var fraction = match.Groups["fraction"].Value;
                var milliseconds = fraction.Length switch
                {
                    0 => 0,
                    1 => int.Parse(fraction, CultureInfo.InvariantCulture) * 100,
                    2 => int.Parse(fraction, CultureInfo.InvariantCulture) * 10,
                    _ => int.Parse(fraction[..3], CultureInfo.InvariantCulture)
                };

                var totalMilliseconds = minutes * 60_000L + seconds * 1000L + milliseconds;
                lines.Add((totalMilliseconds, text));
            }
        }

        return (offsetMilliseconds, lines);
    }

    // NetEase strips media URLs for some .NET HTTP clients; the inbox Windows curl
    // keeps the media endpoints usable without bundling another HTTP stack.
    private static async Task<string?> GetWithSystemCurlAsync(
        string url,
        CancellationToken cancellationToken)
    {
        var curlPath = Path.Combine(Environment.SystemDirectory, "curl.exe");
        if (!File.Exists(curlPath))
        {
            return null;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = curlPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add("-sS");
        startInfo.ArgumentList.Add("--fail-with-body");
        startInfo.ArgumentList.Add("--max-time");
        startInfo.ArgumentList.Add("25");
        startInfo.ArgumentList.Add("--http1.1");
        startInfo.ArgumentList.Add("-H");
        startInfo.ArgumentList.Add("Referer: https://music.163.com/");
        startInfo.ArgumentList.Add("-H");
        startInfo.ArgumentList.Add("User-Agent: Mozilla/5.0");
        startInfo.ArgumentList.Add(url);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(28));
        using var process = new Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
            {
                return null;
            }

            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            _ = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var output = await outputTask;
            return process.ExitCode == 0 && !string.IsNullOrWhiteSpace(output)
                ? output.Trim()
                : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            throw;
        }
        catch (Exception)
        {
            TryKill(process);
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

    private async Task<(IReadOnlyList<Song> Items, int TotalCount)> SearchSongsAsync(
        string encodedKeyword,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        offset = Math.Max(0, offset);
        limit = Math.Clamp(limit, 1, 100);

        using var document = await GetJsonAsync(
            $"/api/cloudsearch/pc?s={encodedKeyword}&type=1&limit={limit}&offset={offset}",
            cancellationToken);

        if (!document.RootElement.TryGetProperty("result", out var result) ||
            !TryGetArray(result, "songs", out var songs))
        {
            return ([], 0);
        }

        var items = songs.EnumerateArray()
            .Select(MapSong)
            .Where(song => song.Id > 0)
            .Take(limit)
            .ToArray();
        var total = (int)Math.Min(int.MaxValue, ReadInt64(result, "songCount"));
        total = Math.Max(total, offset + items.Length);
        return (items, total);
    }

    private async Task<(IReadOnlyList<PlaylistSummary> Items, int TotalCount)> SearchPlaylistsAsync(
        string encodedKeyword,
        int offset,
        int limit,
        CancellationToken cancellationToken)
    {
        offset = Math.Max(0, offset);
        limit = Math.Clamp(limit, 1, 100);

        using var document = await GetJsonAsync(
            $"/api/cloudsearch/pc?s={encodedKeyword}&type=1000&limit={limit}&offset={offset}",
            cancellationToken);

        if (!document.RootElement.TryGetProperty("result", out var result) ||
            !TryGetArray(result, "playlists", out var playlists))
        {
            return ([], 0);
        }

        var items = playlists.EnumerateArray()
            .Select(MapPlaylistSummary)
            .Where(playlist => playlist.Id > 0 && !string.IsNullOrWhiteSpace(playlist.Title))
            .Take(limit)
            .ToArray();
        var total = (int)Math.Min(int.MaxValue, ReadInt64(result, "playlistCount"));
        total = Math.Max(total, offset + items.Length);
        return (items, total);
    }

    private async Task<IReadOnlyList<Song>> GetSongDetailsAsync(
        IReadOnlyList<long> songIds,
        CancellationToken cancellationToken)
    {
        var details = new Dictionary<long, Song>();
        const int chunkSize = 150;

        for (var offset = 0; offset < songIds.Count; offset += chunkSize)
        {
            var chunk = songIds.Skip(offset).Take(chunkSize).ToArray();
            var ids = Uri.EscapeDataString($"[{string.Join(',', chunk)}]");
            using var document = await GetJsonAsync(
                $"/api/song/detail?ids={ids}",
                cancellationToken);

            if (!TryGetArray(document.RootElement, "songs", out var songs))
            {
                continue;
            }

            foreach (var element in songs.EnumerateArray())
            {
                var song = MapSong(element);
                if (song.Id > 0)
                {
                    details[song.Id] = song;
                }
            }
        }

        return songIds
            .Where(details.ContainsKey)
            .Select(id => details[id])
            .ToArray();
    }

    private async Task<JsonDocument> GetJsonAsync(
        string relativeUrl,
        CancellationToken cancellationToken)
    {
        Exception? lastError = null;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(BaseUri, relativeUrl));
                request.Headers.Referrer = Referer;
                request.Headers.TryAddWithoutValidation(
                    "User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 " +
                    "(KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
                request.Headers.TryAddWithoutValidation(
                    "Cookie",
                    "os=pc; appver=2.10.6.200; channel=netease;");
                request.Headers.TryAddWithoutValidation(
                    "Accept",
                    "application/json, text/plain, */*");

                using var response = await _http.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);

                response.EnsureSuccessStatusCode();
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                var document = await JsonDocument.ParseAsync(
                    stream,
                    cancellationToken: cancellationToken);

                if (TryReadApiError(document.RootElement, out var message))
                {
                    document.Dispose();
                    throw new InvalidOperationException(message);
                }

                return document;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception exception)
            {
                lastError = exception;
                if (attempt < 2)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(350 * (attempt + 1)), cancellationToken);
                }
            }
        }

        throw new InvalidOperationException(L.T("无法连接音乐服务，请检查网络后重试。"), lastError);
    }

    private static bool TryReadApiError(JsonElement root, out string message)
    {
        message = string.Empty;
        if (!root.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.Number)
        {
            return false;
        }

        if (!code.TryGetInt32(out var value) || value == 200)
        {
            return false;
        }

        var apiMessage = ReadString(root, "message");
        message = string.IsNullOrWhiteSpace(apiMessage)
            ? L.F("音乐接口暂时不可用（错误码 {0}）。", value)
            : L.F("音乐接口暂时不可用：{0}", apiMessage);
        return true;
    }

    private static Song MapSong(JsonElement song)
    {
        var albumElement = TryGetObject(song, "al") ?? TryGetObject(song, "album");
        var albumName = albumElement is { } album ? ReadString(album, "name") : string.Empty;
        var albumId = albumElement is { } albumForId ? ReadInt64(albumForId, "id") : 0;
        var cover = albumElement is { } albumForCover ? ReadString(albumForCover, "picUrl") : string.Empty;

        if (string.IsNullOrWhiteSpace(cover))
        {
            cover = ReadString(song, "picUrl");
        }

        var artists = ReadArtists(song);
        var durationMs = ReadDouble(song, "dt");
        if (durationMs <= 0)
        {
            durationMs = ReadDouble(song, "duration");
        }

        return new Song(
            ReadInt64(song, "id"),
            ReadString(song, "name"),
            string.IsNullOrWhiteSpace(artists) ? L.T("未知歌手") : artists,
            string.IsNullOrWhiteSpace(albumName) ? L.T("未知专辑") : albumName,
            UpgradeUrl(cover),
            TimeSpan.FromMilliseconds(Math.Max(0, durationMs)),
            albumId);
    }

    private static string ReadArtists(JsonElement song)
    {
        if (TryGetArray(song, "ar", out var artists) || TryGetArray(song, "artists", out artists))
        {
            return string.Join(
                " / ",
                artists.EnumerateArray()
                    .Select(artist => ReadString(artist, "name"))
                    .Where(name => !string.IsNullOrWhiteSpace(name)));
        }

        return ReadNestedString(song, "artist", "name");
    }

    private static PlaylistSummary MapPlaylistSummary(JsonElement playlist)
    {
        var cover = ReadString(playlist, "coverImgUrl");
        if (string.IsNullOrWhiteSpace(cover))
        {
            cover = ReadString(playlist, "picUrl");
        }

        var creator = ReadNestedString(playlist, "creator", "nickname");
        var description = ReadString(playlist, "copywriter");
        if (string.IsNullOrWhiteSpace(description))
        {
            description = ReadString(playlist, "description");
        }

        return new PlaylistSummary(
            ReadInt64(playlist, "id"),
            ReadString(playlist, "name"),
            UpgradeUrl(cover),
            string.IsNullOrWhiteSpace(creator) ? L.T("网易云音乐") : creator,
            description.Replace("\r", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal)
                .Trim(),
            ReadInt64(playlist, "playCount"));
    }

    private static bool TryGetArray(
        JsonElement element,
        string propertyName,
        out JsonElement array)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out array) &&
            array.ValueKind == JsonValueKind.Array)
        {
            return true;
        }

        array = default;
        return false;
    }

    private static JsonElement? TryGetObject(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var value) &&
            value.ValueKind == JsonValueKind.Object)
        {
            return value;
        }

        return null;
    }

    private static string ReadString(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var value) &&
            value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    private static string ReadNestedString(
        JsonElement element,
        string parentProperty,
        string childProperty)
    {
        var parent = TryGetObject(element, parentProperty);
        return parent is { } value ? ReadString(value, childProperty) : string.Empty;
    }

    private static long ReadInt64(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var value) &&
            value.ValueKind == JsonValueKind.Number &&
            value.TryGetInt64(out var number))
        {
            return number;
        }

        return 0;
    }

    private static double ReadDouble(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty(propertyName, out var value) &&
            value.ValueKind == JsonValueKind.Number &&
            value.TryGetDouble(out var number))
        {
            return number;
        }

        return 0;
    }

    private static string UpgradeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        if (url.StartsWith("//", StringComparison.Ordinal))
        {
            return $"https:{url}";
        }

        return url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? $"https://{url[7..]}"
            : url;
    }
}