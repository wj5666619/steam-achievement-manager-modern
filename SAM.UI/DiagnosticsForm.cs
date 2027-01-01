/* Steam Achievement Manager — 应用内诊断（本文件为新增代码）
 *
 * 8.20.0：出问题时用户手里只有一句「扫不出来」。这页一次性收集：
 *   版本 / 系统 / Steam 路径与进程 / 库四路来源计数 / 上次扫描快照 / 扫描缓存条数 /
 *   设置项是否配了（只报「已配置」，不打印 Key 与 Webhook 明文）/ 日志尾部 40 行，
 * 生成一段文本直接复制发群里。
 *
 * 原则：绝不把真实游戏名、SteamID、API Key 写进这份文本。
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class DiagnosticsForm : Form
    {
        private readonly TextBox _output;
        private readonly Label _status;

        public DiagnosticsForm()
        {
            var form = ToolKit.Form(Lang.T("tools.diag.title"), 760, 560);

            Text = form.Text;
            ClientSize = form.ClientSize;
            BackColor = form.BackColor;
            ForeColor = form.ForeColor;
            Font = form.Font;
            FormBorderStyle = form.FormBorderStyle;
            MaximizeBox = form.MaximizeBox;
            MinimizeBox = form.MinimizeBox;
            StartPosition = form.StartPosition;
            ShowInTaskbar = form.ShowInTaskbar;
            Icon = form.Icon;
            Theme.EnableDarkFrame(this);

            Controls.Add(ToolKit.Label(Lang.T("tools.diag.subtitle"), 20, 14, 720, 18, true));

            _output = new TextBox
            {
                Bounds = new Rectangle(20, 40, 720, 420),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                HideSelection = true,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f),
            };
            Controls.Add(_output);

            _status = ToolKit.Label("", 20, 468, 720, 18, true);
            Controls.Add(_status);

            var collect = ToolKit.Button(Lang.T("tools.diag.collect"), 20, 496, 140, 38, true);
            collect.Click += (sender, e) => Collect();
            Controls.Add(collect);

            var copy = ToolKit.Button(Lang.T("tools.diag.copy"), 170, 496, 140, 38);
            copy.Click += (sender, e) => Copy();
            Controls.Add(copy);

            var save = ToolKit.Button(Lang.T("tools.diag.save"), 320, 496, 160, 38);
            save.Click += (sender, e) => Save();
            Controls.Add(save);

            var close = ToolKit.Button(Lang.T("idle.close"), 640, 496, 100, 38);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) => Collect();
        }

        private void Collect()
        {
            var builder = new StringBuilder();
            builder.AppendLine("SAM-Modern diagnostics · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            builder.AppendLine("version\t" + Theme.TitleVersion);
            builder.AppendLine("exe\t" + Path.GetFileName(Self.ExecutablePath));
            builder.AppendLine("os\t" + Environment.OSVersion.VersionString + " (" + (Environment.Is64BitOperatingSystem == true ? "x64" : "x86") + ")");
            builder.AppendLine("runtime\t" + Environment.Version);
            builder.AppendLine("cpus\t" + Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine();

            // Steam 本体
            string steam = SteamLibrary.GetInstallPath();
            builder.AppendLine("steam.path\t" + (string.IsNullOrEmpty(steam) == true ? "(not found)" : steam));
            builder.AppendLine("steam.running\t" + (Process.GetProcessesByName("steam").Length > 0 ? "yes" : "no"));

            if (string.IsNullOrEmpty(steam) == false)
            {
                try
                {
                    SteamLibrary.Breakdown breakdown = SteamLibrary.GetBreakdown(steam, true);
                    builder.AppendLine("lib.cache\t" + breakdown.LibraryCache.Count.ToString(CultureInfo.InvariantCulture));
                    builder.AppendLine("lib.localconfig\t" + breakdown.LocalConfig.Count.ToString(CultureInfo.InvariantCulture));
                    builder.AppendLine("lib.manifest\t" + breakdown.Manifest.Count.ToString(CultureInfo.InvariantCulture));
                    builder.AppendLine("lib.stats\t" + breakdown.StatsSchema.Count.ToString(CultureInfo.InvariantCulture));
                    builder.AppendLine("lib.registry\t" + breakdown.Registry.Count.ToString(CultureInfo.InvariantCulture));
                    builder.AppendLine("lib.candidates\t" + breakdown.Candidates.Count.ToString(CultureInfo.InvariantCulture));
                }
                catch (Exception e)
                {
                    builder.AppendLine("lib.error\t" + e.GetType().Name);
                }

                try
                {
                    string[] accounts = Directory.Exists(Path.Combine(steam, "userdata")) == true
                        ? Directory.GetDirectories(Path.Combine(steam, "userdata"))
                        : Array.Empty<string>();
                    builder.AppendLine("userdata.accounts\t" + accounts.Length.ToString(CultureInfo.InvariantCulture));
                }
                catch (Exception)
                {
                }

                // 家庭共享探针（8.20.0）：Steam 客户端不在本地 VDF 里留共享标记，
                // 这里把两个候选字段的出现次数报出来，方便以后确认有没有可用的侧路。
                try
                {
                    builder.AppendLine("probe.sharedLicense\t" + CountKey(FindAccountLocalConfig(steam), "SharedLicense").ToString(CultureInfo.InvariantCulture));
                    builder.AppendLine("probe.authorizedDevice\t" + CountKey(Path.Combine(steam, "config", "config.vdf"), "AuthorizedDevice").ToString(CultureInfo.InvariantCulture));
                }
                catch (Exception)
                {
                }
            }

            builder.AppendLine();

            // 本程序的本地数据（只报条数与路径，不报内容）
            var cached = ScanCache.Load();
            builder.AppendLine("scancache.entries\t" + cached.Count.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("scancache.completed\t" + ScanCache.LoadCompleted().Count.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("data.dir\t" + AppPaths.DataDirectory);
            builder.AppendLine("data.source\t" + AppPaths.Source);
            builder.AppendLine("logs.dir\t" + Log.Directory);
            builder.AppendLine("settings.webhook\t" + (Webhook.Enabled == true ? "configured" : "off"));
            builder.AppendLine("settings.apikey\t" + (string.IsNullOrWhiteSpace(AppSettings.SteamApiKey) == true ? "off" : "configured"));
            builder.AppendLine("settings.idleGoal\t" + AppSettings.IdleDailyGoalMinutes.ToString(CultureInfo.InvariantCulture) + " min");
            builder.AppendLine();

            // 日志尾部
            builder.AppendLine("---- log tail ----");
            foreach (string line in Tail(CurrentLogFile(), 40))
            {
                builder.AppendLine(line);
            }

            _output.Text = builder.ToString().Replace("\n", "\r\n");
            _output.SelectionStart = 0;
            _output.SelectionLength = 0;
            _status.Text = Lang.T("tools.diag.done");
        }

        private static string CurrentLogFile()
        {
            try
            {
                return Log.CurrentFile;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static List<string> Tail(string file, int count)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(file) == true || File.Exists(file) == false)
            {
                return lines;
            }

            try
            {
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                var all = new List<string>();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    all.Add(line);
                    if (all.Count > count * 4)
                    {
                        all.RemoveRange(0, all.Count - count * 2);
                    }
                }

                lines.AddRange(all.Skip(Math.Max(0, all.Count - count)));
            }
            catch (Exception)
            {
            }

            return lines;
        }

        private void Copy()
        {
            try
            {
                Clipboard.SetText(_output.Text);
                _status.Text = Lang.T("tools.diag.copied");
            }
            catch (Exception)
            {
            }
        }

        private void Save()
        {
            try
            {
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "sam-diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
                File.WriteAllText(path, _output.Text, new UTF8Encoding(false));
                _status.Text = Lang.T("tools.diag.saved", path);
            }
            catch (Exception e)
            {
                _status.Text = e.Message;
            }
        }

        private static string FindAccountLocalConfig(string steam)
        {
            try
            {
                string userdata = Path.Combine(steam, "userdata");
                if (Directory.Exists(userdata) == false)
                {
                    return null;
                }

                foreach (string dir in Directory.GetDirectories(userdata))
                {
                    string candidate = Path.Combine(dir, "config", "localconfig.vdf");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
            catch (Exception)
            {
            }

            return null;
        }

        private static int CountKey(string path, string key)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || File.Exists(path) == false)
                {
                    return 0;
                }

                return Regex.Matches(File.ReadAllText(path), "\"" + Regex.Escape(key) + "\"").Count;
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }
}
