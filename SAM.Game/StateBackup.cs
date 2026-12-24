/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 解锁前的成就状态快照。
 *
 * SAM 改成就没有「撤销」——一次误点，几百个成就就变成已解锁，而且回不去。
 * 这里在真正动手之前，把这款游戏每个成就的当前状态（是否已解锁、解锁时间）写成
 * 一份 JSON 放到 %LOCALAPPDATA%\SAM-Modern\backup\<appId>\ 下，每款游戏留最近 5 份。
 * 之后可以用 `SAM.exe restore <appId>` 把它整体还原回去。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace SAM.Game
{
    internal sealed class AchievementSnapshot
    {
        public long AppId { get; set; }

        public string SavedAt { get; set; }

        /// <summary>8.21.0：这批快照属于哪一次运行（批量一次 = 一个 session），「撤销本次」按它分组。</summary>
        public string Session { get; set; }

        public List<AchievementState> Achievements { get; set; } = new();
    }

    internal sealed class AchievementState
    {
        public string Id { get; set; }

        public bool Unlocked { get; set; }

        /// <summary>解锁时间，ISO 8601；没解锁就是 null。</summary>
        public string Time { get; set; }
    }

    internal static class StateBackup
    {
        private const int KeepPerGame = 5;

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>备份根目录：%LOCALAPPDATA%\SAM-Modern\backup。</summary>
        public static string Root => SAM.UI.AppPaths.Data("backup");

        /// <summary>写一份快照，返回文件路径；写不出来返回 null（不能因为备份失败就阻止解锁）。</summary>
        public static string Save(long appId, IEnumerable<Stats.AchievementInfo> achievements, string session = null)
        {
            try
            {
                DateTime now = DateTime.Now;
                string directory = Path.Combine(Root, appId.ToString(CultureInfo.InvariantCulture));
                Directory.CreateDirectory(directory);

                var snapshot = new AchievementSnapshot
                {
                    AppId = appId,
                    SavedAt = now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                    Session = string.IsNullOrEmpty(session) == true ? null : session,
                };

                foreach (Stats.AchievementInfo info in achievements)
                {
                    if (string.IsNullOrEmpty(info.Id) == true)
                    {
                        continue;
                    }

                    snapshot.Achievements.Add(new AchievementState
                    {
                        Id = info.Id,
                        Unlocked = info.IsAchieved,
                        Time = info.UnlockTime?.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                    });
                }

                string path = Path.Combine(
                    directory,
                    now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json");

                File.WriteAllText(path, JsonSerializer.Serialize(snapshot, Options), new System.Text.UTF8Encoding(false));
                Trim(directory);
                return path;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>读一份快照；坏文件返回 null。</summary>
        public static AchievementSnapshot Load(string path)
        {
            try
            {
                if (File.Exists(path) == false)
                {
                    return null;
                }

                return JsonSerializer.Deserialize<AchievementSnapshot>(File.ReadAllText(path), Options);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>取某款游戏最近的一份快照路径，没有就返回 null。</summary>
        public static string Latest(long appId)
        {
            try
            {
                string directory = Path.Combine(Root, appId.ToString(CultureInfo.InvariantCulture));
                if (Directory.Exists(directory) == false)
                {
                    return null;
                }

                string newest = null;
                DateTime newestStamp = DateTime.MinValue;
                foreach (string file in Directory.EnumerateFiles(directory, "*.json"))
                {
                    DateTime stamp = File.GetLastWriteTime(file);
                    if (stamp > newestStamp)
                    {
                        newestStamp = stamp;
                        newest = file;
                    }
                }

                return newest;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>每款游戏只留最近 5 份，免得跑一整库攒出几千个文件。</summary>
        private static void Trim(string directory)
        {
            try
            {
                var files = new List<FileInfo>(new DirectoryInfo(directory).GetFiles("*.json"));
                if (files.Count <= KeepPerGame)
                {
                    return;
                }

                files.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for (int index = KeepPerGame; index < files.Count; index++)
                {
                    try
                    {
                        files[index].Delete();
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
