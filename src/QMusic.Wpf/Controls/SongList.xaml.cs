using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using QMusic.Application.Localization;
using QMusic.Domain.Music;

namespace QMusic.Wpf.Controls;

public partial class SongList : UserControl
{
    public static readonly DependencyProperty SongsProperty =
        DependencyProperty.Register(
            nameof(Songs),
            typeof(IEnumerable),
            typeof(SongList),
            new PropertyMetadata(null));

    public static readonly DependencyProperty PlayCommandProperty =
        DependencyProperty.Register(
            nameof(PlayCommand),
            typeof(ICommand),
            typeof(SongList),
            new PropertyMetadata(null));

    public static readonly DependencyProperty DownloadCommandProperty =
        DependencyProperty.Register(
            nameof(DownloadCommand),
            typeof(ICommand),
            typeof(SongList),
            new PropertyMetadata(null));

    public static readonly DependencyProperty FavoriteCommandProperty =
        DependencyProperty.Register(
            nameof(FavoriteCommand),
            typeof(ICommand),
            typeof(SongList),
            new PropertyMetadata(null));

    public static readonly DependencyProperty FavoriteSongsProperty =
        DependencyProperty.Register(
            nameof(FavoriteSongs),
            typeof(IEnumerable),
            typeof(SongList),
            new PropertyMetadata(null));

    public static readonly DependencyProperty EmptyTextProperty =
        DependencyProperty.Register(
            nameof(EmptyText),
            typeof(string),
            typeof(SongList),
            new PropertyMetadata(L.T("暂无可播放的歌曲")));

    public static readonly DependencyProperty CurrentSongIdProperty =
        DependencyProperty.Register(
            nameof(CurrentSongId),
            typeof(long),
            typeof(SongList),
            new PropertyMetadata(0L));

    public static readonly DependencyProperty IsPlayingProperty =
        DependencyProperty.Register(
            nameof(IsPlaying),
            typeof(bool),
            typeof(SongList),
            new PropertyMetadata(false));

    public SongList()
    {
        InitializeComponent();
    }

    public IEnumerable? Songs
    {
        get => (IEnumerable?)GetValue(SongsProperty);
        set => SetValue(SongsProperty, value);
    }

    public ICommand? PlayCommand
    {
        get => (ICommand?)GetValue(PlayCommandProperty);
        set => SetValue(PlayCommandProperty, value);
    }

    public ICommand? DownloadCommand
    {
        get => (ICommand?)GetValue(DownloadCommandProperty);
        set => SetValue(DownloadCommandProperty, value);
    }

    public ICommand? FavoriteCommand
    {
        get => (ICommand?)GetValue(FavoriteCommandProperty);
        set => SetValue(FavoriteCommandProperty, value);
    }

    public IEnumerable? FavoriteSongs
    {
        get => (IEnumerable?)GetValue(FavoriteSongsProperty);
        set => SetValue(FavoriteSongsProperty, value);
    }

    public string EmptyText
    {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    public long CurrentSongId
    {
        get => (long)GetValue(CurrentSongIdProperty);
        set => SetValue(CurrentSongIdProperty, value);
    }

    public bool IsPlaying
    {
        get => (bool)GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    public bool LocateCurrentSong()
    {
        if (CurrentSongId <= 0 || Songs is null)
        {
            return false;
        }

        object? target = null;
        foreach (var item in Songs)
        {
            if (item is Song song && song.Id == CurrentSongId)
            {
                target = item;
                break;
            }
        }

        if (target is null ||
            FindParentScrollViewer(this) is not ScrollViewer scrollViewer)
        {
            return false;
        }

        TracksList.UpdateLayout();
        if (TracksList.ItemContainerGenerator.ContainerFromItem(target) is not ListBoxItem container)
        {
            return false;
        }

        container.UpdateLayout();
        var position = container.TransformToAncestor(scrollViewer).Transform(new Point(0, 0));
        var margin = Math.Max(28, (scrollViewer.ViewportHeight - container.ActualHeight) / 3);
        var offset = scrollViewer.VerticalOffset + position.Y - margin;
        scrollViewer.ScrollToVerticalOffset(
            Math.Clamp(offset, 0, scrollViewer.ScrollableHeight));
        return true;
    }

    private void TracksList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (PlayCommand is null || IsInsideButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        if (TracksList.SelectedItem is Song song)
        {
            PlayCommand.Execute(song);
            e.Handled = true;
        }
    }

    private void TracksList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var scrollViewer = FindParentScrollViewer(this);
        if (scrollViewer is null)
        {
            return;
        }

        var targetOffset = Math.Clamp(
            scrollViewer.VerticalOffset - e.Delta * 0.45,
            0,
            scrollViewer.ScrollableHeight);
        scrollViewer.ScrollToVerticalOffset(targetOffset);
        e.Handled = true;
    }

    private static ScrollViewer? FindParentScrollViewer(DependencyObject element)
    {
        var current = VisualTreeHelper.GetParent(element);
        while (current is not null)
        {
            if (current is ScrollViewer scrollViewer)
            {
                return scrollViewer;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Button)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }
}