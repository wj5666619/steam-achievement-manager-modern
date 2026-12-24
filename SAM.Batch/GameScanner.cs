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
    public sealed class GameEntry
    {
        public uint AppId { get; init; }
        public string Name { get; init; }
        public bool HasAchievementData { get; init; }

        public int RowIndex { get; set; } = -1;

        /// <summary>8.9.8：这款已经全解锁了（默认不列，勾「显示已全解锁」才铺出来）。</summary>
        public bool Completed { get; set; }

        /// <summary>全解锁时的进度（只用于「已全解锁 X/Y」这一列文案）。</summary>
        public int Unlocked { get; init; }
        public int Total { get; init; }

        /// <summary>8.17.0：家人共享库里的游戏（仍是这个账户能玩的，照常列出并解锁，只是标出来）。</summary>
        public bool Shared { get; set; }

        public override string ToString() => $"{Name} ({AppId})";
    }

    /// <summary>
    /// 一次扫描的账：全库多少款、多少款没成就数据被跳过、多少款已全解锁被跳过，
    /// 以及「已全解锁」那一批本身（界面上的「全部显示」要用）。
    /// </summary>
    public sealed class ScanStats
    {
        /// <summary>8.10.0：库内真实游戏数（IsSubscribedApp 判定拥有 + 类型是游戏）。</summary>
        public int Candidates { get; set; }

        /// <summary>其中有成就数据的款数（列出来也解锁不了）。</summary>
        public int NoAchievement { get; set; }

        /// <summary>有成就、还没全解锁的款数。</summary>
        public int Pending { get; set; }

        /// <summary>已全解锁的款数。</summary>
        public int Complete { get; set; }

        /// <summary>整库累计已解锁的成就条数（只统计本地有记录的游戏）。</summary>
        public long UnlockedSum { get; set; }

        /// <summary>8.17.0：其中家人共享来的款数（拿不到自有集合时一直是 0，界面不提这一行）。</summary>
        public int Shared { get; set; }

        /// <summary>自有集合有没有拿到；没拿到就不显示「共享」标注，也不显示共享款数。</summary>
        public bool OwnershipKnown { get; set; }

        public List<GameEntry> Completed { get; } = new();
    }

    /// <summary>
    /// 扫描「我 Steam 库里真实存在的游戏」：
    /// 候选来自 SAM.UI.SteamLibrary（库封面目录 + localconfig 玩过的 + 已安装 manifest +
    /// 有成就定义的缓存 + 注册表），再逐款问 SteamApps008.IsSubscribedApp 确认拥有关系，
    /// 按 appinfo 的 type 剔掉 DLC / 原声 / 工具 / 视频 —— 剩下的就是该账户的整个库。
    ///
    /// 速度上的取舍（8.10.0）：
    /// 1. 名单一次目录遍历拿到（4000 个上下），不逐款查磁盘。
    /// 2. 名字优先用缓存 / 清单，只有缺名字的才多问一次 GetAppData。
    /// 3. 拥有关系必须每轮问（这是「真实库」的唯一权威来源），用最多 4 条连接分片并行。
    /// 4. 成就进度只读 Steam 本地缓存文件，纯磁盘、零 IPC。
    /// </summary>
    public static class GameScanner
    {
        /// <summary>8.21.0：默认 4 条连接；设置里可以改（1–16），0 表示自动。</summary>
        private static int MaxConnections
        {
            get
            {
                int configured = SAM.UI.AppSettings.ScanConnections;
                return configured <= 0 ? 4 : configured;
            }
        }

        public static List<GameEntry> Scan(API.Client client, bool quickOnly)
        {
            return Scan(client, quickOnly, null, CancellationToken.None);
        }

        public static List<GameEntry> Scan(API.Client client, bool quickOnly, Action<int, int, int> progress, CancellationToken token)
        {
            return Scan(client, quickOnly, progress, token, null);
        }

        public static List<GameEntry> Scan(API.Client client, bool quickOnly, Action<int, int, int> progress, CancellationToken token, ScanStats stats)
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

            // 8.10.0：不再用「本机有没有成就定义」去猜库，直接问 Steam 本体。
            //
            // 候选先取这台机器上所有可能属于该账户的 AppID（库封面缓存 + localconfig 玩过的
            // + 已安装 + 有成就定义 + 注册表见过的，实测 4000 个上下），再逐款问一次
            // SteamApps008.IsSubscribedApp —— 这就是「该玩家 Steam 库里的真实游戏」。
            // 类型不是 game/beta/application 的（DLC、原声、工具）当场剔掉，剩下的就是库。
            withStats = SteamLibrary.CollectLocalAchievementAppIds(steamPath) ?? new HashSet<uint>();
            localNames = SteamLibrary.CollectLocalNames(steamPath);

            ids = SteamLibrary.GetCandidateAppIds(steamPath, true);
            afterList = watch.ElapsedMilliseconds;

            if (localNames == null)
            {
                localNames = new Dictionary<uint, string>();
            }

            // 缓存只读一次：既用来判断「名字够不够」，也用来填名字。
            Dictionary<uint, LibraryEntry> cache = ScanCache.Load();

            long afterStats = watch.ElapsedMilliseconds;

            progress?.Invoke(0, ids.Count, 0);

            long stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var resolved = new Dictionary<uint, LibraryEntry>(ids.Count);
            var pending = new List<uint>(ids.Count);
            var prefetchedNames = new Dictionary<uint, string>(ids.Count);
            var prefetchedTypes = new Dictionary<uint, string>(ids.Count);

            // 8.11.0：名单指纹 —— 候选 AppID 一个没变、且 6 小时内扫过，就直接复用上一轮的
            // 拥有关系与类型，一次 IPC 都不用发（330 ms → 个位数毫秒）。
            string fingerprint = Fingerprint(ids);
            bool fastPath = cache.Count > 0 &&
                            ScanCache.IsSnapshotFresh(fingerprint, ids.Count) &&
                            CoversAll(cache, ids);

            // 所有权必须每轮都问（玩了就退、临时共享都会变），名字能省则省：
            // 缓存/清单里有名字的就不再为名字多问一次 Steam。
            foreach (uint appId in ids)
            {
                if (cache.TryGetValue(appId, out LibraryEntry known) == true && string.IsNullOrEmpty(known.Name) == false)
                {
                    prefetchedNames[appId] = known.Name;
                }
                else if (localNames.TryGetValue(appId, out string installedName) == true && string.IsNullOrWhiteSpace(installedName) == false)
                {
                    prefetchedNames[appId] = installedName;
                }

                if (cache.TryGetValue(appId, out LibraryEntry typed) == true && string.IsNullOrEmpty(typed.Type) == false)
                {
                    prefetchedTypes[appId] = typed.Type;
                }

                pending.Add(appId);
            }

            long afterCache = watch.ElapsedMilliseconds;

            int connections = 0;
            int notOwnedCount = 0;
            var otherTypes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            object gate = new object();
            var extras = new List<API.Client>();
            var threads = new List<Thread>();

            // 真正要问 Steam 的部分：分片并行，每片一条独立连接。
            // 8.11.0 快路径命中时 pending 清空、connections=0，这一段整体空转（没有任何 IPC）。
            if (fastPath == true)
            {
                foreach (uint appId in ids)
                {
                    cache.TryGetValue(appId, out LibraryEntry remembered);
                    var reuse = new LibraryEntry { AppId = appId, Owned = remembered == null || remembered.Owned };

                    if (remembered != null)
                    {
                        reuse.Name = remembered.Name;
                        reuse.Type = remembered.Type;
                    }

                    if (reuse.Owned == false && string.IsNullOrEmpty(reuse.Type) == false)
                    {
                        otherTypes[reuse.Type] = otherTypes.TryGetValue(reuse.Type, out int seenOnce) == true ? seenOnce + 1 : 1;
                    }
                    else if (reuse.Owned == false)
                    {
                        notOwnedCount++;
                    }

                    resolved[appId] = reuse;
                }

                pending.Clear();
            }

            connections = pending.Count == 0 ? 0 : (pending.Count < 40 ? 1 : Math.Min(MaxConnections, (pending.Count / 150) + 1));
            int finished = ids.Count - pending.Count;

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
                            prefetchedNames.TryGetValue(appId, out string cachedName);
                            prefetchedTypes.TryGetValue(appId, out string cachedType);
                            LibraryEntry found = Query(bound, appId, quickOnly, withStats.Contains(appId), cachedName, cachedType);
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
                cached.Stamp = stamp;

                // 8.10.1：上一轮子进程确认过「已全解锁」的，别因为 Steam 没写进度缓存又当成待办。
                if (cache.TryGetValue(cached.AppId, out LibraryEntry remembered) == true &&
                    remembered.Completed == true)
                {
                    cached.Completed = true;
                }
            }

            // 8.10.0：列表 = 真实库全量（有成就、没成就都列，用户要的是「这个账户整个库」）。
            // 成就进度只用来标注与统计，不再把任何一行过滤掉。
            var keep = new List<LibraryEntry>(resolved.Count);
            int noAchievement = 0;
            foreach (LibraryEntry entry in resolved.Values)
            {
                if (entry.Owned == false)
                {
                    continue;
                }

                if (entry.HasStats == false)
                {
                    noAchievement++;
                }

                entry.Stamp = stamp;
                keep.Add(entry);
            }

            if (stats != null)
            {
                stats.Candidates = keep.Count; // 库内真实游戏数
                stats.NoAchievement = noAchievement;
            }

            // 8.17.0：区分「自有」与「家人共享」。Steam 客户端对家人共享的游戏也报 IsSubscribedApp=true，
            // 本机没有任何文件能说清授权归属，所以真值只能问 Web API 的 GetOwnedGames
            // （需要用户填一枚免费的 Web API Key）。拿不到就整库照常列，只是不标注、不瞎猜。
            long ownershipStart = watch.ElapsedMilliseconds;
            try            {
                ulong steamId = client.SteamUser.GetSteamId();
                OwnershipSnapshot ownership = SteamOwnership.Load(steamId, false);
                if (ownership.Known == true)
                {
                    int shared = 0;
                    foreach (LibraryEntry entry in keep)
                    {
                        entry.Shared = ownership.IsShared(entry.AppId);
                        if (entry.Shared == true)
                        {
                            shared++;
                        }
                    }

                    if (stats != null)
                    {
                        stats.Shared = shared;
                        stats.OwnershipKnown = true;
                    }

                    Trace($"owned={ownership.Count} shared={shared}");
                }
                else
                {
                    Trace($"owned-unknown reason={ownership.Reason ?? "none"}");
                }
            }
            catch (Exception exception)
            {
                Trace($"owned-probe-failed {exception.GetType().Name}");
            }

            long afterOwnership = watch.ElapsedMilliseconds;

            keep = AnnotateProgress(keep, progress, stats);

            // 8.11.0：连未拥有的也存，下一轮命中快照就不用再问 IPC。
            ScanCache.Save(resolved.Values);
            ScanCache.SaveSnapshot(fingerprint, ids.Count);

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
            Trace($"ids={ids.Count} pending={pending.Count} fast={(fastPath ? 1 : 0)} localNames={localNames.Count} kept={entries.Count} connections={connections} " +
                  $"notOwned={notOwnedCount} otherTypes=[{typeStats}] " +
                  $"list={afterList}ms stats={afterStats - afterList}ms cache={afterCache - afterStats}ms " +
                  $"query={afterQuery - afterCache}ms owned={afterOwnership - ownershipStart}ms total={watch.ElapsedMilliseconds}ms boot={boot}ms");

            return entries;
        }

        /// <summary>
        /// 给每款游戏标注成就进度（Steam 客户端自己写在 userdata\...\querycache\achievements
        /// 的 gzip JSON 里，只读文件、不起子进程、不联网），并统计：
        /// 待解锁多少款、已全解锁多少款、累计已解锁多少条。
        /// 8.10.0 起这里不再过滤任何一行 —— 库里有什么就列什么。
        /// </summary>
        private static List<LibraryEntry> AnnotateProgress(List<LibraryEntry> keep, Action<int, int, int> progress, ScanStats stats)
        {
            if (keep.Count == 0)
            {
                return keep;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            Dictionary<uint, AchievementSnapshot> progressMap = SteamAchievementCache.Load();
            Dictionary<uint, long> confirmedDone = ScanCache.LoadCompleted();
            long readMs = watch.ElapsedMilliseconds;

            int pendingCount = 0;
            int completeCount = 0;
            long unlockedSum = 0;

            foreach (LibraryEntry entry in keep)
            {
                bool known = progressMap.TryGetValue(entry.AppId, out AchievementSnapshot snapshot) == true &&
                             snapshot.Known == true;

                if (known == true)
                {
                    unlockedSum += snapshot.Unlocked;
                    entry.Unlocked = snapshot.Unlocked;
                    entry.Total = snapshot.Total;
                }

                // 8.10.1：子进程亲自确认过「已经没有可写的了」，这份结论优先于 Steam 那份
                // 可能没更新的进度缓存。
                if (confirmedDone.ContainsKey(entry.AppId) == true)
                {
                    entry.Completed = true;
                    if (entry.HasStats == true)
                    {
                        completeCount++;
                    }

                    continue;
                }

                if (known == true && snapshot.WorthListing == false)
                {
                    if (entry.HasStats == true)
                    {
                        completeCount++;
                    }

                    entry.Completed = true;

                    if (stats != null)
                    {
                        stats.Completed.Add(new GameEntry
                        {
                            AppId = entry.AppId,
                            Name = IsUsableName(entry.Name) == true ? entry.Name : "App " + entry.AppId.ToString(CultureInfo.InvariantCulture),
                            HasAchievementData = true,
                            Completed = true,
                            Unlocked = snapshot.Unlocked,
                            Total = snapshot.Total,
                        });
                    }

                    continue;
                }

                // 有成就定义（本地 schema 在）但还没全解锁 = 可以解锁的款；
                // 连成就定义都没有的，列出来但不算「待解锁」。
                if (entry.HasStats == true)
                {
                    pendingCount++;
                }
            }

            if (stats != null)
            {
                stats.Pending = pendingCount;
                stats.Complete = completeCount;
                stats.UnlockedSum = unlockedSum;
                stats.Completed.Sort(CompareEntries);
            }

            progress?.Invoke(keep.Count, keep.Count, keep.Count);
            Trace("annotate: " + keep.Count + " 款（待解锁 " + pendingCount + " / 已全解锁 " + completeCount +
                  "），读缓存 " + readMs + " ms，复用 " + SteamAchievementCache.LastReused + " 个解析结果");

            return keep;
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
                if (entry.Owned == false)
                {
                    continue;
                }

                // 8.10.0：快照就是上次那整个库，一行不删；进度用缓存里的标注。
                if (progressCache.TryGetValue(entry.AppId, out AchievementSnapshot known) == true && known.Known == true)
                {
                    entry.Unlocked = known.Unlocked;
                    entry.Total = known.Total;
                    entry.Completed = known.WorthListing == false;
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
                Completed = entry.Completed,
                Unlocked = entry.Unlocked,
                Total = entry.Total,
                Shared = entry.Shared,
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
            // 8.10.0：整个库都列的时候，顺序就是「能动手的排最前面」——
            // 待解锁 > 已全解锁 > 无成就，组内再按名字排。
            int rankA = Rank(a);
            int rankB = Rank(b);
            if (rankA != rankB)
            {
                return rankA < rankB ? -1 : 1;
            }

            // Ordinal 排序：CurrentCulture 首次比较要加载 ICU 区域数据，实测白吃 90 ms。
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        }

        private static int Rank(GameEntry entry)
        {
            if (entry.HasAchievementData == false)
            {
                return 2;
            }

            return entry.Completed == true ? 1 : 0;
        }

        private static string Fingerprint(List<uint> ids)
        {
            // FNV-1a：够散、够快，几万次运算在微秒级。
            ulong hash = 14695981039346656037UL;
            unchecked
            {
                foreach (uint appId in ids)
                {
                    hash ^= appId;
                    hash *= 1099511628211UL;
                }

                hash ^= (ulong)ids.Count;
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        /// <summary>候选名单里每一个 AppID 在缓存里都有记录（Load 已按 TTL 过滤，能拿到就是新鲜的）。</summary>
        private static bool CoversAll(Dictionary<uint, LibraryEntry> cache, List<uint> ids)
        {
            foreach (uint appId in ids)
            {
                if (cache.ContainsKey(appId) == false)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 问一次 Steam：是否拥有、类型、名字。
        /// 8.10.0：候选 AppID 来自「这台机器上出现过的所有 ID」，所以拥有与否必须每款都问
        /// （IsSubscribedApp 是唯一权威的本地拥有关系）；名字则优先用缓存/清单，省一次 IPC。
        /// 8.11.0：类型也优先用缓存（DLC / 原声 / 工具那几百款，每轮少几百次 IPC）。
        /// </summary>
        private static LibraryEntry Query(API.Client client, uint appId, bool quickOnly, bool hasStats, string cachedName, string cachedType)
        {
            var entry = new LibraryEntry { AppId = appId };

            // 8.10.0：拥有与否直接问 Steam —— 这是「真实库」的唯一权威来源。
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

            // 类型：DLC / 原声 / 工具 / 视频 都不算「游戏」。
            // 有成就定义的一定是游戏本体，省掉这次 IPC。
            if (hasStats == false)
            {
                string type = OwnershipProbe.ReadType(client, appId, cachedType);
                if (string.IsNullOrWhiteSpace(type) == false)
                {
                    entry.Type = type;
                    if (OwnershipProbe.IsGameType(type) == false)
                    {
                        entry.Owned = false;
                        return entry;
                    }
                }
            }

            if (string.IsNullOrEmpty(cachedName) == false)
            {
                entry.Name = cachedName;
                return entry;
            }

            entry.Name = OwnershipProbe.ReadName(client, appId);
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



