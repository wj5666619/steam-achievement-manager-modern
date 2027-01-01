/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 该工程只负责外观：配色、字体、自绘控件与窗口框架。
 * 原有业务逻辑（SAM.API / Manager.cs / GamePicker.cs 等）保持原样。
 */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>全局配色与字体。整体走 Steam 深色风格，蓝青色作为强调色。</summary>
    public static class Theme
    {
        public static readonly Color Window = Hex("#0B0D10");
        public static readonly Color Surface = Hex("#13161A");
        public static readonly Color SurfaceAlt = Hex("#191D22");
        public static readonly Color Field = Hex("#0E1114");
        public static readonly Color ListBackground = Hex("#101316");
        public static readonly Color RowEven = Hex("#14181C");
        public static readonly Color RowOdd = Hex("#0F1215");
        public static readonly Color RowHover = Hex("#1B2026");
        public static readonly Color RowSelected = Hex("#153149");
        public static readonly Color Border = Hex("#22282F");
        public static readonly Color BorderStrong = Hex("#323A43");

        public static readonly Color Text = Hex("#E7ECF0");
        public static readonly Color TextDim = Hex("#9BA8B2");
        public static readonly Color TextMuted = Hex("#65717C");
        public static readonly Color Accent = Hex("#58B6EF");
        public static readonly Color AccentDeep = Hex("#2E86C2");
        public static readonly Color AccentText = Hex("#06121B");
        public static readonly Color Success = Hex("#46C77A");
        public static readonly Color Warning = Hex("#E0A93E");
        public static readonly Color Danger = Hex("#E05B57");

        // —— 间距令牌（逻辑像素，按 DPI 在控件内用 Theme.Scale 换算）——
        public const int PadSm = 8;
        public const int PadMd = 12;
        public const int PadLg = 16;
        public const int Gap = 10;

        // —— 圆角令牌 ——
        public const int RadiusSm = 6;
        public const int RadiusMd = 8;
        public const int RadiusLg = 12;

        // —— 标准控件高度 ——
        public const int BarHeight = 34;
        public const int ButtonHeight = 36;

        public const string FontFamilyName = "Segoe UI";

        private static Font _fontBase;
        private static Font _fontStrong;
        private static Font _fontSmall;
        private static Font _fontSmallStrong;
        private static Font _fontTitle;

        public static Font FontBase => _fontBase ??= CreateFont(9f, FontStyle.Regular);
        public static Font FontStrong => _fontStrong ??= CreateFont(9f, FontStyle.Bold);
        public static Font FontSmall => _fontSmall ??= CreateFont(8.25f, FontStyle.Regular);
        public static Font FontSmallStrong => _fontSmallStrong ??= CreateFont(8.25f, FontStyle.Bold);
        public static Font FontTitle => _fontTitle ??= CreateFont(12f, FontStyle.Bold);

        private static Font CreateFont(float size, FontStyle style)
        {
            try
            {
                return new Font(FontFamilyName, size, style, GraphicsUnit.Point);
            }
            catch (ArgumentException)
            {
                return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
            }
        }

        public static Color Hex(string value) => ColorTranslator.FromHtml(value);

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)(a.A + ((b.A - a.A) * t)),
                (int)(a.R + ((b.R - a.R) * t)),
                (int)(a.G + ((b.G - a.G) * t)),
                (int)(a.B + ((b.B - a.B) * t)));
        }

        public static Color Lighten(Color color, float amount) => Mix(color, Color.White, amount);
        public static Color Darken(Color color, float amount) => Mix(color, Color.Black, amount);

        /// <summary>圆角矩形路径。</summary>
        public static GraphicsPath RoundedPath(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }

            int d = radius * 2;
            if (d > rect.Width)
            {
                d = rect.Width;
            }
            if (d > rect.Height)
            {
                d = rect.Height;
            }

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Rectangle rect, int radius, Color color)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }

            using (var path = RoundedPath(rect, radius))
            using (var brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRounded(Graphics g, Rectangle rect, int radius, Color color, float width = 1f)
        {
            if (rect.Width <= 1 || rect.Height <= 1)
            {
                return;
            }

            var box = new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
            using (var path = RoundedPath(box, radius))
            using (var pen = new Pen(color, width))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawPath(pen, path);
            }
        }

        /// <summary>应用图标（SAM.UI 内嵌）。缺失时返回 null。</summary>
        public static Icon AppIcon
        {
            get
            {
                if (_appIcon != null)
                {
                    return _appIcon;
                }

                try
                {
                    var assembly = typeof(Theme).Assembly;
                    using (Stream stream = assembly.GetManifestResourceStream("SAM.UI.sam.ico"))
                    {
                        if (stream != null)
                        {
                            _appIcon = new Icon(stream);
                        }
                    }
                }
                catch (Exception)
                {
                    _appIcon = null;
                }

                return _appIcon;
            }
        }

        private static Icon _appIcon;

        /// <summary>游戏选择器图标（SAM.UI 内嵌）。缺失时回退到主图标。</summary>
        public static Icon PickerIcon
        {
            get
            {
                if (_pickerIcon != null)
                {
                    return _pickerIcon;
                }

                if (_pickerResolved == true)
                {
                    return _appIcon;
                }

                _pickerResolved = true;

                try
                {
                    var assembly = typeof(Theme).Assembly;
                    using (Stream stream = assembly.GetManifestResourceStream("SAM.UI.picker.ico"))
                    {
                        if (stream != null)
                        {
                            _pickerIcon = new Icon(stream);
                        }
                    }
                }
                catch (Exception)
                {
                    _pickerIcon = null;
                }

                return _pickerIcon ?? AppIcon;
            }
        }

        private static Icon _pickerIcon;
        private static bool _pickerResolved;

        /// <summary>启动器图标（SAM.UI 内嵌）。缺失时回退到主图标。</summary>
        public static Icon LauncherIcon
        {
            get
            {
                if (_launcherIcon != null)
                {
                    return _launcherIcon;
                }

                if (_launcherResolved == true)
                {
                    return _appIcon;
                }

                _launcherResolved = true;

                try
                {
                    var assembly = typeof(Theme).Assembly;
                    using (Stream stream = assembly.GetManifestResourceStream("SAM.UI.launcher.ico"))
                    {
                        if (stream != null)
                        {
                            _launcherIcon = new Icon(stream);
                        }
                    }
                }
                catch (Exception)
                {
                    _launcherIcon = null;
                }

                return _launcherIcon ?? AppIcon;
            }
        }

        private static Icon _launcherIcon;
        private static bool _launcherResolved;

        /// <summary>主程序版本号（主.次），窗口标题用，跟着 exe 版本自动走。</summary>
        public static string TitleVersion
        {
            get
            {
                try
                {
                    string version = Application.ProductVersion;
                    string[] parts = version.Split('.');
                    return parts.Length >= 2 ? parts[0] + "." + parts[1] : version;
                }
                catch (Exception)
                {
                    return "8.0";
                }
            }
        }

        /// <summary>
        /// 完整版本号（主.次.修订），更新比对用。
        /// 标题里只露主.次，但比版本必须用完整号，否则 8.5.2 会把自己当成 8.5.0，永远「发现新版本」。
        /// </summary>
        public static string FullVersion
        {
            get
            {
                try
                {
                    string version = Application.ProductVersion;
                    string[] parts = version.Split('.');
                    return parts.Length >= 3 ? parts[0] + "." + parts[1] + "." + parts[2] : version;
                }
                catch (Exception)
                {
                    return "8.0.0";
                }
            }
        }

        /// <summary>给窗口套上系统级深色标题栏（Win10 2004+ / Win11 生效，其余系统静默忽略）。</summary>
        public static void EnableDarkFrame(Form form)
        {
            if (form == null)
            {
                return;
            }

            if (form.IsHandleCreated == true)
            {
                ApplyFrame(form);
            }
            else
            {
                form.HandleCreated += (sender, e) => ApplyFrame(form);
            }
        }

        private static void ApplyFrame(Form form)
        {
            try
            {
                int enabled = 1;
                if (Native.DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)) != 0)
                {
                    Native.DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
                }

                // DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2
                int round = 2;
                Native.DwmSetWindowAttribute(form.Handle, 33, ref round, sizeof(int));
            }
            catch (Exception)
            {
                // 老系统没有这些属性，忽略即可。
            }
        }

        /// <summary>把滚动条换成深色（Win10 1809+ / Win11）。</summary>
        public static void UseDarkScrollBars(Control control)
        {
            if (control == null)
            {
                return;
            }

            if (control.IsHandleCreated == true)
            {
                ApplyScrollBars(control);
            }
            else
            {
                control.HandleCreated += (sender, e) => ApplyScrollBars(control);
            }
        }

        private static void ApplyScrollBars(Control control)
        {
            try
            {
                Native.SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>按控件当前 DPI 换算逻辑像素。</summary>
        public static int Scale(Control control, int pixels)
        {
            if (control == null)
            {
                return pixels;
            }

            return (int)Math.Round(pixels * (control.DeviceDpi / 96f));
        }

        private static class Native
        {
            [DllImport("dwmapi.dll", PreserveSig = true)]
            public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

            [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
            public static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);
        }
    }
}
