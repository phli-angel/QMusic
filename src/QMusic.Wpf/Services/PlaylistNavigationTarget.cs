using QMusic.Application.Localization;
using QMusic.Domain.Music;

namespace QMusic.Wpf.Services;

public sealed record PlaylistNavigationTarget(
    long Id,
    string Title,
    string CoverUrl,
    string Creator,
    string Description,
    long PlayCount,
    bool IsDaily = false,
    ChartKind? ChartKind = null)
{
    public static PlaylistNavigationTarget From(PlaylistSummary playlist) => new(
        playlist.Id,
        playlist.Title,
        playlist.CoverUrl,
        playlist.Creator,
        playlist.Description,
        playlist.PlayCount);

    public static PlaylistNavigationTarget FromChart(ChartPreview chart) => new(
        chart.Definition.PlaylistId,
        chart.Definition.Title,
        chart.CoverUrl,
        L.T("网易云音乐"),
        chart.Definition.Subtitle,
        0,
        IsDaily: false,
        ChartKind: chart.Definition.Kind);

    public static PlaylistNavigationTarget Daily() => new(
        0,
        L.T("每日30首"),
        "pack://application:,,,/Assets/Banners/daily.png",
        L.T("QMusic 编辑部"),
        L.T("结合实时榜单为你挑选，每天 0 点焕新。"),
        0,
        IsDaily: true);
}