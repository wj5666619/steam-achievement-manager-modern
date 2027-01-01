/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>深色复选框：行为与 CheckBox 一致，只替换外观。</summary>
    public class ThemedCheckBox : CheckBox
    {
        public ThemedCheckBox()
        {
            this.SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.ResizeRedraw,
                true);

            this.FlatStyle = FlatStyle.Flat;
            this.BackColor = Color.Transparent;
            this.ForeColor = Theme.TextDim;
            this.Font = Theme.FontBase;
            this.Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;

            var background = this.BackColor;
            if (background == Color.Transparent)
            {
                background = this.Parent != null ? this.Parent.BackColor : Theme.Surface;
            }

            graphics.Clear(background);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            const int BoxSize = 16;
            var box = new Rectangle(1, (this.ClientSize.Height - BoxSize) / 2, BoxSize, BoxSize);

            if (this.Checked == true)
            {
                Theme.FillRounded(graphics, box, 4, this.Enabled == true ? Theme.Accent : Theme.Mix(Theme.Accent, Theme.Surface, 0.6f));

                using (var pen = new Pen(this.Enabled == true ? Theme.AccentText : Theme.TextMuted, 2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    graphics.DrawLines(pen, new[]
                    {
                        new PointF(box.X + 4.2f, box.Y + 8.4f),
                        new PointF(box.X + 7.0f, box.Y + 11.2f),
                        new PointF(box.X + 11.8f, box.Y + 5.0f),
                    });
                }
            }
            else
            {
                Theme.FillRounded(graphics, box, 4, Theme.Field);
                Theme.DrawRounded(graphics, box, 4, Theme.BorderStrong);
            }

            var textRect = new Rectangle(box.Right + 9, 0, this.ClientSize.Width - box.Right - 9, this.ClientSize.Height);
            bool alignRight = this.TextAlign == ContentAlignment.MiddleRight;
            TextRenderer.DrawText(
                graphics,
                this.Text,
                this.Font,
                textRect,
                this.Enabled == true ? this.ForeColor : Theme.TextMuted,
                TextFormatFlags.VerticalCenter | (alignRight ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
