/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 本地游戏库枚举：不联网也能拿到「我 Steam 库里到底有哪些游戏」。
 *
 * 数据来源（快速、纯本地）：
 *   1. appcache\librarycache\<AppID>\   —— Steam 给自己库里的每款游戏都预取过封面素材，
 *      这个目录就是最接近「我的游戏库」的名单（本机实测 3595 个，含商店页残留）；
 *   2. userdata\<账号>\config\localconfig.vdf 里的 apps 段 —— 有云存档/游戏时长的应用；
 *   3. steamapps\appmanifest_*.acf —— 已安装；
 *   4. appcache\stats\UserGameStatsSchema_*.bin —— 有成就定义的（SAM 真正能改的）。
 *
 * 是否「已拥有」仍由 Steam 客户端判定（SteamApps008.IsSubscribedApp），
 * 所以这里只负责给候选名单。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace SAM.UI
{
    public static class SteamLibrary
    {
        private static readonly Regex AppsKeyRegex = new("^\\s*\"(\\d{1,8})\"\\s*$", RegexOptions.Compiled);
        private static readonly Regex ManifestNameRegex = new("^\\s*\"name\"\\s+\"([^\"]+)\"", RegexOptions.Compiled);

        /// <summary>Steam 安装目录：优先注册表，其次常见的几个位置。</summary>
        public static string GetInstallPath()
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                if (key?.GetValue("SteamPath") is string path && Directory.Exists(path) == true)
                {
                    return path.Replace('/', '\\');
                }
            }
            catch (Exception)
            {
            }

            foreach (string candidate in new[]
            {
                @"C:\Program Files (x86)\Steam",
                @"C:\Program Files\Steam",
                @"D:\Steam",
            })
            {
                if (Directory.Exists(candidate) == true)
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>
        /// 「该用户的 Steam 库」名单，一键解锁的起点就该是它：
        /// 库封面缓存（Steam 只给库里的游戏预取封面）+ 玩过的（localconfig 的 apps）
        /// + 已安装（appmanifest）+ 有成就定义（stats）。
        ///
        /// 故意不读 HKCU\Software\Valve\Steam\Apps —— 那里是「这台机器见过的所有应用」，
        /// 商店页残留、别人的共享包、试玩下载全在里面，属于检测阶段的兜底，不算库。
        /// </summary>
        public static List<uint> GetLibraryAppIds(string steamPath)
        {
            return GetCandidateAppIds(steamPath, false);
        }

        /// <summary>候选 AppID：库封面缓存目录 + 本地配置 + 已安装 + 有成就定义的。</summary>
        public static List<uint> GetCandidateAppIds(string steamPath)
        {
            return GetCandidateAppIds(steamPath, true);
        }

        /// <summary>
        /// 候选 AppID。四个本地来源并行枚举（各扫各的、最后合并），
        /// includeRegistry=false 时不读 HKCU\Software\Valve\Steam\Apps——
        /// 那个键里存的是「这台机器见过的所有 App」，DLC / 原声 / 商店残留全在里面，
        /// 实测会让候选从 3595 涨到 4000+ 且绝大部分是垃圾，快速模式下没必要。
        /// </summary>
        public static List<uint> GetCandidateAppIds(string steamPath, bool includeRegistry)
        {
            var ids = new HashSet<uint>();

            if (string.IsNullOrEmpty(steamPath) == false)
            {
                var sources = new[]
                {
                    new HashSet<uint>(),
                    new HashSet<uint>(),
                    new HashSet<uint>(),
                    new HashSet<uint>(),
                };

                System.Threading.Tasks.Parallel.Invoke(
                    () => AddLibraryCacheIds(steamPath, sources[0]),
                    () => AddLocalConfigIds(steamPath, sources[1]),
                    () => AddManifestIds(steamPath, sources[2]),
                    () => AddStatsSchemaIds(steamPath, sources[3]));

                foreach (HashSet<uint> source in sources)
                {
                    ids.UnionWith(source);
                }
            }

            if (includeRegistry == true)
            {
                AddRegistryIds(ids);
            }

            var list = new List<uint>(ids);
            list.Sort();
            return list;
        }

        /// <summary>四路来源的分解，给「库对账」用：每一路各自有多少、差集在哪。</summary>
        public sealed class Breakdown
        {
            public HashSet<uint> LibraryCache { get; } = new();

            public HashSet<uint> LocalConfig { get; } = new();

            public HashSet<uint> Manifest { get; } = new();

            public HashSet<uint> StatsSchema { get; } = new();

            public HashSet<uint> Registry { get; } = new();

            /// <summary>候选名单 = 前四路合并（与 GetLibraryAppIds 完全一致）。</summary>
            public HashSet<uint> Candidates
            {
                get
                {
                    var union = new HashSet<uint>(this.LibraryCache);
                    union.UnionWith(this.LocalConfig);
                    union.UnionWith(this.Manifest);
                    union.UnionWith(this.StatsSchema);
                    return union;
                }
            }
        }

        /// <summary>把四路来源分别枚举一遍（各扫各的），用于对账与诊断。</summary>
        public static Breakdown GetBreakdown(string steamPath, bool includeRegistry = true)
        {
            var breakdown = new Breakdown();
            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return breakdown;
            }

            System.Threading.Tasks.Parallel.Invoke(
                () => AddLibraryCacheIds(steamPath, breakdown.LibraryCache),
                () => AddLocalConfigIds(steamPath, breakdown.LocalConfig),
                () => AddManifestIds(steamPath, breakdown.Manifest),
                () => AddStatsSchemaIds(steamPath, breakdown.StatsSchema));

            if (includeRegistry == true)
            {
                AddRegistryIds(breakdown.Registry);
            }

            return breakdown;
        }

        /// <summary>
        /// 已安装游戏的本地名字（steamapps\appmanifest_*.acf），不用问 Steam 就能填表格。
        /// </summary>
        public static Dictionary<uint, string> CollectLocalNames(string steamPath)
        {
            var names = new Dictionary<uint, string>();
            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return names;
            }

            string apps = Path.Combine(steamPath, "steamapps");
            if (Directory.Exists(apps) == false)
            {
                return names;
            }

            try
            {
                foreach (string file in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                {
                    string raw = Path.GetFileNameWithoutExtension(file).Substring("appmanifest_".Length);
                    if (uint.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == false || id == 0)
                    {
                        continue;
                    }

                    try
                    {
                        foreach (string line in File.ReadLines(file))
                        {
                            Match match = ManifestNameRegex.Match(line);
                            if (match.Success == false)
                            {
                                continue;
                            }

                            string name = match.Groups[1].Value;
                            if (string.IsNullOrWhiteSpace(name) == false &&
                                name.IndexOf("not found", StringComparison.OrdinalIgnoreCase) < 0 &&
                                name.IndexOf('"') < 0)
                            {
                                names[id] = name;
                            }

                            break;
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }

            return names;
        }

        /// <summary>本地已有的库封面（宽图优先），用于免网络出图。</summary>
        public static string FindLocalArt(string steamPath, uint appId)
        {
            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return null;
            }

            string directory = Path.Combine(steamPath, "appcache", "librarycache", appId.ToString(CultureInfo.InvariantCulture));
            if (Directory.Exists(directory) == false)
            {
                return null;
            }

            try
            {
                string[] preferred =
                {
                    "library_header.jpg",
                    "header.jpg",
                    "library_capsule.jpg",
                    "library_600x900.jpg",
                };

                // 先找根目录，再找一层哈希子目录（本地化素材会放在那里）
                foreach (string name in preferred)
                {
                    string direct = Path.Combine(directory, name);
                    if (File.Exists(direct) == true)
                    {
                        return direct;
                    }
                }

                foreach (string sub in Directory.EnumerateDirectories(directory))
                {
                    foreach (string name in preferred)
                    {
                        string file = Path.Combine(sub, name);
                        if (File.Exists(file) == true)
                        {
                            return file;
                        }
                    }
                }

                // 再退一步：任意 *_header*.jpg / *_capsule*.jpg
                foreach (string file in Directory.EnumerateFiles(directory, "*.jpg", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(file);
                    if (name.Contains("header", StringComparison.OrdinalIgnoreCase) == true ||
                        name.Contains("capsule", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return file;
                    }
                }
            }
            catch (Exception)
            {
            }

            return null;
        }

        private static void AddLibraryCacheIds(string steamPath, HashSet<uint> ids)
        {
            string directory = Path.Combine(steamPath, "appcache", "librarycache");
            if (Directory.Exists(directory) == false)
            {
                return;
            }

            try
            {
                foreach (string path in Directory.EnumerateDirectories(directory))
                {
                    string name = Path.GetFileName(path);
                    if (uint.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == true && id > 0)
                    {
                        ids.Add(id);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>localconfig.vdf 的 apps 段：只收深度 0 的数字键，避免把子配置的键号也算进来。</summary>
        private static void AddLocalConfigIds(string steamPath, HashSet<uint> ids)
        {
            string userdata = Path.Combine(steamPath, "userdata");
            if (Directory.Exists(userdata) == false)
            {
                return;
            }

            foreach (string account in Directory.EnumerateDirectories(userdata))
            {
                string file = Path.Combine(account, "config", "localconfig.vdf");
                if (File.Exists(file) == false)
                {
                    continue;
                }

                try
                {
                    foreach (uint id in ParseLocalConfigApps(file))
                    {
                        ids.Add(id);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        public static List<uint> ParseLocalConfigApps(string file)
        {
            var result = new List<uint>();

            using var reader = new StreamReader(file);
            string text = reader.ReadToEnd();

            int apps = text.IndexOf("\"apps\"", StringComparison.Ordinal);
            if (apps < 0)
            {
                return result;
            }

            int start = text.IndexOf('{', apps);
            if (start < 0)
            {
                return result;
            }

            int depth = 0;
            int lineStart = start + 1;
            for (int i = start; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '{')
                {
                    depth++;
                    continue;
                }

                if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        break;
                    }

                    continue;
                }

                if (c == '\n')
                {
                    if (depth == 1)
                    {
                        var match = AppsKeyRegex.Match(text.Substring(lineStart, i - lineStart));
                        if (match.Success == true &&
                            uint.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == true)
                        {
                            result.Add(id);
                        }
                    }

                    lineStart = i + 1;
                }
            }

            return result;
        }

        private static void AddManifestIds(string steamPath, HashSet<uint> ids)
        {
            string apps = Path.Combine(steamPath, "steamapps");
            if (Directory.Exists(apps) == false)
            {
                return;
            }

            try
            {
                foreach (string file in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                {
                    string name = Path.GetFileNameWithoutExtension(file).Substring("appmanifest_".Length);
                    if (uint.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == true && id > 0)
                    {
                        ids.Add(id);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void AddStatsSchemaIds(string steamPath, HashSet<uint> ids)
        {
            string directory = Path.Combine(steamPath, "appcache", "stats");
            if (Directory.Exists(directory) == false)
            {
                return;
            }

            try
            {
                foreach (string file in Directory.EnumerateFiles(directory, "UserGameStatsSchema_*.bin"))
                {
                    string name = Path.GetFileNameWithoutExtension(file).Substring("UserGameStatsSchema_".Length);
                    if (uint.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == true && id > 0)
                    {
                        ids.Add(id);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void AddRegistryIds(HashSet<uint> ids)
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps");
                if (key == null)
                {
                    return;
                }

                foreach (string name in key.GetSubKeyNames())
                {
                    if (uint.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == true && id > 0)
                    {
                        ids.Add(id);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        /// <summary>本地是否存在成就定义缓存（决定这款游戏「打开后有东西可做」）。</summary>
        public static bool HasLocalAchievementData(string steamPath, uint appId)
        {
            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return false;
            }

            string id = appId.ToString(CultureInfo.InvariantCulture);

            try
            {
                if (File.Exists(Path.Combine(steamPath, "appcache", "stats", "UserGameStatsSchema_" + id + ".bin")) == true)
                {
                    return true;
                }

                string achievements = Path.Combine(steamPath, "appcache", "achievementscache");
                if (Directory.Exists(achievements) == true)
                {
                    foreach (string file in Directory.EnumerateFiles(achievements, id + "*"))
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
            }

            return false;
        }

        /// <summary>
        /// 一次性把「本地有成就数据」的 AppID 全收出来。
        /// 逐款去查文件是 O(游戏数 × 阅读目录)，几百款要等好几秒；这里只扫两个目录，几十毫秒出结果。
        /// </summary>
        public static HashSet<uint> CollectLocalAchievementAppIds(string steamPath)
        {
            var ids = new HashSet<uint>();
            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return ids;
            }

            try
            {
                string stats = Path.Combine(steamPath, "appcache", "stats");
                if (Directory.Exists(stats) == true)
                {
                    foreach (string file in Directory.EnumerateFiles(stats, "UserGameStatsSchema_*.bin"))
                    {
                        string name = Path.GetFileNameWithoutExtension(file);
                        string number = name.Substring("UserGameStatsSchema_".Length);
                        if (uint.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == true && id > 0)
                        {
                            ids.Add(id);
                        }
                    }
                }

                string achievements = Path.Combine(steamPath, "appcache", "achievementscache");
                if (Directory.Exists(achievements) == true)
                {
                    foreach (string file in Directory.EnumerateFiles(achievements))
                    {
                        string name = Path.GetFileName(file);
                        int cut = name.IndexOf('_');
                        string head = cut > 0 ? name.Substring(0, cut) : name;
                        if (uint.TryParse(head, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) == true && id > 0)
                        {
                            ids.Add(id);
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            return ids;
        }
    }
}
