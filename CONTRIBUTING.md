# 参与开发

感谢你想改这个项目。下面是最短路径，照着做就能跑起来。

## 环境

- Windows 10/11 x64（程序本身是 **x86**，因为要加载 32 位的 `steamclient.dll`）
- .NET 10 SDK（`global.json` 已锁 `10.0.100`，`rollForward: latestFeature`）
- 本机装好 Steam 并至少登录过一次（跑真机功能时才需要）

## 构建与测试

```powershell
dotnet build SAM.sln -c Release
dotnet test  SAM.Tests/SAM.Tests.csproj -c Release
dotnet publish SAM/SAM.csproj -c Release -r win-x86 --self-contained true -p:PublishSingleFile=true
```

单文件产物在 `SAM/bin/Release/win-x86/publish/SAM.exe`。

## 代码地图

| 目录 | 作用 |
|---|---|
| SAM | 唯一入口，按第一个参数分发到四个角色（launcher / picker / game / batch） |
| SAM.UI | 深色主题、语言包、图标字形、库枚举、更新服务 |
| SAM.Game | 单款游戏的成就管理器，含解锁 / 还原 / 报告 |
| SAM.Batch | 全库批量解锁，逐款拉子进程，断点续跑 |
| SAM.Picker | 游戏选择器（封面网格） |
| SAM.Launcher | 启动器与公告 |
| SAM.API | 上游的 Steamworks 互操作层，尽量别动 |
| SAM.Tests | xUnit，纯逻辑用例，CI 每次跑 |
| tools | 截图、图标、分享卡等辅助脚本 |

## 提交前请自检

1. `dotnet build SAM.sln -c Release` 无新增警告。
2. `dotnet test` 全绿；改了规则就补用例。
3. 改了界面文字时，五个语言包（`SAM.UI/Lang/*.json`）键集必须一致，CI 会校验。
4. 不要在代码、文档、截图里出现个人 Steam 库数据（真实游戏名、库数量、真实封面、SteamID）。示例一律用「示例游戏 A/B/C」。
5. 提交信息用中文或英文都行，但要说清「改了什么 + 为什么」。

## 分支与 PR

- 直接从 `main` 切分支：`fix/xxx`、`feat/xxx`、`docs/xxx`。
- PR 描述里写：现象、原因、改法、验证方式（截图或命令输出）。
- 不追求一次改很多，宁可小而准。
