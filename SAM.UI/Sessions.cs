/* Steam Achievement Manager — 快照索引与「撤销本次」（8.21.0 新增）
 *
 * 8.20.0 的快照只能一条一条还原：跑了一整库 300 款，误点之后要挨个点 300 次。
 * 这里把快照按「一次运行」分组（批量每次开工生成一个 session id，子进程写快照时带进去），
 * 于是「撤销本次」= 把这一批涉及的游戏逐个还原回去。
 *
 * 还原必须逐款来（Steam 的 AppID 是进程级的，一个进程只能连一款），所以是一个顺序循环，
 * 每款拉起 `SAM.exe restore <appId> --from <快照>`。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace SAM.UI
{
    /// <summary>一份快照的元信息（不装载每条成就，只留统计）。</summary>
    public sealed class SnapshotInfo
    {
        public uint AppId { get; init; }

        public string File { get; init; }

        public string Session { get; init; }

        public DateTime Stamp { get; init; }

        public string SavedAt { get; init; }

        public int Unlocked { get; init; }

        public int Total { get; init; }

        public int Locked => Total > Unlocked ? Total - Unlocked : 0;
    }

    /// <summary>一次运行涉及的所有快照。</summary>
    public sealed class SessionInfo
    {
        public string Id { get; init; }

        public DateTime Started { get; init; }

        public List<SnapshotInfo> Items { get; } = new();

        /// <summary>这一批涉及几款游戏。</summary>
        public int Games => Items.Select(item => item.AppId).Distinct().Count();

        /// <summary>这一批在解锁前一共锁着多少条（撤销就是把它们放回去）。</summary>
        public int LockedSum => Items.Sum(item => item.Locked);

        public string Label => (string.IsNullOrEmpty(Id) == true ? "—" : Id) + "  ·  " + Started.ToString("yyyy-MM-dd HH:mm");
    }

    public sealed class UndoReport
    {
        public int Games { get; set; }

        public int Ok { get; set; }

        public int Failed { get; set; }

        /// <summary>还原过程中出错的那些 AppID。</summary>
        public List<uint> FailedIds { get; } = new();
    }

    public static class Sessions
    {
        /// <summary>批量开工时生成一个，形如 20261224-153012-a1b2。</summary>
        public static string NewId()
        {
            return DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
                   Guid.NewGuid().ToString("N").Substring(0, 4);
        }

        /// <summary>备份目录（与 SAM.Game 的 StateBackup 同一个）。</summary>
        public static string Root => Path.Combine(AppPaths.DataDirectory, "backup");

        /// <summary>读出所有快照的元信息，按时间倒序。</summary>
        public static List<SnapshotInfo> LoadAll()
        {
            var list = new List<SnapshotInfo>();
            string root = Root;
            if (Directory.Exists(root) == false)
            {
                return list;
            }

            try
            {
                foreach (string directory in Directory.EnumerateDirectories(root))
                {
                    if (uint.TryParse(Path.GetFileName(directory), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == false)
                    {
                        continue;
                    }

                    foreach (string file in Directory.EnumerateFiles(directory, "*.json"))
                    {
                        SnapshotInfo info = Read(file, appId);
                        if (info != null)
                        {
                            list.Add(info);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Write("sessions", "枚举快照失败", e);
            }

            return list.OrderByDescending(item => item.Stamp).ToList();
        }

        private static SnapshotInfo Read(string file, uint appId)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
                JsonElement root = document.RootElement;

                string session = null;
                if (root.TryGetProperty("Session", out JsonElement sessionElement) == true &&
                    sessionElement.ValueKind == JsonValueKind.String)
                {
                    session = sessionElement.GetString();
                }

                string savedAt = null;
                if (root.TryGetProperty("SavedAt", out JsonElement savedElement) == true &&
                    savedElement.ValueKind == JsonValueKind.String)
                {
                    savedAt = savedElement.GetString();
                }

                int total = 0;
                int unlocked = 0;
                if (root.TryGetProperty("Achievements", out JsonElement achievements) == true &&
                    achievements.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement entry in achievements.EnumerateArray())
                    {
                        total++;
                        if (entry.TryGetProperty("Unlocked", out JsonElement flag) == true &&
                            flag.ValueKind == JsonValueKind.True)
                        {
                            unlocked++;
                        }
                    }
                }

                return new SnapshotInfo
                {
                    AppId = appId,
                    File = file,
                    Session = session,
                    Stamp = File.GetLastWriteTime(file),
                    SavedAt = savedAt,
                    Unlocked = unlocked,
                    Total = total,
                };
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>读一份快照里的「成就 ID → 当时是否已解锁」，给对比视图用。</summary>
        public static Dictionary<string, bool> LoadStates(string file)
        {
            var map = new Dictionary<string, bool>(StringComparer.Ordinal);
            try
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
                if (document.RootElement.TryGetProperty("Achievements", out JsonElement achievements) == false ||
                    achievements.ValueKind != JsonValueKind.Array)
                {
                    return map;
                }

                foreach (JsonElement entry in achievements.EnumerateArray())
                {
                    if (entry.TryGetProperty("Id", out JsonElement idElement) == false ||
                        idElement.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    bool unlocked = entry.TryGetProperty("Unlocked", out JsonElement flag) == true &&
                                    flag.ValueKind == JsonValueKind.True;
                    map[idElement.GetString()] = unlocked;
                }
            }
            catch (Exception e)
            {
                Log.Write("sessions", "读快照失败：" + file, e);
            }

            return map;
        }

        /// <summary>按 session 分组；没有 session 字段的老快照各自成一组（Id 为空）。</summary>
        public static List<SessionInfo> Group(IEnumerable<SnapshotInfo> snapshots)
        {
            var map = new Dictionary<string, SessionInfo>(StringComparer.Ordinal);
            var loose = new List<SessionInfo>();

            foreach (SnapshotInfo snapshot in snapshots)
            {
                if (string.IsNullOrEmpty(snapshot.Session) == true)
                {
                    var single = new SessionInfo { Id = null, Started = snapshot.Stamp };
                    single.Items.Add(snapshot);
                    loose.Add(single);
                    continue;
                }

                if (map.TryGetValue(snapshot.Session, out SessionInfo group) == false)
                {
                    group = new SessionInfo { Id = snapshot.Session, Started = snapshot.Stamp };
                    map[snapshot.Session] = group;
                }

                group.Items.Add(snapshot);
            }

            var all = new List<SessionInfo>(map.Values);
            all.AddRange(loose);
            foreach (SessionInfo session in all)
            {
                session.Items.Sort((a, b) => a.Stamp.CompareTo(b.Stamp));
            }

            return all.OrderByDescending(item => item.Started).ToList();
        }

        /// <summary>这一组里每款游戏只要最早的那份快照（越早越接近解锁前）。</summary>
        public static List<SnapshotInfo> PickEarliestPerGame(IEnumerable<SnapshotInfo> items)
        {
            return items
                .GroupBy(item => item.AppId)
                .Select(group => group.OrderBy(item => item.Stamp).First())
                .OrderBy(item => item.AppId)
                .ToList();
        }

        /// <summary>
        /// 顺序还原一批快照。progress 每次回调一行文本（给界面用）；
        /// 返回成功/失败款数。取消时停止后续（已还原的不会回滚）。
        /// </summary>
        public static UndoReport Undo(IEnumerable<SnapshotInfo> picks, Action<string> progress, CancellationToken token)
        {
            var report = new UndoReport();
            List<SnapshotInfo> list = PickEarliestPerGame(picks);
            report.Games = list.Count;

            foreach (SnapshotInfo snapshot in list)
            {
                if (token.IsCancellationRequested == true)
                {
                    break;
                }

                progress?.Invoke(snapshot.AppId.ToString(CultureInfo.InvariantCulture) + "…");
                int code = RestoreOne(snapshot, token);
                if (code == 0)
                {
                    report.Ok++;
                }
                else
                {
                    report.Failed++;
                    report.FailedIds.Add(snapshot.AppId);
                }
            }

            Log.Write("sessions", "撤销完成：" + report.Ok + "/" + report.Games + " 成功，失败 " + report.Failed);
            return report;
        }

        /// <summary>还原一款；退出码 0 成功（含「本来就没变」），其余算失败。</summary>
        private static int RestoreOne(SnapshotInfo snapshot, CancellationToken token)
        {
            try
            {
                using System.Diagnostics.Process process = Self.Start(
                    Self.RestoreCommand,
                    snapshot.AppId.ToString(CultureInfo.InvariantCulture),
                    "--from",
                    snapshot.File);

                if (process == null)
                {
                    return 2;
                }

                while (process.HasExited == false)
                {
                    if (token.IsCancellationRequested == true)
                    {
                        try
                        {
                            process.Kill(true);
                        }
                        catch (Exception)
                        {
                        }

                        return 3;
                    }

                    Thread.Sleep(200);
                }

                return process.ExitCode;
            }
            catch (Exception e)
            {
                Log.Write("sessions", "还原失败：" + snapshot.AppId, e);
                return 2;
            }
        }
    }
}
