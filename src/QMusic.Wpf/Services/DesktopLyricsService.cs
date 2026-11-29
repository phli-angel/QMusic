using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Wpf.ViewModels;
using QMusic.Wpf.Views;

namespace QMusic.Wpf.Services;

public sealed partial class DesktopLyricsService : ObservableObject, IDisposable
{
    private readonly DesktopLyricsViewModel _viewModel;
    private DesktopLyricsWindow? _window;

    public DesktopLyricsService(DesktopLyricsViewModel viewModel)
    {
        _viewModel = viewModel;
    }

    public DesktopLyricsViewModel ViewModel => _viewModel;

    [ObservableProperty]
    private bool _isVisible;

    [RelayCommand]
    private void Toggle()
    {
        if (IsVisible)
        {
            Hide();
        }
        else
        {
            Show();
        }
    }

    public void Show()
    {
        if (_window is null)
        {
            _window = new DesktopLyricsWindow
            {
                DataContext = _viewModel
            };
            _window.Closed += OnWindowClosed;
            _window.IsVisibleChanged += OnWindowVisibilityChanged;

            var workArea = SystemParameters.WorkArea;
            _window.Left = workArea.Left + (workArea.Width - _window.Width) / 2;
            _window.Top = workArea.Bottom - _window.Height - 86;
        }

        _window.Topmost = true;
        _window.Show();
        IsVisible = true;
    }

    public void Hide()
    {
        _window?.Hide();
        IsVisible = false;
    }

    public void Dispose()
    {
        if (_window is null)
        {
            return;
        }

        _window.Closed -= OnWindowClosed;
        _window.IsVisibleChanged -= OnWindowVisibilityChanged;
        _window.Close();
        _window = null;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (_window is not null)
        {
            _window.Closed -= OnWindowClosed;
            _window.IsVisibleChanged -= OnWindowVisibilityChanged;
        }

        _window = null;
        IsVisible = false;
    }

    private void OnWindowVisibilityChanged(object? sender, DependencyPropertyChangedEventArgs e) =>
        IsVisible = _window?.IsVisible == true;
}