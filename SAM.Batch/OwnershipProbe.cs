using System;

namespace SAM.Batch
{
    /// <summary>
    /// 8.11.0：把「这款 App 是什么类型、叫什么名字」这两件 IPC 小事从扫描主流程里拆出来。
    /// 逻辑没变，只是让 GameScanner 只剩流程，出问题好定位。
    /// </summary>
    internal static class OwnershipProbe
    {
        /// <summary>Steam 的 appinfo type 里，只有这三种算「玩家库里的游戏」。</summary>
        public static bool IsGameType(string type)
        {
            if (string.IsNullOrWhiteSpace(type) == true)
            {
                return true;
            }

            return type.Equals("game", StringComparison.OrdinalIgnoreCase) == true ||
                   type.Equals("beta", StringComparison.OrdinalIgnoreCase) == true ||
                   type.Equals("application", StringComparison.OrdinalIgnoreCase) == true;
        }

        /// <summary>类型：缓存里有就不再问 Steam（DLC / 原声那几百款每轮能省几百次 IPC）。</summary>
        public static string ReadType(API.Client client, uint appId, string cachedType)
        {
            if (string.IsNullOrWhiteSpace(cachedType) == false)
            {
                return cachedType;
            }

            try
            {
                return client.SteamApps001.GetAppData(appId, "type");
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>名字：拿不到就回 null，界面上退化成 AppID，不影响解锁。</summary>
        public static string ReadName(API.Client client, uint appId)
        {
            try
            {
                return client.SteamApps001.GetAppData(appId, "name");
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
