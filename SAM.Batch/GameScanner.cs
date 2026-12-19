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

            HashSet<uint> withStats = null;
            Dictionary<uint, string> localNames = null;
            List<uint> ids;
            long afterList;

            if (quickOnly == true)
            {
                // 快速模式真正的候选只有「本机有成就数据」的那几款：
                // 直接遍历 stats / achievementscache（几十个文件，1~2 ms），
                // 不再翻 3500+ 个 librarycache 目录、不读注册表、不解析 localconfig，
                // 那三份名单最后全都会被这个条件过滤掉，等于白扫。
                // 串行即可：这里只有 stats(18 个文件) + achievementscache(10 个)，
                // Parallel.Invoke 自己的线程池预热比这点 IO 还贵。
                withStats = SteamLibrary.CollectLocalAchievementAppIds(steamPath) ?? new HashSet<uint>();
                ids = new List<uint>(withStats);
                ids.Sort();
                afterList = watch.ElapsedMilliseconds;
                localNames = new Dictionary<uint, string>();
            }
            else
            {
                // 起点是「该用户自己的 Steam 库」：库封面缓存 + 玩过的 + 已安装 + 有成就定义。
                // 注册表里那份「这台机器见过的应用」不进库名单——它会把商店残留、
                // 别人的共享包一起带进来，每多一条就要多问一次 Steam，纯属拖慢检测。
                ids = SteamLibrary.GetLibraryAppIds(steamPath);
                afterList = watch.ElapsedMilliseconds;

                if (ids.Count < 50)
                {
                    // 库名单异常（新装的 Steam、资料还没预取完）时才退回大网兜底
                    ids = SteamLibrary.GetCandidateAppIds(steamPath, true);
                    Trace("library too small, fallback to registry candidates");
                }

                System.Threading.Tasks.Parallel.Invoke(
                    () => withStats = SteamLibrary.CollectLocalAchievementAppIds(steamPath),
                    () => localNames = SteamLibrary.CollectLocalNames(steamPath));

                if (withStats == null)
                {
                    withStats = new HashSet<uint>();
                }
            }

            if (localNames == null)
            {
                localNames = new Dictionary<uint, string>();
            }

            // 缓存只读一次：既用来判断「名字够不够」，也用来填名字。
            Dictionary<uint, LibraryEntry> cache = ScanCache.Load();

            if (quickOnly == true && localNames.Count == 0 && ids.Count > 0)
            {
                // 名字基本都在缓存里；只有缓存缺失时才去读 appmanifest，省一次文件枚举。
                bool needNames = false;
                foreach (uint appId in ids)
                {
                    if (cache.TryGetValue(appId, out LibraryEntry hit) == false || string.IsNullOrEmpty(hit.Name) == true)
                    {
                        needNames = true;
                        break;
                    }
                }

                if (needNames == true)
                {
                    localNames = SteamLibrary.CollectLocalNames(steamPath);
                }
            }

            long afterStats = watch.ElapsedMilliseconds;

            progress?.Invoke(0, ids.Count, 0);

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
            int notOwnedCount = 0;
            var otherTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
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

                            if (found.Owned == false && string.IsNullOrEmpty(found.Type) == true)
                            {
                                Interlocked.Increment(ref notOwnedCount);
                            }
                            else if (found.Owned == false)
                            {
                                lock (gate)
                                {
                                    otherTypes[found.Type] = otherTypes.TryGetValue(found.Type, out int seen) == true ? seen + 1 : 1;
                                }
                            }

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

                // 8.9.5：两种模式都只留「本机有成就定义」的游戏。
                // 没有成就的游戏列出来也解锁不了，只会把列表和进度条撑长。
                if (entry.HasStats == false)
                {
                    continue;
                }

                entry.Stamp = stamp;
                keep.Add(entry);
            }

            // 8.9.5：跳过已经全解锁的游戏。进度直接从 Steam 本地缓存读
            // （userdata\...\querycache\achievements 的 gzip JSON），不用起子进程、不联网。
            keep = FilterByProgress(keep, progress);

            // 名字 / 类型回写缓存（只存真正留下来的，免得缓存被 DLC 撑大）。
            // 快速模式下这次只看到几款，不能把整库的名字从缓存里抹掉——
            // 那些名字是上次整库扫描挣来的，抹掉下次全库扫描又得重新问 Steam 几千遍。
            if (quickOnly == true && cache.Count > 0)
            {
                var merged = new List<LibraryEntry>(keep);
                var seen = new HashSet<uint>(keep.Count);
                foreach (LibraryEntry entry in keep)
                {
                    seen.Add(entry.AppId);
                }

                foreach (LibraryEntry old in cache.Values)
                {
                    if (old.Owned == false || string.IsNullOrEmpty(old.Name) == true || seen.Contains(old.AppId) == true)
                    {
                        continue;
                    }

                    merged.Add(old);
                }

                ScanCache.Save(merged);
            }
            else
            {
                ScanCache.Save(keep);
            }

            foreach (LibraryEntry entry in keep)
            {
                entries.Add(ToGameEntry(entry));
            }

            entries.Sort(CompareEntries);

            progress?.Invoke(ids.Count, ids.Count, entries.Count);

            // boot = 进程启动到「清单可用」花了多久（含 .NET 起来、窗体初始化），
            // 这才是用户真正感觉到的那一截。
            long boot = 0;
            try
            {
                boot = (long)(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds;
            }
            catch (Exception)
            {
            }

            var typeParts = new List<string>(otherTypes.Count);
            foreach (KeyValuePair<string, int> pair in otherTypes)
            {
                typeParts.Add(pair.Key + "=" + pair.Value);
            }

            string typeStats = string.Join(",", typeParts);
            Trace($"ids={ids.Count} pending={pending.Count} localNames={localNames.Count} kept={entries.Count} connections={connections} " +
                  $"notOwned={notOwnedCount} otherTypes=[{typeStats}] " +
                  $"list={afterList}ms stats={afterStats - afterList}ms cache={afterCache - afterStats}ms " +
                  $"query={afterQuery - afterCache}ms total={watch.ElapsedMilliseconds}ms boot={boot}ms");

            return entries;
        }

        /// <summary>
        /// 按本地成就进度过滤：Steam 客户端已经把「哪款还差几条」写在自己的缓存里，
        /// 这里只读文件、不起子进程、不联网。
        /// 已经全解锁完的不列（没东西可解锁了）；本地完全没有记录的不敢乱删，保守保留。
        /// </summary>
        private static List<LibraryEntry> FilterByProgress(List<LibraryEntry> keep, Action<int, int, int> progress)
        {
            if (keep.Count == 0)
            {
                return keep;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            Dictionary<uint, AchievementSnapshot> progressMap = SteamAchievementCache.Load();
            long readMs = watch.ElapsedMilliseconds;

            var result = new List<LibraryEntry>(keep.Count);
            int skippedComplete = 0;

            foreach (LibraryEntry entry in keep)
            {
                if (progressMap.TryGetValue(entry.AppId, out AchievementSnapshot snapshot) == true &&
                    snapshot.WorthListing == false)
                {
                    skippedComplete++;
                    continue;
                }

                result.Add(entry);
            }

            progress?.Invoke(keep.Count, keep.Count, result.Count);
            Trace("progress filter: " + keep.Count + " -> " + result.Count +
                  " (跳过已全解锁 " + skippedComplete + ")，读缓存 " + readMs + " ms");

            return result;
        }
        /// <summary>
        /// 上次扫描的快照：只读缓存文件、不碰磁盘名单，用来让窗口一打开就把表格铺出来。
        /// 随后真正的扫描会把这份快照刷新掉。
        /// </summary>
        public static List<GameEntry> LoadSnapshot()
        {
            var snapshot = new List<GameEntry>();
            Dictionary<uint, AchievementSnapshot> progressCache = SteamAchievementCache.Load();

            foreach (LibraryEntry entry in ScanCache.Load().Values)
            {
                if (entry.HasStats == false)
                {
                    continue;
                }

                // 快照也要守同一条规矩：已确认「没成就 / 全解锁完」的不铺出来，
                // 否则窗口一打开先闪一批注定会被清掉的条目。
                if (progressCache.TryGetValue(entry.AppId, out AchievementSnapshot known) == true &&
                    known.WorthListing == false)
                {
                    continue;
                }

                snapshot.Add(ToGameEntry(entry));
            }

            snapshot.Sort(CompareEntries);
            return snapshot;
        }

        private static GameEntry ToGameEntry(LibraryEntry entry)
        {
            return new GameEntry
            {
                AppId = entry.AppId,
                Name = IsUsableName(entry.Name) == true
                    ? entry.Name
                    : "App " + entry.AppId.ToString(CultureInfo.InvariantCulture),
                HasAchievementData = entry.HasStats,
            };
        }

        /// <summary>
        /// 库里偶尔会有脏名字：清单是草稿、Steam 没查到这个 App 的名字时写成
        /// `"LIFE" not found`，或者带引号把 VDF 行弄坏。这种名字不往界面上放。
        /// </summary>
        private static bool IsUsableName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) == true)
            {
                return false;
            }

            if (name.IndexOf('"') >= 0)
            {
                return false;
            }

            return name.IndexOf("not found", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static int CompareEntries(GameEntry a, GameEntry b)
        {
            if (a.HasAchievementData != b.HasAchievementData)
            {
                return a.HasAchievementData ? -1 : 1; // 有成就数据的排前面
            }

            // Ordinal 排序：CurrentCulture 首次比较要加载 ICU 区域数据，实测白吃 90 ms。
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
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
