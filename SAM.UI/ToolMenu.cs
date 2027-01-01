/* Steam Achievement Manager — 「工具」菜单（本文件为新增代码）
 *
 * 8.20.0：把备份中心、库对账、诊断、账号、定时计划、推送设置收进启动器右下角的「工具」里，
 * 一个入口，不往主界面堆按钮。菜单项文本走语言包（tools.* 键）。
 */

using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace SAM.UI
{
    public static class ToolMenu
    {
        public static ContextMenuStrip Build()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkToolStripRenderer(),
                Font = Theme.FontBase,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
            };

            menu.Items.Add(Item("tools.menu.backup", () => Show(new BackupCenterForm())));
            menu.Items.Add(Item("tools.menu.undo", () => Show(new UndoForm())));
            menu.Items.Add(Item("tools.menu.search", () => Show(new SearchForm())));
            menu.Items.Add(Item("tools.menu.history", () => Show(new HistoryForm())));
            menu.Items.Add(Item("tools.menu.stats", () => Show(new StatsOverviewForm())));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("tools.menu.reconcile", () => Show(new ReconcileForm())));
            menu.Items.Add(Item("tools.menu.diagnostics", () => Show(new DiagnosticsForm())));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("tools.menu.accounts", () => Show(new AccountsForm())));
            menu.Items.Add(Item("tools.menu.schedule", () => Show(new ScheduleForm())));
            menu.Items.Add(Item("tools.menu.settings", () => Show(new SettingsForm())));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("tools.menu.dataFolder", OpenDataFolder));

            return menu;
        }

        private static ToolStripMenuItem Item(string key, Action action)
        {
            var item = new ToolStripMenuItem(Lang.T(key));
            item.Click += (sender, e) =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    Log.Write("tools", "打开工具窗口失败：" + key, exception);
                    MessageBox.Show(exception.Message, Lang.T("common.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            return item;
        }

        /// <summary>每个工具窗口都用模态开，关掉就回到启动器。</summary>
        private static void Show(Form form)
        {
            using (form)
            {
                form.ShowDialog();
            }
        }

        private static void OpenDataFolder()
        {
            string directory = AppPaths.DataDirectory;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo
            {
                FileName = directory,
                UseShellExecute = true,
            });
        }
    }
}
