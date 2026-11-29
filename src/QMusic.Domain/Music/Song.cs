namespace QMusic.Domain.Music;

public sealed record Song(
    long Id,
    string Title,
    string Artist,
    string Album,
    string CoverUrl,
    TimeSpan Duration,
    long AlbumId = 0)
{
    public string SearchText => $"{Title} {Artist} {Album}";
}