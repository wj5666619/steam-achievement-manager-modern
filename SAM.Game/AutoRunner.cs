/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 无人值守执行器（批量模式、命令行解锁、还原都走这里）。
 *
 * 以前批量跑一款游戏 = 启动一个完整的 Manager 窗口，只是把它藏到屏幕外：
 * 建窗口、建 ListView、加载主题、初始化图片列表，跑完再销毁。一款游戏光这套壳子
 * 就要 130 MB 左右，8 路并发就是 1 GB 出头，虚拟机/低配机上很容易被系统换页拖慢。
 *
 * 这个执行器只做三件事：等 Steam 把成就数据送回来、把允许改的成就写进去、提交。
 * 没有窗口、没有控件、没有图片，进程常驻内存降到 60 MB 上下。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using SAM.API;
using SAM.API.Types;
using SAM.Game.Stats;

namespace SAM.Game
{
    internal sealed class AutoRunner
    {
        private readonly API.Client _client;
        private readonly long _gameId;
        private readonly string _reportPath;
        private readonly string _restorePath;
        private readonly bool _probe;

        /// <summary>8.21.0：这次运行属于哪一批（快照按它分组，「撤销本次」用）。</summary>
        private readonly string _session;

        /// <summary>8.21.0：只预览会解锁哪些成就，一个字都不写。</summary>
        private readonly bool _dryRun;

        private readonly List<AchievementDefinition> _definitions = new();
        private bool _finished;
        private bool _statsArrived;

        public AutoRunner(API.Client client, long gameId, string reportPath, string restorePath, bool probe = false, string session = null, bool dryRun = false)
        {
            this._client = client;
            this._gameId = gameId;
            this._reportPath = reportPath;
            this._restorePath = restorePath;
            this._probe = probe;
            this._session = session;
            this._dryRun = dryRun;
        }

        /// <summary>条间节奏：读环境变量的基础间隔 + 随机抖动，逐条解锁前等待；0 不等待。</summary>
        private static void PacePerAchievement()
        {
            int delay = ReadIntEnv("SAM_UNLOCK_DELAY_MS");
            if (delay <= 0)
            {
                return;
            }

            int jitter = Math.Max(0, ReadIntEnv("SAM_UNLOCK_JITTER_MS"));
            int wait = delay + (jitter > 0 ? Random.Shared.Next(jitter + 1) : 0);
            if (wait > 0)
            {
                Thread.Sleep(wait);
            }
        }

        private static int ReadIntEnv(string name)
        {
            string raw = Environment.GetEnvironmentVariable(name);
            return int.TryParse(raw, out int value) ? value : 0;
        }

        /// <summary>跑完自动退出；返回值只是给主程序一个语义化的结果。</summary>
        public void Run()
        {
            SAM.API.Callbacks.UserStatsReceived callback =
                this._client.CreateAndRegisterCallback<SAM.API.Callbacks.UserStatsReceived>();
            callback.OnRun += this.OnUserStatsReceived;

            CallHandle handle = this._client.SteamUserStats.RequestUserStats(this._client.SteamUser.GetSteamId());
            if (handle == CallHandle.Invalid)
            {
                this.Finish("failed", 0, 0, "request", null);
            }

            // 不用 WinForms 的消息泵：这只线程只做一件事——把 Steam 的回调队列抽空。
            // 少加载整套 WinForms，常驻内存比藏起来的窗口低四成以上。
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (this._finished == false)
            {
                try
                {
                    this._client.RunCallbacks(false);
                }
                catch (Exception)
                {
                    // 回调里抛异常不该带走整个进程
                }

                // RequestUserStats 落到「不属于自己 / 已下架」的 App 上，Steam 要十几秒才回失败。
                // 8.10.1：批量端现在只下发「扫描确认拥有」的游戏，6 秒对首次拉 stats 偏紧，
                // 放宽到 10 秒；真没回应也不会无限等。
                if (this._statsArrived == false && clock.ElapsedMilliseconds > 10000)
                {
                    this.Finish("not-owned", 0, 0, null, null);
                }

                if (this._finished == false)
                {
                    Thread.Sleep(20);
                }
            }
        }

        private void OnUserStatsReceived(SAM.API.Types.UserStatsReceived param)
        {
            this.Trace("callback result=" + param.Result);
            this._statsArrived = true;

            if (param.Result != 1)
            {
                this.Finish(param.Result == 2 ? "not-owned" : "failed", 0, 0, param.Result.ToString(CultureInfo.InvariantCulture), null);
                return;
            }

            this._definitions.Clear();
            if (GameSchema.Load(this._client, this._gameId, this._definitions, null) == false)
            {
                this.Finish("failed", 0, 0, "schema", null);
                return;
            }

            if (string.IsNullOrEmpty(this._restorePath) == false)
            {
                this.RunRestore(this._restorePath);
                return;
            }

            // 只探查：数一数「一共几条、还剩几条没解锁」，一个字都不写回 Steam。
            // 批量列表靠它决定这款该不该列出来（没成就 / 已全解锁的直接跳过）。
            if (this._probe == true)
            {
                this.Inspect();
                return;
            }

            // 8.21.0：预览模式 —— 只把「会解锁哪些」列出来，不落快照、不写 Steam。
            if (this._dryRun == true)
            {
                this.Preview();
                return;
            }

            this.RunUnlock();
        }

