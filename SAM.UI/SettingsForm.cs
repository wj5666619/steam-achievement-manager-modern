/* Steam Achievement Manager — 推送与挂机目标设置（本文件为新增代码）
 *
 * 8.20.0：两个「只需要一个输入框」的设置，开成一个小窗口：
 *   · 整库跑完的推送地址（Telegram / Discord / ntfy / Bark 都认，留空即关闭）
 *   · 挂时长每日目标（小时，0 表示不限）
 *
 * 地址只存本机的 %APPDATA%\SAM-Modern\settings.json，不随仓库/官网发布。
 */

using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class SettingsForm : Form
    {
        private readonly TextBox _webhook;
        private readonly TextBox _goal;
        private readonly Label _status;

        public SettingsForm()
        {
            var form = ToolKit.Form(Lang.T("tools.settings.title"), 660, 320);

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

            Controls.Add(ToolKit.Label(Lang.T("tools.settings.webhookLabel"), 20, 18, 620, 20, false, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.webhookHint"), 20, 40, 620, 34, true));

            _webhook = new TextBox
            {
                Bounds = new Rectangle(20, 78, 620, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                Text = AppSettings.Webhook ?? string.Empty,
            };
            Controls.Add(_webhook);

            Controls.Add(ToolKit.Label(Lang.T("tools.settings.goalLabel"), 20, 118, 620, 20, false, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.goalHint"), 20, 140, 620, 34, true));

            _goal = new TextBox
            {
                Bounds = new Rectangle(20, 178, 80, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                Text = (AppSettings.IdleDailyGoalMinutes / 60).ToString(CultureInfo.InvariantCulture),
            };
            Controls.Add(_goal);

            _status = ToolKit.Label("", 120, 182, 520, 18, true);
            Controls.Add(_status);

            var test = ToolKit.Button(Lang.T("tools.settings.test"), 20, 220, 140, 36);
            test.Click += async (sender, e) => await TestAsync();
            Controls.Add(test);

            var save = ToolKit.Button(Lang.T("apikey.save"), 170, 220, 130, 36, true);
            save.Click += (sender, e) => Save();
            Controls.Add(save);

            var close = ToolKit.Button(Lang.T("idle.close"), 540, 220, 100, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);
        }

        private void Save()
        {
            string url = (_webhook.Text ?? string.Empty).Trim();
            if (url.Length > 0 &&
                (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == false &&
                 url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == false))
            {
                _status.Text = Lang.T("tools.settings.badUrl");
                return;
            }

            int hours = 0;
            if (int.TryParse((_goal.Text ?? "0").Trim(), out hours) == false || hours < 0 || hours > 24)
            {
                _status.Text = Lang.T("tools.settings.badGoal");
                return;
            }

            AppSettings.Webhook = url.Length == 0 ? null : url;
            AppSettings.IdleDailyGoalMinutes = hours * 60;
            AppSettings.Save();
            _status.Text = Lang.T("tools.settings.saved");
        }

        private async System.Threading.Tasks.Task TestAsync()
        {
            string url = (_webhook.Text ?? string.Empty).Trim();
            if (url.Length == 0)
            {
                _status.Text = Lang.T("tools.settings.badUrl");
                return;
            }

            // 用输入框里的地址临时试一发，不用先保存
            string previous = AppSettings.Webhook;
            AppSettings.Webhook = url;
            _status.Text = Lang.T("tools.settings.testing");
            bool ok = await Webhook.SendAsync(Lang.T("tools.settings.testText"), "SAM-Modern");
            AppSettings.Webhook = previous;
            _status.Text = ok == true ? Lang.T("tools.settings.testOk") : Lang.T("tools.settings.testFail");
        }
    }
}
