using System.Collections;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf.Controls;

public partial class LyricsPanel : UserControl
{
    private INotifyCollectionChanged? _observableItems;

    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(
            nameof(ItemsSource),
            typeof(IEnumerable),
            typeof(LyricsPanel),
            new PropertyMetadata(null, OnItemsSourceChanged));

    public static readonly DependencyProperty ActiveIndexProperty =
        DependencyProperty.Register(
            nameof(ActiveIndex),
            typeof(int),
            typeof(LyricsPanel),
            new PropertyMetadata(-1, OnActiveIndexChanged));

    public static readonly DependencyProperty SeekCommandProperty =
        DependencyProperty.Register(
            nameof(SeekCommand),
            typeof(ICommand),
            typeof(LyricsPanel),
            new PropertyMetadata(null));

    public LyricsPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyActiveIndex();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                ApplyActiveIndex();
            }
        };
    }

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public int ActiveIndex
    {
        get => (int)GetValue(ActiveIndexProperty);
        set => SetValue(ActiveIndexProperty, value);
    }

    public ICommand? SeekCommand
    {
        get => (ICommand?)GetValue(SeekCommandProperty);
        set => SetValue(SeekCommandProperty, value);
    }

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not LyricsPanel panel)
        {
            return;
        }

        if (panel._observableItems is not null)
        {
            panel._observableItems.CollectionChanged -= panel.OnCollectionChanged;
        }

        panel._observableItems = e.NewValue as INotifyCollectionChanged;
        if (panel._observableItems is not null)
        {
            panel._observableItems.CollectionChanged += panel.OnCollectionChanged;
        }

        panel.ApplyActiveIndex();
    }

    private static void OnActiveIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsPanel panel)
        {
            panel.ApplyActiveIndex();
        }
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(
            DispatcherPriority.Loaded,
            new Action(ApplyActiveIndex));
    }

    private void ApplyActiveIndex()
    {
        var count = LyricsList.Items.Count;
        var index = ActiveIndex;

        if (count == 0 || index < 0 || index >= count)
        {
            LyricsList.SelectedIndex = -1;
            return;
        }

        LyricsList.SelectedIndex = index;
        LyricsList.UpdateLayout();
        var container = LyricsList.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
        if (container is null)
        {
            LyricsList.ScrollIntoView(LyricsList.Items[index]);
            LyricsList.UpdateLayout();
            container = LyricsList.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;
        }

        container?.BringIntoView();

        Dispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle,
            new Action(CenterActiveItem));
    }

    private void CenterActiveItem()
    {
        if (!IsVisible || ActiveIndex < 0 || ActiveIndex >= LyricsList.Items.Count)
        {
            return;
        }

        if (LyricsList.ItemContainerGenerator.ContainerFromIndex(ActiveIndex) is not ListBoxItem container)
        {
            return;
        }

        var scrollViewer = FindVisualChild<ScrollViewer>(LyricsList);
        if (scrollViewer is null || scrollViewer.ViewportHeight <= 0)
        {
            return;
        }

        try
        {
            var position = container
                .TransformToAncestor(scrollViewer)
                .Transform(new Point(0, 0));

            var targetOffset = scrollViewer.VerticalOffset +
                               position.Y -
                               (scrollViewer.ViewportHeight - container.ActualHeight) / 2;
            targetOffset = Math.Clamp(targetOffset, 0, scrollViewer.ScrollableHeight);
            scrollViewer.ScrollToVerticalOffset(targetOffset);
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void LyricsList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (SeekCommand is null)
        {
            return;
        }

        var container = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (container?.DataContext is LyricLineViewModel line)
        {
            SeekCommand.Execute(line);
            e.Handled = true;
        }
    }

    private static T? FindAncestor<T>(DependencyObject? element) where T : DependencyObject
    {
        while (element is not null)
        {
            if (element is T match)
            {
                return match;
            }

            element = element switch
            {
                Visual => VisualTreeHelper.GetParent(element),
                FrameworkContentElement contentElement => contentElement.Parent,
                _ => null
            };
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
}