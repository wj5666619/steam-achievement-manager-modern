/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>深色工具栏/状态栏绘制器。所有胶囊按钮、芯片、分隔线都在这里画。</summary>
    public class DarkToolStripRenderer : ToolStripProfessionalRenderer
    {
        public DarkToolStripRenderer()
            : base(new DarkColorTable())
        {
            this.RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            var toolStrip = e.ToolStrip;
            var graphics = e.Graphics;
            var bounds = new Rectangle(Point.Empty, toolStrip.Size);

            bool isStatus = toolStrip is StatusStrip;
            using (var brush = new SolidBrush(isStatus ? Theme.Window : Theme.Surface))
            {
                graphics.FillRectangle(brush, bounds);
            }

            using (var pen = new Pen(isStatus ? Theme.Border : Theme.Border))
            {
                int y = isStatus ? 0 : bounds.Height - 1;
                graphics.DrawLine(pen, 0, y, bounds.Width, y);
            }

            // 给输入框描一圈细边，避免深色字段直接糊进工具条背景
            foreach (ToolStripItem item in toolStrip.Items)
            {
                if (item is ToolStripTextBox == false || item.Visible == false)
                {
                    continue;
                }

                var field = new Rectangle(item.Bounds.X - 1, item.Bounds.Y - 1, item.Bounds.Width + 2, item.Bounds.Height + 2);
                Theme.FillRounded(graphics, field, 8, Theme.SurfaceAlt);
                Theme.DrawRounded(graphics, field, 8, Theme.Border);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // 边框统一由背景绘制完成。
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var graphics = e.Graphics;
            var item = e.Item;
            var bounds = new Rectangle(0, 0, item.Width, item.Height);

            if (item is AccentToolStripButton)
            {
                var color = !item.Enabled
                    ? Theme.Mix(Theme.Accent, Theme.Surface, 0.72f)
                    : item.Pressed
                        ? Theme.Darken(Theme.Accent, 0.18f)
                        : item.Selected
                            ? Theme.Lighten(Theme.Accent, 0.14f)
                            : Theme.Accent;

                Theme.FillRounded(graphics, new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2), 8, color);
                return;
            }

            if (item is ChipToolStripButton chip)
            {
                var chipRect = new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2);
                if (chip.Checked == true)
                {
                    Theme.FillRounded(graphics, chipRect, 7, Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.28f));
                    Theme.DrawRounded(graphics, chipRect, 7, Theme.Mix(Theme.Accent, Theme.Surface, 0.35f));
                }
                else
                {
                    bool hot = chip.Selected == true || chip.Pressed == true;
                    if (hot == true)
                    {
                        Theme.FillRounded(graphics, chipRect, 7, Theme.Mix(Theme.Surface, Color.White, 0.05f));
                    }

                    Theme.DrawRounded(graphics, chipRect, 7, hot == true ? Theme.BorderStrong : Theme.Border);
                }

                return;
            }

            if (item.Pressed == true)
            {
                Theme.FillRounded(graphics, new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2), 7, Theme.Mix(Theme.SurfaceAlt, Color.White, 0.06f));
            }
            else if (item.Selected == true && item.Enabled == true)
            {
                Theme.FillRounded(graphics, new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2), 7, Theme.Mix(Theme.Surface, Color.White, 0.07f));
            }
        }

        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            this.OnRenderButtonBackground(e);
        }

        protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e)
        {
            this.OnRenderButtonBackground(e);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var item = e.Item;

            if (item is AccentToolStripButton)
            {
                e.TextColor = item.Enabled ? Theme.AccentText : Theme.TextMuted;
            }
            else if (item.Enabled == false)
            {
                e.TextColor = Theme.TextMuted;
            }
            else if (item is ChipToolStripButton chip && chip.Checked)
            {
                e.TextColor = Theme.Lighten(Theme.Accent, 0.25f);
            }
            else if (item.Pressed == true || item.Selected == true)
            {
                e.TextColor = Theme.Text;
            }
            else
            {
                e.TextColor = Theme.TextDim;
            }

            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            if (e.Item is AccentToolStripButton == false && e.Item.Enabled == false && e.Image != null)
            {
                // 禁用态图标稍微淡化
                var image = e.Image;
                var bounds = new Rectangle(e.ImageRectangle.X, e.ImageRectangle.Y, image.Width, image.Height);
                e.Graphics.DrawImage(image, bounds);
                return;
            }

            base.OnRenderItemImage(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var bounds = e.Item.Bounds;
            int x = bounds.Width / 2;
            int padding = Math.Max(4, bounds.Height / 4);

            using (var pen = new Pen(Theme.Border))
            {
                e.Graphics.DrawLine(pen, x, padding, x, bounds.Height - padding);
            }
        }

        protected override void OnRenderLabelBackground(ToolStripItemRenderEventArgs e)
        {
            // 标签不画背景
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item != null && e.Item.Enabled == false ? Theme.TextMuted : Theme.TextDim;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var bounds = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            if (e.Item.Selected == true || e.Item.Pressed == true)
            {
                Theme.FillRounded(e.Graphics, bounds, 5, Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.22f));
            }
        }

        protected override void OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs e)
        {
            using (var brush = new SolidBrush(Theme.Surface))
            {
                e.Graphics.FillRectangle(brush, e.ToolStripPanel.ClientRectangle);
            }
        }

        private class DarkColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Theme.SurfaceAlt;
            public override Color ImageMarginGradientBegin => Theme.SurfaceAlt;
            public override Color ImageMarginGradientMiddle => Theme.SurfaceAlt;
            public override Color ImageMarginGradientEnd => Theme.SurfaceAlt;
            public override Color MenuBorder => Theme.BorderStrong;
            public override Color MenuItemBorder => Theme.AccentDeep;
            public override Color MenuItemSelected => Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.22f);
            public override Color MenuItemSelectedGradientBegin => Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.22f);
            public override Color MenuItemSelectedGradientEnd => Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.22f);
            public override Color MenuItemPressedGradientBegin => Theme.Surface;
            public override Color MenuItemPressedGradientEnd => Theme.Surface;
            public override Color SeparatorDark => Theme.Border;
            public override Color SeparatorLight => Theme.Border;
            public override Color ButtonSelectedHighlight => Theme.Mix(Theme.Surface, Color.White, 0.07f);
            public override Color ButtonSelectedBorder => Theme.Border;
            public override Color ButtonPressedHighlight => Theme.Mix(Theme.Surface, Color.White, 0.06f);
            public override Color ButtonCheckedGradientBegin => Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.25f);
            public override Color ButtonCheckedGradientMiddle => Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.25f);
            public override Color ButtonCheckedGradientEnd => Theme.Mix(Theme.SurfaceAlt, Theme.Accent, 0.25f);
            public override Color CheckBackground => Theme.AccentDeep;
            public override Color CheckSelectedBackground => Theme.Accent;
            public override Color CheckPressedBackground => Theme.Accent;
            public override Color GripDark => Theme.Border;
            public override Color GripLight => Theme.Surface;
            public override Color ToolStripBorder => Theme.Border;
            public override Color ToolStripGradientBegin => Theme.Surface;
            public override Color ToolStripGradientMiddle => Theme.Surface;
            public override Color ToolStripGradientEnd => Theme.Surface;
            public override Color StatusStripGradientBegin => Theme.Window;
            public override Color StatusStripGradientEnd => Theme.Window;
        }
    }
}