        private void Inspect()
        {
            int total = 0;
            int locked = 0;
            int protectedCount = 0;

            foreach (AchievementDefinition definition in this._definitions)
            {
                if (string.IsNullOrEmpty(definition.Id) == true)
                {
                    continue;
                }

                total++;

                if ((definition.Permission & 3) != 0)
                {
                    protectedCount++;
                    continue;
                }

                if (this._client.SteamUserStats.GetAchievement(definition.Id, out bool achieved) == false)
                {
                    continue;
                }

                if (achieved == false)
                {
                    locked++;
                }
            }

            // 用 unlocked 字段回传「还剩几条」，报告格式不变，批量端不用改解析。
            this.Finish("probe", locked, protectedCount, null, null);
        }

        /// <summary>
        /// 8.21.0：预览 —— 把这款「会解锁哪些成就」列成一份清单，不写 Steam、不留快照。
        /// 结果仍走报告（result=dry，unlocked=会解锁条数），批量和命令行都能读。
        /// </summary>
        private void Preview()
        {
            int total = 0;
            int locked = 0;
            int protectedCount = 0;
            int already = 0;
            int noData = 0;
            var pending = new List<string>();

            foreach (AchievementDefinition definition in this._definitions)
            {
                if (string.IsNullOrEmpty(definition.Id) == true)
                {
                    continue;
                }

                total++;

                if ((definition.Permission & 3) != 0)
                {
                    protectedCount++;
                    continue;
                }

                if (this._client.SteamUserStats.GetAchievement(definition.Id, out bool achieved) == false)
                {
                    noData++;
                    continue;
                }

                if (achieved == true)
                {
                    already++;
                    continue;
                }

                locked++;
                pending.Add(definition.Id + "\t" + (definition.Name ?? string.Empty));
            }

            if (pending.Count > 0)
            {
                try
                {
                    SAM.UI.CliConsole.Enable();
                    foreach (string line in pending)
                    {
                        Console.WriteLine(line);
                    }
                }
                catch (Exception)
                {
                }
            }

            // 8.21.0 修：整款游戏都被保护（比如 VAC 类）时 pending 是空的，命令行会「一句话都没有」，
            // 看着像没跑。这里补一行汇总，让 stdout 至少能说明「读到了几条、为什么没得解锁」。
            try
            {
                SAM.UI.CliConsole.Enable();
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "dry-run: total={0} pending={1}", total, pending.Count));
            }
            catch (Exception)
            {
            }

            string detail = string.Format(
                CultureInfo.InvariantCulture,
                "protected={0};already={1};noData={2};total={3}",
                protectedCount,
                already,
                noData,
                total);

