/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>胶囊式标签页：保留 TabControl 全部语义，只重画外观。</summary>
    public class ThemedTabControl : TabControl
    {
        private int _HoverIndex = -1;

        public ThemedTabControl()
        {
            this.SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.ResizeRedraw,
                true);

            this.DrawMode = TabDrawMode.OwnerDrawFixed;
            this.Appearance = TabAppearance.Normal;
            this.SizeMode = TabSizeMode.Fixed;
            this.ItemSize = new Size(132, 42);
            this.Padding = new Point(0, 0);
            this.Font = Theme.FontBase;
            this.BackColor = Theme.Surface;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int index = this.HitTestTab(e.Location);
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

        private int HitTestTab(Point location)
        {
            for (int i = 0; i < this.TabCount; i++)
            {
                if (this.GetTabRect(i).Contains(location) == true)
                {
                    return i;
                }
            }

            return -1;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Surface))
            {
                e.Graphics.FillRectangle(brush, this.ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            graphics.Clear(Theme.Surface);

            for (int i = 0; i < this.TabCount; i++)
            {
                DrawTabHeader(
                    graphics,
                    this.GetTabRect(i),
                    i < this.TabPages.Count ? this.TabPages[i].Text : string.Empty,
                    i == this.SelectedIndex,
                    i == this._HoverIndex && i != this.SelectedIndex);
            }

            // 内容区外框，压掉系统主题的浅色边框
            var display = this.DisplayRectangle;
            if (display.Width > 2 && display.Height > 2)
            {
                using (var pen = new Pen(Theme.Border))
                {
                    graphics.DrawRectangle(pen, display.X - 1, display.Y - 1, display.Width + 1, display.Height + 1);
                }
            }
        }

        /// <summary>单个标签的绘制（预览工具复用同一套绘制逻辑）。</summary>
        public static void DrawTabHeader(Graphics graphics, Rectangle rect, string text, bool selected, bool hover)
        {
            var pill = new Rectangle(rect.X + 3, rect.Y + 7, rect.Width - 6, rect.Height - 14);
            if (pill.Width <= 0 || pill.Height <= 0)
            {
                return;
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            if (selected == true)
            {
                Theme.FillRounded(graphics, pill, 9, Theme.Mix(Theme.Surface, Theme.Accent, 0.16f));
                Theme.DrawRounded(graphics, pill, 9, Theme.Mix(Theme.Accent, Theme.Surface, 0.5f));
            }
            else if (hover == true)
            {
                Theme.FillRounded(graphics, pill, 9, Theme.Mix(Theme.Surface, Color.White, 0.06f));
            }

            var textRect = new Rectangle(pill.X + 8, pill.Y, pill.Width - 16, pill.Height);
            TextRenderer.DrawText(
                graphics,
                text,
                selected == true ? Theme.FontStrong : Theme.FontBase,
                textRect,
                selected == true ? Theme.Text : (hover == true ? Theme.Text : Theme.TextDim),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
