/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>
    /// 自绘矢量图标集：所有图标都在同一套 24×24 网格上手工绘制，
    /// 统一 2.15 单位描边、圆头圆角，任意尺寸/颜色都能重绘，不依赖系统图标字体。
    /// </summary>
    public static class Glyphs
    {
        public const int Refresh = 0xE72C;
        public const int Reset = 0xE7A7;
        public const int Save = 0xE74E;
        public const int Lock = 0xE72E;
        public const int Unlock = 0xE785;
        public const int Invert = 0xE8AB;
        public const int Search = 0xE721;
        public const int Filter = 0xE71C;
        public const int Download = 0xE896;
        public const int Add = 0xE710;
        public const int Check = 0xE73E;
        public const int Flash = 0xE945;
        public const int Globe = 0xE774;
        public const int Play = 0xE768;
        public const int Skip = 0xE893;
        public const int Layers = 0xE8FD;
        public const int Clock = 0xE823;

        private const float Grid = 24f;
        private const float Stroke = 2.15f;

        /// <summary>按图标编号绘制指定颜色与尺寸的位图。</summary>
        public static Image Create(int codePoint, int size, Color color, Image fallback = null)
        {
            if (size <= 0)
            {
                return null;
            }

            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.ScaleTransform(size / Grid, size / Grid);

                using (var pen = new Pen(color, Stroke)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                })
                using (var brush = new SolidBrush(color))
                {
                    Draw(graphics, pen, brush, codePoint);
                }
            }

            return bitmap;
        }

        private static void Draw(Graphics graphics, Pen pen, Brush brush, int codePoint)
        {
            switch (codePoint)
            {
                case Refresh:
                    DrawRefresh(graphics, pen, brush);
                    break;

                case Reset:
                    DrawTrash(graphics, pen);
                    break;

                case Save:
                    DrawSave(graphics, pen, brush);
                    break;

                case Lock:
                    DrawPadlock(graphics, pen, brush, false);
                    break;

                case Unlock:
                    DrawPadlock(graphics, pen, brush, true);
                    break;

                case Invert:
                    DrawInvert(graphics, pen, brush);
                    break;

                case Search:
                    DrawSearch(graphics, pen);
                    break;

                case Filter:
                    DrawFilter(graphics, pen);
                    break;

                case Download:
                    DrawDownload(graphics, pen);
                    break;

                case Add:
                    graphics.DrawLine(pen, 12f, 5f, 12f, 19f);
                    graphics.DrawLine(pen, 5f, 12f, 19f, 12f);
                    break;

                case Check:
                    graphics.DrawLines(pen, new[]
                    {
                        new PointF(5.4f, 12.4f),
                        new PointF(9.9f, 17.2f),
                        new PointF(18.6f, 7.2f),
                    });
                    break;

                case Flash:
                    graphics.FillPolygon(brush, new[]
                    {
                        new PointF(13.6f, 2.6f),
                        new PointF(5.8f, 13.4f),
                        new PointF(11.2f, 13.4f),
                        new PointF(10.4f, 21.4f),
                        new PointF(18.2f, 10.6f),
                        new PointF(12.8f, 10.6f),
                    });
                    break;

                case Globe:
                    // 语言：地球 —— 外圆 + 经线 + 赤道
                    graphics.DrawEllipse(pen, 3.6f, 3.6f, 16.8f, 16.8f);
                    graphics.DrawEllipse(pen, 9.1f, 3.6f, 5.8f, 16.8f);
                    graphics.DrawLine(pen, 3.6f, 12f, 20.4f, 12f);
                    break;

                case Play:
                    graphics.FillPolygon(brush, new[]
                    {
                        new PointF(8.2f, 4.8f),
                        new PointF(18.6f, 12f),
                        new PointF(8.2f, 19.2f),
                    });
                    break;

                case Skip:
                    // 跳过：实心三角 + 竖线
                    graphics.FillPolygon(brush, new[]
                    {
                        new PointF(5.2f, 5.4f),
                        new PointF(14.2f, 12f),
                        new PointF(5.2f, 18.6f),
                    });
                    graphics.DrawLine(pen, 17.6f, 5.2f, 17.6f, 18.8f);
                    break;

                case Clock:
                    // 一个表盘 + 两根指针：挂时长的意思一眼就看懂
                    graphics.DrawEllipse(pen, 4.2f, 4.2f, 15.6f, 15.6f);
                    graphics.DrawLine(pen, 12f, 12f, 12f, 7.4f);
                    graphics.DrawLine(pen, 12f, 12f, 15.6f, 13.4f);
                    break;

                case Layers:
                    // 全部游戏：三层叠放的卡片
                    graphics.DrawLines(pen, new[]
                    {
                        new PointF(12f, 3.6f),
                        new PointF(20.4f, 8.2f),
                        new PointF(12f, 12.8f),
                        new PointF(3.6f, 8.2f),
                        new PointF(12f, 3.6f),
                    });
                    graphics.DrawLines(pen, new[]
                    {
                        new PointF(3.6f, 12.2f),
                        new PointF(12f, 16.8f),
                        new PointF(20.4f, 12.2f),
                    });
                    graphics.DrawLines(pen, new[]
                    {
                        new PointF(3.6f, 16.2f),
                        new PointF(12f, 20.8f),
                        new PointF(20.4f, 16.2f),
                    });
                    break;
            }
        }

        // 循环箭头：缺口在右上方，箭头指向顺时针方向
        private static void DrawRefresh(Graphics graphics, Pen pen, Brush brush)
        {
            using (var path = new GraphicsPath())
            {
                path.AddArc(4f, 4f, 16f, 16f, -48f, 282f);
                graphics.DrawPath(pen, path);
            }

            ArrowHead(graphics, brush, new PointF(17.35f, 5.95f), new PointF(0.74f, 0.67f), 3.6f);
        }

        // 垃圾桶：重置 / 清空类操作
        private static void DrawTrash(Graphics graphics, Pen pen)
        {
            graphics.DrawLine(pen, 4.4f, 7.2f, 19.6f, 7.2f);
            graphics.DrawLines(pen, new[]
            {
                new PointF(9.4f, 7.2f),
                new PointF(9.4f, 4.6f),
                new PointF(14.6f, 4.6f),
                new PointF(14.6f, 7.2f),
            });
            graphics.DrawLines(pen, new[]
            {
                new PointF(6.3f, 7.2f),
                new PointF(7.5f, 19.8f),
                new PointF(16.5f, 19.8f),
                new PointF(17.7f, 7.2f),
            });
            graphics.DrawLine(pen, 10.2f, 10.2f, 10.6f, 16.8f);
            graphics.DrawLine(pen, 13.8f, 10.2f, 13.4f, 16.8f);
        }

        // 落盘：箭头 + 托盘
        // 软盘：外壳 + 顶部滑盖 + 标签，与"下载"（箭头入托盘）明确区分
        private static void DrawSave(Graphics graphics, Pen pen, Brush brush)
        {
            using (var body = Theme.RoundedPath(new Rectangle(4, 4, 16, 16), 2))
            {
                graphics.DrawPath(pen, body);
            }

            using (var shutter = Theme.RoundedPath(new Rectangle(9, 4, 6, 5), 1))
            {
                graphics.FillPath(brush, shutter);
            }

            using (var label = Theme.RoundedPath(new Rectangle(8, 13, 8, 4), 1))
            {
                graphics.DrawPath(pen, label);
            }
        }

        // 挂锁：open == true 时锁梁右腿悬空，表示已解锁
        private static void DrawPadlock(Graphics graphics, Pen pen, Brush brush, bool open)
        {
            float shift = open == true ? 2.2f : 0f;

            using (var shackle = new GraphicsPath())
            {
                shackle.AddArc(8f + shift, 4.6f, 8f, 8f, 180f, 180f);
                shackle.AddLine(8f + shift, 8.6f, 8f + shift, 11.4f);

                if (open == false)
                {
                    shackle.AddLine(16f, 8.6f, 16f, 11.4f);
                }

                graphics.DrawPath(pen, shackle);
            }

            using (var body = Theme.RoundedPath(new Rectangle(5, 11, 14, 10), 3))
            {
                graphics.DrawPath(pen, body);
            }

            graphics.FillEllipse(brush, 11f, 14.2f, 2f, 2f);
            graphics.DrawLine(pen, 12f, 16f, 12f, 17.9f);
        }

        // 反选：圆 + 右半实心
        private static void DrawInvert(Graphics graphics, Pen pen, Brush brush)
        {
            graphics.FillPie(brush, 4.6f, 4.6f, 14.8f, 14.8f, -90f, 180f);
            graphics.DrawEllipse(pen, 4.6f, 4.6f, 14.8f, 14.8f);
        }

        private static void DrawSearch(Graphics graphics, Pen pen)
        {
            graphics.DrawEllipse(pen, 4.4f, 4.4f, 12.2f, 12.2f);
            graphics.DrawLine(pen, 15.4f, 15.4f, 19.6f, 19.6f);
        }

        private static void DrawFilter(Graphics graphics, Pen pen)
        {
            graphics.DrawPolygon(pen, new[]
            {
                new PointF(4.4f, 5.4f),
                new PointF(19.6f, 5.4f),
                new PointF(13.7f, 12.6f),
                new PointF(13.7f, 18.4f),
                new PointF(10.3f, 20.2f),
                new PointF(10.3f, 12.6f),
            });
        }

        private static void DrawDownload(Graphics graphics, Pen pen)
        {
            graphics.DrawLine(pen, 12f, 4.4f, 12f, 14.4f);
            graphics.DrawLines(pen, new[]
            {
                new PointF(8.2f, 10.6f),
                new PointF(12f, 14.5f),
                new PointF(15.8f, 10.6f),
            });
            graphics.DrawLine(pen, 5.4f, 19.4f, 18.6f, 19.4f);
        }

        // 在 basePoint 沿 direction 方向生成一个实心三角箭头，direction 不需要归一化
        private static void ArrowHead(Graphics graphics, Brush brush, PointF basePoint, PointF direction, float length)
        {
            float dx = direction.X;
            float dy = direction.Y;
            float magnitude = (float)Math.Sqrt((dx * dx) + (dy * dy));
            if (magnitude <= 0f)
            {
                return;
            }

            dx /= magnitude;
            dy /= magnitude;

            var tip = new PointF(basePoint.X + (dx * length), basePoint.Y + (dy * length));
            float halfWidth = length * 0.62f;
            var left = new PointF(basePoint.X - (dy * halfWidth), basePoint.Y + (dx * halfWidth));
            var right = new PointF(basePoint.X + (dy * halfWidth), basePoint.Y - (dx * halfWidth));

            graphics.FillPolygon(brush, new[] { tip, left, right });
        }

        /// <summary>把单色图标整体染成指定颜色（保留原有 alpha）。</summary>
        public static Image Tint(Image source, Color color)
        {
            if (source == null)
            {
                return null;
            }

            var bitmap = new Bitmap(source.Width, source.Height);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.DrawImage(source, 0, 0, source.Width, source.Height);
            }

            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    var pixel = bitmap.GetPixel(x, y);
                    if (pixel.A == 0)
                    {
                        continue;
                    }

                    bitmap.SetPixel(x, y, Color.FromArgb(pixel.A, color.R, color.G, color.B));
                }
            }

            return bitmap;
        }
    }
}

