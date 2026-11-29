using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace QMusic.Wpf.Services;

public sealed partial class ToastService : ObservableObject
{
    private readonly DispatcherTimer _hideTimer;

    public ToastService()
    {
        _hideTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2.8)
        };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            IsVisible = false;
        };
    }

    [ObservableProperty]
    private string _message = string.Empty;

    [ObservableProperty]
    private bool _isVisible;

    [ObservableProperty]
    private bool _isError;

    public void Show(string message, bool isError = false)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => Show(message, isError));
            return;
        }

        Message = message;
        IsError = isError;
        IsVisible = true;
        _hideTimer.Stop();
        _hideTimer.Start();
    }
}