/* 8.23.0：收藏设置的纯逻辑测试。
 *
 * 只校验 AppSettings 里收藏集合的增删、去重与返回值，不碰 Steam、不碰界面。
 * 用例结束后把加进去的 AppID 移除，避免污染真实配置。
 */

using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    [Collection("AppPathsSerial")]
    public class FavoriteSettingsTests
    {
        [Fact]
        public void Favorite_toggle_and_separate_ids()
        {
            const uint first = 999_000_002;
            const uint second = 999_000_003;

            bool hadFirst = AppSettings.IsFavorite(first);
            bool hadSecond = AppSettings.IsFavorite(second);
            try
            {
                AppSettings.SetFavorite(first, true);
                AppSettings.SetFavorite(second, true);

                Assert.True(AppSettings.IsFavorite(first));
                Assert.True(AppSettings.IsFavorite(second));

                // 重复加入不该再报「已变更」
                Assert.False(AppSettings.SetFavorite(first, true));
                Assert.True(AppSettings.IsFavorite(first));
                Assert.True(AppSettings.IsFavorite(second));

                // 移除 first 不影响 second
                Assert.True(AppSettings.SetFavorite(first, false));
                Assert.False(AppSettings.IsFavorite(first));
                Assert.True(AppSettings.IsFavorite(second));

                // 重复移除也不该报「已变更」
                Assert.False(AppSettings.SetFavorite(first, false));
                Assert.True(AppSettings.SetFavorite(second, false));
                Assert.False(AppSettings.IsFavorite(second));
            }
            finally
            {
                AppSettings.SetFavorite(first, hadFirst);
                AppSettings.SetFavorite(second, hadSecond);
            }
        }
    }
}
