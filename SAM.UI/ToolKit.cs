/* Steam Achievement Manager — 工具窗口的公共零件（本文件为新增代码）
 *
 * 8.20.0 加的备份中心 / 库对账 / 诊断 / 账号 / 定时计划都是「一屏表格 + 几个按钮」，
 * 这里把主题、字号、边距统一掉，省得每个窗口各写一遍配色。
 */

using System.Drawing;
using System.Windows.Forms;

namespace SAM.UI
{
    internal static class ToolKit
    {
        public static Form Form(string title, int width, int height)
        {
            var form = new Form
            {
                Text = title,
                ClientSize = new Size(width, height),
                BackColor = Theme.Window,
                ForeColor = Theme.Text,
                Font = Theme.FontBase,
                FormBorderStyle = FormBorderStyle.FixedSingle,
                MaximizeBox = false,
                MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false,
                Icon = Theme.LauncherIcon,
            };

            // 次要窗口统一套深色标题栏，与主窗口 / 管理器 / 选择器保持一致。
            Theme.EnableDarkFrame(form);

            return form;
        }

        public static Label Label(string text, int x, int y, int width, int height, bool muted = false, bool strong = false)
        {
            return new Label
            {
                Text = text,
                Bounds = new Rectangle(x, y, width, height),
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = muted == true ? Theme.TextDim : Theme.Text,
                Font = strong == true ? Theme.FontStrong : Theme.FontSmall,
            };
        }

        public static RoundedButton Button(string text, int x, int y, int width, int height, bool accent = false)
        {
            return new RoundedButton
            {
                Text = text,
                Bounds = new Rectangle(x, y, width, height),
                CornerRadius = 8,
                Accent = accent,
                Ghost = accent == false,
                Font = accent == true ? Theme.FontStrong : Theme.FontSmall,
            };
        }

        public static ThemedDataGridView Grid(int x, int y, int width, int height)
        {
            return new ThemedDataGridView
            {
                Bounds = new Rectangle(x, y, width, height),
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 30,
                BackgroundColor = Theme.ListBackground,
            };
        }

        public static void Columns(ThemedDataGridView grid, params (string Name, string Header, int Weight)[] columns)
        {
            foreach (var column in columns)
            {
                grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = column.Name,
                    HeaderText = column.Header,
                    FillWeight = column.Weight,
                });
            }
        }

        /// <summary>把「调子进程」这件事做统一：找不到 exe 就返回 false，不抛异常到界面。</summary>
        public static bool RunSelf(params string[] args)
        {
            try
            {
                var process = Self.Start(args);
                return process != null;
            }
            catch (System.Exception e)
            {
                Log.Write("tools", "拉起子进程失败：" + string.Join(" ", args), e);
                return false;
            }
        }
    }
}
