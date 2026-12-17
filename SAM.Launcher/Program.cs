using System;
using System.Threading;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Launcher
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Lang.Initialize();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            using (var mutex = new Mutex(true, "SAM.Launcher.SingleInstance", out bool created))
            {
                if (created == false)
                {
                    MessageBox.Show(
                        Lang.Current.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true
                            ? "启动器已经在运行了。"
                            : "The launcher is already running.",
                        "Steam Achievement Manager",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);

                    return;
                }

                using (var form = new LauncherForm())
                {
                    Theme.EnableDarkFrame(form);
                    Application.Run(form);
                }
            }
        }
    }
}
