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

        public IdleForm(SAM.API.Client client)
        {
            _client = client;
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

            _grid.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            _summaryLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _loopBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _minutesBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            minutesLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _statusLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _startButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _stopButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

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
                if (e.RowIndex < 0 || e.ColumnIndex != 0)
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
            _closeButton.Click += (sender, e) => Close();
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
                    Close();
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
                        _custom.RemoveAll(item => item.AppId == removeId);
                        _picked.Remove(removeId);
                        SaveSettings();
                        BuildRows();
                        _statusLabel.Text = Lang.T("idle.customRemoved");
                    }
                }
                else if (e.KeyCode == Keys.Space && _running == false && _grid.Focused == true && _grid.CurrentRow != null)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    DataGridViewRow row = _grid.CurrentRow;
                    row.Cells[0].Value = !(row.Cells[0].Value is bool value && value);
                }
            };

            FormClosing += (sender, e) =>
            {
                if (_running == true)
                {
                    e.Cancel = true;
                    return;
                }

                SaveSettings();
            };

            Theme.UseDarkScrollBars(this);
            Theme.EnableDarkFrame(this);

            Shown += (sender, e) => Reload();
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
            if (uint.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == false || appId == 0)
            {
                _statusLabel.Text = Lang.T("idle.customNeedId");
                _customIdBox.Focus();
                return;
            }

            string name = TextOf(_customNameBox);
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

            foreach (GameEntry entry in _entries)
            {
                if (_custom.Any(item => item.AppId == entry.AppId) == true)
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
                int index = _grid.Rows.Add(_picked.Contains(row.AppId), label, Describe(played));
                _grid.Rows[index].Tag = row.AppId;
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
            long minutes = total * (long)_minutesBox.Value;
            _summaryLabel.Text = Lang.T("idle.summary", total, (int)Math.Min(int.MaxValue, minutes));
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

            _running = true;
            _cts = new CancellationTokenSource();
            _startButton.Enabled = false;
            _stopButton.Enabled = true;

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
                    for (int index = 0; index < queue.Count; index++)
                    {
                        if (token.IsCancellationRequested == true)
                        {
                            return;
                        }

                        uint appId = queue[index];
                        names.TryGetValue(appId, out string name);
                        name = string.IsNullOrEmpty(name) == true ? appId.ToString(CultureInfo.InvariantCulture) : name;
                        Report(Lang.T("idle.playing", name, index + 1, queue.Count, minutes));

                        int result;
                        try
                        {
                            _child = SAM.UI.Self.Start(
                                "idle",
                                appId.ToString(CultureInfo.InvariantCulture),
                                "--minutes",
                                minutes.ToString(CultureInfo.InvariantCulture),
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
                while (loop == true && token.IsCancellationRequested == false && queue.Count > 0);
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
                }));
            });
        }

        private void Report(string text)
        {
            if (IsDisposed == true)
            {
                return;
            }

            BeginInvoke(new Action(() => _statusLabel.Text = text));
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
            base.OnFormClosed(e);
        }
    }
}






