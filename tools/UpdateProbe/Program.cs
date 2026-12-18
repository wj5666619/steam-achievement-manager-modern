using System;
using System.Diagnostics;
using System.IO;
using SAM.UI;

namespace UpdateProbe
{
    /// <summary>命令行小工具：只验证更新链路（清单 → 下载 → 解包），不碰界面、不替换自身。</summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string zip = Path.Combine(Path.GetTempPath(), "sam-probe", "update.zip");
            string staging = Path.Combine(Path.GetTempPath(), "sam-probe", "staged");

            var clock = Stopwatch.StartNew();

            UpdateInfo info = UpdateService.Check();
            Console.WriteLine("check: " + (info == null ? "null" : info.Version.ToString(3) + " tag=" + info.Tag) + "  (" + clock.ElapsedMilliseconds + " ms)");

            if (info == null)
            {
                return 1;
            }

            string[] urls = UpdateService.PickDownloads(info, true);
            Console.WriteLine("mirrors:");
            foreach (string url in urls)
            {
                Console.WriteLine("  " + url);
            }

            bool ok = false;
            string mode = args.Length > 0 ? args[0] : "check";

            if (mode == "fast")
            {
                clock.Restart();
                long lastPrint = 0;
                long started = 0;
                ok = UpdateService.DownloadFast(urls, zip, 0, (got, size) =>
                {
                    if (clock.ElapsedMilliseconds - lastPrint < 1000)
                    {
                        return;
                    }

                    lastPrint = clock.ElapsedMilliseconds;
                    if (started == 0)
                    {
                        started = clock.ElapsedMilliseconds;
                    }

                    double seconds = Math.Max(0.001, (clock.ElapsedMilliseconds - started) / 1000.0);
                    Console.WriteLine("  got " + got + " / " + size + "   " + Math.Round(got / 1024.0 / seconds, 0) + " KB/s");
                }, () => false, 1800);

                Console.WriteLine("fast: " + ok + "  (" + clock.ElapsedMilliseconds + " ms, " + (File.Exists(zip) ? new FileInfo(zip).Length : 0) + " bytes)");
            }
            else
            {
                foreach (string url in urls)
                {
                    long total = UpdateService.GetRemoteSize(url, 12);
                    Console.WriteLine("head: total=" + total + "  " + url);

                    clock.Restart();
                    long lastPrint = 0;

                    ok = UpdateService.Download(url, zip, total, (got, size) =>
                    {
                        if (clock.ElapsedMilliseconds - lastPrint < 500)
                        {
                            return;
                        }

                        lastPrint = clock.ElapsedMilliseconds;
                        Console.WriteLine("  got " + got + " / " + size);
                    }, () => false, 900);

                    Console.WriteLine("download: " + ok + "  (" + clock.ElapsedMilliseconds + " ms, " + (File.Exists(zip) ? new FileInfo(zip).Length : 0) + " bytes)");

                    if (ok == true)
                    {
                        break;
                    }
                }
            }

            if (ok == false)
            {
                return 2;
            }

            string exe = UpdateService.ExtractExe(zip, staging);
            Console.WriteLine("extract: " + (exe ?? "null"));

            if (string.IsNullOrEmpty(exe) == false)
            {
                var version = FileVersionInfo.GetVersionInfo(exe);
                Console.WriteLine("staged exe: " + new FileInfo(exe).Length + " bytes, FileVersion=" + version.FileVersion);
            }

            return string.IsNullOrEmpty(exe) == true ? 3 : 0;
        }
    }
}
