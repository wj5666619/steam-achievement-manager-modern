/* Steam Achievement Manager — 设置（本文件为新增代码）
 *
 * 8.20.0：推送地址 + 挂时长每日目标。
 * 8.21.0：加上并发（扫描连接数 / 批量子进程）、更新通道、全局热键、免打扰时段、三类通知开关。
 *
 * 全部只存本机 %APPDATA%\SAM-Modern\settings.json，不随仓库/官网发布。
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
        private readonly NumericUpDown _scanConnections;
        private readonly NumericUpDown _batchWorkers;
        private readonly NumericUpDown _paceDelay;
        private readonly NumericUpDown _paceJitter;
        private readonly ThemedComboBox _channel;
        private readonly ThemedCheckBox _hotkeys;
        private readonly TextBox _silentFrom;
        private readonly TextBox _silentTo;
        private readonly ThemedCheckBox _notifyStart;
        private readonly ThemedCheckBox _notifyDone;
        private readonly ThemedCheckBox _notifyFail;
        private readonly Label _status;

        public SettingsForm()
        {
            var form = ToolKit.Form(Lang.T("tools.settings.title"), 700, 624);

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

            Controls.Add(ToolKit.Label(Lang.T("tools.settings.webhookLabel"), 20, 16, 660, 20, false, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.webhookHint"), 20, 38, 660, 32, true));

            _webhook = new TextBox
            {
                Bounds = new Rectangle(20, 74, 660, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                Text = AppSettings.Webhook ?? string.Empty,
            };
            Controls.Add(_webhook);

            // 并发
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.concurrencyLabel"), 20, 110, 660, 20, false, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.concurrencyHint"), 20, 132, 660, 32, true));

            // 8.21.0 修：标签与数字框原来都压在 (20,168) 上，标签把数字框盖住了，看不见也点不了。
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.scanConnections"), 20, 168, 104, 24, true));
            _scanConnections = Number(128, 168, AppSettings.ScanConnections, 0, 16);
            Controls.Add(_scanConnections);
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.batchWorkers"), 214, 168, 104, 24, true));
            _batchWorkers = Number(322, 168, AppSettings.BatchWorkers, 0, 16);
            Controls.Add(_batchWorkers);

            // 更新通道
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.channelLabel"), 20, 204, 660, 20, false, true));
            _channel = new ThemedComboBox
            {
                Bounds = new Rectangle(20, 226, 200, 28),
                BackColor = Theme.Field,
            };
            _channel.Items.Add(Lang.T("tools.settings.channelStable"));
            _channel.Items.Add(Lang.T("tools.settings.channelBeta"));
            _channel.SelectedIndex = AppSettings.Channel == "beta" ? 1 : 0;
            Controls.Add(_channel);

            // 热键
            _hotkeys = new ThemedCheckBox
            {
                Bounds = new Rectangle(240, 226, 420, 26),
                Text = Lang.T("tools.settings.hotkeys", Hotkeys.Describe()),
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
                Checked = AppSettings.Hotkeys,
            };
            Controls.Add(_hotkeys);

            // 免打扰
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.silentLabel"), 20, 262, 660, 20, false, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.silentHint"), 20, 284, 660, 32, true));

            _silentFrom = TimeBox(20, 320, AppSettings.SilentFrom, "例 22:00");
            _silentTo = TimeBox(120, 320, AppSettings.SilentTo, "例 08:00");
            Controls.Add(_silentFrom);
            Controls.Add(_silentTo);
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.silentTo"), 96, 320, 22, 24, true));

            // 通知事件
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.eventsLabel"), 20, 356, 660, 20, false, true));
            _notifyStart = Check(20, 380, Lang.T("tools.settings.notifyStart"), AppSettings.NotifyStart);
            _notifyDone = Check(240, 380, Lang.T("tools.settings.notifyDone"), AppSettings.NotifyDone);
            _notifyFail = Check(460, 380, Lang.T("tools.settings.notifyFail"), AppSettings.NotifyFail);
            Controls.Add(_notifyStart);
            Controls.Add(_notifyDone);
            Controls.Add(_notifyFail);

            // 挂时长目标
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.goalLabel"), 20, 416, 660, 20, false, true));
            _goal = new TextBox
            {
                Bounds = new Rectangle(20, 438, 80, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                Text = (AppSettings.IdleDailyGoalMinutes / 60).ToString(CultureInfo.InvariantCulture),
                PlaceholderText = "0",
            };
            Controls.Add(_goal);
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.goalHint"), 110, 442, 570, 18, true));

            // 解锁节奏：每款 / 每条之间的基础间隔 + 随机抖动，0 表示不等待
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.paceLabel"), 20, 462, 660, 20, false, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.paceHint"), 20, 482, 660, 32, true));
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.paceDelay"), 20, 522, 104, 24, true));
            _paceDelay = Number(128, 522, AppSettings.UnlockDelayMs, 0, 60000);
            Controls.Add(_paceDelay);
            Controls.Add(ToolKit.Label(Lang.T("tools.settings.paceJitter"), 214, 522, 104, 24, true));
            _paceJitter = Number(322, 522, AppSettings.UnlockJitterMs, 0, 60000);
            Controls.Add(_paceJitter);

            _status = ToolKit.Label("", 20, 558, 660, 18, true);
            Controls.Add(_status);

            var test = ToolKit.Button(Lang.T("tools.settings.test"), 20, 582, 130, 36);
            test.Click += async (sender, e) => await TestAsync();
            Controls.Add(test);

            var save = ToolKit.Button(Lang.T("apikey.save"), 160, 582, 120, 36, true);
            save.Click += (sender, e) => Save();
            Controls.Add(save);

            var close = ToolKit.Button(Lang.T("idle.close"), 580, 582, 100, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);
        }

        private static NumericUpDown Number(int x, int y, int value, int min, int max)
        {
            return new NumericUpDown
            {
                Bounds = new Rectangle(x, y, 60, 24),
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, value)),
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.FontSmall,
            };
        }

        private static TextBox TimeBox(int x, int y, string value, string hint)
        {
            var box = new TextBox
            {
                Bounds = new Rectangle(x, y, 72, 24),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
            };
            HintInput.Attach(box, hint, value);
            return box;
        }

        private static ThemedCheckBox Check(int x, int y, string text, bool value)
        {
            return new ThemedCheckBox
            {
                Bounds = new Rectangle(x, y, 210, 24),
                Text = text,
                ForeColor = Theme.Text,
                Font = Theme.FontSmall,
                Checked = value,
            };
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

            string from = HintInput.Text(_silentFrom);
            string to = HintInput.Text(_silentTo);
            if ((from.Length > 0 && IsTime(from) == false) || (to.Length > 0 && IsTime(to) == false))
            {
                _status.Text = Lang.T("tools.settings.badSilent");
                return;
            }

            AppSettings.Webhook = url.Length == 0 ? null : url;
            AppSettings.IdleDailyGoalMinutes = hours * 60;
            AppSettings.ScanConnections = (int)_scanConnections.Value;
            AppSettings.BatchWorkers = (int)_batchWorkers.Value;
            AppSettings.UnlockDelayMs = (int)_paceDelay.Value;
            AppSettings.UnlockJitterMs = (int)_paceJitter.Value;
            AppSettings.Channel = _channel.SelectedIndex == 1 ? "beta" : "stable";
            AppSettings.Hotkeys = _hotkeys.Checked;
            AppSettings.SilentFrom = from;
            AppSettings.SilentTo = to;
            AppSettings.NotifyStart = _notifyStart.Checked;
            AppSettings.NotifyDone = _notifyDone.Checked;
            AppSettings.NotifyFail = _notifyFail.Checked;
            AppSettings.Save();
            _status.Text = Lang.T("tools.settings.saved");
        }

        private static bool IsTime(string text)
        {
            string[] parts = text.Split(':');
            return parts.Length == 2 &&
                   int.TryParse(parts[0], out int hour) == true && hour >= 0 && hour <= 23 &&
                   int.TryParse(parts[1], out int minute) == true && minute >= 0 && minute <= 59;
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


