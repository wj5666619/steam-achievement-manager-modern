/* 仅用于生成界面预览截图（不参与发布）。 */

using System;
using System.Drawing;
using System.Windows.Forms;
using SAM.UI;

namespace SAM.Preview
{
    internal class ManagerPreview : Form
    {
        private readonly ThemedTabControl _Tabs = new ThemedTabControl();
        private readonly AchievementListView _List = new AchievementListView();
        private readonly ThemedDataGridView _Grid = new ThemedDataGridView();
        private readonly ImageList _Icons = new ImageList();

        public ManagerPreview(bool statisticsTab)
        {
            this.Text = "Steam Achievement Manager " + Theme.TitleVersion + " | Portal 2";
            this.ClientSize = new Size(1040, 680);
            this.BackColor = Theme.Window;
            this.ForeColor = Theme.Text;
            this.Font = Theme.FontBase;
            this.DoubleBuffered = true;

            this._Icons.ColorDepth = ColorDepth.Depth24Bit;
            this._Icons.ImageSize = new Size(64, 64);

            var mainToolStrip = new ThemedToolStrip
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(14, 0, 14, 0),
            };
            mainToolStrip.Items.Add(TextButton("Refresh", Glyphs.Refresh, Theme.TextDim, 106));
            mainToolStrip.Items.Add(TextButton("Reset", Glyphs.Reset, Theme.TextDim, 92));

            var store = new AccentToolStripButton
            {
                Alignment = ToolStripItemAlignment.Right,
                AutoSize = false,
                Size = new Size(158, 34),
                Margin = new Padding(2, 11, 0, 11),
                Padding = new Padding(14, 0, 16, 0),
                Text = "Commit Changes",
                TextAlign = ContentAlignment.MiddleCenter,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                Image = Glyphs.Create(Glyphs.Save, 16, Theme.AccentText),
            };
            mainToolStrip.Items.Add(store);

            var statusStrip = new ThemedStatusStrip
            {
                Dock = DockStyle.Bottom,
                Height = 30,
            };
            var gameStatus = new ToolStripStatusLabel
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Retrieved 12 achievements and 9 statistics.",
            };
            var bulk = new ToolStripStatusLabel
            {
                ForeColor = Theme.TextDim,
                Text = "Unlocked: 9 checked, 3 protected skipped",
            };
            var download = new ToolStripStatusLabel
            {
                Text = "Downloading 3 icons...",
                Image = Glyphs.Create(Glyphs.Download, 14, Theme.Accent),
            };
            statusStrip.Items.Add(gameStatus);
            statusStrip.Items.Add(bulk);
            statusStrip.Items.Add(download);

