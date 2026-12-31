/* Steam Achievement Manager — 库总量统计聚合（8.22.0 新增）
 *
 * 纯本地计算：输入扫描落盘的快照（LibraryEntry）+ localconfig.vdf 游玩时长（PlayRecord），
 * 汇总出整库总量指标与逐款明细。不连 Steam、不碰界面，方便单测钉住口径。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SAM.UI
{
    /// <summary>明细表一行：一款游戏的进度、时长与归属。</summary>
    public sealed class LibraryGameRow
    {
        public uint AppId { get; set; }

        public string Name { get; set; }

        public int Unlocked { get; set; }

        public int Total { get; set; }

        public bool HasStats { get; set; }

        public bool Completed { get; set; }

        public bool Shared { get; set; }

        public int PlayMinutes { get; set; }

        public long LastPlayed { get; set; }

        /// <summary>完成度百分比；进度未知（Total=0）返回 -1。</summary>
        public double Completion => this.Total <= 0 ? -1 : 100.0 * this.Unlocked / this.Total;

        /// <summary>累计游玩小时。</summary>
        public double Hours => this.PlayMinutes / 60.0;

        public string DisplayName =>
            string.IsNullOrWhiteSpace(this.Name) ? this.AppId.ToString(CultureInfo.InvariantCulture) : this.Name;
    }

    /// <summary>整库汇总指标。</summary>
    public sealed class LibrarySummary
    {
        public int TotalGames { get; set; }

        public int GamesWithStats { get; set; }

        public int UnlockedAchievements { get; set; }

        public int TotalAchievements { get; set; }

        /// <summary>有成就款的算术平均完成度（0–100）；没有任何有成就款时为 0。</summary>
        public double AveragePercent { get; set; }

        public int PerfectGames { get; set; }

        public int SharedGames { get; set; }

        public long TotalPlayMinutes { get; set; }

        public List<LibraryGameRow> Rows { get; set; } = new();
    }

    public static class LibraryStats
    {
        /// <summary>把快照与游玩记录合并成汇总；play 传 null 等价于空表。</summary>
        public static LibrarySummary Summarize(IEnumerable<LibraryEntry> entries, Dictionary<uint, PlayRecord> play = null)
        {
            var summary = new LibrarySummary();
            var rows = new List<LibraryGameRow>();

            if (entries == null)
            {
                summary.Rows = rows;
                return summary;
            }

            double percentSum = 0;
            int percentCount = 0;

            foreach (LibraryEntry entry in entries)
            {
                if (entry == null)
                {
                    continue;
                }

                var row = new LibraryGameRow
                {
                    AppId = entry.AppId,
                    Name = entry.Name,
                    Unlocked = Math.Max(0, entry.Unlocked),
                    Total = Math.Max(0, entry.Total),
                    HasStats = entry.HasStats,
                    Completed = entry.Completed,
                    Shared = entry.Shared,
                };

                if (play != null && play.TryGetValue(entry.AppId, out PlayRecord record) == true && record != null)
                {
                    row.PlayMinutes = Math.Max(0, record.Minutes);
                    row.LastPlayed = Math.Max(0, record.LastPlayed);
                }

                rows.Add(row);

                summary.TotalGames++;
                summary.UnlockedAchievements += row.Unlocked;
                summary.TotalAchievements += row.Total;

                if (row.Total > 0 || row.HasStats == true)
                {
                    summary.GamesWithStats++;
                }

                if (row.Total > 0)
                {
                    percentSum += 100.0 * row.Unlocked / row.Total;
                    percentCount++;

                    if (row.Unlocked >= row.Total)
                    {
                        summary.PerfectGames++;
                    }
                }

                if (row.Shared == true)
                {
                    summary.SharedGames++;
                }

                summary.TotalPlayMinutes += row.PlayMinutes;
            }

            summary.AveragePercent = percentCount > 0
                ? Math.Round(percentSum / percentCount, 2)
                : 0;

            summary.Rows = rows
                .OrderByDescending(row => row.Completion < 0 ? -1 : row.Completion)
                .ThenBy(row => row.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return summary;
        }
    }
}
