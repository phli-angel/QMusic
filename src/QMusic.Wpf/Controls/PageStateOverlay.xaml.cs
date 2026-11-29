using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace QMusic.Wpf.Controls;

public partial class PageStateOverlay : UserControl
{
    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(
            nameof(IsLoading),
            typeof(bool),
            typeof(PageStateOverlay),
            new PropertyMetadata(false, OnStateChanged));

    public static readonly DependencyProperty ErrorMessageProperty =
        DependencyProperty.Register(
            nameof(ErrorMessage),
            typeof(string),
            typeof(PageStateOverlay),
            new PropertyMetadata(string.Empty, OnStateChanged));

    public static readonly DependencyProperty ReloadCommandProperty =
        DependencyProperty.Register(
            nameof(ReloadCommand),
            typeof(ICommand),
            typeof(PageStateOverlay),
            new PropertyMetadata(null));

    public PageStateOverlay()
    {
        InitializeComponent();
        UpdateState();
    }

    public bool IsLoading
    {
        get => (bool)GetValue(IsLoadingProperty);
        set => SetValue(IsLoadingProperty, value);
    }

    public string ErrorMessage
    {
        get => (string)GetValue(ErrorMessageProperty);
        set => SetValue(ErrorMessageProperty, value);
    }

    public ICommand? ReloadCommand
    {
        get => (ICommand?)GetValue(ReloadCommandProperty);
        set => SetValue(ReloadCommandProperty, value);
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PageStateOverlay overlay)
        {
            overlay.UpdateState();
        }
    }

    private void UpdateState()
    {
        var hasError = !string.IsNullOrWhiteSpace(ErrorMessage);
        Visibility = IsLoading || hasError ? Visibility.Visible : Visibility.Collapsed;
        LoadingPanel.Visibility = IsLoading ? Visibility.Visible : Visibility.Collapsed;
        ErrorPanel.Visibility = !IsLoading && hasError ? Visibility.Visible : Visibility.Collapsed;
        ErrorText.Text = ErrorMessage;
    }
}