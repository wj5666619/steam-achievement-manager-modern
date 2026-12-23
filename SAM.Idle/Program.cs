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

                if (startHidden == false && args[0].StartsWith("-", StringComparison.Ordinal) == true)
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

            var client = new SAM.API.Client();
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
            using (client)
            {
                Application.Run(new IdleForm(client, startHidden));
            }
        }
    }
}
