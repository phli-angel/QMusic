namespace QMusic.Domain.Music;

public sealed record LyricLine(
    TimeSpan Time,
    string Text,
    string Translation);

public sealed record LyricsDocument(
    long SongId,
    IReadOnlyList<LyricLine> Lines)
{
    public bool HasLyrics => Lines.Count > 0;
}