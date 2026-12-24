/* Steam Achievement Manager — 风险清单（8.21.0 新增）
 *
 * 有些游戏带 VAC / 竞技反作弊（CS2、Dota 2、PUBG、Apex…）。本工具做的事是「改本机统计」，
 * 这类游戏上用第三方工具本来就有风险，官方怎么判定我们无从得知 —— 所以这里**只做提示**：
 * 列表里打一个记号，开跑前弹一次确认，绝不替用户做「安全 / 不安全」的结论。
 *
 * 名单是「常见竞技 / 强反作弊」的保守集合：按 AppID 精确匹配 + 名字关键词兜底。
 */

using System;
using System.Collections.Generic;

namespace SAM.UI
{
    public static class RiskList
    {
        /// <summary>AppID → 为什么在名单里。</summary>
        private static readonly Dictionary<uint, string> Known = new()
        {
            [730] = "CS2 / VAC",
            [570] = "Dota 2 / VAC",
            [440] = "Team Fortress 2 / VAC",
            [578080] = "PUBG / 反作弊",
            [1172470] = "Apex Legends / 反作弊",
            [359550] = "Rainbow Six Siege / BattlEye",
            [252490] = "Rust / EAC",
            [381210] = "Dead by Daylight / EAC",
            [252950] = "Rocket League / 竞技",
            [2357570] = "Overwatch 2 / 竞技",
            [230410] = "Warframe / 竞技",
            [1085660] = "Destiny 2 / 反作弊",
            [271590] = "GTA V（含 Online）/ 反作弊",
            [1174180] = "Red Dead Redemption 2 / 线上模式",
            [1063730] = "New World / EAC",
            [1599340] = "Lost Ark / 反作弊",
            [594650] = "Hunt: Showdown / EAC",
            [2073850] = "THE FINALS / EAC",
            [1422450] = "Deadlock / VAC",
            [2767030] = "Marvel Rivals / 反作弊",
            [1097150] = "Fall Guys / EAC",
            [1203220] = "NARAKA: BLADEPOINT / 反作弊",
        };

        /// <summary>名字里出现这些词也算（覆盖名单没来得及收录的同类游戏）。</summary>
        private static readonly string[] Keywords =
        {
            "counter-strike",
            "cs2",
            "dota",
            "pubg",
            "apex legends",
            "rainbow six",
            "battlefield",
            "call of duty",
            "overwatch",
            "valorant",
            "escape from tarkov",
            "rust",
            "dead by daylight",
            "rocket league",
            "destiny 2",
            "warframe",
            "naraka",
            "the finals",
            "deadlock",
            "marvel rivals",
            "grand theft auto v",
            "red dead redemption",
        };

        /// <summary>这款在不在参考名单里。</summary>
        public static bool IsRisky(uint appId, string name)
        {
            if (Known.ContainsKey(appId) == true)
            {
                return true;
            }

            if (string.IsNullOrEmpty(name) == true)
            {
                return false;
            }

            string lower = name.ToLowerInvariant();
            foreach (string keyword in Keywords)
            {
                if (lower.Contains(keyword, StringComparison.Ordinal) == true)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>一句参考说明（给悬浮提示 / 确认框用）。</summary>
        public static string Reason(uint appId, string name)
        {
            if (Known.TryGetValue(appId, out string reason) == true)
            {
                return reason;
            }

            return IsRisky(appId, name) == true ? "竞技 / 反作弊（按名称匹配）" : string.Empty;
        }

        /// <summary>挑出这批里在名单上的游戏（AppId / 名字 / 原因），给确认框用。</summary>
        public static List<(uint AppId, string Name, string Reason)> RiskyGames(IEnumerable<(uint AppId, string Name)> games)
        {
            var list = new List<(uint, string, string)>();
            foreach ((uint appId, string name) in games)
            {
                if (IsRisky(appId, name) == false)
                {
                    continue;
                }

                list.Add((appId, name, Reason(appId, name)));
            }

            return list;
        }
    }
}
