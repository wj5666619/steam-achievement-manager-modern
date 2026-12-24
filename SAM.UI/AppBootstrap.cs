using System;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>
    /// 四个角色（启动器 / 选择器 / 管理器 / 全库解锁）共用的 WinForms 启动初始化。
    /// 高 DPI 在这里显式声明，取代 app.manifest 里的 dpiAware 节点（.NET 10 会对后者报 WFO0003），
    /// 并且必须在创建任何窗口之前调用，否则 150% 缩放下界面会被系统位图拉伸。
    /// </summary>
    public static class AppBootstrap
    {
        /// <summary>设置高 DPI 模式 + 视觉样式，重复调用无副作用。</summary>
        public static void Init()
        {
            TrySetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Log.AttachGlobalHandlers();
            Log.Write("app", "启动 " + Theme.FullVersion + " · " + Environment.OSVersion.VersionString);
            // 界面稳定后回收一次工作集；命令行模式没有消息循环，不会触发
            Memory.ScheduleTrim();
        }

        private static void TrySetHighDpiMode(HighDpiMode mode)
        {
            try
            {
                if (Application.SetHighDpiMode(mode) == false)
                {
                    // 老系统（Windows 7 等）不支持 PerMonitorV2，退回系统 DPI 感知
                    Application.SetHighDpiMode(HighDpiMode.SystemAware);
                }
            }
            catch (Exception)
            {
                // 已在窗口创建后调用时 API 会抛异常；此处保持静默，界面仍可正常显示
            }
        }
    }
}
