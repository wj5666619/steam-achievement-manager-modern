# UI 竞品调研与优化路线图

> 2026-12-31 基于全球 / GitHub 同类项目调研，对照本项目 SAM-Modern 现状整理。
> 原则：只打磨现有深色主题（本轮不做浅色）；允许结构重构；功能补充分批排期。

## 一、调研到的同类项目

| 项目 | 技术栈 | 定位 |
|---|---|---|
| [PaulCombal/SamRewritten](https://github.com/PaulCombal/SamRewritten) | Rust / GTK4 | 跨平台成就管理器，功能最全的对标对象 |
| [steamforge-app/steamforge](https://github.com/steamforge-app/steamforge) | Go / Wails / Svelte | 现代化 Web 套壳，网格/列表 + 稀有度分级 |
| [asdfghj1237890/...-Enhanced](https://github.com/asdfghj1237890/SteamAchievementManager-Enhanced) | Web 重写 | 单窗口整合库/成就/统计，完成度横幅 |
| [volk-xp/steam-achievement-manager-gui](https://github.com/volk-xp/steam-achievement-manager-gui) | Rust / Win32 | 左右布局，改动行标注、保存后回读 |
| [Engazan/steam-achievement-unlocker](https://github.com/Engazan/steam-achievement-unlocker) | C# / .NET | 与本项目技术栈最接近，列排序、窗口位置记忆、Ctrl+S |
| [Hegxib/SAM-enhanced](https://github.com/Hegxib/SteamAchievementManager-enhanced) | .NET WinForms | 批量、定时、EA 同步 |
| [gibbed/SteamAchievementManager](https://github.com/gibbed/SteamAchievementManager) | WinForms | 原版，界面老旧、筛选弱 |

## 二、可借鉴的优点（按落点归类）

### 2.1 库视图（Picker）
- 左栏/常驻筛选：完成度筛选（无成就 / 0% / 100% / 未启动 / 仅挂起 / 隐藏 / 杂物）复选框常驻可见，而不是全收进下拉。
- 卡片直接标注完成度：封面右上角 `12% · 3/25`，卡内可放「管理 / 挂起」操作按钮。
- 网格 / 列表双视图；排序（名称 / 最近游玩 / 完成度 / AppID）。
- 搜索框带快捷键提示（Ctrl+K），支持按 AppID 或名称。
- 稀有度/完成度用分级配色，一眼区分完美与未完成。

### 2.2 成就视图（Manager）
- 左侧游戏信息卡：封面、名称、开发者、成就 n/m、统计数、最近时长、类型。
- 成就行：图标 + 名称 + 描述，右侧开关状态；解锁/未解锁用明确色块区分。
- 保存后回读 Steam 状态，被拒绝的条目单独标注，不假装成功。
- 列可点击排序；全局解锁率分级配色；记住窗口位置；Ctrl+S 保存。

### 2.3 全局 / 统计
- 库总量统计：游戏数、已解锁成就、平均完成度、完美游戏数、总时长。
- 解锁活动日历热力图；完成度随时间曲线；异常爆发提醒。
- 本地变更历史 + 一键撤销（本项目已有快照撤销 / 历史曲线，需补可视化呈现）。
- JSON 导入导出成就/统计；定时/渐进解锁；导入他人解锁时序复刻。

### 2.4 同类项目常见缺点（本项目要避开）
- 工具栏层级深、按钮拥挤；状态反馈弱（点了不知道是否生效）。
- 配色杂乱、对比度差；无搜索/筛选。
- Web 套壳依赖浏览器引擎、启动慢；本项目保持原生 WinForms。

## 三、本项目现状盘点（已有能力）

- **Picker**：封面磁贴网格、名称搜索、类型/进度/归属筛选、5 种排序、封面懒加载、本地缓存、共享标注、时长/最近游玩、状态栏计数、手动添加（支持链接提取）。
- **Manager**：成就/统计双页、锁定/反选/解锁/一键解锁并保存、锁定/解锁筛选、文本搜索、全局稀有度配色、受保护标注、快照撤销、完成度历史数据。
- **Launcher**：状态检测、选游戏、全库批量、挂时长、AppID 直达、公告、更新检查。
- **Batch**：全库批量解锁、进度条、只扫有成就、跳过无数据、停止/重试失败/报告/撤销。
- **Idle**：挂时长、自定义添加、清单排队、成绩单。
- **工具**：备份中心、撤销、全库搜索、历史、对账、诊断、账号、定时计划、推送设置、API Key。
- **基础**：五语言、深色自绘控件体系、暗色标题栏、深色滚动条、全局热键。

## 四、分阶段优化清单

### P0 — 设计令牌统一与低风险观感打磨（本轮优先）
- [x] Theme 抽取间距 / 圆角 / 标准尺寸令牌，替换散落 Magic Number。
- [x] Launcher 的 AppID 输入复用 `SteamAppId`（粘贴链接提取数字），放开长度与字符限制，提示文案更新。
- [x] Picker 磁贴标题行带完成度后缀（`名称 · 12% (3/25)`）。
- [x] Manager 状态栏左侧补完成度概览（已解锁 n/m、百分比）。
- [x] 统一工具条/卡片留白、按钮主次样式、输入框配色。
- [ ] 各工具窗口走同一套 ToolKit 令牌（P3 复核）。

### P1 — 主窗口结构重构（对标参考项目）
- [x] Picker：最常用进度筛选（全部 / 待解锁 / 已全解锁）做成常驻 Chip 摆工具条，与下拉菜单双向同步；其余筛选项仍在下拉。
- [ ] Picker：封面右上角完成度角标（标题后缀已展示完成度，角标为重复信息，暂缓）。
- [x] Manager：顶部游戏概览横幅（名称 + 完成度进度条 + 成就 n/m + 统计数）；进度口径按全量成就统计，不受筛选影响。
- [x] Manager：成就行状态色块、稀有度分级配色核对；列排序交互确认（Ctrl+S / Ctrl+F 快捷键已有）。
- [x] 记住主窗口 / 管理器窗口位置（`WindowBounds` 持久化，恢复时校验仍在可见屏幕内；无人值守批量模式不参与）。

### P2 — 功能补全（逐项排期，不阻塞 UI）
- [x] 库总量统计页（游戏数 / 有成就 / 已解锁成就 / 平均完成度 / 完美数 / 共享数 / 总时长 + 逐款明细表 + CSV/Markdown 导出）。
- [x] 解锁活动热力图（并入统计页，按历史相邻点增量着色）；完成度曲线沿用既有 HistoryForm。
- [x] JSON 导入导出成就/统计（Manager 工具条；导入只应用解锁与否，不回放历史时间戳）。渐进/定时解锁由既有 Batch / Idle / ScheduleForm 覆盖。
- [x] 保存后回读 Steam：期望解锁但回读仍未解锁的条目计数并在提示中单独标出（`AchievementInfo.RejectedAfterStore` 备查）。
- [ ] 导入他人解锁时序复刻：Steam 不支持逐条写入历史解锁时间戳，受平台接口限制不做。

### P3 — 其余窗体跟进
- [x] Batch / Idle / Launcher / 设置 / 备份 / 对账 / 诊断等窗体按统一令牌复核：背景/文字走 Theme 令牌，表格走 ThemedDataGridView，按钮走 RoundedButton；无散落硬编码配色。
- [x] 全部语言包补齐新增文案（五语言同步、JSON 校验合法）。

## 六、本轮落地记录（2026-12-31）

- 新增 `SAM.UI/SteamAppId.cs`：纯数字 / 商店 / 社区 / `steam://` 协议链接统一解析；Picker 添加框、Launcher 直达框、Idle 自定义添加三处共用同一口径。
- `Theme.cs`：补间距（PadSm/Md/Lg、Gap）、圆角（RadiusSm/Md/Lg）、标准高度（BarHeight、ButtonHeight）令牌。
- `GamePicker.RowText`：已知进度的磁贴标题挂完成度后缀。
- `Manager`：顶部概览横幅（游戏名 + 成就 n/m · 百分比 · 统计数 + 右侧完成度进度条）；进度按全量成就统计，筛选/搜索不影响横幅口径；统计页同样展示。
- `GamePicker`：全部 / 待解锁 / 已全解锁三个常驻筛选 Chip 摆在工具条，与下拉菜单单选双向同步；语言切换刷新 Chip 文案。
- `WindowBounds`：Picker / Manager 窗口位置与尺寸持久化到 settings.json，恢复时校验仍落在可见屏幕内；批量无人值守模式不参与。
- 语言包：补 `manager.overviewSub`；Launcher 占位与报错改为支持链接；五语言同步。
- 预览工具同步更新；`dotnet build` 0 警告 0 错误，`dotnet test` 125 通过（含边界解析 8 个用例）。

## 七、第二轮落地记录（2026-12-31，P2/P3）

- `SAM.UI/LibraryStats.cs`：库总量纯聚合（游戏数 / 有成就 / 已解锁与总数 / 平均完成度 / 完美 / 共享 / 总时长 + 逐款明细，按完成度降序）；`SAM.Tests/LibraryStatsTests` 4 个用例钉住口径。
- `SAM.UI/StatsOverviewForm.cs`：库统计页——六张指标卡、近一年活动热力图、明细表（进度/完成度/状态/时长/最近游玩）、CSV 与 Markdown 导出；聚合与界面可分离，预览可注入样例数据。
- `SAM.UI/TransferFormat.cs`：成就/统计 JSON 传输模型与纯解析（坏 JSON / 空 Id 剔除 / 往返）；`SAM.Tests/TransferFormatTests` 3 个用例。
- `Manager`：工具条新增导出 / 导入 JSON；导入只对非受保护成就应用解锁勾选，不直接提交；提交后回读 Steam，被静默拒绝的条目计数并在弹窗提示单独标出。
- `ToolMenu` 新增「库统计」入口；五语言补齐统计页、导入导出、回读提示文案。
- 复核 Batch / Idle / Launcher 等主窗体：均已走 Theme 令牌与主题控件，未发现需重构的散落配色。
- 验证：`dotnet build` 0 警告 0 错误，`dotnet test` 134 通过。

## 八、第三轮落地记录（2026-12-31，对标 Mil1n/SAM、ZavalaSebas、AchievoLab 等）

- **库视图收藏星标**：`AppSettings` 持久化 `favoriteAppIds`（增删/去重/返回变更标志）；Picker 磁贴右键菜单「收藏 / 取消收藏」切换并回写，工具条常驻「只看收藏」Chip；所有排序下收藏置顶，收藏内再按当前排序键；磁贴标题前挂 `★`。五语言补齐。
- **成就视图隐藏成就筛选**：成就定义 `IsHidden` 透传到成就行；Manager 工具条新增「隐藏」Chip，与「未解锁 / 已解锁」互斥，三选一。
- **待提交变更行标注**：本地草稿与 Steam 当前态不一致的行，标题前挂 `▲`（待提交解锁）/ `▽`（待提交锁定）；`#` 开头的 Id 行判断改用原始名称，前缀不干扰搜索与导出。
- **搜索快捷键**：Picker 补 Ctrl+F 聚焦搜索框并全选（Manager / Batch 已有），搜索框 tooltip 标注快捷键；五语言补齐。
- 纯逻辑单测 `FavoriteSettingsTests`：收藏往返、去重、多 AppID 隔离。
- 预览 mock 同步收藏 Chip / 隐藏 Chip；验证：`dotnet build` 0 警告 0 错误，`dotnet test` 135 通过。

## 九、第四轮落地记录（2026-12-31，对标 volk-xp、Mil1n、steamforge）

- **待提交草稿筛选**：Manager 工具条新增「待提交」Chip，只显示草稿与 Steam 当前态不一致的行；与「未解锁 / 已解锁 / 隐藏」四选一互斥（对标 Mil1n "Select Edited"）。
- **搜索扩展到 ID 匹配**：Manager 搜索额外匹配成就内部 API 名；Picker 搜索额外匹配 AppID；去掉过时的「至少 3 字符」提示，tooltip 同步为名称 / 说明 / ID 口径。
- 预览 mock 同步「待提交」Chip；验证：`dotnet build` 0 警告 0 错误，`dotnet test` 135 通过。

- **下一轮候选**：Picker 网格 / 列表双视图切换；拟人排队间隔属 Idle/Batch 范畴，本轮不扩。

## 十、第五轮落地记录（2026-12-31，对标 volk-xp 改动计数、Mil1n 快捷键、Colony 标签切换）

- **待提交数量上横幅**：Manager 概览副标题在完成度/统计数之后，本地草稿与 Steam 当前态不一致的条目数 >0 时追加「· N 项待提交」（`manager.overviewPending`，五语言）。计数在加载全量时累计、单行勾选增量更新、批量勾选末尾全量重算、提交成功后归零；口径不受筛选/搜索影响。
- **Esc 清空搜索**：Manager 与 Picker 搜索框非空时按 Esc 清空并刷新列表；空搜索框放行，不干扰统计页单元格原生 Esc 取消编辑。
- **标签页快捷键**：Manager `Ctrl+1` 切成就页、`Ctrl+2` 切统计页（与既有 Ctrl+F 聚焦搜索一致）。
- 预览 mock 横幅补 pending 片段；验证：`dotnet build` 0 警告 0 错误，`dotnet test` 135 通过，五语言键集一致。

## 十一、第六轮落地记录（2027-01-01，统计值范围 / 增量规则校验）

- **统计范围校验**：Int/Float 统计 Info 携带 schema 解析出的 min/max；编辑写入越界（低于 min / 高于 max）时在编辑层拦下，行内错误提示「数值超出允许范围」，不进入待提交集合。schema 缺省 min=MinValue / max=MaxValue，缺省即不限。
- **增量型统计只能增**：`increment-only` 统计被要求调小（新值 < 当前值）时拒绝并提示；上调放行。
- 新增 `StatRejectedException`（带 `OutOfRange` / `DecreaseNotAllowed` 原因）；`OnStatDataError` 按原因映射对应文案，与既有受保护项（`StatIsProtectedException`）、非数字解析失败三条分支并列。
- 纯逻辑单测：Int/Float 范围内接受、越界拒绝、增量下调拒绝、受保护拒绝、非数字非法；SAM.Game 对 SAM.Tests 开放 internal。
- 验证：`dotnet build` 0 警告 0 错误，`dotnet test` 144 通过，五语言键集一致。

## 十二、第七轮落地记录（2027-01-01，Picker 卡片 / 列表双视图）

- **双视图切换**：Picker 工具条新增「卡片 / 列表」互斥 Chip；卡片沿用 Tile 磁贴（横胶囊封面 + 标题进度），列表切 Details 纯文字表格。视图偏好持久化到 `AppSettings.PickerCardsView`（默认卡片），切换即回写保存，下次启动恢复。
- **列表四列**：游戏 / 进度 / 时长 / 最近游玩；进度列口径与选中信息条一致（`已解锁/总数（百分比）`，未知则标进度未知），时长按小时，最近游玩取本地日期；末列拉满视口右缘，Resize 时重算，避免右侧露出空白。
- **深色列头自绘**：列表列头自绘深底（Surface）+ 弱化文字（TextMuted）+ 底部细分隔线，规避系统默认列头在深色主题下的白底；列表模式摘掉横胶囊 SmallImageList、开 FullRowSelect 压成紧凑行高，切回卡片再挂回。
- 语言切换同步刷新两个 Chip 文案与四列列头标题；五语言补齐 `picker.viewCards / viewList / colGame / colProgress / colPlaytime / colRecent`。
- 预览 mock 同步卡片 / 列表两态，产出 `picker.png`、`picker-list.png` 核对；验证：`dotnet build` 0 警告 0 错误，`dotnet test` 144 通过，五语言 556 键一致。

## 十三、第八轮落地记录（2027-01-01，成就列点击通用排序）

- **名称 / 解锁时间 / 稀有度三列可排序**：原先仅稀有度列可点切换，名称列点击只是取消稀有度排序、解锁时间列无反应。现三列点表头即在升 / 降序间来回切换，同一列再点翻转方向，点不同列切到该列并回到升序；说明列不参与排序。
- **通用比较器**：名称按忽略大小写文化序；解锁时间未解锁（无时间戳）排最后；缺稀有度的排最后。重填列表 / 联网回填稀有度后保留当前排序与方向。
- 预览 mock 未涉及列头点击交互；验证：`dotnet build` 0 警告 0 错误，`dotnet test` 144 通过，五语言 556 键一致。

## 十四、第九轮清查记录（2027-01-01，全量扫描 + 观感/健壮性打磨，未发版）

基线：`dotnet build` 0 警告 0 错误，`dotnet test` 144 全绿；五语言 556 键一致；代码引用的 491 个语言键全部存在，无缺失。

**落地项**
- **深色下拉框统一**：新增 `SAM.UI/ThemedComboBox.cs`（OwnerDrawFixed，条目深底浅字、选中行 RowSelected 底色），替换 Batch 预设、Diff 左右两份快照、Settings 通道共 4 处原生 ComboBox；消除原生下拉在深色下的配色不一致。
- **按钮禁用态压暗**：`RoundedButton` 禁用时 fill/border 按主题压到低饱和灰（原先只有文字变 TextMuted，背景仍像可点），普通与强调色按钮一并覆盖。
- **统计页热力图裁切修复**：热力图面板高度 92→124（7 行格子需约 121px，原先末两行被裁）；明细表、状态栏、按钮随 y 坐标顺延，窗体 820×600 内不重叠。
- **遮罩色走令牌**：成就列表未解锁图标遮罩由硬编码 `Argb(80,5,9,13)` 改为 `Argb(80, Theme.ListBackground)`，跟随主题派生。
- **设置页占位提示**：挂时长目标小时框补 `PlaceholderText = "0"`，与其余输入框一致。
- **复选框统一主题**：`ThemedCheckBox` 背景改为透明回退父容器（不再压一块 Surface 色），支持文字右对齐与换行；Batch 5 处、Idle 2 处、Search 1 处、Settings 热键 + 通知 3 处共 11 个原生 CheckBox 全部换成 `ThemedCheckBox`（连同既有管理器统计免责框），深色下勾选框/文字配色一致。`DataGridViewCheckBoxColumn` 表格列与成就列表自绘勾选框不在此列，保持原样。

**已核查、暂不动的项**
- 受保护成就行靠 `BackColor == Color.Black` 隐式标记（Manager.cs 构造 + AchievementListView 判读），属脆弱耦合；改造需在 UI 层用独立 bool 标记、绕开 SAM.Game 类型反向依赖，风险中等，列入后续候选，本轮不动。
- 复选框已全部主题化：Batch 5 处、Idle 2 处、Search 1 处、Settings 热键 + 通知 3 处均为 `ThemedCheckBox`（连同既有管理器统计免责框）；表格 `DataGridViewCheckBoxColumn` 列与成就列表自绘勾选框保持原样。
- 筛选无结果时列表区暂无「无匹配」占位文案（状态条已有 0/N 计数）；项目既定模式是用底部状态条传达空状态，表格内不另画占位，属可选 UA 增强，后续可叠加。

## 十五、第十轮全量清查记录（2027-01-01，逐窗体观感复核，未发版）

基线：`dotnet build` 0 警告 0 错误，`dotnet test` 144 全绿；五语言键一致；全局扫描无残留原生 ComboBox / CheckBox / ListBox / RadioButton 实例化。

**本轮逐窗体复核、确认干净的部分**
- **Launcher 门面**：状态卡 / 状态圆点自绘全部走 Theme 令牌；AppID 输入框用 Frame + 自定义占位 Label（深色可见）；按钮纵向排布 166→418，窗体 440 内不重叠、不裁切。
- **History 曲线**：网格 / 折线 / 填充 / 坐标轴文字均走令牌；图表 38–274、明细表 284–436、状态条与按钮顺延，520 高内不重叠；单点只画圆点不连线。
- **Schedule 定时**：两行任务（每日 / 每周）标签、时间框、启用 / 停用按钮与状态条纵向排布 58–336，380 高内不重叠；文案全走语言包。
- **SteamKey 小窗**：标题 / 提示 / 输入框 Frame / 链接 / 三按钮 16–248，268 高内不重叠；链接色跟随 Accent。
- **Diagnostics**：多行只读输出框等宽字体、ListBackground 底；收集 / 复制 / 保存 / 关闭按钮 496–534，560 高内不重叠。
- **Backup / Undo / Reconcile / Accounts**：表格与按钮均经 ToolKit 工厂，无原生控件；空状态由底部状态条文案承担（与项目既定模式一致）。
- **Search / Settings / Idle / Diff**：前两轮已统一下拉框、复选框；本轮复核纵向布局无重叠裁切，输入框配色走 Field / ListBackground 令牌。
- **Theme / 工厂 / 表格基类**：配色、字号（Base 9 / Strong 9 / Small 8.25 / Title 11）、圆角、间距令牌统一；`ThemedDataGridView` 无边框、末列拉满；全局扫描无 `Fixed3D`、无违和硬编码颜色（`Color.White/Black` 仅用于 `Theme.Mix` 提亮 / 压暗）。

**已核查、暂不动的项（按风险排序；其中受保护行耦合与占位提示已在第十六轮落地，见下）**
- ~~受保护成就行靠 `BackColor == Color.Black` 隐式标记~~ —— 第十六轮已改为 `ListViewItem.Name` 独立标记。
- `NumericUpDown` 上下箭头按钮为系统原生绘制（Settings 并发 / 目标、Idle 分钟数），深色下可能偏灰；自绘箭头需重写 UpDown 控件，风险中等，无头无法真机核对。
- ~~占位提示两套并存~~ —— 第十六轮已抽到 `SAM.UI.HintInput` 公共助手并统一（数字目标框除外）。
- 筛选无结果时表格内暂无「无匹配」居中占位；状态条已有计数，且项目既定走状态条传达空状态，暂不另起表格内空状态。

## 十六、第十一轮落地记录（2027-01-01，占位提示统一 + 受保护行解耦，未发版）

基线：`dotnet build` 0 警告 0 错误，`dotnet test` 144 全绿。

**落地项**
- **占位提示统一到公共助手**：新增 `SAM.UI/HintInput.cs`（`Attach / Text / Restore`），用 `ConditionalWeakTable` 绑定提示文本，空框显示 TextDim 提示、聚焦清空切正文色、失焦为空还原提示。Batch 搜索框、Settings 免打扰时段两个时间框由系统 `PlaceholderText` 迁到该助手，读取端一律经 `HintInput.Text` 去除占位；Idle 页三个输入框的私有 `AttachHint / _hintBoxes / TextOf` 删除，改为复用公共助手。数字目标框保留系统 `PlaceholderText = "0"`（占位不占用 Text，与真实输入 0 不冲突）。
- **受保护行去掉 BackColor 脆弱耦合**：原先 Manager.cs 用 `BackColor = Black / Argb(64,0,0)` 标记受保护成就，列表靠 `BackColor != Black` 反推；现改为 `ListViewItem.Name = "protected"` 独立标记，`AchievementListView.IsProtectedRow` 改判 `Name == "protected"`。业务判断仍全部走 `info.Permission & 3`，未改口径；列表 OwnerDraw 背景由 RowEven/RowOdd/Hover 自绘覆盖，不再借用行背景色。

**仍暂不动的项**
- `NumericUpDown` 上下箭头为系统原生绘制（Settings 并发 / 目标、Idle 分钟数），深色下可能偏灰；自绘箭头需重写 UpDown 控件并核对像素，风险中等，无头环境无法真机验证，保留原生。
- 筛选无结果时表格内暂无「无匹配」居中占位；状态条已有计数，且项目既定走状态条传达空状态。

## 十七、第十二轮落地记录（2027-01-01，管理器右键菜单 + 黑名单 + 解锁节奏，未发版）

基线：`dotnet build` 0 警告 0 错误，`dotnet test` 147 全绿（新增 3 个设置单测）。

**对照全球同类 SAM 工具（SamRewritten / steamforge / SGI / volk-xp / Hegxib）复核**：多选、全锁/全解、列排序、稀有度、隐藏筛选、收藏置顶、提交前刷新、提交后回读、批量、排程、便携、窗口记忆、30 天缓存等核心能力本项目均已具备；本轮只补确认仍缺的三项。

**落地项**
- **管理器成就列表右键菜单**：管理器是四个角色里唯一没有右键菜单的窗口。新增深色 `ContextMenuStrip`（复用 `DarkToolStripRenderer`）：复制成就 API key（Id）、复制名称、复制描述、复制 AppID、浏览器打开商店页、复制当前列表为 TSV 文本（名称 / 描述 / 状态 / 稀有度，单元格剥除制表符与换行）。右键先选中命中行再弹菜单；无选中时单条项置灰。
- **永久黑名单**：`AppSettings.BlacklistAppIds`（参照收藏集合模式，增删去重、与收藏互不干扰）。批量工作队列与挂机队列都跳过拉黑条目；批量 / 挂机列表行前缀 `🚫`、着 `TextMuted` 灰显；批量结果列追加「已拉黑」，待解锁计数剔除拉黑款。两处右键菜单提供「加入 / 移出黑名单」切换，移除时同时取消勾选。
- **解锁节奏（拟人延迟 + 抖动）**：`AppSettings.UnlockDelayMs / UnlockJitterMs`（夹取 0–60000，默认 0 = 不等待）。批量流水线每款启动前等待「基础间隔 + 随机抖动」；子进程经环境变量 `SAM_UNLOCK_DELAY_MS / SAM_UNLOCK_JITTER_MS` 拿到同套基准，`AutoRunner` 逐条解锁前等待。设置页新增节奏小节（基础间隔 / 抖动两个数值框），表单高度 560→620，状态行与按钮随之下移。

**仍暂不动 / 未采纳的候选**
- 新成就后台轮询提醒（perfect game keeper）：需常驻定时扫描，复杂度高，本轮未做。
- 异常爆发复盘、档案公开/私有检测：价值一般，未做。
- 写历史解锁时间戳、隐身挂机、跨平台、明暗双主题：既定死路或不做。

## 五、约束

- 本轮只做深色主题，不引入浅色/主题切换机制。
- 不改动 Steamworks 读写口径；UI 层与业务层保持现有分层。
- 每批改动后 `dotnet build` + `dotnet test` 通过再进下一批。
