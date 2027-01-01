/* Steam Achievement Manager — 撤销本次（8.21.0 新增）
 *
 * 左边是「哪一次运行」，右边是这次动过的游戏。点「撤销这一次」从最早的那份快照开始
 * 逐款还原（顺序执行，因为一个进程只能连一款游戏），中途可停。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SAM.UI
{
    public sealed class UndoForm : Form
    {
        private readonly ThemedDataGridView _sessions;
        private readonly ThemedDataGridView _games;
        private readonly Label _status;
        private readonly RoundedButton _undo;
        private readonly RoundedButton _cancel;
        private readonly List<SessionInfo> _items = new();
        private CancellationTokenSource _cts;
        private bool _running;

        public UndoForm()
        {
            var form = ToolKit.Form(Lang.T("tools.undo.title"), 780, 520);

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

            Controls.Add(ToolKit.Label(Lang.T("tools.undo.subtitle"), 20, 14, 740, 18, true));

            _sessions = ToolKit.Grid(20, 40, 360, 400);
            ToolKit.Columns(
                _sessions,
                ("label", Lang.T("tools.undo.colSession"), 58),
                ("games", Lang.T("tools.undo.colGames"), 16),
                ("locked", Lang.T("tools.undo.colLocked"), 16));
            _sessions.SelectionChanged += (sender, e) => ShowGames();
            Controls.Add(_sessions);

            _games = ToolKit.Grid(392, 40, 368, 400);
            ToolKit.Columns(
                _games,
                ("app", Lang.T("tools.undo.colGame"), 60),
                ("locked", Lang.T("tools.undo.colLocked"), 18),
                ("state", Lang.T("tools.undo.colState"), 22));
            Controls.Add(_games);

            _status = ToolKit.Label("", 20, 448, 740, 18, true);
            Controls.Add(_status);

            _undo = ToolKit.Button(Lang.T("tools.undo.run"), 20, 472, 160, 36, true);
            _undo.Click += async (sender, e) => await UndoAsync();
            Controls.Add(_undo);

            _cancel = ToolKit.Button(Lang.T("batch.stop"), 190, 472, 110, 36);
            _cancel.Enabled = false;
            _cancel.Click += (sender, e) =>
            {
                try
                {
                    _cts?.Cancel();
                }
                catch (Exception)
                {
                }
            };
            Controls.Add(_cancel);

            var refresh = ToolKit.Button(Lang.T("common.refresh"), 560, 472, 100, 36);
            refresh.Click += (sender, e) => Reload();
            Controls.Add(refresh);

            var close = ToolKit.Button(Lang.T("idle.close"), 668, 472, 92, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) => Reload();
        }

        private void Reload()
        {
            _items.Clear();
            _sessions.Rows.Clear();
            _games.Rows.Clear();

            List<SnapshotInfo> snapshots = Sessions.LoadAll();
            _items.AddRange(Sessions.Group(snapshots));

            foreach (SessionInfo session in _items)
            {
                _sessions.Rows.Add(session.Label, session.Games, session.LockedSum);
            }

            if (_sessions.Rows.Count > 0)
            {
                _sessions.Rows[0].Selected = true;
                _sessions.CurrentCell = _sessions.Rows[0].Cells[0];
            }

            _status.Text = _items.Count == 0
                ? Lang.T("tools.undo.empty")
                : Lang.T("tools.undo.summary", _items.Count, snapshots.Count);
            ShowGames();
        }

        private SessionInfo SelectedSession()
        {
            if (_sessions.CurrentRow == null)
            {
                return null;
            }

            int index = _sessions.CurrentRow.Index;
            return index >= 0 && index < _items.Count ? _items[index] : null;
        }

        private void ShowGames()
        {
            _games.Rows.Clear();
            SessionInfo session = SelectedSession();
            if (session == null)
            {
                return;
            }

            foreach (SnapshotInfo snapshot in Sessions.PickEarliestPerGame(session.Items))
            {
                _games.Rows.Add(
                    snapshot.AppId.ToString(CultureInfo.InvariantCulture),
                    snapshot.Locked,
                    snapshot.Stamp.ToString("HH:mm:ss"));
            }
        }

        private async Task UndoAsync()
        {
            if (_running == true)
            {
                return;
            }

            SessionInfo session = SelectedSession();
            if (session == null || session.Items.Count == 0)
            {
                return;
            }

            var answer = MessageBox.Show(
                this,
                Lang.T("tools.undo.confirm", session.Games, session.LockedSum),
                Lang.T("tools.undo.run"),
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.OK)
            {
                return;
            }

            _running = true;
            _undo.Enabled = false;
            _cancel.Enabled = true;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            List<SnapshotInfo> picks = new List<SnapshotInfo>(session.Items);

            try
            {
                UndoReport report = await Task.Run(() => Sessions.Undo(picks, line =>
                {
                    if (IsDisposed == false)
                    {
                        BeginInvoke(new Action(() => _status.Text = line));
                    }
                }, token));

                _status.Text = Lang.T("tools.undo.done", report.Ok, report.Games, report.Failed);
                if (report.Failed > 0)
                {
                    _ = Webhook.NotifyAsync("fail", Lang.T("tools.undo.done", report.Ok, report.Games, report.Failed));
                }
            }
            catch (Exception e)
            {
                Log.Write("sessions", "撤销失败", e);
                _status.Text = e.Message;
            }
            finally
            {
                _running = false;
                _undo.Enabled = true;
                _cancel.Enabled = false;
                _cts?.Dispose();
                _cts = null;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
        }
    }
}
