/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 成就列表：仍是标准 ListView（View=Details + OwnerDraw），
 * 因此 Manager.cs 里对 Items / Checked / SubItems 的所有操作完全不变，
 * 这里只负责把每一行画成 Steam 风格的卡片行。
 */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SAM.UI
{
    public class AchievementListView : ListView
    {
        private int _HoverIndex = -1;
        private Rectangle _RowBounds;
        private bool _Adjusting;

        public AchievementListView()
        {
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            this.DoubleBuffered = true;
            this.OwnerDraw = true;
            this.View = View.Details;
            this.FullRowSelect = true;
            this.HideSelection = false;
            this.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            this.BorderStyle = BorderStyle.None;
            this.BackColor = Theme.ListBackground;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;

            this.DrawColumnHeader += this.OnDrawColumnHeader;
            this.DrawItem += this.OnDrawRow;
            this.DrawSubItem += this.OnDrawCell;

            this.HandleCreated += (sender, e) => Theme.UseDarkScrollBars(this);
        }

        /// <summary>会被自动拉伸到剩余宽度的列。</summary>
        public int StretchColumnIndex { get; set; } = 1;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            this.StretchColumns();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            this.StretchColumns();
        }

        private void StretchColumns()
        {
            if (this._Adjusting == true || this.Columns.Count <= this.StretchColumnIndex)
            {
                return;
            }

            this._Adjusting = true;
            try
            {
                int used = 0;
                for (int i = 0; i < this.Columns.Count; i++)
                {
                    if (i != this.StretchColumnIndex)
                    {
                        used += this.Columns[i].Width;
                    }
                }

                int width = this.ClientSize.Width - used - Theme.Scale(this, 2);
                if (width > 140 && this.Columns[this.StretchColumnIndex].Width != width)
                {
                    this.Columns[this.StretchColumnIndex].Width = width;
                }
            }
            finally
            {
                this._Adjusting = false;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int index = this.HitTest(e.Location).Item?.Index ?? -1;
            if (index != this._HoverIndex)
            {
                this._HoverIndex = index;
                this.Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);

            if (this._HoverIndex != -1)
            {
                this._HoverIndex = -1;
                this.Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            // 自绘复选框：原生控件未处理时自己补一次切换
            var hit = this.HitTest(e.Location);
            if (hit.Item == null || (hit.Location & ListViewHitTestLocations.StateImage) != 0)
            {
                return;
            }

            var row = hit.Item.Bounds;
            var box = this.GetCheckBoxBounds(row);
            if (box.Contains(e.Location) == true)
            {
                hit.Item.Checked = !hit.Item.Checked;
            }
        }

        private Rectangle GetCheckBoxBounds(Rectangle row)
        {
            int size = Theme.Scale(this, 18);
            return new Rectangle(
                row.Left + Theme.Scale(this, 16),
                row.Top + ((row.Height - size) / 2),
                size,
                size);
        }

        private static bool IsProtectedRow(ListViewItem item)
        {
            // Manager.cs 会用 BackColor 标记受保护的成就（黑色=普通，暗红=受保护）
            return item.BackColor != Color.Empty && item.BackColor != Color.Black;
        }

        private void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            var graphics = e.Graphics;
            var bounds = e.Bounds;

            using (var brush = new SolidBrush(Theme.SurfaceAlt))
            {
                graphics.FillRectangle(brush, bounds);
            }

            using (var pen = new Pen(Theme.Border))
            {
                graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1);
            }

            var textRect = new Rectangle(
                bounds.Left + Theme.Scale(this, 16),
                bounds.Top,
                Math.Max(20, bounds.Width - Theme.Scale(this, 28)),
                bounds.Height);

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            flags |= e.ColumnIndex >= 2 ? TextFormatFlags.Right : TextFormatFlags.Left;

            TextRenderer.DrawText(graphics, e.Header.Text, Theme.FontSmallStrong, textRect, Theme.TextMuted, flags);
        }

        private void OnDrawRow(object sender, DrawListViewItemEventArgs e)
        {
            this._RowBounds = e.Bounds;

            var graphics = e.Graphics;
            var item = e.Item;
            var rowRect = new Rectangle(0, e.Bounds.Top, this.ClientSize.Width, e.Bounds.Height);

            Color background;
            if (item.Selected == true)
            {
                background = Theme.RowSelected;
            }
            else if (item.Index == this._HoverIndex)
            {
                background = Theme.RowHover;
            }
            else
            {
                background = (item.Index % 2) == 0 ? Theme.RowEven : Theme.RowOdd;
            }

            using (var brush = new SolidBrush(background))
            {
                graphics.FillRectangle(brush, rowRect);
            }

            if (IsProtectedRow(item) == true)
            {
                using (var brush = new SolidBrush(Theme.Danger))
                {
                    graphics.FillRectangle(brush, new Rectangle(0, rowRect.Top, Theme.Scale(this, 3), rowRect.Height));
                }
            }

            using (var pen = new Pen(Theme.Mix(background, Theme.Border, 0.65f)))
            {
                graphics.DrawLine(pen, 0, rowRect.Bottom - 1, this.ClientSize.Width, rowRect.Bottom - 1);
            }
        }

        private void OnDrawCell(object sender, DrawListViewSubItemEventArgs e)
        {
            var graphics = e.Graphics;
            var item = e.Item;
            var row = this._RowBounds.Height > 0 ? this._RowBounds : item.Bounds;

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;

            switch (e.ColumnIndex)
            {
                case 0:
                {
                    var box = this.GetCheckBoxBounds(row);
                    this.DrawCheckBox(graphics, box, item.Checked);

                    int iconSize = Theme.Scale(this, 52);
                    var iconRect = new Rectangle(
                        box.Right + Theme.Scale(this, 14),
                        row.Top + ((row.Height - iconSize) / 2),
                        iconSize,
                        iconSize);
                    this.DrawIcon(graphics, item, iconRect);

                    int left = iconRect.Right + Theme.Scale(this, 14);
                    int right = e.Bounds.Right - Theme.Scale(this, 10);
                    var textRect = new Rectangle(left, row.Top, Math.Max(24, right - left), row.Height);

                    TextRenderer.DrawText(
                        graphics,
                        item.Text,
                        Theme.FontStrong,
                        textRect,
                        item.Checked == true ? Theme.Text : Theme.TextDim,
                        flags | TextFormatFlags.Left);

                    break;
                }

                case 1:
                {
                    var textRect = new Rectangle(
                        e.Bounds.Left + Theme.Scale(this, 10),
                        row.Top,
                        Math.Max(24, e.Bounds.Width - Theme.Scale(this, 20)),
                        row.Height);

                    TextRenderer.DrawText(graphics, e.SubItem.Text, Theme.FontBase, textRect, Theme.TextMuted, flags | TextFormatFlags.Left);
                    break;
                }

                case 2:
                {
                    var textRect = new Rectangle(
                        e.Bounds.Left,
                        row.Top,
                        Math.Max(24, e.Bounds.Width - Theme.Scale(this, 16)),
                        row.Height);

                    bool hasTime = string.IsNullOrEmpty(e.SubItem.Text) == false;
                    TextRenderer.DrawText(
                        graphics,
                        e.SubItem.Text,
                        Theme.FontSmall,
                        textRect,
                        hasTime == true ? Theme.Mix(Theme.Success, Theme.ListBackground, 0.45f) : Theme.TextMuted,
                        flags | TextFormatFlags.Right);
                    break;
                }

                // 第 4 列：全站解锁率。不到 5% 的用金色，一眼看出哪几个是真稀有。
                case 3:
                {
                    var textRect = new Rectangle(
                        e.Bounds.Left,
                        row.Top,
                        Math.Max(24, e.Bounds.Width - Theme.Scale(this, 16)),
                        row.Height);

                    string text = e.SubItem.Text;
                    bool known = string.IsNullOrEmpty(text) == false;
                    Color color = Theme.TextMuted;
                    if (known == true)
                    {
                        // 百分比挂在子项的 Tag 上（SAM.UI 不认识 SAM.Game 的类型，避免反向依赖）
                        double percent = e.SubItem.Tag is double value ? value : 100d;
                        color = GlobalRarity.IsRare(percent) == true
                            ? Theme.Warning
                            : Theme.TextDim;
                    }

                    TextRenderer.DrawText(graphics, text ?? "", Theme.FontSmall, textRect, color, flags | TextFormatFlags.Right);
                    break;
                }
            }
        }

        private void DrawCheckBox(Graphics graphics, Rectangle box, bool isChecked)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            if (isChecked == true)
            {
                Theme.FillRounded(graphics, box, 5, Theme.Accent);
                using (var pen = new Pen(Theme.AccentText, Math.Max(1.8f, box.Width / 9f))
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                })
                {
                    float x = box.X;
                    float y = box.Y;
                    var points = new[]
                    {
                        new PointF(x + (box.Width * 0.26f), y + (box.Height * 0.52f)),
                        new PointF(x + (box.Width * 0.44f), y + (box.Height * 0.71f)),
                        new PointF(x + (box.Width * 0.76f), y + (box.Height * 0.31f)),
                    };
                    graphics.DrawLines(pen, points);
                }
            }
            else
            {
                Theme.FillRounded(graphics, box, 5, Theme.Mix(Theme.ListBackground, Color.White, 0.07f));
                Theme.DrawRounded(graphics, box, 5, Theme.BorderStrong, 1.2f);
            }
        }

        private void DrawIcon(Graphics graphics, ListViewItem item, Rectangle rect)
        {
            Image image = null;
            var list = this.SmallImageList ?? this.LargeImageList;
            if (list != null && item.ImageIndex >= 0 && item.ImageIndex < list.Images.Count)
            {
                image = list.Images[item.ImageIndex];
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            if (image != null)
            {
                using (var path = Theme.RoundedPath(rect, 7))
                {
                    var previous = graphics.Clip;
                    graphics.SetClip(path, CombineMode.Intersect);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(image, rect);

                    if (item.Checked == false)
                    {
                        using (var shade = new SolidBrush(Color.FromArgb(80, 5, 9, 13)))
                        {
                            graphics.FillRectangle(shade, rect);
                        }
                    }

                    graphics.Clip = previous;
                }
            }
            else
            {
                Theme.FillRounded(graphics, rect, 7, Theme.Mix(Theme.ListBackground, Color.White, 0.05f));
            }

            Theme.DrawRounded(graphics, rect, 7, Theme.Mix(Theme.ListBackground, Color.White, 0.12f));
        }
    }
}
