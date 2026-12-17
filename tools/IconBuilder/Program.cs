/* 图标工具：把一张方形 PNG 打包成多尺寸 32 位 ICO。
 * 用法: dotnet run --project tools/IconBuilder -- <source.png> <dest.ico>
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace IconBuilder
{
    internal static class Program
    {
        private static readonly int[] Sizes = { 16, 24, 32, 48, 64, 128, 256 };

        private static float Inset;
        private static float RadiusPercent = 22.5f;

        private static int Main(string[] args)
        {
            if (args.Length >= 3 && args[0] == "--extract")
            {
                return Extract(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
            }

            if (args.Length >= 3 && args[0] == "--verify")
            {
                return Verify(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
            }

            if (args.Length < 2)
            {
                Console.Error.WriteLine("usage: IconBuilder <source.png> <dest.ico> [insetPercent]");
                return 1;
            }

            if (args.Length > 2 && float.TryParse(args[2], out float insetPercent) == true)
            {
                Inset = insetPercent / 100f;
            }

            if (args.Length > 4 && float.TryParse(args[4], out float radiusPercent) == true)
            {
                RadiusPercent = radiusPercent;
            }

            var source = Path.GetFullPath(args[0]);
            var destination = Path.GetFullPath(args[1]);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));

            using (var bitmap = new Bitmap(source))
            {
                var frames = new List<byte[]>();
                foreach (var size in Sizes)
                {
                    using (var frame = Render(bitmap, size))
                    {
                        // 128/256 用 PNG 压缩帧（Vista 以后系统都支持），ico 体积从 ~370KB 降到几十 KB
                        frames.Add(size >= 128 ? ToPng(frame) : ToDib(frame));

                        if (args.Length > 3)
                        {
                            Directory.CreateDirectory(args[3]);
                            frame.Save(Path.Combine(args[3], $"frame-{size}.png"), ImageFormat.Png);
                        }
                    }
                }

                using (var stream = new FileStream(destination, FileMode.Create))
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write((ushort)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)frames.Count);

                    int offset = 6 + (16 * frames.Count);
                    for (int i = 0; i < frames.Count; i++)
                    {
                        int size = Sizes[i];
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

                    foreach (var frame in frames)
                    {
                        writer.Write(frame);
                    }
                }
            }

            Console.WriteLine($"icon written: {destination}");
            return 0;
        }

        /// <summary>从 exe 里取出关联图标，用于验证发布产物真的换了图标。</summary>
        private static int Extract(string exePath, string destPng)
        {
            Icon icon = Icon.ExtractAssociatedIcon(exePath);
            if (icon == null)
            {
                Console.Error.WriteLine("no icon in " + exePath);
                return 2;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destPng));
            using (icon)
            using (Bitmap bitmap = icon.ToBitmap())
            {
                bitmap.Save(destPng, ImageFormat.Png);
                Console.WriteLine($"extracted {bitmap.Width}x{bitmap.Height} from {Path.GetFileName(exePath)}");
            }

            return 0;
        }

        private static Bitmap Render(Bitmap source, int size)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;

                using (var path = Rounded(new RectangleF(0, 0, size, size), size * (RadiusPercent / 100f)))
                {
                    graphics.SetClip(path);

                    // inset：源图四周留白（含投影）裁掉的比例，让底板铺满整格
                    // 小尺寸额外裁一点，主体更饱满，16px 下不至于糊成一团
                    float effectiveInset = Inset + (size <= 24 ? 0.09f : 0f);
                    int inset = (int)Math.Round(size * effectiveInset);
                    graphics.DrawImage(
                        source,
                        new Rectangle(inset, inset, size - (inset * 2), size - (inset * 2)),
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
            float diameter = radius * 2f;
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>校验 ico 能被正常解析，并把最大尺寸帧导出成 PNG 供肉眼检查。</summary>
        private static int Verify(string icoPath, string destPng)
        {
            using (var icon = new Icon(icoPath, 256, 256))
            using (Bitmap bitmap = icon.ToBitmap())
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destPng));
                bitmap.Save(destPng, ImageFormat.Png);
                Console.WriteLine($"verified {Path.GetFileName(icoPath)}: largest frame {bitmap.Width}x{bitmap.Height}");
            }

            return 0;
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

            var data = bitmap.LockBits(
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
    }
}
