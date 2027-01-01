/* Steam Achievement Manager — 库总量统计页（8.22.0 新增）
 *
 * 纯本地读取扫描快照（library-cache.json）与 localconfig.vdf 游玩时长，
 * 汇总整库指标、逐款明细，并画一张近一年的解锁活动热力图。
 * 数据口径见 LibraryStats；不连 Steam。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class StatsOverviewForm : Form
    {
        private readonly ThemedDataGridView _grid;
        private readonly Label _status;
        private readonly HeatmapPanel _heatmap;
        private readonly Label[] _cardValues;
        private LibrarySummary _summary;
        private readonly LibrarySummary _previewSummary;

        public StatsOverviewForm()
            : this(null)
        {
        }

        internal StatsOverviewForm(LibrarySummary previewSummary)
        {
            var form = ToolKit.Form(Lang.T("tools.stats.title"), 820, 600);

            Text = form.Text;
            ClientSize = form.ClientSize;
            BackColor = form.BackColor;
            ForeColor = form.ForeColor;
            Font = form.Font;
            FormBorderStyle = form.FormBorderStyle;
            MaximizeBox = form.MaximizeBox;
            MinimizeBox = form.MinimizeBox;
            StartPosition = form.StartPosition;
            ShowInTaskbar = form.ShowInTaskbar;
            Icon = form.Icon;
            Theme.EnableDarkFrame(this);

            Controls.Add(ToolKit.Label(Lang.T("tools.stats.subtitle"), 20, 14, 780, 18, true));

            // —— 指标卡行 ——
            string[] cardKeys =
            {
                "tools.stats.cardGames",
                "tools.stats.cardWithStats",
                "tools.stats.cardUnlocked",
                "tools.stats.cardAverage",
                "tools.stats.cardPerfect",
                "tools.stats.cardPlaytime",
            };
            _cardValues = new Label[cardKeys.Length];
            for (int i = 0; i < cardKeys.Length; i++)
            {
                int x = 20 + i * 132;
                var card = new Panel
                {
                    Bounds = new Rectangle(x, 40, 118, 76),
                    BackColor = Theme.Surface,
                    Padding = new Padding(10, 12, 10, 10),
                };
                card.Paint += (sender, e) =>
                    Theme.DrawRounded(e.Graphics, new Rectangle(0, 0, 117, 75), Theme.RadiusMd, Theme.Border);

                var value = new Label
                {
                    Bounds = new Rectangle(10, 10, 98, 30),
                    AutoSize = false,
                    BackColor = Color.Transparent,
                    ForeColor = Theme.Text,
                    Font = Theme.FontTitle,
                    Text = "—",
                };
                var caption = new Label
                {
                    Bounds = new Rectangle(10, 42, 98, 26),
                    AutoSize = false,
                    BackColor = Color.Transparent,
                    ForeColor = Theme.TextDim,
                    Font = Theme.FontSmall,
                    Text = Lang.T(cardKeys[i]),
                };
                card.Controls.Add(value);
                card.Controls.Add(caption);
                _cardValues[i] = value;
                Controls.Add(card);
            }

            // —— 热力图 ——
            Controls.Add(ToolKit.Label(Lang.T("tools.stats.heatmapTitle"), 20, 126, 300, 18, true));
            _heatmap = new HeatmapPanel
            {
                Bounds = new Rectangle(20, 148, 780, 124),
            };
            Controls.Add(_heatmap);

            // —— 明细表 ——
            _grid = ToolKit.Grid(20, 286, 780, 228);
            ToolKit.Columns(
                _grid,
                ("name", Lang.T("tools.stats.colName"), 34),
                ("appid", Lang.T("tools.stats.colAppId"), 12),
                ("progress", Lang.T("tools.stats.colProgress"), 16),
                ("percent", Lang.T("tools.stats.colPercent"), 15),
                ("state", Lang.T("tools.stats.colState"), 14),
                ("hours", Lang.T("tools.stats.colHours"), 11),
                ("recent", Lang.T("tools.stats.colRecent"), 15));
            Controls.Add(_grid);

            _status = ToolKit.Label("", 20, 522, 780, 18, true);
            Controls.Add(_status);

            var exportCsv = ToolKit.Button(Lang.T("tools.stats.exportCsv"), 20, 548, 150, 36);
            exportCsv.Click += (sender, e) => Export("csv");
            Controls.Add(exportCsv);

            var exportMd = ToolKit.Button(Lang.T("tools.stats.exportMd"), 180, 548, 160, 36);
            exportMd.Click += (sender, e) => Export("md");
            Controls.Add(exportMd);

            var refresh = ToolKit.Button(Lang.T("common.refresh"), 350, 548, 100, 36);
            refresh.Click += (sender, e) => Reload();
            Controls.Add(refresh);

            var close = ToolKit.Button(Lang.T("idle.close"), 700, 548, 100, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            _previewSummary = previewSummary;
            if (_previewSummary != null)
            {
                Populate(_previewSummary);
            }
            else
            {
                Load += (sender, e) => Reload();
            }
        }

        private void Reload()
        {
            string steamPath = SteamLibrary.GetInstallPath();
            Dictionary<uint, PlayRecord> play = null;
            try
            {
                play = SteamPlayInfo.Load(steamPath);
            }
            catch (Exception)
            {
                play = new Dictionary<uint, PlayRecord>();
            }

            Dictionary<uint, LibraryEntry> cache;
            try
            {
                cache = ScanCache.Load();
            }
            catch (Exception)
            {
                cache = new Dictionary<uint, LibraryEntry>();
            }

            Populate(LibraryStats.Summarize(cache.Values, play));
        }

        private void Populate(LibrarySummary summary)
        {
            _summary = summary;

            _cardValues[0].Text = _summary.TotalGames.ToString(CultureInfo.CurrentCulture);
            _cardValues[1].Text = _summary.GamesWithStats.ToString(CultureInfo.CurrentCulture);
            _cardValues[2].Text = _summary.UnlockedAchievements.ToString(CultureInfo.CurrentCulture);
            _cardValues[3].Text = _summary.AveragePercent.ToString("0.0", CultureInfo.CurrentCulture) + "%";
            _cardValues[4].Text = _summary.PerfectGames.ToString(CultureInfo.CurrentCulture);
            _cardValues[5].Text = (_summary.TotalPlayMinutes / 60.0).ToString("0.0", CultureInfo.CurrentCulture) + " h";

            _grid.Rows.Clear();
            foreach (LibraryGameRow row in _summary.Rows)
            {
                string progress = row.Total > 0
                    ? row.Unlocked + "/" + row.Total
                    : "—";
                string percent = row.Completion < 0 ? "—" : row.Completion.ToString("0.0", CultureInfo.CurrentCulture) + "%";
                string state;
                if (row.Total > 0 && row.Unlocked >= row.Total)
                {
                    state = Lang.T("tools.stats.stateComplete");
                }
                else if (row.HasStats == false)
                {
                    state = Lang.T("tools.stats.stateNoStats");
                }
                else
                {
                    state = Lang.T("tools.stats.statePending");
                }

                string hours = row.PlayMinutes > 0 ? row.Hours.ToString("0.0", CultureInfo.CurrentCulture) : "—";
                string recent = row.LastPlayed > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(row.LastPlayed).LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.CurrentCulture)
                    : "—";

                _grid.Rows.Add(row.DisplayName, row.AppId.ToString(CultureInfo.InvariantCulture), progress, percent, state, hours, recent);
            }

            _heatmap.History = CompletionHistory.Load();
            _heatmap.Invalidate();

            _status.Text = Lang.T("tools.stats.summary", _summary.TotalGames, _summary.UnlockedAchievements, _summary.TotalAchievements);
        }

        private void Export(string format)
        {
            if (_summary == null || _summary.Rows.Count == 0)
            {
                _status.Text = Lang.T("tools.stats.exportNone");
                return;
            }

            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string baseName = Path.Combine(AppContext.BaseDirectory, "stats-" + stamp);

                if (format == "csv")
                {
                    var csv = new StringBuilder("appId,name,unlocked,total,percent,state,hours,lastPlayed\n");
                    foreach (LibraryGameRow row in _summary.Rows)
                    {
                        csv.Append(row.AppId).Append(',')
                            .Append(Quote(row.DisplayName)).Append(',')
                            .Append(row.Unlocked).Append(',')
                            .Append(row.Total).Append(',')
                            .Append(row.Completion < 0 ? "" : row.Completion.ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                            .Append(row.HasStats ? "stats" : "no-stats").Append(',')
                            .Append(row.PlayMinutes > 0 ? row.Hours.ToString("0.0", CultureInfo.InvariantCulture) : "").Append(',')
                            .Append(row.LastPlayed > 0 ? row.LastPlayed.ToString(CultureInfo.InvariantCulture) : "").Append('\n');
                    }

                    File.WriteAllText(baseName + ".csv", csv.ToString(), new UTF8Encoding(true));
                    _status.Text = Lang.T("tools.stats.exported", Path.GetFileName(baseName + ".csv"));
                }
                else
                {
                    var md = new StringBuilder();
                    md.AppendLine("# Steam Achievement Manager · 库统计");
                    md.AppendLine();
                    md.AppendLine("- 版本：" + Theme.TitleVersion);
                    md.AppendLine("- 时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                    md.AppendLine("- 游戏数：" + _summary.TotalGames);
                    md.AppendLine("- 已解锁成就：" + _summary.UnlockedAchievements + " / " + _summary.TotalAchievements);
                    md.AppendLine("- 平均完成度：" + _summary.AveragePercent.ToString("0.0", CultureInfo.CurrentCulture) + "%");
                    md.AppendLine("- 完美游戏：" + _summary.PerfectGames);
                    md.AppendLine("- 总时长：" + (_summary.TotalPlayMinutes / 60.0).ToString("0.0", CultureInfo.CurrentCulture) + " h");
                    md.AppendLine();
                    md.AppendLine("| 游戏 | AppID | 进度 | 完成度 | 时长 |");
                    md.AppendLine("| --- | --- | --- | --- | --- |");
                    foreach (LibraryGameRow row in _summary.Rows)
                    {
                        md.Append("| ").Append(Escape(row.DisplayName)).Append(" | ")
                            .Append(row.AppId).Append(" | ")
                            .Append(row.Total > 0 ? row.Unlocked + "/" + row.Total : "—").Append(" | ")
                            .Append(row.Completion < 0 ? "—" : row.Completion.ToString("0.0", CultureInfo.CurrentCulture) + "%").Append(" | ")
                            .Append(row.PlayMinutes > 0 ? row.Hours.ToString("0.0", CultureInfo.CurrentCulture) + " h" : "—").AppendLine(" |");
                    }

                    File.WriteAllText(baseName + ".md", md.ToString(), new UTF8Encoding(false));
                    _status.Text = Lang.T("tools.stats.exported", Path.GetFileName(baseName + ".md"));
                }
            }
            catch (Exception e)
            {
                _status.Text = e.Message;
            }
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
        }

        private static string Escape(string value)
        {
            return (value ?? "").Replace("|", "\\|");
        }

        /// <summary>近一年解锁活动热力图：格子颜色深浅按当天相对上次记录的解锁增量。</summary>
        private sealed class HeatmapPanel : Panel
        {
            private List<HistoryPoint> _history = new();
            private Dictionary<string, int> _increments;
            private bool _dirty = true;

            public List<HistoryPoint> History
            {
                get => _history;
                set
                {
                    _history = value ?? new();
                    _dirty = true;
                }
            }

            public HeatmapPanel()
            {
                DoubleBuffered = true;
                BackColor = Theme.ListBackground;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;

                if (_dirty)
                {
                    _increments = BuildDayIncrements();
                    _dirty = false;
                }

                var days = _increments;
                if (days.Count == 0)
                {
                    using var font = new Font("Segoe UI", 8.25f);
                    g.DrawString(Lang.T("tools.stats.heatmapEmpty"), font, new SolidBrush(Theme.TextMuted), 12, 12);
                    return;
                }

                const int cell = 13;
                const int gap = 3;
                int max = Math.Max(1, days.Values.Max());

                // 以最近一天为右端，按周（7 天）成列排布
                DateTime today = DateTime.Now.Date;
                int weeks = (Width - 24) / (cell + gap);
                int right = Width - 12;

                for (int w = 0; w < weeks; w++)
                {
                    int x = right - (w + 1) * (cell + gap);
                    for (int d = 0; d < 7; d++)
                    {
                        DateTime day = today.AddDays(-(w * 7 + d));
                        string key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        int increment = days.TryGetValue(key, out int value) ? value : 0;

                        var rect = new Rectangle(x, 12 + d * (cell + gap), cell, cell);
                        Color color = Theme.Mix(Theme.ListBackground, Theme.Accent, increment == 0 ? 0 : 0.18f + 0.72f * increment / max);
                        using (var brush = new SolidBrush(color))
                        {
                            g.FillRectangle(brush, rect);
                        }
                    }
                }
            }

            /// <summary>相邻历史点的解锁增量（非负），按日期归档。</summary>
            private Dictionary<string, int> BuildDayIncrements()
            {
                var result = new Dictionary<string, int>(StringComparer.Ordinal);
                if (History == null || History.Count == 0)
                {
                    return result;
                }

                List<HistoryPoint> ordered = History
                    .OrderBy(point => point.Day, StringComparer.Ordinal)
                    .ToList();

                int previous = 0;
                foreach (HistoryPoint point in ordered)
                {
                    int increment = Math.Max(0, point.Unlocked - previous);
                    if (increment > 0)
                    {
                        result[point.Day] = increment;
                    }

                    previous = point.Unlocked;
                }

                return result;
            }
        }
    }
}
