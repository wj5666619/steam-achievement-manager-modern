/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>
    /// 8.17.0：填 Steam Web API Key 的小窗。
    ///
    /// 为什么要它：Steam 客户端对「家人共享」的游戏也报 IsSubscribedApp = true，
    /// 而本机磁盘上没有任何授权归属信息（localconfig / config.vdf / libraryfolders 都没有 owner 字段），
    /// 想分清「这款是我的」还是「这款是家人共享给我的」，只能问 Web API 的 GetOwnedGames。
    /// Key 只存在本机 %APPDATA%\SAM-Modern\settings.json，不写日志、不上传。
    /// 不填也能用：全库照常列出、照常解锁，只是不标注共享。
    /// </summary>
    public sealed class SteamKeyForm : Form
    {
        private const string KeyPage = "https://steamcommunity.com/dev/apikey";

        private readonly TextBox _box;

        public SteamKeyForm()
        {
            SuspendLayout();

            Font = Theme.FontBase;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            ClientSize = new Size(520, 268);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            DoubleBuffered = true;
            Icon = Theme.AppIcon;
            Text = Lang.T("apikey.title");

            Theme.EnableDarkFrame(this);

            var title = new Label
            {
                Bounds = new Rectangle(20, 16, 480, 24),
                Font = Theme.FontTitle,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Text = Lang.T("apikey.title"),
            };

            var hint = new Label
            {
                Bounds = new Rectangle(20, 46, 480, 86),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = Lang.T("apikey.hint"),
            };

            var boxFrame = new Panel
            {
                Bounds = new Rectangle(20, 138, 480, 34),
                BackColor = Theme.Field,
                Padding = new Padding(0),
            };

            boxFrame.Paint += (sender, e) =>
                Theme.DrawRounded(e.Graphics, new Rectangle(0, 0, boxFrame.Width, boxFrame.Height), 6, Theme.Border);

            _box = new TextBox
            {
                Bounds = new Rectangle(10, 7, 460, 20),
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                Text = AppSettings.SteamApiKey ?? string.Empty,
            };

            boxFrame.Controls.Add(_box);

            var link = new LinkLabel
            {
                Bounds = new Rectangle(20, 180, 480, 20),
                Font = Theme.FontSmall,
                LinkColor = Theme.Accent,
                ActiveLinkColor = Theme.Accent,
                VisitedLinkColor = Theme.Accent,
                BackColor = Color.Transparent,
                Text = Lang.T("apikey.getPage"),
            };

            link.LinkClicked += (sender, e) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(KeyPage) { UseShellExecute = true });
                }
                catch (Exception)
                {
                    // 没默认浏览器就算了，用户自己复制地址
                }
            };

            var save = new RoundedButton
            {
                Bounds = new Rectangle(20, 214, 124, 34),
                CornerRadius = 8,
                Accent = true,
                Font = Theme.FontSmallStrong,
                Text = Lang.T("apikey.save"),
            };

            var clear = new RoundedButton
            {
                Bounds = new Rectangle(156, 214, 124, 34),
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
                Text = Lang.T("apikey.clear"),
            };

            var cancel = new RoundedButton
            {
                Bounds = new Rectangle(376, 214, 124, 34),
                CornerRadius = 8,
                Ghost = true,
                Font = Theme.FontSmall,
                Text = Lang.T("apikey.cancel"),
            };

            save.Click += (sender, e) =>
            {
                string value = (_box.Text ?? string.Empty).Trim();
                AppSettings.SteamApiKey = value.Length == 0 ? null : value;
                AppSettings.Save();
                SteamOwnership.Forget(); // 换了 key，自有集合必须重拉
                Log.Write("owned", value.Length == 0 ? "api-key cleared" : "api-key saved");
                DialogResult = DialogResult.OK;
                Close();
            };

            clear.Click += (sender, e) =>
            {
                _box.Text = string.Empty;
                AppSettings.SteamApiKey = null;
                AppSettings.Save();
                SteamOwnership.Forget();
                Log.Write("owned", "api-key cleared");
                DialogResult = DialogResult.OK;
                Close();
            };

            cancel.Click += (sender, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            AcceptButton = null;
            Controls.Add(title);
            Controls.Add(hint);
            Controls.Add(boxFrame);
            Controls.Add(link);
            Controls.Add(save);
            Controls.Add(clear);
            Controls.Add(cancel);

            ResumeLayout(false);
        }
    }
}
