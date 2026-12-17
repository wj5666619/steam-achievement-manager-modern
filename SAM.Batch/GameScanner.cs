using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SAM.Batch
{
    /// <summary>一款待处理的游戏。</summary>
    internal sealed class GameEntry
    {
        public uint AppId { get; init; }
        public string Name { get; init; }
        public int RowIndex { get; set; } = -1;

        public override string ToString() => $"{Name} ({AppId})";
    }

    /// <summary>
    /// 扫描本地 “有成就定义” 的已拥有游戏。
    /// 依据是 Steam 的成就定义缓存 appcache\stats\UserGameStatsSchema_&lt;appId&gt;.bin ——
    /// 只有存在这个文件的游戏，SAM 才能读到成就列表，其余游戏即使启动了也做不了任何事。
    /// </summary>
    internal static class GameScanner
    {
        private const string SchemaPrefix = "UserGameStatsSchema_";

        public static List<GameEntry> Scan(API.Client client)
        {
            var entries = new List<GameEntry>();

            string steamPath = API.Steam.GetInstallPath();
            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return entries;
            }

            string statsDirectory = Path.Combine(steamPath, "appcache", "stats");
            if (Directory.Exists(statsDirectory) == false)
            {
                return entries;
            }

            var ids = new SortedSet<uint>();
            foreach (string file in Directory.EnumerateFiles(statsDirectory, SchemaPrefix + "*.bin"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string idText = name.Substring(SchemaPrefix.Length);
                if (uint.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == true &&
                    appId > 0)
                {
                    ids.Add(appId);
                }
            }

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
                });
            }

            entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return entries;
        }
    }
}
