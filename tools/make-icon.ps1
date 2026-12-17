# 把设计稿 PNG 打包成多尺寸 ICO（32 位 BMP 帧，兼容性最好）
# 用法: pwsh -File tools/make-icon.ps1 -Source Assets/source-icon.png -Destination Assets/sam.ico

param(
    [string]$Source = "Assets/source-icon.png",
    [string]$Destination = "Assets/sam.ico"
)

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class SamIconBuilder
{
    public static readonly int[] Sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };

    public static void Build(string sourcePath, string destinationPath)
    {
        using (var source = new Bitmap(sourcePath))
        {
            var frames = new List<byte[]>();
            foreach (var size in Sizes)
            {
                using (var frame = Render(source, size))
                {
                    frames.Add(ToDib(frame));
                }
            }

            using (var stream = new FileStream(destinationPath, FileMode.Create))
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

            using (var path = Rounded(new RectangleF(0, 0, size, size), size * 0.225f))
            {
                graphics.SetClip(path);
                graphics.DrawImage(source, new Rectangle(0, 0, size, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
                graphics.ResetClip();
            }
        }

        return bitmap;
    }

    private static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2f;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static byte[] ToDib(Bitmap bitmap)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;

        var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int stride = data.Stride;
        var pixels = new byte[stride * height];
        Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        bitmap.UnlockBits(data);

        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(40);
            writer.Write(width);
            writer.Write(height * 2);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);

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
'@

$resolvedSource = (Resolve-Path -LiteralPath $Source).Path
$resolvedDestination = [System.IO.Path]::GetFullPath((Join-Path (Get-Location) $Destination))
$directory = [System.IO.Path]::GetDirectoryName($resolvedDestination)
if (-not (Test-Path $directory)) { New-Item -ItemType Directory -Force -Path $directory | Out-Null }

[SamIconBuilder]::Build($resolvedSource, $resolvedDestination)
Write-Output "icon written: $resolvedDestination ($([Math]::Round((Get-Item $resolvedDestination).Length / 1KB, 1)) KB)"
