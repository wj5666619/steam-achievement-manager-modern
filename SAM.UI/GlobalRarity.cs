/* Steam Achievement Manager — 成就稀有度（本文件为新增代码）
 *
 * 数据源：https://api.steampowered.com/ISteamUserStats/GetGlobalAchievementPercentagesForApp/v2/?gameid=<appId>
 * 这条接口不需要 Web API Key，返回全站玩家的解锁百分比（0–100）。
 * 只做展示与排序，不参与解锁判断；拉不到就整列留空，绝不影响主流程。
 *
 * 缓存：%LOCALAPPDATA%\SAM-Modern\rarity\<appId>.json，7 天内不再请求。
 * 缓存文件里的 "fetched" 是 UTC 时间戳，坏文件按无缓存处理。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace SAM.UI
{
    public static class GlobalRarity
    {
        private static readonly TimeSpan Ttl = TimeSpan.FromDays(7);

        private static readonly HttpClient Http = new()
        {
            Timeout = TimeSpan.FromSeconds(10),
        };

        private static string Root
        {
            get
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(local, "SAM-Modern", "rarity");
            }
        }

        private static string CachePath(uint appId)
        {
            return Path.Combine(Root, appId.ToString(CultureInfo.InvariantCulture) + ".json");
        }

        /// <summary>只读缓存：批量报告这类「不想联网」的场景用它，没缓存就是空表。</summary>
        public static Dictionary<string, double> LoadCached(uint appId)
        {
            try
            {
                string file = CachePath(appId);
                if (File.Exists(file) == false)
                {
                    return new Dictionary<string, double>(StringComparer.Ordinal);
                }

                var cached = JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(file));
                if (cached == null || cached.Map == null)
                {
                    return new Dictionary<string, double>(StringComparer.Ordinal);
                }

                return new Dictionary<string, double>(cached.Map, StringComparer.Ordinal);
            }
            catch (Exception)
            {
                return new Dictionary<string, double>(StringComparer.Ordinal);
            }
        }

        /// <summary>
        /// 取一款游戏的稀有度表：缓存新鲜就直接用，否则联网拉一次并落盘。
        /// 失败返回上一次缓存（可能是空表），调用方永远不用判空。
        /// </summary>
        public static async Task<Dictionary<string, double>> GetAsync(uint appId, bool force = false)
        {
            string file = CachePath(appId);
            try
            {
                if (force == false && File.Exists(file) == true)
                {
                    var cached = JsonSerializer.Deserialize<CacheFile>(File.ReadAllText(file));
                    if (cached != null && cached.Map != null &&
                        DateTime.UtcNow - cached.FetchedUtc < Ttl)
                    {
                        return new Dictionary<string, double>(cached.Map, StringComparer.Ordinal);
                    }
                }
            }
            catch (Exception)
            {
            }

            try
            {
                string url = "https://api.steampowered.com/ISteamUserStats/GetGlobalAchievementPercentagesForApp/v2/?gameid=" +
                             appId.ToString(CultureInfo.InvariantCulture);
                string json = await Http.GetStringAsync(url).ConfigureAwait(false);

                var map = new Dictionary<string, double>(StringComparer.Ordinal);
                using (var document = JsonDocument.Parse(json))
                {
                    if (document.RootElement.TryGetProperty("achievementpercentages", out var block) == true &&
                        block.TryGetProperty("achievements", out var achievements) == true &&
                        achievements.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var entry in achievements.EnumerateArray())
                        {
                            if (entry.TryGetProperty("name", out var name) == false ||
                                entry.TryGetProperty("percent", out var percent) == false)
                            {
                                continue;
                            }

                            // 官方这条接口的 percent 有时是字符串 "12.3"，有时是数字，两种都收
                            double value;
                            if (percent.ValueKind == JsonValueKind.Number)
                            {
                                value = percent.GetDouble();
                            }
                            else if (double.TryParse(percent.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) == false)
                            {
                                continue;
                            }

                            map[name.GetString() ?? string.Empty] = value;
                        }
                    }
                }

                if (map.Count == 0)
                {
                    return LoadCached(appId);
                }

                try
                {
                    Directory.CreateDirectory(Root);
                    var payload = new CacheFile
                    {
                        FetchedUtc = DateTime.UtcNow,
                        Map = map,
                    };
                    File.WriteAllText(file, JsonSerializer.Serialize(payload, JsonOptions));
                }
                catch (Exception)
                {
                }

                return map;
            }
            catch (Exception)
            {
                return LoadCached(appId);
            }
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = false,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>把百分比画成一眼能认的字面：12.3% / 0.4%。</summary>
        public static string Format(double percent)
        {
            return percent >= 10d
                ? percent.ToString("0.0", CultureInfo.InvariantCulture) + "%"
                : percent >= 1d
                    ? percent.ToString("0.0", CultureInfo.InvariantCulture) + "%"
                    : percent.ToString("0.00", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>稀有成就是「全站不到 5% 的人拿到」，列表里用金色标出来。</summary>
        public static bool IsRare(double percent)
        {
            return percent > 0d && percent < 5d;
        }

        private sealed class CacheFile
        {
            public DateTime FetchedUtc { get; set; }

            public Dictionary<string, double> Map { get; set; }
        }
    }
}
