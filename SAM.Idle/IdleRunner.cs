/* Steam Achievement Manager — 挂时长（本文件为新增代码）
 *
 * 原理：SAM 连 Steam 客户端时用的是「以某款游戏的身份连上客户端」这一套（Client.Initialize(appId)
 * 会写 SteamAppId，并让客户端认为该 AppID 正在运行）。实测：连上并保持 N 分钟后退出，
 * 客户端会把这 N 分钟记进 localconfig.vdf 的 Playtime。所以挂时长不需要游戏装在本机。
 *
 * 约束：AppID 是进程级的（一个进程只能一款），所以一个「挂」就是一个子进程；
 * 排队、循环、剩余时间由界面或命令行编排。
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SAM.Idle
{
    internal static class IdleRunner
    {
        /// <summary>连上客户端并保持 <paramref name="minutes"/> 分钟；返回 0 正常，2 连不上，3 被取消。</summary>
        public static int RunOne(uint appId, int minutes, Action<string> log, Func<bool> cancelled)
        {
            if (minutes <= 0)
            {
                minutes = 1;
            }

            var client = new SAM.API.Client();
            try
            {
                client.Initialize(appId);
            }
            catch (Exception e)
            {
                // Steam 没开 / 没登录 / 该 AppID 客户端不认，都会走到这里
                log?.Invoke("fail " + appId + " " + e.Message);
                try
                {
                    client.Dispose();
                }
                catch (Exception)
                {
                }

                return 2;
            }

            DateTime endsAt = DateTime.UtcNow.AddMinutes(minutes);
            try
            {
                while (DateTime.UtcNow < endsAt)
                {
                    if (cancelled != null && cancelled() == true)
                    {
                        return 3;
                    }

                    // 每秒泵一次回调：让客户端知道这条 pipe 还活着
                    client.RunCallbacks(false);
                    Thread.Sleep(1000);
                }
            }
            catch (Exception e)
            {
                log?.Invoke("fail " + appId + " " + e.Message);
                return 2;
            }
            finally
            {
                try
                {
                    client.Dispose();
                }
                catch (Exception)
                {
                }
            }

            return 0;
        }
    }

    /// <summary>从 localconfig.vdf 里读「这款已经挂了多少分钟」，只用来在列表里显示。</summary>
    internal static class PlaytimeReader
    {
        private static readonly Regex BlockPattern = new(
            "\"(\\d{3,7})\"\\s*\\r?\\n\\s*\\{[^{}]*?\"Playtime\"\\s*\"(\\d+)\"",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static Dictionary<uint, int> Read()
        {
            var map = new Dictionary<uint, int>();
            string file = Locate();
            if (file == null)
            {
                return map;
            }

            string text;
            try
            {
                text = File.ReadAllText(file, Encoding.UTF8);
            }
            catch (Exception)
            {
                return map;
            }

            foreach (Match match in BlockPattern.Matches(text))
            {
                if (uint.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == true &&
                    int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) == true)
                {
                    map[appId] = minutes;
                }
            }

            return map;
        }

        /// <summary>多账号时挑最近改动过的那个 localconfig.vdf。</summary>
        private static string Locate()
        {
            try
            {
                string root = SAM.API.Steam.GetInstallPath();
                if (string.IsNullOrEmpty(root) == true)
                {
                    return null;
                }

                string userdata = Path.Combine(root, "userdata");
                if (Directory.Exists(userdata) == false)
                {
                    return null;
                }

                string best = null;
                DateTime newest = DateTime.MinValue;
                foreach (string directory in Directory.GetDirectories(userdata))
                {
                    string candidate = Path.Combine(directory, "config", "localconfig.vdf");
                    if (File.Exists(candidate) == false)
                    {
                        continue;
                    }

                    DateTime stamp = File.GetLastWriteTimeUtc(candidate);
                    if (stamp > newest)
                    {
                        newest = stamp;
                        best = candidate;
                    }
                }

                return best;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>用户自己加的一条：AppID + 自定义显示名。</summary>
    internal sealed class IdleCustom
    {
        public uint AppId { get; set; }

        public string Name { get; set; } = string.Empty;
    }

    /// <summary>排程里的一条：某款游戏挂几分钟（8.21.0）。</summary>
    internal sealed class IdleQueueItem
    {
        public uint AppId { get; set; }

        public int Minutes { get; set; }
    }

    /// <summary>界面/命令行共用的清单与设置（%LOCALAPPDATA%\SAM-Modern\idle.json）。</summary>
    internal sealed class IdleSettings
    {
        public int Minutes { get; set; } = 30;

        public bool Loop { get; set; }

        public List<uint> Apps { get; set; } = new();

        public List<IdleCustom> Custom { get; set; } = new();

        /// <summary>8.21.0：每款单独设的分钟数（AppID → 分钟）。没设过的就用全局分钟数。</summary>
        public Dictionary<string, int> PerApp { get; set; } = new();

        /// <summary>取这款该挂几分钟（没单独设就返回 <paramref name="fallback"/>）。</summary>
        public int MinutesFor(uint appId, int fallback)
        {
            if (PerApp != null &&
                PerApp.TryGetValue(appId.ToString(CultureInfo.InvariantCulture), out int minutes) == true &&
                minutes > 0)
            {
                return minutes;
            }

            return fallback;
        }

        /// <summary>把「每款分钟数」记下来（0 或非法值 = 删掉这条，回到全局值）。</summary>
        public void SetMinutes(uint appId, int minutes)
        {
            PerApp ??= new Dictionary<string, int>();
            string key = appId.ToString(CultureInfo.InvariantCulture);
            if (minutes <= 0)
            {
                PerApp.Remove(key);
                return;
            }

            PerApp[key] = Math.Clamp(minutes, 1, 1440);
        }

        private static string PathFile
        {
            get
            {
                return SAM.UI.AppPaths.Data("idle.json");
            }
        }

        public static IdleSettings Load()
        {
            try
            {
                string file = PathFile;
                if (File.Exists(file) == false)
                {
                    return new IdleSettings();
                }

                var settings = System.Text.Json.JsonSerializer.Deserialize<IdleSettings>(File.ReadAllText(file));
                return settings ?? new IdleSettings();
            }
            catch (Exception)
            {
                return new IdleSettings();
            }
        }

        public void Save()
        {
            try
            {
                string file = PathFile;
                string directory = Path.GetDirectoryName(file);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                var options = new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                };
                File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(this, options));
            }
            catch (Exception)
            {
            }
        }
    }

    internal static class IdleOrchestrator
    {
        /// <summary>命令行：idle --apps 1,2,3 --minutes 30 [--loop] [--loop-count N]。</summary>
        public static int RunCli(string[] args)
        {
            // 本程序是 WinExe，从 cmd / PowerShell 直接跑时没有自己的控制台，
            // 不先接管父控制台的话下面每一行 Console.WriteLine 都会被丢掉。
            SAM.UI.CliConsole.Enable();

            var apps = new List<uint>();
            int minutes = 30;
            bool loop = false;
            int loopCount = 1;

            for (int index = 0; index < args.Length; index++)
            {
                string argument = args[index];
                if (string.Equals(argument, "--apps", StringComparison.OrdinalIgnoreCase) == true && index + 1 < args.Length)
                {
                    foreach (string piece in args[++index].Split(','))
                    {
                        if (uint.TryParse(piece.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == true && appId > 0)
                        {
                            apps.Add(appId);
                        }
                    }
                }
                else if (string.Equals(argument, "--minutes", StringComparison.OrdinalIgnoreCase) == true && index + 1 < args.Length)
                {
                    int.TryParse(args[++index], NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes);
                }
                else if (string.Equals(argument, "--loop", StringComparison.OrdinalIgnoreCase) == true)
                {
                    loop = true;
                }
                else if (string.Equals(argument, "--loop-count", StringComparison.OrdinalIgnoreCase) == true && index + 1 < args.Length)
                {
                    int.TryParse(args[++index], NumberStyles.Integer, CultureInfo.InvariantCulture, out loopCount);
                }
            }

            if (apps.Count == 0)
            {
                Console.WriteLine("用法：SAM.exe idle --apps 440,570 --minutes 30 [--loop]");
                return 1;
            }

            int rounds = loop == true ? Math.Max(1, loopCount) : 1;
            int done = 0;
            int failed = 0;
            for (int round = 0; round < rounds; round++)
            {
                foreach (uint appId in apps)
                {
                    Console.WriteLine($"挂机 {appId} · {minutes} 分钟…");
                    int result = RunChild(appId, minutes);
                    Console.WriteLine(result == 0 ? $"完成 {appId}" : $"失败 {appId}（{result}）");
                    if (result == 0)
                    {
                        done += 1;
                    }
                    else
                    {
                        failed += 1;
                    }
                }
            }

            // 一款都没挂成要给脚本一个非零退出码：以前「Steam 没开」也返回 0，定时任务看不出失败。
            if (done == 0)
            {
                return 1;
            }

            return failed == 0 ? 0 : 4;
        }

        /// <summary>拉起子进程挂一款：AppID 是进程级的，不能在同一进程里换着连。</summary>
        public static int RunChild(uint appId, int minutes)
        {
            try
            {
                Process process = SAM.UI.Self.Start(
                    "idle",
                    appId.ToString(CultureInfo.InvariantCulture),
                    "--minutes",
                    minutes.ToString(CultureInfo.InvariantCulture),
                    "--child");

                if (process == null)
                {
                    return 2;
                }

                process.WaitForExit();
                return process.ExitCode;
            }
            catch (Exception)
            {
                return 2;
            }
        }

        /// <summary>子进程自己的那一趟：连上 → 保持 → 退出（退出时 Steam 才结算时长）。</summary>
        public static int RunChildInline(uint appId, int minutes)
        {
            SAM.UI.CliConsole.Enable();
            int result = IdleRunner.RunOne(appId, minutes, line => Console.WriteLine(line), null);
            if (result == 0)
            {
                // 8.20.0：挂满一趟就记进成绩单（界面和命令行都走这里，账只记一次）
                try
                {
                    IdleStats.Load().Add(appId, minutes);
                }
                catch (Exception)
                {
                }
            }

            return result;
        }
    }
}

