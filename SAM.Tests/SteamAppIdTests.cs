// Steam Achievement Manager — AppID 输入解析单测：不连 Steam、不联网、不建窗口。
// 钉住「粘贴商店 / 社区链接也能提取出数字 AppID」这条口径。

using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    public class SteamAppIdTests
    {
        [Theory]
        [InlineData("440", 440u)]
        [InlineData("  440  ", 440u)]
        [InlineData("https://store.steampowered.com/app/440/Team_Fortress_2/", 440u)]
        [InlineData("https://store.steampowered.com/app/440/?l=schinese&snr=1_7_7_", 440u)]
        [InlineData("https://steamcommunity.com/app/440/", 440u)]
        [InlineData("steam://rungameid/440", 440u)]
        [InlineData("steam://launch/440", 440u)]
        [InlineData("看看这个 https://store.steampowered.com/app/1245620/Elden_Ring/ 很不错", 1245620u)]
        public void ParsesIdOrLink(string input, uint expected)
        {
            Assert.True(SteamAppId.TryParse(input, out uint actual));
            Assert.Equal(expected, actual);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("https://store.steampowered.com/app/")]
        [InlineData("team fortress")]
        [InlineData("0")]
        public void RejectsUnusableInput(string input)
        {
            Assert.False(SteamAppId.TryParse(input, out uint actual));
            Assert.Equal(0u, actual);
        }
    }
}
