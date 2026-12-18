using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using SAM.UI;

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
    /// localconfig 的 apps 段 + 已安装 manifest + 有成就定义的缓存）。
    ///
    /// 速度上有三层优化（8.6.2）：
    /// 1. 先用一次目录遍历把「本地有成就数据」的 AppID 全收出来，而不是每款游戏各查一遍磁盘；
    ///    quickOnly 时这一步就能把绝大多数非游戏（原声、DLC、工具）挡在 Steam 调用之前。
    /// 2. 名字 / 类型 / 是否拥有 存在 %LOCALAPPDATA%\SAM-Modern\library-cache.json，7 天内不再问 Steam。
    /// 3. 剩下确实要问 Steam 的，用最多 3 条并行连接分片去问，而不是一条连接串行几百次。
    /// </summary>
    internal static class GameScanner
    {
        private const int MaxConnections = 3;

        public static List<GameEntry> Scan(API.Client client, bool quickOnly)
        {
            return Scan(client, quickOnly, null, CancellationToken.None);
        }

        public static List<GameEntry> Scan(API.Client client, bool quickOnly, Action<int, int, int> progress, CancellationToken token)
        {
            var watch = Stopwatch.StartNew();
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
                steamPath = SteamLibrary.GetInstallPath();
            }

            if (string.IsNullOrEmpty(steamPath) == true)
            {
                Trace("steam path not found");
                return entries;
            }

            // 快速模式没必要读注册表里那堆「见过的 App」，它们绝大多数是 DLC / 商店残留。
            List<uint> ids = SteamLibrary.GetCandidateAppIds(steamPath, quickOnly == false);
            long afterList = watch.ElapsedMilliseconds;

            HashSet<uint> withStats = null;
            Dictionary<uint, string> localNames = null;
            System.Threading.Tasks.Parallel.Invoke(
                () => withStats = SteamLibrary.CollectLocalAchievementAppIds(steamPath),
                () => localNames = SteamLibrary.CollectLocalNames(steamPath));

            if (withStats == null)
            {
                withStats = new HashSet<uint>();
            }

            if (localNames == null)
            {
                localNames = new Dictionary<uint, string>();
            }

            long afterStats = watch.ElapsedMilliseconds;

            if (quickOnly == true)
            {
                var filtered = new List<uint>(ids.Count);
                foreach (uint appId in ids)
                {
                    if (withStats.Contains(appId) == true)
                    {
                        filtered.Add(appId);
                    }
                }

                ids = filtered;
            }

            progress?.Invoke(0, ids.Count, 0);

            Dictionary<uint, LibraryEntry> cache = ScanCache.Load();
            long stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var resolved = new Dictionary<uint, LibraryEntry>(ids.Count);
            var pending = new List<uint>(ids.Count);

            foreach (uint appId in ids)
            {
                if (cache.TryGetValue(appId, out LibraryEntry known) == true && string.IsNullOrEmpty(known.Name) == false)
                {
                    resolved[appId] = known;
                }
                else if (localNames.TryGetValue(appId, out string installedName) == true && string.IsNullOrWhiteSpace(installedName) == false)
                {
                    // 已安装的游戏，appmanifest 里就有名字，不用再问 Steam。
                    resolved[appId] = new LibraryEntry
                    {
                        AppId = appId,
                        Name = installedName,
                        Owned = true,
                        HasStats = withStats.Contains(appId),
                    };
                }
                else
                {
                    pending.Add(appId);
                }
            }

            long afterCache = watch.ElapsedMilliseconds;

            // 真正要问 Steam 的部分：分片并行，每片一条独立连接。
            int connections = pending.Count < 60 ? 1 : Math.Min(MaxConnections, (pending.Count / 40) + 1);
            int finished = ids.Count - pending.Count;
            object gate = new object();
            var extras = new List<API.Client>();
            var threads = new List<Thread>();

            try
            {
                for (int slot = 0; slot < connections; slot++)
                {
                    API.Client worker = client;
                    if (slot > 0)
                    {
                        try
                        {
                            worker = new API.Client();
                            worker.Initialize(0);
                            extras.Add(worker);
                        }
                        catch (Exception)
                        {
                            worker = null;
                        }
                    }

                    if (worker == null)
                    {
                        continue;
                    }

                    API.Client bound = worker;
                    int offset = slot;

                    var thread = new Thread(() =>
                    {
                        for (int index = offset; index < pending.Count; index += connections)
                        {
                            if (token.IsCancellationRequested == true)
                            {
                                return;
                            }

                            uint appId = pending[index];
                            LibraryEntry found = Query(bound, appId, quickOnly);
                            found.HasStats = withStats.Contains(appId);

                            lock (gate)
                            {
                                resolved[appId] = found;
                                finished++;
                                if (finished % 8 == 0 || finished == ids.Count)
                                {
                                    progress?.Invoke(finished, ids.Count, resolved.Count);
                                }
                            }
                        }
                    });

                    thread.IsBackground = true;
                    threads.Add(thread);
                    thread.Start();
                }

                foreach (Thread thread in threads)
                {
                    thread.Join();
                }
            }
            finally
            {
                foreach (API.Client extra in extras)
                {
                    try
                    {
                        extra.Dispose();
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            long afterQuery = watch.ElapsedMilliseconds;

            // 缓存里没有「本轮磁盘上有没有成就数据」，一律以这次遍历到的为准（统计文件随时会新增）。
            foreach (LibraryEntry cached in resolved.Values)
            {
                cached.HasStats = withStats.Contains(cached.AppId);
            }

            var keep = new List<LibraryEntry>(resolved.Count);
            foreach (LibraryEntry entry in resolved.Values)
            {
                if (entry.Owned == false)
                {
                    continue;
                }

                if (quickOnly == true && entry.HasStats == false)
                {
                    continue;
                }

                entry.Stamp = stamp;
                keep.Add(entry);
            }

            // 名字 / 类型回写缓存（只存真正留下来的，免得缓存被 DLC 撑大）。
            ScanCache.Save(keep);

            foreach (LibraryEntry entry in keep)
            {
                entries.Add(new GameEntry
                {
                    AppId = entry.AppId,
                    Name = string.IsNullOrWhiteSpace(entry.Name) == true
                        ? entry.AppId.ToString(CultureInfo.InvariantCulture)
                        : entry.Name,
                    HasAchievementData = entry.HasStats,
                });
            }

            entries.Sort((a, b) =>
            {
                if (a.HasAchievementData != b.HasAchievementData)
                {
                    return a.HasAchievementData ? -1 : 1; // 有成就数据的排前面
                }

                // Ordinal 排序：CurrentCulture 首次比较要加载 ICU 区域数据，实测白吃 90 ms。
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            progress?.Invoke(ids.Count, ids.Count, entries.Count);
            Trace($"ids={ids.Count} pending={pending.Count} localNames={localNames.Count} kept={entries.Count} connections={connections} " +
                  $"list={afterList}ms stats={afterStats - afterList}ms cache={afterCache - afterStats}ms " +
                  $"query={afterQuery - afterCache}ms total={watch.ElapsedMilliseconds}ms");

            return entries;
        }

        /// <summary>
        /// 问一次 Steam：是否拥有、类型、名字。
        /// quickOnly 进来的名单已经是「本机有成就数据」的游戏本体，拥有与类型都已确定，
        /// 只差一个名字，所以这里只发一次调用，别白白多问两遍。
        /// </summary>
        private static LibraryEntry Query(API.Client client, uint appId, bool quickOnly)
        {
            var entry = new LibraryEntry { AppId = appId };

            if (quickOnly == false)
            {
                try
                {
                    entry.Owned = client.SteamApps008.IsSubscribedApp(appId);
                }
                catch (Exception)
                {
                    entry.Owned = true; // 问不到就别丢，交给真正跑的时候再判定
                }

                if (entry.Owned == false)
                {
                    return entry;
                }
            }

            if (quickOnly == false)
            {
                try
                {
                    string type = client.SteamApps001.GetAppData(appId, "type");
                    if (string.IsNullOrWhiteSpace(type) == false)
                    {
                        entry.Type = type;
                        bool keep =
                            type.Equals("game", StringComparison.OrdinalIgnoreCase) == true ||
                            type.Equals("beta", StringComparison.OrdinalIgnoreCase) == true ||
                            type.Equals("application", StringComparison.OrdinalIgnoreCase) == true;

                        if (keep == false)
                        {
                            entry.Owned = false; // DLC / 原声 / 工具，直接排除
                            return entry;
                        }
                    }
                }
                catch (Exception)
                {
                }
            }

            try
            {
                entry.Name = client.SteamApps001.GetAppData(appId, "name");
            }
            catch (Exception)
            {
                // 名字拿不到就用 AppID，不影响解锁
            }

            return entry;
        }

        /// <summary>设置环境变量 SAM_SCAN_LOG 时把耗时写进文件，方便复现「扫描慢」的问题。</summary>
        private static void Trace(string message)
        {
            string path = Environment.GetEnvironmentVariable("SAM_SCAN_LOG");
            if (string.IsNullOrWhiteSpace(path) == true)
            {
                return;
            }

            try
            {
                File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
            catch (Exception)
            {
            }
        }
    }
}
