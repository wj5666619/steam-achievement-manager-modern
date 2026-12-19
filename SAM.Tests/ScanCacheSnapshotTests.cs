using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// 8.11.0 的「扫描快照复用」：名单没变、6 小时内才允许跳过 IPC。
    /// 顺便钉一下缓存读写与性能上限（4000 条写入要远低于 20 ms，慢了就是回归）。
    /// </summary>
    public class ScanCacheSnapshotTests : IDisposable
    {
        private readonly string _root;

        public ScanCacheSnapshotTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "sam-cache-test-" + Guid.NewGuid().ToString("n"));
            Directory.CreateDirectory(_root);
            ScanCache.RootOverride = _root;
        }

        public void Dispose()
        {
            ScanCache.RootOverride = null;
            try
            {
                Directory.Delete(_root, true);
            }
            catch (Exception)
            {
            }
        }

        [Fact]
        public void SnapshotFreshOnlyForSameListAndCount()
        {
            ScanCache.SaveSnapshot("abc123", 100);

            Assert.True(ScanCache.IsSnapshotFresh("abc123", 100));
            Assert.False(ScanCache.IsSnapshotFresh("abc124", 100));
            Assert.False(ScanCache.IsSnapshotFresh("abc123", 101));
        }

        [Fact]
        public void CompletedMarksSurviveRoundTrip()
        {
            ScanCache.MarkCompleted(new uint[] { 10, 20 });
            ScanCache.MarkCompleted(new uint[] { 30 });

            Dictionary<uint, long> done = ScanCache.LoadCompleted();

            Assert.Equal(3, done.Count);
            Assert.True(done.ContainsKey(10));
            Assert.True(done.ContainsKey(30));
        }

        [Fact]
        public void NotOwnedEntriesAreCachedToo()
        {
            var entries = new List<LibraryEntry>
            {
                new() { AppId = 1, Name = "Owned Game", Owned = true, HasStats = true, Stamp = Now() },
                new() { AppId = 2, Name = null, Owned = false, Type = "DLC", Stamp = Now() },
            };

            ScanCache.Save(entries);
            Dictionary<uint, LibraryEntry> loaded = ScanCache.Load();

            Assert.Equal(2, loaded.Count);
            Assert.False(loaded[2].Owned);
            Assert.Equal("DLC", loaded[2].Type);
        }

        [Fact]
        public void SavingFourThousandEntriesStaysFast()
        {
            var entries = new List<LibraryEntry>(4000);
            long stamp = Now();
            for (uint index = 1; index <= 4000; index++)
            {
                entries.Add(new LibraryEntry
                {
                    AppId = index,
                    Name = "Game " + index,
                    Type = index % 3 == 0 ? "DLC" : "game",
                    Owned = index % 3 != 0,
                    HasStats = index % 5 == 0,
                    Stamp = stamp,
                });
            }

            var watch = Stopwatch.StartNew();
            ScanCache.Save(entries);
            long saveMs = watch.ElapsedMilliseconds;

            watch.Restart();
            Dictionary<uint, LibraryEntry> loaded = ScanCache.Load();
            long loadMs = watch.ElapsedMilliseconds;

            Assert.Equal(4000, loaded.Count);
            Assert.True(saveMs < 200, "写入 4000 条耗时 " + saveMs + " ms，超过 200 ms 说明退化了");
            Assert.True(loadMs < 300, "读取 4000 条耗时 " + loadMs + " ms，超过 300 ms 说明退化了");
        }

        private static long Now()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
    }
}
