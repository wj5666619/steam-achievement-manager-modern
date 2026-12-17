/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>深色统计表格：只重画外观与列宽自适应，API 与 DataGridView 完全一致。</summary>
    public class ThemedDataGridView : DataGridView
    {
        private bool _Adjusting;

        public ThemedDataGridView()
        {
            this.DoubleBuffered = true;
            this.BackgroundColor = Theme.Surface;
            this.BorderStyle = BorderStyle.None;
            this.GridColor = Theme.Border;
            this.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            this.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            this.RowHeadersVisible = false;
            this.EnableHeadersVisualStyles = false;
            this.AllowUserToResizeRows = false;
            this.ColumnHeadersHeight = 40;
            this.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            this.RowTemplate.Height = 32;
            this.Font = Theme.FontBase;

            var header = this.ColumnHeadersDefaultCellStyle;
            header.BackColor = Theme.SurfaceAlt;
            header.ForeColor = Theme.TextDim;
            header.Font = Theme.FontSmallStrong;
            header.SelectionBackColor = Theme.SurfaceAlt;
            header.SelectionForeColor = Theme.TextMuted;
            header.Padding = new Padding(12, 0, 0, 0);
            header.Alignment = DataGridViewContentAlignment.MiddleLeft;

            var cell = this.DefaultCellStyle;
            cell.BackColor = Theme.ListBackground;
            cell.ForeColor = Theme.Text;
            cell.SelectionBackColor = Theme.RowSelected;
            cell.SelectionForeColor = Theme.Text;
            cell.Font = Theme.FontBase;
            cell.Padding = new Padding(12, 0, 0, 0);

            var alternate = this.AlternatingRowsDefaultCellStyle;
            alternate.BackColor = Theme.RowEven;
            alternate.SelectionBackColor = Theme.RowSelected;
            alternate.SelectionForeColor = Theme.Text;
            alternate.Padding = new Padding(12, 0, 0, 0);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.UseDarkScrollBars(this);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            this.StretchLastColumn();
        }

        protected override void OnColumnAdded(DataGridViewColumnEventArgs e)
        {
            base.OnColumnAdded(e);
            this.StretchLastColumn();
        }

        private void StretchLastColumn()
        {
            if (this._Adjusting == true || this.Columns.Count == 0)
            {
                return;
            }

            this._Adjusting = true;
            try
            {
                int used = 0;
                for (int i = 0; i < this.Columns.Count - 1; i++)
                {
                    used += this.Columns[i].Width;
                }

                int remaining = this.ClientSize.Width - used - 2;
                if (remaining > 120)
                {
                    var last = this.Columns[this.Columns.Count - 1];
                    if (last.Width != remaining)
                    {
                        last.Width = remaining;
                    }
                }
            }
            finally
            {
                this._Adjusting = false;
            }
        }

    }
}
