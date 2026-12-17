/* 仅用于验证界面：启动目标 exe，等窗口出现后用 PrintWindow 抓真实窗口（含标题栏/图标），存成 PNG。
 * 用法: dotnet run --project tools\WindowShot -- <exe路径> <输出.png> [等待毫秒]
 */

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace WindowShot
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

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
                Console.Error.WriteLine("usage: WindowShot <exe> <output.png> [waitMs]");
                return 1;
            }

            string exe = Path.GetFullPath(args[0]);
            string output = Path.GetFullPath(args[1]);
            int wait = args.Length > 2 ? int.Parse(args[2]) : 6000;

            var process = Process.Start(new ProcessStartInfo(exe)
            {
                WorkingDirectory = Path.GetDirectoryName(exe),
                UseShellExecute = false,
            });

            try
            {
                IntPtr hwnd = IntPtr.Zero;
                var deadline = DateTime.UtcNow.AddMilliseconds(wait);
                while (DateTime.UtcNow < deadline)
                {
                    Thread.Sleep(300);
                    process.Refresh();

                    if (process.HasExited == true)
                    {
                        Console.Error.WriteLine("process exited before window appeared, code=" + process.ExitCode);
                        return 3;
                    }

                    if (process.MainWindowHandle != IntPtr.Zero)
                    {
                        hwnd = process.MainWindowHandle;
                        if (DateTime.UtcNow.AddSeconds(2) < deadline)
                        {
                            Thread.Sleep(1500);
                        }

                        break;
                    }
                }

                if (hwnd == IntPtr.Zero)
                {
                    Console.Error.WriteLine("no window handle within " + wait + "ms");
                    return 4;
                }

                SetForegroundWindow(hwnd);
                Thread.Sleep(600);

                if (GetWindowRect(hwnd, out Rect rect) == false)
                {
                    Console.Error.WriteLine("GetWindowRect failed");
                    return 5;
                }

                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;

                using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
                {
                    using (var graphics = Graphics.FromImage(bitmap))
                    {
                        IntPtr hdc = graphics.GetHdc();
                        bool ok = PrintWindow(hwnd, hdc, 2);
                        graphics.ReleaseHdc(hdc);

                        if (ok == false)
                        {
                            Console.Error.WriteLine("PrintWindow failed");
                            return 6;
                        }
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    bitmap.Save(output, ImageFormat.Png);
                    Console.WriteLine($"captured {width}x{height} title=\"{process.MainWindowTitle}\" -> {output}");
                }
            }
            finally
            {
                if (process.HasExited == false)
                {
                    process.Kill();
                }
            }

            return 0;
        }
    }
}
