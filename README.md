<div align="center">
  <img src="docs/logo.svg" width="108" alt="QMusic logo" />
  <h1>QMusic</h1>
  <p>一个基于 <strong>.NET 10 + WPF</strong> 的现代桌面音乐播放器</p>
  <p>在线播放 · 歌单榜单 · 搜索分页 · 实时歌词 · 桌面歌词 · 离线下载 · 中英双语 · 日夜主题</p>

<p>
    <img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white&style=flat-square" alt=".NET 10" />
    <img src="https://img.shields.io/badge/WPF-Windows-0078D4?logo=windows&logoColor=white&style=flat-square" alt="WPF" />
    <img src="https://img.shields.io/badge/C%23-Modern-239120?logo=csharp&logoColor=white&style=flat-square" alt="C#" />
    <img src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011-0078D4?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/Architecture-Layered-31C27C?style=flat-square" alt="Architecture" />
  </p>
</div>

> QMusic 以 QQ 音乐的视觉与交互为灵感，使用网易云音乐公开接口提供在线音乐体验。
> 本项目仅用于 .NET 10、WPF 与桌面客户端架构的学习和技术交流，请支持正版音乐。

## 预览

<p align="center">
  <a href="docs/screenshots/home.jpg"><img src="docs/screenshots/home.jpg" width="49%" alt="QMusic 首页" /></a>
  <a href="docs/screenshots/now-playing.jpg"><img src="docs/screenshots/now-playing.jpg" width="49%" alt="QMusic 播放页" /></a>
</p>

<p align="center"><sub>截图使用浅色主题；应用支持日间 / 夜间主题与中英文界面。</sub></p>

## 功能特性

### 音乐发现

- 首页轮播混合随机热门歌曲与新歌，可直接点击播放。
- 每日 30 首推荐、热歌榜 / 飙升榜 / 新歌榜 / 原创榜。
- 推荐歌单、新歌速递与 MV 精选。
- 歌单完整加载，不再只显示前若干首。
- 搜索歌曲与歌单，支持服务端分页与总数展示。

### 播放体验

- 在线音乐播放与本地媒体缓存。
- 启动自动预选随机歌曲，并提前缓冲。
- 当前歌曲播放时后台预取下一首，切歌更快。
- 随机播放、列表循环、单曲循环。
- 播完队列后可按规则继续随机推荐其他歌曲。
- 独立播放队列，支持定位当前歌曲。
- MV 播放与本地缓存。

### 歌词

- LRC 实时歌词、翻译歌词与自动滚动。
- 点击歌词跳转到对应播放位置。
- 独立桌面歌词窗口：单行展示、任意拖动、固定、透明背景和歌词颜色切换。
- 唱片封面旋转、旋律声波环与粒子闪烁效果。

### 收藏与下载

- 歌曲红心收藏，覆盖首页、歌单、搜索结果、播放栏与播放页。
- 歌单收藏，支持首页、搜索、排行榜、歌单详情与“我喜欢的音乐”页面。
- 收藏状态统一同步并持久化。
- 下载队列支持并发、暂停、继续、重试、删除与进度/速度显示。
- 下载记录持久化，支持本地文件播放。

### 界面与可访问性

- QQ 音乐风格布局与毛玻璃氛围背景。
- 日间 / 夜间模式全页面联动。
- 简体中文 / English 运行时切换。
- 主题化进度条、红心按钮、播放状态跳动竖线和悬浮定位操作。
- 支持窗口缩放、空格播放/暂停、`Ctrl+F` 聚焦搜索，以及 `Esc` 收起播放页/浮层。

## 技术栈

| 分类       | 技术                                     |
| ---------- | ---------------------------------------- |
| 运行时     | .NET 10 / C#                             |
| 桌面 UI    | WPF                                      |
| 架构模式   | MVVM、依赖注入、分层架构                 |
| MVVM       | CommunityToolkit.Mvvm                    |
| 图标与控件 | MaterialDesignThemes                     |
| 依赖注入   | Microsoft.Extensions.DependencyInjection |
| 数据       | System.Text.Json                         |
| 音乐数据   | 网易云音乐公开接口                       |
| 媒体       | WPF MediaPlayer + 自绘 MediaVideoSurface |

## 项目架构

```mermaid
flowchart TB
    WPF["QMusic.Wpf<br/>Views / ViewModels / Controls / Styles"]
    APP["QMusic.Application<br/>业务编排 / 抽象接口 / 本地化"]
    INF["QMusic.Infrastructure<br/>网易云 API / 媒体缓存 / 下载 / 设置 / 收藏"]
    DOM["QMusic.Domain<br/>歌曲 / 歌单 / 歌词 / 下载模型"]

    WPF --> APP
    WPF --> INF
    INF --> APP
    INF --> DOM
    APP --> DOM
```

