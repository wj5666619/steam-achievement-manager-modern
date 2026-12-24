# Steam Achievement Manager · 现代翻新版

[![build](https://github.com/wj5666619/steam-achievement-manager-modern/actions/workflows/build.yml/badge.svg)](https://github.com/wj5666619/steam-achievement-manager-modern/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/wj5666619/steam-achievement-manager-modern?label=release&color=4fa3ff)](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest)
[![downloads](https://img.shields.io/github/downloads/wj5666619/steam-achievement-manager-modern/total?color=5ad19a)](https://github.com/wj5666619/steam-achievement-manager-modern/releases)
[![platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x86-0078d4)](#readme)
[![license](https://img.shields.io/github/license/wj5666619/steam-achievement-manager-modern?color=f0b455)](LICENSE.txt)

**简体中文** · [English](README.en.md) · [更新日志](CHANGELOG.md) · [官网](https://wj5666619.github.io/steam-achievement-manager-modern/)

Steam Achievement Manager（下称 SAM）是用于管理 Steam 成就与统计数据的轻量工具。**本项目是 [gibbed/SteamAchievementManager](https://github.com/gibbed/SteamAchievementManager) 的翻新版本**：运行框架升级到现代 .NET，界面重做为 Steam 风格深色主题，**成就/统计的读写逻辑与原版一致**，并在此基础上把“一键解锁”做到底——单个游戏一键解锁并保存、**整个游戏库一键解锁（受保护的游戏自动跳过、继续下一款）**，以及五种工作语言。

> 📢 **公告**
>
> 1. 如果觉得这个项目有用，请在 GitHub 上点个 Star 支持一下 → [项目主页](https://github.com/wj5666619/steam-achievement-manager-modern)
> 2. Bug 反馈与交流群：🐧 QQ **1090095824** ・ ✈️ 电报群 [t.me/wj5666619](https://t.me/wj5666619)

从 8.2 起，**启动器 / 选择器 / 成就管理器 / 全库解锁四个窗口合并成一个 `SAM.exe`**（单文件自包含，约 30.4 MB，空闲占用约 11 MB；另有一个约 0.8 MB 的轻量包，需装 .NET 10 桌面运行时），靠第一条参数切换角色。

> 使用前提不变：需要已安装并登录的 Steam 客户端，且 Steam 必须处于运行状态。

官网（GitHub Pages）：<https://wj5666619.github.io/steam-achievement-manager-modern/> —— 特性、截图、命令行参数与上手指南都在这一页。

## 简介

一句话：**把整个 Steam 库的成就一次处理完**——把「选游戏 → 解锁 → 挂时长 → 出报告」这些要重复几百遍的动作，收进同一个单文件程序里。

上游 SAM 是按游戏开窗、逐个点；这个翻新版保留同一套成就/统计读写逻辑（本地 `Steamworks` 接口，读写的都是**你自己账号**的本地数据），把操作对象从「一款游戏」换成「整个库」：

| 能力 | 说明 |
|---|---|
| **整库一键解锁** | 枚举账号真实库（含家庭共享并标注归属），逐款跑；受保护的游戏自动跳过、直接进下一款，跑完出逐款结果（失败 / 受保护跳过 / 解锁成功） |
| **跳过没有成就的** | 库里大量游戏根本没有成就，扫描时直接略过，不占一次开跑名额 |
| **断点续跑** | 进度写进 `batch-state.json`，中途停掉或断电，下次接着跑；确认没有成就的游戏 30 天内不再重扫，`--only-failed` 只重跑失败项 |
| **撤销本次** | 每次解锁带会话 ID，可按「哪一次运行」把整批游戏还原到那次之前的状态 |
| **快照与对比** | 每款游戏改动前留快照，可对比两次快照的差异 |
| **全库成就搜索** | 一处搜「哪款游戏还差什么」，支持按游戏名 / 成就名检索、按稀有度排序 |
| **托盘挂时长** | 选游戏、设分钟数，程序在托盘里把游戏挂成「正在运行」，关窗不中断；带成绩单与每日目标 |
| **无人值守** | `--dry-run` 先预览不写数据、`--apps` / `--from-file` 白名单、`--headless` 批量，可挂到任务计划程序 |
| **单文件 + 五语** | 四个角色合并成一个 `SAM.exe`，靠参数切换；简中 / 英 / 法 / 俄 / 西，界面与命令行提示一起切 |

也把不适合的边界说清楚：它只改**自己账号**的本地成就数据，不碰云同步、不碰别人的账号；Steam 官方不支持这类改动，账号风险请自行判断。

## 下载

- 直接用：[SAM-Modern-8.21.2-win-x86.zip](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest) —— 解压得到一个 `SAM.exe`，双击即用（x86 自包含，目标机无需安装 .NET）
- 轻量包：[SAM-Modern-8.21.2-win-x86-fd.zip](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest) —— 约 0.8 MB，只含 `SAM.exe`，需要先装 [.NET 10 桌面运行时](https://dotnet.microsoft.com/download/dotnet/10.0)
- 源码：[SAM-Modern-8.21.2-source.zip](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest)
- 校验：两个包的 SHA-256 见同一 Release 的 `SHA256SUMS.txt`。Windows 上核对一条命令即可：
  ```
  certutil -hashfile SAM-Modern-8.21.2-win-x86.zip SHA256
  ```
  程序内的在线更新同样会校验（`version.json` 的 `sha256` / `bytes`），对不上直接丢弃。

> 说明：本项目发布的可执行文件**没有做代码签名**。Windows SmartScreen 首次运行会提示「未知发布者」，点「更多信息 → 仍要运行」即可；文件是否被篡改请以上面的 SHA-256 为准。

## 界面预览

启动器 · 一个入口：Steam 状态、选游戏、一键解锁全部游戏、语言切换：

![启动器](docs/preview/launcher.png)

同一个窗口切换成法文：

![启动器·法文](docs/preview/launcher-fr.png)

成就管理器 · 深色表格 + 批量操作 + 语言下拉（真实窗口，555 项成就的游戏）：

![管理器](docs/preview/manager-window.png)

成就页预览（mock 数据，展示受保护成就标记与“解锁并保存”）：

![成就页](docs/preview/manager-achievements.png)

统计数据页：

![统计页](docs/preview/manager-statistics.png)

游戏选择器 · 磁贴列表 + 过滤：

![选择器](docs/preview/picker.png)

**一键解锁全部游戏** · 开跑前只扫描清单，不写任何数据：

![批量·清单](docs/preview/batch-window.png)

跑完后的逐款结果（失败 / 受保护跳过 / 解锁成功各一行）：

![批量·结果](docs/preview/batch-run.png)

全部界面图标（16 枚矢量图标 × 6 档尺寸）：

![图标集](docs/preview/icons.png)

---

## 一、这次翻新做了什么

### 1. 工程现代化：.NET Framework 4.8 → .NET 10

| 项目 | 原版 | 现在 |
| --- | --- | --- |
| 目标框架 | `net48` | `net10.0-windows` |
| 平台 | x86 | x86（`PlatformTarget=x86`，`RuntimeIdentifier=win-x86`） |
| 语言版本 | 9.0 | latest |
| 版本号 | 7.0.x | 8.5.3 |
| 输出 | 两个独立 exe | **一个单文件 `SAM.exe`**（四个窗口合并） |
| app.config / 包依赖 | 有 / 无 | 移除（.NET Core 下无用），仍保持**零 NuGet 依赖** |

`PlatformTarget` 必须保持 **x86**：`SAM.API` 通过 P/Invoke 直接加载 Steam 安装目录下的 32 位 `steamclient.dll`，改成 AnyCPU/x64 会直接失效。

### 2. 界面翻新：深色主题 + 自绘控件

新增独立皮肤工程 **`SAM.UI`**（纯 UI，不含业务逻辑，被所有窗口复用）：

- `Theme.cs` — Steam 风格深色配色、字体缓存、圆角绘制工具、深色标题栏（`DwmSetWindowAttribute`）、深色滚动条（`SetWindowTheme`）。
- `DarkToolStripRenderer.cs` — 工具栏/状态栏/菜单深色渲染：胶囊按钮、Chip 选中态、强调色实心按钮、细分隔线、深色右键菜单。
- `ToolStripItems.cs`、`ThemedTabControl.cs`、`ThemedDataGridView.cs`、`ThemedCheckBox.cs`、`RoundedButton.cs` — 一套自绘控件。
- `AchievementListView.cs` — 成就列表：圆角勾选框、52px 圆角成就图标、未解锁暗罩、斑马纹、悬停/选中高亮、受保护成就左侧红色标记、解锁时间绿色右对齐、自绘列头。
- `Glyphs.cs` — 16 枚矢量图标（24×24 网格），任意 DPI 清晰。
- `Lang.cs` / `LanguageMenu.cs` / `AppSettings.cs` — 多语言运行时与语言下拉。
- `Self.cs` — “拉起自己”的统一入口：单 exe 下按子命令重新启动。

### 3. 单 exe：四个窗口，一个可执行文件

原来 `SAM.Launcher.exe` / `SAM.Picker.exe` / `SAM.Game.exe` / `SAM.Batch.exe` 并列，8.2 起合并：

| 命令 | 角色 |
| --- | --- |
| `SAM.exe` | 启动器（默认） |
| `SAM.exe picker` | 游戏选择器 |
| `SAM.exe game <appId>` | 成就管理器 |
| `SAM.exe batch` | 全库一键解锁 |
| `SAM.exe <appId>` | 等价于 `game <appId>`（兼容老用法） |

四个角色工程改成类库（各自暴露 `Program.Run(...)`），入口 `SAM/Program.cs` 按参数分发。**窗口之间仍然是“重新启动自己”**：`Self.Start(Self.GameCommand, appId)`。

这么做的原因是 Steam 的 AppID 是**进程级**的：`Client.Initialize(appId)` 会写 `SteamAppId` 环境变量并校验 `SteamUtils.GetAppId()`，一个进程只能绑定一款游戏。所以“打开管理器”永远是一个新进程，全库解锁也是逐款拉子进程——合并的是**文件**，不是 Steam 上下文。

### 4. 图标全部重绘（应用图标 + 界面图标）

原版用作者自制的小 ico 和系统图标字体字符，这次全部换掉：

- **应用图标三枚**（深色圆角底板 + 青蓝主色）：`sam.ico`（奖杯 + 对勾）、`picker.ico`（游戏库网格）、`launcher.ico`（环 + 播放三角）。
- 均为 16/24/32/48/64/128/256 七档 ICO，每档独立缩放渲染，128/256 帧用 PNG 压缩；合并后 `SAM.exe` 使用 `launcher.ico` 作为文件图标。
- **界面图标 16 枚**：`Refresh`、`Reset`、`Save`、`Download`、`Lock`、`Unlock`、`Invert`、`Search`、`Filter`、`Add`、`Check`、`Flash`、`Globe`（语言）、`Play`、`Skip`、`Layers`（全库解锁）。

### 5. 版本与上游同步

当前版本 **8.5.3**（`FileVersion=8.5.3.0`）。标题里的版本号不硬编码，运行时读 `Application.ProductVersion` 的「主.次」（`Theme.TitleVersion`）。

与上游的对齐情况（2026-12-17 核对）：

- 上游 `master` 最新提交 `de8b710`（*Fix missing integer stats.*，2026-03-19），最新 release `7.0.41`；上游自 2026-03 后没有新提交。
- 逐文件 SHA-256 核对：上游 100 个文件中 **80 个逐字节一致**；63 个 `.cs` 中 **58 个一致**（8.0 基线），之后只增加 i18n 接入与角色分发。
- 升级到更新上游时（本机无 git，用压缩包比对即可）：

  ```powershell
  Invoke-WebRequest https://codeload.github.com/gibbed/SteamAchievementManager/zip/refs/heads/master -OutFile master.zip
  Expand-Archive master.zip -DestinationPath upstream -Force
  ```

### 6. 启动器

- **Steam 状态实时检测**：进程（`steam`）+ 注册表 `HKCU\Software\Valve\Steam\ActiveProcess\ActiveUser` 双判据，区分「没装 / 未运行 / 未登录 / 已登录」，绿黄红三色圆点，每 5 秒刷新。
- **一键进入**：主按钮拉起选择器；下方大按钮「一键解锁全部游戏」。
- **AppID 直达**：填数字直接进管理器。
- **打完自动回位**：启动器隐藏后监听子进程退出，子窗口关掉自动回到启动器。
- **左下角「检查更新」**（8.5.0 起）：启动时自动查一次，按状态显示「已是最新 8.5」「下载 8.5.3」「下载中 42%」；点一下在应用内下载，下完自动替换并重启（再点一下可取消）。
- 单实例运行，右上角可切换界面语言。

---

### 7. 图片与取图速度（8.3.0 起）

选择器里的游戏封面、管理器里的成就图标，以前是「一张一张同步下载、下完就丢」，冷启动要等网络、切回来又得重下。8.3.0 换成三级缓存 + 多线程取图：

- **三级缓存**：内存 → 磁盘 → 网络。封面存 `%APPDATA%\SAM-Modern\cache\covers\<AppID>.jpg`，图标存 `cache\icons\<AppID>\<文件名>`，第二秒打开同一款游戏直接读盘。
- **列表不再请求网络**：改扫本地 `appcache\stats\UserGameStatsSchema_<AppID>.bin`，用 `SteamApps001.GetAppData` 取名字。实测列表出图时间从 **20~26 秒降到 70 毫秒左右**。
- **并行取图**：封面 6 路、图标 10 路并行，全部在专用线程上跑，UI 不卡；图标同一张被多个成就共用时只下一次。
- **取图走独立进程**：本进程加载 `steamclient.dll` 之后 TLS 握手会卡死（这台机器上 schannel 的证书吊销检查连不出去），改成调系统自带 `curl.exe --ssl-no-revoke` 取图，稳定且不阻塞 UI。
- **图片规格统一**：封面 184×69、图标 64×64，填满 + 居中裁切，不再拉伸变形。
- 实测（5 款游戏 / Zup! 4 的 547 张图标）：冷启动封面 **约 4 秒**下完 5 张，热启动 **76 毫秒**全部命中；成就图标冷启动 547 张约 **19 秒**，热启动瞬间显示。
### 8. 真实游戏库（8.4.0）

以前的列表只扫 `appcache\stats\UserGameStatsSchema_*.bin`——stats 目录里往往只有十几个文件，于是上千款游戏的库只显示出个位数。8.4.0 改成枚举真实库：

- **名单来源**：`appcache\librarycache\<AppID>\`（Steam 给库里每款游戏预取过封面素材，实测 3595 个目录）为主，并上 `userdata\<id>\config\localconfig.vdf` 的 `apps` 段、`steamapps\*.acf`、`appcache\stats`、注册表 `HKCU\Software\Valve\Steam\Apps`。
- **类型过滤**：`GetAppData(id, "type")` 只保留 `game` / `beta` / `application`，把 DLC、原声集、工具、试玩挡掉，口径贴近 Steam 客户端的「所有游戏」。
- **封面直接读本地**：`librarycache` 里就有 `library_header_<lang>.jpg` / `header.jpg` / `library_600x900.jpg`，选择器的封面不再依赖网络，**首屏整库封面全部秒出**。
- **批量口子（8.6.3 再提速）**：批量窗口现在默认只扫「本机有成就数据」的游戏，并把这套扫描压到几百毫秒：
  - 先一次性遍历 `appcache\stats` 与 `appcache\achievementscache`，把有成就数据的 AppID 收成一个集合；以前是每款游戏各查一遍磁盘（几百次目录列举）。
  - 名字 / 类型 / 是否拥有 缓存在 `%LOCALAPPDATA%\SAM-Modern\library-cache.json`（7 天），第二次扫描不再问 Steam。
  - 真要问的部分用最多 3 条并行连接分片查询；「仅扫有成就的」模式下名单已确定是游戏本体，只补一个名字，省掉「是否拥有」「类型」两次调用。
  - 实测同一台机器：旧版默认扫全库、随后一款款起子进程，等于卡死；新版默认只列已缓存成就数据的游戏，扫描本身 **332 毫秒**（旧版要数秒才把上千行铺进表格）；8.6.5 起窗口一打开就拿上次扫描的快照把表格铺好，同时后台只读 stats 目录（28 个文件）刷新。8.6.3 又砍掉注册表垃圾源、改用 appmanifest 本地名字、排序换 Ordinal 比较，同一份库 **冷扫 32 毫秒 / 热扫 29 毫秒**。
  - 想扫整库也可以，取消勾选「仅扫有成就数据的（快）」即可，列表按「有成就数据的在前」排序。
- **一键解锁窗口不再另起进程（8.6.6）**：以前点「全库一键解锁」会再拉起一个 `SAM.exe batch`，光等新进程起来就要 **700 毫秒**。现在批量窗口用 `ShowDialog()` 直接开在启动器进程里（`SAM.Launcher` 增加对 `SAM.Batch` 的工程引用），同一个 `SAM.API.Client` 连接复用，点击到 9 行清单铺好 **约 50 毫秒**（进程启动 393 ms → 快照铺表 430 ms → 后台刷新完成 481 ms，扫描本体 10 ms），关掉窗口就回到启动器。`client` 初始化失败时自动回退成老路子（另起 `batch` 进程）。
#### 列表只说「还能解锁什么」（8.9.5）

批量窗口以前把库里每一款都铺出来，没成就的和已经 100% 的都混在里头。8.9.5 把「该列谁」交给 Steam 自己的本地数据判断：

- **起点是当前登录账号的库**：库封面缓存 + 玩过的 + 已安装 + 有成就定义，不从注册表那份「这台机器见过的应用」里捞，商店残留和别人的共享包不会混进来。
- **跳过没有成就的游戏**：只留本机存在 `appcache\stats\UserGameStatsSchema_<AppID>.bin` 的条目。
- **跳过已经全解锁的游戏**：读 `userdata\<账号>\querycache\achievements\achievements_<appid>_user_achievements_<steamid>-*.cmsg`（gzip JSON），基础游戏组已完成、且没有未完成的 DLC 组，就剔除；`config\librarycache\achievement_progress.json` 的 `all_unlocked` 作为补刀。
- **为什么这样快**：纯本地读文件（一千余份 gzip + 一张汇总表，并行解析），不再「每款起一个 `SAM.exe game <id>` 子进程去问 Steam」——Steam 的 AppID 是进程级的，子进程每次要 0.6–6 秒，一款款问会把扫描拖成几分钟。本机 371 款在库游戏全流程 **197–232 ms**。
- **保守兜底**：本地没有记录或读不出来时不删条目，宁可多列一款，也不把能解锁的藏起来。
- **随时可重来（8.9.6）**：批量窗口右下角「重新扫描」会清掉本地名单缓存、按当前库重新枚举一遍；命令行等价于 `batch --headless --yes --dry-run --rescan`。

#### 起点真的是「整个库」（8.10.0）

8.9.7 把 `IsSubscribedApp` 整个拆掉、直接拿「本机有成就定义」当库，结果是 373 款——那不是库，那是「有成就定义的那批」。8.10.0 把拥有关系还给 Steam：

- **候选**：这台机器上出现过的全部 AppID（库封面目录 + `localconfig` 玩过的 + 已安装 + 有成就定义 + 注册表），本机 3673 个。
- **拥有**：逐款 `SteamApps008.IsSubscribedApp`（唯一权威的本地拥有关系），再按 `SteamApps001` 的 `type` 剔掉 DLC / 原声 / 工具 / 视频 / 试玩。
- **结果**：**2777 款**真实游戏（122 款没拥有、768 款不是游戏本体）。
- **列表 = 整个库**：顺序「待解锁 → 已全解锁 → 无成就」，后两类灰显并写明 `已全解锁 16/16` 或 `无成就`；勾「只看有成就的」/「只看待解锁」再往下折。
- **开始解锁只跑能跑的**：有成就且未全解锁的那 1220 款才下发子进程，一款都没有时直接提示。
- **顶部两行账**：`库内 2777 款 · 有成就 1220 款 · 待解锁 369 款 · 已全解锁 851 款` + `已累计解锁 76,954 项成就`。
- **实测**：枚举 43 ms + 拥有/名字 160 ms + 进度标注 91 ms = 扫描 **312 ms**（名字命中缓存就不再问 IPC）。
- **历史（8.9.7–8.9.10）**：那几版把「本机成就定义」当库、并把 `Total` 从 0 修成真实比分、加上累计条数——这些统计与比分的逻辑保留下来了，只有「谁是库」这件事被 8.10.0 换掉。
#### 挂时长（8.13.0）

- **入口**：启动器「挂时长」，或 `SAM.exe idle`。
- **原理**：SAM 连客户端本来就是以某款游戏的身份连的（写 `SteamAppId`，客户端据此认为该 AppID 在跑）。保持 N 分钟再断开，客户端就把这 N 分钟记进 `localconfig.vdf` 的 `Playtime` —— **游戏不用装在本机，也不改任何成就/统计**。
- **界面**：整库列表 + 搜索 + 勾选，每款挂多少分钟（1–1440）、跑完是否从头再来；「已挂」一列直接读 `localconfig.vdf`，跑一次就能看到涨。勾选和分钟数存在 `%LOCALAPPDATA%\SAM-Modern\idle.json`。
- **命令行**：`SAM.exe idle --apps 440,570 --minutes 30 [--loop]`；单款子进程 `SAM.exe idle <appId> --minutes N --child`。
- **自定义（8.14.0）**：顶部一行 `自定义 | AppID | 显示名 | 加入`，填任意 AppID（不必在库里、不必安装），名字随你起；回车即加入，排在列表最前并标「· 自定义」。同一 AppID 再加一次＝改名，`选中 → Delete` 删除。条目存在 `idle.json` 的 `custom`（缩进、中文不转义，记事本可直接改）。
- **改名与别名（8.15.0）**：列表任意一行右键 → `重命名…`（`F2` 同效）/ `恢复库内原名` / `复制 AppID` / `删除这条自定义` / `清空全部自定义`。库内游戏也能直接起别名；改名窗口留空＝用 AppID，最多 60 字。悬停名字显示 `#AppID`（自定义行同时带库内原名）。
- **注意**：AppID 是进程级的，所以一款一个子进程；`停止` 会立刻杀掉当前子进程（这一款不足一分钟的部分通常不计）。

#### 自有与家人共享（8.17.0）

Steam 客户端对「家人共享」的游戏同样报 `IsSubscribedApp = true`，所以 2777 款里混着别人的库。8.17.0 把这些标注出来，但**一款都不藏**：

- **判据**：Steam Web API `IPlayerService/GetOwnedGames`。本机磁盘上没有任何授权归属信息（`localconfig.vdf` 只有 `LastPlayed`/`Playtime`/`BadgeData`；`config.vdf`、`loginusers.vdf`、`libraryfolders.vdf` 都没有 License/Owner），直问客户端的 `ISteamApps008.GetAppOwner` 会让进程当场 `0xC0000005` 崩，所以只能走 Web API。
- **Key 是可选的**：启动器右上角语言菜单 → `设置 Steam API Key…`（免费申请），只存本机 `%APPDATA%\SAM-Modern\settings.json`，可一键清除，也认环境变量 `SAM_WEBAPI_KEY`。不填 Key 时整库照常列出、照常解锁，只是不标注。
- **缓存 12 小时**：`%LOCALAPPDATA%\SAM-Modern\owned-apps.json`，冷启动多一次 8 秒上限的请求，之后每次扫描只是查表（+12 ms）。
- **哪里能看到**：选择器列表与批量列表里，共享款行尾带 `· 共享`；状态栏/计数行写「共 N 款，其中家人共享 M 款」。

#### 体积与内存：44.0 → 31.1 MB（8.13.0 → 8.16.0）

- WinForms 明确不支持 `PublishTrimmed`（`NETSDK1175`），所以没走裁剪；改在**单文件打包清单算完之后**摘掉用不到的运行时程序集 —— 8.13.0 先摘 6 个（44.0 → 36.4 MB），8.16.0 再摘 25 个（36.4 → 31.1 MB，zip 26.1 MB）：调试器/DI（`mscordaccore*`、`mscordbi`、`clrgc`、`clretwrc`）、老技术栈（VB、`Microsoft.CSharp`、`CodeDom`、`XDocument`、`ConfigurationManager`）、网络里用不到的分支（Mail、HttpListener、QUIC/msquic、HttpWebRequest、Pkcs、Cryptography.Xml）等。
- **`System.Diagnostics.DiagnosticSource` 必须留**：`PictureBox` 的静态构造会建 `HttpClientHandler`，摘了启动器直接 `TypeInitializationException`。
- **常驻内存**：`ConcurrentGarbageCollection=false`（桌面工具不需要后台 GC 线程）+ 选择器封面改成「只取可视行」（原来是收到一款游戏的 `AppDataChanged` 就排队取封面，等于整库预载），`ImageList` 加 900 张硬上限。挂时长窗口 168.5 → 154.6 MB、私有内存 104 → 90 MB。
- 所有角色全部回归过：启动器 / 选择器 / 管理器 / 批量 / 挂时长 / 更新 / 还原。
- 还嫌大就走轻量包（~700 KB + .NET 10 桌面运行时）。

#### 第二轮打磨：少等、好点（8.12.0）

- **按文件戳缓存**：`achievements_*.cachedmsg` 的「修改时间 + 长度」没变就不再解 gzip / parse，第二次扫描直接复用对象；标注日志末尾会写「复用 N 个解析结果」。
- **一款游戏只问一次状态**：解锁前那份备份快照当状态表用，`GetAchievement` 从每款 N 次降到 0 次。
- **键盘流**：`F5` 重扫 · `Ctrl+F` 搜索 · `Ctrl+Enter` 开跑 · `Esc` 关窗；搜索输入停 180 ms 才筛一次，不再每个字母重排全表。
- **窗口可拉大**：表格吃满中间、底部按钮贴下沿，位置大小记在 `%LOCALAPPDATA%\SAM-Modern\ui.json`。
- **报告可定位**：右键「打开报告」按钮，直接在资源管理器选中文件。
- **镜像探针 10 s → 6 s**、整批最多等 8 s 就开下，慢镜像不拖后腿。
- **CLI 也更像样**：`--json` 报告多 `byReason`，控制台多了「全库 / 本次 / 跳过」计划行。

#### 扫描和列表的日常手感（8.11.0）

- **重复扫描秒回**：候选名单指纹没变、且 6 小时内扫过，直接复用缓存里的拥有关系与类型（`query 154 ms → 1 ms`，整轮 `330 → 167 ms`）；类型也缓存，冷扫描 ~240 ms。
- **长游戏不白等**：同一款连续 40 条被 Steam 拒绝就提前收工，已写的照常提交。
- **找得到、点得动**：搜索框 + 列头排序（名字升/降、待处理优先）；右键「打开这款 / 只重扫这款 / 还原这款 / 复制 AppID」；可选「显示封面」，只加载可见行。
- **报告能读**：末尾一行「按原因汇总：`ok=74 empty=253 protected=57 refused=2`」，JSON 里是 `byReason`。
- **不做 ReadyToRun**：实测 R2R 46.6 MB / 启动 660–690 ms，普通包 44 MB / 577–593 ms，数据摆在这儿，别再折腾。

#### 遇到写不了的就跳下一条（8.10.2）

- **逐条判断**：受保护成就（服务端托管）、读不到状态的成就、本来就解锁的成就 —— 各记一笔就跳过，同款里能写的继续写；一款跑完还会把跳过原因写进报告（`alreadyUnlocked` / `noData` / `protectedSkipped`）。
- **整款跳过说得清**：`这款没有成就，已跳至下一款` / `成就本来全解锁 N/N，已跳至下一款` / `受保护 N 项，已跳至下一款`。
- **开跑前先报计划**：`全库 X 款 · 本次处理 Y 款 · 跳过 Z 款（无成就 / 已全解锁）`，列表始终是整个库。

#### 开始解锁真的会解锁（8.10.1）

8.10.0 列全了库，但按下「开始解锁」几乎全是跳过、0 款解锁。8.10.1 修的是执行链路：

- **单条被拒不再拖垮整款**：`SetAchievement` 失败就记一笔、继续写下一条；能写的照样写，全部被拒才报「Steam 拒绝写入 N 项」。
- **修名单错位**：只下发「有成就 + 未全解锁」子集时，循环却按原始列表取元素（跑 A 标 B）。
- **试玩 / 测试版**（子进程 exit 3）归为跳过，不算失败。
- **结论落盘**：`empty / protected / refused / not-owned` 写进 `%LOCALAPPDATA%\SAM-Modern\completed.json`，「重新扫描」也不清，下次直接算已无可解锁。
- **旧账本清零**：探针时代留下的几千条 `not-owned` 假结论在加载时作废。
- **实测**：1376 款有成就的库 → 74 款解锁 **2185 项**成就、57 款全受保护、253 款早就 100%；再扫 `待处理 0 款 · 已全解锁 1376 款 · 累计解锁 83,192 项`。

#### 整库一键解锁（8.7.0）

以前批量窗口默认只列「本机已经缓存过成就数据」的少数几款，库里其余游戏根本不出现。8.7.0 改成**默认列整库**，点「开始解锁」就把整个库过一遍：

- **扫描仍是毫秒级**：整库候选名单 → 合并成真实游戏清单，`list=16ms stats=12ms cache=1ms query=75ms`，合计 **163 毫秒**。名字全部来自 7 天的 `library-cache.json`，只有缓存缺的才问 Steam（3 条并行连接）。
- **动态并发（2–12 路）**：Steam 的 AppID 是进程级的（`Client.Initialize(appId)` 会校验 `SteamUtils.GetAppId()`，一个进程只能处理一款），所以每款游戏必须单起子进程。8.6.0 起不再写死 8 路，而是按 `min(可用内存 × 0.55 ÷ 单款峰值 130 MB, 核数 × 2, 12)` 现算，环境变量 `SAM_BATCH_WORKERS` 可以覆盖（上限 16）。实测 **60 款 28.6 秒**（约 2.1 款/秒），整库首轮约 **20 分钟**。
- **单款开销砍一半**：子进程带 `DOTNET_BUNDLE_EXTRACT_BASE_DIR` 指向固定的 `%LOCALAPPDATA%\SAM-Modern\bundle`，46 MB 运行时只解包一次；批量模式不再下载成就图标、不再构建统计数据表 —— 单款从 **1.6–2.0 秒降到 0.5–0.9 秒**。
- **自动跳过的三类**（都不算失败，进度条继续走）：
  - 受保护 / 禁止写入的成就：`permission & 3 != 0` 的条目一律不动（例：刺客信条·大革命 57 项全受保护）。
  - 没有成就数据：Steam 没给 schema、`GetNumAchievements` 为空，直接「没有成就数据，已跳过」。
  - 已下架 / 试玩结束 / 共享收回：子进程先花 1 毫秒问 `IsSubscribedApp`，不是自己的立刻交报告（**11 秒 → 0.7 秒**）；真问不到时还有 6 秒止损点。
- **成就定义会现下**：只要游戏真属于你，`RequestUserStats` 会让 Steam 把 `UserGameStatsSchema_<appid>.bin` 写到 `appcache\stats`，随后就能读到成就定义并解锁（赛博朋克 2077 57 项、GTA V 77 项都是这样读出来的），状态栏会写「没有数据」而不是「失败」。
#### 可靠性升级（8.8.0）

8.7.0 解决的是「能不能一把跑完整库」，8.8.0 解决的是「跑错、跑断、跑慢的时候怎么办」：

- **更新包做 SHA-256 校验**：`version.json` 现在带 `sha256` 与 `bytes`，下载完成后整包校验，对不上就删包报错，镜像被劫持或塞了半个包不会再被当成新版本装进去。
- **解锁前自动快照，可一键撤销**：每款游戏落盘前先存一份状态快照（`%LOCALAPPDATA%\SAM-Modern\backup\<appId>\<时间>.json`，每款保留 5 份）。批量窗口多了「撤销本次解锁」：按这份快照逐条改回原状态再提交，受保护的成就跳过。命令行同样可用：`SAM.exe restore <appId> [--from 快照.json]`。
- **批量断点续跑 + 增量**：每款的结果记进 `%LOCALAPPDATA%\SAM-Modern\batch-state.json`（每 25 款落盘一次）。关掉窗口、断电、手动停止都不影响下次：勾着「跳过已知无成就」时，30 天内确认过「没成就 / 不是自己的」条目直接跳过，不再白起子进程；另有「只重试失败」，只把上一轮失败的那些再跑一遍。
- **报告三份**：`batch-report-<时间>.txt` 之外再落 `.csv` 与 `.json`（同样的列：游戏、AppID、结果、解锁数、受保护跳过数、说明），CSV 可直接丢进表格，JSON 给脚本用。
- **无窗口跑批**：自动模式不再建那个「藏起来的窗口」，改成纯线程泵（`SAM.Game\AutoRunner.cs`）。实测同一台机器跑 TF2：**峰值内存 138.6 MB → 113.6 MB，单款耗时 1269 ms → 855 ms**；8 路并发常驻内存从约 1.1 GB 降到约 0.9 GB。schema 解析抽到 `GameSchema`，界面与批量共用一份。
- **慢源自动让位**：分块下载每块都限速止损（`--speed-limit 12288 --speed-time 12`），一块卡住就换下一个镜像重取这一块，不会让整包吊在最后一兆字节。
- **界面小修**：批量窗口的复选框文案缩短（「只扫有成就的」「跳过已知无成就」），库里名字是 `"LIFE" not found` 这类脏数据的条目改显示为 `App <appId>`，不再把 Steam 的错误字符串当游戏名。

### 9. 在线更新检查（8.5.0）


启动器左下角原来的「项目主页」按钮换成了「检查更新」，启动时自动查一次，国内、国外都能连上：

- **十路清单分段抢答**（`SAM.UI\UpdateService.cs`，8.9.4 起）：`api.github.com` 的 `releases/latest`、`cdn.jsdelivr.net`、`fastly.jsdelivr.net`、`raw.githubusercontent.com`、`gh-proxy.org`、`gh-proxy.com`、GitHub Pages（`wj5666619.github.io`）、`gh.nxnow.top`、`ghfast.top`、`ghproxy.net`。先放最有希望的三路，0.7 秒没人应答或需要交叉核对再放剩下七路；单源超时 3 秒、整体预算 3.5 秒。实测（家宽，5 次）整条 `SAM.exe update` 从 6.2 秒降到 **1.5–2.1 秒**，清单本身 1.2–2.6 秒就有结论。
- **取最高版本号，不被 CDN 缓存骗**（8.5.3，8.9.4 收紧窗口）：第一个回来的结果不当最终答案——再留 0.7 秒收其它源，取 `version` 最大的那个；只要有第二个源复述同一份「版本号 + SHA-256」就立刻返回，不再空等。jsDelivr 这类 CDN 常常还缓存着上一个版本号，若「先到先用」就会误判成「已是最新」。结论出来后仍在跑的 `curl` 子进程会被立即结束，命令行不会「有结论了还要再等两秒」。
- **清单缓存兜底**（8.9.4）：检查成功就把清单写进 `%LOCALAPPDATA%\SAM-Modern\manifest-cache.json`；十路全失败且缓存 7 天内有效时，仍能给出「当前已是最新」，不会只剩一句「检查失败」。
- **版本比对用完整号**（8.5.3）：窗口标题只露主.次（8.5），但更新比对读 8.5.3.0 这样的完整版本；否则 8.5.3 会把自己当成 8.5.0，永远提示有新版本。下载开始前还会再核一次，远端不比本地新就绝不动手，杜绝退回旧版。
- **取数仍走 `curl.exe` 子进程**：本进程加载 `steamclient.dll` 之后 schannel 的 TLS 会卡死（`CRYPT_E_REVOCATION_OFFLINE`），`HttpClient` / `SslStream` 全部会挂住，所以更新检查与取图一样调系统 `curl.exe --ssl-no-revoke`。
- **下载地址分国内 / 海外**（8.6.0 起按「组」划分）：清单里的 `downloads` 是数组，以 `github.com` / `objects.githubusercontent.com` 开头的是官方直链，其余是镜像；中文界面镜像组在前、官方组在后，其他语言反过来。只有 GitHub API 一路能给出带 tag 的资产地址时，再用内置的 `AssetMirrors`（`gh-proxy.org` / `gh-proxy.com` / `gh.nxnow.top` / `ghproxy.net`）现场拼出镜像链接。
- **清单文件**：全仓只有一份 `site\version.json`（`version` / `tag` / `page` / `notes` / `downloads` / `sha256` / `bytes` / `sha256Lite` / `bytesLite` / `downloadsLite`）。jsDelivr、raw、各家反代都指向 `site/version.json`，Pages 的 `/version.json` 就是它的部署副本；8.9.2 起仓库根目录不再放第二份，避免"镜像源读到旧版本"这种自伤。CI 里另有一条断言：清单版本必须等于 `Directory.Build.props` 的版本，打 tag 发版时 tag 必须等于 `v` + 版本号。
### 10. 在线下载与就地安装（8.5.1 起，8.6.0 提速）

以前点「下载」只是打开浏览器，现在整条链路都在 SAM 里走完：**下载 → 解包 → 替换 exe → 重启**。

- **多源分块并发**（8.6.0，`DownloadFast`）：先 `GetRemoteSize` 探总长（<4 MB 直接单源下），再用 `RankSources` 给每个源各取 64 KB 实测速度排序（14 秒上限，全失败就保留原序），然后开 `min(8, max(3, 源数×2))` 条线程，按 `max(1 MB, total/24)` 切块抢队列。每块按 `(块号+线程号+第几次)` 轮转换源重试，次数 = `max(3, 源数)`。实测 41.2 MB 安装包：单源最慢 31 KB/s（要 22 分钟），并发后 **161 秒、平均约 256 KB/s**，最快的一轮冲到 494 KB/s。
- **断点续传**：块文件写在 `%TEMP%\SAM-Modern-update\SAM-Modern-<版本>.zip.parts\`，长度已经对上的块下次直接跳过；取消或断网后重开是从剩下的块接着下，不从头来。
- **卡住就换源**：每块用 `curl.exe -r start-end` 单独取，`--speed-limit 12288 --speed-time 12`（低于 12 KB/s 撑 12 秒就退出）+ 退出码 0 且字节数精确相符才算成功，所以镜像返回 HTML 错误页、连接半死不活都会被立刻识别并换源重取；全部拼完之后再校验文件头必须是 `PK`，坏包直接丢。
- **进度与速度**：主程序每 150 毫秒读一次 part 目录的总长度算进度，按钮上显示「下载中 42%」，底部状态栏显示「速度 256K/s」（0.4 秒采样、0.55/0.45 平滑，<1 MB/s 用 K/s）。再点一下按钮随时取消。
- **安装**：从 zip 里取出 `SAM.exe`（`SAM.UI.UpdateService.ExtractExe`），把当前 exe 改名成 `SAM.exe.old`、新 exe 放到原位，然后拉起新版本并退出自己。Windows 允许重命名正在运行的 exe，所以不需要额外的更新器或管理员权限；下次启动会自动删掉 `.old`。
- **按钮不会被“幽灵上弹”点中**（8.6.0）：`RoundedButton` 只认「先在本按钮按下、再在本按钮上弹起」，远程桌面 / 自动化 / HID 发来的孤立 `WM_LBUTTONUP` 不再触发点击（曾经因此自己开始下载）；键盘 Space / Enter 走单独通道。
- **命令行同款**：`SAM.exe update` 无人值守跑完同一套流程，进度打在 stdout，退出码 `0` 已是最新或已更新、`1` 检查失败、`2` 下载失败、`3` 安装失败。
- **按形态取包**（8.9.1）：exe 小于 10 MB 视为轻量版，更新时只下 `-win-x86-fd.zip`（0.6 MB），完整版仍下完整包；清单里两个包各有 `sha256`/`bytes` 与 `sha256Lite`/`bytesLite`，轻量包缺哈希时自动退回完整包。自检门槛也按形态给（完整包 > 1 MB、轻量包 > 300 KB）。
- **测试钩子**：环境变量 `SAM_UPDATE_MANIFEST` 可以把清单地址换成任意一个（支持 `file://`），配合 `tools\UpdateProbe check|fast|download` 就能离线验证下载与解包，不会真去改本地 exe。
## 二、整个游戏库一键解锁（受保护的游戏自动跳过）

### 怎么做到“一款一款自动跑”

1. 枚举「你 Steam 库里真实存在的游戏」（`SAM.UI\SteamLibrary.GetCandidateAppIds`）：`appcache\librarycache` 下每款库内游戏的素材目录 + `localconfig.vdf` 的 apps 段 + `steamapps\*.acf` + 有成就定义的缓存，取并集；
2. 用 `SteamApps008.IsSubscribedApp` 过滤未拥有的，用 `SteamApps001.GetAppData(id, "type")` 只留 `game` / `beta` / `application`（排除 DLC、原声集、工具、试玩），名字取 `GetAppData(id, "name")`，**有本机成就数据的排前面**；
3. 对每款游戏启动 `SAM.exe game <appId> --auto-unlock --report <临时json>`，该进程后台完成「读取成就 → 全选解锁（跳过受保护）→ 提交」，写 JSON 后退出；
4. 批量窗口读回结果、更新行与进度条，**继续下一款**。

### 跳过规则

- **受保护成就**：`Permission & 3 != 0` 的一律不写，计入“跳过”数，其余照常解锁。
- **受保护的游戏 / 无成就的游戏**：报告 `protected`，显示“受保护，已跳过”，**不报错、不中断**。
- **未拥有 / 读取失败 / 超时**：记 `not-owned` / `failed`，同样继续下一款；单款超时 3 分钟，超时会结束子进程再继续。
- 自动模式下子进程**不弹任何 MessageBox**（否则整批会卡在看不见的对话框上）。

### 结果与报告

逐行显示每款游戏的结果，结束后在 exe 同目录写 `batch-report-yyyyMMdd-HHmmss.txt`（TAB 分隔、UTF-8）：

```text
game	appid	result	unlocked	protectedSkipped	text
Zup! 4	591420	ok	7	2	解锁 7 项（跳过受保护 2 项）
The Witcher 3	292030	protected	0	12	受保护，已跳过
```

底部汇总：`完成：3 款解锁、1 款跳过、1 款失败，共解锁 13 项成就。`

### 命令行参数

| 参数 | 作用 |
| --- | --- |
| `SAM.exe batch --dry-run` | 只扫描并列出可处理的游戏，不启动子进程、不写数据 |
| `SAM.exe batch --auto-start` | 窗口出现即开始 |
| `SAM.exe game <appId> --auto-unlock --report <path>` | 单款无人值守解锁，结果写 JSON |
| `SAM.exe picker` | 直接开选择器 |
| `SAM.exe update` | 检查并自动下载安装新版本，完成后重启 |
| `SAM.exe <appId>` | 直接开管理器 |

JSON 契约：`{appId, name, result, unlocked, protectedSkipped, total, message}`，`result` 取 `ok / protected / empty / not-owned / failed`。

> 第一次先跑 `--dry-run` 看清单，再正式执行。批量解锁会**真实写入你的 Steam 账号**，提交后不可撤销（除非手动再锁回去）。
>
> 测试钩子：环境变量 `SAM_BATCH_GAME_EXE` 可以把“干活的那个 exe”换成替身，用于跑通跳过逻辑而不写真实账号（正常使用不会设置）。

---

## 三、五种工作语言

界面语言可在各窗口里随时切换，选择写入 `%APPDATA%\SAM-Modern\settings.json`，下次启动沿用；首次运行按系统语言推断。

| 代码 | 语言 | 说明 |
| --- | --- | --- |
| `zh-Hans` | 简体中文 | 默认 |
| `en` | English | 回退语言（缺键自动回落） |
| `fr` | Français | |
| `ru` | Русский | |
| `es` | Español | |

- 语言包是内嵌 JSON（`SAM.UI\Lang\<code>.json`），五份**键集完全一致（各 144 键）**，缺键按「当前语言 → 英文 → 键名」三级回退。
- 切换即时生效：标题、工具栏、列头、标签页、状态栏、对话框、批量窗口全部跟着变。

---

## 四、8.0 起就有的“一键”增强

### 1. 批量操作自动跳过受保护成就
`Unlock / Lock / Invert` 碰到受保护成就（`Permission & 3 != 0`）不再逐个弹错误框，直接跳过，完成后状态栏汇总一次，例如 `Unlocked: 12 checked, 3 protected skipped`。手动单独点某一个受保护成就时仍会提示原因。

### 2. `Unlock & Save`：真正的一键
工具栏强调色按钮 **Unlock & Save**（`Ctrl+Shift+U`）：批量解锁后**立即提交到 Steam**，不需要再点 `Commit Changes`。

### 3. 快捷键

| 快捷键 | 作用 |
| --- | --- |
| `Ctrl+U` | 解锁当前列表全部（跳过受保护） |
| `Ctrl+Shift+U` | 解锁并立即提交 |
| `Ctrl+L` | 全部锁定 |
| `Ctrl+I` | 反选 |
| `Ctrl+S` | 提交修改 |
| `Ctrl+R` | 重新读取 |
| `Ctrl+F` | 跳到成就筛选框 |

### 4. 双击整行切换勾选
双击任意一行即可切换该成就的解锁状态（受保护成就双击只在状态栏提示）。

### 5. 待提交状态不再丢失
用 `Id → 勾选状态` 记录待提交内容，切换筛选、刷新列表后仍保留，只有成功提交后才清空。

### 6. 状态栏提示受保护数量
读取完成时显示 `Retrieved 12 achievements (3 protected, will be skipped) and 9 statistics.`。

---

## 五、目录结构

```
SAM-Modern/
├─ Directory.Build.props        # 统一目标框架 / x86 / 版本号等
├─ SAM.sln
├─ SAM/                         # 唯一的可执行文件：按参数分发到四个角色
├─ SAM.API/                     # Steam 原生接口封装（逻辑零改动）
├─ SAM.Game/                    # 成就管理器窗口（类库，角色 game）
├─ SAM.Picker/                  # 游戏选择器窗口（类库，角色 picker）
├─ SAM.Launcher/                # 启动器窗口（类库，角色 launcher）
├─ SAM.Batch/                   # 全库一键解锁窗口（类库，角色 batch）
├─ SAM.UI/                      # 皮肤库：Theme / 控件 / Glyphs / Lang / Self
├─ site/                        # 官网（GitHub Pages 源目录：index.html + assets）
├─ docs/preview/                # README 用的界面截图
├─ tools/
│  ├─ IconBuilder/              # 由 PNG 生成多尺寸 ICO；verify / extract 可校验 ico 与 exe 图标
│  ├─ WindowShot/               # 启动 exe 并用 PrintWindow 抓真实窗口（含标题栏）
│  ├─ Preview/                  # 用 mock 数据渲染界面预览图 + icons.png（不参与发布）
│  └─ run-tools-test.ps1        # 三个工具的端到端自测（12 项）
└─ dist/                        # 单文件发布产物：SAM.exe
```

## 六、构建与发布

需要 .NET SDK 10（本机验证于 `10.0.400`）。发布产物是 x86 单文件自包含。

```powershell
# 编译
dotnet build SAM.sln -c Release

# 发布：一个 SAM.exe（约 30.4 MB，内含 .NET 运行时）
dotnet publish SAM\SAM.csproj -c Release -r win-x86 --self-contained true -o dist
```

`SAM.csproj` 已设 `PublishSingleFile=true`、`IncludeNativeLibrariesForSelfExtract=true`、`EnableCompressionInSingleFile=true`；发布目录里除 `SAM.exe` 外只会多出几个 `.pdb`，删掉即可。日常使用双击 `SAM.exe`。

### 持续集成（GitHub Actions）

`.github/workflows/build.yml` 在 `windows-latest` 上跑，`push` / `pull_request` / 手动触发都会执行：

1. 编译 `SAM.sln` 与四个 `tools` 项目（Release）；
2. 校验 `SAM.UI\Lang` 五份语言包**键集一致**（缺键直接失败）；
3. 跑单元测试并带 `XPlat Code Coverage`，产物上传为 `coverage-<run>`；
4. **拦版本漂移**：`site/version.json` 的版本必须等于 `Directory.Build.props`，打 tag 时 tag 必须是 `v` + 版本号，两个包名也要对得上；
5. 单文件发布 `SAM.exe`，回读 `FileVersion` 是否为 `8.*`；
6. 跑 `tools\run-tools-test.ps1 -SkipWindow`；
7. 打出 `SAM-Modern-<版本>-win-x86.zip`、`-win-x86-fd.zip` 与 `-source.zip` 作为 artifact；
8. 产物留档（artifact，保留 30 天）。**8.9.4 起 CI 不再自动发 Release**：CI 打的包与本地打的包字节不同，两边往同一个 Release 传同名资产时后者覆盖前者，`site/version.json` 里的 sha256 立刻对不上、更新器校验必然失败。发版只由本地 `tools\MakePackages.ps1` + 发布脚本完成。

另有两条独立流水线：`pages.yml` 在 `site/**` 变更时部署官网；`codeql.yml` 对 C# 跑 security-and-quality 查询，结果进 Security 面板。`.github/dependabot.yml` 每周一检查 NuGet、每月检查 Actions。

### 诊断日志与性能基准

- **日志**：`%LOCALAPPDATA%\SAM-Modern\logs\app-YYYYMMDD.log`，按天分文件、自动清理 7 天前的。启动版本、更新检查失败、下载失败、安装回滚、未处理异常都会记一行；界面上仍然只有一句人话，排查时把这个文件发出来就够。
- **基准**：`tools/Bench` 单独给「库里有什么」的四段本地枚举计时，每项 3 次取中位数，输出 JSON 并落到 `%TEMP%\sam-bench\`：

  ```powershell
  dotnet run -c Release --project tools\Bench      # 本机 3656 款：全库候选 5.9 ms / 库目录 2.8 ms / 只看有成就的 0.7 ms
  ```

  CI 没有 Steam 库，只编译不运行；改扫描相关代码后在本机跑一次，和上一次的 JSON 对比。

## 七、已知说明

- 单文件 `SAM.exe` 约 **31.1 MB**（内含 .NET 10 运行时）。单文件包里的原生库首次运行会解压到临时目录，启动比目录版略慢一两秒。
- 若目标机器已装 x86 版 .NET 10 桌面运行时，可 `--self-contained false` 得到几百 KB 的产物。
- 批量解锁只处理 Steam 本地 `appcache\stats` 里有成就定义的游戏；部分在线服务型游戏由服务端校验，本地提交可能被服务器忽略，这与原版 SAM 行为一致。
- 启动器靠进程名 `steam` 与注册表判断状态，属于只读检测；判断失误不影响手动启动。
- 语言设置文件：`%APPDATA%\SAM-Modern\settings.json`（字段 `language`），删除即恢复自动检测。
- `tools/IconBuilder` 用法：

  ```powershell
  dotnet run --project tools\IconBuilder -- build source.png sam.ico --inset 6 --radius 26 --frames preview\icon-sam
  dotnet run --project tools\IconBuilder -- verify sam.ico --png preview\ico-256.png --size 256
  dotnet run --project tools\IconBuilder -- extract dist\SAM.exe preview\exe-icon.png
  ```

  退出码固定：`0` 成功 / `1` 参数错误 / `2` 文件缺失 / `3` 产物自检或解析失败 / `4` 运行异常。

### 关于代码签名

发布包**没有 Authenticode 证书签名**（个人项目，证书年费 + 每版本时间戳签名不划算），所以：

- 首次运行会看到 SmartScreen「未知发布者」，属预期，点「更多信息 → 仍要运行」。
- 想确认文件没被动过，用两种办法，任选其一：
  - 对 `SHA256SUMS.txt` 核验：`Get-FileHash .\SAM-Modern-*-full.zip -Algorithm SHA256`，比对 Release 页面那份清单。
  - 看签名状态：`Get-AuthenticodeSignature .\SAM.exe` 会显示 `NotSigned` —— 这是事实陈述，不是错误。
- 自己从源码构建的产物同样不会被签名；想签名就让 `signtool sign /fd sha256 /tr <时间戳服务器> /td sha256 /a SAM.exe` 走一遍。

### 工具自测

```powershell
.\tools\run-tools-test.ps1               # 12 项用例，逐项 PASS/FAIL
.\tools\run-tools-test.ps1 -SkipWindow   # 无人值守/没有桌面时跳过截图用例
```

## 八、许可

原项目作者 Rick (gibbed)，基于 **zlib** 许可发布；本翻新版沿用同一许可。原始项目地址：<https://github.com/gibbed/SteamAchievementManager>。
