/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SAM.UI
{
    /// <summary>用户设置（目前只有界面语言），四个 exe 共用一份，放在 %APPDATA%\SAM-Modern。</summary>
    public static class AppSettings
    {
        private sealed class Model
        {
            [JsonPropertyName("language")]
            public string Language { get; set; }

            /// <summary>上次成功下载更新的源主机（例如 gh-proxy.org），下次排到前面。</summary>
            [JsonPropertyName("updateSource")]
            public string UpdateSource { get; set; }

            /// <summary>上次成功应答的清单源主机（例如 cdn.jsdelivr.net），检查更新时先问它。</summary>
            [JsonPropertyName("updateManifestSource")]
            public string UpdateManifestSource { get; set; }

            /// <summary>Steam Web API Key（可选）：用来区分自有游戏与家人共享，只存在本机。</summary>
            [JsonPropertyName("steamApiKey")]
            public string SteamApiKey { get; set; }

            /// <summary>8.20.0：整库跑完的推送地址（Telegram / Discord / ntfy / Bark 都认），空表示不推。</summary>
            [JsonPropertyName("webhook")]
            public string Webhook { get; set; }

            /// <summary>8.20.0：每日挂时长的目标分钟数；0 表示不限。</summary>
            [JsonPropertyName("idleDailyGoalMinutes")]
            public int IdleDailyGoalMinutes { get; set; }

            /// <summary>8.21.0：启用全局热键（Ctrl+Alt+B 批量 / I 挂时长 / U 撤销）。</summary>
            [JsonPropertyName("hotkeys")]
            public bool Hotkeys { get; set; } = true;

            /// <summary>8.21.0：扫描时同时问 Steam 的连接数；0 = 自动（4）。</summary>
            [JsonPropertyName("scanConnections")]
            public int ScanConnections { get; set; }

            /// <summary>8.21.0：批量并发子进程数；0 = 按内存/CPU 自动。</summary>
            [JsonPropertyName("batchWorkers")]
            public int BatchWorkers { get; set; }

            /// <summary>8.21.0：更新通道 stable / beta；beta 才接受带 -beta 的预发布版本。</summary>
            [JsonPropertyName("channel")]
            public string Channel { get; set; } = "stable";

            /// <summary>8.21.0：免打扰时段（HH:mm），两端都填且相等表示不启用。</summary>
            [JsonPropertyName("silentFrom")]
            public string SilentFrom { get; set; } = "";

            [JsonPropertyName("silentTo")]
            public string SilentTo { get; set; } = "";

            /// <summary>8.21.0：三类通知事件各自开关（跑完默认开，开始/失败可按需关）。</summary>
            [JsonPropertyName("notifyStart")]
            public bool NotifyStart { get; set; }

            [JsonPropertyName("notifyDone")]
            public bool NotifyDone { get; set; } = true;

            [JsonPropertyName("notifyFail")]
            public bool NotifyFail { get; set; } = true;

            /// <summary>8.21.0：上次用的筛选预设名（启动时恢复）。</summary>
            [JsonPropertyName("filterPreset")]
            public string FilterPreset { get; set; } = "";

            /// <summary>主窗口（库视图）上次的位置与尺寸，"x,y,w,h"；空表示用默认居中。</summary>
            [JsonPropertyName("pickerBounds")]
            public string PickerBounds { get; set; } = "";

            /// <summary>成就管理器上次的位置与尺寸，"x,y,w,h"；空表示用默认居中。</summary>
            [JsonPropertyName("managerBounds")]
            public string ManagerBounds { get; set; } = "";

            /// <summary>8.23.0：用户在库视图里星标收藏的 AppID，排序时置顶。</summary>
            [JsonPropertyName("favoriteAppIds")]
            public List<uint> FavoriteAppIds { get; set; } = new();

            /// <summary>8.24.0：库视图是否用卡片磁贴；false 为紧凑列表。</summary>
            [JsonPropertyName("pickerCardsView")]
            public bool PickerCardsView { get; set; } = true;

            /// <summary>永久排除的 AppID：批量解锁与挂机都跳过，不参与执行队列。</summary>
            [JsonPropertyName("blacklistAppIds")]
            public List<uint> BlacklistAppIds { get; set; } = new();

            /// <summary>解锁节奏：款间 / 条间基础间隔（毫秒），0 = 不等待。</summary>
            [JsonPropertyName("unlockDelayMs")]
            public int UnlockDelayMs { get; set; }

            /// <summary>解锁节奏：在基础间隔上叠加的随机抖动上限（毫秒）。</summary>
            [JsonPropertyName("unlockJitterMs")]
            public int UnlockJitterMs { get; set; }
        }

        private static Model _Model;

        private static string SettingsPath
        {
            get
            {
                return AppPaths.Config("settings.json");
            }
        }

        private static Model Instance
        {
            get
            {
                if (_Model != null)
                {
                    return _Model;
                }

                try
                {
                    string path = SettingsPath;
                    if (File.Exists(path) == true)
                    {
                        _Model = JsonSerializer.Deserialize<Model>(File.ReadAllText(path));
                    }
                }
                catch (Exception)
                {
                    // 设置文件读坏了就当没有，用默认值，别影响启动。
                }

                return _Model ??= new Model();
            }
        }

        public static string Language
        {
            get => Instance.Language;
            set => Instance.Language = value;
        }

        /// <summary>上次成功下载过的更新源主机；没有就是 null。</summary>
        public static string UpdateSource
        {
            get => Instance.UpdateSource;
            set => Instance.UpdateSource = value;
        }

        /// <summary>上次成功应答过的清单源主机；没有就是 null。</summary>
        public static string UpdateManifestSource
        {
            get => Instance.UpdateManifestSource;
            set => Instance.UpdateManifestSource = value;
        }

        /// <summary>Steam Web API Key（可选）；空表示没配，界面上就不标注家人共享。</summary>
        public static string SteamApiKey
        {
            get => Instance.SteamApiKey;
            set => Instance.SteamApiKey = value;
        }

        /// <summary>8.20.0：整库跑完的推送地址；空表示不推。</summary>
        public static string Webhook
        {
            get => Instance.Webhook;
            set => Instance.Webhook = value;
        }

        /// <summary>8.20.0：每日挂时长目标（分钟），0 表示不限。</summary>
        public static int IdleDailyGoalMinutes
        {
            get => Instance.IdleDailyGoalMinutes;
            set => Instance.IdleDailyGoalMinutes = value;
        }

        /// <summary>8.21.0：全局热键开关。</summary>
        public static bool Hotkeys
        {
            get => Instance.Hotkeys;
            set => Instance.Hotkeys = value;
        }

        /// <summary>8.21.0：扫描连接数，0 = 自动；取值会被夹到 1–16。</summary>
        public static int ScanConnections
        {
            get
            {
                int value = Instance.ScanConnections;
                return value <= 0 ? 0 : System.Math.Clamp(value, 1, 16);
            }
            set => Instance.ScanConnections = value;
        }

        /// <summary>8.21.0：批量并发，0 = 自动；取值会被夹到 1–16。</summary>
        public static int BatchWorkers
        {
            get
            {
                int value = Instance.BatchWorkers;
                return value <= 0 ? 0 : System.Math.Clamp(value, 1, 16);
            }
            set => Instance.BatchWorkers = value;
        }

        /// <summary>8.21.0：stable / beta。</summary>
        public static string Channel
        {
            get => string.Equals(Instance.Channel, "beta", System.StringComparison.OrdinalIgnoreCase) == true ? "beta" : "stable";
            set => Instance.Channel = value;
        }

        public static string SilentFrom
        {
            get => Instance.SilentFrom ?? "";
            set => Instance.SilentFrom = value;
        }

        public static string SilentTo
        {
            get => Instance.SilentTo ?? "";
            set => Instance.SilentTo = value;
        }

        public static bool NotifyStart
        {
            get => Instance.NotifyStart;
            set => Instance.NotifyStart = value;
        }

        public static bool NotifyDone
        {
            get => Instance.NotifyDone;
            set => Instance.NotifyDone = value;
        }

        public static bool NotifyFail
        {
            get => Instance.NotifyFail;
            set => Instance.NotifyFail = value;
        }

        public static string FilterPreset
        {
            get => Instance.FilterPreset ?? "";
            set => Instance.FilterPreset = value;
        }

        public static string PickerBounds
        {
            get => Instance.PickerBounds ?? "";
            set => Instance.PickerBounds = value;
        }

        public static string ManagerBounds
        {
            get => Instance.ManagerBounds ?? "";
            set => Instance.ManagerBounds = value;
        }

        /// <summary>库视图是否卡片磁贴；false 为紧凑列表。</summary>
        public static bool PickerCardsView
        {
            get => Instance.PickerCardsView;
            set => Instance.PickerCardsView = value;
        }

        /// <summary>8.23.0：该 AppID 是否被收藏。</summary>
        public static bool IsFavorite(uint appId)
        {
            var list = Instance.FavoriteAppIds;
            return list != null && list.Contains(appId);
        }

        /// <summary>8.23.0：切换收藏；返回 true 表示集合实际发生了变化。</summary>
        public static bool SetFavorite(uint appId, bool on)
        {
            var list = Instance.FavoriteAppIds ??= new List<uint>();
            bool exists = list.Contains(appId);
            if (on == true && exists == false)
            {
                list.Add(appId);
                return true;
            }

            if (on == false && exists == true)
            {
                list.Remove(appId);
                return true;
            }

            return false;
        }

        /// <summary>该 AppID 是否被永久拉黑（批量 / 挂机都跳过）。</summary>
        public static bool IsBlacklisted(uint appId)
        {
            var list = Instance.BlacklistAppIds;
            return list != null && list.Contains(appId);
        }

        /// <summary>加入 / 移出黑名单；返回集合是否实际变化。</summary>
        public static bool SetBlacklisted(uint appId, bool on)
        {
            var list = Instance.BlacklistAppIds ??= new List<uint>();
            bool exists = list.Contains(appId);
            if (on == true && exists == false)
            {
                list.Add(appId);
                return true;
            }

            if (on == false && exists == true)
            {
                list.Remove(appId);
                return true;
            }

            return false;
        }

        /// <summary>解锁基础间隔（毫秒，0=关）；夹到 0–60000。</summary>
        public static int UnlockDelayMs
        {
            get => System.Math.Clamp(Instance.UnlockDelayMs, 0, 60000);
            set => Instance.UnlockDelayMs = value;
        }

        /// <summary>解锁抖动上限（毫秒）；夹到 0–60000。</summary>
        public static int UnlockJitterMs
        {
            get => System.Math.Clamp(Instance.UnlockJitterMs, 0, 60000);
            set => Instance.UnlockJitterMs = value;
        }

        public static void Save()
        {
            try
            {
                string path = SettingsPath;
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(
                    path,
                    JsonSerializer.Serialize(Instance, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception)
            {
                // 存不下就算了，下次启动回到系统语言。
            }
        }
    }
}
