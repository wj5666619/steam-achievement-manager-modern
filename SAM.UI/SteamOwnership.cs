/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace SAM.UI
{
    /// <summary>一次「自有库」判定的结果：拿到就是 Known，拿不到（没 key / 网络不通 / key 无效）就 Reason 说明原因。</summary>
    public sealed class OwnershipSnapshot
    {
        public bool Known { get; init; }

        /// <summary>没拿到时的原因（用于界面提示与日志）。</summary>
        public string Reason { get; init; }

        /// <summary>该账户真正拥有的 AppID（家人共享的不在这里）。</summary>
        public HashSet<uint> Owned { get; init; } = new();

        public int Count => this.Owned.Count;

        /// <summary>只有拿得到自有集合时才敢说「共享」，否则一律返回 false，宁可不错标。</summary>
        public bool IsShared(uint appId) => this.Known == true && this.Owned.Contains(appId) == false;

        public static readonly OwnershipSnapshot Unknown = new() { Known = false, Reason = "no-key" };
    }

    /// <summary>
    /// 「这款到底是不是我的」—— Steam 客户端的 IsSubscribedApp 对家人共享也返回 true，
    /// 本机也没有任何文件落盘授权信息，所以唯一的真值来源是 Steam Web API 的
    /// IPlayerService/GetOwnedGames（需要一枚免费的 Web API Key，存在 settings.json 里）。
    ///
    /// 拿到自有 AppID 集合后：
    ///   · 全库照常列出（家人共享的也在）；
    ///   · 不在集合里的标记为「共享」，列表里带出来；
    ///   · 没有 key / 拉取失败时一律不标注（Known=false），绝不瞎猜。
    /// </summary>
    public static class SteamOwnership
    {
        /// <summary>自有集合缓存 12 小时：买了新游戏最多等半天，换来每次启动零网络。</summary>
        private const int TtlHours = 12;

        private const string Endpoint = "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/";

        public static string ApiKey
        {
            get
            {
                string fromEnv = Environment.GetEnvironmentVariable("SAM_WEBAPI_KEY");
                if (string.IsNullOrWhiteSpace(fromEnv) == false)
                {
                    return fromEnv.Trim();
                }

                string stored = AppSettings.SteamApiKey;
                return string.IsNullOrWhiteSpace(stored) == true ? null : stored.Trim();
            }
        }

        public static bool HasKey => string.IsNullOrWhiteSpace(ApiKey) == false;

        private static string CachePath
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

                    return Path.Combine(root, "SAM-Modern", "owned-apps.json");
                }
                catch (Exception)
                {
                    return null;
                }
            }
        }

        public static void Forget()
        {
            try
            {
                string path = CachePath;
                if (string.IsNullOrEmpty(path) == false && File.Exists(path) == true)
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 拿自有库集合：先看缓存（同一账户、12 小时内直接复用），否则联网问 GetOwnedGames。
        /// 整个过程最多等 8 秒，失败就返回 Known=false，绝不让扫描卡住。
        /// </summary>
        public static OwnershipSnapshot Load(ulong steamId, bool refresh)
        {
            if (steamId == 0)
            {
                return new OwnershipSnapshot { Known = false, Reason = "no-steamid" };
            }

            if (refresh == false)
            {
                if (TryReadCache(steamId, out OwnershipSnapshot cached) == true)
                {
                    return cached;
                }
            }

            string key = ApiKey;
            if (string.IsNullOrWhiteSpace(key) == true)
            {
                return OwnershipSnapshot.Unknown;
            }

            try
            {
                if (TryFetch(key, steamId, out HashSet<uint> owned, out string reason) == false)
                {
                    return new OwnershipSnapshot { Known = false, Reason = reason };
                }

                SaveCache(steamId, owned);
                Log.Write("owned", $"{owned.Count} 款自有（steamid {steamId}）");
                return new OwnershipSnapshot { Known = true, Owned = owned };
            }
            catch (Exception exception)
            {
                return new OwnershipSnapshot { Known = false, Reason = exception.GetType().Name };
            }
        }

        private static bool TryFetch(string key, ulong steamId, out HashSet<uint> owned, out string reason)
        {
            owned = new HashSet<uint>();
            reason = null;

            // 自测用：SAM_WEBAPI_ENDPOINT 可以把请求指到本地桩服务，验证「标注共享」这条链路。
            string endpoint = Environment.GetEnvironmentVariable("SAM_WEBAPI_ENDPOINT");
            if (string.IsNullOrWhiteSpace(endpoint) == true)
            {
                endpoint = Endpoint;
            }

            string url = string.Format(
                CultureInfo.InvariantCulture,
                "{0}?key={1}&steamid={2}&include_appinfo=0&include_played_free_games=1&format=json",
                endpoint.TrimEnd('/') + "/",
                Uri.EscapeDataString(key),
                steamId.ToString(CultureInfo.InvariantCulture));

            using var http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(8);

            using HttpResponseMessage response = http.GetAsync(url).GetAwaiter().GetResult();
            string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (response.IsSuccessStatusCode == false)
            {
                // 403 = key 无效或没开；429 = 请求太密。都只影响标注，不影响解锁。
                reason = "http-" + (int)response.StatusCode;
                return false;
            }

            using JsonDocument document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("response", out JsonElement root) == false)
            {
                reason = "bad-body";
                return false;
            }

            if (root.TryGetProperty("games", out JsonElement games) == true && games.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement game in games.EnumerateArray())
                {
                    if (game.TryGetProperty("appid", out JsonElement appId) == true &&
                        appId.TryGetUInt32(out uint id) == true)
                    {
                        owned.Add(id);
                    }
                }

                return true;
            }

            // 没有 games 字段：资料/库不公开，或者这个 key 看不到该账户。
            reason = "no-games";
            return false;
        }

        private static bool TryReadCache(ulong steamId, out OwnershipSnapshot snapshot)
        {
            snapshot = null;

            try
            {
                string path = CachePath;
                if (string.IsNullOrEmpty(path) == true || File.Exists(path) == false)
                {
                    return false;
                }

                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
                JsonElement root = document.RootElement;

                if (root.TryGetProperty("steamId", out JsonElement idElement) == false ||
                    idElement.TryGetUInt64(out ulong cachedId) == false ||
                    cachedId != steamId)
                {
                    return false;
                }

                if (root.TryGetProperty("savedAt", out JsonElement savedElement) == false ||
                    savedElement.TryGetInt64(out long savedAt) == false)
                {
                    return false;
                }

                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (now - savedAt > TtlHours * 3600L || savedAt > now + 600)
                {
                    return false;
                }

                if (root.TryGetProperty("apps", out JsonElement apps) == false || apps.ValueKind != JsonValueKind.Array)
                {
                    return false;
                }

                var owned = new HashSet<uint>();
                foreach (JsonElement item in apps.EnumerateArray())
                {
                    if (item.TryGetUInt32(out uint appId) == true)
                    {
                        owned.Add(appId);
                    }
                }

                if (owned.Count == 0)
                {
                    return false;
                }

                snapshot = new OwnershipSnapshot { Known = true, Owned = owned };
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void SaveCache(ulong steamId, HashSet<uint> owned)
        {
            try
            {
                string path = CachePath;
                if (string.IsNullOrEmpty(path) == true)
                {
                    return;
                }

                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                var apps = new List<uint>(owned);
                apps.Sort();

                using var stream = File.Create(path);
                using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
                writer.WriteStartObject();
                writer.WriteNumber("steamId", steamId);
                writer.WriteNumber("savedAt", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                writer.WriteStartArray("apps");
                foreach (uint appId in apps)
                {
                    writer.WriteNumberValue(appId);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }
            catch (Exception)
            {
                // 缓存写不下只是下次再拉一遍，不影响功能
            }
        }
    }
}
