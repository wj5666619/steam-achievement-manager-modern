/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 挂时长「常驻化」要能开机就待在托盘里，所以需要一条 HKCU 的 Run 项：
 *   HKCU\Software\Microsoft\Windows\CurrentVersion\Run  SAMModernIdle = "<exe>" idle --tray
 *
 * 只动自己这一条值，不碰别人的；卸载/取消勾选就删掉它。
 * 写注册表失败（组策略、只读配置）不算致命，调用方按返回值提示即可。
 */

using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SAM.UI
{
    public static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private const string ValueName = "SAMModernIdle";

        /// <summary>自启时执行的命令行：单文件 exe 自己带着路径，直接引号包起来。</summary>
        public static string CommandLine
        {
            get
            {
                string exe = Application.ExecutablePath;
                return "\"" + exe + "\" idle --tray";
            }
        }

        /// <summary>当前是否已经挂了自启项（且指向本 exe）。</summary>
        public static bool IsEnabled
        {
            get
            {
                try
                {
                    using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false);
                    if (key == null)
                    {
                        return false;
                    }

                    string value = key.GetValue(ValueName) as string;
                    if (string.IsNullOrEmpty(value) == true)
                    {
                        return false;
                    }

                    return string.Equals(value.Trim(), CommandLine, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>开/关自启；返回是否写成功。</summary>
        public static bool Set(bool enabled)
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey, true);
                if (key == null)
                {
                    return false;
                }

                if (enabled == true)
                {
                    key.SetValue(ValueName, CommandLine, RegistryValueKind.String);
                }
                else if (key.GetValue(ValueName) != null)
                {
                    key.DeleteValue(ValueName, false);
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
