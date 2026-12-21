using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SAM.UI
{
    /// <summary>一款游戏的本地已知信息（名字 / 类型 / 是否属于我 / 是否有成就数据），
    /// 可以整体缓存起来，下一次扫描不用再挨个问 Steam。</summary>
    public sealed class LibraryEntry
    {
        public uint AppId { get; set; }
        public string Name { get; set; }
        public string Type { get; set; }
        public bool Owned { get; set; } = true;
        public bool HasStats { get; set; }
        public long Stamp { get; set; }

        /// <summary>8.10.0：这款已经全解锁（扫描时标注，缓存里不参与判断）。</summary>
        public bool Completed { get; set; }

        /// <summary>标注用的进度（已解锁/总数）。</summary>
        public int Unlocked { get; set; }

        public int Total { get; set; }

        /// <summary>8.17.0：家人共享（不是这个账号买的）。每轮扫描按 Web API 的自有集合现算，不进缓存。</summary>
        public bool Shared { get; set; }
    }

    /// <summary>
    /// 扫描结果缓存：写在 %LOCALAPPDATA%\SAM-Modern\library-cache.json。
    /// 名字、类型这类东西一年也不会变，缓存 7 天足够，过期字段再问 Steam。
    /// </summary>
    public static class ScanCache
    {
        private const int TtlDays = 7;

        /// <summary>测试用：把缓存目录指到临时路径，避免动到用户真实的名单。</summary>
        public static string RootOverride { get; set; }

        private static string Root
        {
            get
            {
                if (string.IsNullOrEmpty(RootOverride) == false)
                {
                    return RootOverride;
                }

                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrEmpty(root) == true ? null : Path.Combine(root, "SAM-Modern");
            }
        }

        /// <summary>缓存文件路径；LOCALAPPDATA 不可用时返回 null（缓存直接关闭，不影响扫描）。</summary>
        public static string FilePath
        {
            get
            {
                try
                {
                    string root = Root;
                    if (string.IsNullOrEmpty(root) == true)
                    {
                        return null;
                    }

                    return Path.Combine(root, "library-cache.json");
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>载入缓存；坏文件直接当没有。</summary>
        /// <summary>「重新扫描」用：把本地名单缓存整份删掉，下次扫描全部重新问 Steam 和磁盘。</summary>
        public static void Clear()
        {
            try
            {
                string path = FilePath;
                if (string.IsNullOrEmpty(path) == false && File.Exists(path) == true)
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // 删不掉只是下次继续复用旧名单，不影响功能
            }
        }

        public static Dictionary<uint, LibraryEntry> Load()
        {
            var map = new Dictionary<uint, LibraryEntry>();

            string path = FilePath;
            if (string.IsNullOrEmpty(path) == true || File.Exists(path) == false)
            {
                return map;
            }

            try
            {
                var stale = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (TtlDays * 86400L);
                using var stream = File.OpenRead(path);
                using var document = JsonDocument.Parse(stream);

                foreach (JsonProperty property in document.RootElement.EnumerateObject())
                {
                    if (uint.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == false)
                    {
                        continue;
                    }

                    JsonElement value = property.Value;
                    long stamp = value.TryGetProperty("stamp", out JsonElement stampElement) == true ? stampElement.GetInt64() : 0;
                    if (stamp < stale)
                    {
                        continue;
                    }

                    map[appId] = new LibraryEntry
                    {
                        AppId = appId,
                        Name = value.TryGetProperty("name", out JsonElement nameElement) == true ? nameElement.GetString() : null,
                        Type = value.TryGetProperty("type", out JsonElement typeElement) == true ? typeElement.GetString() : null,
                        Owned = value.TryGetProperty("owned", out JsonElement ownedElement) == false || ownedElement.GetBoolean() == true,
                        HasStats = value.TryGetProperty("hasStats", out JsonElement statsElement) == true && statsElement.GetBoolean() == true,
                        Completed = value.TryGetProperty("completed", out JsonElement completedElement) == true && completedElement.GetBoolean() == true,
                        Unlocked = value.TryGetProperty("unlocked", out JsonElement unlockedElement) == true ? unlockedElement.GetInt32() : 0,
                        Total = value.TryGetProperty("total", out JsonElement totalElement) == true ? totalElement.GetInt32() : 0,
                        Stamp = stamp,
                    };
                }
            }
            catch (Exception)
            {
                map.Clear();
            }

            return map;
        }

        /// <summary>
        /// 8.10.1：子进程确认「一条都没得写」= 这款已经全解锁。结论单独存一份
        /// （`completed.json`），「重新扫描」清名单缓存时不会把它一起清掉。
        /// </summary>
        public static void MarkCompleted(IEnumerable<uint> appIds)
        {
            if (appIds == null)
            {
                return;
            }

            var wanted = new HashSet<uint>(appIds);
            if (wanted.Count == 0)
            {
                return;
            }

            Dictionary<uint, long> done = LoadCompleted();
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            foreach (uint appId in wanted)
            {
                done[appId] = now;
            }

            SaveCompleted(done);
        }

        /// <summary>读「已确认全解锁」的 AppID 集合（不吃 TTL：解锁了就不会退回去）。</summary>
        public static Dictionary<uint, long> LoadCompleted()
        {
            var map = new Dictionary<uint, long>();
            string path = CompletedPath;
            if (string.IsNullOrEmpty(path) == true || File.Exists(path) == false)
            {
                return map;
            }

            try
            {
                using var stream = File.OpenRead(path);
                using var document = JsonDocument.Parse(stream);
                foreach (JsonProperty property in document.RootElement.EnumerateObject())
                {
                    if (uint.TryParse(property.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == true)
                    {
                        map[appId] = property.Value.ValueKind == JsonValueKind.Number ? property.Value.GetInt64() : 0;
                    }
                }
            }
            catch (Exception)
            {
                map.Clear();
            }

            return map;
        }

        private static void SaveCompleted(Dictionary<uint, long> map)
        {
            try
            {
                string path = CompletedPath;
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                var builder = new System.Text.StringBuilder(32 + map.Count * 24);
                builder.Append('{');
                bool first = true;
                foreach (KeyValuePair<uint, long> pair in map)
                {
                    if (first == false)
                    {
                        builder.Append(',');
                    }

                    first = false;
                    builder.Append('"').Append(pair.Key.ToString(CultureInfo.InvariantCulture)).Append("\":").Append(pair.Value.ToString(CultureInfo.InvariantCulture));
                }

                builder.Append('}');
                File.WriteAllText(path, builder.ToString());
            }
            catch (Exception)
            {
            }
        }

        public static string CompletedPath => Path.Combine(
            Root ?? string.Empty,
            "completed.json");

        /// <summary>8.11.0：「这一份候选名单刚扫过」的快照标记，短 TTL，用来秒回复用上一轮结论。</summary>
        public static string SnapshotPath => Path.Combine(
            Root ?? string.Empty,
            "scan-snapshot.json");

        /// <summary>快照复用的有效期：6 小时。买了新游戏、共享变了，最多错 6 小时。</summary>
        private const long SnapshotTtlSeconds = 6 * 3600L;

        /// <summary>写下「候选名单哈希 + 时间」，下一轮名单没变就直接复用缓存里的拥有关系。</summary>
        public static void SaveSnapshot(string hash, int count)
        {
            try
            {
                string path = SnapshotPath;
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                File.WriteAllText(path, "{\"at\":" + now.ToString(CultureInfo.InvariantCulture) +
                                       ",\"count\":" + count.ToString(CultureInfo.InvariantCulture) +
                                       ",\"hash\":\"" + hash + "\"}");
            }
            catch (Exception)
            {
            }
        }

        /// <summary>名单没变、且是 6 小时内扫的，才允许跳过 IPC。</summary>
        public static bool IsSnapshotFresh(string hash, int count)
        {
            try
            {
                string path = SnapshotPath;
                if (string.IsNullOrEmpty(path) == true || File.Exists(path) == false)
                {
                    return false;
                }

                using var stream = File.OpenRead(path);
                using var document = JsonDocument.Parse(stream);
                JsonElement root = document.RootElement;

                long at = root.TryGetProperty("at", out JsonElement atElement) == true ? atElement.GetInt64() : 0;
                int cachedCount = root.TryGetProperty("count", out JsonElement countElement) == true ? countElement.GetInt32() : 0;
                string cachedHash = root.TryGetProperty("hash", out JsonElement hashElement) == true ? hashElement.GetString() : null;

                if (string.Equals(cachedHash, hash, StringComparison.Ordinal) == false || cachedCount != count)
                {
                    return false;
                }

                long age = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - at;
                return age >= 0 && age <= SnapshotTtlSeconds;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>写回缓存；失败就当没缓存，不打扰用户。</summary>
        public static void Save(IEnumerable<LibraryEntry> entries)
        {
            string path = FilePath;
            if (string.IsNullOrEmpty(path) == true)
            {
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                // 手写 JSON：JsonSerializer 第一次序列化要反射建契约，实测要 250 ms，
                // 而这份缓存只有几十~几千条，手拼比它快两个数量级。
                var builder = new System.Text.StringBuilder(256 + entries.Count() * 96);
                builder.Append('{');
                bool first = true;

                foreach (LibraryEntry entry in entries)
                {
                    // 8.11.0：名字为空的（未拥有 / Steam 没给名）也照存 —— 拥有关系是下一轮
                    // 秒回复用的关键，不存就永远要再问一遍 IPC。
                    if (first == false)
                    {
                        builder.Append(',');
                    }

                    first = false;
                    builder.Append('"').Append(entry.AppId.ToString(CultureInfo.InvariantCulture)).Append("\":{");
                    builder.Append("\"name\":").Append(Quote(entry.Name)).Append(',');
                    builder.Append("\"type\":").Append(Quote(entry.Type)).Append(',');
                    builder.Append("\"owned\":").Append(entry.Owned == true ? "true" : "false").Append(',');
                    builder.Append("\"hasStats\":").Append(entry.HasStats == true ? "true" : "false").Append(',');
                    if (entry.Completed == true)
                    {
                        builder.Append("\"completed\":true,");
                    }

                    if (entry.Unlocked > 0)
                    {
                        builder.Append("\"unlocked\":").Append(entry.Unlocked.ToString(CultureInfo.InvariantCulture)).Append(',');
                    }

                    if (entry.Total > 0)
                    {
                        builder.Append("\"total\":").Append(entry.Total.ToString(CultureInfo.InvariantCulture)).Append(',');
                    }

                    builder.Append("\"stamp\":").Append(entry.Stamp.ToString(CultureInfo.InvariantCulture));
                    builder.Append('}');
                }

                builder.Append('}');
                File.WriteAllText(path, builder.ToString());
            }
            catch (Exception)
            {
            }
        }
        private static string Quote(string value)
        {
            if (string.IsNullOrEmpty(value) == true)
            {
                return "null";
            }

            var builder = new System.Text.StringBuilder(value.Length + 8);
            builder.Append('"');

            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < ' ')
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }

            builder.Append('"');
            return builder.ToString();
        }
    }
}
