using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>
    /// 启动后的工作集回收（8.21.1）。
    ///
    /// WinForms + 一批解码好的封面/图标，启动完成后任务管理器里的常驻会停在 100MB 上下，
    /// 其中相当一部分是「已经没人再访问、但系统还没收回」的页面。窗口画完、消息循环闲下来
    /// 之后再调一次 SetProcessWorkingSetSize(-1,-1)，把这些页换出去，常驻能落到 40MB 左右；
    /// 私有提交量（真正的分配）不变，后续访问由系统按需换回，不影响功能。
    ///
    /// 只在有窗口的进程里生效：命令行模式（batch/idle 的 headless）没有消息循环，
    /// Idle 事件不会触发，这个回收也就不会执行。
    /// </summary>
    internal static class Memory
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr minimumWorkingSetSize, IntPtr maximumWorkingSetSize);

        /// <summary>回收一次工作集；失败（权限、已退出）静默忽略。</summary>
        public static void TrimWorkingSet()
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                SetProcessWorkingSetSize(process.Handle, new IntPtr(-1), new IntPtr(-1));
            }
            catch (Exception)
            {
                // 这不是功能路径，失败就维持现状
            }
        }

        /// <summary>首个窗口画出来、消息循环首次空闲后再等 1.5 秒回收一次。</summary>
        public static void ScheduleTrim()
        {
            void OnIdle(object sender, EventArgs e)
            {
                Application.Idle -= OnIdle;

                var timer = new Timer { Interval = 1500 };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    timer.Dispose();
                    TrimWorkingSet();
                };
                timer.Start();
            }

            Application.Idle += OnIdle;
        }
    }
}
