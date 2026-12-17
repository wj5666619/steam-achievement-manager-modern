/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Game
{
    public static class Program
    {
        /// <summary>角色：game &lt;appId&gt; [--auto-unlock] [--report path]。单 exe 下由 SAM.Program 分发。</summary>
        public static void Run(string[] args)
        {
            long appId;
            bool autoUnlock = false;
            string reportPath = null;

            if (args.Length == 0)
            {
                Self.Start(Self.PickerCommand);
                return;
            }

            string first = null;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--auto-unlock":
                    {
                        autoUnlock = true;
                        continue;
                    }

                    case "--report":
                    {
                        if (i + 1 < args.Length)
                        {
                            reportPath = args[++i];
                        }

                        continue;
                    }
                }

                first ??= args[i];
            }

            if (long.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out appId) == false)
            {
                MessageBox.Show(
                    Lang.T("app.invalidAppId"),
                    Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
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
                    client.Initialize(appId);
                }
                catch (API.ClientInitializeException e)
                {
                    if (e.Failure == API.ClientInitializeFailure.ConnectToGlobalUser)
                    {
                        MessageBox.Show(
                            Lang.T("app.noSteam") + "\n\n(" + e.Message + ")",
                            Lang.T("common.error"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    else if (string.IsNullOrEmpty(e.Message) == false)
                    {
                        MessageBox.Show(
                            Lang.T("app.noSteam") + "\n\n(" + e.Message + ")",
                            Lang.T("common.error"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    else
                    {
                        MessageBox.Show(
                            Lang.T("app.noSteam"),
                            Lang.T("common.error"),
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }

                    Environment.ExitCode = 3;
                    return;
                }
                catch (DllNotFoundException)
                {
                    MessageBox.Show(
                        Lang.T("app.unexpected"),
                        Lang.T("common.error"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    Environment.ExitCode = 3;
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Manager(appId, client, autoUnlock, reportPath));
            }
        }
    }
}
