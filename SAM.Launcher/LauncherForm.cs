using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using SAM.UI;

namespace SAM.Launcher
{
    /// <summary>统一入口窗口：检测 Steam → 选游戏 → 进管理器；也可直接输入 AppID 或一键跑全库。</summary>
    internal sealed class LauncherForm : Form
    {
        private const string ProjectUrl = "https://github.com/wj5666619/steam-achievement-manager-modern";

        private const string QqGroup = "1090095824";
        private const string TelegramUrl = "https://t.me/wj5666619";

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly StatusCard _statusCard;
        private readonly StatusDot _statusDot;
        private readonly Label _statusLabel;
        private readonly Label _statusHint;
        private readonly RoundedButton _rescanButton;
        private readonly RoundedButton _startButton;
        private readonly RoundedButton _batchButton;
        private readonly RoundedButton _idleButton;
        private readonly RoundedButton _appIdButton;
        private readonly RoundedButton _languageButton;
        private readonly TextBox _appIdBox;
        private readonly RoundedButton _githubButton;
        private readonly RoundedButton _toolsButton;
        private readonly RoundedButton _exitButton;
        private readonly Label _footerLabel;
        private readonly Panel _announceCard;
        private readonly Label _announceTitle;
        private readonly LinkLabel _starLink;
        private readonly LinkLabel _groupLink;
        private readonly LinkLabel _telegramLink;
        private readonly System.Windows.Forms.Timer _groupTimer;

        private SAM.UI.UpdateInfo _updateAvailable;
        private int _hotkeyBusy;
        private int _updateChecking;
        private int _updateDownloading;
        private int _updateCancel;
        private string _updateStagedExe;
        private long _updateGot;
        private long _updateTotal;
        private long _speedStamp;
        private long _speedBytes;
        private double _updateSpeed;
        private readonly Label _appIdLabel;
        private readonly Label _appIdPlaceholder;
        private readonly System.Windows.Forms.Timer _statusTimer;

        private readonly PictureBox _logoBox;

