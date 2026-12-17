using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;
using SAM.UI;

namespace SAM.Launcher
{
    /// <summary>统一入口窗口：检测 Steam → 选游戏 → 进管理器；也可直接输入 AppID。</summary>
    internal sealed class LauncherForm : Form
    {
        private const string ProjectUrl = "https://github.com/wj5666619/steam-achievement-manager-modern";

        private readonly Label _titleLabel;
        private readonly Label _subtitleLabel;
        private readonly StatusCard _statusCard;
        private readonly StatusDot _statusDot;
        private readonly Label _statusLabel;
        private readonly Label _statusHint;
        private readonly RoundedButton _rescanButton;
        private readonly RoundedButton _startButton;
        private readonly RoundedButton _appIdButton;
        private readonly TextBox _appIdBox;
        private readonly RoundedButton _githubButton;
        private readonly RoundedButton _exitButton;
        private readonly Label _footerLabel;
        private readonly Timer _statusTimer;

        private readonly PictureBox _logoBox;

        public LauncherForm()
        {
            SuspendLayout();

            Text = "Steam Achievement Manager " + Theme.TitleVersion + " · Launcher";
            Font = Theme.FontBase;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            ClientSize = new Size(648, 404);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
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
                Bounds = new Rectangle(84, 22, 420, 26),
                Font = Theme.FontTitle,
                ForeColor = Theme.Text,
                Text = "Steam Achievement Manager",
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _subtitleLabel = new Label
            {
                Bounds = new Rectangle(84, 48, 460, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                Text = "版本 " + Theme.TitleVersion + " · 一键解锁成就 / 修改统计数据",
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _statusCard = new StatusCard
            {
                Bounds = new Rectangle(24, 84, 600, 62),
            };

            _statusDot = new StatusDot
            {
                Bounds = new Rectangle(18, 25, 10, 10),
                DotColor = Theme.TextMuted,
            };

            _statusLabel = new Label
            {
                Bounds = new Rectangle(38, 13, 360, 20),
                Font = Theme.FontStrong,
                ForeColor = Theme.Text,
                Text = "正在检测 Steam…",
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _statusHint = new Label
            {
                Bounds = new Rectangle(38, 33, 400, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                Text = string.Empty,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _rescanButton = new RoundedButton
            {
                Bounds = new Rectangle(496, 17, 88, 28),
                Text = "重新检测",
                CornerRadius = 6,
                Ghost = true,
                Font = Theme.FontSmall,
            };

            _startButton = new RoundedButton
            {
                Bounds = new Rectangle(24, 166, 248, 46),
                Text = "选择游戏并开始",
                Accent = true,
                CornerRadius = 9,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Flash, 18, Theme.AccentText),
                GlyphSize = 18,
            };

            var appIdLabel = new Label
            {
                Bounds = new Rectangle(24, 234, 200, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                Text = "已知 AppID 时可直接进入：",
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
                MaxLength = 10,
            };

            var appIdFrame = new StatusCard
            {
                Bounds = new Rectangle(24, 256, 204, 42),
                Padding = new Padding(10),
                Radius = 8,
            };

            var appIdPlaceholder = new Label
            {
                Bounds = new Rectangle(14, 12, 176, 18),
                Font = Theme.FontBase,
                ForeColor = Theme.TextMuted,
                Text = "例如 440",
                AutoSize = false,
                BackColor = Color.Transparent,
                Cursor = Cursors.IBeam,
            };

            appIdPlaceholder.Click += (sender, e) => _appIdBox.Focus();
            _appIdBox.TextChanged += (sender, e) => appIdPlaceholder.Visible = _appIdBox.Text.Length == 0 && _appIdBox.Focused == false;
            _appIdBox.GotFocus += (sender, e) => appIdPlaceholder.Visible = false;
            _appIdBox.LostFocus += (sender, e) => appIdPlaceholder.Visible = _appIdBox.Text.Length == 0;

            appIdFrame.Controls.Add(_appIdBox);
            appIdFrame.Controls.Add(appIdPlaceholder);
            appIdPlaceholder.BringToFront();

            _appIdButton = new RoundedButton
            {
                Bounds = new Rectangle(236, 256, 120, 42),
                Text = "直接打开",
                CornerRadius = 8,
                Ghost = true,
            };

            _githubButton = new RoundedButton
            {
                Bounds = new Rectangle(24, 322, 140, 36),
                Text = "项目主页",
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
            };

            _exitButton = new RoundedButton
            {
                Bounds = new Rectangle(504, 322, 120, 36),
                Text = "退出",
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
            };

            _footerLabel = new Label
            {
                Bounds = new Rectangle(176, 330, 320, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                Text = "zlib 许可 · 基于 gibbed/SteamAchievementManager 翻新",
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                BackColor = Color.Transparent,
            };

            _statusCard.Controls.Add(_statusDot);
            _statusCard.Controls.Add(_statusLabel);
            _statusCard.Controls.Add(_statusHint);
            _statusCard.Controls.Add(_rescanButton);

            Controls.Add(_logoBox);
            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_statusCard);
            Controls.Add(_startButton);
            Controls.Add(appIdLabel);
            Controls.Add(appIdFrame);
            Controls.Add(_appIdButton);
            Controls.Add(_githubButton);
            Controls.Add(_exitButton);
            Controls.Add(_footerLabel);

            _startButton.Click += OnStart;
            _appIdButton.Click += OnOpenAppId;
            _rescanButton.Click += (sender, e) => RefreshSteamStatus();
            _githubButton.Click += (sender, e) => OpenUrl(ProjectUrl);
            _exitButton.Click += (sender, e) => Close();

            _appIdBox.KeyPress += OnAppIdKeyPress;

            _statusTimer = new Timer { Interval = 5000 };
            _statusTimer.Tick += (sender, e) => RefreshSteamStatus();

            Theme.UseDarkScrollBars(this);

            ResumeLayout(false);

            RefreshSteamStatus();
            _statusTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing == true)
            {
                _statusTimer?.Stop();
                _statusTimer?.Dispose();
            }

            base.Dispose(disposing);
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
                _statusLabel.Text = "没有找到 Steam 安装";
                _statusHint.Text = "请先安装并登录 Steam 客户端，SAM 依赖它读取成就数据。";
                return;
            }

            if (running == false)
            {
                _statusDot.DotColor = Theme.Warning;
                _statusLabel.Text = "Steam 未运行";
                _statusHint.Text = "启动 Steam 并登录后点“重新检测”，或直接点下面按钮（会提示）。";
                return;
            }

            bool loggedIn = IsSteamLoggedIn();
            _statusDot.DotColor = loggedIn == true ? Theme.Success : Theme.Warning;
            _statusLabel.Text = loggedIn == true ? "Steam 正在运行 · 已登录" : "Steam 正在运行 · 尚未登录";
            _statusHint.Text = loggedIn == true
                ? "一切就绪，点“选择游戏并开始”即可。"
                : "请在 Steam 客户端里完成登录，否则读不到游戏库。";
        }

        private void OnStart(object sender, EventArgs e)
        {
            if (IsSteamRunning() == false)
            {
                DialogResult answer = MessageBox.Show(
                    this,
                    "没有检测到 Steam 正在运行。\n\nSAM 需要 Steam 处于登录状态才能读写成就。\n仍然要启动选择器吗？",
                    "Steam 未运行",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);

                if (answer != DialogResult.Yes)
                {
                    return;
                }
            }

            Launch("SAM.Picker.exe", null);
        }

        private void OnAppIdKeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar) == true)
            {
                if (e.KeyChar == (char)Keys.Enter || e.KeyChar == (char)Keys.Return)
                {
                    e.Handled = true;
                    OnOpenAppId(sender, EventArgs.Empty);
                }

                return;
            }

            if (char.IsDigit(e.KeyChar) == false)
            {
                e.Handled = true;
            }
        }

