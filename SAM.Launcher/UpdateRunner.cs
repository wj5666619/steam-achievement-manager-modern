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
            string[] urls = SAM.UI.UpdateService.PickDownloads(info, domestic);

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
                info.Sha256);

            if (quiet == false)
            {
                Console.WriteLine();
            }

            if (ok == false)
            {
                return 2;
            }

            string staged = SAM.UI.UpdateService.ExtractExe(pack, staging);
            if (string.IsNullOrEmpty(staged) == true)
            {
                return 2;
            }

            string exe = SAM.UI.Self.ExecutablePath;

            try
            {
                string backup = exe + ".old";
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
                    File.Move(backup, exe);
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

            try
            {
                Process.Start(new ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(exe),
                });
            }
            catch (Exception)
            {
            }

            return 0;
        }
    }
}
