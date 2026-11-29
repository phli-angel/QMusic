using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using QMusic.Application.Localization;
using CommunityToolkit.Mvvm.Input;

namespace QMusic.Wpf.ViewModels;

public abstract partial class PageViewModel : ObservableObject, IDisposable
{
    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isLoaded;

    [ObservableProperty]
    private string? _errorMessage;

    protected PageViewModel()
    {
        ReloadCommand = new AsyncRelayCommand(() => LoadAsync(force: true));
    }

    public abstract string Title { get; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public IAsyncRelayCommand ReloadCommand { get; }

    partial void OnErrorMessageChanged(string? value) =>
        OnPropertyChanged(nameof(HasError));

    public async Task LoadAsync(bool force = false)
    {
        if (IsLoading || (IsLoaded && !force))
        {
            return;
        }

        IsLoading = true;
        ErrorMessage = null;
        try
        {
            await LoadCoreAsync();
            IsLoaded = true;
        }
        catch (TaskCanceledException)
        {
            ErrorMessage = L.T("请求超时，请稍后重试。");
        }
        catch (OperationCanceledException)
        {
            ErrorMessage = L.T("请求已取消，请稍后重试。");
        }
        catch (HttpRequestException)
        {
            ErrorMessage = L.T("网络连接失败，请检查网络后重试。");
        }
        catch (Exception exception)
        {
            ErrorMessage = string.IsNullOrWhiteSpace(exception.Message)
                ? L.T("加载失败，请稍后重试。")
                : exception.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    protected abstract Task LoadCoreAsync();

    public void Dispose()
    {
        OnDisposed();
        GC.SuppressFinalize(this);
    }

    protected virtual void OnDisposed()
    {
    }
}