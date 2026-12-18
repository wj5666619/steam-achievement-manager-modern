# 更新日志

每一版改了什么、为什么改。官网的可视化版本：[changelog.html](https://wj5666619.github.io/steam-achievement-manager-modern/changelog.html)。

## 8.9.0 — 2026-12-18 · 工程与分发

> 功能不变的一次「补齐」：把过去靠手工维护的东西变成可复现的流程。

- **命令行无人值守**：`SAM.exe batch --headless --yes --report out.json` 全程不出窗口，进度走 stdout，退出码 0/1 可被脚本判断；加 `--only-failed` 只补跑失败项。
- **更新器记住上次成功的源**：成功下载过的镜像写进设置，下次排在前面；下载完成做「长度 + SHA-256」双校验，装不上时自动回滚到旧 exe。
- **分发多一个小包**：除 39 MB 自包含包，新增 framework-dependent 包（约 0.6 MB，需 .NET 10 桌面运行时）；`tools/MakePackages.ps1` 一条命令出三个 zip + `SHA256SUMS.txt`。
- **动态并发**：默认并发不再写死 8 路，按可用内存与 CPU 核数算（`SAM_BATCH_WORKERS` 仍可覆盖）。
- **测试扩到 31 项**：更新源排序/去重、SHA-256 校验、`localconfig` 解析、五语言键集一致、报告字段。
- **构建零警告**：`EnableCompressionInSingleFile` 按 `SelfContained` 开关（修掉 CI 轻量包 `NETSDK1176`）；高 DPI 改由 `ApplicationHighDpiMode=PerMonitorV2` + `AppBootstrap.Init()` 声明（修 `WFO0003`）；异常类去掉废弃序列化构造（修 `SYSLIB0051`）。
- **仓库规范化**：`.editorconfig`、`global.json`、Issue/PR 模板、`SECURITY.md`、`CONTRIBUTING.md`、`CHANGELOG.md`、英文 README、winget / scoop 清单。
- **官网**：分享卡（og:image）、canonical、hreflang、`robots.txt`、`sitemap.xml`、404 页；字体不再依赖第三方 CDN。
- **体积**：设计源图从 1536 压到 1024，仓库少 3 MB；`RepositoryUrl` 指向本仓库。

## 8.8.0 — 2026-12-18 · 可靠性升级

- **更新包 SHA-256 校验**：清单里带 `sha256` 与 `bytes`，下载完整包校验，不符直接丢弃。
- **解锁前自动快照 + 一键撤销**：每款游戏落盘前存一份状态快照（每款留 5 份），批量窗口「撤销本次解锁」按快照还原；命令行 `SAM.exe restore <appId>`。
- **批量断点续跑与增量**：结果记进 `batch-state.json`，断电/手动停止下次接着跑；30 天内确认没有成就的条目自动跳过；「只重试失败」只补跑失败的。
- **报告三份**：txt / csv / json 同时输出，CSV 直接进表格，JSON 给脚本。
- **批量不再建窗口**：纯线程泵跑完就退。单款峰值内存 138.6 → 113.6 MB，耗时 1269 → 855 ms。
- **慢源自动让位**：分块下载逐块限速止损，卡住的块换镜像重取。

## 8.7.0 — 2026-12-18 · 一键解锁默认整库

- 批量窗口默认列出整库游戏（原来看不到成就数据的游戏不出现）。
- 8 路并发逐款处理；受保护、无成就数据、已下架的自动跳过并写明原因。
- 子进程固定解包目录，单款开销从 2 秒降到 0.5–0.9 秒。

## 8.6.x — 2026-12-17 · 批量并入启动器、扫描提速

- 8.6.6：一键解锁窗口不再另起进程，点击到清单铺好约 50 ms。
- 8.6.5：窗口打开先用上次扫描快照铺表，后台再刷新。
- 8.6.3：冷扫 32 ms / 热扫 29 ms（改动前 332 ms）。
- 8.6.0：更新包多源分块并发下载、断点续传、卡住换源。

## 8.5.x — 2026-12-17 · 在线更新与就地安装

- 十路清单并行抢答，国内国外都能查到新版本；取最高版本号，避免被 CDN 缓存骗。
- 程序内下载 → 解包 → 替换 exe → 重启，不需要管理员权限。

## 8.0.0 – 8.4.1 — 2026-12-16 · 翻新与合体

- .NET Framework 4.8 → .NET 10，深色现代主题、自绘控件、图标全部重绘。
- 四个窗口合成一个单文件 `SAM.exe`（角色分发 + 自我拉起）。
- 成就图标与游戏封面：本地缓存 + 并行加载；游戏库改为真实库枚举。
- 五种工作语言：简体中文、English、Français、Español、Русский。

---

校验发布包：同一 Release 的 `SHA256SUMS.txt`；Windows 上 `certutil -hashfile <zip> SHA256`。可执行文件未做代码签名，首次运行 SmartScreen 提示「未知发布者」属正常。
