using System;
using System.Drawing;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>
    /// 窗体位置 / 尺寸持久化：序列化为 "x,y,w,h"；恢复时校验仍落在某块可见屏幕内，
    /// 避免上次多屏拖到副屏、本次副屏拔掉后窗口跑出屏幕外。
    /// </summary>
    public static class WindowBounds
    {
        /// <summary>把窗体当前边界序列化为 "x,y,w,h"；最大化 / 最小化时返回空（不存）。</summary>
        public static string Serialize(Form form)
        {
            if (form.WindowState != FormWindowState.Normal)
            {
                return string.Empty;
            }

            var r = form.Bounds;
            return FormattableString.Invariant($"{r.X},{r.Y},{r.Width},{r.Height}");
        }

        /// <summary>按保存的边界恢复位置与尺寸；数据非法或已离屏时返回 false（保持默认居中）。</summary>
        public static bool TryRestore(Form form, string saved)
        {
            if (TryParse(saved, out Rectangle bounds) == false)
            {
                return false;
            }

            if (bounds.Width < form.MinimumSize.Width || bounds.Height < form.MinimumSize.Height)
            {
                return false;
            }

            if (IsOnScreen(bounds) == false)
            {
                return false;
            }

            form.StartPosition = FormStartPosition.Manual;
            form.Bounds = bounds;
            return true;
        }

        /// <summary>解析 "x,y,w,h"；非法输入返回 false。</summary>
        internal static bool TryParse(string saved, out Rectangle bounds)
        {
            bounds = Rectangle.Empty;
            if (string.IsNullOrWhiteSpace(saved) == true)
            {
                return false;
            }

            string[] parts = saved.Split(',');
            if (parts.Length != 4)
            {
                return false;
            }

            if (int.TryParse(parts[0], out int x) == false ||
                int.TryParse(parts[1], out int y) == false ||
                int.TryParse(parts[2], out int width) == false ||
                int.TryParse(parts[3], out int height) == false)
            {
                return false;
            }

            bounds = new Rectangle(x, y, width, height);
            return true;
        }

        private static bool IsOnScreen(Rectangle bounds)
        {
            foreach (Screen screen in Screen.AllScreens)
            {
                if (screen.Bounds.IntersectsWith(bounds) == true)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
