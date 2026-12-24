/* 挂时长窗口（本文件为新增代码）
 *
 * 左边是整库列表，勾上要挂的；右边填每款挂多少分钟。
 * 真正「连 Steam」的是子进程（AppID 是进程级的），这里只负责排队、计时、显示。
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.Batch;
using SAM.UI;

namespace SAM.Idle
{
    public sealed class IdleForm : Form
    {
        private readonly SAM.API.Client _client;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly Label _summaryLabel;
        private readonly Label _statusLabel;
        private readonly TextBox _searchBox;
        private readonly Label _customLabel;
        private readonly TextBox _customIdBox;
        private readonly TextBox _customNameBox;
        private readonly RoundedButton _addButton;
        private ContextMenuStrip _menu;
        private ToolStripMenuItem _renameItem;
        private ToolStripMenuItem _restoreItem;
        private ToolStripMenuItem _copyItem;
        private ToolStripMenuItem _removeItem;
        private ToolStripMenuItem _clearItem;
        private ToolStripMenuItem _exportItem;
        private readonly HashSet<TextBox> _hintBoxes = new();
        private readonly NumericUpDown _minutesBox;
        private readonly CheckBox _loopBox;
        private readonly RoundedButton _startButton;
        private readonly RoundedButton _stopButton;
        private readonly RoundedButton _closeButton;
        private readonly ThemedDataGridView _grid;

        private List<GameEntry> _entries = new();
        private List<IdleCustom> _custom = new();
        private Dictionary<uint, int> _playtime = new();
        private readonly HashSet<uint> _picked = new();
        private readonly IdleSettings _settings;
        private string _search = string.Empty;
        private System.Windows.Forms.Timer _searchTimer;
        private CancellationTokenSource _cts;
        private Process _child;
        private bool _running;

        // 常驻：托盘图标 + 关窗不退出（挂机继续在后台跑）
        private NotifyIcon _tray;
        private ToolStripMenuItem _trayShowItem;
        private ToolStripMenuItem _trayStartItem;
        private ToolStripMenuItem _trayStopItem;
        private ToolStripMenuItem _trayExitItem;
        private CheckBox _autoStartBox;
        private readonly bool _startHidden;
        private bool _exiting;
        private bool _trayHintShown;

        public IdleForm(SAM.API.Client client, bool startHidden = false)
        {
            _client = client;
            _startHidden = startHidden;
            _settings = IdleSettings.Load();
            _custom = _settings.Custom ?? new List<IdleCustom>();
            foreach (uint appId in _settings.Apps)
            {
                _picked.Add(appId);
            }

            Font = Theme.FontBase;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            ClientSize = new Size(760, 600);
            MinimumSize = new Size(760, 600);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            Icon = Theme.AppIcon;
            Text = Lang.T("idle.title");
            KeyPreview = true;

            _titleLabel = new Label
            {
                Bounds = new Rectangle(24, 18, 460, 26),
                Font = Theme.FontTitle,
                ForeColor = Theme.Text,
                AutoSize = false,
                BackColor = Color.Transparent,
                Text = Lang.T("idle.title"),
            };

            _subtitleLabel = new Label
            {
                Bounds = new Rectangle(24, 46, 700, 22),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
                Text = Lang.T("idle.subtitle"),
            };

            _summaryLabel = new Label
            {
                Bounds = new Rectangle(24, 76, 700, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _searchBox = new TextBox
            {
                Bounds = new Rectangle(24, 108, 320, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
            };
            // 深色主题下 PlaceholderText 是系统灰、几乎看不见：用「空框里放提示文字」的老办法。
            AttachHint(_searchBox, Lang.T("idle.searchHint"));

            _customLabel = new Label
            {
                Bounds = new Rectangle(24, 146, 62, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = Lang.T("idle.customLabel"),
            };

            _customIdBox = new TextBox
            {
                Bounds = new Rectangle(88, 142, 104, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
            };
            AttachHint(_customIdBox, Lang.T("idle.customId"));

            _customNameBox = new TextBox
            {
                Bounds = new Rectangle(198, 142, 244, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
            };
            AttachHint(_customNameBox, Lang.T("idle.customName"));

            _addButton = new RoundedButton
            {
                Bounds = new Rectangle(450, 138, 92, 30),
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
                Text = Lang.T("idle.add"),
            };

            var customTip = new Label
            {
                Bounds = new Rectangle(550, 146, 186, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = Lang.T("idle.customTip"),
            };

            var minutesLabel = new Label
            {
                Bounds = new Rectangle(370, 110, 130, 20),
                TextAlign = ContentAlignment.MiddleRight,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
                Text = Lang.T("idle.minutes"),
            };

            _minutesBox = new NumericUpDown
            {
                Bounds = new Rectangle(504, 108, 64, 24),
                Minimum = 1,
                Maximum = 1440,
                Value = Math.Max(1, Math.Min(1440, _settings.Minutes)),
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.FontSmall,
            };

            _loopBox = new CheckBox
            {
                Bounds = new Rectangle(574, 108, 162, 24),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = Lang.T("idle.loop"),
                Checked = _settings.Loop,
            };

            _autoStartBox = new CheckBox
            {
                Bounds = new Rectangle(408, 528, 182, 42),
                FlatStyle = FlatStyle.Flat,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = Lang.T("idle.autoStart"),
                Checked = SAM.UI.AutoStart.IsEnabled,
            };

            _grid = new ThemedDataGridView
            {
                Bounds = new Rectangle(24, 176, 712, 312),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 32,
                BackgroundColor = Theme.ListBackground,
            };

            _grid.Columns.Add(new DataGridViewCheckBoxColumn
            {
                Name = "pick",
                FillWeight = 9,
                HeaderText = string.Empty,
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "game",
                FillWeight = 66,
                HeaderText = Lang.T("idle.colGame"),
                ReadOnly = true,
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "played",
                FillWeight = 25,
                HeaderText = Lang.T("idle.colPlayed"),
                ReadOnly = true,
            });

            // 8.21.0：每款单独设几分钟（留空 = 用上面的全局分钟数）
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "minutes",
                FillWeight = 14,
                HeaderText = Lang.T("idle.colMinutes"),
                ReadOnly = false,
            });

            _statusLabel = new Label
            {
                Bounds = new Rectangle(24, 500, 500, 22),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _startButton = new RoundedButton
            {
                Bounds = new Rectangle(24, 528, 168, 42),
                Accent = true,
                CornerRadius = 9,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Flash, 18, Theme.AccentText),
                GlyphSize = 18,
                Text = Lang.T("idle.start"),
            };

            _stopButton = new RoundedButton
            {
                Bounds = new Rectangle(200, 528, 96, 42),
                CornerRadius = 9,
                Ghost = true,
                Enabled = false,
                Text = Lang.T("idle.stop"),
            };

            _closeButton = new RoundedButton
            {
                Bounds = new Rectangle(600, 528, 136, 42),
                CornerRadius = 9,
                Ghost = true,
                Text = Lang.T("idle.close"),
            };

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_summaryLabel);
            Controls.Add(_searchBox);
            Controls.Add(_customLabel);
            Controls.Add(_customIdBox);
            Controls.Add(_customNameBox);
            Controls.Add(_addButton);
            Controls.Add(customTip);
            Controls.Add(minutesLabel);
            Controls.Add(_minutesBox);
            Controls.Add(_loopBox);
            Controls.Add(_grid);
            Controls.Add(_statusLabel);
            Controls.Add(_startButton);
            Controls.Add(_stopButton);
            Controls.Add(_closeButton);
            Controls.Add(_autoStartBox);

            _grid.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            _summaryLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _loopBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _minutesBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            minutesLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _statusLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _startButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _stopButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _autoStartBox.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

            _searchTimer = new System.Windows.Forms.Timer { Interval = 180 };
            _searchTimer.Tick += (sender, e) =>
            {
                _searchTimer.Stop();
                _search = TextOf(_searchBox);
                BuildRows();
            };
            _searchBox.TextChanged += (sender, e) =>
            {
                _searchTimer.Stop();
                _searchTimer.Start();
            };

            // 勾选：点复选框或在行上按空格都算
            _grid.CurrentCellDirtyStateChanged += (sender, e) =>
            {
                if (_grid.IsCurrentCellDirty == true)
                {
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };
            _grid.CellValueChanged += (sender, e) =>
            {
                if (e.RowIndex < 0)
                {
                    return;
                }

                // 8.21.0：第四列 = 这款单独挂几分钟
                if (e.ColumnIndex == 3)
                {
                    if (_grid.Rows[e.RowIndex].Tag is uint appId)
                    {
                        string raw = Convert.ToString(_grid.Rows[e.RowIndex].Cells[3].Value, CultureInfo.InvariantCulture);
                        int minutes = 0;
                        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes) == false)
                        {
                            minutes = 0;
                        }

                        _settings.SetMinutes(appId, minutes);
                        _settings.Save();
                        UpdateSummary();
                    }

                    return;
                }

                if (e.ColumnIndex != 0)
                {
                    return;
                }

                GameEntry entry = EntryAt(e.RowIndex);
                if (entry == null)
                {
                    return;
                }

                bool picked = _grid.Rows[e.RowIndex].Cells[0].Value is bool value && value == true;
                if (picked == true)
                {
                    _picked.Add(entry.AppId);
                }
                else
                {
                    _picked.Remove(entry.AppId);
                }

                UpdateSummary();
            };
            _grid.CellDoubleClick += (sender, e) =>
            {
                if (e.RowIndex < 0)
                {
                    return;
                }

                _grid.Rows[e.RowIndex].Cells[0].Value = !(_grid.Rows[e.RowIndex].Cells[0].Value is bool value && value);
            };
            _grid.DataError += (sender, e) => e.ThrowException = false;

            _minutesBox.ValueChanged += (sender, e) => UpdateSummary();
            _addButton.Click += (sender, e) => AddCustom();
            _customIdBox.KeyDown += (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                {
                    return;
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                AddCustom();
            };
            _customNameBox.KeyDown += (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                {
                    return;
                }

                e.Handled = true;
                e.SuppressKeyPress = true;
                AddCustom();
            };
            _startButton.Click += (sender, e) => StartIdle();
            _stopButton.Click += (sender, e) => StopIdle();
            _closeButton.Click += (sender, e) => HideToTray(true);
            _autoStartBox.CheckedChanged += (sender, e) =>
            {
                bool want = _autoStartBox.Checked;
                if (SAM.UI.AutoStart.Set(want) == false)
                {
                    _autoStartBox.Checked = !want;
                    _statusLabel.Text = Lang.T("idle.autoStartFail");
                }
            };
            KeyDown += (sender, e) =>
            {
                if (e.KeyCode == Keys.F5)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    Reload();
                }
                else if (e.KeyCode == Keys.Escape && _running == false)
                {
                    HideToTray(true);
                }
                else if (e.Control == true && e.KeyCode == Keys.Enter && _customIdBox.Focused == false && _customNameBox.Focused == false)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    StartIdle();
                }
                else if (e.KeyCode == Keys.Delete && _running == false && _grid.Focused == true && _grid.CurrentRow != null)
                {
                    if (_grid.CurrentRow.Tag is uint removeId && _custom.Any(item => item.AppId == removeId) == true)
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        RemoveCustom(removeId);
                    }
                }
                else if (e.KeyCode == Keys.F2 && _running == false && _grid.CurrentRow != null && _grid.CurrentRow.Tag is uint renameId)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    PromptRename(renameId);
                }
                else if (e.KeyCode == Keys.Space && _running == false && _grid.Focused == true && _grid.CurrentRow != null)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    DataGridViewRow row = _grid.CurrentRow;
                    row.Cells[0].Value = !(row.Cells[0].Value is bool value && value);
                }
            };

            // 关窗不再「有任务就拦着不让关」，而是缩到托盘继续挂：真退出走托盘菜单「退出」。
            FormClosing += (sender, e) =>
            {
                SaveSettings();

                if (_exiting == true)
                {
                    return;
                }

                e.Cancel = true;
                HideToTray(true);
            };

            Theme.UseDarkScrollBars(this);
            Theme.EnableDarkFrame(this);

            BuildMenu();
            BuildTray();
            _grid.CellMouseDown += (sender, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                {
                    _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
                    _grid.Rows[e.RowIndex].Selected = true;
                }
            };

            Shown += (sender, e) =>
            {
                Reload();

                if (_startHidden == true)
                {
                    BeginInvoke(new Action(() =>
                    {
                        HideToTray(false);

                        // 开机自启就该接着干活：上次选过清单就直接开挂
                        if (_picked.Count > 0)
                        {
                            StartIdle();
                        }
                    }));
                }
            };

            Resize += (sender, e) =>
            {
                if (WindowState == FormWindowState.Minimized)
                {
                    HideToTray(true);
                }
            };
        }

        /// <summary>常驻托盘：关窗 / 最小化 / Esc 都只是缩起来，挂机照跑；真退出走托盘「退出」。</summary>
        private void BuildTray()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkToolStripRenderer(),
                BackColor = Theme.SurfaceAlt,
                ForeColor = Theme.Text,
                ShowImageMargin = false,
            };

            _trayShowItem = new ToolStripMenuItem(Lang.T("idle.tray.show"));
            _trayShowItem.Click += (sender, e) => ShowFromTray();
            _trayStartItem = new ToolStripMenuItem(Lang.T("idle.tray.start"));
            _trayStartItem.Click += (sender, e) => StartIdle();
            _trayStopItem = new ToolStripMenuItem(Lang.T("idle.tray.stop"));
            _trayStopItem.Enabled = false;
            _trayStopItem.Click += (sender, e) => StopIdle();
            _trayExitItem = new ToolStripMenuItem(Lang.T("idle.tray.exit"));
            _trayExitItem.Click += (sender, e) => ExitApp();

            menu.Items.Add(_trayShowItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_trayStartItem);
            menu.Items.Add(_trayStopItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_trayExitItem);

            _tray = new NotifyIcon
            {
                Icon = Theme.AppIcon,
                Text = Lang.T("idle.tray.idle"),
                ContextMenuStrip = menu,
                Visible = true,
            };
            _tray.DoubleClick += (sender, e) => ShowFromTray();
        }

        private void UpdateTray()
        {
            if (_tray == null)
            {
                return;
            }

            try
            {
                string name = _statusLabel.Text;
                string tip = _running == true
                    ? Lang.T("idle.tray.running", string.IsNullOrWhiteSpace(name) == true ? Lang.T("idle.tray.idle") : name)
                    : Lang.T("idle.tray.idle");
                _tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
                _trayStartItem.Enabled = _running == false;
                _trayStopItem.Enabled = _running == true;
            }
            catch (Exception)
            {
            }
        }

        private void HideToTray(bool hint)
        {
            if (IsDisposed == true)
            {
                return;
            }

            Hide();
            ShowInTaskbar = false;
            UpdateTray();

            if (hint == true && _trayHintShown == false && _tray != null)
            {
                _trayHintShown = true;
                try
                {
                    _tray.ShowBalloonTip(3000, Lang.T("idle.title"), Lang.T("idle.tray.balloon"), ToolTipIcon.Info);
                }
                catch (Exception)
                {
                }
            }
        }

        private void ShowFromTray()
        {
            Show();
            ShowInTaskbar = true;
            WindowState = FormWindowState.Normal;
            Activate();
            UpdateTray();
        }

        private void ExitApp()
        {
            _exiting = true;
            SaveSettings();
            StopIdle();

            if (_tray != null)
            {
                _tray.Visible = false;
            }

            Close();
        }

        /// <summary>右键菜单：改名 / 恢复原名 / 复制 AppID / 删除自定义。</summary>
        private void BuildMenu()
        {
            _menu = new ContextMenuStrip
            {
                Renderer = new DarkToolStripRenderer(),
                BackColor = Theme.SurfaceAlt,
                ForeColor = Theme.Text,
                ShowImageMargin = false,
            };

            _renameItem = new ToolStripMenuItem(Lang.T("idle.menu.rename"));
            _restoreItem = new ToolStripMenuItem(Lang.T("idle.menu.restore"));
            _copyItem = new ToolStripMenuItem(Lang.T("idle.menu.copyId"));
            _removeItem = new ToolStripMenuItem(Lang.T("idle.menu.remove"));
            _clearItem = new ToolStripMenuItem(Lang.T("idle.menu.clear"));

            _renameItem.Click += (sender, e) => RunOnSelected(appId => PromptRename(appId));
            _restoreItem.Click += (sender, e) => RunOnSelected(appId => PromptRename(appId, true));
            _copyItem.Click += (sender, e) => RunOnSelected(appId =>
            {
                try
                {
                    Clipboard.SetText(appId.ToString(CultureInfo.InvariantCulture));
                    _statusLabel.Text = Lang.T("idle.copied", appId);
                }
                catch (Exception)
                {
                }
            });
            _removeItem.Click += (sender, e) => RunOnSelected(RemoveCustom);
            _clearItem.Click += (sender, e) => ClearCustom();

            _menu.Items.Add(_renameItem);
            _menu.Items.Add(_restoreItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_copyItem);
            _menu.Items.Add(_removeItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_clearItem);

            // 8.20.0：成绩单导出（按天 + 按游戏两段，Excel 直接开）
            _exportItem = new ToolStripMenuItem(Lang.T("idle.menu.export"));
            _exportItem.Click += (sender, e) => ExportStats();
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_exportItem);

            _menu.Opening += (sender, e) => UpdateMenu();

            _grid.ContextMenuStrip = _menu;
        }

        private void UpdateMenu()
        {
            uint appId = SelectedAppId();
            bool hasRow = appId != 0;
            bool isCustom = hasRow == true && _custom.Any(item => item.AppId == appId) == true;
            bool inLibrary = hasRow == true && _entries.Any(entry => entry.AppId == appId) == true;

            _renameItem.Enabled = hasRow;
            _restoreItem.Enabled = isCustom && inLibrary;
            _restoreItem.Visible = isCustom && inLibrary;
            _copyItem.Enabled = hasRow;
            _removeItem.Enabled = isCustom;
            _removeItem.Visible = isCustom;
            _clearItem.Enabled = _custom.Count > 0;
            _clearItem.Text = Lang.T("idle.menu.clearCount", _custom.Count);
            _clearItem.Visible = _custom.Count > 0;
            _exportItem.Enabled = IdleStats.Load().TotalMinutes > 0;
        }

        /// <summary>把成绩单写到桌面，成功后在状态行报出文件名。</summary>
        private void ExportStats()
        {
            try
            {
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "sam-idle-stats-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                IdleStats.Load().Export(path);
                _statusLabel.Text = Lang.T("idle.exported", Path.GetFileName(path));
            }
            catch (Exception e)
            {
                _statusLabel.Text = e.Message;
            }
        }

        private uint SelectedAppId()
        {
            if (_grid.CurrentRow == null)
            {
                return 0;
            }

            return _grid.CurrentRow.Tag is uint appId ? appId : 0;
        }

        private void RunOnSelected(Action<uint> action)
        {
            uint appId = SelectedAppId();
            if (appId != 0 && action != null)
            {
                action(appId);
            }
        }

        private string LibraryName(uint appId)
        {
            GameEntry entry = _entries.FirstOrDefault(item => item.AppId == appId);
            return entry == null || string.IsNullOrEmpty(entry.Name) == true ? null : entry.Name;
        }

        private void PromptRename(uint appId, bool restore = false)
        {
            string current = SelectedLabel(appId);
            if (restore == true)
            {
                current = LibraryName(appId) ?? current;
            }

            using (var dialog = new RenameForm(Lang.T("idle.rename.title"), current, appId))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                string name = dialog.Value;
                if (name.Length > 60)
                {
                    name = name.Substring(0, 60);
                }

                IdleCustom existing = _custom.FirstOrDefault(item => item.AppId == appId);
                if (restore == true)
                {
                    if (existing != null)
                    {
                        _custom.Remove(existing);
                    }
                }
                else if (existing == null)
                {
                    _custom.Add(new IdleCustom { AppId = appId, Name = name });
                }
                else
                {
                    existing.Name = name;
                }

                SaveSettings();
                BuildRows();
                _statusLabel.Text = restore == true
                    ? Lang.T("idle.restored", NameOf(appId))
                    : Lang.T("idle.renamed", NameOf(appId));
            }
        }

        private void RemoveCustom(uint appId)
        {
            _custom.RemoveAll(item => item.AppId == appId);
            _picked.Remove(appId);
            SaveSettings();
            BuildRows();
            _statusLabel.Text = Lang.T("idle.customRemoved");
        }

        private void ClearCustom()
        {
            if (_custom.Count == 0)
            {
                return;
            }

            int count = _custom.Count;
            foreach (IdleCustom item in _custom)
            {
                _picked.Remove(item.AppId);
            }

            _custom.Clear();
            SaveSettings();
            BuildRows();
            _statusLabel.Text = Lang.T("idle.cleared", count);
        }

        /// <summary>列表里这条现在显示的名字（去掉「· 自定义」后缀），改名时用它当初始值。</summary>
        private string SelectedLabel(uint appId)
        {
            string suffix = "  ·  " + Lang.T("idle.customTag");
            if (_grid.CurrentRow != null && _grid.CurrentRow.Tag is uint rowId && rowId == appId)
            {
                string text = _grid.CurrentRow.Cells[1].Value as string;
                if (string.IsNullOrEmpty(text) == false)
                {
                    if (text.EndsWith(suffix, StringComparison.Ordinal) == true)
                    {
                        text = text.Substring(0, text.Length - suffix.Length);
                    }

                    return text;
                }
            }

            return NameOf(appId);
        }

        private string NameOf(uint appId)
        {
            IdleCustom custom = _custom.FirstOrDefault(item => item.AppId == appId);
            if (custom != null)
            {
                return DisplayName(custom);
            }

            return LibraryName(appId) ?? appId.ToString(CultureInfo.InvariantCulture);
        }

        private void SaveSettings()
        {
            _settings.Minutes = (int)_minutesBox.Value;
            _settings.Loop = _loopBox.Checked;
            _settings.Apps = _picked.ToList();
            _settings.Custom = _custom.ToList();
            _settings.Save();
        }

        /// <summary>深色主题里 PlaceholderText 看不见，用「空框里放提示字」：聚焦清空、失焦还原。</summary>
        private void AttachHint(TextBox box, string hint)
        {
            box.Tag = hint;
            box.Text = hint;
            box.ForeColor = Theme.TextDim;
            _hintBoxes.Add(box);
            box.GotFocus += (sender, e) => ClearHint(box);
            box.LostFocus += (sender, e) =>
            {
                if (box.Text.Length == 0)
                {
                    RestoreHint(box);
                }
            };
        }

        private void ClearHint(TextBox box)
        {
            if (_hintBoxes.Remove(box) == true)
            {
                box.Text = string.Empty;
                box.ForeColor = Theme.Text;
            }
        }

        private void RestoreHint(TextBox box)
        {
            if (box.Text.Length > 0)
            {
                return;
            }

            box.Text = box.Tag as string ?? string.Empty;
            box.ForeColor = Theme.TextDim;
            _hintBoxes.Add(box);
        }

        private string TextOf(TextBox box)
        {
            return _hintBoxes.Contains(box) == true ? string.Empty : box.Text.Trim();
        }

        private void AddCustom()
        {
            string idText = TextOf(_customIdBox);
            if (TryParseAppId(idText, out uint appId) == false || appId == 0)
            {
                _statusLabel.Text = Lang.T("idle.customBadId");
                _customIdBox.Focus();
                return;
            }

            string name = TextOf(_customNameBox);
            if (name.Length > 60)
            {
                name = name.Substring(0, 60);
            }

            IdleCustom existing = _custom.FirstOrDefault(item => item.AppId == appId);
            if (existing == null)
            {
                existing = new IdleCustom { AppId = appId, Name = name };
                _custom.Add(existing);
            }
            else
            {
                existing.Name = name;
            }

            _picked.Add(appId);
            SaveSettings();
            BuildRows();
            ResetCustomInputs();
            _statusLabel.Text = Lang.T("idle.customAdded", DisplayName(existing));
        }

        private void ResetCustomInputs()
        {
            _hintBoxes.Remove(_customIdBox);
            _hintBoxes.Remove(_customNameBox);
            _customIdBox.Text = string.Empty;
            _customNameBox.Text = string.Empty;
            RestoreHint(_customIdBox);
            RestoreHint(_customNameBox);
        }

        private static string DisplayName(IdleCustom item)
        {
            return string.IsNullOrWhiteSpace(item.Name) == true
                ? item.AppId.ToString(CultureInfo.InvariantCulture)
                : item.Name.Trim();
        }

        /// <summary>AppID 输入：纯数字、商店链接、任意含 AppID 的文本都能认。</summary>
        private static bool TryParseAppId(string text, out uint appId)
        {
            appId = 0;
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                return false;
            }

            text = text.Trim();
            if (uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out appId) == true && appId > 0)
            {
                return true;
            }

            Match match = Regex.Match(text, @"store\.steampowered\.com/app/(\d{1,8})", RegexOptions.IgnoreCase);
            if (match.Success == false)
            {
                match = Regex.Match(text, @"\b(\d{1,8})\b");
            }

            return match.Success == true &&
                   uint.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out appId) == true &&
                   appId > 0;
        }

        private void Reload()
        {
            if (_running == true)
            {
                return;
            }

            _statusLabel.Text = Lang.T("idle.scanning");
            Task.Run(() =>
            {
                List<GameEntry> entries = null;
                Dictionary<uint, int> playtime = null;
                string error = null;
                try
                {
                    entries = GameScanner.Scan(_client, true, null, CancellationToken.None);
                    playtime = PlaytimeReader.Read();
                }
                catch (Exception e)
                {
                    error = e.Message;
                }

                BeginInvoke(new Action(() =>
                {
                    if (error != null)
                    {
                        _statusLabel.Text = Lang.T("idle.noSteam", error);
                        return;
                    }

                    _entries = entries ?? new List<GameEntry>();
                    _playtime = playtime ?? new Dictionary<uint, int>();
                    BuildRows();
                    _statusLabel.Text = Lang.T("idle.ready", _entries.Count);
                }));
            });
        }

        private void BuildRows()
        {
            _grid.Rows.Clear();

            // 自定义的排在最前面，库里同 AppID 的那款不再重复出现
            var rows = new List<(uint AppId, string Name, bool Custom)>();
            foreach (IdleCustom item in _custom)
            {
                rows.Add((item.AppId, DisplayName(item), true));
            }

            var seen = new HashSet<uint>();
            foreach (IdleCustom item in _custom)
            {
                seen.Add(item.AppId);
            }

            foreach (GameEntry entry in _entries)
            {
                if (seen.Add(entry.AppId) == false)
                {
                    continue;
                }

                string name = string.IsNullOrEmpty(entry.Name) == true
                    ? entry.AppId.ToString(CultureInfo.InvariantCulture)
                    : entry.Name;
                rows.Add((entry.AppId, name, false));
            }

            if (string.IsNullOrEmpty(_search) == false)
            {
                rows = rows.Where(row => row.Name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            }

            foreach (var row in rows.OrderByDescending(item => item.Custom)
                         .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                int played = _playtime.TryGetValue(row.AppId, out int minutes) == true ? minutes : 0;
                string label = row.Custom == true
                    ? row.Name + "  ·  " + Lang.T("idle.customTag")
                    : row.Name;
                int index = _grid.Rows.Add(
                    _picked.Contains(row.AppId),
                    label,
                    Describe(played),
                    _settings.PerApp != null &&
                    _settings.PerApp.ContainsKey(row.AppId.ToString(CultureInfo.InvariantCulture)) == true
                        ? _settings.MinutesFor(row.AppId, 0).ToString(CultureInfo.InvariantCulture)
                        : string.Empty);
                _grid.Rows[index].Tag = row.AppId;

                // 悬停能看到 AppID，自定义行再带上库里的原名，方便对照
                string tip = "#" + row.AppId.ToString(CultureInfo.InvariantCulture);
                if (row.Custom == true)
                {
                    string library = LibraryName(row.AppId);
                    if (library != null)
                    {
                        tip += "  ·  " + library;
                    }
                }

                _grid.Rows[index].Cells[1].ToolTipText = tip;
            }

            UpdateSummary();
        }

        private static string Describe(int minutes)
        {
            if (minutes <= 0)
            {
                return Lang.T("idle.never");
            }

            return Lang.T("idle.playedText",
                (minutes / 60.0).ToString("0.0", CultureInfo.CurrentCulture));
        }

        private GameEntry EntryAt(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _grid.Rows.Count)
            {
                return null;
            }

            if (_grid.Rows[rowIndex].Tag is uint appId)
            {
                return _entries.FirstOrDefault(entry => entry.AppId == appId);
            }

            return null;
        }

        private void UpdateSummary()
        {
            int total = _picked.Count;
            long minutes = 0;
            foreach (uint appId in _picked)
            {
                minutes += _settings.MinutesFor(appId, (int)_minutesBox.Value);
            }

            string line = Lang.T("idle.summary", total, (int)Math.Min(int.MaxValue, minutes));

            // 8.20.0：顺带报成绩单 —— 今天挂了多久、累计多久、日目标到了没
            var stats = IdleStats.Load();
            int goal = SAM.UI.AppSettings.IdleDailyGoalMinutes;
            if (stats.TotalMinutes > 0 || goal > 0)
            {
                line += "  ·  " + (goal > 0
                    ? Lang.T("idle.statsGoal", Hours(stats.TodayMinutes), Hours(goal), Hours(stats.TotalMinutes))
                    : Lang.T("idle.statsLine", Hours(stats.TodayMinutes), Hours(stats.TotalMinutes)));
            }

            _summaryLabel.Text = line;
        }

        /// <summary>分钟数转成「2.5h / 40m」，一眼能读。</summary>
        private static string Hours(int minutes)
        {
            if (minutes < 60)
            {
                return minutes.ToString(CultureInfo.InvariantCulture) + "m";
            }

            return (minutes / 60.0).ToString("0.#", CultureInfo.InvariantCulture) + "h";
        }

        /// <summary>日目标到了就不该再开下一趟。</summary>
        private static bool DailyGoalReached()
        {
            int goal = SAM.UI.AppSettings.IdleDailyGoalMinutes;
            return goal > 0 && IdleStats.Load().TodayMinutes >= goal;
        }

        private void StartIdle()
        {
            if (_running == true)
            {
                return;
            }

            var queue = new List<uint>(_picked);
            if (queue.Count == 0)
            {
                _statusLabel.Text = Lang.T("idle.needPick");
                return;
            }

            int minutes = (int)_minutesBox.Value;
            bool loop = _loopBox.Checked;
            SaveSettings();

            // 8.21.0：排程 —— 每款可以有自己的分钟数；每天把起始款往后挪一位，
            // 免得总是同一款占着「第一趟」。
            var plan = new List<(uint AppId, int Minutes)>(queue.Count);
            foreach (uint appId in queue)
            {
                plan.Add((appId, _settings.MinutesFor(appId, minutes)));
            }

            int offset = plan.Count > 1 ? DateTime.Now.DayOfYear % plan.Count : 0;
            if (offset > 0)
            {
                plan = plan.Skip(offset).Concat(plan.Take(offset)).ToList();
            }

            _running = true;
            _cts = new CancellationTokenSource();
            _startButton.Enabled = false;
            _stopButton.Enabled = true;
            UpdateTray();

            CancellationToken token = _cts.Token;
            Task.Run(() =>
            {
                var names = new Dictionary<uint, string>();
                foreach (IdleCustom item in _custom)
                {
                    names[item.AppId] = DisplayName(item);
                }

                foreach (GameEntry entry in _entries)
                {
                    if (names.ContainsKey(entry.AppId) == false)
                    {
                        names[entry.AppId] = entry.Name;
                    }
                }

                do
                {
                    for (int index = 0; index < plan.Count; index++)
                    {
                        if (token.IsCancellationRequested == true)
                        {
                            return;
                        }

                        uint appId = plan[index].AppId;
                        int slotMinutes = plan[index].Minutes;
                        names.TryGetValue(appId, out string name);
                        name = string.IsNullOrEmpty(name) == true ? appId.ToString(CultureInfo.InvariantCulture) : name;

                        // 8.20.0：日目标达成就不再开新的一趟（当前这趟挂完才判断，不强杀）
                        if (DailyGoalReached() == true)
                        {
                            Report(Lang.T("idle.goalDone", Hours(SAM.UI.AppSettings.IdleDailyGoalMinutes)));
                            return;
                        }

                        Report(Lang.T("idle.playing", name, index + 1, plan.Count, slotMinutes));

                        int result;
                        try
                        {
                            _child = SAM.UI.Self.Start(
                                "idle",
                                appId.ToString(CultureInfo.InvariantCulture),
                                "--minutes",
                                slotMinutes.ToString(CultureInfo.InvariantCulture),
                                "--child");

                            if (_child == null)
                            {
                                result = 2;
                            }
                            else
                            {
                                while (_child.HasExited == false)
                                {
                                    if (token.IsCancellationRequested == true)
                                    {
                                        try
                                        {
                                            _child.Kill(true);
                                        }
                                        catch (Exception)
                                        {
                                        }

                                        return;
                                    }

                                    Thread.Sleep(250);
                                }

                                result = _child.ExitCode;
                            }
                        }
                        catch (Exception)
                        {
                            result = 2;
                        }
                        finally
                        {
                            _child = null;
                        }

                        if (token.IsCancellationRequested == true)
                        {
                            return;
                        }

                        Report(result == 0
                            ? Lang.T("idle.doneOne", name)
                            : Lang.T("idle.failOne", name, result));
                    }
                }
                while (loop == true && token.IsCancellationRequested == false && plan.Count > 0);
            }, token).ContinueWith(task =>
            {
                BeginInvoke(new Action(() =>
                {
                    _running = false;
                    _startButton.Enabled = true;
                    _stopButton.Enabled = false;
                    _grid.Enabled = true;
                    _summaryLabel.Text = string.Empty;
                    UpdateSummary();
                    _statusLabel.Text = token.IsCancellationRequested == true ? Lang.T("idle.stopped") : Lang.T("idle.finished");
                    Reload();
                    UpdateTray();
                }));
            });
        }

        private void Report(string text)
        {
            if (IsDisposed == true)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                _statusLabel.Text = text;
                UpdateTray();
            }));
        }

        private void StopIdle()
        {
            try
            {
                _cts?.Cancel();
            }
            catch (Exception)
            {
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopIdle();

            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }

            base.OnFormClosed(e);
        }
    }
}








