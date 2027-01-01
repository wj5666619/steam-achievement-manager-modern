# 视觉重做规范（8.25 · 中性灰阶 + 青蓝强调）

> 方向：Linear / Vercel / Raycast / VS Code 2026 路线——近黑分层灰阶面板、1px 细线、单一青蓝强调只用于选中/焦点/主按钮/链接；渐变克制，游戏封面彩色作为内容保留。深色单模式。
> 约束：只改外观、布局、控件与视觉资产；业务逻辑、数据流、语言键结构不动。

## 一、设计令牌（SAM.UI/Theme.cs）

### 色板（中性冷灰阶，避免偏蓝绿）
| 令牌 | 旧值 | 新值 | 用途 |
|---|---|---|---|
| Window | #0E131A | #0B0D10 | 最底背景 |
| Surface | #151C25 | #13161A | 卡片/面板 |
| SurfaceAlt | #1A222C | #191D22 | 悬停/抬升 |
| Field | #0D141B | #0E1114 | 输入框底 |
| ListBackground | #101720 | #101316 | 列表底 |
| RowEven | #111821 | #14181C | 表格偶数行 |
| RowOdd | #0E151C | #0F1215 | 表格奇数行 |
| RowHover | #1A2735 | #1B2026 | 行悬停 |
| RowSelected | #1E3A52 | #153149 | 行选中 |
| Border | #222C38 | #22282F | 常规描边 |
| BorderStrong | #31404F | #323A43 | 强描边/悬停 |
| Text | #DCE6EF | #E7ECF0 | 主文字 |
| TextDim | #8EA2B4 | #9BA8B2 | 次要文字 |
| TextMuted | #5F7186 | #65717C | 弱化/占位 |
| Accent | #66C0F4 | #58B6EF | 强调（主按钮/选中/链接） |
| AccentDeep | #2A7EB8 | #2E86C2 | 强调深 |
| AccentText | #061019 | #06121B | 强调底上文字 |
| Success | #4FD07E | #46C77A | 成功/在线 |
| Warning | #E2B04A | #E0A93E | 警示 |
| Danger | #E05B57 | #E05B57 | 危险/离线 |

### 形状与排版
- 圆角：Sm 6 / Md 8 / Lg 12（卡片、弹层、输入框）；按钮 8。
- 间距：PadSm 8 / PadMd 12 / PadLg 16 / Gap 10。
- 字号：base 9 / strong 9 / small 8.25 / title 12（标题加大半号，层级更清晰）。
- 字体：Segoe UI（系统自带，保留）。

## 二、控件规范（全局复用）
- 按钮三态：主按钮（Accent 实心）/ 次按钮（中性填充+描边）/ Ghost（透明+描边）；悬停抬 1 级表面，按下压 0.14，禁用压灰。
- 输入框：Field 底、1px Border，聚焦切 BorderStrong + 细强调描边；占位 TextMuted。
- 行/列表：斑马纹 + 悬停 SurfaceAlt + 选中 Accent 深底；分隔线用 Border。
- Chip / Tab：选中态 Accent 浅底 + 强调文字，未选中透明 + TextDim。
- 图标：沿用 Glyphs Fluent 码点 24 网格、2.15 描边；颜色跟随令牌。
- 焦点框：非主按钮用 2px 混合强调描边，内缩 2px。

## 三、分期清单
1. ✅ 设计令牌：Theme.cs 色板/圆角/字号；全局控件皮肤（按钮/输入/勾选/表格/Combo/CheckBox/面板/Chip）细节对齐。
2. ✅（骨架层）核心窗口：Launcher/Picker/Manager/Batch/StatsOverview 沿用既有 Dock/绝对坐标骨架，令牌与控件状态已对齐；坐标级像素微调（磁贴间隙、顶栏高度、按钮边距）需真机目检后再定。
3. ✅（令牌跟随）次要窗口：Accounts/Backup/Diagnostics/Diff/History/Reconcile/Schedule/Search/Undo/SteamKey/Rename 无硬编码旧色，随 Theme 令牌自动换肤。
4. ✅ 官网重做：5 语言 + changelog.html + 404.html + version.json，沿用同一套令牌与版式。
5. ✅ 视觉资产：og 分享卡重生成；Preview 工具补 Launcher/Batch 场景，官网截图墙与 README 配图全部按新令牌重出。
6. ⬜ 未做：打包发版、推 main、发 Release、部署 Pages（待功能/修复定型后再同步版本号与日志）。

## 四、验收
- 本地 build 0 警告 0 错误；147 测试全绿；五语言键量一致。
- 无硬编码色值残留于窗口代码（统一走 Theme 令牌）。
- 桌面端与官网同一套色彩/圆角/层级，品牌与产品观感一致。
