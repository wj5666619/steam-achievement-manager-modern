/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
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
        }

        private static Model _Model;

        private static string SettingsPath
        {
            get
            {
                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "SAM-Modern");
                return Path.Combine(directory, "settings.json");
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
