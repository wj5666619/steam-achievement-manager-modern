/* IconBuilder —— 方形 PNG → 多尺寸 ICO，以及 ICO / exe 图标的校验与导出。
 *
 * 用法：
 *   IconBuilder build   <source.png> <dest.ico> [--inset 6] [--radius 26] [--frames <dir>] [--sizes 16,24,32,48,64,128,256]
 *   IconBuilder verify  <icon.ico> [--png <out.png>] [--size 256]
 *   IconBuilder extract <exe> <out.png>
 *   IconBuilder --help
 *
 * 兼容旧写法：IconBuilder <source.png> <dest.ico> [insetPercent] [frameDir] [radiusPercent]
 *
 * 退出码：0 成功 / 1 参数错误 / 2 输入文件缺失 / 3 产物自检失败 / 4 运行异常
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace IconBuilder
{
    internal static class Program
    {
        private static readonly int[] DefaultSizes = { 16, 24, 32, 48, 64, 128, 256 };

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 0 || args[0] == "--help" || args[0] == "-h" || args[0] == "help")
                {
                    PrintUsage();
                    return args.Length == 0 ? 1 : 0;
                }

                switch (args[0])
                {
                    case "build":
                        return Build(Shift(args), true); // true = 新写法（命名参数）
                    case "verify":
                        return Verify(Shift(args));
                    case "extract":
                        return Extract(Shift(args));
                    default:
                        // 旧写法：位置参数
                        return Build(args, false);
                }
            }
            catch (FileNotFoundException error)
            {
                Console.Error.WriteLine("文件不存在: " + error.FileName);
                return 2;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("运行失败: " + error.Message);
                return 4;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("IconBuilder —— 图标构建与校验");
            Console.WriteLine();
            Console.WriteLine("  build   <source.png> <dest.ico> [--inset 6] [--radius 26] [--frames <dir>] [--sizes 16,24,32,48,64,128,256]");
            Console.WriteLine("          把方形 PNG 打成多尺寸 ICO；--inset 为四周裁掉的比例(%)，--radius 为圆角半径(%)");
            Console.WriteLine("  verify  <icon.ico> [--png <out.png>] [--size 256]");
            Console.WriteLine("          解析 ICO 并导出其中一帧为 PNG，用来确认文件没写坏");
            Console.WriteLine("  extract <exe> <out.png>");
            Console.WriteLine("          从 exe 里取出关联图标，确认发布产物真的带了图标");
            Console.WriteLine();
            Console.WriteLine("旧写法仍可用：IconBuilder <source.png> <dest.ico> [inset] [frameDir] [radius]");
        }

        private static string[] Shift(string[] args)
        {
            var rest = new string[Math.Max(0, args.Length - 1)];
            Array.Copy(args, 1, rest, 0, rest.Length);
            return rest;
        }

        // ---------------------------------------------------------------- build

        private static int Build(string[] args, bool named)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("用法: IconBuilder build <source.png> <dest.ico> [--inset 6] [--radius 26] [--frames <dir>]");
                return 1;
            }

            string source = Path.GetFullPath(args[0]);
            string destination = Path.GetFullPath(args[1]);

            float insetPercent = 0f;
            float radiusPercent = 22.5f;
            string frameDirectory = null;
            int[] sizes = DefaultSizes;

            if (named == true)
            {
                for (int i = 2; i < args.Length; i++)
                {
                    string key = args[i];
                    string value = i + 1 < args.Length ? args[i + 1] : null;

                    switch (key)
                    {
                        case "--inset":
                            if (TryParseFloat(value, out float inset) == false)
                            {
                                Console.Error.WriteLine("--inset 需要一个数字（百分数，例如 6）");
                                return 1;
                            }

                            insetPercent = inset;
                            i++;
                            break;

                        case "--radius":
                            if (TryParseFloat(value, out float radius) == false)
                            {
                                Console.Error.WriteLine("--radius 需要一个数字（百分数，例如 26）");
                                return 1;
                            }

                            radiusPercent = radius;
                            i++;
                            break;

                        case "--frames":
                            frameDirectory = value;
                            i++;
                            break;

                        case "--sizes":
                            if (TryParseSizes(value, out sizes) == false)
                            {
                                Console.Error.WriteLine("--sizes 需要逗号分隔的整数，例如 16,24,32,48,64,128,256");
                                return 1;
                            }

                            i++;
                            break;

                        default:
                            Console.Error.WriteLine("未知参数: " + key);
                            return 1;
                    }
                }
            }
            else
            {
                // 旧写法：insetPercent frameDir radiusPercent
                if (args.Length > 2) { TryParseFloat(args[2], out insetPercent); }
                if (args.Length > 3 && string.IsNullOrEmpty(args[3]) == false) { frameDirectory = args[3]; }
                if (args.Length > 4) { TryParseFloat(args[4], out radiusPercent); }
            }

            if (File.Exists(source) == false)
            {
                throw new FileNotFoundException(null, source);
            }

            if (frameDirectory != null)
            {
                frameDirectory = Path.GetFullPath(frameDirectory);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination));

            using (var original = new Bitmap(source))
            {
                if (original.Width != original.Height)
                {
                    Console.WriteLine($"提示: 源图不是正方形（{original.Width}×{original.Height}），将按中心正方形裁切");
                }

                var frames = new List<byte[]>();
                var kinds = new List<string>();

                foreach (int size in sizes)
                {
                    using (var frame = Render(original, size, insetPercent / 100f, radiusPercent))
                    {
                        // 128 / 256 用 PNG 压缩帧（Vista 以后系统都支持），ico 体积从 ~370KB 降到几十 KB
                        bool png = size >= 128;
                        frames.Add(png == true ? ToPng(frame) : ToDib(frame));
                        kinds.Add(png == true ? "PNG" : "DIB");

                        if (frameDirectory != null)
                        {
                            Directory.CreateDirectory(frameDirectory);
                            frame.Save(Path.Combine(frameDirectory, $"frame-{size}.png"), ImageFormat.Png);
                        }
                    }
                }

                WriteIcon(destination, sizes, frames);

                long total = 0;
                for (int i = 0; i < frames.Count; i++)
                {
                    total += frames[i].Length;
                    Console.WriteLine($"  frame {sizes[i],3}px  {kinds[i]}  {frames[i].Length,8:N0} bytes");
                }

                long length = new FileInfo(destination).Length;
                Console.WriteLine($"图标已写入: {destination}  ({length:N0} bytes, {frames.Count} 帧)");

                if (Math.Abs(total + (16 * frames.Count) + 6 - length) > 2)
                {
                    Console.Error.WriteLine("自检失败: ICO 头部与帧长度对不上");
                    return 3;
                }

                using (var check = new Icon(destination))
                {
                    if (check.Width <= 0)
                    {
                        Console.Error.WriteLine("自检失败: 生成的 ICO 无法解析");
                        return 3;
                    }

                    Console.WriteLine($"自检通过: 可解析，默认帧 {check.Width}×{check.Height}");
                }
            }

            return 0;
        }

        private static bool TryParseFloat(string value, out float result)
        {
            result = 0f;
            if (value == null)
            {
                return false;
            }

            return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                || float.TryParse(value, out result);
        }

        private static bool TryParseSizes(string value, out int[] sizes)
        {
            sizes = null;
            if (string.IsNullOrEmpty(value) == true)
            {
                return false;
            }

            var list = new List<int>();
            foreach (string part in value.Split(','))
            {
                if (int.TryParse(part.Trim(), out int size) == false)
                {
                    return false;
                }

                if (size < 8 || size > 256)
                {
                    return false;
                }

                list.Add(size);
            }

            if (list.Count == 0)
            {
                return false;
            }

            list.Sort();
            sizes = list.ToArray();
            return true;
        }

        private static void WriteIcon(string destination, int[] sizes, List<byte[]> frames)
        {
            using (var stream = new FileStream(destination, FileMode.Create))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)frames.Count);

                int offset = 6 + (16 * frames.Count);
                for (int i = 0; i < frames.Count; i++)
                {
                    int size = sizes[i];
                    writer.Write((byte)(size >= 256 ? 0 : size));
                    writer.Write((byte)(size >= 256 ? 0 : size));
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write(frames[i].Length);
                    writer.Write(offset);
                    offset += frames[i].Length;
                }

                foreach (byte[] frame in frames)
                {
                    writer.Write(frame);
                }
            }
        }

        private static Bitmap Render(Bitmap source, int size, float inset, float radiusPercent)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;

                using (GraphicsPath path = Rounded(new RectangleF(0, 0, size, size), size * (radiusPercent / 100f)))
                {
                    graphics.SetClip(path);

                    // inset：源图四周留白（含投影）裁掉的比例，让底板铺满整格
                    // 小尺寸额外裁一点，主体更饱满，16px 下不至于糊成一团
                    float effectiveInset = inset + (size <= 24 ? 0.09f : 0f);
                    int crop = (int)Math.Round(size * effectiveInset);

                    graphics.DrawImage(
                        source,
                        new Rectangle(crop, crop, size - (crop * 2), size - (crop * 2)),
                        0,
                        0,
                        source.Width,
                        source.Height,
                        GraphicsUnit.Pixel);

                    graphics.ResetClip();
                }
            }

            return bitmap;
        }

        private static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float diameter = Math.Max(0.1f, radius * 2f);
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static byte[] ToPng(Bitmap bitmap)
        {
            using (var stream = new MemoryStream())
            {
                bitmap.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }

        private static byte[] ToDib(Bitmap bitmap)
        {
            int width = bitmap.Width;
            int height = bitmap.Height;

            BitmapData data = bitmap.LockBits(
                new Rectangle(0, 0, width, height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);

            int stride = data.Stride;
            var pixels = new byte[stride * height];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            bitmap.UnlockBits(data);

            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(40);           // biSize
                writer.Write(width);        // biWidth
                writer.Write(height * 2);   // biHeight (XOR + AND)
                writer.Write((ushort)1);    // biPlanes
                writer.Write((ushort)32);   // biBitCount
                writer.Write(0);            // biCompression
                writer.Write(0);            // biSizeImage
                writer.Write(0);            // biXPelsPerMeter
                writer.Write(0);            // biYPelsPerMeter
                writer.Write(0);            // biClrUsed
                writer.Write(0);            // biClrImportant

                for (int y = height - 1; y >= 0; y--)
                {
                    writer.Write(pixels, y * stride, width * 4);
                }

                int maskStride = ((width + 31) / 32) * 4;
                var mask = new byte[maskStride];
                for (int y = 0; y < height; y++)
                {
                    writer.Write(mask, 0, maskStride);
                }

                writer.Flush();
                return stream.ToArray();
            }
        }

        // --------------------------------------------------------------- verify

        private static int Verify(string[] args)
        {
            if (args.Length < 1)
            {
                Console.Error.WriteLine("用法: IconBuilder verify <icon.ico> [--png <out.png>] [--size 256]");
                return 1;
            }

            string iconPath = Path.GetFullPath(args[0]);
            string pngPath = null;
            int size = 256;

            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--png" && i + 1 < args.Length) { pngPath = Path.GetFullPath(args[++i]); }
                else if (args[i] == "--size" && i + 1 < args.Length) { int.TryParse(args[++i], out size); }
                else
                {
                    Console.Error.WriteLine("未知参数: " + args[i]);
                    return 1;
                }
            }

            if (File.Exists(iconPath) == false)
            {
                throw new FileNotFoundException(null, iconPath);
            }

            using (var icon = TryLoadIcon(iconPath, size))
            {
                Console.WriteLine($"{Path.GetFileName(iconPath)}: 可解析，按 {size}px 请求得到 {icon.Width}×{icon.Height}");

                if (pngPath != null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(pngPath));
                    using (Bitmap bitmap = icon.ToBitmap())
                    {
                        bitmap.Save(pngPath, ImageFormat.Png);
                        Console.WriteLine("已导出: " + pngPath);
                    }
                }
            }

            return 0;
        }

        // -------------------------------------------------------------- extract

        /// <summary>读不出 ico 时给出可读错误，而不是抛一堆堆栈。</summary>
        private static Icon TryLoadIcon(string path, int size)
        {
            try
            {
                return new Icon(path, size, size);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"{Path.GetFileName(path)} 不是有效的 ICO: {error.Message}");
                Environment.Exit(3);
                return null;
            }
        }

        private static int Extract(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("用法: IconBuilder extract <exe> <out.png>");
                return 1;
            }

            string exePath = Path.GetFullPath(args[0]);
            string pngPath = Path.GetFullPath(args[1]);

            if (File.Exists(exePath) == false)
            {
                throw new FileNotFoundException(null, exePath);
            }

            using (Icon icon = Icon.ExtractAssociatedIcon(exePath))
            {
                if (icon == null)
                {
                    Console.Error.WriteLine("这个 exe 没有关联图标: " + exePath);
                    return 3;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(pngPath));
                using (Bitmap bitmap = icon.ToBitmap())
                {
                    bitmap.Save(pngPath, ImageFormat.Png);
                    Console.WriteLine($"从 {Path.GetFileName(exePath)} 提取 {bitmap.Width}×{bitmap.Height} → {pngPath}");
                }
            }

            return 0;
        }
    }
}
