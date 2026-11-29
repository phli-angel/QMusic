using QMusic.Domain.Music;

namespace QMusic.Wpf.ViewModels;

public enum HomeBannerAction
{
    Daily,
    HotChart,
    Mv,
    NewSongs,
    PlaySong
}

public sealed record HomeBanner(
    string Tag,
    string Title,
    string Subtitle,
    string CallToAction,
    string ImageSource,
    HomeBannerAction Action,
    Song? Song = null);