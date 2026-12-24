/* Steam Achievement Manager — 全局热键（8.21.0 新增）
 *
 * 三个动作在启动器里注册成系统级热键，Steam 全屏里也能按：
 *   Ctrl+Alt+B  打开全库批量
 *   Ctrl+Alt+I  打开挂时长
 *   Ctrl+Alt+U  打开「撤销本次」
 *
 * 被别的程序占了就跳过那一个（不影响其它两个），并在日志里写一句。
 */

using System;
using System.Runtime.InteropServices;

namespace SAM.UI
{
    public static class Hotkeys
    {
        public const int BatchId = 0x5A01;
        public const int IdleId = 0x5A02;
        public const int UndoId = 0x5A03;

        private const int WmHotkey = 0x0312;
        private const uint ModAlt = 0x0001;
        private const uint ModControl = 0x0002;
        private const uint ModNoRepeat = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr window, int id);

        /// <summary>按当前设置注册；返回成功注册的个数。</summary>
        public static int Register(IntPtr handle)
        {
            if (handle == IntPtr.Zero || AppSettings.Hotkeys == false)
            {
                return 0;
            }

            int ok = 0;
            ok += RegisterHotKey(handle, BatchId, ModControl | ModAlt | ModNoRepeat, (uint)'B') == true ? 1 : 0;
            ok += RegisterHotKey(handle, IdleId, ModControl | ModAlt | ModNoRepeat, (uint)'I') == true ? 1 : 0;
            ok += RegisterHotKey(handle, UndoId, ModControl | ModAlt | ModNoRepeat, (uint)'U') == true ? 1 : 0;

            if (ok < 3)
            {
                Log.Write("hotkeys", "只注册成功 " + ok + "/3（可能被其它程序占用）");
            }

            return ok;
        }

        public static void Unregister(IntPtr handle)
        {
            if (handle == IntPtr.Zero)
            {
                return;
            }

            try
            {
                UnregisterHotKey(handle, BatchId);
                UnregisterHotKey(handle, IdleId);
                UnregisterHotKey(handle, UndoId);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>窗口消息里是不是热键；是就返回 id，否则 0。调用方自己决定要不要处理。</summary>
        public static int Parse(ref System.Windows.Forms.Message message)
        {
            return message.Msg == WmHotkey ? message.WParam.ToInt32() : 0;
        }

        /// <summary>给设置页显示的一行说明。</summary>
        public static string Describe()
        {
            return "Ctrl+Alt+B / Ctrl+Alt+I / Ctrl+Alt+U";
        }
    }
}
