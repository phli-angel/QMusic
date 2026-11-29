using QMusic.Application.Localization;
using QMusic.Domain.Music;

namespace QMusic.Application.Services;

public static class ChartCatalog
{
    public static IReadOnlyList<ChartDefinition> All =>
    [
        new(ChartKind.Rising, 19723756, L.T("飙升榜"), L.T("热度飙升最快的新鲜声音")),
        new(ChartKind.Hot, 3778678, L.T("热歌榜"), L.T("全站一周最热单曲")),
        new(ChartKind.New, 3779629, L.T("新歌榜"), L.T("华语新歌抢先聆听")),
        new(ChartKind.Original, 2884035, L.T("原创榜"), L.T("发现值得被听见的原创"))
    ];
}