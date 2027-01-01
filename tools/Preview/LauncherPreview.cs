/* 仅用于生成启动器界面预览截图（不参与发布、不依赖 Steam）。 */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Preview
{
    /// <summary>启动器门面窗口的新令牌预览，供官网截图墙使用。</summary>
    internal class LauncherPreview : Form
    {
        public LauncherPreview(string locale = "zh")
        {
            this.Text = "Steam Achievement Manager " + Theme.TitleVersion;
            this.ClientSize = new Size(648, 440);
            this.BackColor = Theme.Window;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;
            this.DoubleBuffered = true;

            bool fr = locale == "fr";

            // 顶部：Logo + 标题 + 副标题 + 语言按钮
            var logo = new PictureBox
            {
                Bounds = new Rectangle(24, 22, 48, 48),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
            };
            if (Theme.AppIcon != null)
            {
                using (var large = new Icon(Theme.AppIcon, 64, 64))
                {
                    logo.Image = large.ToBitmap();
                }
            }

            var title = new Label
            {
                Bounds = new Rectangle(84, 22, 440, 26),
                Font = Theme.FontTitle,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Text = "Steam Achievement Manager",
            };
            var subtitle = new Label
            {
                Bounds = new Rectangle(84, 48, 470, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = fr
                    ? "Version " + Theme.TitleVersion + " · Déverrouiller les succès"
                    : "版本 " + Theme.TitleVersion + " · 一键解锁成就 / 修改统计数据",
            };
            var language = MakeGhostButton(536, 22, 88, 28, fr ? "Français" : "简体中文", Glyphs.Globe, Theme.TextDim, Theme.FontSmall, 6);

            // 状态卡
            var statusCard = MakeCard(24, 84, 600, 62);
            var dot = new Label
            {
                Bounds = new Rectangle(18, 25, 10, 10),
                BackColor = Color.Transparent,
            };
            dot.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var glow = new SolidBrush(Theme.Mix(Theme.Success, Theme.Surface, 0.55f)))
                {
                    g.FillEllipse(glow, new Rectangle(-2, -2, 14, 14));
                }
                using (var brush = new SolidBrush(Theme.Success))
                {
                    g.FillEllipse(brush, new Rectangle(0, 0, 10, 10));
                }
            };
            var statusLabel = new Label
            {
                Bounds = new Rectangle(38, 13, 380, 20),
                Font = Theme.FontStrong,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Text = fr ? "Steam en cours · Connecté" : "Steam 正在运行 · 已登录",
            };
            var statusHint = new Label
            {
                Bounds = new Rectangle(38, 33, 440, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = fr ? "Prêt, choisissez un jeu pour commencer." : "一切就绪，点「选择游戏并开始」即可。",
            };
            var rescan = MakeGhostButton(496, 17, 88, 28, fr ? "Réessayer" : "重新检测", 0, Theme.TextDim, Theme.FontSmall, 6);
            statusCard.Controls.Add(dot);
            statusCard.Controls.Add(statusLabel);
            statusCard.Controls.Add(statusHint);
            statusCard.Controls.Add(rescan);

            // 主按钮行
            var start = new RoundedButton
            {
                Bounds = new Rectangle(24, 166, 248, 46),
                Accent = true,
                CornerRadius = 9,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Flash, 18, Theme.AccentText),
                GlyphSize = 18,
                Text = fr ? "Choisir un jeu" : "选择游戏并开始",
            };
            var batch = new RoundedButton
            {
                Bounds = new Rectangle(288, 166, 336, 46),
                Ghost = true,
                CornerRadius = 9,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Layers, 18, Theme.Accent),
                GlyphSize = 18,
                Text = fr ? "Tout déverrouiller" : "一键解锁全部游戏",
            };

            // AppID 行
            var appIdLabel = new Label
            {
                Bounds = new Rectangle(24, 220, 260, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = fr ? "Ou par AppID direct :" : "已知 AppID 时可直接进入：",
            };
            var appIdFrame = MakeCard(24, 242, 204, 42, Theme.SurfaceAlt);
            var appIdPlaceholder = new Label
            {
                Bounds = new Rectangle(14, 12, 176, 18),
                Font = Theme.FontBase,
                ForeColor = Theme.TextMuted,
                BackColor = Color.Transparent,
                Text = fr ? "AppID ou lien" : "AppID 或商店链接",
            };
            appIdFrame.Controls.Add(appIdPlaceholder);
            var appIdBtn = MakeGhostButton(236, 242, 120, 42, fr ? "Ouvrir" : "直接打开", 0, Theme.TextDim, Theme.FontBase, 8);
            var idle = MakeGhostButton(368, 242, 256, 42, fr ? "Idle" : "挂时长", Glyphs.Clock, Theme.Accent, Theme.FontStrong, 8);

            // 公告卡
            var announceCard = MakeCard(24, 288, 600, 92);
            var announceTitle = new Label
            {
                Bounds = new Rectangle(16, 7, 220, 18),
                Font = Theme.FontStrong,
                ForeColor = Theme.Accent,
                BackColor = Color.Transparent,
                Text = "📢 公告",
            };
            var starLink = new Label
            {
                Bounds = new Rectangle(16, 25, 560, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Text = "★ 觉得这个项目有用，请在 GitHub 点个 Star 支持一下",
            };
            var groupLink = new Label
            {
                Bounds = new Rectangle(16, 43, 560, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Text = "🐧 Bug 反馈 / 交流群：QQ 1090095824",
            };
            var telegramLink = new Label
            {
                Bounds = new Rectangle(16, 61, 560, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Text = "✈️ 电报群：t.me/wj5666619",
            };
            announceCard.Controls.Add(announceTitle);
            announceCard.Controls.Add(starLink);
            announceCard.Controls.Add(groupLink);
            announceCard.Controls.Add(telegramLink);

            // 底行
            var github = MakeGhostButton(24, 382, 150, 36, "GitHub", Glyphs.Refresh, Theme.Accent, Theme.FontSmall, 8);
            var tools = MakeGhostButton(182, 382, 110, 36, fr ? "Outils" : "工具", 0, Theme.TextDim, Theme.FontSmall, 8);
            var footer = new Label
            {
                Bounds = new Rectangle(300, 390, 196, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent,
                Text = "zlib 许可 · 基于 gibbed 翻新",
            };
            var exit = MakeGhostButton(504, 382, 120, 36, fr ? "Quitter" : "退出", 0, Theme.TextDim, Theme.FontSmall, 8);

            this.Controls.AddRange(new Control[]
            {
                logo, title, subtitle, language,
                statusCard, start, batch, appIdLabel, appIdFrame, appIdBtn, idle,
                announceCard, github, tools, footer, exit,
            });
        }

        private static Panel MakeCard(int x, int y, int w, int h, Color? back = null)
        {
            var card = new Panel
            {
                Bounds = new Rectangle(x, y, w, h),
                BackColor = back ?? Theme.Surface,
            };
            card.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                Theme.DrawRounded(g, rect, 8, Theme.Border);
            };
            return card;
        }

        private static RoundedButton MakeGhostButton(int x, int y, int w, int h, string text, int glyph, Color glyphColor, Font font, int radius)
        {
            var button = new RoundedButton
            {
                Bounds = new Rectangle(x, y, w, h),
                Ghost = true,
                CornerRadius = radius,
                Font = font,
                Text = text,
            };
            if (glyph != 0)
            {
                button.Glyph = Glyphs.Create(glyph, 14, glyphColor);
                button.GlyphSize = 14;
            }
            return button;
        }
    }
}
