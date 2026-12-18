using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
    }

    /// <summary>
    /// 扫描结果缓存：写在 %LOCALAPPDATA%\SAM-Modern\library-cache.json。
    /// 名字、类型这类东西一年也不会变，缓存 7 天足够，过期字段再问 Steam。
    /// </summary>
    public static class ScanCache
    {
        private const int TtlDays = 7;

        /// <summary>缓存文件路径；LOCALAPPDATA 不可用时返回 null（缓存直接关闭，不影响扫描）。</summary>
        public static string FilePath
        {
            get
            {
                try
                {
                    string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrEmpty(root) == true)
                    {
                        return null;
                    }

                    return Path.Combine(root, "SAM-Modern", "library-cache.json");
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        /// <summary>载入缓存；坏文件直接当没有。</summary>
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

                var payload = new Dictionary<string, object>();
                foreach (LibraryEntry entry in entries)
                {
                    if (string.IsNullOrEmpty(entry.Name) == true)
                    {
                        continue;
                    }

                    payload[entry.AppId.ToString(CultureInfo.InvariantCulture)] = new
                    {
                        name = entry.Name,
                        type = entry.Type,
                        owned = entry.Owned,
                        stamp = entry.Stamp,
                    };
                }

                File.WriteAllText(path, JsonSerializer.Serialize(payload));
            }
            catch (Exception)
            {
            }
        }
    }
}
