using System;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Batch
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Lang.Initialize();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool dryRun = false;
            bool autoStart = false;
            foreach (string argument in args)
            {
                if (string.Equals(argument, "--dry-run", StringComparison.OrdinalIgnoreCase) == true)
                {
                    dryRun = true;
                }
                else if (string.Equals(argument, "--auto-start", StringComparison.OrdinalIgnoreCase) == true)
                {
                    autoStart = true;
                }
            }

            if (API.Steam.GetInstallPath() == Application.StartupPath)
            {
                MessageBox.Show(
                    Lang.T("app.steamDirectory"),
                    Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            using (API.Client client = new())
            {
                try
                {
                    client.Initialize(0);
                }
                catch (API.ClientInitializeException e)
                {
                    MessageBox.Show(
                        Lang.T("app.noSteam") + (string.IsNullOrEmpty(e.Message) == true ? "" : "\n\n(" + e.Message + ")"),
                        Lang.T("common.error"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return;
                }
                catch (DllNotFoundException)
                {
                    MessageBox.Show(
                        Lang.T("app.unexpected"),
                        Lang.T("common.error"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return;
                }

                using (var form = new BatchForm(client, dryRun, autoStart))
                {
                    Application.Run(form);
                }
            }
        }
    }
}
