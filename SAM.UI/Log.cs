/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SAM.UI
{
    /// <summary>
    /// 统一诊断日志：%LOCALAPPDATA%\SAM-Modern\logs\app-yyyyMMdd.log，按天分文件、只留 7 天。
    /// 出错时界面上仍然只有一句人话，但排查要的东西都在这个文件里。
    /// 全程吞异常——日志本身不能把程序搞崩。
    /// </summary>
    public static class Log
    {
        private static readonly object Gate = new object();
        private static bool _cleaned;

        /// <summary>日志目录（不存在则创建）。</summary>
        public static string Directory
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string path = Path.Combine(root, "SAM-Modern", "logs");
                try
                {
                    if (System.IO.Directory.Exists(path) == false)
                    {
                        System.IO.Directory.CreateDirectory(path);
                    }
                }
                catch (Exception)
                {
                }

                return path;
            }
        }

        /// <summary>今天的日志文件路径。</summary>
        public static string CurrentFile
        {
            get
            {
                string name = "app-" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log";
                return Path.Combine(Directory, name);
            }
        }

        /// <summary>写一行；scope 用短词（update / batch / scan / app），方便 grep。</summary>
        public static void Write(string scope, string message, Exception error = null)
        {
            try
            {
                var builder = new StringBuilder();
                builder.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
                builder.Append(" [").Append(scope ?? "app").Append("] ");
                builder.Append(message ?? string.Empty);

                if (error != null)
                {
                    builder.AppendLine();
                    builder.Append(error.GetType().FullName).Append(": ").Append(error.Message);
                    builder.AppendLine();
                    builder.Append(error.StackTrace);
                }

                builder.AppendLine();

                lock (Gate)
                {
                    Cleanup();
                    File.AppendAllText(CurrentFile, builder.ToString(), new UTF8Encoding(false));
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>把进程里所有"没人接"的异常也接到日志上（界面照旧弹窗，另外留证据）。</summary>
        public static void AttachGlobalHandlers()
        {
            try
            {
                System.Windows.Forms.Application.ThreadException += (sender, args) =>
                    Write("ui", "未处理的界面异常", args.Exception);

                AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
                    Write("app", "未处理的后台异常", args.ExceptionObject as Exception);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>每次写之前顺手扫一遍，删掉 7 天前的日志（一天只扫一次够了）。</summary>
        private static void Cleanup()
        {
            if (_cleaned == true)
            {
                return;
            }

            _cleaned = true;
            try
            {
                DateTime limit = DateTime.Now.AddDays(-7);
                foreach (string file in System.IO.Directory.GetFiles(Directory, "app-*.log"))
                {
                    if (File.GetLastWriteTime(file) < limit)
                    {
                        File.Delete(file);
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