            this.Finish("dry", locked, protectedCount, detail, null, already, noData);
        }

        private void RunUnlock()
        {
            // 解锁前先留一张快照：误操作之后能用 `SAM.exe restore <appId>` 整体还原。
            // 8.12.0：这份快照顺手当「当前状态表」用 —— 以前备份问一遍、解锁再问一遍，
            // 一款 1000 条成就的游戏白花 1000 次 IPC。
            List<AchievementInfo> states = this.ReadStates();
            string backup = StateBackup.Save(this._gameId, states, this._session);

            var current = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (AchievementInfo state in states)
            {
                if (string.IsNullOrEmpty(state.Id) == false)
                {
                    current[state.Id] = state.IsAchieved;
                }
            }

            int changed = 0;
            int protectedSkipped = 0;
            int refused = 0;
            int already = 0;
            int noData = 0;
            int total = 0;
            int consecutiveRefused = 0;

            foreach (AchievementDefinition definition in this._definitions)
            {
                if (string.IsNullOrEmpty(definition.Id) == true)
                {
                    continue;
                }

                total++;

                PacePerAchievement();

                // 受保护成就（Permission 低两位非 0）Steam 不接受客户端写入：记一笔，直接下一条。
                if ((definition.Permission & 3) != 0)
                {
                    protectedSkipped++;
                    continue;
                }

                // 这条成就拿不到状态（服务端托管 / 该 App 未下发）：跳过，不影响别的成就。
                if (current.TryGetValue(definition.Id, out bool achieved) == false)
                {
                    noData++;
                    continue;
                }

                if (achieved == true)
                {
                    already++;
                    continue;
                }

                // 8.10.1：Steam 拒绝单条写入（部分共享 / 服务端托管的成就）不该把整款判失败，
                // 记一笔、继续下一条，能写的照样写。
                if (this._client.SteamUserStats.SetAchievement(definition.Id, true) == false)
                {
                    refused++;
                    consecutiveRefused++;

                    // 8.11.0：连着几十条都被拒，说明这款整组都是服务端托管的，
                    // 剩下的不用再一条条问（757 条的游戏能省十几秒）。
                    if (consecutiveRefused >= 40)
                    {
                        break;
                    }

                    continue;
                }

                consecutiveRefused = 0;
                changed++;
            }

            // 8.10.2：报告里把「跳过原因」分开写清楚，界面才能说人话。
            string detail = string.Format(
                CultureInfo.InvariantCulture,
                "protected={0};already={1};noData={2};refused={3};total={4}",
                protectedSkipped,
                already,
                noData,
                refused,
                total);

            if (changed == 0)
            {
                if (refused > 0)
                {
                    this.Finish("refused", 0, protectedSkipped + refused, detail, backup, already, noData);
                    return;
                }

                string result = total > 0 && protectedSkipped > 0 ? "protected" : "empty";
                this.Finish(result, 0, protectedSkipped, detail, backup, already, noData);
                return;
            }

            if (this._client.SteamUserStats.StoreStats() == false)
            {
                this.Finish("failed", 0, protectedSkipped, "store", backup, already, noData);
                return;
            }

            this.Finish("ok", changed, protectedSkipped + refused, detail, backup, already, noData);
        }

        private void RunRestore(string path)
        {
            AchievementSnapshot snapshot = StateBackup.Load(path);
            if (snapshot == null || snapshot.Achievements.Count == 0)
            {
                this.Finish("failed", 0, 0, "backup", null);
                return;
            }

            var wanted = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (AchievementState state in snapshot.Achievements)
            {
                if (string.IsNullOrEmpty(state.Id) == false)
                {
                    wanted[state.Id] = state.Unlocked;
                }
            }

            int changed = 0;
            int protectedSkipped = 0;

            foreach (AchievementDefinition definition in this._definitions)
            {
                if (string.IsNullOrEmpty(definition.Id) == true)
                {
                    continue;
                }

                if ((definition.Permission & 3) != 0)
                {
                    protectedSkipped++;
                    continue;
                }

                if (wanted.TryGetValue(definition.Id, out bool target) == false)
                {
                    continue; // 快照之后才新增的成就，保持现状
                }

                if (this._client.SteamUserStats.GetAchievement(definition.Id, out bool current) == false)
                {
                    continue;
                }

                if (current == target)
                {
                    continue;
                }

                if (this._client.SteamUserStats.SetAchievement(definition.Id, target) == false)
                {
                    this.Finish("failed", 0, protectedSkipped, "set-achievement", null);
                    return;
                }

                changed++;
            }

            if (changed == 0)
            {
                this.Finish("empty", 0, protectedSkipped, null, null);
                return;
            }

            if (this._client.SteamUserStats.StoreStats() == false)
            {
                this.Finish("failed", 0, protectedSkipped, "store", null);
                return;
            }

            this.Finish("restored", changed, protectedSkipped, null, null);
        }

        /// <summary>当前每个成就的解锁状态（写快照用）。</summary>
        private List<AchievementInfo> ReadStates()
        {
            var list = new List<AchievementInfo>(this._definitions.Count);

            foreach (AchievementDefinition definition in this._definitions)
            {
                if (string.IsNullOrEmpty(definition.Id) == true)
                {
                    continue;
                }

                if (this._client.SteamUserStats.GetAchievement(definition.Id, out bool achieved) == false)
                {
                    continue;
                }

                list.Add(new AchievementInfo
                {
                    Id = definition.Id,
                    IsAchieved = achieved,
                    Name = definition.Name,
                    Description = definition.Description,
                    Permission = definition.Permission,
                });
            }

            return list;
        }

        private void Trace(string text)
        {
            string path = Environment.GetEnvironmentVariable("SAM_AUTO_LOG");
            if (string.IsNullOrEmpty(path) == true)
            {
                return;
            }

            try
            {
                File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + " " + text + Environment.NewLine);
            }
            catch (Exception)
            {
            }
        }

        private void Finish(string result, int unlocked, int protectedSkipped, string message, string backup, int alreadyUnlocked = 0, int noData = 0)
        {
            if (this._finished == true)
            {
                return;
            }

            this._finished = true;
            this.Trace("finish " + result + " " + message);

            if (string.IsNullOrEmpty(this._reportPath) == false)
            {
                try
                {
                    var report = new Dictionary<string, object>
                    {
                        { "appId", this._gameId },
                        { "name", this._gameId.ToString(CultureInfo.InvariantCulture) },
                        { "result", result },
                        { "unlocked", unlocked },
                        { "protectedSkipped", protectedSkipped },
                        { "total", this._definitions.Count },
                        { "alreadyUnlocked", alreadyUnlocked },
                        { "noData", noData },
                        { "message", message },
                        { "backup", backup },
                        { "session", this._session },
                    };

                    string json = System.Text.Json.JsonSerializer.Serialize(
                        report,
                        new System.Text.Json.JsonSerializerOptions
                        {
                            WriteIndented = true,
                            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                        });

                    File.WriteAllText(this._reportPath, json, new System.Text.UTF8Encoding(false));
                }
                catch (Exception)
                {
                    // 报告写不出来不影响已经提交的成绩
                }
            }
        }
    }
}