        public LauncherForm()
        {
            SuspendLayout();

            RemoveStaleUpdateFiles();

            Font = Theme.FontBase;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            ClientSize = new Size(720, 480);
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = new Size(664, 480);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            KeyPreview = true;

            Icon = Theme.LauncherIcon;

            _logoBox = new PictureBox
            {
                Bounds = new Rectangle(24, 22, 48, 48),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
            };

            if (Theme.LauncherIcon != null)
            {
                using (var large = new Icon(Theme.LauncherIcon, 64, 64))
                {
                    _logoBox.Image = large.ToBitmap();
                }
            }

            _titleLabel = new Label
            {
                Bounds = new Rectangle(84, 22, 512, 26),
                Font = Theme.FontTitle,
                ForeColor = Theme.Text,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _subtitleLabel = new Label
            {
                Bounds = new Rectangle(84, 48, 470, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _languageButton = new RoundedButton
            {
                Bounds = new Rectangle(608, 22, 88, 28),
                CornerRadius = 6,
                Ghost = true,
                Font = Theme.FontSmall,
                Glyph = Glyphs.Create(Glyphs.Globe, 14, Theme.TextDim),
                GlyphSize = 14,
            };

            _statusCard = new StatusCard
            {
                Bounds = new Rectangle(24, 84, 672, 62),
            };

            _statusDot = new StatusDot
            {
                Bounds = new Rectangle(18, 25, 10, 10),
                DotColor = Theme.TextMuted,
            };

            _statusLabel = new Label
            {
                Bounds = new Rectangle(38, 13, 380, 20),
                Font = Theme.FontStrong,
                ForeColor = Theme.Text,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _statusHint = new Label
            {
                Bounds = new Rectangle(38, 33, 440, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                Text = string.Empty,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _rescanButton = new RoundedButton
            {
                Bounds = new Rectangle(568, 17, 88, 28),
                CornerRadius = 6,
                Ghost = true,
                Font = Theme.FontSmall,
            };

            _startButton = new RoundedButton
            {
                Bounds = new Rectangle(24, 166, 248, 46),
                Accent = true,
                CornerRadius = 9,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Flash, 18, Theme.AccentText),
                GlyphSize = 18,
            };

            _idleButton = new RoundedButton
            {
                // 8.13.0：挂时长入口。放在 AppID 那一行的右侧，和「用 AppID 打开」并列。
                Bounds = new Rectangle(440, 242, 256, 42),
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Clock, 17, Theme.Accent),
                GlyphSize = 17,
            };

            _batchButton = new RoundedButton            {
                Bounds = new Rectangle(288, 166, 408, 46),
                CornerRadius = 9,
                Ghost = true,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Layers, 18, Theme.Accent),
                GlyphSize = 18,
            };

            _appIdLabel = new Label
            {
                Bounds = new Rectangle(24, 220, 260, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _appIdBox = new TextBox
            {
                Bounds = new Rectangle(14, 11, 176, 20),
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                MaxLength = 256,
            };

            var appIdFrame = new StatusCard
            {
                Bounds = new Rectangle(24, 242, 204, 42),
                Padding = new Padding(10),
                Radius = 8,
            };

            _appIdPlaceholder = new Label
            {
                Bounds = new Rectangle(14, 12, 176, 18),
                Font = Theme.FontBase,
                ForeColor = Theme.TextMuted,
                AutoSize = false,
                BackColor = Color.Transparent,
                Cursor = Cursors.IBeam,
            };

            _appIdPlaceholder.Click += (sender, e) => _appIdBox.Focus();
            _appIdBox.TextChanged += (sender, e) => _appIdPlaceholder.Visible = _appIdBox.Text.Length == 0 && _appIdBox.Focused == false;
            _appIdBox.GotFocus += (sender, e) => _appIdPlaceholder.Visible = false;
            _appIdBox.LostFocus += (sender, e) => _appIdPlaceholder.Visible = _appIdBox.Text.Length == 0;

            appIdFrame.Controls.Add(_appIdBox);
            appIdFrame.Controls.Add(_appIdPlaceholder);
            _appIdPlaceholder.BringToFront();

            _appIdButton = new RoundedButton
            {
                Bounds = new Rectangle(236, 242, 120, 42),
                CornerRadius = 8,
                Ghost = true,
            };

            _githubButton = new RoundedButton
            {
                Bounds = new Rectangle(24, 422, 150, 36),
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
                Glyph = Glyphs.Create(Glyphs.Refresh, 14, Theme.Accent),
                GlyphSize = 14,
            };

            // 8.20.0：备份中心 / 库对账 / 诊断 / 账号 / 定时计划 / 推送设置 收进这个菜单
            _toolsButton = new RoundedButton
            {
                Bounds = new Rectangle(182, 422, 110, 36),
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
            };

            _exitButton = new RoundedButton
            {
                Bounds = new Rectangle(576, 422, 120, 36),
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
            };

            _footerLabel = new Label
            {
                Bounds = new Rectangle(300, 430, 196, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _announceCard = new StatusCard
            {
                Bounds = new Rectangle(24, 328, 672, 92),
            };

            _announceTitle = new Label
            {
                Bounds = new Rectangle(16, 7, 220, 18),
                Font = Theme.FontStrong,
                ForeColor = Theme.Accent,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _starLink = new LinkLabel
            {
                Bounds = new Rectangle(16, 25, 632, 18),
                Font = Theme.FontSmall,
                LinkColor = Theme.Text,
                ActiveLinkColor = Theme.Accent,
                VisitedLinkColor = Theme.Text,
                LinkBehavior = LinkBehavior.HoverUnderline,
                AutoSize = false,
                BackColor = Color.Transparent,
                UseMnemonic = false,
            };

            _groupLink = new LinkLabel
            {
                Bounds = new Rectangle(16, 43, 632, 18),
                Font = Theme.FontSmall,
                LinkColor = Theme.Text,
                ActiveLinkColor = Theme.Accent,
                VisitedLinkColor = Theme.Text,
                LinkBehavior = LinkBehavior.HoverUnderline,
                AutoSize = false,
                BackColor = Color.Transparent,
                UseMnemonic = false,
            };

            _telegramLink = new LinkLabel
            {
                Bounds = new Rectangle(16, 61, 632, 18),
                Font = Theme.FontSmall,
                LinkColor = Theme.Text,
                ActiveLinkColor = Theme.Accent,
                VisitedLinkColor = Theme.Text,
                LinkBehavior = LinkBehavior.HoverUnderline,
                AutoSize = false,
                BackColor = Color.Transparent,
                UseMnemonic = false,
            };


            _groupTimer = new System.Windows.Forms.Timer { Interval = 2600 };

            _announceCard.Controls.Add(_announceTitle);
            _announceCard.Controls.Add(_starLink);
            _announceCard.Controls.Add(_groupLink);
            _announceCard.Controls.Add(_telegramLink);

            _statusCard.Controls.Add(_statusDot);
            _statusCard.Controls.Add(_statusLabel);
            _statusCard.Controls.Add(_statusHint);
            _statusCard.Controls.Add(_rescanButton);

            Controls.Add(_logoBox);
            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_languageButton);
            Controls.Add(_statusCard);
            Controls.Add(_startButton);
            Controls.Add(_batchButton);
            Controls.Add(_idleButton);
            Controls.Add(_appIdLabel);
            Controls.Add(appIdFrame);
            Controls.Add(_appIdButton);
            Controls.Add(_githubButton);
            Controls.Add(_toolsButton);
            Controls.Add(_exitButton);
            Controls.Add(_footerLabel);
            Controls.Add(_announceCard);

            // 8.x UI refresh: keep the launcher's compact hierarchy while allowing
            // the status and announcement surfaces to use extra width at larger sizes.
            _logoBox.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _titleLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _subtitleLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _languageButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _statusCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _statusDot.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _statusLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _statusHint.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _rescanButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _startButton.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _batchButton.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _idleButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _appIdLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            appIdFrame.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _appIdButton.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _githubButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _toolsButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _exitButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _footerLabel.Anchor = AnchorStyles.Bottom;
            _announceCard.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _announceTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _starLink.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _groupLink.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _telegramLink.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Resize += (sender, e) =>
            {
                int centered = (ClientSize.Width - _footerLabel.Width) / 2;
                int minLeft = _toolsButton.Right + 8;
                int maxLeft = _exitButton.Left - _footerLabel.Width - 8;
                _footerLabel.Left = Math.Max(minLeft, Math.Min(centered, maxLeft));
            };
            int footerCentered = (ClientSize.Width - _footerLabel.Width) / 2;
            int footerMinLeft = _toolsButton.Right + 8;
            int footerMaxLeft = _exitButton.Left - _footerLabel.Width - 8;
            _footerLabel.Left = Math.Max(footerMinLeft, Math.Min(footerCentered, footerMaxLeft));

            _startButton.Click += OnStart;
            _batchButton.Click += OnBatch;
            _idleButton.Click += (sender, e) => { try { SAM.UI.Self.Start(SAM.UI.Self.IdleCommand); } catch (Exception) { } };
            _appIdButton.Click += OnOpenAppId;
            _rescanButton.Click += (sender, e) => RefreshSteamStatus();
            _githubButton.Click += OnUpdateClicked;
            _toolsButton.Click += (sender, e) =>
            {
                var menu = SAM.UI.ToolMenu.Build();
                menu.Show(_toolsButton, new System.Drawing.Point(0, -menu.PreferredSize.Height));
            };
            _starLink.LinkClicked += (sender, e) => OpenUrl(ProjectUrl);
            _groupLink.LinkClicked += OnCopyGroup;
            _telegramLink.LinkClicked += (sender, e) => OpenUrl(TelegramUrl);
            _groupTimer.Tick += (sender, e) =>
            {
                _groupTimer.Stop();
                _groupLink.Text = Lang.T("announcement.group", QqGroup);
                UpdateActionText();
            };
            _exitButton.Click += (sender, e) => Close();
            _languageButton.Click += OnPickLanguage;

            _appIdBox.KeyPress += OnAppIdKeyPress;

            _statusTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            _statusTimer.Tick += (sender, e) => RefreshSteamStatus();

            Theme.UseDarkScrollBars(this);

            Lang.Changed += OnLanguageChanged;
            ApplyLanguage();

            ResumeLayout(false);

            RefreshSteamStatus();
            _statusTimer.Start();

            Shown += (sender, e) => BeginUpdateCheck();

            // 自动化验证用：设 SAM_OPEN_BATCH=1 直接开批量窗口，跳过确认弹窗。
            if (Environment.GetEnvironmentVariable("SAM_OPEN_BATCH") == "1")
            {
                Shown += (sender, e) => OpenBatchInline();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing == true)
            {
                Lang.Changed -= OnLanguageChanged;
                _statusTimer?.Stop();
                _statusTimer?.Dispose();
                SAM.UI.Hotkeys.Unregister(Handle);
            }

            base.Dispose(disposing);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            // 8.21.0：全局热键（Ctrl+Alt+B / I / U），关掉设置里的开关就不注册
            SAM.UI.Hotkeys.Register(Handle);
        }

        /// <summary>热键派发：批量 / 挂时长 / 撤销本次。</summary>
        protected override void WndProc(ref Message message)
        {
            int id = SAM.UI.Hotkeys.Parse(ref message);
            if (id != 0)
            {
                if (System.Threading.Interlocked.CompareExchange(ref _hotkeyBusy, 1, 0) == 0)
                {
                    try
                    {
                        switch (id)
                        {
                            case SAM.UI.Hotkeys.BatchId:
                                if (ConfirmSteamRunning() == true)
                                {
                                    OpenBatchInline();
                                }

                                break;

                            case SAM.UI.Hotkeys.IdleId:
                                Self.Start(Self.IdleCommand);
                                break;

                            case SAM.UI.Hotkeys.UndoId:
                                using (var undo = new SAM.UI.UndoForm())
                                {
                                    undo.ShowDialog(this);
                                }

                                break;
                        }
                    }
                    catch (Exception error)
                    {
                        Log.Write("hotkeys", "热键处理失败", error);
                    }
                    finally
                    {
                        System.Threading.Interlocked.Exchange(ref _hotkeyBusy, 0);
                    }
                }

                return;
            }

            base.WndProc(ref message);
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            ApplyLanguage();
            RefreshSteamStatus();
        }

        /// <summary>按当前语言重写全部文案（切换语言时也会再调一次）。</summary>
        private void ApplyLanguage()
        {
            Text = Lang.T("app.launcherTitle", Theme.TitleVersion);
            _titleLabel.Text = "Steam Achievement Manager";
            _subtitleLabel.Text = Lang.T("app.subtitle", Theme.TitleVersion);

            _rescanButton.Text = Lang.T("launcher.rescan");
            _startButton.Text = Lang.T("launcher.start");
            _batchButton.Text = Lang.T("launcher.batch");
            _idleButton.Text = Lang.T("launcher.idle");
            _languageButton.Text = Lang.NativeName(Lang.Current);
            _appIdLabel.Text = Lang.T("launcher.appIdLabel");
            _appIdPlaceholder.Text = Lang.T("launcher.appIdPlaceholder");
            _appIdButton.Text = Lang.T("launcher.open");
            _githubButton.Text = Lang.T("launcher.update");
            _toolsButton.Text = Lang.T("launcher.tools");
            _exitButton.Text = Lang.T("launcher.exit");
            _footerLabel.Text = Lang.T("launcher.footer");
            _announceTitle.Text = Lang.T("announcement.title");
            _starLink.Text = Lang.T("announcement.star");
            _groupLink.Text = Lang.T("announcement.group", QqGroup);
            _telegramLink.Text = Lang.T("announcement.telegram");
            UpdateActionText();

            _statusLabel.Text = Lang.T("launcher.checking");
        }

        private void OnPickLanguage(object sender, EventArgs e)
        {
            var menu = LanguageMenu.CreateContextMenu();

            // 8.17.0：顺手把「设置 Steam API Key」放在同一个菜单里，不再单开一个设置窗入口。
            menu.Items.Add(new ToolStripSeparator());
            var keyItem = new ToolStripMenuItem(Lang.T("apikey.menu"));
            keyItem.Click += (s, args) => OnEditApiKey();
            menu.Items.Add(keyItem);

            menu.Show(_languageButton, new Point(0, _languageButton.Height + 4));
        }

        private void OnEditApiKey()
        {
            using var form = new SteamKeyForm();
            if (form.ShowDialog(this) == DialogResult.OK)
            {
                // 换了 / 清了 key，下次扫描就会重新问一次自有库。
                RefreshSteamStatus();
            }
        }

        /// <summary>启动时静默查一次更新，失败就当没这回事。</summary>
        private void BeginUpdateCheck()
        {
            if (System.Threading.Interlocked.Exchange(ref _updateChecking, 1) == 1)
            {
                return;
            }

            UpdateActionText();

            Task.Run(() =>
            {
                SAM.UI.UpdateInfo found = null;
                try
                {
                    found = SAM.UI.UpdateService.Check();
                }
                catch (Exception)
                {
                }

                if (IsDisposed == true)
                {
                    return;
                }

                // 8.21.0：稳定通道不收预发布（beta 通道什么都收）
                if (SAM.UI.UpdateService.AcceptableForChannel(found) == false)
                {
                    found = null;
                }

                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        _updateAvailable = found;
                        System.Threading.Interlocked.Exchange(ref _updateChecking, 0);
                        UpdateActionText();
                    }));
                }
                catch (Exception)
                {
                    System.Threading.Interlocked.Exchange(ref _updateChecking, 0);
                }
            });
        }

        private void OnUpdateClicked(object sender, EventArgs e)
        {
            if (System.Threading.Volatile.Read(ref _updateDownloading) == 1)
            {
                // 正在下载时再点一下 = 取消，按钮回到「下载 x.y.z」。
                System.Threading.Interlocked.Exchange(ref _updateCancel, 1);
                return;
            }

            if (string.IsNullOrEmpty(_updateStagedExe) == false && File.Exists(_updateStagedExe) == true)
            {
                InstallAndRestart();
                return;
            }

            if (_updateAvailable != null && _updateAvailable.Version != null)
            {
                BeginDownload();
                return;
            }

            BeginUpdateCheck();
        }

        /// <summary>
        /// 估一下当前下载速度（字节/秒）。按 0.5 秒一个采样点算瞬时值，再和上一次平滑，避免数字乱跳。
        /// 这个回调跑在后台线程上，字段都用 Interlocked 换，不碰 UI。
        /// </summary>
        private double SampleDownloadSpeed(long got)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            long previousStamp = System.Threading.Interlocked.Read(ref _speedStamp);
            long previousBytes = System.Threading.Interlocked.Read(ref _speedBytes);

            if (previousStamp == 0)
            {
                System.Threading.Interlocked.Exchange(ref _speedStamp, now);
                System.Threading.Interlocked.Exchange(ref _speedBytes, got);
                return _updateSpeed;
            }

            double seconds = (now - previousStamp) / (double)System.Diagnostics.Stopwatch.Frequency;

            // 采样间隔不到 0.4 秒就先攒着，别每次回调都把基准点推掉，否则永远算不出速度。
            if (seconds < 0.4)
            {
                return _updateSpeed;
            }

            System.Threading.Interlocked.Exchange(ref _speedStamp, now);
            System.Threading.Interlocked.Exchange(ref _speedBytes, got);

            double instant = Math.Max(0, got - previousBytes) / seconds;
            double smoothed = _updateSpeed <= 0 ? instant : _updateSpeed * 0.55 + instant * 0.45;
            return smoothed;
        }

        /// <summary>速度文案：低于 1 MB/s 用 K/s，其余用 M/s。</summary>
        private static string FormatSpeed(double bytesPerSecond)
        {
            if (bytesPerSecond <= 0)
            {
                return "";
            }

            if (bytesPerSecond >= 1024 * 1024)
            {
                return Math.Round(bytesPerSecond / 1048576.0, 1).ToString("0.0") + "M/s";
            }

            return Math.Round(bytesPerSecond / 1024.0, 0).ToString("0") + "K/s";
        }

        /// <summary>在线下载新版安装包：先试首选源，失败自动换下一个镜像，成功后解出新的 SAM.exe。</summary>
        private void BeginDownload()
        {
            if (System.Threading.Interlocked.Exchange(ref _updateDownloading, 1) == 1)
            {
                return;
            }

            var info = _updateAvailable;
            if (info == null || info.Version == null)
            {
                System.Threading.Interlocked.Exchange(ref _updateDownloading, 0);
                return;
            }

            // 远端不比本地新就别下，避免把已经更新的版本又换回旧版。
            Version localVersion = null;
            Version.TryParse(SAM.UI.Theme.FullVersion, out localVersion);
            if (localVersion != null && info.Version <= localVersion)
            {
                System.Threading.Interlocked.Exchange(ref _updateDownloading, 0);
                UpdateActionText();
                return;
            }

            _updateGot = 0;
            _updateTotal = 0;
            UpdateActionText();

            bool domestic = Lang.Current == "zh-Hans";
            string[] urls = SAM.UI.UpdateService.PickDownloads(info, domestic);
            string pack = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "SAM-Modern-" + info.Version.ToString(3) + "-win-x86.zip");
            string staging = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "staged");

            Task.Run(() =>
            {
                // 多源分块：直链 + 各镜像同时各取一块，单连接被限速也能叠出速度；某块卡住自动换源重取这一块。
                bool ok = SAM.UI.UpdateService.DownloadFast(
                    urls,
                    pack,
                    0,
                    (got, size) =>
                    {
                        _updateGot = got;
                        _updateTotal = size;
                        _updateSpeed = SampleDownloadSpeed(got);
                        PostUpdateText();
                    },
                    () => IsDisposed == true || System.Threading.Volatile.Read(ref _updateCancel) == 1,
                    900,
                    info.Sha256);

                string staged = ok == true ? SAM.UI.UpdateService.ExtractExe(pack, staging) : null;

                if (IsDisposed == true)
                {
                    return;
                }

                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        int wasCancelled = System.Threading.Volatile.Read(ref _updateCancel);
                        System.Threading.Interlocked.Exchange(ref _updateDownloading, 0);
                        System.Threading.Interlocked.Exchange(ref _updateCancel, 0);

                        if (string.IsNullOrEmpty(staged) == false)
                        {
                            _updateStagedExe = staged;
                            UpdateActionText();
                            InstallAndRestart();
                            return;
                        }

                        UpdateActionText();

                        if (wasCancelled == 1)
                        {
                            return;
                        }

                        MessageBox.Show(
                            this,
                            Lang.T("update.failedText", info.Version.ToString(3), SAM.UI.UpdateService.ReleasesPage),
                            Lang.T("update.failedTitle"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }));
                }
                catch (Exception)
                {
                    System.Threading.Interlocked.Exchange(ref _updateDownloading, 0);
                }
            });
        }

        /// <summary>把当前 exe 改名成 .old，把新 exe 放到原位，然后拉起新版本、退出自己。</summary>
        private void InstallAndRestart()
        {
            string exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) == true || File.Exists(exe) == false)
            {
                exe = Application.ExecutablePath;
            }

            try
            {
                _githubButton.Text = Lang.T("update.installing");
                _githubButton.Enabled = false;
                _githubButton.Invalidate();
                Application.DoEvents();

                string backup = exe + ".old";
                if (File.Exists(backup) == true)
                {
                    try
                    {
                        File.Delete(backup);
                    }
                    catch (Exception)
                    {
                    }
                }

                File.Move(exe, backup);

                try
                {
                    File.Move(_updateStagedExe, exe);
                }
                catch (Exception)
                {
                    try
                    {
                        File.Move(backup, exe);
                    }
                    catch (Exception)
                    {
                    }

                    throw;
                }

                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
                Application.Exit();
            }
            catch (Exception error)
            {
                _githubButton.Enabled = true;
                _updateStagedExe = null;
                UpdateActionText();
                MessageBox.Show(
                    this,
                    Lang.T("update.failedText", _updateAvailable == null ? "" : _updateAvailable.Version.ToString(3), SAM.UI.UpdateService.ReleasesPage) + "\n\n" + error.Message,
                    Lang.T("update.failedTitle"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        /// <summary>下载线程里更新文案：切回 UI 线程再刷。</summary>
        private void PostUpdateText()
        {
            if (IsDisposed == true || IsHandleCreated == false)
            {
                return;
            }

            try
            {
                BeginInvoke((Action)UpdateActionText);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>按「正在检查 / 下载中 / 待安装 / 发现新版本 / 已是最新」刷新左下角那颗按钮。</summary>
        private void UpdateActionText()
        {
            if (_githubButton == null)
            {
                return;
            }

            string current = Theme.FullVersion;

            if (System.Threading.Volatile.Read(ref _updateDownloading) == 1)
            {
                if (_updateTotal > 0)
                {
                    int percent = (int)Math.Min(100, (_updateGot * 100L) / _updateTotal);
                    if (percent >= 1)
                    {
                        _githubButton.Text = Lang.T("update.downloading", percent);
                    }
                    else
                    {
                        // 刚起步时百分比还是 0，先按体积显示，免得看着像卡住。
                        _githubButton.Text = Lang.T("update.downloadingMb", Math.Round(_updateGot / 1048576.0, 1));
                    }

                    // 速度放在底部那行小字里（按钮宽度有限，多语言容易撑破）。
                    string speed = FormatSpeed(_updateSpeed);
                    if (string.IsNullOrEmpty(speed) == false && _footerLabel != null)
                    {
                        _footerLabel.Text = Lang.T("update.speedLine", speed);
                    }
                }
                else
                {
                    _githubButton.Text = Lang.T("update.downloadingMb", Math.Round(_updateGot / 1048576.0, 1));
                }

                _githubButton.Invalidate();
                return;
            }

            if (System.Threading.Volatile.Read(ref _updateChecking) == 1)
            {
                _githubButton.Text = Lang.T("update.checking");
                _githubButton.Invalidate();
                return;
            }

            if (string.IsNullOrEmpty(_updateStagedExe) == false && File.Exists(_updateStagedExe) == true)
            {
                RestoreFooterText();
                Version target = _updateAvailable == null || _updateAvailable.Version == null
                    ? null
                    : _updateAvailable.Version;
                _githubButton.Text = Lang.T("update.install", target == null ? current : target.ToString(3));
                _githubButton.Invalidate();
                return;
            }

            if (_updateAvailable != null && _updateAvailable.Version != null)
            {
                RestoreFooterText();
                Version local = null;
                Version.TryParse(current + ".0", out local);

                if (local == null || _updateAvailable.Version > local)
                {
                    _githubButton.Text = Lang.T("update.download", _updateAvailable.Version.ToString(3));
                    _githubButton.Accent = false;
                    _githubButton.Invalidate();
                    return;
                }

                _githubButton.Text = Lang.T("update.latest", current);
                _githubButton.Accent = false;
                _githubButton.Invalidate();
                return;
            }

            _githubButton.Text = Lang.T("launcher.update");
            RestoreFooterText();
            _githubButton.Invalidate();
        }

        /// <summary>下载结束/取消后，把底部那行小字从「速度」还原成许可说明。</summary>
        private void RestoreFooterText()
        {
            if (_footerLabel != null)
            {
                _footerLabel.Text = Lang.T("launcher.footer");
            }
        }
        /// <summary>上次更新留下的 SAM.exe.old / 临时包，启动时清掉。</summary>
        private static void RemoveStaleUpdateFiles()
        {
            try
            {
                string exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe) == false)
                {
                    string backup = exe + ".old";
                    if (File.Exists(backup) == true)
                    {
                        File.Delete(backup);
                    }
                }
            }
            catch (Exception)
            {
            }

            try
            {
                string staging = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "staged");
                if (Directory.Exists(staging) == true)
                {
                    Directory.Delete(staging, true);
                }
            }
            catch (Exception)
            {
            }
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

        private static string GetSteamPath()
        {
            try
            {
                return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool IsSteamLoggedIn()
        {
            try
            {
                object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", null);
                if (value == null)
                {
                    return false;
                }

                return Convert.ToInt64(value) != 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void RefreshSteamStatus()
        {
            string steamPath = GetSteamPath();
            bool running = IsSteamRunning();

            if (string.IsNullOrEmpty(steamPath) == true)
            {
                _statusDot.DotColor = Theme.Danger;
                _statusLabel.Text = Lang.T("launcher.steamMissing");
                _statusHint.Text = Lang.T("launcher.steamMissingHint");
                return;
            }

            if (running == false)
            {
                _statusDot.DotColor = Theme.Warning;
                _statusLabel.Text = Lang.T("launcher.steamStopped");
                _statusHint.Text = Lang.T("launcher.steamStoppedHint");
                return;
            }

            bool loggedIn = IsSteamLoggedIn();
            _statusDot.DotColor = loggedIn == true ? Theme.Success : Theme.Warning;
            _statusLabel.Text = loggedIn == true ? Lang.T("launcher.steamReady") : Lang.T("launcher.steamNoLogin");
            _statusHint.Text = loggedIn == true ? Lang.T("launcher.steamReadyHint") : Lang.T("launcher.steamNoLoginHint");
        }

        /// <summary>Steam 没跑时问一句，返回是否继续。</summary>
        private bool ConfirmSteamRunning()
        {
            if (IsSteamRunning() == true)
            {
                return true;
            }

            DialogResult answer = MessageBox.Show(
                this,
                Lang.T("launcher.msgSteamStopped"),
                Lang.T("launcher.msgSteamStoppedTitle"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            return answer == DialogResult.Yes;
        }

        private void OnStart(object sender, EventArgs e)
        {
            if (ConfirmSteamRunning() == false)
            {
                return;
            }

            Launch(Self.PickerCommand);
        }

        private void OnBatch(object sender, EventArgs e)
        {
            if (ConfirmSteamRunning() == false)
            {
                return;
            }

            DialogResult answer = MessageBox.Show(
                this,
                Lang.T("launcher.msgBatch"),
                Lang.T("launcher.msgBatchTitle"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button2);

            if (answer != DialogResult.Yes)
            {
                return;
            }

            OpenBatchInline();
        }

        /// <summary>
        /// 直接在本进程里打开「全库一键解锁」：省掉再拉一个 SAM.exe 的 .NET 启动开销（本机约 0.75 s）。
        /// 解锁动作本身照样是逐款起子进程——Steam 的 AppID 是进程级的，这一点不能变。
        /// 万一这边连不上 Steam，退回独立进程那条老路。
        /// </summary>
        private void OpenBatchInline()
        {
            SAM.API.Client client = null;

            try
            {
                client = new SAM.API.Client();
                client.Initialize(0);
            }
            catch (Exception)
            {
                client?.Dispose();
                Launch(Self.BatchCommand);
                return;
            }

            try
            {
                Hide();

                using (var batch = new SAM.Batch.BatchForm(client, false, false))
                {
                    batch.ShowDialog();
                }
            }
            catch (Exception)
            {
                Launch(Self.BatchCommand);
            }
            finally
            {
                try
                {
                    client.Dispose();
                }
                catch (Exception)
                {
                }

                if (IsDisposed == false)
                {
                    Show();
                    Activate();
                }
            }
        }

        private void OnAppIdKeyPress(object sender, KeyPressEventArgs e)
        {
            // 支持粘贴链接：不再逐字符拦字母，提交时由 SteamAppId 统一提取数字。
            if (e.KeyChar == (char)Keys.Enter || e.KeyChar == (char)Keys.Return)
            {
                e.Handled = true;
                OnOpenAppId(sender, EventArgs.Empty);
            }
        }

        private void OnOpenAppId(object sender, EventArgs e)
        {
            string text = _appIdBox.Text.Trim();
            if (text.Length == 0)
            {
                MessageBox.Show(this, Lang.T("launcher.msgNeedAppId"), Lang.T("launcher.msgNeedAppIdTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                _appIdBox.Focus();
                return;
            }

            // 既支持纯 AppID，也支持直接粘贴商店 / 社区链接，统一提取数字。
            if (SAM.UI.SteamAppId.TryParse(text, out uint appId) == false || appId == 0)
            {
                MessageBox.Show(this, Lang.T("launcher.msgBadAppId"), Lang.T("launcher.msgBadAppIdTitle"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _appIdBox.Focus();
                _appIdBox.SelectAll();
                return;
            }

            Launch(Self.GameCommand, appId.ToString(CultureInfo.InvariantCulture));
        }

        private void Launch(params string[] args)
        {
            try
            {
                Process process = Self.Start(args);

                Hide();

                // 子进程退出后把启动器放回来，方便再进一次
                if (process != null)
                {
                    process.EnableRaisingEvents = true;
                    process.Exited += (sender, e) =>
                    {
                        if (IsDisposed == true || IsHandleCreated == false)
                        {
                            return;
                        }

                        BeginInvoke(new Action(() =>
                        {
                            if (IsDisposed == true)
                            {
                                return;
                            }

                            Show();
                            WindowState = FormWindowState.Normal;
                            Activate();
                            RefreshSteamStatus();
                        }));
                    };
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, Lang.T("launcher.msgLaunchFailedTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                Show();
            }
        }

        /// <summary>点公告里的群号：复制到剪贴板，短暂提示一下。</summary>
        private void OnCopyGroup(object sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                Clipboard.SetText(QqGroup);
                _groupLink.Text = Lang.T("announcement.copied", QqGroup);
                _groupTimer.Stop();
                _groupTimer.Start();
            }
            catch (Exception)
            {
                // 剪贴板被别的程序占着就算了
            }
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception)
            {
                // 打不开浏览器就算了，不影响主流程。
            }
        }

        /// <summary>带圆角描边的容器，日志/输入框都用它当底。</summary>
        private sealed class StatusCard : Panel
        {
            public int Radius { get; set; } = 10;

            public StatusCard()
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

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Window);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath path = Theme.RoundedPath(rect, Radius))
                using (var brush = new SolidBrush(Theme.Surface))
                using (var pen = new Pen(Theme.Border))
                {
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.DrawPath(pen, path);
                }
            }
        }

        /// <summary>状态圆点。</summary>
        private sealed class StatusDot : Control
        {
            private Color _dotColor = Theme.TextMuted;

            public StatusDot()
            {
                SetStyle(
                    ControlStyles.UserPaint
                    | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.SupportsTransparentBackColor,
                    true);

                BackColor = Color.Transparent;
            }

            public Color DotColor
            {
                get => _dotColor;
                set
                {
                    _dotColor = value;
                    Invalidate();
                }
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Surface);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

                using (var glow = new SolidBrush(Theme.Mix(_dotColor, Parent != null ? Parent.BackColor : Theme.Surface, 0.55f)))
                {
                    e.Graphics.FillEllipse(glow, new Rectangle(-2, -2, Width + 4, Height + 4));
                }

                using (var brush = new SolidBrush(_dotColor))
                {
                    e.Graphics.FillEllipse(brush, new Rectangle(0, 0, Width - 1, Height - 1));
                }
            }
        }
    }
}

