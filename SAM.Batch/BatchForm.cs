using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Batch
{
    /// <summary>全库一键解锁：逐款处理，受保护 / 无法写入的游戏跳过并继续。</summary>
    public sealed class BatchForm : Form
    {
        private readonly API.Client _client;

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly RoundedButton _languageButton;
        private readonly ThemedDataGridView _grid;
        private readonly ThinProgress _progress;
        private readonly Label _statusLabel;
        private readonly RoundedButton _startButton;
        private readonly RoundedButton _stopButton;
        private readonly RoundedButton _reportButton;
        private readonly RoundedButton _closeButton;
        private readonly RoundedButton _retryButton;
        private readonly RoundedButton _rescanButton;

        /// <summary>正在重新扫描（扫描期间不让再点一次）。</summary>
        private bool _scanning;
        private readonly RoundedButton _restoreButton;

        private List<GameEntry> _entries;
        private CancellationTokenSource _cts;
        private bool _running;
        private readonly bool _dryRun;
        private readonly bool _autoStart;

        // 只扫「本机已有成就数据」的游戏（快）；默认列整个库
        private bool _quickOnly = false; // 8.7.0：默认整库，点一下会把库里的游戏全过一遍

        // 断点续跑 / 增量：上次明确「没成就 / 不是自己的」30 天内不再白跑
        private readonly BatchState _state = BatchState.Load();
        private readonly HashSet<uint> _failedIds = new();
        private readonly List<(uint AppId, string Backup)> _backups = new();
        private bool _retryOnly;

        private ThemedCheckBox _quickOnlyBox;
        private ThemedCheckBox _incrementalBox;
        private ThemedCheckBox _onlyPendingBox;
        private ThemedCheckBox _nearlyBox;               // 8.18.0：只看差 1–3 项就满的
        private Label _countsLabel;
        private List<GameEntry> _completed = new(); // 已全解锁（列表里灰显）
        private int _candidates;                   // 该账户 Steam 库里的真实游戏数
        private int _pendingCount;                 // 有成就、还没全解锁
        private int _noStatsCount;                 // 库里没有成就数据的款数
        private long _unlockedSum;                 // 整库累计已解锁成就条数
        private int _sharedCount;                  // 其中家人共享的款数（8.17.0）
        private bool _ownershipKnown;              // 自有集合拿到了没有；没拿到就不显示共享标注
        private string _lastReport;
        private string _lastStatus;

        /// <summary>8.21.0：这一趟运行的会话 ID（快照按它分组，「撤销本次」用）。</summary>
        private string _session;

        // 8.11.0：搜索 / 排序 / 右键菜单 / 可选封面
        private TextBox _searchBox;
        private ThemedCheckBox _coverBox;
        private ContextMenuStrip _rowMenu;
        private ImageList _covers;
        private string _searchText = string.Empty;
        private int _sortMode;
        private System.Windows.Forms.Timer _searchTimer;

        // 8.21.0：筛选预设（0 全部 1 待解锁 2 就差一点 3 仅本地有数据 4 只看勾选 5 只看失败）
        private ThemedComboBox _presetBox;
        private bool _applyingPreset;
        private int _presetIndex;
        private bool _showPickedOnly;
        private bool _showFailedOnly;

        private static readonly string[] PresetIds = { "all", "pending", "nearly", "quick", "picked", "failed" };

        private static readonly string[] PresetKeys =
        {
            "batch.presetAll",
            "batch.presetPending",
            "batch.presetNearly",
            "batch.presetQuick",
            "batch.presetPicked",
            "batch.presetFailed",
        };

        // 8.20.0：勾选白名单 —— 非空时「开始」只跑勾上的那些款
        private readonly HashSet<uint> _picked = new();

        public BatchForm(API.Client client, bool dryRun = false, bool autoStart = false)
        {
            _client = client;
            _dryRun = dryRun;
            _autoStart = autoStart;
            Mark("ctor-enter");

            SuspendLayout();

            Font = Theme.FontBase;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            ClientSize = new Size(720, 566);
            // 8.12.0：可以拉大看长名字，也可以缩小；位置和大小下次沿用。
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = new Size(720, 566);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            Icon = Theme.AppIcon;
            KeyPreview = true;

            _titleLabel = new Label
            {
                Bounds = new Rectangle(24, 18, 440, 26),
                Font = Theme.FontTitle,
                ForeColor = Theme.Text,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _subtitleLabel = new Label
            {
                Bounds = new Rectangle(24, 46, 560, 34),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _languageButton = new RoundedButton
            {
                Bounds = new Rectangle(600, 20, 96, 28),
                CornerRadius = 6,
                Ghost = true,
                Font = Theme.FontSmall,
                Glyph = Glyphs.Create(Glyphs.Globe, 14, Theme.TextDim),
                GlyphSize = 14,
            };

            _grid = new ThemedDataGridView
            {
                Bounds = new Rectangle(24, 152, 672, 224),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = false, // 只有勾选列可编辑，文本列逐列设 ReadOnly
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 32,
                BackgroundColor = Theme.ListBackground,
            };

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "game",
                FillWeight = 55,
                ReadOnly = true,
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "result",
                FillWeight = 45,
                ReadOnly = true,
            });

            // 8.20.0：勾上就只跑勾选的这几十款，不用整库从头扫一遍。
            _grid.Columns.Add(new DataGridViewCheckBoxColumn
            {
                Name = "pick",
                HeaderText = Lang.T("batch.colPick"),
                FillWeight = 12,
                ReadOnly = false,
                Resizable = DataGridViewTriState.False,
                ToolTipText = Lang.T("batch.pickHint"),
            });

            _grid.CellValueChanged += OnGridCellValueChanged;
            _grid.CurrentCellDirtyStateChanged += (sender, e) =>
            {
                // 勾选框不提交就收不到 CellValueChanged，点一下没反应
                if (_grid.IsCurrentCellDirty == true)
                {
                    _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };

            _progress = new ThinProgress
            {
                Bounds = new Rectangle(24, 384, 672, 8),
            };

            // 8.9.8：表格顶上直接报账 —— 全库多少、要解锁多少、已全解锁多少；8.9.10 再报一行成就条数。
            _countsLabel = new Label
            {
                Bounds = new Rectangle(24, 82, 672, 40),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            // 8.11.0：2777 行靠滚太累，直接按名字搜。
            _searchBox = new TextBox
            {
                Bounds = new Rectangle(24, 124, 230, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
            };
            HintInput.Attach(_searchBox, Lang.T("batch.searchHint"));

            // 8.21.0：筛选预设 —— 常见几种「看哪一批」的组合一键切，选择也记住。
            _presetBox = new ThemedComboBox
            {
                Bounds = new Rectangle(262, 124, 190, 28),
            };
            _presetBox.SelectedIndexChanged += (sender, e) =>
            {
                if (_applyingPreset == false)
                {
                    ApplyPreset(_presetBox.SelectedIndex, true);
                }
            };

            _coverBox = new ThemedCheckBox
            {
                Bounds = new Rectangle(460, 124, 124, 24),
                ForeColor = Theme.TextDim,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleLeft,
                Checked = false,
            };

            // 8.18.0：「就差一点」——只留还差 1–3 项就 100% 的游戏，对付强迫症专用。
            _nearlyBox = new ThemedCheckBox
            {
                Bounds = new Rectangle(592, 124, 104, 24),
                ForeColor = Theme.TextDim,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleLeft,
                Checked = false,
            };

            _quickOnlyBox = new ThemedCheckBox
            {
                Bounds = new Rectangle(240, 396, 148, 24),
                ForeColor = Theme.TextDim,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleRight,
                Checked = false,
            };

            _incrementalBox = new ThemedCheckBox
            {
                Bounds = new Rectangle(394, 396, 158, 24),
                ForeColor = Theme.TextDim,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleRight,
                Checked = true,
            };

            // 8.10.0：列表默认就是整个库，「只看待解锁」把已全解锁/无成就的折掉。
            _onlyPendingBox = new ThemedCheckBox
            {
                Bounds = new Rectangle(558, 396, 138, 24),
                ForeColor = Theme.TextDim,
                Font = Theme.FontSmall,
                TextAlign = ContentAlignment.MiddleRight,
                Checked = false,
            };

            _statusLabel = new Label
            {
                Bounds = new Rectangle(24, 398, 212, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _startButton = new RoundedButton
            {
                Bounds = new Rectangle(24, 432, 168, 42),
                Accent = true,
                CornerRadius = 9,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Flash, 18, Theme.AccentText),
                GlyphSize = 18,
            };

            _stopButton = new RoundedButton
            {
                Bounds = new Rectangle(200, 432, 96, 42),
                CornerRadius = 9,
                Ghost = true,
                Enabled = false,
            };

            _retryButton = new RoundedButton
            {
                Bounds = new Rectangle(304, 432, 132, 42),
                CornerRadius = 9,
                Ghost = true,
                Enabled = false,
                Font = Theme.FontSmall,
            };

            _rescanButton = new RoundedButton
            {
                Bounds = new Rectangle(572, 432, 124, 42),
                CornerRadius = 9,
                Ghost = true,
                Font = Theme.FontSmall,
                Glyph = Glyphs.Create(Glyphs.Refresh, 15, Theme.TextDim),
                GlyphSize = 15,
            };

            _reportButton = new RoundedButton
            {
                Bounds = new Rectangle(444, 432, 124, 42),
                CornerRadius = 9,
                Ghost = true,
                Enabled = false,
                Font = Theme.FontSmall,
            };

            _restoreButton = new RoundedButton
            {
                Bounds = new Rectangle(24, 486, 168, 42),
                CornerRadius = 9,
                Ghost = true,
                Enabled = false,
                Font = Theme.FontSmall,
            };

            _closeButton = new RoundedButton
            {
                Bounds = new Rectangle(560, 486, 136, 42),
                CornerRadius = 9,
                Ghost = true,
            };

            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_languageButton);
            Controls.Add(_grid);
            Controls.Add(_countsLabel);
            Controls.Add(_searchBox);
            Controls.Add(_presetBox);
            Controls.Add(_coverBox);
            Controls.Add(_progress);
            Controls.Add(_statusLabel);
            Controls.Add(_quickOnlyBox);
            Controls.Add(_incrementalBox);
            Controls.Add(_onlyPendingBox);
            Controls.Add(_nearlyBox);
            Controls.Add(_startButton);
            Controls.Add(_stopButton);
            Controls.Add(_retryButton);
            Controls.Add(_rescanButton);
            Controls.Add(_reportButton);
            Controls.Add(_restoreButton);
            Controls.Add(_closeButton);

            // 8.12.0：窗口能拉大之后，表格吃满中间，底部那一摞贴着下边缘。
            _grid.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            _progress.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _statusLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _quickOnlyBox.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _incrementalBox.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _onlyPendingBox.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _startButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _stopButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _retryButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _restoreButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _rescanButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _reportButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _closeButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _searchBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _presetBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _coverBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _countsLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _languageButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            _startButton.Click += OnStart;
            _stopButton.Click += (sender, e) => _cts?.Cancel();
            _retryButton.Click += OnRetryFailed;
            _rescanButton.Click += OnRescan;
            _restoreButton.Click += OnRestore;
            _reportButton.Click += OnOpenReport;
            _closeButton.Click += (sender, e) => Close();
            _languageButton.Click += OnPickLanguage;
            _quickOnlyBox.CheckedChanged += (sender, e) => _quickOnly = _quickOnlyBox.Checked;
            _onlyPendingBox.CheckedChanged += OnToggleShowAll;
            _nearlyBox.CheckedChanged += OnToggleShowAll;

            // 8.11.0：搜索、排序、右键菜单、可选封面；8.12.0 打字时不再每敲一个字母就重排 2777 行
            _searchText = string.Empty;
            _searchTimer = new System.Windows.Forms.Timer { Interval = 180 };
            _searchTimer.Tick += (sender, e) =>
            {
                _searchTimer.Stop();
                string next = HintInput.Text(_searchBox);
                if (next == _searchText)
                {
                    return;
                }

                _searchText = next;
                BuildRows();
            };
            _searchBox.TextChanged += (sender, e) =>
            {
                _searchTimer.Stop();
                _searchTimer.Start();
            };

            // 8.12.0：键盘流 —— F5 重扫、Ctrl+F 搜、Ctrl+Enter 开跑、Esc 关（跑的时候不关）
            KeyDown += OnFormKeyDown;
            _reportButton.MouseDown += (sender, e) =>
            {
                if (e.Button == MouseButtons.Right && _lastReport != null)
                {
                    ShowReportMenu();
                }
            };

            ApplySavedBounds();

            _coverBox.Text = Lang.T("batch.showCovers");
            _coverBox.CheckedChanged += (sender, e) => ApplyCoverMode();

            _grid.ColumnHeaderMouseClick += OnGridHeaderClick;
            _grid.Scroll += (sender, e) => LoadVisibleCovers();
            _rowMenu = BuildRowMenu();
            _grid.ContextMenuStrip = _rowMenu;
            _grid.CellMouseDown += (sender, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                {
                    _grid.ClearSelection();
                    _grid.Rows[e.RowIndex].Selected = true;
                }
            };

            Theme.UseDarkScrollBars(this);
            FormClosing += (sender, e) => SaveBounds();

            Lang.Changed += OnLanguageChanged;
            ApplyLanguage();

            // 8.21.0：恢复上次用的筛选预设（只影响「看什么」，不自动开跑）
            _presetIndex = PresetIndexOf(SAM.UI.AppSettings.FilterPreset);
            FillPresets();
            ApplyPreset(_presetIndex, false);

            ResumeLayout(false);
            Theme.EnableDarkFrame(this);

            if (_dryRun == true)
            {
                // 预演模式：只列出会被处理的游戏，不做任何写入
                Shown += async (sender, e) => await ScanOnlyAsync();
            }
            else if (_autoStart == true)
            {
                // 自动化用：窗口一出现就直接开跑
                Shown += (sender, e) => OnStart(this, EventArgs.Empty);
            }
            else
            {
                // 普通模式：先用上次扫描的快照把表格铺出来（读一个几十 KB 的 JSON，1~2 ms），
                // 真正的扫描随后在后台刷新——用户看到的「有数据」几乎是瞬时的。
                _entries = GameScanner.LoadSnapshot();
                BuildRows();

                if (_entries.Count > 0)
                {
                    SetStatus(Lang.T("batch.found", _entries.Count));
                }

                Mark("snapshot-painted");
                // 窗口一出现就把清单重新扫一遍，免得停在「正在扫描本地成就数据…」上让人以为卡住了。
                Shown += async (sender, e) => await ScanOnlyAsync();
            }
        }

        /// <summary>阶段耗时（只在 SAM_SCAN_LOG 存在时写一行），用于看「进程起来到出清单」这 1 秒花在哪。</summary>
        private static void Mark(string tag)
        {
            string path = Environment.GetEnvironmentVariable("SAM_SCAN_LOG");
            if (string.IsNullOrEmpty(path) == true)
            {
                return;
            }

            try
            {
                long ms = (long)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds;
                System.IO.File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} mark {tag}={ms}ms{Environment.NewLine}");
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 「重新扫描」：清掉本地名单缓存，从玩家的 Steam 库重新来一遍。
        /// 表格、进度条、失败清单一并重置，结果列回到空白。
        /// </summary>
        private async void OnRescan(object sender, EventArgs e)
        {
            if (_running == true || _scanning == true)
            {
                return;
            }

            _scanning = true;
            _entries = null;
            _completed = new List<GameEntry>();
            _candidates = 0;
            _failedIds.Clear();
            _grid.Rows.Clear();
            _progress.Maximum = 1;
            _progress.Value = 0;
            SetStatus(Lang.T("batch.scanning"));
            UpdateCounts();
            UpdateButtons();

            try
            {
                ScanCache.Clear();
                await ScanOnlyAsync();
            }
            finally
            {
                _scanning = false;
                UpdateButtons();
            }
        }

        /// <summary>--dry-run：扫描并列出游戏清单，不启动任何子进程。</summary>
        private async Task ScanOnlyAsync()
        {
            SetStatus(Lang.T("batch.scanning"));
            _startButton.Enabled = false;

            try
            {
                var stats = new ScanStats();
                List<GameEntry> pending = await Task.Run(() => GameScanner.Scan(_client, _quickOnly, OnScanProgress, System.Threading.CancellationToken.None, stats));
                _entries = pending;
                _completed = stats.Completed;
                _candidates = stats.Candidates;
                _pendingCount = stats.Pending;
                _noStatsCount = stats.NoAchievement;
                _unlockedSum = stats.UnlockedSum;
                _sharedCount = stats.Shared;
                _ownershipKnown = stats.OwnershipKnown;

                // 重新扫描后「已全解锁」这一批变了，勾选状态保留但列表要重铺。
                UpdateCounts();

                // 8.21.0：顺手记一个「今天整库解锁了多少 / 一共多少」的点，完成度曲线用
                int totalAchievements = 0;
                foreach (GameEntry entry in _entries)
                {
                    totalAchievements += entry.Total;
                }

                SAM.UI.CompletionHistory.Record((int)Math.Min(int.MaxValue, stats.UnlockedSum), totalAchievements);
            }
            catch (Exception)
            {
                // Steam 没起来 / 管道建不起来时不要弹异常框，退回空清单让用户看到提示。
                _entries = new List<GameEntry>();
            }

            BuildRows();
            SetStatus(Lang.T("batch.found", _entries.Count));
            Mark("scan-refreshed");

            if (_dryRun == false)
            {
                _startButton.Enabled = true;
                UpdateButtons();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing == true)
            {
                Lang.Changed -= OnLanguageChanged;
                _cts?.Dispose();
            }

            base.Dispose(disposing);
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            Text = Lang.T("app.batchTitle", Theme.TitleVersion);
            _titleLabel.Text = Lang.T("batch.title");
            _subtitleLabel.Text = Lang.T("batch.subtitle");

            if (_grid.Columns.Count >= 2)
            {
                _grid.Columns[0].HeaderText = Lang.T("batch.colGame");
                _grid.Columns[1].HeaderText = Lang.T("batch.colResult");
            }

            if (_grid.Columns.Contains("pick") == true)
            {
                _grid.Columns["pick"].HeaderText = Lang.T("batch.colPick");
                _grid.Columns["pick"].ToolTipText = Lang.T("batch.pickHint");
            }

            _startButton.Text = Lang.T("batch.start");
            _stopButton.Text = Lang.T("batch.stop");
            _reportButton.Text = Lang.T("batch.openReport");
            _retryButton.Text = Lang.T("batch.retryFailed");
            _rescanButton.Text = Lang.T("batch.rescan");
            _restoreButton.Text = Lang.T("batch.restore");
            _quickOnlyBox.Text = Lang.T("batch.quickOnly");
            _incrementalBox.Text = Lang.T("batch.incremental");
            _onlyPendingBox.Text = Lang.T("batch.onlyPending");
            _nearlyBox.Text = Lang.T("batch.nearly");
            _closeButton.Text = Lang.T("batch.close");
            FillPresets();
            _languageButton.Text = Lang.NativeName(Lang.Current);
            _statusLabel.Text = string.IsNullOrEmpty(_lastStatus) == true ? Lang.T("batch.scanning") : _lastStatus;
            _languageButton.Glyph = Glyphs.Create(Glyphs.Globe, 14, Theme.TextDim);
            _languageButton.Invalidate();

            UpdateCounts();

            if (_running == false && _scanning == false && _onlyPendingBox.Checked == true)
            {
                BuildRows();
            }
        }

        private void OnPickLanguage(object sender, EventArgs e)
        {
            var menu = LanguageMenu.CreateContextMenu();
            menu.Show(_languageButton, new Point(0, _languageButton.Height + 4));
        }

        private static bool IsSteamRunning()
        {
            try
            {
                return Process.GetProcessesByName("steam").Length > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 真正干活的程序：合并成单 exe 后就是自己（带 game 子命令）。
        /// 环境变量 SAM_BATCH_GAME_EXE 只给自动化测试用，正常运行时不会设置。
        /// </summary>
        private string GameExePath
        {
            get
            {
                string overridePath = Environment.GetEnvironmentVariable("SAM_BATCH_GAME_EXE");
                return string.IsNullOrWhiteSpace(overridePath) == true
                    ? SAM.UI.Self.ExecutablePath
                    : overridePath;
            }
        }

        private async void OnStart(object sender, EventArgs e)
        {
            if (_running == true)
            {
                return;
            }

            if (IsSteamRunning() == false)
            {
                MessageBox.Show(this, Lang.T("batch.msgSteam"), Lang.T("common.warning"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (File.Exists(GameExePath) == false)
            {
                MessageBox.Show(
                    this,
                    Lang.T("launcher.msgMissingFile", Path.GetFileName(GameExePath)),
                    Lang.T("launcher.msgMissingFileTitle"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            Mark("onstart-sender=" + (sender == null ? "null" : sender.GetType().Name) + "-" + (sender is Control c ? c.Text : ""));
            _running = true;
            UpdateButtons();

            try
            {
                if (_entries == null)
                {
                    SetStatus(Lang.T("batch.scanning"));
                    var stats = new ScanStats();
                    _entries = await Task.Run(() => GameScanner.Scan(_client, _quickOnly, OnScanProgress, System.Threading.CancellationToken.None, stats));
                    _completed = stats.Completed;
                    _candidates = stats.Candidates;
                    _pendingCount = stats.Pending;
                    _noStatsCount = stats.NoAchievement;
                    _unlockedSum = stats.UnlockedSum;
                    _sharedCount = stats.Shared;
                    _ownershipKnown = stats.OwnershipKnown;
                    UpdateCounts();
                    BuildRows();

                    if (_entries.Count == 0)
                    {
                        SetStatus(Lang.T("batch.found", 0));
                        return;
                    }
                }

                // 8.10.0：列表是整个库，但真正能解锁的只有「有成就定义 + 还没全解锁」的那些；
                // 没有成就的跑子进程只会空转，已全解锁的跑了也没意义。
                List<GameEntry> work = new List<GameEntry>(_entries.Count);
                foreach (GameEntry entry in _entries)
                {
                    // 黑名单：永久排除，不进执行队列
                    if (AppSettings.IsBlacklisted(entry.AppId) == true)
                    {
                        continue;
                    }

                    if (entry.HasAchievementData == true && entry.Completed == false)
                    {
                        work.Add(entry);
                    }
                }

                if (work.Count == 0)
                {
                    SetStatus(Lang.T("batch.nothingToDo"));
                    return;
                }

                // 8.20.0：勾了就用勾的（列表里勾选 ≠ 全库），没勾就照旧整库。
                if (_picked.Count > 0)
                {
                    var whitelist = new List<GameEntry>(_picked.Count);
                    foreach (GameEntry entry in work)
                    {
                        if (_picked.Contains(entry.AppId) == true)
                        {
                            whitelist.Add(entry);
                        }
                    }

                    work = whitelist;
                    if (work.Count == 0)
                    {
                        SetStatus(Lang.T("batch.pickNone"));
                        return;
                    }
                }

                if (_retryOnly == true)
                {
                    var retry = new List<GameEntry>(_failedIds.Count);
                    foreach (GameEntry entry in work)
                    {
                        if (_failedIds.Contains(entry.AppId) == true)
                        {
                            retry.Add(entry);
                        }
                    }

                    work = retry;
                    if (work.Count == 0)
                    {
                        SetStatus(Lang.T("batch.retryNone"));
                        return;
                    }
                }

                // 8.21.0：这一趟的 session —— 子进程写快照时带上，「撤销本次」按它分组。
                _session = SAM.UI.Sessions.NewId();

                // 8.21.0：这批里有 VAC / 竞技反作弊的款就先说清楚（只是提示，不拦）
                var workPairs = new List<(uint AppId, string Name)>(work.Count);
                foreach (GameEntry entry in work)
                {
                    workPairs.Add((entry.AppId, entry.Name));
                }

                List<(uint AppId, string Name, string Reason)> risky = SAM.UI.RiskList.RiskyGames(workPairs);
                if (risky.Count > 0)
                {
                    var listed = new List<string>();
                    for (int index = 0; index < risky.Count && index < 6; index++)
                    {
                        listed.Add("· " + risky[index].Name + "（" + risky[index].Reason + "）");
                    }

                    string body = Lang.T("batch.riskHead", risky.Count) + "\n" +
                                  string.Join("\n", listed) + (risky.Count > 6 ? "\n…" : string.Empty) + "\n\n" +
                                  Lang.T("batch.riskTail");
                    DialogResult riskAnswer = MessageBox.Show(
                        this,
                        body,
                        Lang.T("batch.riskTitle"),
                        MessageBoxButtons.OKCancel,
                        MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2);
                    if (riskAnswer != DialogResult.OK)
                    {
                        SetStatus(Lang.T("batch.riskCancelled"));
                        return;
                    }
                }

                _cts = new CancellationTokenSource();

                // 自动化测试用：只处理前 N 款（正常运行时不会设置，等于整库全跑）。
                int total = work.Count;
                int limit = 0;
                if (int.TryParse(Environment.GetEnvironmentVariable("SAM_BATCH_LIMIT"), out limit) == true && limit > 0)
                {
                    total = Math.Min(total, limit);
                }

                // 8.11.0：进度条按「还差多少条成就」加权，1000 条的长游戏不再和 3 条的一样占一格。
                var weights = new int[total];
                int weightSum = 0;
                for (int index = 0; index < total; index++)
                {
                    int weight = work[index].Total > work[index].Unlocked
                        ? work[index].Total - work[index].Unlocked
                        : 1;
                    weights[index] = Math.Max(1, Math.Min(weight, 8000));
                    weightSum += weights[index];
                }

                _progress.Maximum = Math.Max(total, weightSum);
                _progress.Value = 0;

                // 8.10.2：开跑前先把「整库多少 / 这一轮处理多少 / 跳过多少」说清楚。
                SetStatus(Lang.T("batch.plan", _entries.Count, total, Math.Max(0, _entries.Count - total)));

                int ok = 0;
                int skipped = 0;
                int failed = 0;
                int unlockedTotal = 0;
                int done = 0;
                int next = -1;
                var lines = new string[_entries.Count];
                var allDone = new List<uint>();
                var gate = new object();

                // 每款游戏都要单独起一个子进程（Steam 的 AppID 是进程级的），
                // 串行跑整库要四十分钟，所以开几条流水线同时推。
                int workers = ResolveWorkerCount(total);
                var jobs = new List<Task>(workers);

                for (int slot = 0; slot < workers; slot++)
                {
                    jobs.Add(Task.Run(async () =>
                    {
                        while (true)
                        {
                            int index = System.Threading.Interlocked.Increment(ref next);
                            if (index >= total || _cts.IsCancellationRequested == true)
                            {
                                return;
                            }

                            // 只跑能跑的那些（work 已过滤），行号沿用它自己在表格里的位置。
                            GameEntry entry = work[index];
                            InvokeUi(() => SetResult(entry, Lang.T("batch.resultRunning")));

                            // 增量：上次已经确认「没有成就数据 / 不是自己的」，30 天内别再白拉一个子进程。
                            if (_retryOnly == false && _incrementalBox.Checked == true && _state.ShouldSkip(entry.AppId) == true)
                            {
                                int skippedNow;
                                lock (gate)
                                {
                                    skipped++;
                                    skippedNow = ++done;
                                    lines[index] = $"{entry.Name}\t{entry.AppId}\tknown\t0\t0\t{Lang.T("batch.resultKnownEmpty")}";
                                }

                                InvokeUi(() =>
                                {
                                    SetResult(entry, Lang.T("batch.resultKnownEmpty"));
                                    _progress.Value = Math.Min(_progress.Value + weights[index], _progress.Maximum);
                                });

                                continue;
                            }

                            await PaceDelayAsync(_cts.Token).ConfigureAwait(false);

                            BatchResult result = await GameRunner.RunAsync(entry.AppId, GameExePath, _cts.Token, _session).ConfigureAwait(false);

                            string text;
                            string kind = result.Kind;
                            switch (kind)
                            {
                                case "ok":
                                    lock (gate)
                                    {
                                        ok++;
                                        unlockedTotal += result.Unlocked;
                                    }

                                    text = Lang.T("batch.resultUnlocked", result.Unlocked, result.ProtectedSkipped);
                                    break;

                                case "protected":
                                    lock (gate)
                                    {
                                        skipped++;
                                    }

                                    // 全是受保护成就 = 本工具没有可写的了，一并算「已全解锁」侧，
                                    // 免得下次又起一遍子进程。
                                    entry.Completed = true;
                                    allDone.Add(entry.AppId);
                                    text = Lang.T("batch.resultProtected", result.ProtectedSkipped);
                                    break;

                                case "empty":
                                    lock (gate)
                                    {
                                        skipped++;
                                    }

                                    // 子进程说「一条都没得写」：分清是没成就、本来全解锁、还是只有读不到状态的。
                                    entry.Completed = true;
                                    allDone.Add(entry.AppId);
                                    if (result.Total == 0)
                                    {
                                        text = Lang.T("batch.resultNoAch");
                                    }
                                    else if (result.AlreadyUnlocked >= result.Total)
                                    {
                                        text = Lang.T("batch.resultAlreadyAll", result.AlreadyUnlocked, result.Total);
                                    }
                                    else
                                    {
                                        text = Lang.T("batch.resultNoWritable");
                                    }

                                    break;

                                case "refused":
                                    lock (gate)
                                    {
                                        skipped++;
                                    }

                                    entry.Completed = true;
                                    allDone.Add(entry.AppId);
                                    text = Lang.T("batch.resultRefused", result.ProtectedSkipped);
                                    break;

                                case "not-owned":
                                    lock (gate)
                                    {
                                        skipped++;
                                    }

                                    // 扫描说拥有、子进程却拿不到统计（试玩结束 / 已下架 / 撤权）：
                                    // 本工具对它无能为力，记成「已处理」，别每次重跑。
                                    entry.Completed = true;
                                    allDone.Add(entry.AppId);
                                    text = Lang.T("batch.resultNotOwned");
                                    break;

                                case "failed":
                                    if (string.Equals(result.Message, "schema", StringComparison.OrdinalIgnoreCase) == true)
                                    {
                                        // 没有成就定义、Steam 也没给：跳过，不算失败
                                        lock (gate)
                                        {
                                            skipped++;
                                        }

                                        kind = "empty";
                                        text = Lang.T("batch.resultNoSchema");
                                        break;
                                    }

                                    if (result.Message != null &&
                                        result.Message.StartsWith("exit 3", StringComparison.OrdinalIgnoreCase) == true)
                                    {
                                        // 子进程连 Steam 都初始化不了（试玩 / 已撤权的测试版）：跳过，不算失败
                                        lock (gate)
                                        {
                                            skipped++;
                                        }

                                        kind = "unsupported";
                                        text = Lang.T("batch.resultUnsupported");
                                        break;
                                    }

                                    goto default;

                                default:
                                    lock (gate)
                                    {
                                        failed++;
                                    }

                                    text = Lang.T("batch.resultFailed", result.Message ?? "?");
                                    break;
                            }

                            int finished;
                            lock (gate)
                            {
                                finished = ++done;
                                lines[index] = $"{entry.Name}\t{entry.AppId}\t{kind}\t{result.Unlocked}\t{result.ProtectedSkipped}\t{text}";

                                // 账本：断点续跑与增量都靠它；失败项单独记下来给「只重试失败」。
                                _state.Record(entry.AppId, kind, result.Unlocked);
                                if (string.Equals(kind, "failed", StringComparison.OrdinalIgnoreCase) == true)
                                {
                                    _failedIds.Add(entry.AppId);
                                }
                                else
                                {
                                    _failedIds.Remove(entry.AppId);
                                }

                                if (string.IsNullOrEmpty(result.Backup) == false)
                                {
                                    _backups.Add((entry.AppId, result.Backup));
                                }

                                if (finished % 25 == 0)
                                {
                                    _state.Save();
                                }
                            }

                            InvokeUi(() =>
                            {
                                SetResult(entry, text);
                                _progress.Value = Math.Min(_progress.Value + weights[index], _progress.Maximum);

                                if (finished % 3 == 0 || finished == total)
                                {
                                    SetStatus(Lang.T("batch.progressCount", finished, total, ok, skipped));
                                }
                            });
                        }
                    }));
                }

                await Task.WhenAll(jobs).ConfigureAwait(true);

                _state.Save();

                // 「一条都没得写」的结论写回名单缓存：下次扫描直接算已全解锁。
                if (allDone.Count > 0)
                {
                    ScanCache.MarkCompleted(allDone);
                    UpdateCounts();
                }

                string summary = Lang.T("batch.summary", ok, skipped, failed, unlockedTotal);
                SetStatus(summary);

                // 8.11.0：跑完给个提示（任务栏闪一下），窗口不在前台也能注意到。
                FlashTaskbar();

                var ordered = new List<string>(lines.Length);
                var reasons = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in lines)
                {
                    if (line == null)
                    {
                        continue;
                    }

                    ordered.Add(line);
                    string[] cells = line.Split('\t');
                    if (cells.Length > 2)
                    {
                        reasons[cells[2]] = reasons.TryGetValue(cells[2], out int seen) == true ? seen + 1 : 1;
                    }
                }

                var reasonLines = new List<string>(reasons.Count);
                foreach (KeyValuePair<string, int> pair in reasons)
                {
                    reasonLines.Add(pair.Key + "=" + pair.Value);
                }

                reasonLines.Sort(StringComparer.OrdinalIgnoreCase);
                _lastReport = WriteReport(ordered, summary, string.Join(" ", reasonLines));
                _reportButton.Enabled = _lastReport != null;
                _retryButton.Enabled = _failedIds.Count > 0 && _running == false;
            _rescanButton.Enabled = _running == false && _scanning == false;
                _restoreButton.Enabled = _backups.Count > 0 && _running == false;

                // 8.20.0：配了推送地址就把结论推出去（含失败数，方便人在外面决定要不要回来重试）
                // 8.21.0：改成事件化（done / fail），并受免打扰时段约束
                if (SAM.UI.Webhook.Enabled == true)
                {
                    string push = Lang.T("batch.pushText", total, ok, skipped, failed, unlockedTotal) + "  ·  " + _session;
                    await SAM.UI.Webhook.NotifyAsync(failed > 0 ? "fail" : "done", push);
                }
            }
            finally
            {
                _running = false;
                _cts?.Dispose();
                _cts = null;
                _retryOnly = false;
                UpdateButtons();
            }
        }

        /// <summary>只重试上一轮失败的那些（失败清单存在 BatchState 里，关掉窗口也还在）。</summary>
        private async void OnRetryFailed(object sender, EventArgs e)
        {
            if (_running == true)
            {
                return;
            }

            if (_failedIds.Count == 0)
            {
                foreach (uint id in _state.FailedAppIds())
                {
                    _failedIds.Add(id);
                }
            }

            if (_failedIds.Count == 0)
            {
                SetStatus(Lang.T("batch.retryNone"));
                return;
            }

            _retryOnly = true;
            OnStart(this, EventArgs.Empty);
            await Task.CompletedTask;
        }

        /// <summary>撤销本次解锁：把这一轮动过的游戏按各自快照还原回去。</summary>
        private async void OnRestore(object sender, EventArgs e)
        {
            if (_running == true || _backups.Count == 0)
            {
                return;
            }

            var answer = MessageBox.Show(
                this,
                Lang.T("batch.restoreConfirm", _backups.Count),
                Lang.T("batch.restore"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (answer != DialogResult.Yes)
            {
                return;
            }

            _running = true;
            UpdateButtons();
            SetStatus(Lang.T("batch.restoreRunning", 0, _backups.Count));

            int done = 0;
            int restored = 0;

            try
            {
                foreach ((uint appId, string backup) in _backups)
                {
                    BatchResult result = await GameRunner.RestoreAsync(appId, GameExePath, backup, System.Threading.CancellationToken.None)
                        .ConfigureAwait(true);

                    done++;
                    if (string.Equals(result.Kind, "restored", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        restored++;
                    }

                    SetStatus(Lang.T("batch.restoreRunning", done, _backups.Count));
                }
            }
            finally
            {
                _running = false;
                _backups.Clear();
                _restoreButton.Enabled = false;
                UpdateButtons();
            }

            SetStatus(Lang.T("batch.restoreDone", restored));
        }

        /// <summary>同时跑几款：按可用内存与核数自动算（BatchThrottle），SAM_BATCH_WORKERS 仍可覆盖。</summary>
        private static int ResolveWorkerCount(int total)
        {
            return BatchThrottle.Resolve(total);
        }

        /// <summary>款间节奏：基础间隔 + 随机抖动；0 表示不等待。取消时直接返回。</summary>
        private static async Task PaceDelayAsync(CancellationToken token)
        {
            int delay = AppSettings.UnlockDelayMs;
            if (delay <= 0)
            {
                return;
            }

            int jitter = Math.Max(0, AppSettings.UnlockJitterMs);
            int wait = delay + (jitter > 0 ? Random.Shared.Next(jitter + 1) : 0);
            if (wait <= 0)
            {
                return;
            }

            try
            {
                await Task.Delay(wait, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // 停止批次时不等了
            }
        }

        /// <summary>worker 线程动界面统一走这里。</summary>
        private void InvokeUi(Action action)
        {
            if (IsDisposed == true)
            {
                return;
            }

            try
            {
                if (InvokeRequired == true)
                {
                    BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (Exception)
            {
                // 窗口已经关了，什么都不用做
            }
        }

        /// <summary>勾选框改了就记进白名单（行号会因排序/过滤变化，所以按 appId 记）。</summary>
        private void OnGridCellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0)
            {
                return;
            }

            if (string.Equals(_grid.Columns[e.ColumnIndex].Name, "pick", StringComparison.Ordinal) == false)
            {
                return;
            }

            GameEntry entry = EntryAt(e.RowIndex);
            if (entry == null)
            {
                return;
            }

            bool picked = _grid.Rows[e.RowIndex].Cells["pick"].Value is bool value && value == true;
            if (picked == true)
            {
                _picked.Add(entry.AppId);
            }
            else
            {
                _picked.Remove(entry.AppId);
            }

            UpdatePickedHint();
        }

        /// <summary>白名单有货时在状态行上说清楚，别让人以为还在跑整库。</summary>
        private void UpdatePickedHint()
        {
            if (_picked.Count == 0)
            {
                return;
            }

            SetStatus(Lang.T("batch.pickHint", _picked.Count));
        }

        private void SetAllPicked(bool picked)
        {
            _picked.Clear();
            if (picked == true)
            {
                foreach (GameEntry entry in _entries ?? new List<GameEntry>())
                {
                    if (entry.RowIndex >= 0)
                    {
                        _picked.Add(entry.AppId);
                    }
                }
            }

            BuildRows();
            SetStatus(_picked.Count == 0 ? string.Empty : Lang.T("batch.pickHint", _picked.Count));
        }

        private void BuildRows()
        {
            if (_entries == null)
            {
                return;
            }

            bool onlyPending = _onlyPendingBox != null && _onlyPendingBox.Checked == true;
            bool skipNoStats = onlyPending || _quickOnly;
            bool nearly = _nearlyBox != null && _nearlyBox.Checked == true;

            // 8.11.0：先按条件挑出这一屏要显示的，再按用户点的列排序。
            var view = new List<GameEntry>(_entries.Count);
            foreach (GameEntry entry in _entries)
            {
                // 8.10.0：列表 = 整个库。已全解锁、无成就的也在，只是结果列先写明状态；
                // 勾「只看待解锁」时把这两类折掉。
                if (skipNoStats == true && entry.HasAchievementData == false)
                {
                    entry.RowIndex = -1;
                    continue;
                }

                if (onlyPending == true && entry.Completed == true)
                {
                    entry.RowIndex = -1;
                    continue;
                }

                // 8.18.0：「就差一点」= 有成就、还没满，且只差 1–3 项。
                if (nearly == true)
                {
                    int remaining = entry.Total - entry.Unlocked;
                    if (entry.HasAchievementData == false || entry.Completed == true || remaining < 1 || remaining > 3)
                    {
                        entry.RowIndex = -1;
                        continue;
                    }
                }

                if (_searchText.Length > 0 && entry.Name.IndexOf(_searchText, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    entry.RowIndex = -1;
                    continue;
                }

                // 8.21.0：预设里的两个临时视图
                if (_showPickedOnly == true && _picked.Contains(entry.AppId) == false)
                {
                    entry.RowIndex = -1;
                    continue;
                }

                if (_showFailedOnly == true && _failedIds.Contains(entry.AppId) == false)
                {
                    entry.RowIndex = -1;
                    continue;
                }

                view.Add(entry);
            }

            switch (_sortMode)
            {
                case 1:
                    view.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
                    break;
                case 2:
                    view.Sort((a, b) => string.Compare(b.Name, a.Name, StringComparison.OrdinalIgnoreCase));
                    break;
                case 3:
                    view.Sort((a, b) =>
                    {
                        int rankA = a.HasAchievementData == false ? 2 : (a.Completed == true ? 1 : 0);
                        int rankB = b.HasAchievementData == false ? 2 : (b.Completed == true ? 1 : 0);
                        return rankA != rankB ? rankA.CompareTo(rankB) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                    });
                    break;
            }

            // 上千行一行行 Add 会明显卡；挂起布局再一次性铺进去。
            _grid.SuspendLayout();
            try
            {
                foreach (GameEntry entry in view)
                {
                    string text = string.Empty;
                    if (entry.Completed == true)
                    {
                        text = entry.Total > 0
                            ? Lang.T("batch.resultComplete", entry.Unlocked, entry.Total)
                            : Lang.T("batch.resultCompleteNoData");
                    }
                    else if (entry.HasAchievementData == false)
                    {
                        text = Lang.T("batch.noStats");
                    }
                    else if (nearly == true && entry.Total > 0)
                    {
                        text = Lang.T("batch.remaining", entry.Total - entry.Unlocked);
                    }

                    string label = entry.Shared == true ? Lang.T("owned.tagFmt", entry.Name) : entry.Name;

                    // 8.21.0：VAC / 竞技反作弊的款在名单里打个记号（只是提示，不禁用）
                    if (SAM.UI.RiskList.IsRisky(entry.AppId, entry.Name) == true)
                    {
                        label = "⚠ " + label;
                    }

                    bool blacklisted = AppSettings.IsBlacklisted(entry.AppId);
                    if (blacklisted == true)
                    {
                        label = "🚫 " + label;
                        text = string.IsNullOrEmpty(text) == true ? Lang.T("batch.blacklisted") : text + " · " + Lang.T("batch.blacklisted");
                    }

                    bool picked = _picked.Contains(entry.AppId);
                    int index = _grid.Columns.Contains("cover") == true
                        ? _grid.Rows.Add(null, label, text, picked)
                        : _grid.Rows.Add(label, text, picked);
                    entry.RowIndex = index;

                    if (entry.Completed == true || entry.HasAchievementData == false)
                    {
                        _grid.Rows[index].DefaultCellStyle.ForeColor = Theme.TextDim;
                    }
                    else if (blacklisted == true)
                    {
                        _grid.Rows[index].DefaultCellStyle.ForeColor = Theme.TextMuted;
                    }
                }
            }
            finally
            {
                _grid.ResumeLayout();
            }

            UpdateCounts();
            LoadVisibleCovers();
        }

        /// <summary>8.11.0：封面只在勾选时才加载，而且只加载当前看得见的那几行（本地素材，毫秒级）。</summary>
        private void LoadVisibleCovers()
        {
            if (_coverBox == null || _coverBox.Checked == false || _grid.Columns.Contains("cover") == false)
            {
                return;
            }

            if (_grid.Rows.Count == 0)
            {
                return;
            }

            int first = _grid.FirstDisplayedScrollingRowIndex;
            if (first < 0)
            {
                first = 0;
            }

            int visible = Math.Max(1, _grid.DisplayedRowCount(true));
            int last = Math.Min(_grid.Rows.Count - 1, first + visible + 2);

            for (int index = first; index <= last; index++)
            {
                AttachCover(index);
            }
        }

        private void AttachCover(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _grid.Rows.Count)
            {
                return;
            }

            DataGridViewRow row = _grid.Rows[rowIndex];
            if (row.Tag != null)
            {
                return;
            }

            GameEntry entry = EntryAt(rowIndex);
            if (entry == null)
            {
                row.Tag = "skip";
                return;
            }

            try
            {
                if (_covers == null)
                {
                    _covers = new ImageList { ImageSize = new Size(64, 36), ColorDepth = ColorDepth.Depth32Bit };
                }

                string key = entry.AppId.ToString();
                if (_covers.Images.ContainsKey(key) == false)
                {
                    string root = SteamLibrary.GetInstallPath();
                    string art = string.IsNullOrEmpty(root) ? null : SteamLibrary.FindLocalArt(root, entry.AppId);
                    if (string.IsNullOrEmpty(art) == false && File.Exists(art) == true)
                    {
                        using var source = Image.FromFile(art);
                        _covers.Images.Add(key, new Bitmap(source, new Size(64, 36)));
                    }
                }

                if (_covers.Images.ContainsKey(key) == true)
                {
                    row.Cells["cover"].Value = _covers.Images[key];
                }

                row.Tag = "done";
            }
            catch (Exception)
            {
                row.Tag = "skip";
            }
        }

        /// <summary>按表格行号找回对应的游戏条目（排序 / 过滤之后行号和 _entries 不再一一对应）。</summary>
        private GameEntry EntryAt(int rowIndex)
        {
            if (_entries == null)
            {
                return null;
            }

            foreach (GameEntry entry in _entries)
            {
                if (entry.RowIndex == rowIndex)
                {
                    return entry;
                }
            }

            return null;
        }

        private void ApplyCoverMode()
        {
            bool wanted = _coverBox.Checked;

            _grid.SuspendLayout();
            try
            {
                if (wanted == true)
                {
                    if (_grid.Columns.Contains("cover") == false)
                    {
                        var column = new DataGridViewImageColumn
                        {
                            Name = "cover",
                            HeaderText = string.Empty,
                            Width = 72,
                            ImageLayout = DataGridViewImageCellLayout.Zoom,
                            FillWeight = 12,
                        };

                        _grid.Columns.Insert(0, column);
                    }

                    _grid.RowTemplate.Height = 40;
                    _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
                }
                else
                {
                    if (_grid.Columns.Contains("cover") == true)
                    {
                        _grid.Columns.Remove("cover");
                    }

                    _grid.RowTemplate.Height = 22;
                }
            }
            finally
            {
                _grid.ResumeLayout();
            }

            BuildRows();
        }

        private void OnGridHeaderClick(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.ColumnIndex < 0)
            {
                return;
            }

            string name = _grid.Columns[e.ColumnIndex].Name;
            if (string.Equals(name, "cover", StringComparison.Ordinal) == true)
            {
                return;
            }

            if (string.Equals(name, "game", StringComparison.Ordinal) == true)
            {
                _sortMode = _sortMode == 1 ? 2 : 1;
            }
            else
            {
                _sortMode = _sortMode == 3 ? 0 : 3;
            }

            BuildRows();
        }

        private ContextMenuStrip BuildRowMenu()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkToolStripRenderer(),
                BackColor = Theme.SurfaceAlt,
                ForeColor = Theme.Text,
                ShowImageMargin = false,
            };
            var open = new ToolStripMenuItem(Lang.T("batch.menuOpen"));
            open.Click += async (sender, e) => await OpenSelectedGameAsync();
            var rescan = new ToolStripMenuItem(Lang.T("batch.menuRescan"));
            rescan.Click += async (sender, e) => await RescanSelectedAsync();
            var restore = new ToolStripMenuItem(Lang.T("batch.menuRestore"));
            restore.Click += async (sender, e) => await RestoreSelectedAsync();
            var copy = new ToolStripMenuItem(Lang.T("batch.menuCopyId"));
            copy.Click += (sender, e) =>
            {
                GameEntry entry = SelectedEntry();
                if (entry != null)
                {
                    try
                    {
                        Clipboard.SetText(entry.AppId.ToString());
                    }
                    catch (Exception)
                    {
                    }
                }
            };

            var blacklist = new ToolStripMenuItem();
            blacklist.Click += (sender, e) =>
            {
                GameEntry entry = SelectedEntry();
                if (entry == null)
                {
                    return;
                }

                bool on = !AppSettings.IsBlacklisted(entry.AppId);
                AppSettings.SetBlacklisted(entry.AppId, on);
                AppSettings.Save();
                BuildRows();
            };

            menu.Items.Add(open);
            menu.Items.Add(rescan);
            menu.Items.Add(restore);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(copy);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(blacklist);

            // 8.20.0：勾选白名单的批量操作
            var pickAll = new ToolStripMenuItem(Lang.T("batch.pickAll"));
            pickAll.Click += (sender, e) => SetAllPicked(true);
            var pickNone = new ToolStripMenuItem(Lang.T("batch.pickClear"));
            pickNone.Click += (sender, e) => SetAllPicked(false);

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(pickAll);
            menu.Items.Add(pickNone);

            menu.Opening += (sender, e) =>
            {
                GameEntry entry = SelectedEntry();
                bool has = entry != null;
                bool blocked = has && AppSettings.IsBlacklisted(entry.AppId);
                blacklist.Text = Lang.T(blocked ? "batch.menuUnblacklist" : "batch.menuBlacklist");
                blacklist.Enabled = has;
            };

            return menu;
        }

        private GameEntry SelectedEntry()
        {
            if (_grid.CurrentRow == null)
            {
                return null;
            }

            return EntryAt(_grid.CurrentRow.Index);
        }

        private Task OpenSelectedGameAsync()
        {
            GameEntry entry = SelectedEntry();
            if (entry == null)
            {
                return Task.CompletedTask;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = GameExePath,
                    Arguments = "game " + entry.AppId.ToString(),
                    UseShellExecute = true,
                });
            }
            catch (Exception)
            {
            }

            return Task.CompletedTask;
        }

        private async Task RescanSelectedAsync()
        {
            GameEntry entry = SelectedEntry();
            if (entry == null || _running == true)
            {
                return;
            }

            SetResult(entry, Lang.T("batch.resultRunning"));
            BatchResult result = await GameRunner.RunAsync(entry.AppId, GameExePath, CancellationToken.None).ConfigureAwait(true);
            string text = Describe(result);
            SetResult(entry, text);
            _state.Record(entry.AppId, result.Kind, result.Unlocked);

            if (string.Equals(result.Kind, "ok", StringComparison.OrdinalIgnoreCase) == false)
            {
                entry.Completed = true;
                ScanCache.MarkCompleted(new[] { entry.AppId });
            }

            UpdateCounts();
        }

        private async Task RestoreSelectedAsync()
        {
            GameEntry entry = SelectedEntry();
            if (entry == null || _running == true)
            {
                return;
            }

            string root = System.IO.Path.Combine(
                SAM.UI.AppPaths.DataDirectory,
                "backup",

                entry.AppId.ToString());

            if (Directory.Exists(root) == false)
            {
                SetStatus(Lang.T("batch.menuNoBackup"));
                return;
            }

            string newest = null;
            DateTime newestTime = DateTime.MinValue;
            foreach (string file in Directory.GetFiles(root, "*.json"))
            {
                DateTime time = File.GetLastWriteTimeUtc(file);
                if (time > newestTime)
                {
                    newestTime = time;
                    newest = file;
                }
            }

            if (newest == null)
            {
                SetStatus(Lang.T("batch.menuNoBackup"));
                return;
            }

            SetResult(entry, Lang.T("batch.restoreRunning", 0, 1));
            BatchResult result = await GameRunner.RestoreAsync(entry.AppId, GameExePath, newest, CancellationToken.None).ConfigureAwait(true);
            SetResult(entry, Lang.T("batch.restored") + " " + result.Kind);
            UpdateCounts();
        }

        private string Describe(BatchResult result)
        {
            switch (result.Kind)
            {
                case "ok":
                    return Lang.T("batch.resultUnlocked", result.Unlocked, result.ProtectedSkipped);
                case "protected":
                    return Lang.T("batch.resultProtected", result.ProtectedSkipped);
                case "refused":
                    return Lang.T("batch.resultRefused", result.ProtectedSkipped);
                case "empty":
                    if (result.Total == 0)
                    {
                        return Lang.T("batch.resultNoAch");
                    }

                    return result.AlreadyUnlocked >= result.Total
                        ? Lang.T("batch.resultAlreadyAll", result.AlreadyUnlocked, result.Total)
                        : Lang.T("batch.resultNoWritable");
                case "unsupported":
                    return Lang.T("batch.resultUnsupported");
                case "not-owned":
                    return Lang.T("batch.resultNotOwned");
                default:
                    return Lang.T("batch.resultFailed", result.Message ?? "?");
            }
        }

        /// <summary>顶部的账：库内多少款、有成就多少款、待解锁多少款、已全解锁多少款，以及累计成就条数。</summary>
        private void UpdateCounts()
        {
            if (_countsLabel == null || _countsLabel.IsDisposed == true)
            {
                return;
            }

            if (_candidates <= 0)
            {
                _countsLabel.Text = string.Empty;
                return;
            }

            int completed = 0;
            int pending = 0;
            foreach (GameEntry entry in _entries)
            {
                if (AppSettings.IsBlacklisted(entry.AppId) == true)
                {
                    continue;
                }

                if (entry.Completed == true)
                {
                    completed++;
                }
                else if (entry.HasAchievementData == true)
                {
                    pending++;
                }
            }

            string first = Lang.T("batch.counts2", _candidates, _candidates - _noStatsCount, pending, completed);

            // 8.17.0：拿得到自有集合时，把「其中家人共享 N 款」接在后面（拿不到就不提这一行）。
            if (_ownershipKnown == true && _sharedCount > 0)
            {
                first += " · " + Lang.T("owned.countShared", _sharedCount);
            }

            if (_unlockedSum > 0)
            {
                _countsLabel.Text = first + Environment.NewLine + Lang.T("batch.achievements", _unlockedSum);
            }
            else
            {
                _countsLabel.Text = first;
            }
        }

        private void OnToggleShowAll(object sender, EventArgs e)
        {
            if (_running == true || _scanning == true)
            {
                return;
            }

            BuildRows();
        }

        /// <summary>把当前语言的预设名字填进下拉框（切语言时也调）。</summary>
        private void FillPresets()
        {
            if (_presetBox == null)
            {
                return;
            }

            _applyingPreset = true;
            try
            {
                _presetBox.Items.Clear();
                foreach (string key in PresetKeys)
                {
                    _presetBox.Items.Add(Lang.T(key));
                }

                _presetBox.SelectedIndex = Math.Max(0, Math.Min(_presetIndex, _presetBox.Items.Count - 1));
            }
            finally
            {
                _applyingPreset = false;
            }
        }

        /// <summary>
        /// 8.21.0：应用筛选预设。预设只改「看什么」的三个开关 + 两个临时视图过滤，
        /// 不动「要跑什么」（真正的跑批范围仍由勾选 / 重试决定）。
        /// </summary>
        private void ApplyPreset(int index, bool remember)
        {
            _presetIndex = Math.Max(0, Math.Min(index, PresetIds.Length - 1));
            _showPickedOnly = false;
            _showFailedOnly = false;

            bool pending = false;
            bool nearly = false;
            bool quick = false;

            switch (PresetIds[_presetIndex])
            {
                case "pending":
                    pending = true;
                    break;
                case "nearly":
                    pending = true;
                    nearly = true;
                    break;
                case "quick":
                    pending = true;
                    quick = true;
                    break;
                case "picked":
                    pending = true;
                    _showPickedOnly = true;
                    break;
                case "failed":
                    pending = true;
                    _showFailedOnly = true;
                    break;
            }

            _applyingPreset = true;
            try
            {
                if (_onlyPendingBox != null && _onlyPendingBox.Checked != pending)
                {
                    _onlyPendingBox.Checked = pending;
                }

                if (_nearlyBox != null && _nearlyBox.Checked != nearly)
                {
                    _nearlyBox.Checked = nearly;
                }

                if (_quickOnlyBox != null && _quickOnlyBox.Checked != quick)
                {
                    _quickOnlyBox.Checked = quick;
                }

                _quickOnly = quick;

                if (_presetBox != null && _presetBox.SelectedIndex != _presetIndex)
                {
                    _presetBox.SelectedIndex = _presetIndex;
                }
            }
            finally
            {
                _applyingPreset = false;
            }

            if (remember == true)
            {
                SAM.UI.AppSettings.FilterPreset = PresetIds[_presetIndex];
                SAM.UI.AppSettings.Save();
            }

            BuildRows();
        }

        /// <summary>上次用的预设（找不到就回「全部」）。</summary>
        private static int PresetIndexOf(string id)
        {
            if (string.IsNullOrEmpty(id) == true)
            {
                return 0;
            }

            int index = Array.IndexOf(PresetIds, id);
            return index < 0 ? 0 : index;
        }

        private void SetResult(GameEntry entry, string text)
        {
            if (entry.RowIndex < 0 || entry.RowIndex >= _grid.Rows.Count)
            {
                return;
            }

            _grid.Rows[entry.RowIndex].Cells[1].Value = text;
        }

        /// <summary>扫描进度：worker 线程回调，切回 UI 线程再动控件。</summary>
        private void OnScanProgress(int done, int total, int found)
        {
            if (IsDisposed == true || _statusLabel.IsDisposed == true)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action(() => SetStatus(Lang.T("batch.scanProgress", done, total, found))));
            }
            catch (Exception)
            {
            }
        }
        private void SetStatus(string text)
        {
            _lastStatus = text;
            _statusLabel.Text = text;
        }

        private void UpdateButtons()
        {
            _startButton.Enabled = _running == false;
            _stopButton.Enabled = _running == true;
            _retryButton.Enabled = _running == false && _failedIds.Count > 0;
            _rescanButton.Enabled = _running == false && _scanning == false;
            _restoreButton.Enabled = _running == false && _backups.Count > 0;
            _closeButton.Text = Lang.T("batch.close");
        }

        private void FlashTaskbar()
        {
            try
            {
                if (IsHandleCreated == true)
                {
                    FlashWindow(Handle, true);
                }
            }
            catch (Exception)
            {
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool FlashWindow(IntPtr handle, bool invert);

        private string WriteReport(List<string> lines, string summary, string reasons = null)
        {
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string baseName = Path.Combine(AppContext.BaseDirectory, "batch-report-" + stamp);

                var builder = new System.Text.StringBuilder();
                builder.AppendLine("Steam Achievement Manager " + Theme.TitleVersion + " · batch report");
                builder.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                builder.AppendLine(summary);
                if (string.IsNullOrEmpty(reasons) == false)
                {
                    builder.AppendLine(Lang.T("batch.reportReasons") + " " + reasons);
                }

                builder.AppendLine();
                builder.AppendLine("game\tappid\tresult\tunlocked\tprotectedSkipped\ttext");
                foreach (string line in lines)
                {
                    builder.AppendLine(line);
                }

                string path = baseName + ".txt";
                File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(true));

                // 同一份数据再落两份机器可读的：CSV 直接丢进表格，JSON 给脚本/后续版本读。
                WriteCsv(baseName + ".csv", lines);
                WriteJson(baseName + ".json", summary, lines, reasons);
                WriteMarkdown(baseName + ".md", summary, lines, reasons);

                return path;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void WriteCsv(string path, List<string> lines)
        {
            try
            {
                var builder = new System.Text.StringBuilder();
                builder.AppendLine("game,appid,result,unlocked,protectedSkipped,text");
                foreach (string line in lines)
                {
                    string[] cells = line.Split('\t');
                    for (int index = 0; index < cells.Length; index++)
                    {
                        if (index > 0)
                        {
                            builder.Append(',');
                        }

                        builder.Append(Quote(cells[index]));
                    }

                    builder.AppendLine();
                }

                File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(true));
            }
            catch (Exception)
            {
            }
        }

        private static string Quote(string text)
        {
            text ??= string.Empty;
            if (text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0)
            {
                return text;
            }

            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>8.21.0：同一份结果再出一份 Markdown（贴到 issue / 群里直接能看）。</summary>
        private static void WriteMarkdown(string path, string summary, List<string> lines, string reasons)
        {
            try
            {
                var builder = new System.Text.StringBuilder();
                builder.AppendLine("# Steam Achievement Manager · 批量报告");
                builder.AppendLine();
                builder.AppendLine("- 版本：" + Theme.TitleVersion);
                builder.AppendLine("- 时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                builder.AppendLine("- 结论：" + summary);
                if (string.IsNullOrEmpty(reasons) == false)
                {
                    builder.AppendLine("- 按原因：" + reasons);
                }

                builder.AppendLine();
                builder.AppendLine("| 游戏 | AppID | 结果 | 解锁 | 受保护跳过 | 说明 |");
                builder.AppendLine("| --- | --- | --- | --- | --- | --- |");
                foreach (string line in lines)
                {
                    string[] cells = line.Split('\t');
                    if (cells.Length < 6)
                    {
                        continue;
                    }

                    builder.Append("| ")
                        .Append(Escape(cells[0])).Append(" | ")
                        .Append(cells[1]).Append(" | ")
                        .Append(cells[2]).Append(" | ")
                        .Append(cells[3]).Append(" | ")
                        .Append(cells[4]).Append(" | ")
                        .Append(Escape(cells[5])).AppendLine(" |");
                }

                File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(false));
            }
            catch (Exception)
            {
            }
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        }

        /// <summary>
        /// 8.21.0：把扫描出来的整库清单独导出（CSV + Markdown），和「跑一趟的结果」分开：
        /// 前者回答「我库里有什么」，后者回答「这次动了什么」。
        /// </summary>
        private void ExportLibrary()
        {
            if (_entries == null || _entries.Count == 0)
            {
                SetStatus(Lang.T("batch.exportNone"));
                return;
            }

            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string baseName = Path.Combine(AppContext.BaseDirectory, "library-" + stamp);

                var csv = new System.Text.StringBuilder("appId,name,hasAchievementData,completed,unlocked,total,shared\n");
                var md = new System.Text.StringBuilder();
                md.AppendLine("# Steam Achievement Manager · 库清单");
                md.AppendLine();
                md.AppendLine("- 版本：" + Theme.TitleVersion);
                md.AppendLine("- 时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                md.AppendLine("- 款数：" + _entries.Count);
                md.AppendLine();
                md.AppendLine("| 游戏 | AppID | 成就 | 已解锁 | 状态 |");
                md.AppendLine("| --- | --- | --- | --- | --- |");

                foreach (GameEntry entry in _entries)
                {
                    string state = entry.Completed == true
                        ? Lang.T("batch.resultCompleteNoData")
                        : entry.HasAchievementData == false ? Lang.T("batch.noStats") : string.Empty;

                    csv.Append(entry.AppId).Append(',')
                        .Append(Quote(entry.Name)).Append(',')
                        .Append(entry.HasAchievementData == true ? "1" : "0").Append(',')
                        .Append(entry.Completed == true ? "1" : "0").Append(',')
                        .Append(entry.Unlocked).Append(',')
                        .Append(entry.Total).Append(',')
                        .Append(entry.Shared == true ? "1" : "0").Append('\n');

                    md.Append("| ").Append(Escape(entry.Name)).Append(" | ")
                        .Append(entry.AppId).Append(" | ")
                        .Append(entry.Unlocked).Append('/').Append(entry.Total).Append(" | ")
                        .Append(entry.Unlocked).Append(" | ")
                        .Append(state).AppendLine(" |");
                }

                File.WriteAllText(baseName + ".csv", csv.ToString(), new System.Text.UTF8Encoding(true));
                File.WriteAllText(baseName + ".md", md.ToString(), new System.Text.UTF8Encoding(false));
                SetStatus(Lang.T("batch.exportDone", _entries.Count, Path.GetFileName(baseName)));
            }
            catch (Exception e)
            {
                SetStatus(e.Message);
            }
        }

        /// <summary>报告里那一列「最稀有成就」：读缓存（不联网），没缓存就返回 null。</summary>
        private static double? RarestPercent(string appIdText)
        {
            if (uint.TryParse(appIdText, out uint appId) == false || appId == 0)
            {
                return null;
            }

            var map = SAM.UI.GlobalRarity.LoadCached(appId);
            if (map.Count == 0)
            {
                return null;
            }

            double rarest = double.MaxValue;
            foreach (double percent in map.Values)
            {
                if (percent < rarest)
                {
                    rarest = percent;
                }
            }

            return rarest == double.MaxValue ? null : Math.Round(rarest, 1);
        }

        private static void WriteJson(string path, string summary, List<string> lines, string reasons = null)
        {
            try
            {
                var items = new List<Dictionary<string, object>>(lines.Count);
                foreach (string line in lines)
                {
                    string[] cells = line.Split('\t');
                    if (cells.Length < 6)
                    {
                        continue;
                    }

                    items.Add(new Dictionary<string, object>
                    {
                        { "game", cells[0] },
                        { "appId", cells[1] },
                        { "result", cells[2] },
                        { "unlocked", cells[3] },
                        { "protectedSkipped", cells[4] },
                        { "text", cells[5] },

                        // 8.20.0：这款里最稀有的成就（全站解锁率最低的那个），只在有缓存时给值。
                        // 报告里绝不为了这一列去联网拉几千款游戏的稀有度。
                        { "rarest", RarestPercent(cells[1]) },
                    });
                }

                var document = new Dictionary<string, object>
                {
                    { "version", Theme.TitleVersion },
                    { "generatedAt", DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss") },
                    { "summary", summary },
                    { "byReason", reasons ?? string.Empty },
                    { "games", items },
                };

                File.WriteAllText(
                    path,
                    System.Text.Json.JsonSerializer.Serialize(
                        document,
                        new System.Text.Json.JsonSerializerOptions
                        {
                            WriteIndented = true,
                            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                        }),
                    new System.Text.UTF8Encoding(false));
            }
            catch (Exception)
            {
            }
        }

        private void OnOpenReport(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_lastReport) == true || File.Exists(_lastReport) == false)
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(_lastReport) { UseShellExecute = true });
            }
            catch (Exception)
            {
                // 打不开就算了，路径已经在状态栏里
            }
        }

        /// <summary>8.12.0：F5 重扫、Ctrl+F 定位搜索、Ctrl+Enter 开跑、Esc 关窗。</summary>
        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (_rescanButton.Enabled == true)
                {
                    OnRescan(this, EventArgs.Empty);
                }

                return;
            }

            if (e.Control == true && e.KeyCode == Keys.F)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                _searchBox.Focus();
                _searchBox.SelectAll();
                return;
            }

            if (e.Control == true && e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (_startButton.Enabled == true)
                {
                    OnStart(this, EventArgs.Empty);
                }

                return;
            }

            if (e.KeyCode == Keys.Escape && _running == false && _scanning == false)
            {
                e.Handled = true;
                Close();
            }
        }

        /// <summary>右键「打开报告」按钮：直接开文件夹，或者在资源管理器里定位到这个文件。</summary>
        private void ShowReportMenu()
        {
            if (string.IsNullOrEmpty(_lastReport) == true)
            {
                return;
            }

            var menu = new ContextMenuStrip
            {
                Renderer = new DarkToolStripRenderer(),
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                ShowImageMargin = false,
            };

            var open = new ToolStripMenuItem(Lang.T("batch.openReport"));
            open.Click += (sender, e) => OnOpenReport(this, EventArgs.Empty);
            menu.Items.Add(open);

            var folder = new ToolStripMenuItem(Lang.T("batch.openReportFolder"));
            folder.Click += (sender, e) => OpenReportFolder();
            menu.Items.Add(folder);

            // 8.21.0：整库清单单独导（CSV + Markdown）
            var library = new ToolStripMenuItem(Lang.T("batch.exportLibrary"));
            library.Click += (sender, e) => ExportLibrary();
            menu.Items.Add(library);

            var all = new ToolStripMenuItem(Lang.T("batch.openDataFolder"));
            all.Click += (sender, e) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(AppContext.BaseDirectory) { UseShellExecute = true });
                }
                catch (Exception)
                {
                }
            };
            menu.Items.Add(all);

            menu.Show(_reportButton, new Point(0, _reportButton.Height));
        }

        private void OpenReportFolder()
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + _lastReport + "\"") { UseShellExecute = true });
            }
            catch (Exception)
            {
                // 资源管理器打不开就退回只开目录
                try
                {
                    string directory = Path.GetDirectoryName(_lastReport);
                    if (string.IsNullOrEmpty(directory) == false)
                    {
                        Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        /// <summary>窗口位置/大小记在 %LOCALAPPDATA%\SAM-Modern\ui.json，下次照旧。</summary>
        private static string BoundsPath
        {
            get
            {
                return SAM.UI.AppPaths.Data("ui.json");
            }
        }

        private void ApplySavedBounds()
        {
            try
            {
                if (File.Exists(BoundsPath) == false)
                {
                    return;
                }

                string json = File.ReadAllText(BoundsPath);
                using JsonDocument document = JsonDocument.Parse(json);
                JsonElement root = document.RootElement;
                if (root.TryGetProperty("width", out JsonElement width) == false)
                {
                    return;
                }

                int w = Math.Max(MinimumSize.Width, width.GetInt32());
                int h = Math.Max(MinimumSize.Height, root.TryGetProperty("height", out JsonElement height) ? height.GetInt32() : Height);
                int x = root.TryGetProperty("x", out JsonElement left) ? left.GetInt32() : Left;
                int y = root.TryGetProperty("y", out JsonElement top) ? top.GetInt32() : Top;

                // 位置要落在某块屏幕里，换了显示器也不会开到看不见的地方。
                var bounds = new Rectangle(x, y, w, h);
                foreach (Screen screen in Screen.AllScreens)
                {
                    if (screen.WorkingArea.IntersectsWith(bounds) == true)
                    {
                        StartPosition = FormStartPosition.Manual;
                        Bounds = bounds;
                        return;
                    }
                }

                Size = new Size(w, h);
            }
            catch (Exception)
            {
                // 配置坏了就当没有
            }
        }

        private void SaveBounds()
        {
            try
            {
                Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                string directory = Path.GetDirectoryName(BoundsPath);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(BoundsPath, JsonSerializer.Serialize(new
                {
                    x = bounds.X,
                    y = bounds.Y,
                    width = bounds.Width,
                    height = bounds.Height,
                }));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>细进度条：轨道 + 强调色进度。</summary>
        private sealed class ThinProgress : Control
        {
            private int _maximum = 1;
            private int _value;

            public ThinProgress()
            {
                SetStyle(
                    ControlStyles.UserPaint
                    | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.ResizeRedraw
                    | ControlStyles.SupportsTransparentBackColor,
                    true);

                BackColor = Color.Transparent;
            }

            public int Maximum
            {
                get => _maximum;
                set
                {
                    _maximum = Math.Max(1, value);
                    Invalidate();
                }
            }

            public int Value
            {
                get => _value;
                set
                {
                    _value = Math.Max(0, Math.Min(_maximum, value));
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                var track = new Rectangle(0, 0, Width, Height);
                using (GraphicsPath trackPath = Theme.RoundedPath(track, Height / 2))
                using (var trackBrush = new SolidBrush(Theme.SurfaceAlt))
                {
                    e.Graphics.FillPath(trackBrush, trackPath);
                }

                int width = (int)Math.Round(Width * (_value / (double)_maximum));
                if (width <= 0)
                {
                    return;
                }

                var fill = new Rectangle(0, 0, Math.Max(Height, width), Height);
                using GraphicsPath fillPath = Theme.RoundedPath(fill, Height / 2);
                using var fillBrush = new SolidBrush(Theme.Accent);
                e.Graphics.FillPath(fillBrush, fillPath);
            }
        }
    }
}