        private void OnOpenAppId(object sender, EventArgs e)
        {
            string text = _appIdBox.Text.Trim();
            if (text.Length == 0)
            {
                MessageBox.Show(this, "请先填写游戏 AppID（纯数字，例如 440）。", "缺少 AppID", MessageBoxButtons.OK, MessageBoxIcon.Information);
                _appIdBox.Focus();
                return;
            }

            if (uint.TryParse(text, out uint appId) == false || appId == 0)
            {
                MessageBox.Show(this, "AppID 只能是数字。", "AppID 格式不对", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _appIdBox.Focus();
                _appIdBox.SelectAll();
                return;
            }

            Launch("SAM.Game.exe", appId.ToString());
        }

        private void Launch(string fileName, string argument)
        {
            string path = Path.Combine(AppContext.BaseDirectory, fileName);
            if (File.Exists(path) == false)
            {
                MessageBox.Show(
                    this,
                    "找不到 " + fileName + "。\n\n启动器需要和 SAM.Game.exe / SAM.Picker.exe 放在同一个目录里。",
                    "缺少文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);

                return;
            }

            try
            {
                Process process = string.IsNullOrEmpty(argument) == true
                    ? Process.Start(new ProcessStartInfo(path) { WorkingDirectory = AppContext.BaseDirectory, UseShellExecute = true })
                    : Process.Start(new ProcessStartInfo(path, argument) { WorkingDirectory = AppContext.BaseDirectory, UseShellExecute = true });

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
                MessageBox.Show(this, error.Message, "启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Show();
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
