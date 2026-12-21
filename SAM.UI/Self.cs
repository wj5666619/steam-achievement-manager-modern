/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>
    /// “拉起自己”集中到一处。合并成单个 exe 后，窗口之间不再调用不同的 exe，
    /// 而是带一条子命令重新启动 <see cref="ExecutablePath"/>：picker / game / batch / launcher。
    /// 这样每个子进程仍然只有一款游戏的 Steam 上下文（AppID 是进程级的）。
    /// </summary>
    public static class Self
    {
        public const string LauncherCommand = "launcher";
        public const string PickerCommand = "picker";
        public const string GameCommand = "game";
        public const string BatchCommand = "batch";
        public const string IdleCommand = "idle";
        public const string UpdateCommand = "update";

        /// <summary>按快照还原成就：restore &lt;appId&gt; [--from backup.json]。</summary>
        public const string RestoreCommand = "restore";

        /// <summary>当前可执行文件。单文件发布下 Environment.ProcessPath 才是真身。</summary>
        public static string ExecutablePath => Environment.ProcessPath ?? Application.ExecutablePath;

        /// <summary>所在的真实目录（单文件发布时不是解压临时目录）。</summary>
        public static string Directory
        {
            get
            {
                string path = ExecutablePath;
                int index = path == null ? -1 : path.LastIndexOf('\\');
                return index > 0 ? path.Substring(0, index) : AppContext.BaseDirectory;
            }
        }

        /// <summary>带子命令拉起自己，返回子进程（可能为 null）。</summary>
        public static Process Start(params string[] args)
        {
            var info = new ProcessStartInfo(ExecutablePath)
            {
                UseShellExecute = false,
                WorkingDirectory = Directory,
            };

            if (args != null)
            {
                foreach (string argument in args)
                {
                    info.ArgumentList.Add(argument);
                }
            }

            return Process.Start(info);
        }
    }
}

