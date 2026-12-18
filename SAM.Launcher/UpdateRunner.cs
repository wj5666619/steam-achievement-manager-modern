/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace SAM.Launcher
{
    /// <summary>
    /// 命令行与界面共用的「检查 → 下载 → 就地替换 → 重启」全流程。
    /// <c>SAM.exe update</c> 走这里；启动器左下角按钮也复用同一套服务。
    /// 8.9.0 起：记住上次成功的源、替换后自检，起不来就回滚到旧 exe。
    /// </summary>
    public static class UpdateRunner
    {
        /// <summary>返回值：0 = 已是最新或已更新，1 = 检查失败，2 = 下载失败，3 = 安装失败。</summary>
        public static int Run(bool quiet = true)
        {
            if (quiet == false)
            {
                // 命令行调用：先接上父进程控制台，否则 WinExe 的 Console.WriteLine 全丢
                SAM.UI.CliConsole.Enable();
            }

            void Say(string text)
            {
                if (quiet == false)
                {
                    Console.WriteLine(text);
                }
            }

            SAM.UI.UpdateInfo info = SAM.UI.UpdateService.Check();
            if (info == null || info.Version == null)
            {
                SAM.UI.Log.Write("update", "检查更新失败：所有源都没给出清单");
                return 1;
            }

            Version local = null;
            Version.TryParse(SAM.UI.Theme.FullVersion, out local);
            if (local != null && info.Version <= local)
            {
                Say(SAM.UI.Lang.T("update.cli.upToDate", SAM.UI.Theme.FullVersion));
                return 0;
            }

            Say(SAM.UI.Lang.T("update.cli.found", info.Version.ToString(3)));

            // 轻量版装的就该下轻量包（0.6 MB），别为了一个补丁去拉 41 MB 的完整包。
            bool lite = SAM.UI.UpdateService.IsLiteInstall(SAM.UI.Self.ExecutablePath);
            string suffix = lite == true ? "-win-x86-fd.zip" : "-win-x86.zip";

            string pack = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "SAM-Modern-" + info.Version.ToString(3) + suffix);
            string staging = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "staged");

            bool domestic = SAM.UI.Lang.Current == "zh-Hans";
            string[] urls = SAM.UI.UpdateService.PickDownloads(info, domestic, SAM.UI.AppSettings.UpdateSource, lite);

            // 轻量包的哈希与体积单独写在清单里；清单没写就别拿完整包的哈希去比对（必然对不上）。
            string sha256 = (lite == true && info.HasLite == true) ? info.Sha256Lite : info.Sha256;
            long expectBytes = (lite == true && info.HasLite == true) ? info.BytesLite : info.Bytes;

            // 分块下载时哪家镜像真的供上了数据，就把它记住，下次先问它。
            string usedUrl = null;
            bool ok = SAM.UI.UpdateService.DownloadFast(
                urls,
                pack,
                expectBytes,
                (got, size) =>
                {
                    if (quiet == false && size > 0)
                    {
                        Console.Write("\r  " + (got * 100L / size) + "%   ");
                    }
                },
                null,
                1800,
                sha256,
                url =>
                {
                    if (usedUrl == null)
                    {
                        usedUrl = url;
                    }
                });

            if (quiet == false)
            {
                Console.WriteLine();
            }

            if (ok == false)
            {
                SAM.UI.Log.Write("update", "下载失败：" + string.Join(" | ", urls));
                return 2;
            }

            if (string.IsNullOrWhiteSpace(usedUrl) == false)
            {
                try
                {
                    if (Uri.TryCreate(usedUrl, UriKind.Absolute, out Uri parsed) == true)
                    {
                        SAM.UI.AppSettings.UpdateSource = parsed.Host;
                        SAM.UI.AppSettings.Save();
                    }
                }
                catch (Exception)
                {
                }
            }

            string staged = SAM.UI.UpdateService.ExtractExe(pack, staging);
            if (string.IsNullOrEmpty(staged) == true || IsUsableExe(staged, lite) == false)
            {
                SAM.UI.Log.Write("update", "包内无可用 exe：" + pack);
                return 2;
            }

            string exe = SAM.UI.Self.ExecutablePath;
            string backup = exe + ".old";

            try
            {
                if (File.Exists(backup) == true)
                {
                    File.Delete(backup);
                }

                File.Move(exe, backup);

                try
                {
                    File.Move(staged, exe);
                }
                catch (Exception)
                {
                    Restore(backup, exe);
                    throw;
                }
            }
            catch (Exception error)
            {
                if (quiet == false)
                {
                    MessageBox.Show(error.Message, SAM.UI.Lang.T("update.failedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                SAM.UI.Log.Write("update", "安装失败，已回滚", error);
                return 3;
            }

            // 替换完先自检：大小不合理就别急着启动，直接把旧的换回来。
            if (IsUsableExe(exe, lite) == false)
            {
                Restore(backup, exe);
                Say(SAM.UI.Lang.T("update.cli.installFailedSize"));
                return 3;
            }

            if (StartUpdated(exe) == false)
            {
                Restore(backup, exe);
                Say(SAM.UI.Lang.T("update.cli.installFailedStart"));
                return 3;
            }

            Say(SAM.UI.Lang.T("update.cli.updated", info.Version.ToString(3)));
            return 0;
        }

        /// <summary>
        /// 新的 exe 至少要像个真的程序：完整包 46 MB、轻量包 1 MB，
        /// 所以下限按形态给（完整包 1 MB，轻量包 300 KB），解包失败常常只剩几 KB。
        /// </summary>
        private static bool IsUsableExe(string path, bool lite)
        {
            try
            {
                var file = new FileInfo(path);
                long floor = lite == true ? 300L * 1024 : 1024L * 1024;
                return file.Exists == true && file.Length > floor;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Restore(string backup, string exe)
        {
            try
            {
                if (File.Exists(backup) == false)
                {
                    return;
                }

                if (File.Exists(exe) == true)
                {
                    File.Delete(exe);
                }

                File.Move(backup, exe);
            }
            catch (Exception)
            {
                // 回滚失败时旧 exe 还以 .old 留在同目录，用户可以手动改名救回来
            }
        }

        private static bool StartUpdated(string exe)
        {
            try
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(exe),
                });
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
