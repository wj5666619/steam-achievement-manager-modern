/* Steam Achievement Manager — 单 exe 入口（本文件为新增代码）
 *
 * 四个窗口合并进同一个可执行文件，用第一条参数区分角色：
 *   SAM.exe                    启动器（默认）
 *   SAM.exe launcher           同上，显式写法
 *   SAM.exe picker             游戏选择器
 *   SAM.exe game <appId>       成就管理器；加 --auto-unlock --report <path> 则无人值守
 *   SAM.exe batch [参数]       全库一键解锁；--dry-run / --auto-start
 *   SAM.exe <appId>            兼容旧习惯，等同 game <appId>
 *   SAM.exe --dry-run ...      以 -- 开头的参数按 batch 处理
 *
 * 为什么窗口之间还要另起进程：Steam 的 AppID 是进程级的（Client.Initialize(appId)
 * 会写 SteamAppId 环境变量并校验 SteamUtils.GetAppId()），一个进程只能处理一款游戏。
 * 所以“打开管理器”永远是带 game 参数重新启动自己，批处理也是逐款拉子进程。
 */

using System;
using System.Globalization;
using System.Windows.Forms;
using SAM.UI;

namespace SAM
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Lang.Initialize();

            if (args.Length == 0)
            {
                SAM.Launcher.Program.Run();
                return;
            }

            string command = args[0];
            string[] rest = args.Length > 1 ? new string[args.Length - 1] : Array.Empty<string>();
            if (rest.Length > 0)
            {
                Array.Copy(args, 1, rest, 0, rest.Length);
            }

            if (Is(command, Self.LauncherCommand) == true)
            {
                SAM.Launcher.Program.Run();
                return;
            }

            if (Is(command, Self.PickerCommand) == true)
            {
                SAM.Picker.Program.Run();
                return;
            }

            if (Is(command, Self.GameCommand) == true)
            {
                SAM.Game.Program.Run(rest);
                return;
            }

            // SAM.exe restore <appId> [--from <backup.json>] [--report <json>]
            if (Is(command, Self.RestoreCommand) == true)
            {
                SAM.Game.Program.RunRestore(rest);
                return;
            }

            // 命令行更新：静默会拿不到任何线索，所以进度照常输出，退出码交给脚本判断
            // 0 = 已是最新或已更新，1 = 检查失败，2 = 下载失败，3 = 安装/自检失败。
            if (Is(command, Self.UpdateCommand) == true)
            {
                Environment.ExitCode = SAM.Launcher.UpdateRunner.Run(quiet: false);
                return;
            }

            if (Is(command, Self.BatchCommand) == true)
            {
                SAM.Batch.Program.Run(rest);
                return;
            }

            // SAM.exe idle [--apps …] / idle <appId> --minutes N
            if (Is(command, Self.IdleCommand) == true)
            {
                SAM.Idle.Program.Run(rest);
                return;
            }

            // 以 - 开头的开关（--dry-run / --auto-start / …）当作批量的参数
            if (command.StartsWith("-", StringComparison.Ordinal) == true)
            {
                SAM.Batch.Program.Run(args);
                return;
            }

            // 纯数字：老用法 SAM.exe 440
            if (long.TryParse(command, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) == true)
            {
                SAM.Game.Program.Run(args);
                return;
            }

            MessageBox.Show(
                Lang.T("app.badCommand", command),
                Lang.T("common.error"),
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private static bool Is(string value, string expected)
        {
            return string.Equals(value, expected, StringComparison.OrdinalIgnoreCase) == true;
        }
    }
}
