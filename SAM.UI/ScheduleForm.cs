/* Steam Achievement Manager — 定时计划（本文件为新增代码）
 *
 * 8.20.0：注册两个「当前用户」的计划任务，不需要管理员：
 *   SAM-Modern Idle   每天 HH:mm  → SAM.exe idle --tray（静默进托盘，接着挂上次的清单）
 *   SAM-Modern Batch  每周日 HH:mm → SAM.exe batch --headless --yes（无人值守，结果写报告/推 Webhook）
 *
 * 一律用 schtasks.exe 读写，不引 COM；任务名固定，重复创建用 /F 覆盖。
 * 停用 / 删除 / 查询状态都在这一页。
 */

using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class ScheduleForm : Form
    {
        private const string IdleTask = "SAM-Modern Idle";
        private const string BatchTask = "SAM-Modern Batch";

        private readonly TextBox _idleTime;
        private readonly TextBox _batchTime;
        private readonly Label _idleState;
        private readonly Label _batchState;
        private readonly Label _status;

        public ScheduleForm()
        {
            var form = ToolKit.Form(Lang.T("tools.schedule.title"), 700, 360);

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

            Controls.Add(ToolKit.Label(Lang.T("tools.schedule.subtitle"), 20, 14, 660, 32, true));

            // 每日挂时长
            Controls.Add(ToolKit.Label(Lang.T("tools.schedule.idleRow"), 20, 64, 220, 22, false, true));
            _idleTime = TimeBox(250, 62);
            Controls.Add(_idleTime);
            var idleCreate = ToolKit.Button(Lang.T("tools.schedule.enable"), 350, 58, 110, 32, true);
            idleCreate.Click += (sender, e) => CreateIdle();
            Controls.Add(idleCreate);
            var idleDelete = ToolKit.Button(Lang.T("tools.schedule.disable"), 470, 58, 110, 32);
            idleDelete.Click += (sender, e) => DeleteTask(IdleTask);
            Controls.Add(idleDelete);
            _idleState = ToolKit.Label("", 20, 96, 560, 18, true);
            Controls.Add(_idleState);

            // 每周整库
            Controls.Add(ToolKit.Label(Lang.T("tools.schedule.batchRow"), 20, 136, 220, 22, false, true));
            _batchTime = TimeBox(250, 134);
            Controls.Add(_batchTime);
            var batchCreate = ToolKit.Button(Lang.T("tools.schedule.enable"), 350, 130, 110, 32, true);
            batchCreate.Click += (sender, e) => CreateBatch();
            Controls.Add(batchCreate);
            var batchDelete = ToolKit.Button(Lang.T("tools.schedule.disable"), 470, 130, 110, 32);
            batchDelete.Click += (sender, e) => DeleteTask(BatchTask);
            Controls.Add(batchDelete);
            _batchState = ToolKit.Label("", 20, 168, 660, 40, true);
            Controls.Add(_batchState);

            _status = ToolKit.Label("", 20, 224, 660, 40, true);
            Controls.Add(_status);

            var refresh = ToolKit.Button(Lang.T("common.refresh"), 20, 300, 120, 36);
            refresh.Click += (sender, e) => RefreshStates();
            Controls.Add(refresh);

            var close = ToolKit.Button(Lang.T("idle.close"), 580, 300, 100, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) =>
            {
                RefreshStates();
                _status.Text = Lang.T("tools.schedule.note");
            };
        }

        private static TextBox TimeBox(int x, int y)
        {
            return new TextBox
            {
                Bounds = new Rectangle(x, y, 80, 24),
                Text = "08:00",
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Theme.Field,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                MaxLength = 5,
            };
        }

        private void CreateIdle()
        {
            string time = Normalize(_idleTime.Text);
            if (time == null)
            {
                _status.Text = Lang.T("tools.schedule.badTime");
                return;
            }

            string args = "\"" + Self.ExecutablePath + "\" idle --tray";
            Run("/Create /F /SC DAILY /ST " + time + " /TN \"" + IdleTask + "\" /TR \"" + args + "\"");
            RefreshStates();
        }

        private void CreateBatch()
        {
            string time = Normalize(_batchTime.Text);
            if (time == null)
            {
                _status.Text = Lang.T("tools.schedule.badTime");
                return;
            }

            string args = "\"" + Self.ExecutablePath + "\" batch --headless --yes";
            Run("/Create /F /SC WEEKLY /D SUN /ST " + time + " /TN \"" + BatchTask + "\" /TR \"" + args + "\"");
            RefreshStates();
        }

        private void DeleteTask(string name)
        {
            Run("/Delete /F /TN \"" + name + "\"");
            RefreshStates();
        }

        private void RefreshStates()
        {
            _idleState.Text = Lang.T("tools.schedule.state", IdleTask, Query(IdleTask));
            _batchState.Text = Lang.T("tools.schedule.state", BatchTask, Query(BatchTask));
        }

        private static string Query(string name)
        {
            int code = RunTask("/Query /TN \"" + name + "\"", null);
            return code == 0 ? Lang.T("tools.schedule.on") : Lang.T("tools.schedule.off");
        }

        /// <summary>「8:00」「08：00」「0800」都收进来，统一成 HH:mm；非法返回 null。</summary>
        private static string Normalize(string text)
        {
            string value = (text ?? string.Empty).Replace('：', ':').Trim();
            if (value.Contains(":") == false && value.Length == 4 && int.TryParse(value, out _) == true)
            {
                value = value.Substring(0, 2) + ":" + value.Substring(2);
            }

            if (DateTime.TryParseExact(value, new[] { "H:mm", "HH:mm" }, null, System.Globalization.DateTimeStyles.None, out DateTime parsed) == false)
            {
                return null;
            }

            return parsed.ToString("HH:mm");
        }

        private void Run(string arguments, bool silent = false)
        {
            RunTask(arguments, silent == true ? null : _status);
        }

        private static int RunTask(string arguments, Label status)
        {
            try
            {
                var start = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };

                using var process = Process.Start(start);
                process.WaitForExit(20000);
                if (status != null && status.IsDisposed == false)
                {
                    if (process.ExitCode == 0)
                    {
                        status.Text = Lang.T("tools.schedule.done");
                    }
                    else
                    {
                        string error = process.StandardError.ReadToEnd();
                        status.Text = Lang.T("tools.schedule.failed", process.ExitCode, Trim(error));
                    }
                }

                return process.ExitCode;
            }
            catch (Exception e)
            {
                if (status != null && status.IsDisposed == false)
                {
                    status.Text = e.Message;
                }

                return -1;
            }
        }

        private static string Trim(string text)
        {
            text = (text ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
            return text.Length > 120 ? text.Substring(0, 120) : text;
        }
    }
}
