# Steam Achievement Manager · 现代翻新版

Steam Achievement Manager（下称 SAM）是用于管理 Steam 成就与统计数据的轻量工具。**本项目是 [gibbed/SteamAchievementManager](https://github.com/gibbed/SteamAchievementManager) 的翻新版本**：运行框架升级到现代 .NET，三个窗口（启动器 / 游戏选择器 / 成就管理器）全部重做为 Steam 风格深色主题，**业务代码与原版保持一致**，并在此基础上追加了让“一键解锁”更顺手的批量操作。

> 使用前提不变：需要已安装并登录的 Steam 客户端，且 Steam 必须处于运行状态。

## 下载

- 直接用：[SAM-Modern-8.0.0-win-x86.zip](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest) —— 解压即用，双击 `SAM.Launcher.exe`（x86 自包含，目标机无需安装 .NET）
- 源码：[SAM-Modern-8.0.0-source.zip](https://github.com/wj5666619/steam-achievement-manager-modern/releases/latest)

## 界面预览

启动器 · 一个入口，先看 Steam 状态再进游戏库：

![启动器](docs/preview/launcher.png)

游戏选择器 · 磁贴列表 + 过滤：

![选择器](docs/preview/picker.png)

成就管理器 · 深色表格 + 批量操作（受保护成就自动跳过）：

![成就页](docs/preview/manager-achievements.png)

统计数据页：

![统计页](docs/preview/manager-statistics.png)

全部界面图标（12 枚矢量图标 × 6 档尺寸）：

![图标集](docs/preview/icons.png)

---

## 一、这次翻新做了什么

### 1. 工程现代化：.NET Framework 4.8 → .NET 10

| 项目 | 原版 | 现在 |
| --- | --- | --- |
| 目标框架 | `net48` | `net10.0-windows` |
| 平台 | x86 | x86（`PlatformTarget=x86`，`RuntimeIdentifier=win-x86`） |
| 语言版本 | 9.0 | latest |
| 版本号 | 7.0.x | 8.0.0 |
| 输出 | 各项目独立 `bin` | 两个 exe 与依赖统一输出到 `bin\$(Configuration)\` |
| app.config / 包依赖 | 有 / 无 | 移除（.NET Core 下无用），仍保持**零 NuGet 依赖** |

`PlatformTarget` 必须保持 **x86**：`SAM.API` 通过 P/Invoke 直接加载 Steam 安装目录下的 32 位 `steamclient.dll`，改成 AnyCPU/x64 会直接失效。

### 2. 界面翻新：深色主题 + 自绘控件

新增独立皮肤工程 **`SAM.UI`**（纯 UI，不含任何业务逻辑，可被任意项目复用）：

- `Theme.cs` — Steam 风格深色配色、字体缓存、圆角绘制工具、深色标题栏（`DwmSetWindowAttribute`）、深色滚动条（`SetWindowTheme`）。
- `DarkToolStripRenderer.cs` — 工具栏/状态栏/菜单的深色渲染器：胶囊按钮、Chip 选中态、强调色实心按钮、细分隔线、深色右键菜单。
- `ToolStripItems.cs` — `AccentToolStripButton`、`ChipToolStripButton`、`ThemedToolStrip`、`ThemedStatusStrip`。
- `ThemedTabControl.cs` — 胶囊式标签页 + 选中下划线 + hover 反馈。
- `AchievementListView.cs` — 成就列表自绘：圆角勾选框、52px 圆角成就图标、未解锁暗罩、斑马纹、悬停/选中高亮、受保护成就左侧红色标记、解锁时间绿色右对齐、自绘列头。
- `ThemedDataGridView.cs` — 深色统计表格，最后一列自动撑满。
- `ThemedCheckBox.cs` — 深色复选框。
- `Glyphs.cs` — 用矢量字体图标替换原 Fugue PNG 图标（字体缺失时自动回退）。

两个窗口（`Manager` 成就管理器、`GamePicker` 游戏选择器）的 `*.Designer.cs` 全部重写，尺寸、间距、层级重新设计，并统一使用 `sam.ico` 新图标。

### 3. 功能与代码一致性（重要）

翻新的原则是：**默认只改“长什么样”，不改“做什么”**。为此：

- `GamePicker.cs`、两个 `Program.cs`、`SAM.API/**` 等 **58 个 `.cs` 文件与原版逐字节一致**（SHA-256 校验相同）。
- 外观层面改动的：`Manager.Designer.cs`、`GamePicker.Designer.cs`、`MyListView.cs`；并删除了多余的 `DoubleBufferedListView.cs`。
- 功能层面**有意**改动的只有 `Manager.cs` 一个文件（第三章列出的新功能），其余业务逻辑保持原样。
- 为保证逻辑代码零改动即可编译，设计器里的**字段名、控件类型语义、事件处理器名、控件层级全部沿用原版**，例如 `_MatchingStringTextBox.Text`、`_DisplayLockedOnlyButton.Checked`、`_MainTabControl.SelectedTab`、`(sender as ToolStripButton).Checked` 等调用点均无需修改。
- 原版中一处“看着像写反了”的事件绑定（`_DisplayLockedOnlyButton.Click → OnDisplayCheckedOnly`）也**原样保留**，行为与官方版本一致。

所以：成就读取/写入、统计值修改、受保护成就判定（`Permission & 3`）、图标异步下载、`appcache` 的 KeyValue 解析、`games.xml` 拉取、`Process.Start("SAM.Game.exe", appId)` 拉起主程序等逻辑，全部与原版相同。

### 4. 图标全部重绘（应用图标 + 界面图标）

原版用的是作者自制的两张小 ico（`Blank.ico` 318 字节、`SAM.ico` 10 KB）和一套系统图标字体字符，这次全部换掉：

- **应用图标两枚**，深色圆角底板 + 青蓝主色，与界面配色同源：
  - `SAM.UI/Assets/sam.ico` —— 奖杯 + 对勾（管理器，表示“成就已达成”）；
  - `SAM.UI/Assets/picker.ico` —— 2×2 游戏库网格，右下角一块实心青（选择器）。
  - 两者均为 16/24/32/48/64/128/256 七档尺寸的 ICO，每档独立缩放渲染（不是从 256 硬缩下来），小尺寸额外内缩一点保证辨识度；128/256 帧用 PNG 压缩存储，单个 ico 从 370 KB 降到 90~140 KB。这些 ICO 同时用于 exe 文件图标（`ApplicationIcon`）和窗口标题栏图标。
- **界面图标 12 枚**，重写为 `SAM.UI/Glyphs.cs` 的矢量绘制（24×24 网格、2.15 单位圆头描边），在任意 DPI、任意尺寸下按目标尺寸实时绘制，不再依赖系统图标字体，也不再是位图拉伸：`Refresh`、`Reset`（垃圾桶）、`Save`（软盘）、`Download`、`Lock`、`Unlock`、`Invert`、`Search`、`Filter`（漏斗）、`Add`、`Check`、`Flash`。
- **清理**：删掉了失去引用的 `SAM.API/Pink.ico`、`SAM.Game/Blank.ico`、`SAM.Picker/SAM.ico`，以及四个 `.resx` 里内嵌的旧 `Icon1` / `$this.Icon` 二进制（窗口图标已由 `Theme.AppIcon` / `Theme.PickerIcon` 统一提供）。

图标一览可以随时重新生成：`dotnet run --project tools\Preview -- <输出目录>` 会写出 `icons.png`（12 枚 × 6 档尺寸）和三张界面预览。

### 5. 版本与上游同步

当前版本 **8.0.0**（`FileVersion=8.0.0.0`）。窗口标题里的版本号不再硬编码，改为运行时读 `Application.ProductVersion` 的「主.次」（`Theme.TitleVersion`），以后改 `Directory.Build.props` 一处即可全局生效。

与上游的对齐情况（2026-12-17 核对）：

- 上游 `master` 最新提交 `de8b710`（*Fix missing integer stats.*，2026-03-19），最新 release `7.0.41`（同日）；仓库只有 `master` 一个分支。上游自 2026-03 后没有新提交，翻新基线已是最新代码。
- 逐文件 SHA-256 核对：上游 100 个文件中 **80 个逐字节一致**；63 个 `.cs` 中 **58 个一致**；有意改动的 15 个（设计器、`Manager.cs`、`MyListView.cs`、`README.md`、`SAM.sln`、四个 `.resx`、各 `.csproj`、两个 `app.manifest`），删除的 5 个（`Pink.ico`、`Blank.ico`、`SAM.ico`、`app.config`、`DoubleBufferedListView.cs`）。
- 升级到更新上游时（本机无 git，用压缩包比对即可）：

  ```powershell
  Invoke-WebRequest https://codeload.github.com/gibbed/SteamAchievementManager/zip/refs/heads/master -OutFile master.zip
  Expand-Archive master.zip -DestinationPath upstream -Force
  # 再按上一节的哈希清单逐个比对，只把上游真实改动搬到本工程
  ```

### 6. 启动器 SAM.Launcher（新增的第三个程序）

原版只有两个窗口，用户得先想清楚"我要选游戏还是管成就"。现在多了一个 648×404 的统一入口，三个 exe 的关系是：

`SAM.Launcher.exe`（入口）→ `SAM.Picker.exe`（选游戏）→ `SAM.Game.exe <appId>`（管成就）

- **Steam 状态实时检测**：进程（`steam`）+ 注册表 `HKCU\Software\Valve\Steam\ActiveProcess\ActiveUser` 双判据，区分「没装 Steam / 未运行 / 运行但未登录 / 已登录」四种状态，绿黄红三色圆点 + 一句话提示，每 5 秒自动刷新，也可以手动点「重新检测」。
- **一键进入**：主按钮直接拉起选择器；未检测到 Steam 时先问一句"仍然要启动吗"，不打断老手也不坑新手。
- **AppID 直达**：已知 AppID（如 440）时填数字直接进管理器，适合脚本式反复调同一款游戏。
- **打完自动回位**：启动器隐藏后监听子进程退出，选择器或管理器关掉就自动回到启动器，方便连续处理多个游戏。
- 单实例运行（重复双击只会弹出提示），专属图标 `SAM.UI/Assets/launcher.ico`（环 + 播放三角），窗口图标与 exe 图标同源。

新增的 `SAM.UI/RoundedButton.cs` 是这次为此做的可复用圆角按钮（强调色实心 / 描边 / 悬停 / 按下 / 焦点态），启动器与后续窗口都能直接用。

---

## 二、目录结构

```
SAM-Modern/
├─ Directory.Build.props        # 统一目标框架 / x86 / 版本号等
├─ SAM.sln
├─ SAM.API/                     # Steam 原生接口封装（逻辑零改动）
├─ SAM.Game/                    # 成就管理器主程序（Manager.cs 逻辑零改动，仅 Designer 重写）
├─ SAM.Picker/                  # 游戏选择器（GamePicker.cs 逻辑零改动，仅 Designer / MyListView 外观重写）
├─ SAM.Launcher/                # 新增：统一入口（Steam 状态检测 / AppID 直达 / 子进程回位）
├─ SAM.UI/                      # 新增：深色主题皮肤库（Assets 下三枚 ico、Glyphs.cs 矢量图标、RoundedButton.cs）
├─ docs/preview/                # README 用的界面截图
├─ tools/
│  ├─ IconBuilder/              # 由 PNG 生成多尺寸 ICO；verify / extract 可校验 ico 与 exe 图标
│  ├─ WindowShot/               # 启动 exe 并用 PrintWindow 抓真实窗口（含标题栏），用于验证
│  ├─ Preview/                  # 用 mock 数据渲染界面预览图 + icons.png 图标一览（不参与发布）
│  └─ run-tools-test.ps1        # 三个工具的端到端自测（12 项，PASS/FAIL 汇总）
└─ dist/                        # 自包含发布产物（x86，可直接双击运行）
```

## 三、本次迭代新增功能（对“一键解锁”更顺手）

### 1. 批量操作自动跳过受保护成就
`Unlock / Lock / Invert` 以前碰到 Steam 标记为受保护的成就（`Permission & 3 != 0`）会**每个成就弹一次错误框**，一个游戏有十几个受保护成就就要连点十几次，还容易漏掉真正要改的那些。

现在的行为：
- 批量操作时**直接跳过**受保护的成就，保持它们原有状态不动；
- 不会弹任何对话框；
- 处理完成后在状态栏汇总一次，例如 `Unlocked: 12 checked, 3 protected skipped`。

手动单独点某一个受保护成就时仍会提示原因（这是官方原有行为），只是不再打断批量流程。

### 2. `Unlock & Save`：真正的一键
工具栏新增强调色按钮 **Unlock & Save**（`Ctrl+Shift+U`）：先批量解锁（自动跳过受保护），**紧接着立即提交到 Steam**，不需要再点一次 `Commit Changes`，也不会出现“改完忘了保存”的情况。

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
不用再精准点中那个小方框，双击任意一行即可切换该成就的解锁状态（受保护成就双击只在状态栏提示，不会弹窗）。

### 5. 待提交状态不再丢失（顺带修的坑）
原版每次切换筛选（locked / unlocked / 搜索）都会重建列表，**未提交的勾选改动会被清空**，很容易白干一场。现在用 `Id → 勾选状态` 记录待提交内容，切换筛选、刷新列表后仍然保留，只有成功提交后才清空。

### 6. 状态栏提示受保护数量
读取完成时显示 `Retrieved 12 achievements (3 protected, will be skipped) and 9 statistics.`，动手前就知道有多少是不能改的。

**改动边界**：以上功能全部集中在 `SAM.Game/Manager.cs` 与其设计器里，`SAM.API`、`GamePicker`、成就/统计的读写实现均未改动，原有功能与行为不受影响。

---

## 四、构建与发布

需要 .NET SDK 10（本机验证于 `10.0.400`）。

```powershell
# 编译
dotnet build SAM.sln -c Release

# 发布（x86 自包含，目标机器无需安装 .NET 运行时）
dotnet publish SAM.Launcher\SAM.Launcher.csproj -c Release -r win-x86 --self-contained true -o dist
dotnet publish SAM.Game\SAM.Game.csproj   -c Release -r win-x86 --self-contained true -o dist
dotnet publish SAM.Picker\SAM.Picker.csproj -c Release -r win-x86 --self-contained true -o dist
```

注意三个 exe **必须放在同一目录**：选择器用 `Process.Start("SAM.Game.exe", appId)` 拉起主程序，启动器也按自身所在目录找另外两个 exe。日常使用直接双击 `SAM.Launcher.exe`。

## 五、已知说明

- `dist/` 为 x86 自包含产物（约 100 MB，其中绝大部分是 .NET 运行时）。若目标机器已装 x86 版 .NET 10 桌面运行时，可改为 `--self-contained false` 得到几百 KB 的产物。
- 启动器靠进程名 `steam` 与注册表 `ActiveProcess\ActiveUser` 判断状态，属于只读检测；即使判断失误也不影响手动启动另外两个 exe。
- `tools/Preview` 只用 mock 数据渲染界面外观，不连接 Steam，产出预览图用于检查配色与排版。`tools/WindowShot` 则是启动真实 exe 后用 `PrintWindow` 抓窗口（含标题栏，可用来确认标题版本号与窗口图标），`PrintWindow` 拿不到内容时会自动退回 `BitBlt`。
- `tools/IconBuilder` 是唯一还在用的图标工具（早期 `tools/make-icon.ps1` 依赖 `System.Drawing.Common`，PowerShell 7 下已不可用）：

  ```powershell
  # 由方形 PNG 生成多尺寸 ICO：--inset 四周裁掉的比例%，--radius 圆角半径%，--frames 导出各尺寸帧
  dotnet run --project tools\IconBuilder -- build source.png sam.ico --inset 6 --radius 26 --frames preview\icon-sam

  # 校验 ico 是否可解析，并把最大帧导出成 PNG 看效果
  dotnet run --project tools\IconBuilder -- verify sam.ico --png preview\ico-256.png --size 256

  # 校验发布产物真的带上了图标
  dotnet run --project tools\IconBuilder -- extract dist\SAM.Game.exe preview\exe-icon-manager.png
  ```

  退出码固定：`0` 成功 / `1` 参数错误 / `2` 文件缺失 / `3` 产物自检或解析失败 / `4` 运行异常，方便脚本判断。

### 工具自测

三个工具都带端到端自测，改完工具直接跑一遍即可确认没坏：

```powershell
.\tools\run-tools-test.ps1          # 12 项用例，逐项 PASS/FAIL，全通过退出码 0
.\tools\run-tools-test.ps1 -SkipWindow   # 无人值守/没有桌面时跳过截图用例
```

覆盖：`IconBuilder` 的 help / build（7 帧 + 帧导出）/ verify / extract / 坏文件 / 缺源图，`Preview` 的全量出图 / `--only icons` / 非法参数，`WindowShot` 的真实窗口抓取（含标题版本号校验）/ 缺 exe，以及"截图后不留残留进程"。

## 六、许可

原项目作者 Rick (gibbed)，基于 **zlib** 许可发布；本翻新版沿用同一许可。原始项目地址：<https://github.com/gibbed/SteamAchievementManager>。
