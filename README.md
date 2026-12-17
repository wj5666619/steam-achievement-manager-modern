# Steam Achievement Manager · 现代翻新版

[![build](https://github.com/wj5666619/steam-achievement-manager-modern/actions/workflows/build.yml/badge.svg)](https://github.com/wj5666619/steam-achievement-manager-modern/actions/workflows/build.yml)
[![pages](https://github.com/wj5666619/steam-achievement-manager-modern/actions/workflows/pages.yml/badge.svg)](https://wj5666619.github.io/steam-achievement-manager-modern/)

Steam Achievement Manager（下称 SAM）是用于管理 Steam 成就与统计数据的轻量工具。**本项目是 [gibbed/SteamAchievementManager](https://github.com/gibbed/SteamAchievementManager) 的翻新版本**：运行框架升级到现代 .NET，界面全部重做为 Steam 风格深色主题，**成就/统计的读写逻辑与原版保持一致**，并在此基础上追加了让“一键解锁”真正一次到底的能力——单个游戏一键解锁并保存、**整个游戏库一键解锁（受保护的游戏自动跳过、继续下一款）**，以及五种工作语言。

> 使用前提不变：需要已安装并登录的 Steam 客户端，且 Steam 必须处于运行状态。

官网（GitHub Pages）：<https://wj5666619.github.io/steam-achievement-manager-modern/> —— 特性、截图、命令行参数与上手指南都在这一页。

## 下载

- 直接用：[SAM-Modern-8.1.0-win-x86.zip](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest) —— 解压即用，双击 `SAM.Launcher.exe`（x86 自包含，目标机无需安装 .NET）
- 源码：[SAM-Modern-8.1.0-source.zip](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest)

压缩包内四个 exe（`SAM.Launcher.exe`、`SAM.Picker.exe`、`SAM.Game.exe`、`SAM.Batch.exe`）**必须放在同一目录**。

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
| 版本号 | 7.0.x | 8.1.0 |
| 输出 | 各项目独立 `bin` | 全部 exe 与依赖统一输出到 `bin\$(Configuration)\` |
| app.config / 包依赖 | 有 / 无 | 移除（.NET Core 下无用），仍保持**零 NuGet 依赖** |

`PlatformTarget` 必须保持 **x86**：`SAM.API` 通过 P/Invoke 直接加载 Steam 安装目录下的 32 位 `steamclient.dll`，改成 AnyCPU/x64 会直接失效。

### 2. 界面翻新：深色主题 + 自绘控件

新增独立皮肤工程 **`SAM.UI`**（纯 UI，不含任何业务逻辑，可被任意项目复用）：

- `Theme.cs` — Steam 风格深色配色、字体缓存、圆角绘制工具、深色标题栏（`DwmSetWindowAttribute`）、深色滚动条（`SetWindowTheme`）。
- `DarkToolStripRenderer.cs` — 工具栏/状态栏/菜单的深色渲染器：胶囊按钮、Chip 选中态、强调色实心按钮、细分隔线、深色右键菜单。
- `ToolStripItems.cs` — `AccentToolStripButton`、`ChipToolStripButton`、`ThemedToolStrip`、`ThemedStatusStrip`。
- `ThemedTabControl.cs` — 胶囊式标签页 + 选中下划线 + hover 反馈。
- `AchievementListView.cs` — 成就列表自绘：圆角勾选框、52px 圆角成就图标、未解锁暗罩、斑马纹、悬停/选中高亮、受保护成就左侧红色标记、解锁时间绿色右对齐、自绘列头。
- `ThemedDataGridView.cs`、`ThemedCheckBox.cs`、`RoundedButton.cs` — 深色表格 / 复选框 / 圆角按钮。
- `Glyphs.cs` — 16 枚矢量字体图标（矢量绘制，任意 DPI 清晰），替换原 Fugue PNG 图标。
- `Lang.cs`、`LanguageMenu.cs`、`AppSettings.cs` — 多语言运行时与语言下拉（见第三章）。

各窗口的 `*.Designer.cs` 全部重写，尺寸、间距、层级重新设计，并统一使用新图标。

### 3. 功能与代码一致性（重要）

翻新的原则是：**默认只改“长什么样”，不改“做什么”**。

- `SAM.API/**` 与成就/统计的读取、写入、提交、受保护判定（`Permission & 3`）、图标异步下载、`appcache` 的 KeyValue 解析、`games.xml` 拉取等实现**均未改动**。
- 8.0 阶段：58 个 `.cs` 与原版逐字节一致（SHA-256 校验相同）。
- 8.1 阶段为了 i18n，`GamePicker.cs`、两个 `Program.cs` 的**字符串与语言下拉**做了接入（逻辑分支不变）；功能层面的主动改动集中在 `Manager.cs`、`LauncherForm.cs` 与新增的 `SAM.Batch`。
- 设计器里的**字段名、控件类型语义、事件处理器名、控件层级全部沿用原版**，例如 `_MatchingStringTextBox.Text`、`_DisplayLockedOnlyButton.Checked`、`_MainTabControl.SelectedTab` 等调用点均无需修改。
- 原版中一处“看着像写反了”的事件绑定（`_DisplayLockedOnlyButton.Click → OnDisplayCheckedOnly`）也**原样保留**，行为与官方版本一致。

### 4. 图标全部重绘（应用图标 + 界面图标）

原版用的是作者自制的两张小 ico（`Blank.ico` 318 字节、`SAM.ico` 10 KB）和一套系统图标字体字符，这次全部换掉：

- **应用图标三枚**，深色圆角底板 + 青蓝主色，与界面配色同源：
  - `SAM.UI/Assets/sam.ico` —— 奖杯 + 对勾（管理器）；
  - `SAM.UI/Assets/picker.ico` —— 2×2 游戏库网格，右下角一块实心青（选择器）；
  - `SAM.UI/Assets/launcher.ico` —— 环 + 播放三角（启动器，批量窗口复用）。
  - 均为 16/24/32/48/64/128/256 七档尺寸的 ICO，每档独立缩放渲染；128/256 帧用 PNG 压缩存储。同时用于 exe 文件图标和窗口标题栏图标。
- **界面图标 16 枚**：`Refresh`、`Reset`、`Save`、`Download`、`Lock`、`Unlock`、`Invert`、`Search`、`Filter`、`Add`、`Check`、`Flash`、`Globe`（语言）、`Play`、`Skip`、`Layers`（全库解锁）。
- **清理**：删掉了失去引用的 `SAM.API/Pink.ico`、`SAM.Game/Blank.ico`、`SAM.Picker/SAM.ico`，以及四个 `.resx` 里内嵌的旧 `Icon1` / `$this.Icon` 二进制。

图标一览可随时重新生成：`tools\Preview\bin\Release\SAM.Preview.exe <输出目录>` 会写出 `icons.png` 与三张界面预览。

### 5. 版本与上游同步

当前版本 **8.1.0**（`FileVersion=8.1.0.0`）。窗口标题里的版本号不硬编码，运行时读 `Application.ProductVersion` 的「主.次」（`Theme.TitleVersion`），改 `Directory.Build.props` 一处即可全局生效。

与上游的对齐情况（2026-12-17 核对）：

- 上游 `master` 最新提交 `de8b710`（*Fix missing integer stats.*，2026-03-19），最新 release `7.0.41`（同日）；仓库只有 `master` 一个分支。上游自 2026-03 后没有新提交，翻新基线已是最新代码。
- 逐文件 SHA-256 核对：上游 100 个文件中 **80 个逐字节一致**；63 个 `.cs` 中 **58 个一致**（8.0 基线），8.1 在此基础上只增加了 i18n 接入点。
- 升级到更新上游时（本机无 git，用压缩包比对即可）：

  ```powershell
  Invoke-WebRequest https://codeload.github.com/gibbed/SteamAchievementManager/zip/refs/heads/master -OutFile master.zip
  Expand-Archive master.zip -DestinationPath upstream -Force
  # 再按哈希清单逐个比对，只把上游真实改动搬到本工程
  ```

### 6. 启动器 SAM.Launcher

原版只有两个窗口，用户得先想清楚"我要选游戏还是管成就"。现在多了统一入口，四个 exe 的关系是：

`SAM.Launcher.exe`（入口）→ `SAM.Picker.exe`（选游戏）/ `SAM.Batch.exe`（全库一键）/ `SAM.Game.exe <appId>`（管成就）

- **Steam 状态实时检测**：进程（`steam`）+ 注册表 `HKCU\Software\Valve\Steam\ActiveProcess\ActiveUser` 双判据，区分「没装 Steam / 未运行 / 运行但未登录 / 已登录」四种状态，绿黄红三色圆点 + 一句话提示，每 5 秒自动刷新，也可手动重新检测。
- **一键进入**：主按钮直接拉起选择器；未检测到 Steam 时先问一句"仍然要启动吗"。
- **一键解锁全部游戏**：主按钮下方的大按钮，确认后直接拉起批量窗口。
- **AppID 直达**：已知 AppID（如 440）时填数字直接进管理器。
- **打完自动回位**：启动器隐藏后监听子进程退出，子窗口关掉就自动回到启动器。
- 单实例运行，专属图标 `launcher.ico`，右上角可切换界面语言。

---

## 二、8.1 新增：整个游戏库一键解锁（受保护的游戏自动跳过）

这是本次最主要的新能力：不再需要一款一款手动打开、点解锁、点保存。

### 怎么做到“一款一款自动跑”

Steam 的 AppID 是**进程级**的（`Client.Initialize(appId)` 会写入 `SteamAppId` 环境变量并校验 `SteamUtils.GetAppId()`），一个进程只能处理一款游戏，所以 `SAM.Batch.exe` 采用**逐款拉子进程**的方式：

1. 扫描 Steam 安装目录的 `appcache\stats\UserGameStatsSchema_<appId>.bin`，得到“有成就数据”的候选游戏；
2. 用 `SteamApps008.IsSubscribedApp` 过滤掉未拥有的，名字取 `SteamApps001.GetAppData(id, "name")`，按名字排序；
3. 对每款游戏启动 `SAM.Game.exe <appId> --auto-unlock --report <临时json>`，进程在后台完成「读取成就 → 全选解锁（跳过受保护）→ 提交」，把结果写进 JSON 后自行退出；
4. 批量窗口读回结果、更新该行状态与进度条，**继续下一款**。

### 跳过规则（关键）

- **受保护成就**：Steam 标记为 `Permission & 3 != 0` 的成就一律不写，计入“跳过”数，其余照常解锁。
- **受保护的游戏 / 无成就的游戏**：整款游戏全部受保护，或该游戏虽有成就条目但读不到可写数据时，报告 `protected`，界面显示“受保护，已跳过”，**不报错、不中断，直接进入下一款**。
- **未拥有 / 读取失败 / 超时**：分别记为 `not-owned`、`failed`，同样继续下一款；单款超时上限 3 分钟，超时会结束该子进程再继续。
- 自动模式下被批量子进程**不会弹任何 MessageBox**（否则整个批处理会卡在一个看不见的对话框上）。

### 结果与报告

窗口逐行显示每款游戏的结果，结束后在 exe 所在目录写出 `batch-report-yyyyMMdd-HHmmss.txt`（TAB 分隔、UTF-8），内容形如：

```text
failed	exit 1
protected	受保护，已跳过
ok	解锁 7 项（跳过受保护 2 项）
```

底部汇总一句话，例如：`完成：1 款解锁、1 款跳过、1 款失败，共解锁 7 项成就。`

### 命令行参数（可脚本化）

| 参数 | 作用 |
| --- | --- |
| `SAM.Batch.exe --dry-run` | 只扫描并列出可处理的游戏，不启动任何子进程、不写任何数据 |
| `SAM.Batch.exe --auto-start` | 窗口一出现就自动开始（配合无人值守/截图验证） |
| `SAM.Game.exe <appId> --auto-unlock --report <path>` | 单款无人值守解锁，结果写 JSON（批量窗口内部即用这条） |

JSON 契约：`{appId, name, result, unlocked, protectedSkipped, total, message}`，`result` 取 `ok / protected / empty / not-owned / failed`。

> 建议第一次先跑 `--dry-run` 看一眼清单，再正式执行。批量解锁会**真实写入你的 Steam 账号**，提交后不可撤销（除非手动再锁回去）。

---

## 三、8.1 新增：五种工作语言

界面语言可在四个窗口里随时切换，选择写入 `%APPDATA%\SAM-Modern\settings.json`，下次启动沿用；首次运行按系统语言自动猜。

| 代码 | 语言 | 说明 |
| --- | --- | --- |
| `zh-Hans` | 简体中文 | 默认 |
| `en` | English | 回退语言（缺键时自动回落到英文） |
| `fr` | Français | |
| `ru` | Русский | |
| `es` | Español | |

- 语言包是内嵌 JSON（`SAM.UI\Lang\<code>.json`），五份**键集完全一致（各 143 键）**，缺键时按「当前语言 → 英文 → 键名」三级回退，不会出现空白文案。
- 切换即时生效，无需重启：标题、工具栏、列头、标签页、状态栏、对话框、批量窗口全部跟着变。
- 入口：启动器/管理器/选择器右上角的地球图标按钮（显示当前语言本国名），点开是语言列表。

---

## 四、8.0 起就有的“一键”增强

### 1. 批量操作自动跳过受保护成就
`Unlock / Lock / Invert` 以前碰到受保护成就（`Permission & 3 != 0`）会**每个成就弹一次错误框**。现在批量操作直接跳过，不弹任何对话框，处理完成后在状态栏汇总一次，例如 `Unlocked: 12 checked, 3 protected skipped`。手动单独点某一个受保护成就时仍会提示原因。

### 2. `Unlock & Save`：真正的一键
工具栏强调色按钮 **Unlock & Save**（`Ctrl+Shift+U`）：批量解锁（自动跳过受保护）后**立即提交到 Steam**，不需要再点 `Commit Changes`。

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
双击任意一行即可切换该成就的解锁状态（受保护成就双击只在状态栏提示，不弹窗）。

### 5. 待提交状态不再丢失
原版每次切换筛选都会重建列表，**未提交的勾选会被清空**。现在用 `Id → 勾选状态` 记录待提交内容，切换筛选、刷新列表后仍保留，只有成功提交后才清空。

### 6. 状态栏提示受保护数量
读取完成时显示 `Retrieved 12 achievements (3 protected, will be skipped) and 9 statistics.`。

---

## 五、目录结构

```
SAM-Modern/
├─ Directory.Build.props        # 统一目标框架 / x86 / 版本号等
├─ SAM.sln
├─ SAM.API/                     # Steam 原生接口封装（逻辑零改动）
├─ SAM.Game/                    # 成就管理器主程序（含 --auto-unlock / --report）
├─ SAM.Picker/                  # 游戏选择器
├─ SAM.Launcher/                # 统一入口（Steam 状态检测 / AppID 直达 / 全库一键）
├─ SAM.Batch/                   # 新增：全库一键解锁（扫描 → 逐款子进程 → 汇总报告）
├─ SAM.UI/                      # 皮肤库：Theme / 控件 / Glyphs / Lang（Lang 下五份语言包）
├─ site/                        # 官网（GitHub Pages 源目录：index.html + assets）
├─ docs/preview/                # README 用的界面截图
├─ tools/
│  ├─ IconBuilder/              # 由 PNG 生成多尺寸 ICO；verify / extract 可校验 ico 与 exe 图标
│  ├─ WindowShot/               # 启动 exe 并用 PrintWindow 抓真实窗口（含标题栏），用于验证
│  ├─ Preview/                  # 用 mock 数据渲染界面预览图 + icons.png 图标一览（不参与发布）
│  └─ run-tools-test.ps1        # 三个工具的端到端自测
└─ dist/                        # 自包含发布产物（x86，可直接双击运行）
```

## 六、构建与发布

需要 .NET SDK 10（本机验证于 `10.0.400`）。发布产物是 x86 自包含，必须在 x64 SDK 上加 `-r win-x86`。

```powershell
# 编译
dotnet build SAM.sln -c Release

# 发布（x86 自包含，目标机器无需安装 .NET 运行时）
dotnet publish SAM.Launcher\SAM.Launcher.csproj -c Release -r win-x86 --self-contained true -o dist
dotnet publish SAM.Game\SAM.Game.csproj     -c Release -r win-x86 --self-contained true -o dist
dotnet publish SAM.Picker\SAM.Picker.csproj -c Release -r win-x86 --self-contained true -o dist
dotnet publish SAM.Batch\SAM.Batch.csproj   -c Release -r win-x86 --self-contained true -o dist
```

四个 exe **必须放在同一目录**：选择器与批量窗口都用相对路径拉起 `SAM.Game.exe`。日常使用直接双击 `SAM.Launcher.exe`。

### 持续集成（GitHub Actions）

`.github/workflows/build.yml` 在 `windows-latest` 上跑，`push` / `pull_request` / 手动触发都会执行：

1. 编译 `SAM.sln` 与三个 `tools` 项目（Release）；
2. 校验 `SAM.UI\Lang` 五份语言包**键集一致**（缺键直接失败，避免界面出现回落文案）；
3. 四个程序 `--self-contained -r win-x86` 发布到 `dist`，并回读每枚 exe 的 `FileVersion` 是否为 `8.*`；
4. 跑 `tools\run-tools-test.ps1 -SkipWindow`（CI 没有交互桌面，窗口截图用例自动跳过）；
5. 打出 `SAM-Modern-<版本>-win-x86.zip` 与 `-source.zip`，作为 artifact 保留 30 天；
6. 推送 `v*` 标签时自动建 Release 并附这两个 zip；版本号从 `Directory.Build.props` 读，不用改工作流。

首次实跑：提交 `16071dc`，全部 11 个步骤通过，产物 50.3 MB。

## 七、已知说明

- `dist/` 为 x86 自包含产物（约 103 MB，绝大部分是 .NET 运行时）。若目标机器已装 x86 版 .NET 10 桌面运行时，可改为 `--self-contained false` 得到几百 KB 的产物。
- 批量解锁只处理 Steam 本地 `appcache\stats` 里有成就定义的游戏；某些游戏（尤其在线服务型）由服务端校验，本地提交可能被服务器忽略，这与原版 SAM 的行为一致。
- 启动器靠进程名 `steam` 与注册表 `ActiveProcess\ActiveUser` 判断状态，属于只读检测；判断失误也不影响手动启动其他 exe。
- 语言设置文件：`%APPDATA%\SAM-Modern\settings.json`（字段 `language`），删除即恢复自动检测。
- `tools/Preview` 只用 mock 数据渲染界面外观，不连接 Steam。`tools/WindowShot` 启动真实 exe 后用 `PrintWindow` 抓窗口（含标题栏），拿不到内容时自动退回 `BitBlt`。
- `tools/IconBuilder`：

  ```powershell
  # 由方形 PNG 生成多尺寸 ICO：--inset 四周裁掉的比例%，--radius 圆角半径%，--frames 导出各尺寸帧
  dotnet run --project tools\IconBuilder -- build source.png sam.ico --inset 6 --radius 26 --frames preview\icon-sam

  # 校验 ico 是否可解析，并把最大帧导出成 PNG 看效果
  dotnet run --project tools\IconBuilder -- verify sam.ico --png preview\ico-256.png --size 256

  # 校验发布产物真的带上了图标
  dotnet run --project tools\IconBuilder -- extract dist\SAM.Game.exe preview\exe-icon-manager.png
  ```

  退出码固定：`0` 成功 / `1` 参数错误 / `2` 文件缺失 / `3` 产物自检或解析失败 / `4` 运行异常。

### 工具自测

```powershell
.\tools\run-tools-test.ps1               # 逐项 PASS/FAIL，全通过退出码 0
.\tools\run-tools-test.ps1 -SkipWindow   # 无人值守/没有桌面时跳过截图用例
```

覆盖：`IconBuilder` 的 help / build（7 帧 + 帧导出）/ verify / extract / 坏文件 / 缺源图，`Preview` 的全量出图 / `--only icons` / 非法参数，`WindowShot` 的真实窗口抓取（含标题版本号校验）/ 缺 exe，以及“截图后不留残留进程”。

## 八、许可

原项目作者 Rick (gibbed)，基于 **zlib** 许可发布；本翻新版沿用同一许可。原始项目地址：<https://github.com/gibbed/SteamAchievementManager>。
