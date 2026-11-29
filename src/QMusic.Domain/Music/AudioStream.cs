namespace QMusic.Domain.Music;

public sealed record AudioStream(
    string Url,
    int Bitrate,
    string ContentType,
    long SizeBytes,
    DateTimeOffset ExpiresAt);