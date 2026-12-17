using System;
using System.Collections.Generic;
using System.Globalization;

namespace SAM.Batch
{
    /// <summary>一款待处理的游戏。</summary>
    internal sealed class GameEntry
    {
        public uint AppId { get; init; }
        public string Name { get; init; }
        public bool HasAchievementData { get; init; }
        public int RowIndex { get; set; } = -1;

        public override string ToString() => $"{Name} ({AppId})";
    }

    /// <summary>
    /// 扫描「我 Steam 库里真实存在的游戏」：
    /// 名单来自 SAM.UI.SteamLibrary（appcache\librarycache 的每款库内游戏目录 +
    /// localconfig 的 apps 段 + 已安装 manifest + 有成就定义的缓存），
    /// 是否已拥有仍交给 Steam 客户端判定（SteamApps008.IsSubscribedApp）。
    ///
    /// quickOnly=true 时只保留本机已有成就数据（stats / achievementscache）的游戏，
    /// 适合先快速跑一遍能真正写成就的那些。
    /// </summary>
    internal static class GameScanner
    {
        public static List<GameEntry> Scan(API.Client client, bool quickOnly)
        {
            var entries = new List<GameEntry>();

            string steamPath = null;
            try
            {
                steamPath = API.Steam.GetInstallPath();
            }
            catch (Exception)
            {
            }

            if (string.IsNullOrEmpty(steamPath) == true)
            {
                steamPath = SAM.UI.SteamLibrary.GetInstallPath();
            }

            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return entries;
            }

            var ids = SAM.UI.SteamLibrary.GetCandidateAppIds(steamPath);

            foreach (uint appId in ids)
            {
                bool owned;
                try
                {
                    owned = client.SteamApps008.IsSubscribedApp(appId);
                }
                catch (Exception)
                {
                    continue;
                }

                if (owned == false)
                {
                    continue;
                }

                if (IsGameType(client, appId) == false)
                {
                    continue;
                }

                bool hasData = SAM.UI.SteamLibrary.HasLocalAchievementData(steamPath, appId);
                if (quickOnly == true && hasData == false)
                {
                    continue;
                }

                string displayName = null;
                try
                {
                    displayName = client.SteamApps001.GetAppData(appId, "name");
                }
                catch (Exception)
                {
                    // 名字拿不到就用 AppID，不影响解锁
                }

                entries.Add(new GameEntry
                {
                    AppId = appId,
                    Name = string.IsNullOrWhiteSpace(displayName) == true
                        ? appId.ToString(CultureInfo.InvariantCulture)
                        : displayName,
                    HasAchievementData = hasData,
                });
            }

            entries.Sort((a, b) =>
            {
                if (a.HasAchievementData != b.HasAchievementData)
                {
                    return a.HasAchievementData ? -1 : 1; // 有成就数据的排前面
                }

                return string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });

            return entries;
        }

        /// <summary>只保留游戏本体（含 beta / 应用程序），排除 DLC、原声集、工具、试玩。</summary>
        private static bool IsGameType(API.Client client, uint appId)
        {
            string type;

            try
            {
                type = client.SteamApps001.GetAppData(appId, "type");
            }
            catch (Exception)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(type) == true)
            {
                return true;
            }

            return type.Equals("game", StringComparison.OrdinalIgnoreCase) == true ||
                   type.Equals("beta", StringComparison.OrdinalIgnoreCase) == true ||
                   type.Equals("application", StringComparison.OrdinalIgnoreCase) == true;
        }
    }
}
