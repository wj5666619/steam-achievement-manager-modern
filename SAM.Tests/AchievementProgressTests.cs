using System;
using SAM.Batch;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// 列表过滤靠的是 Steam 本地那份 user_achievements 缓存。
    /// 这里把三种典型载荷钉住：还差几条、基础游戏已全解锁、DLC 还没打完（不能算全解锁）。
    /// </summary>
    public class AchievementProgressTests
    {
        private static string Payload(string groups)
        {
            return "{\"key\":[\"achievements\",\"1\",\"user_achievements\",\"7656\"],\"data\":{\"appid\":1," +
                   "\"achievements\":{\"1\":{\"internal_key\":1,\"unlocked\":true,\"unlock_time\":1}," +
                   "\"2\":{\"internal_key\":2,\"unlocked\":true,\"unlock_time\":1}," +
                   "\"3\":{\"internal_key\":3,\"unlocked\":false}}," +
                   "\"groups\":" + groups + "}}";
        }

        [Fact]
        public void IncompleteGameStaysInList()
        {
            AchievementSnapshot snapshot = SteamAchievementCache.ParsePayload(
                440,
                Payload("{\"0\":{\"groupid\":0,\"is_achievable\":true,\"completed_achievements\":2,\"is_completed\":false}}"));

            Assert.NotNull(snapshot);
            Assert.Equal(2, snapshot.Unlocked);
            Assert.False(snapshot.Complete);
            Assert.True(snapshot.Known);
            Assert.True(snapshot.WorthListing);
        }

        [Fact]
        public void FullyUnlockedGameIsSkipped()
        {
            AchievementSnapshot snapshot = SteamAchievementCache.ParsePayload(
                440,
                Payload("{\"0\":{\"groupid\":0,\"is_achievable\":true,\"completed_achievements\":3,\"is_completed\":true}}"));

            Assert.NotNull(snapshot);
            Assert.True(snapshot.Complete);
            Assert.False(snapshot.WorthListing);
        }

        [Fact]
        public void DlcStillPendingIsNotTreatedAsComplete()
        {
            AchievementSnapshot snapshot = SteamAchievementCache.ParsePayload(
                440,
                Payload("{\"0\":{\"groupid\":0,\"is_achievable\":true,\"is_completed\":true}," +
                        "\"1\":{\"groupid\":1,\"is_achievable\":true,\"is_completed\":false}}"));

            Assert.NotNull(snapshot);
            Assert.False(snapshot.Complete);
            Assert.True(snapshot.WorthListing);
        }

        [Fact]
        public void UnknownGameIsKeptConservatively()
        {
            var snapshot = new AchievementSnapshot { AppId = 10, Known = false };
            Assert.True(snapshot.WorthListing);
            Assert.Equal(0, snapshot.Remaining);
        }

        [Fact]
        public void TotalComesFromAchievementList()
        {
            // 载荷里列的是全量成就（已解锁 true / 未解锁 false），条目数即总数，
            // 界面上「已全解锁 2/3」直接用它。
            AchievementSnapshot snapshot = SteamAchievementCache.ParsePayload(
                440,
                Payload("{\"0\":{\"groupid\":0,\"is_achievable\":true,\"completed_achievements\":2,\"is_completed\":false}}"));

            Assert.NotNull(snapshot);
            Assert.Equal(3, snapshot.Total);
            Assert.Equal(2, snapshot.Unlocked);
            Assert.Equal(1, snapshot.Remaining);
        }
    }
}
