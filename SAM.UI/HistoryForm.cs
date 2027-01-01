/* Steam Achievement Manager — 完成度曲线（8.21.0 新增）
 *
 * 数据来自 CompletionHistory（每天一个点）。这里只用 GDI 画一条折线：
 * 纵轴是「整库解锁百分比」，横轴是日期；下方给最近几个点的明细和 CSV 导出。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace SAM.UI
{
    public sealed class HistoryForm : Form
    {
        private readonly ChartPanel _chart;
        private readonly ThemedDataGridView _grid;
        private readonly Label _summary;
        private readonly List<HistoryPoint> _points;

        public HistoryForm()
        {
            var form = ToolKit.Form(Lang.T("tools.history.title"), 720, 520);

            Text = form.Text;
            ClientSize = form.ClientSize;
            BackColor = form.BackColor;
            ForeColor = form.ForeColor;
            Font = form.Font;
            FormBorderStyle = form.FormBorderStyle;
            MaximizeBox = form.MaximizeBox;
            MinimizeBox = form.MinimizeBox;
            StartPosition = form.StartPosition;
            ShowInTaskbar = form.ShowInTaskbar;
            Icon = form.Icon;
            Theme.EnableDarkFrame(this);

            _points = CompletionHistory.Load();

            Controls.Add(ToolKit.Label(Lang.T("tools.history.subtitle"), 20, 14, 680, 18, true));

            _chart = new ChartPanel
            {
                Bounds = new Rectangle(20, 38, 680, 236),
            };
            Controls.Add(_chart);

            _grid = ToolKit.Grid(20, 284, 680, 152);
            ToolKit.Columns(
                _grid,
                ("day", Lang.T("tools.history.colDay"), 30),
                ("percent", Lang.T("tools.history.colPercent"), 20),
                ("unlocked", Lang.T("tools.history.colUnlocked"), 22));
            Controls.Add(_grid);

            _summary = ToolKit.Label("", 20, 446, 680, 18, true);
            Controls.Add(_summary);

            var export = ToolKit.Button(Lang.T("tools.history.export"), 20, 470, 150, 36);
            export.Click += (sender, e) => Export();
            Controls.Add(export);

            var refresh = ToolKit.Button(Lang.T("common.refresh"), 180, 470, 100, 36);
            refresh.Click += (sender, e) => Reload();
            Controls.Add(refresh);

            var close = ToolKit.Button(Lang.T("idle.close"), 620, 470, 80, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) => Reload();
        }

        private void Reload()
        {
            List<HistoryPoint> points = CompletionHistory.Load();
            _points.Clear();
            _points.AddRange(points);

            _chart.Points = _points;
            _chart.Invalidate();

            _grid.Rows.Clear();
            foreach (HistoryPoint point in _points.OrderByDescending(item => item.Day, StringComparer.Ordinal).Take(60))
            {
                _grid.Rows.Add(
                    point.Day,
                    point.Percent.ToString("0.00", CultureInfo.CurrentCulture) + "%",
                    point.Unlocked.ToString(CultureInfo.InvariantCulture) + "/" + point.Total.ToString(CultureInfo.InvariantCulture));
            }

            if (_points.Count == 0)
            {
                _summary.Text = Lang.T("tools.history.empty");
                return;
            }

            HistoryPoint first = _points[0];
            HistoryPoint last = _points[_points.Count - 1];
            _summary.Text = Lang.T("tools.history.summary", _points.Count, last.Percent, Math.Round(last.Percent - first.Percent, 2));
        }

        private void Export()
        {
            try
            {
                string path = Path.Combine(
                    Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory,
                    "completion-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv");

                var builder = new StringBuilder("day,unlocked,total,percent\n");
                foreach (HistoryPoint point in _points)
                {
                    builder.Append(point.Day).Append(',')
                        .Append(point.Unlocked).Append(',')
                        .Append(point.Total).Append(',')
                        .Append(point.Percent.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
                }

                File.WriteAllText(path, builder.ToString(), new UTF8Encoding(true));
                _summary.Text = Lang.T("tools.history.exported", Path.GetFileName(path));
            }
            catch (Exception e)
            {
                _summary.Text = e.Message;
            }
        }

        /// <summary>折线图。点很少（一天一个）时也不会画成锯齿。</summary>
        private sealed class ChartPanel : Panel
        {
            public List<HistoryPoint> Points { get; set; } = new();

            public ChartPanel()
            {
                DoubleBuffered = true;
                BackColor = Theme.ListBackground;
                Padding = new Padding(1);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);

                Graphics graphics = e.Graphics;
                graphics.SmoothingMode = SmoothingMode.AntiAlias;

                var area = new Rectangle(56, 16, Math.Max(10, Width - 76), Math.Max(10, Height - 48));
                using (var border = new Pen(Theme.Border))
                {
                    graphics.DrawRectangle(border, area);
                }

                using var axisFont = new Font("Segoe UI", 7.5f);
                using var axisBrush = new SolidBrush(Theme.TextMuted);

                // 横向网格（0/25/50/75/100%）
                for (int step = 0; step <= 4; step++)
                {
                    int y = area.Bottom - area.Height * step / 4;
                    using (var pen = new Pen(Theme.Border) { DashStyle = DashStyle.Dot })
                    {
                        graphics.DrawLine(pen, area.Left, y, area.Right, y);
                    }

                    graphics.DrawString((step * 25).ToString(CultureInfo.InvariantCulture) + "%", axisFont, axisBrush, 8, y - 8);
                }

                if (Points.Count == 0)
                {
                    graphics.DrawString(Lang.T("tools.history.empty"), axisFont, axisBrush, area.Left + 8, area.Top + 8);
                    return;
                }

                var plotted = new List<PointF>(Points.Count);
                for (int index = 0; index < Points.Count; index++)
                {
                    double percent = Math.Max(0, Math.Min(100, Points[index].Percent));
                    float x = Points.Count == 1
                        ? area.Left + area.Width / 2f
                        : area.Left + area.Width * (index / (float)(Points.Count - 1));
                    float y = area.Bottom - (float)(area.Height * percent / 100.0);
                    plotted.Add(new PointF(x, y));
                }

                using (var line = new Pen(Theme.Accent, 2f))
                using (var fill = new SolidBrush(Color.FromArgb(40, Theme.Accent)))
                {
                    if (plotted.Count > 1)
                    {
                        graphics.DrawLines(line, plotted.ToArray());

                        var polygon = new List<PointF>(plotted);
                        polygon.Add(new PointF(plotted[plotted.Count - 1].X, area.Bottom));
                        polygon.Add(new PointF(plotted[0].X, area.Bottom));
                        graphics.FillPolygon(fill, polygon.ToArray());
                    }

                    foreach (PointF point in plotted)
                    {
                        graphics.FillEllipse(new SolidBrush(Theme.Accent), point.X - 2.5f, point.Y - 2.5f, 5, 5);
                    }
                }

                // 首尾日期 + 最新百分比
                graphics.DrawString(Points[0].Day, axisFont, axisBrush, area.Left, area.Bottom + 4);
                string last = Points[Points.Count - 1].Day;
                SizeF size = graphics.MeasureString(last, axisFont);
                graphics.DrawString(last, axisFont, axisBrush, area.Right - size.Width, area.Bottom + 4);

                using var valueFont = new Font("Segoe UI", 9f, FontStyle.Bold);
                using var valueBrush = new SolidBrush(Theme.Text);
                graphics.DrawString(
                    Points[Points.Count - 1].Percent.ToString("0.00", CultureInfo.CurrentCulture) + "%",
                    valueFont,
                    valueBrush,
                    area.Right - 70,
                    area.Top + 2);
            }
        }
    }
}
