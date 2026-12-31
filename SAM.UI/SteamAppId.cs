using System.Globalization;
using System.Text.RegularExpressions;

namespace SAM.UI
{
    /// <summary>
    /// 从用户输入里解析 Steam AppID：纯数字、商店 / 社区链接、steam:// 协议链接，
    /// 或任意一段夹带数字的文本都能认。Picker 手动添加、Idle 自定义添加共用同一口径。
    /// </summary>
    public static class SteamAppId
    {
        // 链接路径段里的 AppID：/app/440、/apps/440、steam://rungameid/440、steam://launch/440
        private static readonly Regex PathIdRegex = new(
            @"/(?:app|apps|rungameid|launch)/(\d{1,8})(?!\d)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // 兜底：文本里出现的第一段 1~8 位数字（前后不贴着别的数字）
        private static readonly Regex NumberRegex = new(
            @"(?<!\d)(\d{1,8})(?!\d)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>尝试把输入解析成 AppID；解析失败返回 false。</summary>
        public static bool TryParse(string text, out uint appId)
        {
            appId = 0;
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                return false;
            }

            text = text.Trim();

            if (uint.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out appId) == true && appId > 0)
            {
                return true;
            }

            Match match = PathIdRegex.Match(text);
            if (match.Success == false)
            {
                match = NumberRegex.Match(text);
            }

            return match.Success == true &&
                   uint.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out appId) == true &&
                   appId > 0;
        }
    }
}
