/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Game
{
    public static class Program
    {
        /// <summary>
        /// 角色：restore &lt;appId&gt; [--from &lt;backup.json&gt;] [--report &lt;json&gt;]。
        /// 不带 --from 时用该游戏最近的一份快照；整个过程无窗口，结果写进报告。
        /// </summary>
        public static void RunRestore(string[] args)
        {
            long appId = 0;
            string backup = null;
            string reportPath = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--from":
                    {
                        if (i + 1 < args.Length)
                        {
                            backup = args[++i];
                        }

                        continue;
                    }

                    case "--report":
                    {
                        if (i + 1 < args.Length)
                        {
                            reportPath = args[++i];
                        }

                        continue;
                    }
                }

                if (long.TryParse(args[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) == true)
                {
                    appId = parsed;
                }
            }

            if (appId <= 0)
            {
                return;
            }

            string source = string.IsNullOrEmpty(backup) == true ? StateBackup.Latest(appId) : backup;
            if (string.IsNullOrEmpty(source) == true || System.IO.File.Exists(source) == false)
            {
                WriteReport(reportPath, appId, "nobackup");
                return;
            }

            RunCore(new[] { appId.ToString(CultureInfo.InvariantCulture) }, true, reportPath, source, false);
        }

        /// <summary>角色：game &lt;appId&gt; [--auto-unlock] [--dry-run] [--session id] [--report path]。单 exe 下由 SAM.Program 分发。</summary>
        public static void Run(string[] args)
        {
            long appId;
            bool autoUnlock = false;
            bool probe = false;
            bool dryRun = false;
            string session = null;
            string reportPath = null;

            if (args.Length == 0)
            {
                Self.Start(Self.PickerCommand);
                return;
            }

            string first = null;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--auto-unlock":
                    {
                        autoUnlock = true;
                        continue;
                    }

                    case "--probe":
                    {
                        // 只读探针：数完剩几条没解锁就走人，不写 Steam
                        probe = true;
                        autoUnlock = true;
                        continue;
                    }

                    case "--dry-run":
                    {
                        // 8.21.0：预览 —— 连上 Steam 读一遍，只报「会解锁哪些」，不写
                        dryRun = true;
                        autoUnlock = true;
                        continue;
                    }

                    case "--session":
                    {
                        if (i + 1 < args.Length)
                        {
                            session = args[++i];
                        }

                        continue;
                    }

                    case "--report":
                    {
                        if (i + 1 < args.Length)
                        {
                            reportPath = args[++i];
                        }

                        continue;
                    }
                }

                first ??= args[i];
            }

            if (long.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out appId) == false)
            {
                if (autoUnlock == false) MessageBox.Show(
                    Lang.T("app.invalidAppId"),
                    Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            RunCore(new[] { appId.ToString(CultureInfo.InvariantCulture) }, autoUnlock, reportPath, null, probe, session, dryRun);
        }

        /// <summary>game / restore 共用的主体：连 Steam、判定是否本人、按需无窗跑流程。</summary>
        private static void RunCore(string[] args, bool autoUnlock, string reportPath, string restorePath, bool probe = false, string session = null, bool dryRun = false)
        {
            long appId = long.Parse(args[0], CultureInfo.InvariantCulture);

            if (API.Steam.GetInstallPath() == Self.Directory)
            {
                if (autoUnlock == false) MessageBox.Show(
                    Lang.T("app.steamDirectory"),
                    Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            using (API.Client client = new())
            {
                try
                {
                    client.Initialize(appId);
                }
                catch (API.ClientInitializeException e)
                {
                    // 命令行（批量 / --dry-run）不弹窗，但必须留一行到 stderr，否则脚本只能看到一个退出码干等。
                    if (autoUnlock == true)
                    {
                        SAM.UI.CliConsole.Enable();
                        Console.Error.WriteLine("steam: " + (string.IsNullOrEmpty(e.Message) == true ? "not ready" : e.Message));
                    }

                    if (e.Failure == API.ClientInitializeFailure.ConnectToGlobalUser)
                    {
                        if (autoUnlock == false) MessageBox.Show(
                            Lang.T("app.noSteam") + "\n\n(" + e.Message + ")",
                            Lang.T("common.error"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    else if (string.IsNullOrEmpty(e.Message) == false)
                    {
                        if (autoUnlock == false) MessageBox.Show(
                            Lang.T("app.noSteam") + "\n\n(" + e.Message + ")",
                            Lang.T("common.error"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    else
                    {
                        if (autoUnlock == false) MessageBox.Show(
                            Lang.T("app.noSteam"),
                            Lang.T("common.error"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }

                    Environment.ExitCode = 3;
                    return;
                }
                catch (DllNotFoundException)
                {
                    if (autoUnlock == false) MessageBox.Show(
                        Lang.T("app.unexpected"),
                        Lang.T("common.error"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    Environment.ExitCode = 3;
                    return;
                }

                AppBootstrap.Init();

                // 批量模式：库里有不少「已经下架 / 试玩结束 / 家庭共享收回」的条目，
                // 它们的 RequestUserStats 要等十几秒才回 not-owned。先花一毫秒问一句
                // IsSubscribedApp，不是自己的就直接交报告，省掉那十几秒。
                if (autoUnlock == true)
                {
                    bool owned = true;
                    try
                    {
                        owned = client.SteamApps008.IsSubscribedApp((uint)appId);
                    }
                    catch (Exception)
                    {
                        owned = true;
                    }

                    if (owned == false)
                    {
                        WriteReport(reportPath, appId, "not-owned");
                        return;
                    }
                }

                // 无人值守（批量解锁 / 还原）：不进窗口，直接用无界面的执行器跑完就退。
                // 建一个完整窗口要 130 MB 左右，8 路并发就是 1 GB；这里每个子进程只留 60 MB 上下。
                if (autoUnlock == true)
                {
                    new AutoRunner(client, appId, reportPath, restorePath, probe, session, dryRun).Run();
                    return;
                }

                Application.Run(new Manager(appId, client, false, reportPath, null));
            }
        }

        /// <summary>批量模式的最小报告：只写结果，不碰界面。</summary>
        private static void WriteReport(string reportPath, long appId, string result)
        {
            if (string.IsNullOrEmpty(reportPath) == true)
            {
                return;
            }

            try
            {
                var report = new System.Collections.Generic.Dictionary<string, object>()
                {
                    { "appId", appId },
                    { "result", result },
                    { "unlocked", 0 },
                    { "protectedSkipped", 0 },
                    { "total", 0 },
                    { "message", null },
                };

                string json = System.Text.Json.JsonSerializer.Serialize(report);
                System.IO.File.WriteAllText(reportPath, json, new System.Text.UTF8Encoding(false));
            }
            catch (Exception)
            {
                // 报告写不出来也不影响流程
            }
        }
    }
}