            var overviewBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = Theme.Surface,
                Padding = new Padding(16, 10, 16, 10),
            };
            var title = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Theme.Text,
                Font = Theme.FontStrong,
                Location = new Point(16, 10),
                Size = new Size(620, 24),
                Text = "Portal 2",
            };
            var sub = new Label
            {
                AutoSize = false,
                BackColor = Color.Transparent,
                ForeColor = Theme.TextDim,
                Font = Theme.FontSmall,
                Location = new Point(16, 34),
                Size = new Size(620, 18),
                Text = "Achievements 3/12 (25%) · Stats 9 · 3 pending",
            };
            var meter = new Panel { Dock = DockStyle.Right, Width = 200, BackColor = Color.Transparent };
            meter.Paint += (s, ev) =>
            {
                var g = ev.Graphics;
                var r = meter.ClientRectangle;
                var bar = new Rectangle(0, (r.Height - 10) / 2, r.Width, 10);
                Theme.FillRounded(g, bar, 5, Theme.Mix(Theme.Surface, Color.White, 0.06f));
                var fill = new Rectangle(bar.X, bar.Y, (int)(bar.Width * 0.25), bar.Height);
                Theme.FillRounded(g, fill, 5, Theme.Accent);
                TextRenderer.DrawText(g, "25%", Theme.FontSmallStrong,
                    new Rectangle(bar.Right - 56, 0, 50, r.Height), Theme.TextDim,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            };
            overviewBar.Controls.Add(title);
            overviewBar.Controls.Add(sub);
            overviewBar.Controls.Add(meter);

            this._Tabs.Dock = DockStyle.Fill;
            this._Tabs.ItemSize = new Size(132, 42);

            this._Tabs.Controls.Add(this.BuildAchievementsPage());
            this._Tabs.Controls.Add(this.BuildStatisticsPage());

            this.Controls.Add(this._Tabs);
            this.Controls.Add(statusStrip);
            this.Controls.Add(overviewBar);
            this.Controls.Add(mainToolStrip);

            this._Tabs.SelectedIndex = statisticsTab ? 1 : 0;

            this.PopulateAchievements();
        }

        private static ToolStripButton TextButton(string text, int glyph, Color color, int width)
        {
            return new ToolStripButton
            {
                AutoSize = false,
                Size = new Size(width, 34),
                Margin = new Padding(2, 11, 2, 11),
                Padding = new Padding(10, 0, 12, 0),
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                TextAlign = ContentAlignment.MiddleCenter,
                Image = Glyphs.Create(glyph, 16, color),
                Text = text,
            };
        }

        private TabPage BuildAchievementsPage()
        {
            var page = new TabPage("Achievements")
            {
                BackColor = Theme.Surface,
                Padding = new Padding(0),
            };

            var toolStrip = new ThemedToolStrip
            {
                Dock = DockStyle.Top,
                Height = 54,
                Padding = new Padding(14, 0, 14, 0),
            };

            toolStrip.Items.Add(ToolChipButton("Lock", Glyphs.Lock, Theme.TextDim, 78));
            toolStrip.Items.Add(ToolChipButton("Invert", Glyphs.Invert, Theme.TextDim, 84));
            toolStrip.Items.Add(ToolChipButton("Unlock", Glyphs.Unlock, Theme.Accent, 96));
            toolStrip.Items.Add(new ToolStripSeparator { Margin = new Padding(6, 10, 6, 10) });
            toolStrip.Items.Add(new AccentToolStripButton
            {
                AutoSize = false,
                Size = new Size(152, 32),
                Margin = new Padding(2, 11, 2, 11),
                Padding = new Padding(12, 0, 14, 0),
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                TextAlign = ContentAlignment.MiddleCenter,
                Image = Glyphs.Create(Glyphs.Flash, 16, Theme.AccentText),
                Text = "Unlock && Save",
            });
            toolStrip.Items.Add(new ToolStripSeparator { Margin = new Padding(6, 10, 6, 10) });
            toolStrip.Items.Add(new ToolStripLabel("Show")
            {
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                Margin = new Padding(4, 11, 4, 11),
            });
            toolStrip.Items.Add(Chip("locked", 68, false));
            toolStrip.Items.Add(Chip("unlocked", 80, false));
            toolStrip.Items.Add(Chip("hidden", 80, false));
            toolStrip.Items.Add(Chip("edited", 80, false));
            toolStrip.Items.Add(new ToolStripSeparator { Margin = new Padding(6, 10, 6, 10) });
            toolStrip.Items.Add(new ToolStripTextBox
            {
                Alignment = ToolStripItemAlignment.Right,
                BackColor = Theme.SurfaceAlt,
                BorderStyle = BorderStyle.None,
                ForeColor = Theme.Text,
                Size = new Size(210, 24),
                Margin = new Padding(4, 15, 2, 11),
            });
            toolStrip.Items.Add(new ToolStripLabel("Filter")
            {
                Alignment = ToolStripItemAlignment.Right,
                Font = Theme.FontSmall,
                ForeColor = Theme.TextMuted,
                Margin = new Padding(4, 11, 4, 11),
            });

            this._List.Dock = DockStyle.Fill;
            this._List.SmallImageList = this._Icons;
            this._List.LargeImageList = this._Icons;
            this._List.Columns.Add("Name", 300);
            this._List.Columns.Add("Description", 460);
            this._List.Columns.Add("Unlock Time", 190);

            page.Controls.Add(this._List);
            page.Controls.Add(toolStrip);
            return page;
        }

        private static ToolStripButton ToolChipButton(string text, int glyph, Color color, int width)
        {
            return new ToolStripButton
            {
                AutoSize = false,
                Size = new Size(width, 32),
                Margin = new Padding(2, 11, 2, 11),
                Padding = new Padding(10, 0, 12, 0),
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                TextAlign = ContentAlignment.MiddleCenter,
                Image = Glyphs.Create(glyph, 16, color),
                Text = text,
            };
        }

        private static ChipToolStripButton Chip(string text, int width, bool isChecked)
        {
            return new ChipToolStripButton
            {
                Size = new Size(width, 32),
                Padding = new Padding(12, 0, 12, 0),
                Text = text,
                Checked = isChecked,
            };
        }

        private TabPage BuildStatisticsPage()
        {
            var page = new TabPage("Statistics")
            {
                BackColor = Theme.Surface,
                Padding = new Padding(0),
            };

            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Surface,
                Padding = new Padding(16, 14, 16, 8),
            };

            var checkbox = new ThemedCheckBox
            {
                AutoSize = false,
                Dock = DockStyle.Bottom,
                Height = 38,
                ForeColor = Theme.TextDim,
                BackColor = Color.Transparent,
                Text = "I understand by modifying the values of stats, I may screw things up and can't blame anyone but myself.",
            };

            this._Grid.Dock = DockStyle.Fill;
            this._Grid.Columns.Add("name", "Name");
            this._Grid.Columns[0].Width = 300;
            this._Grid.Columns.Add("value", "Value");
            this._Grid.Columns[1].Width = 120;
            this._Grid.Columns.Add("extra", "Extra");
            this._Grid.Columns[2].Width = 420;

            this._Grid.Rows.Add("Stat.TotalKills", "1284", "");
            this._Grid.Rows.Add("Stat.Accuracy", "37.54", "");
            this._Grid.Rows.Add("Stat.PortalsPlaced", "612", "IncrementOnly");
            this._Grid.Rows.Add("Stat.LongestFall", "48.2", "IncrementOnly, Protected");
            this._Grid.Rows.Add("Stat.ChambersCompleted", "19", "");
            this._Grid.Rows.Add("Stat.GelsSplattered", "88", "");
            this._Grid.Rows.Add("Stat.TimePlayed", "14.6", "IncrementOnly");
            this._Grid.Rows.Add("Stat.CoOpCourses", "4", "Protected");
            this._Grid.Rows.Add("Stat.StepsTaken", "51204", "IncrementOnly");
            this._Grid.Rows.Add("Stat.Deaths", "23", "");

            panel.Controls.Add(this._Grid);
            panel.Controls.Add(checkbox);
            page.Controls.Add(panel);
            return page;
        }

        private void PopulateAchievements()
        {
            var blank = new Bitmap(64, 64);
            this._Icons.Images.Add("Blank", blank);

            var rows = new[]
            {
                ("Wake Up and Smell the Ashes", "Complete the first test chamber.", "2024-03-11 21:04:12", true, false, "#7B5CFF"),
                ("Portal Proficiency", "Solve a chamber without stepping on the floor.", "2024-03-12 09:31:55", true, false, "#3FA9F5"),
                ("Lunacy", "Reach the moon.", "2024-03-14 18:02:40", true, false, "#F5A623"),
                ("Still Alive", "Escape the facility.", "2024-03-14 19:22:08", true, false, "#4FD07E"),
                ("Triple Threat", "Complete all co-op courses with a partner.", "", false, false, "#E05B57"),
                ("Speedrun", "Finish the game in under two hours.", "", false, false, "#B45BFF"),
                ("Silent Partner", "Never speak during a co-op session.", "", false, true, "#2FBF9B"),
                ("Cooperative Achievement", "Finish a course without dying.", "", false, false, "#C56BFF"),
                ("Rock Portal Scissors", "Win a game of rock portal scissors.", "", false, false, "#5B8DEF"),
                ("Narbacular Drop", "Land on a companion cube from a great height.", "", false, false, "#FF8A5B"),
                ("Air Show", "Perform 20 aerial flings.", "2024-02-02 11:11:11", true, false, "#4AA3F0"),
                ("Smash TV", "Break 11 monitors in one playthrough.", "", false, false, "#7ED321"),
            };

            foreach (var row in rows)
            {
                var accent = ColorTranslator.FromHtml(row.Item6);
                var item = new ListViewItem(row.Item1)
                {
                    Checked = row.Item4,
                    BackColor = row.Item5 ? Color.FromArgb(64, 0, 0) : Color.Black,
                };

                item.SubItems.Add(row.Item2);
                item.SubItems.Add(row.Item3);

                this._Icons.Images.Add(Program.CreateBadgeIcon(accent, row.Item4 == false));
                item.ImageIndex = this._Icons.Images.Count - 1;

                this._List.Items.Add(item);
            }
        }
    }
}
