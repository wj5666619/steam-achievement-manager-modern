using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace SAM.Batch
{
    /// <summary>一款游戏在本机的成就进度（来自 Steam 自己的本地缓存，不联网、不写 Steam）。</summary>
    internal sealed class AchievementSnapshot
    {
        public uint AppId { get; init; }

        /// <summary>已解锁条数。</summary>
        public int Unlocked { get; init; }

        /// <summary>成就总数；拿不到时为 0（只是显示用，不影响筛选）。</summary>
        public int Total { get; init; }

        /// <summary>基础游戏（不算 DLC）是否已经全解锁。</summary>
        public bool Complete { get; init; }

        /// <summary>本地确实有这款的成就记录；没有记录时无法判断，交给调用方保守处理。</summary>
        public bool Known { get; init; }

        /// <summary>还剩几条（总数未知时返回 0）。</summary>
        public int Remaining => this.Total > this.Unlocked ? this.Total - this.Unlocked : 0;

        /// <summary>该不该列出来：已经全解锁完的没东西可解锁，直接跳过。</summary>
        public bool WorthListing => this.Known == false || this.Complete == false;
    }

    /// <summary>
    /// 直接读 Steam 客户端已经落盘的成就缓存，取代「每款游戏拉一个子进程问 Steam」的做法。
    ///
    /// 数据来源（都由 Steam 自己维护，且都是本地文件）：
    ///   userdata\&lt;账号&gt;\querycache\achievements\achievements_&lt;appid&gt;_user_achievements_&lt;steamid&gt;-*.cachedmsg
    ///       —— gzip 压缩的 JSON，带 achievements{internal_key,unlocked} 与 groups{0:{is_completed}}
    ///   userdata\&lt;账号&gt;\config\librarycache\achievement_progress.json
    ///       —— appid → unlocked/total/all_unlocked 的汇总表（覆盖不全，用作补刀）
    /// </summary>
    internal static class SteamAchievementCache
    {
        private const string UserAchievementsSuffix = "_user_achievements_";

        /// <summary>读一遍全库进度。读不到（Steam 没装、没登录过）时返回空表，调用方按「未知」处理。</summary>
        public static Dictionary<uint, AchievementSnapshot> Load()
        {
            var map = new Dictionary<uint, AchievementSnapshot>();
            string userdata = ResolveActiveUserData();
            if (userdata == null)
            {
                return map;
            }

            LoadSummaries(userdata, map);
            LoadPerAppFiles(userdata, map);
            return map;
        }

        private static void LoadSummaries(string userdata, Dictionary<uint, AchievementSnapshot> map)
        {
            try
            {
                string path = Path.Combine(userdata, "config", "librarycache", "achievement_progress.json");
                if (File.Exists(path) == false)
                {
                    return;
                }

                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
                if (document.RootElement.TryGetProperty("mapCache", out JsonElement cache) == false ||
                    cache.ValueKind != JsonValueKind.Array)
                {
                    return;
                }

                foreach (JsonElement pair in cache.EnumerateArray())
                {
                    if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() < 2)
                    {
                        continue;
                    }

                    JsonElement stat = pair[1];
                    if (stat.TryGetProperty("appid", out JsonElement appIdElement) == false)
                    {
                        continue;
                    }

                    uint appId = appIdElement.GetUInt32();
                    if (appId == 0)
                    {
                        continue;
                    }

                    map[appId] = new AchievementSnapshot
                    {
                        AppId = appId,
                        Unlocked = ReadInt(stat, "unlocked"),
                        Total = ReadInt(stat, "total"),
                        Complete = stat.TryGetProperty("all_unlocked", out JsonElement all) == true && all.ValueKind == JsonValueKind.True,
                        Known = true,
                    };
                }
            }
            catch (Exception)
            {
                // 汇总表坏了不影响逐款文件
            }
        }

        private static void LoadPerAppFiles(string userdata, Dictionary<uint, AchievementSnapshot> map)
        {
            string directory = Path.Combine(userdata, "querycache", "achievements");
            if (Directory.Exists(directory) == false)
            {
                return;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(directory, "achievements_*" + UserAchievementsSuffix + "*.cachedmsg");
            }
            catch (Exception)
            {
                return;
            }

            object gate = new object();
            int reused = 0;
            System.Threading.Tasks.Parallel.ForEach(files, file =>
            {
                uint appId = ParseAppId(file);
                if (appId == 0)
                {
                    return;
                }

                // 8.12.0：同一份文件没改过就不再解 gzip/JSON ——「重新扫描」从 89 ms 降到个位数。
                long key = Stamp(file);
                AchievementSnapshot snapshot = null;
                lock (FileCacheGate)
                {
                    if (FileCache.TryGetValue(file, out CachedFile cached) == true && cached.Key == key)
                    {
                        snapshot = cached.Snapshot;
                        reused++;
                    }
                }

                if (snapshot == null)
                {
                    snapshot = ReadFile(appId, file);
                    if (snapshot == null)
                    {
                        return;
                    }

                    lock (FileCacheGate)
                    {
                        FileCache[file] = new CachedFile(key, snapshot);
                    }
                }

                lock (gate)
                {
                    // 逐款文件比汇总表更细，优先采用
                    map[appId] = snapshot;
                }
            });

            LastReused = reused;
        }

        /// <summary>文件的「版本戳」：修改时间 + 大小。Steam 重写文件时两者都会变。</summary>
        private static long Stamp(string path)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists == false ? 0 : info.LastWriteTimeUtc.Ticks ^ (info.Length << 20);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private sealed class CachedFile
        {
            public CachedFile(long key, AchievementSnapshot snapshot)
            {
                Key = key;
                Snapshot = snapshot;
            }

            public long Key { get; }

            public AchievementSnapshot Snapshot { get; }
        }

        private static readonly Dictionary<string, CachedFile> FileCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly object FileCacheGate = new();

        /// <summary>上一轮 Load 里有多少个文件是直接复用缓存、没有重新解析的（只用于日志）。</summary>
        public static int LastReused { get; private set; }

        private static AchievementSnapshot ReadFile(uint appId, string path)
        {
            try
            {
                using var file = File.OpenRead(path);
                using var gzip = new GZipStream(file, CompressionMode.Decompress);
                using var reader = new StreamReader(gzip, Encoding.UTF8);
                return ParsePayload(appId, reader.ReadToEnd());
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>解析一份 user_achievements 载荷（已解压的 JSON）。测试直接调它。</summary>
        internal static AchievementSnapshot ParsePayload(uint appId, string json)
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("data", out JsonElement data) == false)
            {
                return null;
            }

                int unlocked = 0;
                int total = 0;
                if (data.TryGetProperty("achievements", out JsonElement achievements) == true &&
                    achievements.ValueKind == JsonValueKind.Object)
                {
                    // 这份载荷里列的是该 App 的全部成就（已解锁的 unlocked=true，没拿到的在但为 false），
                    // 所以条目数就是总数 —— 界面上「已全解锁 75/75」要用它。
                    foreach (JsonProperty achievement in achievements.EnumerateObject())
                    {
                        total++;

                        if (achievement.Value.TryGetProperty("unlocked", out JsonElement flag) == true &&
                            flag.ValueKind == JsonValueKind.True)
                        {
                            unlocked++;
                        }
                    }
                }

                bool complete = false;
                if (data.TryGetProperty("groups", out JsonElement groups) == true &&
                    groups.ValueKind == JsonValueKind.Object)
                {
                    bool baseDone = false;
                    bool anyLeft = false;

                    foreach (JsonProperty group in groups.EnumerateObject())
                    {
                        if (group.Value.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        bool achievable = group.Value.TryGetProperty("is_achievable", out JsonElement achievableFlag) == false ||
                                          achievableFlag.ValueKind != JsonValueKind.False;
                        bool done = group.Value.TryGetProperty("is_completed", out JsonElement doneFlag) == true &&
                                    doneFlag.ValueKind == JsonValueKind.True;

                        if (group.Name == "0")
                        {
                            baseDone = done;
                        }
                        else if (achievable == true && done == false)
                        {
                            // DLC 里还有没拿的，就不能算「已全解锁」
                            anyLeft = true;
                        }
                    }

                    complete = baseDone == true && anyLeft == false;
                }

                return new AchievementSnapshot
                {
                    AppId = appId,
                    Unlocked = unlocked,
                    Total = total,
                    Complete = complete,
                    Known = true,
                };
        }

        private static uint ParseAppId(string path)
        {
            // achievements_<appid>_user_achievements_<steamid>-<hash>.cachedmsg
            string name = Path.GetFileName(path);
            int start = name.IndexOf('_');
            int end = name.IndexOf(UserAchievementsSuffix, StringComparison.Ordinal);
            if (start < 0 || end <= start)
            {
                return 0;
            }

            return uint.TryParse(name.AsSpan(start + 1, end - start - 1), out uint appId) ? appId : 0;
        }

        private static int ReadInt(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) == true && value.ValueKind == JsonValueKind.Number
                ? value.GetInt32()
                : 0;
        }

        /// <summary>找到「当前登录账号」的 userdata 目录。</summary>
        private static string ResolveActiveUserData()
        {
            try
            {
                string steam = null;
                object path = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null);
                if (path is string text && text.Length > 0)
                {
                    steam = text.Replace('/', '\\');
                }

                if (string.IsNullOrEmpty(steam) == true || Directory.Exists(steam) == false)
                {
                    return null;
                }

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
                        string folder = Path.Combine(userdata, accountId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        if (Directory.Exists(folder) == true)
                        {
                            return folder;
                        }
                    }
                }

                // 没登录时退回「最近写过东西的那个账号目录」
                string best = null;
                DateTime bestStamp = DateTime.MinValue;
                foreach (string candidate in Directory.GetDirectories(userdata))
                {
                    var stamp = Directory.GetLastWriteTimeUtc(candidate);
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
