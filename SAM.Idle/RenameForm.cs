/* 挂时长 — 改名小窗口（本文件为新增代码）
 *
 * 只做一件事：给某个 AppID 起一个显示名。留空表示用 AppID 本身。
 */

using System;
using System.Drawing;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Idle
{
    internal sealed class RenameForm : Form
    {
        private readonly TextBox _box;

        public RenameForm(string title, string initial, uint appId)
        {
            Font = Theme.FontBase;
            BackColor = Theme.Window;
            ForeColor = Theme.Text;
            ClientSize = new Size(420, 176);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Icon = Theme.AppIcon;
            Text = title;
            KeyPreview = true;

            var caption = new Label
            {
                Bounds = new Rectangle(20, 18, 380, 20),
                Font = Theme.FontStrong,
                ForeColor = Theme.Text,
                AutoSize = false,
                BackColor = Color.Transparent,
                Text = title,
            };

            var hint = new Label
            {
                Bounds = new Rectangle(20, 42, 380, 18),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                AutoSize = false,
                BackColor = Color.Transparent,
                Text = Lang.T("idle.rename.label") + "   ·   #" + appId,
            };

            _box = new TextBox
            {
                Bounds = new Rectangle(20, 70, 380, 26),
                MaxLength = 60,
                Font = Theme.FontBase,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Text = initial ?? string.Empty,
            };

            var ok = new RoundedButton
            {
                Bounds = new Rectangle(220, 118, 90, 34),
                Accent = true,
                CornerRadius = 8,
                Font = Theme.FontSmallStrong,
                Text = Lang.T("idle.ok"),
            };

            var cancel = new RoundedButton
            {
                Bounds = new Rectangle(318, 118, 82, 34),
                Ghost = true,
                CornerRadius = 8,
                Font = Theme.FontSmall,
                Text = Lang.T("idle.cancel"),
            };

            Controls.Add(caption);
            Controls.Add(hint);
            Controls.Add(_box);
            Controls.Add(ok);
            Controls.Add(cancel);

            ok.Click += (sender, e) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            cancel.Click += (sender, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            KeyDown += (sender, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    DialogResult = DialogResult.OK;
                    Close();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
            };

            Theme.EnableDarkFrame(this);
            Shown += (sender, e) =>
            {
                _box.Focus();
                _box.SelectAll();
            };
        }

        /// <summary>用户填的名字（已去空白，可能为空）。</summary>
        public string Value
        {
            get { return _box.Text.Trim(); }
        }
    }
}
