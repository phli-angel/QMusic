using QMusic.Application.Localization;
using QMusic.Domain.Downloads;

namespace QMusic.Application.Models;

public sealed record AppSettings
{
    public string DownloadDirectory { get; init; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "QMusic");

    public AudioQuality DownloadQuality { get; init; } = AudioQuality.VeryHigh;

    public double Volume { get; init; } = 0.72;

    public AppTheme Theme { get; init; } = AppTheme.Dark;

    public string Language { get; init; } = LocalizationService.ChineseSimplified;
}