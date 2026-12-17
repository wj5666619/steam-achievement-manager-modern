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
            using (var mutex = new Mutex(true, "SAM.Launcher.SingleInstance", out bool created))
            {
                if (created == false)
                {
                    MessageBox.Show(
                        "启动器已经在运行了。",
                        "Steam Achievement Manager",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);

                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (var form = new LauncherForm())
                {
                    Theme.EnableDarkFrame(form);
                    Application.Run(form);
                }
            }
        }
    }
}