- **QMusic.Domain**：纯领域模型，不依赖 UI 或基础设施。
- **QMusic.Application**：业务服务与接口契约，包含本地化和通用目录服务。
- **QMusic.Infrastructure**：网易云接口、媒体缓存、下载管理、JSON 持久化与系统能力。
- **QMusic.Wpf**：WPF 视图、ViewModel、控件、主题、动画和桌面交互。

## 项目结构

```text
QMusic/
├─ docs/
│  ├─ logo.svg
│  └─ screenshots/
├─ src/
│  ├─ QMusic.Domain/
│  │  ├─ Downloads/
│  │  └─ Music/
│  ├─ QMusic.Application/
│  │  ├─ Abstractions/
│  │  ├─ Localization/
│  │  ├─ Models/
│  │  └─ Services/
│  ├─ QMusic.Infrastructure/
│  │  ├─ Api/
│  │  ├─ Downloads/
│  │  ├─ Favorites/
│  │  ├─ Media/
│  │  └─ Settings/
│  └─ QMusic.Wpf/
│     ├─ Assets/
│     ├─ Controls/
│     ├─ Converters/
│     ├─ Localization/
│     ├─ Services/
│     ├─ Styles/
│     ├─ ViewModels/
│     └─ Views/
├─ QMusic.sln
├─ .gitignore
└─ README.md
```

## 快速开始

### 环境要求

- Windows 10 / 11（x64）
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- 可访问网易云音乐公开接口的网络环境
- 可选：支持 .NET 10 的 Visual Studio 或 JetBrains Rider

### 命令行运行

```bash
# 在项目根目录执行
dotnet restore
dotnet build QMusic.sln -c Release
dotnet run --project src/QMusic.Wpf/QMusic.Wpf.csproj -c Release
```

也可以直接运行 Release 产物：

```text
src\QMusic.Wpf\bin\Release\net10.0-windows\QMusic.Wpf.exe
```

### Visual Studio / Rider

1. 打开 `QMusic.sln`。
2. 将 `QMusic.Wpf` 设置为启动项目。
3. 选择 `Release` 配置并运行。

## 使用说明

- 顶部右侧的日/夜按钮用于切换主题。
- 顶部右侧的 `EN / 中文` 按钮用于切换界面语言。
- 首页歌单卡片、搜索结果、排行榜卡片和播放栏均可直接收藏。
- 歌单详情页支持收藏整个歌单。
- “我喜欢的音乐”页面集中展示收藏的歌曲和歌单。
- 播放页点击唱片下方红心可收藏当前歌曲。
- “词”按钮用于显示或隐藏独立桌面歌词窗口。
- 下载页可配置下载目录与下载音质，并管理下载、暂停、继续和删除任务。

## 本地数据

应用数据位于：

```text
%LOCALAPPDATA%\QMusic\
├─ settings.json             # 主题、语言、音量、下载设置
├─ favorites.json            # 收藏歌曲
├─ playlist-favorites.json   # 收藏歌单
├─ downloads.json            # 下载任务记录
├─ image-cache/              # 封面与图片缓存
└─ media-cache/              # 音频、MV 本地缓存
```

默认下载目录为系统“我的音乐”下的 `QMusic` 文件夹，可在下载管理页修改。

## 已知限制

- 使用公开接口，不提供账号登录、会员音质或私人 FM 等登录态功能。
- 部分歌曲可能因版权、地区或接口策略无法播放/下载。
- 公开接口可能随时调整、限流或不可用，播放能力依赖网络环境。
- 当前仅支持 Windows 桌面端。
- 项目暂未包含自动化测试。

## 后续可扩展方向

- [ ] 多音乐源适配层
- [ ] 本地音乐库扫描与导入
- [ ] 歌词逐字/K 歌模式
- [ ] 桌面歌词多行布局与字体设置
- [ ] MSIX / 安装包发布
- [ ] 自动化 UI 与单元测试

## 参与贡献

欢迎提交 Issue 或 Pull Request：

1. Fork 本项目并创建功能分支。
2. 保持分层结构与现有代码风格。
3. 确保 `dotnet build QMusic.sln -c Release` 通过且无新增警告。
4. 在 PR 中说明变更目的、行为和验证方式。

## 致谢

- [网易云音乐](https://music.163.com/) 提供公开音乐数据接口
- [.NET](https://dotnet.microsoft.com/) 与 [WPF](https://github.com/dotnet/wpf)
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)
- [MaterialDesignInXamlToolkit](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit)
- [Shields.io](https://shields.io/) 提供 README 徽章

## 免责声明

本项目与网易云音乐官方无关联，不提供任何音乐内容存储或分发服务。项目中的歌曲、封面、歌词及 MV 版权归原权利人与平台所有。请勿将本项目用于商业用途或批量下载、传播受版权保护的内容。