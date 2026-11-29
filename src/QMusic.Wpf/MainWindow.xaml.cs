using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;
using QMusic.Wpf.Services;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf;

public partial class MainWindow : Window
{
    private readonly IPlaybackEngine _playbackEngine;

    public MainWindow(MainViewModel viewModel, IPlaybackEngine playbackEngine)
    {
        InitializeComponent();
        DataContext = viewModel;
        _playbackEngine = playbackEngine;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        GlobalVideoSurface.Player = _playbackEngine.MediaPlayer;
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        MaximizeIcon.Kind = WindowState == WindowState.Maximized
            ? PackIconKind.WindowRestore
            : PackIconKind.WindowMaximize;
    }

    private void LocateQueueCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel ||
            viewModel.Player.CurrentSong is not { } currentSong)
        {
            return;
        }

        object? target = null;
        foreach (var song in viewModel.Player.Queue)
        {
            if (song.Id == currentSong.Id)
            {
                target = song;
                break;
            }
        }

        if (target is null)
        {
            return;
        }

        QueueList.ScrollIntoView(target);
        QueueList.UpdateLayout();
        if (QueueList.ItemContainerGenerator.ContainerFromItem(target) is ListBoxItem item)
        {
            item.BringIntoView();
        }
    }

    private void PlayerInfo_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel viewModel &&
            viewModel.NowPlaying.ToggleCommand.CanExecute(null))
        {
            viewModel.NowPlaying.ToggleCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) =>
        SystemCommands.MinimizeWindow(this);

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            SystemCommands.RestoreWindow(this);
        }
        else
        {
            SystemCommands.MaximizeWindow(this);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
        {
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (viewModel.Player.IsVideoMode)
            {
                viewModel.Player.CloseVideoCommand.Execute(null);
                e.Handled = true;
            }
            else if (viewModel.NowPlaying.IsOpen)
            {
                viewModel.NowPlaying.CloseCommand.Execute(null);
                e.Handled = true;
            }
            else if (viewModel.Player.IsQueueOpen)
            {
                viewModel.Player.CloseQueueCommand.Execute(null);
                e.Handled = true;
            }

            return;
        }

        if (e.Key == Key.Space &&
            Keyboard.FocusedElement is not TextBoxBase &&
            Keyboard.FocusedElement is not ButtonBase &&
            Keyboard.FocusedElement is not ComboBox)
        {
            if (viewModel.Player.TogglePlayPauseCommand.CanExecute(null))
            {
                viewModel.Player.TogglePlayPauseCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}