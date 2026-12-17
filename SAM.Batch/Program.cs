using System;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Batch
{
    public static class Program
    {
        /// <summary>角色：batch [--dry-run] [--auto-start]。单 exe 下由 SAM.Program 分发。</summary>
        public static void Run(string[] args)
        {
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

            if (API.Steam.GetInstallPath() == Self.Directory)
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
