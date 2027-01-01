/* 8.21.0 新增逻辑的单元测试：会话分组 / 风险名单 / 通道过滤 / 免打扰 / 历史点。
 * 全部是纯函数或纯文件，不碰 Steam、不碰网络、不开窗口。 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    [Collection("AppPathsSerial")]
    public sealed class SessionsAndRiskTests
    {
        private static SnapshotInfo Snapshot(uint appId, string session, int minute, int unlocked = 0, int total = 10)
        {
            return new SnapshotInfo
            {
                AppId = appId,
                Session = session,
                File = appId + "-" + minute + ".json",
                Stamp = new DateTime(2026, 12, 24, 10, minute, 0),
                SavedAt = "2026-12-24T10:00:00",
                Unlocked = unlocked,
                Total = total,
            };
        }

        [Fact]
        public void GroupKeepsLooseSnapshotsSeparate()
        {
            var snapshots = new List<SnapshotInfo>
            {
                Snapshot(10, "run-a", 1),
                Snapshot(20, "run-a", 2),
                Snapshot(30, null, 3),
                Snapshot(40, null, 4),
            };

            List<SessionInfo> sessions = Sessions.Group(snapshots);

            // 同一个 session 合成一组，没有 session 的老快照各自成组
            Assert.Equal(3, sessions.Count);
            SessionInfo runA = sessions.Single(item => item.Id == "run-a");
            Assert.Equal(2, runA.Items.Count);
            Assert.Equal(2, runA.Games);
        }

        [Fact]
        public void PickEarliestPerGameUsesOldestSnapshot()
        {
            var items = new List<SnapshotInfo>
            {
                Snapshot(10, "run-a", 5),
                Snapshot(10, "run-a", 2),
                Snapshot(20, "run-a", 3),
            };

            List<SnapshotInfo> picks = Sessions.PickEarliestPerGame(items);

            Assert.Equal(2, picks.Count);
            Assert.Equal("10-2.json", picks.Single(item => item.AppId == 10).File);
            Assert.Equal("20-3.json", picks.Single(item => item.AppId == 20).File);
        }

        [Fact]
        public void SessionLockedSumCountsWhatWasLocked()
        {
            var session = new SessionInfo { Id = "run" };
            session.Items.Add(Snapshot(10, "run", 1, unlocked: 4, total: 10));
            session.Items.Add(Snapshot(20, "run", 2, unlocked: 0, total: 5));

            Assert.Equal(11, session.LockedSum);
        }

        [Theory]
        [InlineData(730u, "Counter-Strike 2", true)]
        [InlineData(570u, "Dota 2", true)]
        [InlineData(999999u, "Rocket League", true)]
        [InlineData(999999u, "Stardew Valley", false)]
        [InlineData(413150u, "Stardew Valley", false)]
        public void RiskListMatchesIdsAndKeywords(uint appId, string name, bool expected)
        {
            Assert.Equal(expected, RiskList.IsRisky(appId, name));
        }

        [Fact]
        public void RiskListReportsReasonForKnownIds()
        {
            Assert.Contains("VAC", RiskList.Reason(730, "whatever"));
            Assert.Equal(string.Empty, RiskList.Reason(999998, "Some Indie Game"));
        }

        [Fact]
        public void ChannelFilterRejectsBetaOnStable()
        {
            var beta = new UpdateInfo { Version = new Version(8, 21, 0), Tag = "v8.21.0-beta" };
            var stable = new UpdateInfo { Version = new Version(8, 21, 0), Tag = "v8.21.0" };

            string previous = AppSettings.Channel;
            try
            {
                AppSettings.Channel = "stable";
                Assert.False(UpdateService.AcceptableForChannel(beta));
                Assert.True(UpdateService.AcceptableForChannel(stable));

                AppSettings.Channel = "beta";
                Assert.True(UpdateService.AcceptableForChannel(beta));
            }
            finally
            {
                AppSettings.Channel = previous;
            }
        }

        [Fact]
        public void QuietHoursRespectWindowAndWrap()
        {
            string from = AppSettings.SilentFrom;
            string to = AppSettings.SilentTo;
            try
            {
                AppSettings.SilentFrom = "22:00";
                AppSettings.SilentTo = "08:00";

                int hour = DateTime.Now.Hour;
                bool expected = hour >= 22 || hour < 8;
                Assert.Equal(expected, Webhook.Silent());

                // 两端相同 = 不启用
                AppSettings.SilentFrom = "07:00";
                AppSettings.SilentTo = "07:00";
                Assert.False(Webhook.Silent());
            }
            finally
            {
                AppSettings.SilentFrom = from;
                AppSettings.SilentTo = to;
            }
        }

        [Fact]
        public void HistoryPointPercentGuardsZeroTotal()
        {
            Assert.Equal(50, new HistoryPoint { Unlocked = 5, Total = 10 }.Percent);
            Assert.Equal(0, new HistoryPoint { Unlocked = 5, Total = 0 }.Percent);
        }

        [Fact]
        public void AchievementSearchParsesSchemaWithUnlockState()
        {
            string schema = "{\"key\":[\"achievements\",\"1\",\"schema_v2\"],\"data\":{\"appid\":1,\"groups\":[{\"id\":0,\"achievements\":[" +
                            "{\"internal_key\":7,\"api_name\":\"first_step\",\"name\":\"First Step\",\"description\":\"Start\",\"hidden\":false}," +
                            "{\"internal_key\":8,\"api_name\":\"secret\",\"name\":\"Secret\",\"description\":\"Hidden\",\"hidden\":true}]}]}}";

            // 目录里没有 user_achievements 文件 → 全部按「未解锁」解析
            string dir = Path.Combine(Path.GetTempPath(), "sam-schema-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                List<AchievementHit> hits = AchievementSearch.ParseSchema(1, schema, dir);
                Assert.Equal(2, hits.Count);
                Assert.Equal("first_step", hits[0].ApiName);
                Assert.True(hits.Single(item => item.ApiName == "secret").Hidden);
                Assert.All(hits, item => Assert.False(item.Unlocked));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void AppPathsPortableFlagPointsDataNextToExe()
        {
            string previous = Environment.GetEnvironmentVariable("SAM_DATA");
            try
            {
                Environment.SetEnvironmentVariable("SAM_DATA", null);
                AppPaths.Reset();

                if (AppPaths.Portable == true)
                {
                    Assert.Contains("data", AppPaths.DataDirectory, StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    Assert.Contains("SAM-Modern", AppPaths.DataDirectory, StringComparison.OrdinalIgnoreCase);
                }

                string custom = Path.Combine(Path.GetTempPath(), "sam-data-" + Guid.NewGuid().ToString("N"));
                Environment.SetEnvironmentVariable("SAM_DATA", custom);
                AppPaths.Reset();

                Assert.Equal("env", AppPaths.Source);
                Assert.Equal(custom, AppPaths.DataDirectory);
                Assert.Equal(custom, AppPaths.ConfigDirectory);
            }
            finally
            {
                Environment.SetEnvironmentVariable("SAM_DATA", previous);
                AppPaths.Reset();
            }
        }
    }
}
