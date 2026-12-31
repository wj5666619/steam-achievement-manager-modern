/* 仅用于生成界面预览截图（不参与发布）。 */

using System.Drawing;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Preview
{
    internal class PickerPreview : Form
    {
        private readonly ImageList _Logos = new ImageList();

        public PickerPreview()
        {
            this.Text = "Steam Achievement Manager " + Theme.TitleVersion + " | Pick a game... Any game...";
            this.ClientSize = new Size(1080, 610);
            this.BackColor = Theme.Window;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;
            this.DoubleBuffered = true;

            this._Logos.ColorDepth = ColorDepth.Depth24Bit;
            this._Logos.ImageSize = new Size(184, 69);

            var toolStrip = new ThemedToolStrip
            {
                Dock = DockStyle.Top,
                Height = 58,
                Padding = new Padding(14, 0, 14, 0),
            };

            toolStrip.Items.Add(new ToolStripButton
            {
                AutoSize = false,
                Size = new Size(146, 34),
                Margin = new Padding(2, 12, 2, 12),
                Padding = new Padding(10, 0, 14, 0),
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                TextAlign = ContentAlignment.MiddleCenter,
                Image = Glyphs.Create(Glyphs.Refresh, 16, Theme.TextDim),
                Text = "Refresh Games",
            });
            toolStrip.Items.Add(new ToolStripSeparator { Margin = new Padding(8, 12, 8, 12) });
            toolStrip.Items.Add(new ToolStripTextBox
            {
                BackColor = Theme.Field,
                BorderStyle = BorderStyle.None,
                ForeColor = Theme.Text,
                Size = new Size(160, 24),
                Margin = new Padding(4, 17, 2, 12),
            });
            toolStrip.Items.Add(new ToolStripButton
            {
                AutoSize = false,
                Size = new Size(112, 34),
                Margin = new Padding(2, 12, 2, 12),
                Padding = new Padding(10, 0, 12, 0),
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                TextAlign = ContentAlignment.MiddleCenter,
                Image = Glyphs.Create(Glyphs.Add, 16, Theme.TextDim),
                Text = "Add Game",
            });
            var chipNames = new[] { "All", "Pending", "Complete", "Favorites only" };
            var chipWidths = new[] { 86, 86, 86, 116 };
            for (int i = 0; i < chipNames.Length; i++)
            {
                toolStrip.Items.Insert(4 + i, new ChipToolStripButton
                {
                    AutoSize = false,
                    Size = new Size(chipWidths[i], 32),
                    Checked = i == 0,
                    Text = chipNames[i],
                });
            }
            toolStrip.Items.Add(new ToolStripSeparator { Margin = new Padding(8, 12, 8, 12) });
            toolStrip.Items.Add(new ToolStripTextBox
            {
                Alignment = ToolStripItemAlignment.Right,
                BackColor = Theme.SurfaceAlt,
                BorderStyle = BorderStyle.None,
                ForeColor = Theme.Text,
                Size = new Size(240, 24),
                Margin = new Padding(4, 17, 2, 12),
            });
            toolStrip.Items.Add(new ToolStripLabel("Filter")
            {
                Alignment = ToolStripItemAlignment.Right,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                Margin = new Padding(4, 12, 4, 12),
            });
            toolStrip.Items.Add(new ToolStripDropDownButton
            {
                Alignment = ToolStripItemAlignment.Right,
                AutoSize = false,
                Size = new Size(38, 34),
                Margin = new Padding(2, 12, 2, 12),
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                Image = Glyphs.Create(Glyphs.Filter, 16, Theme.TextDim),
                Text = "Game filtering",
                DropDownItems =
                {
                    new ToolStripMenuItem("Show &games") { Checked = true, CheckOnClick = true },
                    new ToolStripMenuItem("Show &demos") { CheckOnClick = true },
                    new ToolStripMenuItem("Show &mods") { CheckOnClick = true },
                    new ToolStripMenuItem("Show &junk") { CheckOnClick = true },
                },
            });

            var statusStrip = new ThemedStatusStrip
            {
                Dock = DockStyle.Bottom,
                Height = 30,
            };
            statusStrip.Items.Add(new ToolStripStatusLabel
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Displaying 8 games. Total 214 games.",
            });
            statusStrip.Items.Add(new ToolStripStatusLabel
            {
                Text = "Downloading 6 game icons...",
                Image = Glyphs.Create(Glyphs.Download, 14, Theme.Accent),
            });

            var list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Tile,
                TileSize = new Size(184, 69),
                LargeImageList = this._Logos,
                SmallImageList = this._Logos,
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.None,
                HideSelection = false,
                Font = Theme.FontBase,
                OwnerDraw = true,
            };
            list.DrawItem += (sender, e) => e.DrawDefault = true;

            this.Controls.Add(list);
            this.Controls.Add(statusStrip);
            this.Controls.Add(toolStrip);

            this.PopulateGames(list);
        }

        private void PopulateGames(ListView list)
        {
            var games = new[]
            {
                ("Portal 2", "#1B3B5F", "#2E7DB8"),
                ("Team Fortress 2", "#5F3B1B", "#B87A2E"),
                ("Half-Life 2", "#2B2B44", "#5C5CA8"),
                ("Left 4 Dead 2", "#3B1B22", "#B83A4A"),
                ("Counter-Strike 2", "#1B3F2E", "#2EA86A"),
                ("Dota 2", "#3B1B1B", "#B8482E"),
                ("Terraria", "#1B4A3F", "#2EA88E"),
                ("Hades", "#4A1B3F", "#A82E8E"),
            };

            foreach (var game in games)
            {
                this._Logos.Images.Add(Program.CreateCapsule(
                    game.Item1,
                    ColorTranslator.FromHtml(game.Item2),
                    ColorTranslator.FromHtml(game.Item3)));

                var item = new ListViewItem(game.Item1)
                {
                    ImageIndex = this._Logos.Images.Count - 1,
                };

                list.Items.Add(item);
            }
        }
    }
}
