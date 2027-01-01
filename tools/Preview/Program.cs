/* 仅用于生成界面预览截图（不参与发布）。
 * 用法: dotnet run --project tools/Preview -- ..\..\preview
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Preview
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // 用法: Preview [输出目录] [--only all|manager|statistics|picker|stats|launcher|batch|icons]
            string output = Directory.GetCurrentDirectory();
            string only = "all";

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--only" && i + 1 < args.Length)
                {
                    only = args[++i].ToLowerInvariant();
                }
                else if (args[i].StartsWith("--", StringComparison.Ordinal) == false)
                {
                    output = Path.GetFullPath(args[i]);
                }
                else
                {
                    Console.Error.WriteLine("未知参数: " + args[i]);
                    return 1;
                }
            }

            if (only != "all" && only != "manager" && only != "statistics" && only != "picker" && only != "icons" && only != "stats" && only != "launcher" && only != "batch")
            {
                Console.Error.WriteLine("--only 只能是 all / manager / statistics / picker / icons / stats / launcher / batch");
                return 1;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Directory.CreateDirectory(output);

            var written = new System.Collections.Generic.List<string>();

            if (only == "all" || only == "manager")
            {
                using (var form = new ManagerPreview(false))
                {
                    written.Add(Capture(form, Path.Combine(output, "manager-achievements.png")));
                }
            }

            if (only == "all" || only == "statistics")
            {
                using (var form = new ManagerPreview(true))
                {
                    written.Add(Capture(form, Path.Combine(output, "manager-statistics.png")));
                }
            }

            if (only == "all" || only == "picker")
            {
                using (var form = new PickerPreview(false))
                {
                    written.Add(Capture(form, Path.Combine(output, "picker.png")));
                }
                using (var form = new PickerPreview(true))
                {
                    written.Add(Capture(form, Path.Combine(output, "picker-list.png")));
                }
            }

            if (only == "all" || only == "stats")
            {
                using (var form = new StatsOverviewForm(SampleSummary()))
                {
                    written.Add(Capture(form, Path.Combine(output, "stats.png")));
                }
            }

            if (only == "all" || only == "launcher")
            {
                using (var form = new LauncherPreview("zh"))
                {
                    written.Add(Capture(form, Path.Combine(output, "launcher.png")));
                }
                using (var form = new LauncherPreview("fr"))
                {
                    written.Add(Capture(form, Path.Combine(output, "launcher-fr.png")));
                }
            }

            if (only == "all" || only == "batch")
            {
                using (var form = new BatchPreview())
                {
                    written.Add(Capture(form, Path.Combine(output, "batch-run.png")));
                }
            }

            if (only == "all" || only == "icons")
            {
                string sheet = Path.Combine(output, "icons.png");
                WriteIconSheet(sheet);
                written.Add(sheet);
            }

            // 逐个核对产物，任何一张缺失或为 0 字节都算失败
            bool ok = true;
            foreach (string path in written)
            {
                long length = File.Exists(path) ? new FileInfo(path).Length : 0;
                if (length <= 0)
                {
                    ok = false;
                    Console.Error.WriteLine("失败: " + path + " 未生成");
                }
                else
                {
                    Console.WriteLine($"  {Path.GetFileName(path),-26} {length,9:N0} bytes");
                }
            }

            Console.WriteLine("预览已输出到 " + output);
            return ok == true ? 0 : 3;
        }

        /// <summary>输出一张图标一览表，方便检查各尺寸下的观感。</summary>
        private static void WriteIconSheet(string path)
        {
            var defs = new[]
            {
                ("Refresh", Glyphs.Refresh),
                ("Reset", Glyphs.Reset),
                ("Save", Glyphs.Save),
                ("Download", Glyphs.Download),
                ("Lock", Glyphs.Lock),
                ("Unlock", Glyphs.Unlock),
                ("Invert", Glyphs.Invert),
                ("Search", Glyphs.Search),
                ("Filter", Glyphs.Filter),
                ("Add", Glyphs.Add),
                ("Check", Glyphs.Check),
                ("Flash", Glyphs.Flash),
            };

            var sizes = new[] { 16, 20, 24, 32, 48, 64 };
            const int LabelWidth = 130;
            const int Cell = 92;

            int width = LabelWidth + (Cell * sizes.Length) + 24;
            int height = 96 + (defs.Length * Cell) + 16;

            using (var bitmap = new Bitmap(width, height))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var titleFont = new Font("Segoe UI", 12f, FontStyle.Bold))
            using (var font = new Font("Segoe UI", 9f))
            using (var textBrush = new SolidBrush(Theme.Text))
            using (var dimBrush = new SolidBrush(Theme.TextMuted))
            {
                graphics.Clear(Theme.Window);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                graphics.DrawString("SAM 图标集", titleFont, textBrush, 16, 18);
                graphics.DrawString("24×24 网格 · 2.15 单位圆头描边 · 按尺寸实时重绘", font, dimBrush, 16, 44);

                for (int i = 0; i < sizes.Length; i++)
                {
                    graphics.DrawString(
                        sizes[i] + " px",
                        font,
                        dimBrush,
                        LabelWidth + (i * Cell),
                        74);
                }

                for (int row = 0; row < defs.Length; row++)
                {
                    int top = 96 + (row * Cell);

                    using (var pen = new Pen(Theme.Border))
                    {
                        graphics.DrawLine(pen, 16, top + Cell - 1, width - 16, top + Cell - 1);
                    }

                    graphics.DrawString(defs[row].Item1, font, textBrush, 16, top + (Cell / 2) - 9);

                    for (int i = 0; i < sizes.Length; i++)
                    {
                        int size = sizes[i];
                        using (var icon = Glyphs.Create(defs[row].Item2, size, Theme.Text))
                        {
                            if (icon == null)
                            {
                                continue;
                            }

                            int x = LabelWidth + (i * Cell) + ((Cell - size) / 2);
                            int y = top + ((Cell - size) / 2);
                            graphics.DrawImage(icon, x, y, size, size);
                        }
                    }
                }

                bitmap.Save(path, ImageFormat.Png);
            }
        }

        private static LibrarySummary SampleSummary()
        {
            var entries = new List<LibraryEntry>
            {
                new() { AppId = 620, Name = "Portal 2", Unlocked = 23, Total = 29, HasStats = true, Completed = false },
                new() { AppId = 730, Name = "Counter-Strike 2", Unlocked = 0, Total = 0, HasStats = false, Completed = false },
                new() { AppId = 413150, Name = "Stardew Valley", Unlocked = 42, Total = 42, HasStats = true, Completed = true },
                new() { AppId = 220, Name = "Half-Life 2", Unlocked = 18, Total = 33, HasStats = true, Completed = false },
                new() { AppId = 400, Name = "Portal", Unlocked = 12, Total = 12, HasStats = true, Completed = true },
                new() { AppId = 440, Name = "Team Fortress 2", Unlocked = 58, Total = 520, HasStats = true, Completed = false, Shared = true },
            };
            var play = new Dictionary<uint, PlayRecord>
            {
                [620] = new PlayRecord { Minutes = 120 },
                [730] = new PlayRecord { Minutes = 0 },
                [413150] = new PlayRecord { Minutes = 340 },
                [220] = new PlayRecord { Minutes = 95 },
                [400] = new PlayRecord { Minutes = 40 },
                [440] = new PlayRecord { Minutes = 880 },
            };
            return LibraryStats.Summarize(entries, play);
        }

        private static string Capture(Form form, string path)
        {
            form.FormBorderStyle = FormBorderStyle.None;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-4000, -4000);
            form.Show();
            form.Refresh();
            for (int i = 0; i < 12; i++)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(60);
            }

            Size size = form.ClientSize;
            using (var bitmap = new Bitmap(size.Width, size.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, size));
                bitmap.Save(path, ImageFormat.Png);
            }

            form.Hide();
            return path;
        }

        internal static Image CreateBadgeIcon(Color accent, bool locked)
        {
            var bitmap = new Bitmap(64, 64);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Theme.RoundedPath(new Rectangle(0, 0, 64, 64), 10))
                using (var brush = new LinearGradientBrush(
                    new Rectangle(0, 0, 64, 64),
                    Theme.Mix(accent, Color.Black, 0.35f),
                    Theme.Mix(accent, Color.Black, 0.82f),
                    90f))
                {
                    graphics.FillPath(brush, path);
                }

                Color star = locked ? Theme.Mix(accent, Color.Black, 0.55f) : accent;
                graphics.FillPolygon(new SolidBrush(star), Star(32, 33, 22, 9));
                graphics.FillEllipse(new SolidBrush(Theme.Mix(star, Color.White, 0.25f)), 27, 14, 10, 10);
            }

            return bitmap;
        }

        internal static Image CreateCapsule(string title, Color a, Color b)
        {
            var bitmap = new Bitmap(184, 69);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 184, 69), a, b, 25f))
                {
                    graphics.FillRectangle(brush, 0, 0, 184, 69);
                }

                using (var brush = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
                {
                    graphics.FillPolygon(brush, new[]
                    {
                        new Point(0, 69), new Point(70, 0), new Point(110, 0), new Point(40, 69),
                    });
                }

                using (var font = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    graphics.DrawString(title, font, new SolidBrush(Color.White), new RectangleF(0, 0, 184, 69), format);
                }
            }

            return bitmap;
        }

        private static PointF[] Star(float cx, float cy, float outer, float inner)
        {
            var points = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double angle = (-90 + (i * 36)) * Math.PI / 180.0;
                float radius = (i % 2) == 0 ? outer : inner;
                points[i] = new PointF(
                    cx + (float)(Math.Cos(angle) * radius),
                    cy + (float)(Math.Sin(angle) * radius));
            }

            return points;
        }
    }
}
