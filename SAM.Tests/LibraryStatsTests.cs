// Steam Achievement Manager — 库总量统计聚合单测：不连 Steam、不联网、不建窗口。

using System.Collections.Generic;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    public class LibraryStatsTests
    {
        private static LibraryEntry Entry(uint id, string name, int unlocked, int total, bool hasStats = true, bool completed = false, bool shared = false)
        {
            return new LibraryEntry
            {
                AppId = id,
                Name = name,
                Unlocked = unlocked,
                Total = total,
                HasStats = hasStats,
                Completed = completed,
                Shared = shared,
            };
        }

        [Fact]
        public void EmptyInputYieldsZeroSummary()
        {
            LibrarySummary summary = LibraryStats.Summarize(new List<LibraryEntry>());
            Assert.Equal(0, summary.TotalGames);
            Assert.Equal(0, summary.UnlockedAchievements);
            Assert.Equal(0, summary.TotalAchievements);
            Assert.Equal(0, summary.PerfectGames);
            Assert.Equal(0, summary.AveragePercent);
            Assert.Empty(summary.Rows);
        }

        [Fact]
        public void AggregatesTotalsAndAverageCompletion()
        {
            var entries = new List<LibraryEntry>
            {
                Entry(1, "A", 5, 10),   // 50%
                Entry(2, "B", 10, 10),  // 100% 完美
                Entry(3, "C", 0, 0, hasStats: false), // 进度未知，不计入平均
            };

            LibrarySummary summary = LibraryStats.Summarize(entries);

            Assert.Equal(3, summary.TotalGames);
            Assert.Equal(15, summary.UnlockedAchievements);
            Assert.Equal(20, summary.TotalAchievements);
            Assert.Equal(2, summary.GamesWithStats);
            Assert.Equal(1, summary.PerfectGames);
            Assert.Equal(75, summary.AveragePercent); // (50 + 100) / 2
        }

        [Fact]
        public void CountsSharedAndPlayMinutes()
        {
            var entries = new List<LibraryEntry>
            {
                Entry(1, "A", 2, 4, shared: true),
                Entry(2, "B", 0, 4),
            };
            var play = new Dictionary<uint, PlayRecord>
            {
                [1] = new PlayRecord { Minutes = 120 },
                [2] = new PlayRecord { Minutes = 45 },
            };

            LibrarySummary summary = LibraryStats.Summarize(entries, play);

            Assert.Equal(1, summary.SharedGames);
            Assert.Equal(165, summary.TotalPlayMinutes);
            Assert.Equal(2.0, summary.Rows[0].Hours, 6);
        }

        [Fact]
        public void UnknownCompletionSortsLast()
        {
            var entries = new List<LibraryEntry>
            {
                Entry(1, "NoStats", 0, 0, hasStats: false),
                Entry(2, "Half", 5, 10),
            };

            LibrarySummary summary = LibraryStats.Summarize(entries);

            Assert.Equal(2u, summary.Rows[0].AppId);
            Assert.Equal(1u, summary.Rows[1].AppId);
            Assert.Equal(-1, summary.Rows[1].Completion);
        }
    }
}
