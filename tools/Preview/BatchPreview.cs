/* 仅用于生成批量解锁界面预览截图（不参与发布、不依赖 Steam）。 */

using System.Drawing;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Preview
{
    /// <summary>全库一键解锁窗口的新令牌预览，供官网截图墙使用。</summary>
    internal class BatchPreview : Form
    {
        private readonly ThemedDataGridView _grid = new ThemedDataGridView();

        public BatchPreview()
        {
            this.Text = "Steam Achievement Manager " + Theme.TitleVersion + " · 全库一键解锁";
            this.ClientSize = new Size(720, 566);
            this.BackColor = Theme.Window;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;
            this.DoubleBuffered = true;

            var title = new Label
            {
                Bounds = new Rectangle(24, 18, 440, 26),
                Font = Theme.FontTitle,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Text = "全库一键解锁",
            };
            var subtitle = new Label
            {
                Bounds = new Rectangle(24, 46, 560, 34),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = "逐款解锁 Steam 允许的成就；受保护、没有数据的自动跳过，8 路并发跑完整库。",
            };
            var language = new RoundedButton
            {
                Bounds = new Rectangle(600, 20, 96, 28),
                Ghost = true,
                CornerRadius = 6,
                Font = Theme.FontSmall,
                Glyph = Glyphs.Create(Glyphs.Globe, 14, Theme.TextDim),
                GlyphSize = 14,
                Text = "简体中文",
            };

            var counts = new Label
            {
                Bounds = new Rectangle(24, 82, 672, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = "库内 8 款 · 有成就 6 款 · 待处理 4 款 · 已全解锁 2 款",
            };

            this._grid.Bounds = new Rectangle(24, 116, 672, 260);
            this._grid.AllowUserToAddRows = false;
            this._grid.AllowUserToDeleteRows = false;
            this._grid.RowHeadersVisible = false;
            this._grid.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this._grid.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this._grid.Columns.Add("name", "游戏");
            this._grid.Columns.Add("result", "结果");

            var rows = new (string name, string result, Color color)[]
            {
                ("示例游戏 A", "解锁 12 项", Theme.Success),
                ("示例游戏 B", "受保护，已跳过", Theme.Warning),
                ("示例游戏 C", "解锁 5 项", Theme.Success),
                ("示例游戏 D", "失败：exit 1", Theme.Danger),
                ("示例游戏 E", "解锁 21 项", Theme.Success),
                ("示例游戏 F", "没有成就数据，已跳过", Theme.TextMuted),
                ("示例游戏 G", "解锁 3 项", Theme.Success),
                ("示例游戏 H", "解锁 8 项", Theme.Success),
            };
            foreach (var row in rows)
            {
                int index = this._grid.Rows.Add(row.name, row.result);
                this._grid.Rows[index].Cells[1].Style.ForeColor = row.color;
            }

            var summary = new Label
            {
                Bounds = new Rectangle(24, 392, 400, 20),
                Font = Theme.FontSmall,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = "完成：6 款解锁 · 1 跳过 · 1 失败 · 共 65 项",
            };

            var quickOnly = new ThemedCheckBox
            {
                Bounds = new Rectangle(240, 394, 148, 20),
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = "只扫有成就的",
            };
            var incremental = new ThemedCheckBox
            {
                Bounds = new Rectangle(394, 394, 158, 20),
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = "跳过已知无成就",
                Checked = true,
            };

            var start = new RoundedButton
            {
                Bounds = new Rectangle(24, 432, 168, 42),
                Accent = true,
                CornerRadius = 9,
                Font = Theme.FontStrong,
                Glyph = Glyphs.Create(Glyphs.Flash, 18, Theme.AccentText),
                GlyphSize = 18,
                Text = "开始解锁",
            };
            var stop = GhostButton(200, 432, 96, 42, "停止", false);
            var retry = GhostButton(304, 432, 132, 42, "只重试失败", false);
            var report = GhostButton(444, 432, 124, 42, "打开报告", false);
            var rescan = GhostButton(572, 432, 124, 42, "重新扫描", true);
            var restore = GhostButton(24, 486, 168, 42, "撤销本次解锁", false);
            var close = GhostButton(560, 486, 136, 42, "关闭", true);

            this.Controls.AddRange(new Control[]
            {
                title, subtitle, language, counts, this._grid, summary, quickOnly, incremental,
                start, stop, retry, report, rescan, restore, close,
            });
        }

        private static RoundedButton GhostButton(int x, int y, int w, int h, string text, bool enabled)
        {
            return new RoundedButton
            {
                Bounds = new Rectangle(x, y, w, h),
                Ghost = true,
                CornerRadius = 9,
                Font = Theme.FontSmall,
                Text = text,
                Enabled = enabled,
            };
        }
    }
}
