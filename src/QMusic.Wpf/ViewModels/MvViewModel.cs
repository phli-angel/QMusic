using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Domain.Music;
using QMusic.Wpf.Services;

namespace QMusic.Wpf.ViewModels;

public sealed partial class MvViewModel : PageViewModel
{
    private readonly IMusicCatalogService _catalog;
    private readonly PlayerViewModel _player;

    public MvViewModel(IMusicCatalogService catalog, PlayerViewModel player)
    {
        _catalog = catalog;
        _player = player;
    }

    public override string Title => L.T("MV");

    public ObservableCollection<MvClip> Mvs { get; } = [];

    protected override async Task LoadCoreAsync()
    {
        var feed = await _catalog.GetHomeAsync();

        Mvs.Clear();
        foreach (var mv in feed.Mvs)
        {
            Mvs.Add(mv);
        }
    }

    [RelayCommand]
    private async Task PlayMvAsync(MvClip? mv)
    {
        if (mv is not null)
        {
            await _player.PlayMvAsync(mv);
        }
    }
}