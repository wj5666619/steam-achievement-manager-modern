/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SAM.UI
{
    /// <summary>
    /// 统一诊断日志：%LOCALAPPDATA%\SAM-Modern\logs\app-yyyyMMdd.log，按天分文件、单文件满 2 MB 分段、
    /// 只留 7 天。出错时界面上仍然只有一句人话，但排查要的东西都在这个文件里。
    /// 全程吞异常——日志本身不能把程序搞崩。
    /// </summary>
    public static class Log
    {
        /// <summary>单个日志文件的上限；挂时长/常驻程序一跑几天，不封顶会涨成几十 MB。</summary>
        private const long MaxBytes = 2 * 1024 * 1024;

        /// <summary>同一天最多留 3 个历史分段（app-yyyyMMdd.1.log … .3.log）。</summary>
        private const int MaxSegments = 3;

        /// <summary>清理间隔：常驻进程也要隔一阵子再扫，而不是只在进程第一次写日志时扫一次。</summary>
        private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(30);

        /// <summary>日志目录整体上限，超了从最旧的删起。</summary>
        private const long MaxTotalBytes = 40L * 1024 * 1024;

        private static readonly object Gate = new object();
        private static DateTime _lastCleanup = DateTime.MinValue;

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

                    string text = builder.ToString();
                    string file = CurrentFile;
                    try
                    {
                        Rotate(file, Encoding.UTF8.GetByteCount(text));
                    }
                    catch (Exception)
                    {
                    }

                    File.AppendAllText(file, text, new UTF8Encoding(false));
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

        /// <summary>分段文件名：app-20261223.log → app-20261223.1.log / .2.log / .3.log。</summary>
        public static string SegmentFile(string file, int segment)
        {
            string directory = Path.GetDirectoryName(file) ?? string.Empty;
            string name = Path.GetFileNameWithoutExtension(file);
            return Path.Combine(directory, name + "." + segment.ToString(CultureInfo.InvariantCulture) + ".log");
        }

        /// <summary>
        /// 当前文件快满了就把整摞历史往后挪一位（.3 丢、.2→.3、.1→.2、当天→.1），
        /// 这样常驻进程跑一整天也不会写出一个几十 MB 的大文件。
        /// </summary>
        internal static void Rotate(string file, long incoming)
        {
            long size = 0;
            try
            {
                var info = new FileInfo(file);
                if (info.Exists == true)
                {
                    size = info.Length;
                }
            }
            catch (Exception)
            {
            }

            if (size + incoming <= MaxBytes)
            {
                return;
            }

            string oldest = SegmentFile(file, MaxSegments);
            if (File.Exists(oldest) == true)
            {
                File.Delete(oldest);
            }

            for (int segment = MaxSegments - 1; segment >= 1; segment--)
            {
                string from = SegmentFile(file, segment);
                if (File.Exists(from) == true)
                {
                    File.Move(from, SegmentFile(file, segment + 1), true);
                }
            }

            if (File.Exists(file) == true)
            {
                File.Move(file, SegmentFile(file, 1), true);
            }
        }

        /// <summary>
        /// 隔一阵子扫一遍日志目录：删掉 7 天前的，再按总大小从最旧的删到 40 MB 以内。
        /// 常驻进程（挂时长缩到托盘）以前只在进程第一次写日志时扫一次，所以老文件永远留着——
        /// 这就是「日志从不轮转」的根因。
        /// </summary>
        private static void Cleanup()
        {
            DateTime now = DateTime.Now;
            if (now - _lastCleanup < CleanupInterval)
            {
                return;
            }

            _lastCleanup = now;
            try
            {
                string directory = Directory;
                DateTime limit = now.AddDays(-7);
                var files = new List<FileInfo>();
                foreach (string file in System.IO.Directory.GetFiles(directory, "app-*.log"))
                {
                    var info = new FileInfo(file);
                    if (info.LastWriteTime < limit)
                    {
                        try
                        {
                            info.Delete();
                        }
                        catch (Exception)
                        {
                        }

                        continue;
                    }

                    files.Add(info);
                }

                long total = 0;
                foreach (FileInfo info in files)
                {
                    total += info.Length;
                }

                if (total <= MaxTotalBytes)
                {
                    return;
                }

                files.Sort((left, right) => left.LastWriteTimeUtc.CompareTo(right.LastWriteTimeUtc));
                foreach (FileInfo info in files)
                {
                    if (total <= MaxTotalBytes)
                    {
                        break;
                    }

                    try
                    {
                        total -= info.Length;
                        info.Delete();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
