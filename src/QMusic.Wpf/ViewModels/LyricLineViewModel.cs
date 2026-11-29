using QMusic.Domain.Music;

namespace QMusic.Wpf.ViewModels;

public sealed class LyricLineViewModel
{
    public LyricLineViewModel(LyricLine line)
    {
        Time = line.Time;
        Text = line.Text;
        Translation = line.Translation;
    }

    public TimeSpan Time { get; }

    public double Seconds => Time.TotalSeconds;

    public string Text { get; }

    public string Translation { get; }
}