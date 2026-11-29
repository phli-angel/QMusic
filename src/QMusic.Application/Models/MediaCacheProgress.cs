namespace QMusic.Application.Models;

public sealed record MediaCacheProgress(
    long ReceivedBytes,
    long TotalBytes,
    double BytesPerSecond)
{
    public double Percent => TotalBytes > 0
        ? Math.Clamp(ReceivedBytes * 100d / TotalBytes, 0d, 100d)
        : 0d;
}