/* Steam Achievement Manager — 账号概览（本文件为新增代码）
 *
 * 8.20.0：一台机器上 Steam 往往登录过好几个账号（userdata 下每个短 ID 一个目录）。
 * 这里把它们列清楚：哪个账号、库里有多少游戏记录、多大、最近什么时候动过，
 * 并且能从 loginusers.vdf 里对上账号名与 64 位 ID。
 *
 * 能做的：看清每个账号的数据、打开目录、复制 ID。
 * 做不到的（这里如实说明，不假装能做）：切换「正在解锁的那个账号」必须去 Steam 客户端里换号登录——
 * 解锁走的是客户端当前登录身份，程序这边改不了。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class AccountsForm : Form
    {
        private readonly ThemedDataGridView _grid;
        private readonly Label _status;
        private readonly List<AccountRow> _rows = new();

        public AccountsForm()
        {
            var form = ToolKit.Form(Lang.T("tools.accounts.title"), 760, 480);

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

            Controls.Add(ToolKit.Label(Lang.T("tools.accounts.subtitle"), 20, 14, 720, 32, true));

            _grid = ToolKit.Grid(20, 52, 720, 340);
            ToolKit.Columns(
                _grid,
                ("account", Lang.T("tools.accounts.colAccount"), 26),
                ("games", Lang.T("tools.accounts.colGames"), 14),
                ("stats", Lang.T("tools.accounts.colStats"), 14),
                ("size", Lang.T("tools.accounts.colSize"), 14),
                ("modified", Lang.T("tools.accounts.colModified"), 22));
            Controls.Add(_grid);

            _status = ToolKit.Label("", 20, 400, 720, 32, true);
            Controls.Add(_status);

            var open = ToolKit.Button(Lang.T("tools.accounts.openFolder"), 20, 428, 160, 36, true);
            open.Click += (sender, e) => OpenSelected();
            Controls.Add(open);

            var copy = ToolKit.Button(Lang.T("batch.menuCopyId"), 190, 428, 130, 36);
            copy.Click += (sender, e) => CopySelected();
            Controls.Add(copy);

            var refresh = ToolKit.Button(Lang.T("common.refresh"), 330, 428, 120, 36);
            refresh.Click += (sender, e) => Reload();
            Controls.Add(refresh);

            var close = ToolKit.Button(Lang.T("idle.close"), 640, 428, 100, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) => Reload();
        }

        private void Reload()
        {
            _rows.Clear();
            _grid.Rows.Clear();

            string steam = SteamLibrary.GetInstallPath();
            if (string.IsNullOrEmpty(steam) == true)
            {
                _status.Text = Lang.T("tools.reconcile.noSteam");
                return;
            }

            var names = ReadLoginUsers(steam);
            string userdata = Path.Combine(steam, "userdata");
            if (Directory.Exists(userdata) == false)
            {
                _status.Text = Lang.T("tools.accounts.none");
                return;
            }

            foreach (string directory in Directory.GetDirectories(userdata))
            {
                string folder = Path.GetFileName(directory);
                if (long.TryParse(folder, NumberStyles.Integer, CultureInfo.InvariantCulture, out long accountId) == false)
                {
                    continue;
                }

                var row = new AccountRow
                {
                    Directory = directory,
                    Folder = folder,
                    AccountId = accountId,
                    Name = names.TryGetValue(accountId, out string name) == true ? name : null,
                };

                try
                {
                    string localConfig = Path.Combine(directory, "config", "localconfig.vdf");
                    if (File.Exists(localConfig) == true)
                    {
                        row.Games = SteamLibrary.ParseLocalConfigApps(localConfig).Count;
                        row.Modified = File.GetLastWriteTime(localConfig);
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    // 新版本 Steam 把成就缓存放在 userdata\<id>\querycache\achievements\*.cmsg，
                    // 老版本才是 stats\*.bin；两处都数，谁有算谁，免得永远显示 0。
                    string achievements = Path.Combine(directory, "querycache", "achievements");
                    if (Directory.Exists(achievements) == true)
                    {
                        row.Stats = Directory.GetFiles(achievements, "achievements_*_user_achievements_*.cachedmsg").Length;
                        if (row.Stats == 0)
                        {
                            row.Stats = Directory.GetFiles(achievements, "*user_achievements*").Length;
                        }
                    }

                    if (row.Stats == 0)
                    {
                        string legacy = Path.Combine(directory, "stats");
                        if (Directory.Exists(legacy) == true)
                        {
                            row.Stats = Directory.GetFiles(legacy).Length;
                        }
                    }
                }
                catch (Exception)
                {
                }

                row.SizeMb = (int)Math.Round(FolderSize(directory) / 1024d / 1024d);
                _rows.Add(row);
            }

            foreach (AccountRow row in _rows.OrderByDescending(row => row.Modified))
            {
                _grid.Rows.Add(
                    (row.Name ?? "-") + " · " + row.Folder,
                    row.Games.ToString(CultureInfo.InvariantCulture),
                    row.Stats.ToString(CultureInfo.InvariantCulture),
                    row.SizeMb.ToString(CultureInfo.InvariantCulture) + " MB",
                    row.Modified == default ? "-" : row.Modified.ToString("yyyy-MM-dd HH:mm"));
            }

            _status.Text = Lang.T("tools.accounts.summary", _rows.Count);
        }

        /// <summary>loginusers.vdf 里把短 ID 换成账号名（没登录过的账号在这里查不到）。</summary>
        private static Dictionary<long, string> ReadLoginUsers(string steam)
        {
            var map = new Dictionary<long, string>();
            try
            {
                string file = Path.Combine(steam, "config", "loginusers.vdf");
                if (File.Exists(file) == false)
                {
                    return map;
                }

                string text = File.ReadAllText(file);
                foreach (Match block in Regex.Matches(text, "\"(\\d{17})\"\\s*\\{(.*?)\\}", RegexOptions.Singleline))
                {
                    long id = long.Parse(block.Groups[1].Value, CultureInfo.InvariantCulture) - 76561197960265728L;
                    Match name = Regex.Match(block.Groups[2].Value, "\"AccountName\"\\s*\"([^\"]+)\"");
                    if (name.Success == true && id > 0)
                    {
                        map[id] = name.Groups[1].Value;
                    }
                }
            }
            catch (Exception)
            {
            }

            return map;
        }

        private static long FolderSize(string directory)
        {
            long total = 0;
            try
            {
                foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        total += new FileInfo(file).Length;
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }

            return total;
        }

        private AccountRow Selected()
        {
            if (_grid.CurrentRow == null)
            {
                return null;
            }

            int index = _grid.CurrentRow.Index;
            var ordered = _rows.OrderByDescending(row => row.Modified).ToList();
            return index >= 0 && index < ordered.Count ? ordered[index] : null;
        }

        private void OpenSelected()
        {
            AccountRow row = Selected();
            if (row == null)
            {
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = row.Directory,
                    UseShellExecute = true,
                });
            }
            catch (Exception)
            {
            }
        }

        private void CopySelected()
        {
            AccountRow row = Selected();
            if (row == null)
            {
                return;
            }

            try
            {
                // 64 位 SteamID = 76561197960265728 + 账号短 ID
                long steamId64 = 76561197960265728L + row.AccountId;
                Clipboard.SetText(steamId64.ToString(CultureInfo.InvariantCulture));
                _status.Text = Lang.T("idle.copied") + " " + steamId64.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
            }
        }

        private sealed class AccountRow
        {
            public string Directory;
            public string Folder;
            public long AccountId;
            public string Name;
            public int Games;
            public int Stats;
            public int SizeMb;
            public DateTime Modified;
        }
    }
}
