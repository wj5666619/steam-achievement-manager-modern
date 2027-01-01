/* Steam Achievement Manager — 备份中心（本文件为新增代码）
 *
 * 8.20.0：解锁前每款游戏都会写一份快照到 %LOCALAPPDATA%\SAM-Modern\backup\<appId>\，
 * 每款留最近 5 份。以前只能在批量窗口里对着某一行右键「还原最新」，现在集中列出来：
 * 哪个游戏、哪一刻、当时多少条已解锁，想还原哪一份点哪一份。
 *
 * 8.21.0：多了两件事 —— 快照带 session（见 Sessions.cs），于是能「撤销本次」；
 * 同一款游戏的两份快照可以「对比」，看新增解锁了哪些、被回滚了哪些。
 *
 * 还原本身不在这里做（一个进程只能连一款游戏），而是拉起 SAM.exe restore <appId> --from <文件>。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class BackupCenterForm : Form
    {
        private readonly ThemedDataGridView _grid;
        private readonly Label _status;
        private readonly RoundedButton _restore;
        private readonly RoundedButton _undo;
        private readonly RoundedButton _diff;
        private readonly RoundedButton _delete;
        private readonly RoundedButton _open;
        private readonly List<BackupRow> _rows = new();
        private List<BackupRow> _view = new();

        public BackupCenterForm()
        {
            var form = ToolKit.Form(Lang.T("tools.backup.title"), 780, 500);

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

            Controls.Add(ToolKit.Label(Lang.T("tools.backup.subtitle"), 20, 16, 740, 18, true));

            _grid = ToolKit.Grid(20, 44, 740, 356);
            ToolKit.Columns(
                _grid,
                ("game", Lang.T("tools.backup.colGame"), 40),
                ("time", Lang.T("tools.backup.colTime"), 22),
                ("unlocked", Lang.T("tools.backup.colUnlocked"), 12),
                ("session", Lang.T("tools.backup.colSession"), 18),
                ("file", Lang.T("tools.backup.colFile"), 14));
            _grid.SelectionChanged += (sender, e) => UpdateButtons();
            Controls.Add(_grid);

            _status = ToolKit.Label("", 20, 406, 740, 18, true);
            Controls.Add(_status);

            _restore = ToolKit.Button(Lang.T("tools.backup.restore"), 20, 432, 130, 38, true);
            _restore.Click += async (sender, e) => await RestoreAsync();
            Controls.Add(_restore);

            _undo = ToolKit.Button(Lang.T("tools.backup.undoSession"), 156, 432, 140, 38);
            _undo.Click += (sender, e) => OpenUndo();
            Controls.Add(_undo);

            _diff = ToolKit.Button(Lang.T("tools.backup.diff"), 302, 432, 100, 38);
            _diff.Click += (sender, e) => OpenDiff();
            Controls.Add(_diff);

            _delete = ToolKit.Button(Lang.T("tools.backup.delete"), 408, 432, 100, 38);
            _delete.Click += (sender, e) => DeleteSelected();
            Controls.Add(_delete);

            _open = ToolKit.Button(Lang.T("tools.backup.openFolder"), 514, 432, 130, 38);
            _open.Click += (sender, e) => OpenFolder();
            Controls.Add(_open);

            var close = ToolKit.Button(Lang.T("idle.close"), 660, 432, 100, 38);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) => Reload();
        }

        private void Reload()
        {
            _rows.Clear();
            _grid.Rows.Clear();

            string root = StateBackupDirectory();
            var names = new Dictionary<uint, string>();
            string steam = SteamLibrary.GetInstallPath();
            if (string.IsNullOrEmpty(steam) == false)
            {
                names = SteamLibrary.CollectLocalNames(steam);
            }

            if (Directory.Exists(root) == true)
            {
                foreach (string directory in Directory.EnumerateDirectories(root))
                {
                    if (uint.TryParse(Path.GetFileName(directory), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == false)
                    {
                        continue;
                    }

                    foreach (string file in Directory.EnumerateFiles(directory, "*.json"))
                    {
                        var snapshot = TryLoad(file);
                        if (snapshot == null)
                        {
                            continue;
                        }

                        var states = snapshot.Achievements ?? new List<SnapshotEntry>();
                        _rows.Add(new BackupRow
                        {
                            AppId = appId,
                            Name = names.TryGetValue(appId, out string name) == true ? name : appId.ToString(CultureInfo.InvariantCulture),
                            File = file,
                            Stamp = File.GetLastWriteTime(file),
                            Unlocked = states.Count(entry => entry != null && entry.Unlocked == true),
                            Total = states.Count,
                            SavedAt = snapshot.SavedAt,
                            Session = snapshot.Session,
                        });
                    }
                }
            }

            _view = _rows.OrderByDescending(row => row.Stamp).ToList();
            foreach (BackupRow row in _view)
            {
                // 名字查不到时 Name 就等于 AppID，界面上别再拼成「719200 · 719200」
                string label = row.Name;
                string appIdText = row.AppId.ToString(CultureInfo.InvariantCulture);
                if (row.Name != appIdText)
                {
                    label = row.Name + " · " + appIdText;
                }

                _grid.Rows.Add(
                    label,
                    row.Stamp.ToString("yyyy-MM-dd HH:mm"),
                    row.Unlocked.ToString(CultureInfo.InvariantCulture) + "/" + row.Total.ToString(CultureInfo.InvariantCulture),
                    string.IsNullOrEmpty(row.Session) == true ? "—" : row.Session,
                    Path.GetFileName(row.File));
            }

            _status.Text = Lang.T("tools.backup.summary", _rows.Count, _rows.Select(row => row.AppId).Distinct().Count());
            UpdateButtons();
        }

        private static AchievementSnapshotFile TryLoad(string file)
        {
            try
            {
                return System.Text.Json.JsonSerializer.Deserialize<AchievementSnapshotFile>(File.ReadAllText(file));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>与 SAM.Game 的 StateBackup 同一个目录（这里不引用 SAM.Game，避免反向依赖）。</summary>
        private static string StateBackupDirectory()
        {
            return Path.Combine(AppPaths.DataDirectory, "backup");
        }

        private BackupRow Selected()
        {
            if (_grid.CurrentRow == null)
            {
                return null;
            }

            int index = _grid.CurrentRow.Index;
            return index >= 0 && index < _view.Count ? _view[index] : null;
        }

        private void UpdateButtons()
        {
            bool has = Selected() != null;
            _restore.Enabled = has;
            _delete.Enabled = has;
            _undo.Enabled = true;
            _diff.Enabled = has;
        }

        private async System.Threading.Tasks.Task RestoreAsync()
        {
            BackupRow row = Selected();
            if (row == null)
            {
                return;
            }

            var answer = MessageBox.Show(
                this,
                Lang.T("tools.backup.restoreConfirm", row.Name, row.Stamp.ToString("yyyy-MM-dd HH:mm")),
                Lang.T("tools.backup.restore"),
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.OK)
            {
                return;
            }

            _status.Text = Lang.T("tools.backup.restoring", row.Name);

            bool ok = ToolKit.RunSelf(Self.RestoreCommand,
                row.AppId.ToString(CultureInfo.InvariantCulture),
                "--from",
                row.File);

            await System.Threading.Tasks.Task.Delay(400);
            _status.Text = ok == true
                ? Lang.T("tools.backup.restoreStarted", row.Name)
                : Lang.T("tools.backup.restoreFailed", row.Name);
        }

        private void DeleteSelected()
        {
            BackupRow row = Selected();
            if (row == null)
            {
                return;
            }

            var answer = MessageBox.Show(
                this,
                Lang.T("tools.backup.deleteConfirm", Path.GetFileName(row.File)),
                Lang.T("tools.backup.delete"),
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);
            if (answer != DialogResult.OK)
            {
                return;
            }

            try
            {
                File.Delete(row.File);
            }
            catch (Exception e)
            {
                MessageBox.Show(this, e.Message, Lang.T("common.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            Reload();
        }

        private void OpenFolder()
        {
            try
            {
                string root = StateBackupDirectory();
                Directory.CreateDirectory(root);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = root,
                    UseShellExecute = true,
                });
            }
            catch (Exception)
            {
            }
        }

        /// <summary>8.21.0：跳到「撤销本次」。</summary>
        private void OpenUndo()
        {
            using var form = new UndoForm();
            form.ShowDialog(this);
            Reload();
        }

        /// <summary>8.21.0：对比这款游戏的两份快照。</summary>
        private void OpenDiff()
        {
            BackupRow row = Selected();
            if (row == null)
            {
                return;
            }

            using var form = new DiffForm(row.AppId);
            form.ShowDialog(this);
        }

        private sealed class BackupRow
        {
            public uint AppId;
            public string Name;
            public string File;
            public DateTime Stamp;
            public int Unlocked;
            public int Total;
            public string SavedAt;
            public string Session;
        }

        /// <summary>快照文件结构（与 SAM.Game 的 StateBackup 一致，属性名就是 JSON 名：PascalCase）。</summary>
        private sealed class AchievementSnapshotFile
        {
            public long AppId { get; set; }

            public string SavedAt { get; set; }

            public string Session { get; set; }

            public List<SnapshotEntry> Achievements { get; set; } = new();
        }

        private sealed class SnapshotEntry
        {
            public string Id { get; set; }

            public bool Unlocked { get; set; }
        }
    }
}
