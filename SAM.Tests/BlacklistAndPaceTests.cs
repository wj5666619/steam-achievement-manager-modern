/* 8.24.0：黑名单与解锁节奏设置的纯逻辑测试。
 *
 * 只校验 AppSettings 里拉黑集合的增删、与收藏互不干扰，以及节奏数值的夹取，
 * 不碰 Steam、不碰界面。用例结束后还原改动，避免污染真实配置。
 */

using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    [Collection("AppPathsSerial")]
    public class BlacklistAndPaceTests
    {
        [Fact]
        public void Blacklist_toggle_and_separate_ids()
        {
            const uint first = 999_000_101;
            const uint second = 999_000_102;

            bool hadFirst = AppSettings.IsBlacklisted(first);
            bool hadSecond = AppSettings.IsBlacklisted(second);
            try
            {
                AppSettings.SetBlacklisted(first, true);
                AppSettings.SetBlacklisted(second, true);

                Assert.True(AppSettings.IsBlacklisted(first));
                Assert.True(AppSettings.IsBlacklisted(second));

                // 重复加入不该再报「已变更」
                Assert.False(AppSettings.SetBlacklisted(first, true));
                Assert.True(AppSettings.IsBlacklisted(first));

                // 移除 first 不影响 second
                Assert.True(AppSettings.SetBlacklisted(first, false));
                Assert.False(AppSettings.IsBlacklisted(first));
                Assert.True(AppSettings.IsBlacklisted(second));

                Assert.False(AppSettings.SetBlacklisted(first, false));
                Assert.True(AppSettings.SetBlacklisted(second, false));
                Assert.False(AppSettings.IsBlacklisted(second));
            }
            finally
            {
                AppSettings.SetBlacklisted(first, hadFirst);
                AppSettings.SetBlacklisted(second, hadSecond);
            }
        }

        [Fact]
        public void Blacklist_does_not_touch_favorites()
        {
            const uint id = 999_000_103;
            bool wasBlacklisted = AppSettings.IsBlacklisted(id);
            bool wasFavorite = AppSettings.IsFavorite(id);
            try
            {
                AppSettings.SetBlacklisted(id, true);
                Assert.True(AppSettings.IsBlacklisted(id));
                Assert.Equal(wasFavorite, AppSettings.IsFavorite(id));

                AppSettings.SetBlacklisted(id, false);
                Assert.False(AppSettings.IsBlacklisted(id));
                Assert.Equal(wasFavorite, AppSettings.IsFavorite(id));
            }
            finally
            {
                AppSettings.SetBlacklisted(id, wasBlacklisted);
                AppSettings.SetFavorite(id, wasFavorite);
            }
        }

        [Fact]
        public void Pace_values_are_clamped()
        {
            int oldDelay = AppSettings.UnlockDelayMs;
            int oldJitter = AppSettings.UnlockJitterMs;
            try
            {
                AppSettings.UnlockDelayMs = -5;
                AppSettings.UnlockJitterMs = -9;
                Assert.Equal(0, AppSettings.UnlockDelayMs);
                Assert.Equal(0, AppSettings.UnlockJitterMs);

                AppSettings.UnlockDelayMs = 999_999;
                AppSettings.UnlockJitterMs = 999_999;
                Assert.Equal(60_000, AppSettings.UnlockDelayMs);
                Assert.Equal(60_000, AppSettings.UnlockJitterMs);

                AppSettings.UnlockDelayMs = 250;
                AppSettings.UnlockJitterMs = 120;
                Assert.Equal(250, AppSettings.UnlockDelayMs);
                Assert.Equal(120, AppSettings.UnlockJitterMs);
            }
            finally
            {
                AppSettings.UnlockDelayMs = oldDelay;
                AppSettings.UnlockJitterMs = oldJitter;
            }
        }
    }
}
