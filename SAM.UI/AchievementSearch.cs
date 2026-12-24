/* Steam Achievement Manager — 全库成就搜索（8.21.0 新增）
 *
 * 以前只能在一款游戏里找成就。Steam 客户端其实把每款游戏的「成就表」（名字/描述/隐藏）
 * 和「你拿了哪些」都缓存成本地文件了，这里把它们拼起来，就能全库按名字搜。
 *
 * 数据来源（都在 userdata\<账号>\querycache\achievements\ 下，gzip 的 JSON）：
 *   achievements_<appid>_schema_v2-*.cachedmsg          data.groups[].achievements[]（api_name/name/description/hidden）
 *   achievements_<appid>_user_achievements_<steamid>-*   data.achievements{internal_key: {unlocked}}
 * 两边用 internal_key 对上。
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace SAM.UI
{
    /// <summary>一条全库成就。</summary>
    public sealed class AchievementHit
    {
        public uint AppId { get; init; }

        public string ApiName { get; init; }

        public string Name { get; init; }

        public string Description { get; init; }

        public bool Hidden { get; init; }

        public bool Unlocked { get; init; }
    }

    public static class AchievementSearch
    {
        private static readonly object Gate = new();
        private static List<AchievementHit> _cache;
        private static long _stamp;
        private static Dictionary<string, string> _names;

        /// <summary>索引是不是已经建好了（界面用来决定要不要显示「正在索引」）。</summary>
        public static bool Ready
        {
            get
            {
                lock (Gate)
                {
                    return _cache != null;
                }
            }
        }

        /// <summary>丢掉内存索引（重新扫描 / 换账号后调）。</summary>
        public static void Reset()
        {
            lock (Gate)
            {
                _cache = null;
                _names = null;
                _stamp = 0;
            }
        }

        /// <summary>全库成就表；第一次调用会读盘（几百款游戏，几百毫秒级）。</summary>
        public static List<AchievementHit> All()
        {
            string directory = ResolveDirectory();
            if (directory == null)
            {
                return new List<AchievementHit>();
            }

            long stamp = DirectoryStamp(directory);
            lock (Gate)
            {
                if (_cache != null && _stamp == stamp)
                {
                    return _cache;
                }
            }

            List<AchievementHit> built = Build(directory);
            lock (Gate)
            {
                _cache = built;
                _stamp = stamp;
                _names = null;
            }

            return built;
        }

        /// <summary>成就 API 名 → 显示名（跨全库，重名的取第一个）。</summary>
        public static Dictionary<string, string> Names()
        {
            lock (Gate)
            {
                if (_names != null)
                {
                    return _names;
                }
            }

            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AchievementHit hit in All())
            {
                if (string.IsNullOrEmpty(hit.ApiName) == true || string.IsNullOrEmpty(hit.Name) == true)
                {
                    continue;
                }

                map.TryAdd(hit.ApiName, hit.Name);
            }

            lock (Gate)
            {
                _names = map;
            }

            return map;
        }

        /// <summary>按关键词搜（名字 / 描述 / 成就 ID 都算命中），最多返回 limit 条。</summary>
        public static List<AchievementHit> Find(string text, bool onlyLocked, int limit = 400)
        {
            List<AchievementHit> all = All();
            IEnumerable<AchievementHit> query = all;

            if (onlyLocked == true)
            {
                query = query.Where(hit => hit.Unlocked == false);
            }

            if (string.IsNullOrWhiteSpace(text) == false)
            {
                string needle = text.Trim();
                query = query.Where(hit =>
                    Contains(hit.Name, needle) ||
                    Contains(hit.Description, needle) ||
                    Contains(hit.ApiName, needle));
            }

            return query.Take(limit).ToList();
        }

        private static bool Contains(string value, string needle)
        {
            return string.IsNullOrEmpty(value) == false &&
                   value.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<AchievementHit> Build(string directory)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(directory, "*_schema_v2-*.cachedmsg");
            }
            catch (Exception)
            {
                return new List<AchievementHit>();
            }

            var result = new List<AchievementHit>();
            var bag = new System.Collections.Concurrent.ConcurrentBag<List<AchievementHit>>();

            Parallel.ForEach(files, file =>
            {
                try
                {
                    uint appId = ParseAppId(file, "_schema_v2-");
                    if (appId == 0)
                    {
                        return;
                    }

                    List<AchievementHit> hits = ParseSchema(appId, ReadGzip(file), directory);
                    if (hits.Count > 0)
                    {
                        bag.Add(hits);
                    }
                }
                catch (Exception)
                {
                }
            });

            foreach (List<AchievementHit> hits in bag)
            {
                result.AddRange(hits);
            }

            result.Sort((a, b) =>
            {
                int byApp = a.AppId.CompareTo(b.AppId);
                return byApp != 0 ? byApp : string.CompareOrdinal(a.ApiName, b.ApiName);
            });

            return result;
        }

        /// <summary>解析一份 schema 载荷，配合同 AppID 的 user_achievements 标出是否已解锁。</summary>
        internal static List<AchievementHit> ParseSchema(uint appId, string json, string directory)
        {
            var hits = new List<AchievementHit>();
            if (string.IsNullOrEmpty(json) == true)
            {
                return hits;
            }

            Dictionary<string, bool> unlocked = ReadUnlocked(appId, directory);

            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("data", out JsonElement data) == false ||
                data.TryGetProperty("groups", out JsonElement groups) == false ||
                groups.ValueKind != JsonValueKind.Array)
            {
                return hits;
            }

            foreach (JsonElement group in groups.EnumerateArray())
            {
                if (group.TryGetProperty("achievements", out JsonElement achievements) == false ||
                    achievements.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (JsonElement achievement in achievements.EnumerateArray())
                {
                    string apiName = Text(achievement, "api_name");
                    if (string.IsNullOrEmpty(apiName) == true)
                    {
                        continue;
                    }

                    string key = achievement.TryGetProperty("internal_key", out JsonElement keyElement) == true &&
                                 keyElement.ValueKind == JsonValueKind.Number
                        ? keyElement.GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : string.Empty;

                    hits.Add(new AchievementHit
                    {
                        AppId = appId,
                        ApiName = apiName,
                        Name = Text(achievement, "name"),
                        Description = Text(achievement, "description"),
                        Hidden = achievement.TryGetProperty("hidden", out JsonElement hidden) == true && hidden.ValueKind == JsonValueKind.True,
                        Unlocked = key.Length > 0 && unlocked.TryGetValue(key, out bool flag) == true && flag == true,
                    });
                }
            }

            return hits;
        }

        private static Dictionary<string, bool> ReadUnlocked(uint appId, string directory)
        {
            var map = new Dictionary<string, bool>(StringComparer.Ordinal);
            try
            {
                string[] files = Directory.GetFiles(directory, "achievements_" + appId.ToString(System.Globalization.CultureInfo.InvariantCulture) + "_user_achievements_*.cachedmsg");
                if (files.Length == 0)
                {
                    return map;
                }

                using JsonDocument document = JsonDocument.Parse(ReadGzip(files[0]));
                if (document.RootElement.TryGetProperty("data", out JsonElement data) == false ||
                    data.TryGetProperty("achievements", out JsonElement achievements) == false ||
                    achievements.ValueKind != JsonValueKind.Object)
                {
                    return map;
                }

                foreach (JsonProperty entry in achievements.EnumerateObject())
                {
                    bool unlocked = entry.Value.ValueKind == JsonValueKind.Object &&
                                    entry.Value.TryGetProperty("unlocked", out JsonElement flag) == true &&
                                    flag.ValueKind == JsonValueKind.True;
                    map[entry.Name] = unlocked;
                }
            }
            catch (Exception)
            {
            }

            return map;
        }

        private static string Text(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) == true && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        private static string ReadGzip(string path)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        private static uint ParseAppId(string path, string marker)
        {
            string name = Path.GetFileName(path);
            int start = name.IndexOf('_');
            int end = name.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0 || end <= start)
            {
                return 0;
            }

            return uint.TryParse(name.AsSpan(start + 1, end - start - 1), out uint appId) ? appId : 0;
        }

        private static long DirectoryStamp(string directory)
        {
            try
            {
                long total = Directory.GetFiles(directory, "*.cachedmsg").Length;
                return total ^ Directory.GetLastWriteTimeUtc(directory).Ticks;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>当前账号的 achievements 缓存目录。</summary>
        internal static string ResolveDirectory()
        {
            try
            {
                string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (string.IsNullOrEmpty(steam) == true || Directory.Exists(steam) == false)
                {
                    return null;
                }

                steam = steam.Replace('/', '\\');
                string userdata = Path.Combine(steam, "userdata");
                if (Directory.Exists(userdata) == false)
                {
                    return null;
                }

                object active = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess", "ActiveUser", null);
                if (active != null)
                {
                    long accountId = Convert.ToInt64(active, System.Globalization.CultureInfo.InvariantCulture);
                    if (accountId > 0)
                    {
                        string candidate = Path.Combine(userdata, accountId.ToString(System.Globalization.CultureInfo.InvariantCulture), "querycache", "achievements");
                        if (Directory.Exists(candidate) == true)
                        {
                            return candidate;
                        }
                    }
                }

                string best = null;
                DateTime bestStamp = DateTime.MinValue;
                foreach (string user in Directory.GetDirectories(userdata))
                {
                    string candidate = Path.Combine(user, "querycache", "achievements");
                    if (Directory.Exists(candidate) == false)
                    {
                        continue;
                    }

                    DateTime stamp = Directory.GetLastWriteTimeUtc(candidate);
                    if (stamp > bestStamp)
                    {
                        bestStamp = stamp;
                        best = candidate;
                    }
                }

                return best;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
