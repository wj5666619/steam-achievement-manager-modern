using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>圆角扁平按钮：支持强调色实心、悬停 / 按下 / 禁用态、可选前置图标。</summary>
    public class RoundedButton : Control
    {
        private bool _hover;
        private bool _pressed;
        /// <summary>这一次上弹是否来自「在本按钮上真实按下过」，不是就不触发 Click。</summary>
        private bool _armed;
        private bool _allowClick;

        public RoundedButton()
        {
            SetStyle(
                ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor,
                true);
            SetStyle(ControlStyles.Selectable, true);

            Cursor = Cursors.Hand;
            Font = Theme.FontBase;
            ForeColor = Theme.Text;
            BackColor = Color.Transparent;
            Size = new Size(168, 40);
            TabStop = true;
        }

        /// <summary>圆角半径。</summary>
        [DefaultValue(8)]
        public int CornerRadius { get; set; } = 8;

        /// <summary>强调色实心样式（主要动作按钮）。</summary>
        [DefaultValue(false)]
        public bool Accent { get; set; }

        /// <summary>前置图标（图标尺寸由 <see cref="GlyphSize"/> 决定）。</summary>
        [DefaultValue(null)]
        public Image Glyph { get; set; }

        /// <summary>前置图标绘制尺寸，默认 16。</summary>
        [DefaultValue(16)]
        public int GlyphSize { get; set; } = 16;

        /// <summary>次要样式：只描边不填底色。</summary>
        [DefaultValue(false)]
        public bool Ghost { get; set; }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                _armed = true;
                Focus();
                Invalidate();
            }

            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            // 只有「先在本按钮按下、再在本按钮上弹起」才算点击。
            // 远程桌面、自动化脚本、某些 HID 设备会发来孤立的 WM_LBUTTONUP，
            // 那也会走到这里，如果不拦就会被当成一次点击（曾经因此自动开始下载更新）。
            _allowClick = _armed == true && ClientRectangle.Contains(e.Location) == true;
            _armed = false;

            if (_pressed == true)
            {
                _pressed = false;
                Invalidate();
            }

            base.OnMouseUp(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (_allowClick == false)
            {
                return;
            }

            _allowClick = false;
            base.OnClick(e);
        }

        /// <summary>键盘回车 / 空格触发的点击（这条路不经过鼠标，单独放行）。</summary>
        private void ClickFromKeyboard()
        {
            _allowClick = true;
            OnClick(EventArgs.Empty);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled == true ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                ClickFromKeyboard();
            }

            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color surface = Parent != null ? Parent.BackColor : Theme.Window;
            using (var back = new SolidBrush(surface))
            {
                graphics.FillRectangle(back, ClientRectangle);
            }

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill;
            Color border;
            Color text = Enabled == true ? Theme.Text : Theme.TextMuted;

            if (Accent == true)
            {
                fill = _pressed == true
                    ? Theme.Darken(Theme.Accent, 0.14f)
                    : _hover == true && Enabled == true
                        ? Theme.Lighten(Theme.Accent, 0.08f)
                        : Theme.Accent;

                border = fill;
                text = Enabled == true ? Theme.AccentText : Theme.TextMuted;
            }
            else if (Ghost == true)
            {
                fill = _hover == true && Enabled == true ? Theme.SurfaceAlt : surface;
                border = _hover == true && Enabled == true ? Theme.BorderStrong : Theme.Border;
            }
            else
            {
                fill = _pressed == true
                    ? Theme.Surface
                    : _hover == true && Enabled == true ? Theme.SurfaceAlt : Theme.Surface;

                border = _hover == true && Enabled == true ? Theme.BorderStrong : Theme.Border;
            }

            if (Enabled == false)
            {
                // 禁用态：整体压到低饱和灰，避免看起来还能点；文字已在上面置为 TextMuted。
                fill = Theme.Mix(fill, Theme.Window, 0.45f);
                border = Theme.Mix(border, Theme.Window, 0.35f);
            }

            using (GraphicsPath path = Theme.RoundedPath(rect, CornerRadius))
            using (var fillBrush = new SolidBrush(fill))
            using (var borderPen = new Pen(border))
            {
                graphics.FillPath(fillBrush, path);
                graphics.DrawPath(borderPen, path);
            }

            if (Focused == true && Enabled == true && Accent == false)
            {
                var focusRect = new Rectangle(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);
                using (GraphicsPath path = Theme.RoundedPath(focusRect, Math.Max(2, CornerRadius - 2)))
                using (var focusPen = new Pen(Theme.Mix(Theme.Accent, fill, 0.35f)))
                {
                    graphics.DrawPath(focusPen, path);
                }
            }

            Size textSize = TextRenderer.MeasureText(Text, Font);
            int iconWidth = Glyph != null ? GlyphSize + 7 : 0;
            int totalWidth = iconWidth + textSize.Width;
            int startX = (Width - totalWidth) / 2;
            int centerY = Height / 2;

            if (Glyph != null)
            {
                graphics.DrawImage(
                    Glyph,
                    new Rectangle(startX, centerY - (GlyphSize / 2), GlyphSize, GlyphSize),
                    new Rectangle(0, 0, Glyph.Width, Glyph.Height),
                    GraphicsUnit.Pixel);
            }

            var textRect = new Rectangle(startX + iconWidth, 0, textSize.Width + 2, Height);
            TextRenderer.DrawText(
                graphics,
                Text,
                Font,
                textRect,
                text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }
}
