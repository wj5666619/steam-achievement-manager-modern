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
            SAM.UI.UpdateInfo info = SAM.UI.UpdateService.Check();
            if (info == null || info.Version == null)
            {
                return 1;
            }

            Version local = null;
            Version.TryParse(SAM.UI.Theme.FullVersion, out local);
            if (local != null && info.Version <= local)
            {
                return 0;
            }

            string pack = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "SAM-Modern-" + info.Version.ToString(3) + "-win-x86.zip");
            string staging = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "staged");

            bool domestic = SAM.UI.Lang.Current == "zh-Hans";
            string[] urls = SAM.UI.UpdateService.PickDownloads(info, domestic, SAM.UI.AppSettings.UpdateSource);

            // 分块下载时哪家镜像真的供上了数据，就把它记住，下次先问它。
            string usedUrl = null;
            bool ok = SAM.UI.UpdateService.DownloadFast(
                urls,
                pack,
                0,
                (got, size) =>
                {
                    if (quiet == false && size > 0)
                    {
                        Console.Write("\r  " + (got * 100L / size) + "%   ");
                    }
                },
                null,
                1800,
                info.Sha256,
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
            if (string.IsNullOrEmpty(staged) == true || IsUsableExe(staged) == false)
            {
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

                return 3;
            }

            // 替换完先自检：大小不合理就别急着启动，直接把旧的换回来。
            if (IsUsableExe(exe) == false)
            {
                Restore(backup, exe);
                return 3;
            }

            if (StartUpdated(exe) == false)
            {
                Restore(backup, exe);
                return 3;
            }

            return 0;
        }

        /// <summary>新的 exe 至少要比一个空壳大；解包失败常常只剩几 KB。</summary>
        private static bool IsUsableExe(string path)
        {
            try
            {
                var file = new FileInfo(path);
                return file.Exists == true && file.Length > 1L * 1024 * 1024;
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
