---
name: new-page
description: Scaffold a new QMusic page (View + ViewModel) and wire it into DI, DataTemplates, navigation, and localization. Invoke with the page name and purpose.
---

The page name/purpose may be passed as an argument; otherwise ask for it. All wiring is manual — nothing is auto-discovered.

1. ViewModel: `src/QMusic.Wpf/ViewModels/<Name>ViewModel.cs`
   - `public sealed partial class <Name>ViewModel : PageViewModel`
   - Override `Title => L.T("<中文标题>")` and `LoadCoreAsync()`
   - Use `[ObservableProperty] private ... _camelCase;`, `[RelayCommand]` methods, constructor-injected services
2. View: `src/QMusic.Wpf/Views/<Name>View.xaml` (+ `.xaml.cs`)
   - Mirror `ChartsView.xaml`: `UserControl`, `PageScrollViewerStyle`, `PageTitleTextStyle`, `IconButtonStyle`, `DynamicResource` brushes, `{loc:Loc Key='中文'}` for all visible text
3. Registration:
   - VM→View `DataTemplate` in `src/QMusic.Wpf/App.xaml`
   - VM in `App.xaml.cs::ConfigureServices` as `AddTransient`
4. Navigation (only if reachable from the sidebar):
   - Add an `AppPageKind` member, `Go<Name>Async`, and a `CreatePage` case in `src/QMusic.Wpf/Services/NavigationService.cs`
   - Add the `[RelayCommand]` in `MainViewModel.cs` and the sidebar button in `MainWindow.xaml`
5. Localization: add every new Chinese key to `src/QMusic.Application/Localization/en-US.json` with an English value.
6. Verify with the `/verify` skill: zero-warning `dotnet build QMusic.sln -c Release`.
