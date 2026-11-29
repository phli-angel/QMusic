using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Threading;
using QMusic.Wpf.ViewModels;

namespace QMusic.Wpf.Views;

public partial class SearchView : UserControl
{
    private SearchViewModel? _viewModel;

    public SearchView()
    {
        InitializeComponent();
        Loaded += (_, _) => Attach(DataContext as SearchViewModel);
        Unloaded += (_, _) => Attach(null);
        DataContextChanged += (_, e) => Attach(e.NewValue as SearchViewModel);
    }

    private void Attach(SearchViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SearchViewModel.SongPage)
            or nameof(SearchViewModel.PlaylistPage))
        {
            Dispatcher.BeginInvoke(
                new Action(() => TabsPanel.BringIntoView()),
                DispatcherPriority.Loaded);
        }
    }
}