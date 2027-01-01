/* 挂时长的入口（本文件为新增代码）
 *
 *   SAM.exe idle                     打开窗口（默认）
 *   SAM.exe idle --tray              常驻：直接缩到托盘，上次选过清单就接着挂（开机自启用这条）
 *   SAM.exe idle 440 --minutes 30 --child    子进程：连一款挂 N 分钟（界面/命令行都拉它）
 *   SAM.exe idle --apps 440,570 --minutes 30 --loop   命令行排队
 */

using System;
using System.Globalization;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Idle
{
    public static class Program
    {
        public static void Run(string[] args)
        {
            bool startHidden = false;
            foreach (string argument in args)
            {
                if (string.Equals(argument, "--tray", StringComparison.OrdinalIgnoreCase) == true)
                {
                    startHidden = true;
                }
            }

            if (args.Length > 0)
            {
                if (uint.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == true && appId > 0)
                {
                    // SAM.exe idle <appId> --minutes N [--child]
                    int minutes = 30;
                    for (int index = 1; index < args.Length; index++)
                    {
                        if (string.Equals(args[index], "--minutes", StringComparison.OrdinalIgnoreCase) == true && index + 1 < args.Length)
                        {
                            int.TryParse(args[++index], NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes);
                        }
                    }

                    Environment.ExitCode = IdleOrchestrator.RunChildInline(appId, minutes);
                    return;
                }

                // 只有 --tray 一个开关时是「静默起托盘」，不能当命令行；
                // 但 --tray 和 --apps/--loop 一起给（开机自启带清单）时必须走命令行，
                // 8.20.0 之前这里的 startHidden==false 判断会把 --apps/--minutes 整段吞掉。
                if (args[0].StartsWith("-", StringComparison.Ordinal) == true && HasCliIntent(args) == true)
                {
                    Environment.ExitCode = IdleOrchestrator.RunCli(args);
                    return;
                }
            }

            AppBootstrap.Init();

            if (SAM.API.Steam.GetInstallPath() == Self.Directory)
            {
                MessageBox.Show(
                    Lang.T("app.steamDirectory"),
                    Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            using (var client = new SAM.API.Client())
            {
                try
                {
                    client.Initialize(0);
                }
                catch (SAM.API.ClientInitializeException e)
                {
                    MessageBox.Show(
                        Lang.T("idle.noSteam", e.Message),
                        Lang.T("common.error"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new IdleForm(client, startHidden));
            }
        }

        /// <summary>命令行专属开关（--tray 不算，它只决定窗口要不要一上来就缩进托盘）。</summary>
        private static bool HasCliIntent(string[] args)
        {
            foreach (string argument in args)
            {
                if (string.Equals(argument, "--apps", StringComparison.OrdinalIgnoreCase) == true ||
                    string.Equals(argument, "--loop", StringComparison.OrdinalIgnoreCase) == true ||
                    string.Equals(argument, "--loop-count", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
