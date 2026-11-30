# AGENTS.md

This file provides guidance to the AI agent when working with code in this repository.

## Project

QMusic is a Windows-only WPF music player (.NET 10, C#). Layered solution: `QMusic.Wpf` (Views/ViewModels) → `QMusic.Application` (services, abstractions, localization) → `QMusic.Domain` (models); `QMusic.Infrastructure` implements Application abstractions (Netease API, JSON persistence, media cache). MVVM via CommunityToolkit.Mvvm source generators; UI via MaterialDesignThemes; storage via System.Text.Json.

## Build & verify

- Only quality gate (no tests exist): `dotnet build QMusic.sln -c Release` must pass with zero warnings.
- On Linux add `-p:EnableWindowsTargeting=true`; the app itself runs only on Windows.
- If `dotnet` is not on PATH, say verification was not possible — never claim a build passed.
- Run (Windows): `dotnet run --project src/QMusic.Wpf/QMusic.Wpf.csproj -c Release`

## Releases

- Pushing a `vX.Y.Z` tag triggers `.github/workflows/release.yml`: builds a self-contained single-file win-x64 exe, zips it with `SHA256SUMS.txt`, and creates a GitHub Release. CI (`.github/workflows/ci.yml`) enforces the zero-warning Release build on pushes/PRs to `main`.

## Localization

- Chinese strings are the localization keys. C#: `L.T("中文")` / `L.F("模板：{0}", arg)`; XAML: `{loc:Loc Key='中文'}`.
- Add every new UI string to `src/QMusic.Application/Localization/en-US.json` (Chinese key → English value). A missing key silently falls back to the Chinese key in both languages.

## Adding a page

All wiring is manual; nothing is auto-discovered:

- `ViewModels/XViewModel.cs` extending `PageViewModel` (override `Title`, `LoadCoreAsync`) + `Views/XView.xaml`.
- VM→View `DataTemplate` in `src/QMusic.Wpf/App.xaml`; VM registration in `App.xaml.cs::ConfigureServices` (page VMs are transient).
- If sidebar-reachable: add `AppPageKind` member, `GoXAsync`, and a `CreatePage` case in `Services/NavigationService.cs`, plus the command in `MainViewModel.cs`.

## Conventions

- CommunityToolkit source generators: `[ObservableProperty]` on `_camelCase` fields; `[RelayCommand]` methods; file-scoped namespaces; `sealed` classes where possible.
- Comments may be English or Chinese; match the file.
- Commits: Conventional Commits in English, e.g. `feat(player): add lyric offset`.

## Gotchas

- Playback/search depends on the public Netease API (music.163.com, no login); tracks may fail by region, copyright, or rate limiting.
- App data: `%LOCALAPPDATA%\QMusic\` (settings, favorites, caches, `error.log`); default downloads: `…\MyMusic\QMusic`.
- Unhandled dispatcher exceptions are swallowed into a toast and `error.log` (`App.xaml.cs`) — a clean launch can still hide errors.
