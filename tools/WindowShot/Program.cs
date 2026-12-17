/* WindowShot —— 启动某个 exe，把它真实的窗口（含标题栏、窗口图标）抓成 PNG，用来验收界面改动。
 *
 * 用法：
 *   WindowShot <exe> <out.png> [--wait 9000] [--settle 1200] [--args "440"] [--title <片段>] [--keep]
 *
 *   --wait     等窗口出现的最长时间（毫秒，默认 9000）
 *   --settle   窗口出现后再等多久让它画完（毫秒，默认 1200）
 *   --args     传给目标 exe 的命令行参数
 *   --title    只认标题里包含该片段的窗口
 *   --keep     截完不关闭目标进程（默认会先 CloseMainWindow，再兜底 Kill）
 *
 * 退出码：0 成功 / 1 参数错误 / 2 文件缺失 / 3 目标进程提前退出 / 4 没等到窗口 / 5 截图失败 / 6 运行异常
 */

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace WindowShot
{
    internal static class Program
    {
        private const uint PwRenderFullContent = 0x00000002;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int x, int y, int width, int height, IntPtr hdcSrc, int srcX, int srcY, uint rop);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("用法: WindowShot <exe> <out.png> [--wait 9000] [--settle 1200] [--args \"440\"] [--title <片段>] [--keep]");
                return 1;
            }

            if (args[0] == "--help" || args[0] == "-h")
            {
                Console.WriteLine("用法: WindowShot <exe> <out.png> [--wait 9000] [--settle 1200] [--args \"440\"] [--title <片段>] [--keep]");
                return 0;
            }

            try
            {
                return Run(args);
            }
            catch (FileNotFoundException error)
            {
                Console.Error.WriteLine("文件不存在: " + error.FileName);
                return 2;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("运行失败: " + error.Message);
                return 6;
            }
        }

        private static int Run(string[] args)
        {
            string exePath = Path.GetFullPath(args[0]);
            string outputPath = Path.GetFullPath(args[1]);

            int wait = 9000;
            int settle = 1200;
            string exeArgs = null;
            string titleFilter = null;
            bool keep = false;

            for (int i = 2; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--wait":
                        if (i + 1 >= args.Length || int.TryParse(args[i + 1], out wait) == false) { return 1; }
                        i++;
                        break;
                    case "--settle":
                        if (i + 1 >= args.Length || int.TryParse(args[i + 1], out settle) == false) { return 1; }
                        i++;
                        break;
                    case "--args":
                        exeArgs = args[++i];
                        break;
                    case "--title":
                        titleFilter = args[++i];
                        break;
                    case "--keep":
                        keep = true;
                        break;
                    default:
                        Console.Error.WriteLine("未知参数: " + args[i]);
                        return 1;
                }
            }

            if (File.Exists(exePath) == false)
            {
                throw new FileNotFoundException(null, exePath);
            }

            var startInfo = new ProcessStartInfo(exePath)
            {
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = false,
            };

            if (string.IsNullOrEmpty(exeArgs) == false)
            {
                startInfo.Arguments = exeArgs;
            }

            Process process = Process.Start(startInfo);

            try
            {
                IntPtr hwnd = WaitForWindow(process, wait, titleFilter);
                if (hwnd == IntPtr.Zero)
                {
                    if (process.HasExited == true)
                    {
                        Console.Error.WriteLine("目标进程提前退出，退出码 " + process.ExitCode);
                        return 3;
                    }

                    Console.Error.WriteLine("在 " + wait + "ms 内没等到窗口");
                    return 4;
                }

                SetForegroundWindow(hwnd);
                Thread.Sleep(settle);

                if (GetWindowRect(hwnd, out Rect rect) == false)
                {
                    Console.Error.WriteLine("GetWindowRect 失败");
                    return 5;
                }

                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;

                if (width <= 0 || height <= 0)
                {
                    Console.Error.WriteLine($"窗口尺寸异常: {width}×{height}");
                    return 5;
                }

                using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
                {
                    string method = CaptureToBitmap(hwnd, bitmap);
                    if (method == null)
                    {
                        Console.Error.WriteLine("PrintWindow 与 BitBlt 都截不到内容");
                        return 5;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                    bitmap.Save(outputPath, ImageFormat.Png);

                    Console.WriteLine($"captured {width}x{height} via {method} title=\"{ReadTitle(hwnd)}\"");
                    Console.WriteLine("  → " + outputPath);
                }

                return 0;
            }
            finally
            {
                if (keep == false && process.HasExited == false)
                {
                    try
                    {
                        if (process.CloseMainWindow() == true)
                        {
                            process.WaitForExit(3000);
                        }

                        if (process.HasExited == false)
                        {
                            process.Kill();
                        }
                    }
                    catch (Exception)
                    {
                        // 关不掉就算了，不影响截图结果
                    }
                }
            }
        }

        private static IntPtr WaitForWindow(Process process, int waitMilliseconds, string titleFilter)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(waitMilliseconds);

            while (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(250);
                process.Refresh();

                if (process.HasExited == true)
                {
                    return IntPtr.Zero;
                }

                IntPtr handle = process.MainWindowHandle;
                if (handle == IntPtr.Zero)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(titleFilter) == true || ReadTitle(handle).Contains(titleFilter) == true)
                {
                    // 主窗口刚出现时常常还是空白，给一点时间再截
                    Thread.Sleep(600);
                    return handle;
                }
            }

            return IntPtr.Zero;
        }

        private static string ReadTitle(IntPtr hwnd)
        {
            var buffer = new StringBuilder(512);
            GetWindowText(hwnd, buffer, buffer.Capacity);
            return buffer.ToString();
        }

        /// <summary>先试 PrintWindow（带 DWM 内容），失败或截出纯色再退回 BitBlt。</summary>
        private static string CaptureToBitmap(IntPtr hwnd, Bitmap bitmap)
        {
            if (TryPrintWindow(hwnd, bitmap) == true && LooksLikeContent(bitmap) == true)
            {
                return "PrintWindow";
            }

            if (TryBitBlt(hwnd, bitmap) == true && LooksLikeContent(bitmap) == true)
            {
                return "BitBlt";
            }

            return null;
        }

        private static bool TryPrintWindow(IntPtr hwnd, Bitmap bitmap)
        {
            try
            {
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    IntPtr hdc = graphics.GetHdc();
                    bool ok = PrintWindow(hwnd, hdc, PwRenderFullContent);

                    if (ok == false)
                    {
                        ok = PrintWindow(hwnd, hdc, 0);
                    }

                    graphics.ReleaseHdc(hdc);
                    return ok;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool TryBitBlt(IntPtr hwnd, Bitmap bitmap)
        {
            IntPtr sourceDc = GetWindowDC(hwnd);
            if (sourceDc == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    IntPtr targetDc = graphics.GetHdc();
                    const uint srccopy = 0x00CC0020;
                    bool ok = BitBlt(targetDc, 0, 0, bitmap.Width, bitmap.Height, sourceDc, 0, 0, srccopy);
                    graphics.ReleaseHdc(targetDc);
                    return ok;
                }
            }
            finally
            {
                ReleaseDC(hwnd, sourceDc);
            }
        }

        /// <summary>粗判截图是否有内容：抽样若干点，颜色种类太少就当成没画出来。</summary>
        private static bool LooksLikeContent(Bitmap bitmap)
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            int stepX = Math.Max(1, bitmap.Width / 24);
            int stepY = Math.Max(1, bitmap.Height / 24);

            for (int y = 0; y < bitmap.Height; y += stepY)
            {
                for (int x = 0; x < bitmap.Width; x += stepX)
                {
                    Color pixel = bitmap.GetPixel(x, y);
                    seen.Add((pixel.R << 16) | (pixel.G << 8) | pixel.B);

                    if (seen.Count > 4)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
