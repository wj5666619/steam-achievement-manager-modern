/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System.Drawing;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>深色下拉框：条目自绘深底浅字，选中行用主题强调色底色，行为与原生 ComboBox 一致。</summary>
    public class ThemedComboBox : ComboBox
    {
        public ThemedComboBox()
        {
            this.DropDownStyle = ComboBoxStyle.DropDownList;
            this.FlatStyle = FlatStyle.Flat;
            this.BackColor = Theme.ListBackground;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontSmall;
            this.DrawMode = DrawMode.OwnerDrawFixed;
            this.ItemHeight = 24;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0)
            {
                return;
            }

            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color background = selected ? Theme.RowSelected : Theme.ListBackground;

            using (var brush = new SolidBrush(background))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }

            string text = this.Items[e.Index]?.ToString() ?? string.Empty;
            var textRect = new Rectangle(
                e.Bounds.Left + 10,
                e.Bounds.Top,
                e.Bounds.Width - 16,
                e.Bounds.Height);

            TextRenderer.DrawText(
                e.Graphics,
                text,
                this.Font,
                textRect,
                selected ? Theme.Text : Theme.TextDim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
