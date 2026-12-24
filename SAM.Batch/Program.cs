using System;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Batch
{
    public static class Program
    {
        /// <summary>
        /// 角色：batch [--headless] [--dry-run] [--auto-start] [--yes] [--only-failed] [--quick] [--report &lt;path&gt;] [--json]。
        /// 单 exe 下由 SAM.Program 分发。--headless 时不建任何窗口，退出码 0/1/2。
        /// </summary>
        public static void Run(string[] args)
        {
            bool dryRun = false;
            bool autoStart = false;
            var options = new BatchCliOptions();
            bool headless = false;

            foreach (string argument in args)
            {
                string value = argument ?? "";
                if (string.Equals(value, "--dry-run", StringComparison.OrdinalIgnoreCase) == true)
                {
                    dryRun = true;
                    headless = true; // 只看清单，本来就不需要窗口
                }
                else if (string.Equals(value, "--auto-start", StringComparison.OrdinalIgnoreCase) == true)
                {
                    autoStart = true;
                }
                else if (string.Equals(value, "--headless", StringComparison.OrdinalIgnoreCase) == true ||
                         string.Equals(value, "--yes", StringComparison.OrdinalIgnoreCase) == true ||
                         string.Equals(value, "-y", StringComparison.OrdinalIgnoreCase) == true)
                {
                    headless = true;
                }
                else if (string.Equals(value, "--only-failed", StringComparison.OrdinalIgnoreCase) == true)
                {
                    options.OnlyFailed = true;
                }
                else if (string.Equals(value, "--quick", StringComparison.OrdinalIgnoreCase) == true)
                {
                    options.QuickOnly = true;
                }
                else if (string.Equals(value, "--rescan", StringComparison.OrdinalIgnoreCase) == true)
                {
                    // 命令行版的「重新扫描」：删掉本地名单缓存，整库重来
                    options.Rescan = true;
                }
                else if (string.Equals(value, "--no-incremental", StringComparison.OrdinalIgnoreCase) == true)
                {
                    options.Incremental = false;
                }
                else if (string.Equals(value, "--json", StringComparison.OrdinalIgnoreCase) == true)
                {
                    options.JsonToStdout = true;
                }
                else if (value.StartsWith("--report=", StringComparison.OrdinalIgnoreCase) == true)
                {
                    options.ReportPath = value.Substring("--report=".Length).Trim('"');
                }
            }

            // --report <path>（空格分隔写法）
            for (int index = 0; index < args.Length - 1; index++)
            {
                if (string.Equals(args[index], "--report", StringComparison.OrdinalIgnoreCase) == true)
                {
                    options.ReportPath = args[index + 1]?.Trim('"');
                }

                if (string.Equals(args[index], "--limit", StringComparison.OrdinalIgnoreCase) == true &&
                    int.TryParse(args[index + 1], out int limit) == true)
                {
                    options.Limit = limit;
                }
            }

            options.DryRun = dryRun;

            // 8.20.0：白名单。--apps 440,570 直接点名；--from-file list.txt 从文件读
            // （每行一个 appId，# 开头的行当注释，也容忍 "440 名称" 这种带后缀的写法）。
            for (int index = 0; index < args.Length; index++)
            {
                string argument = args[index] ?? string.Empty;
                string inline = null;
                if (argument.StartsWith("--apps=", StringComparison.OrdinalIgnoreCase) == true)
                {
                    inline = argument.Substring("--apps=".Length);
                }
                else if (string.Equals(argument, "--apps", StringComparison.OrdinalIgnoreCase) == true && index + 1 < args.Length)
                {
                    inline = args[++index];
                }

                if (inline != null)
                {
                    foreach (string piece in inline.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (uint.TryParse(piece.Trim(), out uint appId) == true && appId > 0)
                        {
                            options.Only.Add(appId);
                        }
                    }
                }

                string file = null;
                if (argument.StartsWith("--from-file=", StringComparison.OrdinalIgnoreCase) == true)
                {
                    file = argument.Substring("--from-file=".Length);
                }
                else if (string.Equals(argument, "--from-file", StringComparison.OrdinalIgnoreCase) == true && index + 1 < args.Length)
                {
                    file = args[++index];
                }

                if (file != null)
                {
                    options.Only.UnionWith(BatchCli.ReadAppIdFile(file));
                }
            }

            AppBootstrap.Init();

            // 命令行模式先把控制台接管过来并切 UTF-8：否则下面那些 Console.Error 会用系统默认代码页
            // 写出去，重定向到文件就是一堆乱码（8.20.0 修）。
            if (headless == true)
            {
                SAM.UI.CliConsole.Enable();
            }

            if (API.Steam.GetInstallPath() == Self.Directory)
            {
                if (headless == true)
                {
                    Console.Error.WriteLine("SAM.exe 不能放在 Steam 安装目录里运行。");
                    Environment.ExitCode = 2;
                    return;
                }

                MessageBox.Show(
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
                    client.Initialize(0);
                }
                catch (API.ClientInitializeException e)
                {
                    if (headless == true)
                    {
                        Console.Error.WriteLine("Steam 未运行或未登录。" + (string.IsNullOrEmpty(e.Message) == true ? "" : " (" + e.Message + ")"));
                        Environment.ExitCode = 2;
                        return;
                    }

                    MessageBox.Show(
                        Lang.T("app.noSteam") + (string.IsNullOrEmpty(e.Message) == true ? "" : "\n\n(" + e.Message + ")"),
                        Lang.T("common.error"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return;
                }
                catch (DllNotFoundException)
                {
                    if (headless == true)
                    {
                        Console.Error.WriteLine("找不到 steamclient.dll，请确认 Steam 客户端已安装。");
                        Environment.ExitCode = 2;
                        return;
                    }

                    MessageBox.Show(
                        Lang.T("app.unexpected"),
                        Lang.T("common.error"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return;
                }

                if (headless == true)
                {
                    Environment.ExitCode = BatchCli.Run(client, options);
                    return;
                }

                using (var form = new BatchForm(client, dryRun, autoStart))
                {
                    Application.Run(form);
                }
            }
        }
    }
}
