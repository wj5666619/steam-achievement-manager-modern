/* Steam Achievement Manager — 快照对比（8.21.0 新增）
 *
 * 选两份快照，列出「这次多了哪些解锁 / 被回滚了哪些」，用来核对一次操作到底干了什么。
 * 快照里只存「成就 ID + 当时是否解锁」，所以这里也只按 ID 比，名字去 schema 缓存里找。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class DiffForm : Form
    {
        private readonly ThemedDataGridView _grid;
        private readonly Label _summary;
        private readonly ComboBox _left;
        private readonly ComboBox _right;
        private readonly RoundedButton _only;
        private readonly List<SnapshotInfo> _snapshots;
        private bool _changesOnly = true;
        private Dictionary<string, string> _names;

        public DiffForm(uint appId)
        {
            var form = ToolKit.Form(Lang.T("tools.diff.title"), 720, 520);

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

            _snapshots = Sessions.LoadAll()
                .Where(item => item.AppId == appId)
                .OrderByDescending(item => item.Stamp)
                .ToList();

            Controls.Add(ToolKit.Label(Lang.T("tools.diff.subtitle"), 20, 14, 680, 18, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.diff.left"), 20, 38, 300, 16, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.diff.right"), 360, 38, 300, 16, true));

            _left = Combo(20, 58, 300);
            _right = Combo(360, 58, 300);
            Controls.Add(_left);
            Controls.Add(_right);

            foreach (SnapshotInfo snapshot in _snapshots)
            {
                string label = snapshot.Stamp.ToString("yyyy-MM-dd HH:mm:ss") + "  ·  " +
                               snapshot.Unlocked.ToString(CultureInfo.InvariantCulture) + "/" +
                               snapshot.Total.ToString(CultureInfo.InvariantCulture);
                _left.Items.Add(label);
                _right.Items.Add(label);
            }

            // 左 = 旧的那份，右 = 新的那份
            if (_left.Items.Count > 0)
            {
                _right.SelectedIndex = 0;
                _left.SelectedIndex = _left.Items.Count > 1 ? 1 : 0;
            }

            _left.SelectedIndexChanged += (sender, e) => Compare();
            _right.SelectedIndexChanged += (sender, e) => Compare();

            _grid = ToolKit.Grid(20, 94, 680, 360);
            ToolKit.Columns(
                _grid,
                ("id", Lang.T("tools.diff.colId"), 30),
                ("name", Lang.T("tools.diff.colName"), 40),
                ("from", Lang.T("tools.diff.colFrom"), 12),
                ("to", Lang.T("tools.diff.colTo"), 12),
                ("kind", Lang.T("tools.diff.colKind"), 16));
            Controls.Add(_grid);

            _summary = ToolKit.Label("", 20, 462, 680, 18, true);
            Controls.Add(_summary);

            _only = ToolKit.Button(Lang.T("tools.diff.onlyChanges"), 20, 486, 150, 30);
            _only.Click += (sender, e) =>
            {
                _changesOnly = _changesOnly == false;
                Compare();
            };
            Controls.Add(_only);

            var close = ToolKit.Button(Lang.T("idle.close"), 620, 486, 80, 30, true);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) => Compare();
        }

        private ComboBox Combo(int x, int y, int width)
        {
            return new ComboBox
            {
                Bounds = new Rectangle(x, y, width, 28),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
            };
        }

        private void Compare()
        {
            _grid.Rows.Clear();
            if (_snapshots.Count == 0)
            {
                _summary.Text = Lang.T("tools.diff.needTwo");
                return;
            }

            SnapshotInfo left = Pick(_left.SelectedIndex);
            SnapshotInfo right = Pick(_right.SelectedIndex);
            if (left == null || right == null)
            {
                return;
            }

            Dictionary<string, bool> before = Sessions.LoadStates(left.File);
            Dictionary<string, bool> after = Sessions.LoadStates(right.File);
            _names ??= AchievementNames();

            int added = 0;
            int rolledBack = 0;
            int same = 0;

            foreach (string id in after.Keys.OrderBy(key => key, StringComparer.Ordinal))
            {
                before.TryGetValue(id, out bool was);
                bool now = after[id];
                if (was == now)
                {
                    same++;
                    if (_changesOnly == true)
                    {
                        continue;
                    }
                }
                else if (now == true)
                {
                    added++;
                }
                else
                {
                    rolledBack++;
                }

                string kindText = was == now
                    ? Lang.T("tools.diff.same")
                    : now == true ? Lang.T("tools.diff.added") : Lang.T("tools.diff.rolledBack");

                _grid.Rows.Add(
                    id,
                    _names.TryGetValue(id, out string name) == true ? name : string.Empty,
                    was == true ? "✔" : "—",
                    now == true ? "✔" : "—",
                    kindText);
            }

            _summary.Text = Lang.T("tools.diff.summary", added, rolledBack, same);
        }

        private SnapshotInfo Pick(int index)
        {
            return index >= 0 && index < _snapshots.Count ? _snapshots[index] : null;
        }

        /// <summary>成就名字：从 Steam 的 schema 缓存里读（读不到就只显示 ID）。</summary>
        private static Dictionary<string, string> AchievementNames()
        {
            try
            {
                return AchievementSearch.Names();
            }
            catch (Exception)
            {
                return new Dictionary<string, string>(StringComparer.Ordinal);
            }
        }
    }
}
