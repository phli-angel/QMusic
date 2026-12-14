using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using QMusic.Application.Localization;
using QMusic.Domain.Music;

namespace QMusic.Wpf.Controls;

public partial class SongList : UserControl
{
    private bool _rebuildPending;

    public static readonly DependencyProperty SongsProperty =
        DependencyProperty.Register(
            nameof(Songs),
            typeof(IEnumerable),
            typeof(SongList),
            new PropertyMetadata(null, OnSongsChanged));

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

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(object),
            typeof(SongList),
            new PropertyMetadata(null, OnStructureChanged));

    public static readonly DependencyProperty FooterProperty =
        DependencyProperty.Register(
            nameof(Footer),
            typeof(object),
            typeof(SongList),
            new PropertyMetadata(null, OnStructureChanged));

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
        Loaded += (_, _) => ScheduleRebuild();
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

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public object? Footer
    {
        get => GetValue(FooterProperty);
        set => SetValue(FooterProperty, value);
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
        if (CurrentSongId <= 0)
        {
            return false;
        }

        object? target = null;
        foreach (var item in TracksList.Items)
        {
            if (item is Song song && song.Id == CurrentSongId)
            {
                target = item;
                break;
            }
        }

        if (target is null || FindVisualChild<ScrollViewer>(TracksList) is not { } scrollViewer)
        {
            return false;
        }

        TracksList.ScrollIntoView(target);
        TracksList.UpdateLayout();
        if (TracksList.ItemContainerGenerator.ContainerFromItem(target) is not ListBoxItem container)
        {
            return false;
        }

        container.UpdateLayout();
        try
        {
            var position = container.TransformToAncestor(scrollViewer).Transform(new Point(0, 0));
            var margin = Math.Max(28, (scrollViewer.ViewportHeight - container.ActualHeight) / 3);
            var offset = scrollViewer.VerticalOffset + position.Y - margin;
            scrollViewer.ScrollToVerticalOffset(
                Math.Clamp(offset, 0, scrollViewer.ScrollableHeight));
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static void OnSongsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not SongList list)
        {
            return;
        }

        if (e.OldValue is INotifyCollectionChanged oldNotify)
        {
            oldNotify.CollectionChanged -= list.OnSongsCollectionChanged;
        }

        if (e.NewValue is INotifyCollectionChanged newNotify)
        {
            newNotify.CollectionChanged += list.OnSongsCollectionChanged;
        }

        list.ScheduleRebuild();
    }

    private static void OnStructureChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SongList list)
        {
            list.ScheduleRebuild();
        }
    }

    private void OnSongsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        ScheduleRebuild();

    private void ScheduleRebuild()
    {
        if (_rebuildPending)
        {
            return;
        }

        _rebuildPending = true;
        Dispatcher.BeginInvoke(
            new Action(() =>
            {
                _rebuildPending = false;
                RebuildItems();
            }),
            DispatcherPriority.DataBind);
    }

    private void RebuildItems()
    {
        var songs = new List<Song>();
        if (Songs is not null)
        {
            foreach (var item in Songs)
            {
                if (item is Song song)
                {
                    songs.Add(song);
                }
            }
        }

        var items = new List<object>(songs.Count + 4);
        if (Header is not null)
        {
            items.Add(SongListSpecialItem.Header);
        }

        items.Add(SongListSpecialItem.ColumnHeader);
        if (songs.Count == 0)
        {
            items.Add(SongListSpecialItem.Empty);
        }
        else
        {
            items.AddRange(songs);
        }

        if (Footer is not null)
        {
            items.Add(SongListSpecialItem.Footer);
        }

        TracksList.ItemsSource = items;
    }

    private void TracksList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (FindVisualChild<ScrollViewer>(TracksList) is { ScrollableHeight: > 0 })
        {
            return;
        }

        var outerViewer = FindParentScrollViewer(this);
        if (outerViewer is null)
        {
            return;
        }

        var targetOffset = Math.Clamp(
            outerViewer.VerticalOffset - e.Delta * 0.45,
            0,
            outerViewer.ScrollableHeight);
        outerViewer.ScrollToVerticalOffset(targetOffset);
        e.Handled = true;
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

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
            {
                return match;
            }

            var nested = FindVisualChild<T>(child);
            if (nested is not null)
            {
                return nested;
            }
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

public enum SongListSpecialItem
{
    Header,
    ColumnHeader,
    Empty,
    Footer
}

public sealed class SongListItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? SongTemplate { get; set; }

    public DataTemplate? ColumnHeaderTemplate { get; set; }

    public DataTemplate? EmptyTemplate { get; set; }

    public DataTemplate? PageHeaderTemplate { get; set; }

    public DataTemplate? PageFooterTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) =>
        item switch
        {
            Song => SongTemplate,
            SongListSpecialItem.ColumnHeader => ColumnHeaderTemplate,
            SongListSpecialItem.Empty => EmptyTemplate,
            SongListSpecialItem.Header => PageHeaderTemplate,
            SongListSpecialItem.Footer => PageFooterTemplate,
            _ => base.SelectTemplate(item, container)
        };
}
