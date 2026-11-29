using QMusic.Application.Localization;
using QMusic.Domain.Downloads;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf.Services;

public static class UiText
{
    public static string AudioQualityLabel(AudioQuality quality) => quality switch
    {
        AudioQuality.Standard => L.T("标准音质"),
        AudioQuality.High => L.T("较高音质"),
        _ => L.T("高品质")
    };

    public static string AudioQualityShortLabel(AudioQuality quality) => quality switch
    {
        AudioQuality.Standard => L.T("标准"),
        AudioQuality.High => L.T("较高"),
        _ => "HQ"
    };

    public static string PlaybackModeLabel(PlaybackMode mode) => mode switch
    {
        PlaybackMode.RepeatOne => L.T("单曲循环"),
        PlaybackMode.Shuffle => L.T("随机播放"),
        _ => L.T("列表循环")
    };

    public static string DownloadStatusLabel(DownloadStatus status) => status switch
    {
        DownloadStatus.Queued => L.T("等待下载"),
        DownloadStatus.Downloading => L.T("正在下载"),
        DownloadStatus.Paused => L.T("已暂停"),
        DownloadStatus.Completed => L.T("已完成"),
        DownloadStatus.Failed => L.T("下载失败"),
        DownloadStatus.Canceled => L.T("已取消"),
        _ => L.T("未知")
    };

    public static string FormatCount(long count)
    {
        if (count <= 0)
        {
            return L.T("精选");
        }

        if (LocalizationService.Instance.IsEnglish)
        {
            return count switch
            {
                >= 1_000_000_000 => $"{count / 1_000_000_000d:0.#}B",
                >= 1_000_000 => $"{count / 1_000_000d:0.#}M",
                >= 1_000 => $"{count / 1_000d:0.#}K",
                _ => count.ToString("N0")
            };
        }

        return count switch
        {
            >= 100_000_000 => $"{count / 100_000_000d:0.#}亿",
            >= 10_000 => $"{count / 10_000d:0.#}万",
            _ => count.ToString("N0")
        };
    }

    public static string FileSize(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 MB";
        }

        string[] units = ["B", "KB", "MB", "GB"];
        var size = (double)bytes;
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return $"{size:0.#} {units[unit]}";
    }

    public static string Speed(double bytesPerSecond) => bytesPerSecond <= 0
        ? "0 KB/s"
        : $"{FileSize((long)bytesPerSecond)}/s";
}