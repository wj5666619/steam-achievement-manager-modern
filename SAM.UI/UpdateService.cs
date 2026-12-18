using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace SAM.UI
{
    /// <summary>一次检查更新得到的信息。</summary>
    public sealed class UpdateInfo
    {
        public Version Version { get; init; }

        public string Tag { get; init; }

        public string PageUrl { get; init; }

        /// <summary>候选下载地址，第一个是 GitHub 官方，后面是国内镜像。</summary>
        public string[] Downloads { get; init; }

        /// <summary>安装包的 SHA-256（十六进制，小写）。清单里有就强制校验，没有则跳过。</summary>
        public string Sha256 { get; init; }

        /// <summary>安装包字节数，用来提前发现截断的下载。</summary>
        public long Bytes { get; init; }

        /// <summary>轻量包（依赖 .NET 桌面运行时）的下载地址；清单没给就为空。</summary>
        public string[] DownloadsLite { get; init; }

        /// <summary>轻量包的 SHA-256。</summary>
        public string Sha256Lite { get; init; }

        /// <summary>轻量包的字节数。</summary>
        public long BytesLite { get; init; }

        /// <summary>清单里是否带了可用的轻量包（有地址且有哈希才算）。</summary>
        public bool HasLite =>
            this.DownloadsLite != null &&
            this.DownloadsLite.Length > 0 &&
            string.IsNullOrWhiteSpace(this.Sha256Lite) == false;
    }

    /// <summary>
    /// 在线更新源。国内 / 国外两条链路都覆盖：
    /// <list type="bullet">
    /// <item>jsDelivr（fastly 节点）—— 海外与国内多数运营商都通，作为首选；</item>
    /// <item>raw.githubusercontent.com —— 海外直连；</item>
    /// <item>ghproxy.net / gh-proxy.com —— 国内常用的 GitHub 反代；</item>
    /// <item>GitHub Pages —— 官网同源静态文件；</item>
    /// <item>GitHub API releases/latest —— 兜底，顺便拿到 tag。</item>
    /// </list>
    /// 取数据仍然走系统 curl.exe 子进程：SAM 进程装过 steamclient.dll 之后进程内 TLS 会卡死。
    /// </summary>
    public static class UpdateService
    {
        private const string Owner = "wj5666619";
        private const string Repo = "steam-achievement-manager-modern";
        private const string Branch = "main";

        /// <summary>清单在仓库里的唯一位置。曾经根目录还放过一份，那份一旦忘了更新就会让镜像源报旧版本。</summary>
        private const string ManifestPath = "site/version.json";

        /// <summary>
        /// 清单地址：国内可用的镜像与海外直连混着排，运行时并行抢答，谁先回来用谁。
        /// 全部指向 site/version.json（Pages 的 /version.json 就是它的部署副本）。
        /// </summary>
        private static readonly string[] ManifestSources =
        {
            // 海外直连 / 全球 CDN
            "https://api.github.com/repos/" + Owner + "/" + Repo + "/releases/latest",
            "https://cdn.jsdelivr.net/gh/" + Owner + "/" + Repo + "@" + Branch + "/" + ManifestPath,
            "https://fastly.jsdelivr.net/gh/" + Owner + "/" + Repo + "@" + Branch + "/" + ManifestPath,
            "https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/" + ManifestPath,
            // 国内镜像 / 反代（多家，能在国内连上的那家先应答）
            "https://gh-proxy.org/https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/" + ManifestPath,
            "https://gh-proxy.com/https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/" + ManifestPath,
            "https://" + Owner + ".github.io/" + Repo + "/version.json",
            "https://gh.nxnow.top/https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/" + ManifestPath,
            "https://ghfast.top/https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/" + ManifestPath,
            "https://ghproxy.net/https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/" + ManifestPath,
        };

        /// <summary>上次真的应答过的清单源主机，启动时先问它（和下载源记忆同一套思路）。</summary>
        public static string LastManifestHost { get; private set; }

        /// <summary>下载镜像前缀，官方直链之外的备用路线（国内可直连的反代）。</summary>
        private static readonly string[] AssetMirrors =
        {
            "https://gh-proxy.org/",
            "https://gh-proxy.com/",
            "https://gh.nxnow.top/",
            "https://ghproxy.net/",
            "https://ghfast.top/",
        };


        private static string _curlPath;

        /// <summary>正在跑的清单抓取子进程。检查一结束就全部清掉，否则它们会被家宽拖到 3 秒超时，
        /// 命令行的 stdout 管道要等它们退出才 EOF，用户看到的就是「明明 1.3 秒有结论，却 4 秒才回到提示符」。</summary>
        private static readonly List<Process> _manifestProcs = new List<Process>();

        private static void KillManifestProcs()
        {
            lock (_manifestProcs)
            {
                foreach (var process in _manifestProcs)
                {
                    try
                    {
                        if (process.HasExited == false)
                        {
                            process.Kill(true);
                        }
                    }
                    catch (Exception)
                    {
                    }
                }

                _manifestProcs.Clear();
            }
        }

        public static string ReleasesPage => "https://github.com/" + Owner + "/" + Repo + "/releases/latest";

        /// <summary>
        /// 当前跑的是不是轻量包（依赖 .NET 桌面运行时）。完整包 46 MB 上下、轻量包 1 MB 上下，
        /// 按体积判断不用读清单也不受发布方式影响。
        /// </summary>
        public static bool IsLiteInstall(string exePath)
        {
            try
            {
                var file = new FileInfo(exePath);
                return file.Exists == true && file.Length > 0 && file.Length < 10L * 1024 * 1024;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 依次问每个更新源，拿到第一个能解析的结果。整体阻塞，调用方放到后台线程上。
        /// 全部失败返回 null（调用方按「检查失败」处理，不影响主流程）。
        /// </summary>
        public static UpdateInfo Check()
        {
            // 测试钩子：设了 SAM_UPDATE_MANIFEST 就只问这一个地址（本地 file:// 也能用），正常使用不会设置。
            string custom = Environment.GetEnvironmentVariable("SAM_UPDATE_MANIFEST");
            string[] sources = string.IsNullOrWhiteSpace(custom) == true ? OrderManifestSources() : new[] { custom };

            var deadline = DateTime.UtcNow.AddSeconds(3.5);
            // CDN 可能还缓存着上一个版本号，所以第一个到的结果不当最终答案：
            // 首答之后再留 0.7 秒窗口收其它源；只要有第二个源复述同一份版本+哈希就立刻收敛。
            DateTime settle = DateTime.MaxValue;
            var pending = new List<System.Threading.Tasks.Task<KeyValuePair<string, UpdateInfo>>>();
            var found = new List<KeyValuePair<string, UpdateInfo>>();

            // 分段起跑：先放最有希望的三路（上次成功的主机 + 官网 Pages + 官方 rawAPI），
            // 家宽并发建 TLS 会互相抢，全十路一起上反而把首答时间拖到 1.3 秒以上。
            int launched = 0;
            int firstWave = Math.Min(3, sources.Length);
            for (; launched < firstWave; launched++)
            {
                pending.Add(Launch(sources[launched]));
            }

            var clock = Stopwatch.StartNew();

            while (pending.Count > 0)
            {
                int remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                if (remaining <= 0)
                {
                    break;
                }

                // 首波 0.7 秒还没人应答（或已经有答案需要交叉核对）就把剩下的源全放出去。
                if (launched < sources.Length && (found.Count > 0 || clock.ElapsedMilliseconds > 700))
                {
                    for (; launched < sources.Length; launched++)
                    {
                        pending.Add(Launch(sources[launched]));
                    }
                }

                // 关键：这里必须带超时等待。以前是不带超时的 WhenAny，只要还有一个被墙的源
                // 在 curl 里挂着，整个检查就得等它 6 秒超时才返回，用户看到的就是「转圈半天」。
                int waitMs = remaining;
                if (found.Count > 0)
                {
                    waitMs = Math.Min(remaining, Math.Max(0, (int)(settle - DateTime.UtcNow).TotalMilliseconds));
                }

                if (waitMs <= 0)
                {
                    break;
                }

                int index = System.Threading.Tasks.Task.WaitAny(pending.ToArray(), waitMs);
                if (index < 0)
                {
                    break;
                }

                var finished = pending[index];
                pending.RemoveAt(index);

                try
                {
                    var pair = finished.GetAwaiter().GetResult();
                    if (pair.Value != null && pair.Value.Version != null)
                    {
                        found.Add(pair);
                        if (settle == DateTime.MaxValue)
                        {
                            settle = DateTime.UtcNow.AddMilliseconds(700);
                        }
                        else if (Agrees(found))
                        {
                            break;
                        }
                    }
                }
                catch (Exception)
                {
                }

                if (found.Count > 0 && (DateTime.UtcNow >= settle || found.Count >= 4))
                {
                    break;
                }
            }

            KillManifestProcs();

            Log.Write("update", "清单检查用时 " + clock.ElapsedMilliseconds + " ms，应答 " + found.Count + " 路，已放 " + launched + "/" + sources.Length);

            if (found.Count == 0)
            {
                // 全源都失败（断网 / 全部被拦）时退回上次成功的清单，至少还能告诉用户「当前已是最新」。
                UpdateInfo cached = LoadManifestCache();
                if (cached != null)
                {
                    Log.Write("update", "全部清单源失败，用上次缓存的 " + cached.Version);
                }

                return cached;
            }

            // 版本号取最大；同版本里谁的 sha256 被更多源复述就用谁（单个源被投毒时至少要对不上其他源）。
            int bestVotes = 0;
            KeyValuePair<string, UpdateInfo> best = default;
            foreach (var candidate in found)
            {
                int votes = 0;
                foreach (var other in found)
                {
                    if (other.Value.Version == candidate.Value.Version &&
                        string.Equals(other.Value.Sha256, candidate.Value.Sha256, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        votes++;
                    }
                }

                if (best.Value == null ||
                    candidate.Value.Version > best.Value.Version ||
                    (candidate.Value.Version == best.Value.Version && votes > bestVotes))
                {
                    best = candidate;
                    bestVotes = votes;
                }
            }

            RecordManifestSource(best.Key);
            SaveManifestCache(best.Value);
            return best.Value;
        }

        /// <summary>把一路清单源丢到线程池上取，返回可等待的任务。</summary>
        private static System.Threading.Tasks.Task<KeyValuePair<string, UpdateInfo>> Launch(string url)
        {
            string captured = url;
            return System.Threading.Tasks.Task.Run(() =>
            {
                UpdateInfo parsed = FetchManifest(captured);
                return new KeyValuePair<string, UpdateInfo>(captured, parsed);
            });
        }

        /// <summary>已有两路以上应答、且版本号与哈希完全一致 —— 可以不再等其它源。</summary>
        private static bool Agrees(List<KeyValuePair<string, UpdateInfo>> found)
        {
            if (found.Count < 2)
            {
                return false;
            }

            var first = found[0].Value;
            foreach (var item in found)
            {
                if (item.Value.Version != first.Version)
                {
                    return false;
                }

                if (string.Equals(item.Value.Sha256 ?? string.Empty, first.Sha256 ?? string.Empty, StringComparison.OrdinalIgnoreCase) == false)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>把上次应答过的清单源提到最前面，省掉每次从头的超时等待。</summary>
        private static string[] OrderManifestSources()
        {
            string warm = AppSettings.UpdateManifestSource;
            if (string.IsNullOrWhiteSpace(warm) == true)
            {
                return ManifestSources;
            }

            var ordered = new List<string>(ManifestSources.Length);
            foreach (string candidate in ManifestSources)
            {
                if (candidate.IndexOf(warm, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ordered.Add(candidate);
                }
            }

            foreach (string candidate in ManifestSources)
            {
                if (ordered.Contains(candidate) == false)
                {
                    ordered.Add(candidate);
                }
            }

            return ordered.ToArray();
        }

        /// <summary>记下这次真正供上数据的清单源主机（写设置，下次优先）。</summary>
        private static void RecordManifestSource(string url)
        {
            try
            {
                if (Uri.TryCreate(url, UriKind.Absolute, out Uri parsed) == false)
                {
                    return;
                }

                LastManifestHost = parsed.Host;
                if (string.Equals(AppSettings.UpdateManifestSource, parsed.Host, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return;
                }

                AppSettings.UpdateManifestSource = parsed.Host;
                AppSettings.Save();
            }
            catch (Exception)
            {
            }
        }

        /// <summary>清单缓存文件：全源都失败时拿来兜底，省得界面只能显示「检查失败」。</summary>
        public static string ManifestCachePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SAM-Modern", "manifest-cache.json");

        /// <summary>把这次成功的清单写进缓存（带时间戳，7 天内才算有效）。</summary>
        public static void SaveManifestCache(UpdateInfo info)
        {
            try
            {
                if (info == null || info.Version == null)
                {
                    return;
                }

                string path = ManifestCachePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));

                var payload = new Dictionary<string, object>
                {
                    { "savedAt", DateTimeOffset.UtcNow.ToUnixTimeSeconds() },
                    { "version", info.Version.ToString() },
                    { "tag", info.Tag },
                    { "pageUrl", info.PageUrl },
                    { "sha256", info.Sha256 },
                    { "bytes", info.Bytes },
                    { "sha256Lite", info.Sha256Lite },
                    { "bytesLite", info.BytesLite },
                    { "downloads", info.Downloads ?? Array.Empty<string>() },
                    { "downloadsLite", info.DownloadsLite ?? Array.Empty<string>() },
                };

                File.WriteAllText(path, JsonSerializer.Serialize(payload), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Write("update", "写清单缓存失败 " + ex.Message);
            }
        }

        /// <summary>读缓存清单；文件不存在、坏掉或超过 7 天都返回 null。</summary>
        public static UpdateInfo LoadManifestCache()
        {
            try
            {
                string path = ManifestCachePath;
                if (File.Exists(path) == false)
                {
                    return null;
                }

                using var document = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
                var root = document.RootElement;

                if (root.TryGetProperty("savedAt", out var stamp) == false || stamp.ValueKind != JsonValueKind.Number)
                {
                    return null;
                }

                var age = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(stamp.GetInt64());
                if (age > TimeSpan.FromDays(7) || age < TimeSpan.FromDays(-1))
                {
                    return null;
                }

                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>国内优先返回镜像地址，海外优先返回官方地址。</summary>
        public static string PickDownload(UpdateInfo info, bool preferMirror)
        {
            string[] all = PickDownloads(info, preferMirror);
            return all.Length == 0 ? ReleasesPage : all[0];
        }

        /// <summary>按偏好排好序的下载地址：首选在前，其余作为失败后的备用。</summary>
        public static string[] PickDownloads(UpdateInfo info, bool preferMirror)
        {
            return PickDownloads(info, preferMirror, null);
        }

        /// <summary>把上次成功过的源提到最前面（分块下载时它也会先被探测）。</summary>
        public static string[] PickDownloads(UpdateInfo info, bool preferMirror, string preferredHost)
        {
            return PickDownloads(info, preferMirror, preferredHost, false);
        }

        /// <summary>
        /// 按运行形态取地址：轻量版装的就该拿轻量包（0.6 MB 而不是 41 MB），
        /// 清单里没写轻量包时退回完整包，保证老清单也能更新。
        /// </summary>
        public static string[] PickDownloads(UpdateInfo info, bool preferMirror, string preferredHost, bool lite)
        {
            if (info == null)
            {
                return new[] { ReleasesPage };
            }

            string[] source = (lite == true && info.HasLite == true) ? info.DownloadsLite : info.Downloads;
            if (source == null || source.Length == 0)
            {
                return new[] { ReleasesPage };
            }

            var mirrors = new List<string>();
            var official = new List<string>();

            foreach (string candidate in source)
            {
                if (string.IsNullOrWhiteSpace(candidate) == true)
                {
                    continue;
                }

                bool isOfficial = candidate.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) == true ||
                                  candidate.StartsWith("https://objects.githubusercontent.com/", StringComparison.OrdinalIgnoreCase) == true;

                if (isOfficial == true)
                {
                    if (official.Contains(candidate) == false)
                    {
                        official.Add(candidate);
                    }
                }
                else if (mirrors.Contains(candidate) == false)
                {
                    mirrors.Add(candidate);
                }
            }

            var ordered = new List<string>();

            if (preferMirror == true)
            {
                ordered.AddRange(mirrors);
                ordered.AddRange(official);
            }
            else
            {
                ordered.AddRange(official);
                ordered.AddRange(mirrors);
            }

            if (ordered.Count == 0)
            {
                ordered.Add(ReleasesPage);
            }

            if (string.IsNullOrWhiteSpace(preferredHost) == false && ordered.Count > 1)
            {
                int hit = ordered.FindIndex(url => url.IndexOf(preferredHost, StringComparison.OrdinalIgnoreCase) >= 0);
                if (hit > 0)
                {
                    string warm = ordered[hit];
                    ordered.RemoveAt(hit);
                    ordered.Insert(0, warm);
                }
            }

            return ordered.ToArray();
        }

        /// <summary>问一下远端文件多大，拿不到就返回 0（进度改成按体积显示）。</summary>
        public static long GetRemoteSize(string url, int timeoutSeconds)
        {
            string text = FetchText(url, timeoutSeconds, true);
            if (string.IsNullOrEmpty(text) == true)
            {
                return 0;
            }

            foreach (string line in text.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("content-length:", StringComparison.OrdinalIgnoreCase) == true)
                {
                    if (long.TryParse(trimmed.Substring("content-length:".Length).Trim(), out long size) == true)
                    {
                        return size;
                    }
                }
            }

            return 0;
        }

        /// <summary>
        /// 在线下载安装包：走 curl.exe 子进程写到目标文件，边下边回进度（已下载字节 / 总字节，总字节未知时为 0）。
        /// 返回是否成功；<paramref name="cancelled"/> 返回 true 时中止。
        /// </summary>
        public static bool Download(string url, string destPath, long total, Action<long, long> progress, Func<bool> cancelled, int timeoutSeconds)
        {
            try
            {
                string directory = Path.GetDirectoryName(destPath);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                try
                {
                    File.Delete(destPath);
                }
                catch (Exception)
                {
                }

                string curl = ResolveCurl();

                var startInfo = new ProcessStartInfo(curl)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = false,
                    RedirectStandardOutput = false,
                };

                startInfo.ArgumentList.Add("-sS");
                startInfo.ArgumentList.Add("-L");
                startInfo.ArgumentList.Add("--ssl-no-revoke");
                startInfo.ArgumentList.Add("--max-time");
                startInfo.ArgumentList.Add(timeoutSeconds.ToString());
                // 卡住（低于 4 KB/s 超过 20 秒）就自己退出，好让上层换下一个源。
                startInfo.ArgumentList.Add("--speed-limit");
                startInfo.ArgumentList.Add("4096");
                startInfo.ArgumentList.Add("--speed-time");
                startInfo.ArgumentList.Add("20");
                startInfo.ArgumentList.Add("-A");
                startInfo.ArgumentList.Add("SAM-Modern-Updater");
                startInfo.ArgumentList.Add("-o");
                startInfo.ArgumentList.Add(destPath);
                startInfo.ArgumentList.Add(url);

                using (var process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return false;
                    }

                    var clock = Stopwatch.StartNew();
                    long previous = -1;
                    var still = Stopwatch.StartNew();

                    while (process.WaitForExit(150) == false)
                    {
                        long now = FileLength(destPath);
                        if (now != previous)
                        {
                            previous = now;
                            still.Restart();
                        }
                        else if (still.Elapsed.TotalSeconds > 30)
                        {
                            Kill(process);
                            return false;
                        }

                        if (cancelled != null && cancelled() == true)
                        {
                            Kill(process);
                            return false;
                        }

                        if (clock.Elapsed.TotalSeconds > timeoutSeconds + 5)
                        {
                            Kill(process);
                            return false;
                        }

                        if (progress != null)
                        {
                            progress(FileLength(destPath), total);
                        }
                    }

                    if (progress != null)
                    {
                        progress(FileLength(destPath), total);
                    }

                    return process.ExitCode == 0 && FileLength(destPath) > 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 多源分块下载：把安装包切成若干块，同时从 GitHub 直链和各镜像各取一块，谁快谁多干。
        /// 单连接只有几十 KB/s 的环境（国内直连被限速）能叠出数倍吞吐；某块卡住就自动换下一个源重试同一块，不用从头再来。
        /// 全部完成后再按顺序拼回整包，并校验是不是真的 zip。
        /// </summary>
        public static bool DownloadFast(string[] urls, string destPath, long total, Action<long, long> progress, Func<bool> cancelled, int timeoutSeconds, string sha256 = null, Action<string> sourceSeen = null)
        {
            try
            {
                var sources = new List<string>();
                foreach (string url in urls ?? Array.Empty<string>())
                {
                    if (string.IsNullOrWhiteSpace(url) == false && sources.Contains(url) == false)
                    {
                        sources.Add(url);
                    }
                }

                if (sources.Count == 0)
                {
                    return false;
                }

                string directory = Path.GetDirectoryName(destPath);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                if (total <= 0)
                {
                    foreach (string url in sources)
                    {
                        total = GetRemoteSize(url, 8);
                        if (total > 0)
                        {
                            break;
                        }
                    }
                }

                // 总大小都问不到，或者文件太小，就没必要分块，退回单源顺序下载。
                if (total < 4L * 1024 * 1024)
                {
                    foreach (string url in sources)
                    {
                        if (Download(url, destPath, total, progress, cancelled, timeoutSeconds) == true &&
                            IsZip(destPath) == true &&
                            Verify(destPath, sha256) == true)
                        {
                            try
                            {
                                sourceSeen?.Invoke(url);
                            }
                            catch (Exception)
                            {
                            }

                            return true;
                        }
                    }

                    return false;
                }

                string partsDirectory = destPath + ".parts";

                // 上一次没下完留下的分块接着用：长度对得上的块直接算完成，断了也不用从头再来。
                try
                {
                    if (Directory.Exists(partsDirectory) == false)
                    {
                        Directory.CreateDirectory(partsDirectory);
                    }
                }
                catch (Exception)
                {
                    return false;
                }

                // 先各取 64 KB 摸一下每家镜像的真实速度，慢的、挂掉的直接排掉，别让它们拖后腿。
                sources = RankSources(sources, total);

                // 块小一点、并发多一点：镜像单连接通常只有 30–90 KB/s，多开几条能叠上去，
                // 而且最后剩下的块越小，「尾巴」拖得越短。
                int workers = Math.Min(8, Math.Max(3, sources.Count * 2));
                long chunkSize = Math.Max(1L * 1024 * 1024, total / 24);
                int chunkCount = (int)((total + chunkSize - 1) / chunkSize);

                var queue = new List<int>();
                for (int index = 0; index < chunkCount; index++)
                {
                    queue.Add(index);
                }

                var done = new bool[chunkCount];
                var failed = false;
                var resultLock = new object();
                var workersList = new List<System.Threading.Thread>();
                var clock = Stopwatch.StartNew();

                // 先把「上次已经下完的块」认出来，剩下的才排队。
                for (int index = 0; index < chunkCount; index++)
                {
                    long start = index * chunkSize;
                    long expected = Math.Min(total - start, chunkSize);
                    string part = Path.Combine(partsDirectory, index.ToString("000"));
                    if (FileLength(part) == expected)
                    {
                        done[index] = true;
                        queue.Remove(index);
                    }
                    else
                    {
                        try
                        {
                            if (File.Exists(part) == true)
                            {
                                File.Delete(part);
                            }
                        }
                        catch (Exception)
                        {
                        }
                    }
                }

                for (int worker = 0; worker < workers; worker++)
                {
                    int seed = worker;
                    var thread = new System.Threading.Thread(() =>
                    {
                        while (true)
                        {
                            if (cancelled != null && cancelled() == true)
                            {
                                return;
                            }

                            int index = -1;
                            lock (resultLock)
                            {
                                if (failed == true || queue.Count == 0)
                                {
                                    return;
                                }

                                index = queue[0];
                                queue.RemoveAt(0);
                            }

                            long start = index * chunkSize;
                            long end = Math.Min(total - 1, start + chunkSize - 1);
                            long expected = end - start + 1;
                            string part = Path.Combine(partsDirectory, index.ToString("000"));

                            bool ok = false;
                            string usedUrl = null;
                            int attempts = Math.Max(3, sources.Count);
                            for (int attempt = 0; attempt < attempts && ok == false; attempt++)
                            {
                                if (cancelled != null && cancelled() == true)
                                {
                                    return;
                                }

                                // 第 0 次用离自己最近的快源，之后逐个换，避免所有人和慢源死磕。
                                string url = sources[(index + seed + attempt) % sources.Count];
                                ok = DownloadRange(url, part, start, end, expected, timeoutSeconds);
                                if (ok == true)
                                {
                                    usedUrl = url;
                                }
                            }

                            if (ok == true)
                            {
                                if (usedUrl != null && sourceSeen != null)
                                {
                                    try
                                    {
                                        sourceSeen(usedUrl);
                                    }
                                    catch (Exception)
                                    {
                                    }
                                }

                                lock (resultLock)
                                {
                                    done[index] = true;
                                }
                            }
                            else
                            {
                                lock (resultLock)
                                {
                                    failed = true;
                                }

                                return;
                            }
                        }
                    });

                    thread.IsBackground = true;
                    workersList.Add(thread);
                    thread.Start();
                }

                while (true)
                {
                    bool alive = false;
                    foreach (var thread in workersList)
                    {
                        if (thread.IsAlive == true)
                        {
                            alive = true;
                            break;
                        }
                    }

                    if (progress != null)
                    {
                        long got = 0;
                        for (int index = 0; index < chunkCount; index++)
                        {
                            if (done[index] == true)
                            {
                                long start = index * chunkSize;
                                got += Math.Min(total - start, chunkSize);
                            }
                            else
                            {
                                got += FileLength(Path.Combine(partsDirectory, index.ToString("000")));
                            }
                        }

                        progress(Math.Min(got, total), total);
                    }

                    if (cancelled != null && cancelled() == true)
                    {
                        return false;
                    }

                    if (alive == false)
                    {
                        break;
                    }

                    if (clock.Elapsed.TotalSeconds > timeoutSeconds)
                    {
                        return false;
                    }

                    System.Threading.Thread.Sleep(160);
                }

                if (failed == true)
                {
                    return false;
                }

                // 按块序拼回整包。
                try
                {
                    if (File.Exists(destPath) == true)
                    {
                        File.Delete(destPath);
                    }
                }
                catch (Exception)
                {
                }

                using (var output = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    for (int index = 0; index < chunkCount; index++)
                    {
                        string part = Path.Combine(partsDirectory, index.ToString("000"));
                        using var input = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        input.CopyTo(output);
                    }
                }

                ResetDirectory(partsDirectory);

                if (progress != null)
                {
                    progress(FileLength(destPath), total);
                }

                if (IsZip(destPath) == false)
                {
                    return false;
                }

                // 清单里写了 SHA-256 就必须对上：镜像可能被投毒、也可能被中间设备塞了个坏包，
                // 只查「是不是 zip」挡不住这些。对不上就把整包和分块一起删掉，别让下次接着用脏数据。
                if (Verify(destPath, sha256) == false)
                {
                    try
                    {
                        File.Delete(destPath);
                    }
                    catch (Exception)
                    {
                    }

                    return false;
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 给每个源各取 64 KB，按实测速度从快到慢排序；一 KB 都拿不到的源直接扔掉。
        /// 这一步只花几秒，却能避免让挂掉/极慢的镜像拖垮整体速度。全都没测通就退回原顺序。
        /// </summary>
        private static List<string> RankSources(List<string> sources, long total)
        {
            if (sources.Count <= 1)
            {
                return sources;
            }

            long probeBytes = Math.Min(65536L, Math.Max(4096L, total / 32));
            var scored = new List<KeyValuePair<string, double>>();
            var tasks = new List<System.Threading.Tasks.Task<KeyValuePair<string, double>>>();
            var probeLock = new object();
            int counter = 0;

            foreach (string url in sources)
            {
                string captured = url;
                int slot = System.Threading.Interlocked.Increment(ref counter);
                tasks.Add(System.Threading.Tasks.Task.Run(() =>
                {
                    string temp = Path.Combine(Path.GetTempPath(), "SAM-Modern-update", "probe-" + slot + ".bin");
                    var watch = Stopwatch.StartNew();
                    bool ok = DownloadRange(captured, temp, 0, probeBytes - 1, probeBytes, 10);
                    watch.Stop();

                    try
                    {
                        if (File.Exists(temp) == true)
                        {
                            File.Delete(temp);
                        }
                    }
                    catch (Exception)
                    {
                    }

                    double speed = ok == true ? probeBytes / Math.Max(0.001, watch.Elapsed.TotalSeconds) : 0;
                    return new KeyValuePair<string, double>(captured, speed);
                }));
            }

            try
            {
                System.Threading.Tasks.Task.WaitAll(tasks.ToArray(), TimeSpan.FromSeconds(14));
            }
            catch (Exception)
            {
            }

            foreach (var task in tasks)
            {
                try
                {
                    if (task.IsCompleted == true && task.Result.Value > 0)
                    {
                        scored.Add(task.Result);
                    }
                }
                catch (Exception)
                {
                }
            }

            if (scored.Count == 0)
            {
                return sources;
            }

            scored.Sort((left, right) => right.Value.CompareTo(left.Value));

            var ranked = new List<string>();
            foreach (var item in scored)
            {
                if (ranked.Contains(item.Key) == false)
                {
                    ranked.Add(item.Key);
                }
            }

            return ranked;
        }

        /// <summary>只取一段字节写到 part 文件；退出码 0 且长度刚好等于期望值才算这一块成功。</summary>
        private static bool DownloadRange(string url, string partPath, long start, long end, long expected, int timeoutSeconds)
        {
            try
            {
                try
                {
                    if (File.Exists(partPath) == true)
                    {
                        File.Delete(partPath);
                    }
                }
                catch (Exception)
                {
                }

                var startInfo = new ProcessStartInfo(ResolveCurl())
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = false,
                    RedirectStandardOutput = false,
                };

                startInfo.ArgumentList.Add("-sS");
                startInfo.ArgumentList.Add("-L");
                startInfo.ArgumentList.Add("--ssl-no-revoke");
                startInfo.ArgumentList.Add("--connect-timeout");
                startInfo.ArgumentList.Add("10");
                startInfo.ArgumentList.Add("--max-time");
                startInfo.ArgumentList.Add(timeoutSeconds.ToString());
                // 单块低于 12 KB/s 持续 12 秒就放弃，换源重取这一块（实测可用镜像都能稳在 30 KB/s 以上，
                // 真正卡死的连接会在这里被砍掉，不会让整个下载在最后一兆字节上磨几分钟）。
                startInfo.ArgumentList.Add("--speed-limit");
                startInfo.ArgumentList.Add("12288");
                startInfo.ArgumentList.Add("--speed-time");
                startInfo.ArgumentList.Add("12");
                startInfo.ArgumentList.Add("-A");
                startInfo.ArgumentList.Add("SAM-Modern-Updater");
                startInfo.ArgumentList.Add("-r");
                startInfo.ArgumentList.Add(start.ToString() + "-" + end.ToString());
                startInfo.ArgumentList.Add("-o");
                startInfo.ArgumentList.Add(partPath);
                startInfo.ArgumentList.Add(url);

                using var process = Process.Start(startInfo);
                if (process == null)
                {
                    return false;
                }

                if (process.WaitForExit((timeoutSeconds + 20) * 1000) == false)
                {
                    Kill(process);
                    return false;
                }

                return process.ExitCode == 0 && FileLength(partPath) == expected;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>确认下到手的东西真的是 zip（镜像挂掉时常返回一个 HTML 错误页，大小对不上但内容是网页）。</summary>
        public static bool IsZip(string path)
        {
            try
            {
                if (File.Exists(path) == false || FileLength(path) < 1024)
                {
                    return false;
                }

                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                int first = stream.ReadByte();
                int second = stream.ReadByte();
                return first == 'P' && second == 'K';
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 校验安装包 SHA-256。清单没写就放行（老清单兼容），写了就必须一模一样。
        /// 用 Convert.ToHexString，比 BitConverter.ToString 少一次 Replace。
        /// </summary>
        public static bool Verify(string path, string sha256)
        {
            if (string.IsNullOrWhiteSpace(sha256) == true)
            {
                return true;
            }

            try
            {
                if (File.Exists(path) == false)
                {
                    return false;
                }

                using var algorithm = System.Security.Cryptography.SHA256.Create();
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                string actual = Convert.ToHexString(algorithm.ComputeHash(stream));
                return string.Equals(actual, sha256.Trim(), StringComparison.OrdinalIgnoreCase) == true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void ResetDirectory(string path)
        {            try
            {
                if (Directory.Exists(path) == true)
                {
                    Directory.Delete(path, true);
                }
            }
            catch (Exception)
            {
            }

            try
            {
                Directory.CreateDirectory(path);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>从下载好的 zip 里取出新的 SAM.exe（解到独立目录，避免覆盖正在运行的旧文件）。</summary>
        public static string ExtractExe(string zipPath, string destDirectory)
        {
            try
            {
                if (File.Exists(zipPath) == false)
                {
                    return null;
                }

                if (Directory.Exists(destDirectory) == true)
                {
                    try
                    {
                        Directory.Delete(destDirectory, true);
                    }
                    catch (Exception)
                    {
                    }
                }

                Directory.CreateDirectory(destDirectory);

                using var archive = System.IO.Compression.ZipFile.OpenRead(zipPath);
                foreach (var entry in archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("SAM.exe", StringComparison.OrdinalIgnoreCase) == false)
                    {
                        continue;
                    }

                    string target = Path.Combine(destDirectory, "SAM.exe");
                    entry.ExtractToFile(target, true);
                    return target;
                }

                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void Kill(Process process)
        {
            try
            {
                process.Kill(true);
            }
            catch (Exception)
            {
            }
        }

        private static long FileLength(string path)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists == true ? info.Length : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static string ResolveCurl()
        {
            if (_curlPath == null)
            {
                string system = Path.Combine(Environment.SystemDirectory, "curl.exe");
                _curlPath = File.Exists(system) ? system : "curl.exe";
            }

            return _curlPath;
        }

        /// <summary>取一个清单地址并解析；拿不到或解析不了都返回 null。</summary>
        private static UpdateInfo FetchManifest(string url)
        {
            try
            {
                string text = FetchText(url, 3, false, true);
                return ParseManifest(text);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 解析清单一小段 JSON（公开、可单测）：既接受自建的 site/version.json，
        /// 也接受 GitHub API 的 releases/latest（只有 tag_name）。
        /// </summary>
        public static UpdateInfo ParseManifest(string text)
        {
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                return null;
            }

            return Parse(text);
        }

        private static UpdateInfo Parse(string text)
        {
            try
            {
                using var document = JsonDocument.Parse(text);
                var root = document.RootElement;

                string versionText = null;
                string tag = null;
                string page = null;
                string sha256 = null;
                long bytes = 0;
                string sha256Lite = null;
                long bytesLite = 0;
                var downloads = new List<string>();
                var downloadsLite = new List<string>();

                if (root.TryGetProperty("sha256", out var shaElement) == true && shaElement.ValueKind == JsonValueKind.String)
                {
                    sha256 = shaElement.GetString();
                }

                if (root.TryGetProperty("bytes", out var bytesElement) == true && bytesElement.TryGetInt64(out long size) == true)
                {
                    bytes = size;
                }

                if (root.TryGetProperty("sha256Lite", out var shaLiteElement) == true && shaLiteElement.ValueKind == JsonValueKind.String)
                {
                    sha256Lite = shaLiteElement.GetString();
                }

                if (root.TryGetProperty("bytesLite", out var bytesLiteElement) == true && bytesLiteElement.TryGetInt64(out long sizeLite) == true)
                {
                    bytesLite = sizeLite;
                }

                if (root.TryGetProperty("version", out var versionElement) == true)
                {
                    versionText = versionElement.GetString();
                }

                if (root.TryGetProperty("tag", out var tagElement) == true)
                {
                    tag = tagElement.GetString();
                }

                if (root.TryGetProperty("page", out var pageElement) == true)
                {
                    page = pageElement.GetString();
                }

                if (root.TryGetProperty("downloads", out var downloadElement) == true &&
                    downloadElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in downloadElement.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String)
                        {
                            downloads.Add(item.GetString());
                        }
                    }
                }

                if (root.TryGetProperty("downloadsLite", out var downloadLiteElement) == true &&
                    downloadLiteElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in downloadLiteElement.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String)
                        {
                            downloadsLite.Add(item.GetString());
                        }
                    }
                }

                // GitHub API 兜底：只有 tag_name
                if (string.IsNullOrEmpty(tag) == true && root.TryGetProperty("tag_name", out var tagNameElement) == true)
                {
                    tag = tagNameElement.GetString();
                }

                if (string.IsNullOrEmpty(versionText) == true && string.IsNullOrEmpty(tag) == false)
                {
                    versionText = tag.TrimStart('v', 'V');
                }

                var version = ParseVersion(versionText);
                if (version == null)
                {
                    return null;
                }

                if (string.IsNullOrEmpty(page) == true)
                {
                    page = ReleasesPage;
                }

                if (downloads.Count == 0 && string.IsNullOrEmpty(tag) == false)
                {
                    // GitHub API 只给 tag，这里按发布约定补全地址：官方直链 + 国内能连上的几家反代。
                    string asset = "https://github.com/" + Owner + "/" + Repo + "/releases/download/" + tag + "/SAM-Modern-" + version.ToString(3) + "-win-x86.zip";
                    downloads.Add(asset);

                    foreach (string mirror in AssetMirrors)
                    {
                        downloads.Add(mirror + asset);
                    }
                }

                // 清单只给了轻量包哈希、没给地址时，按同一个命名规则补出官方直链与镜像。
                if (downloadsLite.Count == 0 && string.IsNullOrWhiteSpace(sha256Lite) == false && string.IsNullOrEmpty(tag) == false)
                {
                    string liteAsset = "https://github.com/" + Owner + "/" + Repo + "/releases/download/" + tag + "/SAM-Modern-" + version.ToString(3) + "-win-x86-fd.zip";
                    downloadsLite.Add(liteAsset);

                    foreach (string mirror in AssetMirrors)
                    {
                        downloadsLite.Add(mirror + liteAsset);
                    }
                }

                return new UpdateInfo
                {
                    Version = version,
                    Tag = tag,
                    PageUrl = page,
                    Downloads = downloads.ToArray(),
                    Sha256 = sha256,
                    Bytes = bytes,
                    DownloadsLite = downloadsLite.ToArray(),
                    Sha256Lite = sha256Lite,
                    BytesLite = bytesLite,
                };
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static Version ParseVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                return null;
            }

            string trimmed = text.Trim().TrimStart('v', 'V');
            int cut = trimmed.IndexOfAny(new[] { '-', '+', ' ' });
            if (cut > 0)
            {
                trimmed = trimmed.Substring(0, cut);
            }

            if (Version.TryParse(trimmed, out Version parsed) == true)
            {
                return parsed;
            }

            return null;
        }

        /// <summary>用系统 curl.exe 取文本：单独进程，不碰本进程的 TLS。headOnly=true 时只取响应头（用于问文件大小）。</summary>
        private static string FetchText(string url, int timeoutSeconds, bool headOnly = false, bool track = false)
        {
            try
            {
                string curl = ResolveCurl();

                string temp = Path.Combine(Path.GetTempPath(), "sam-update-" + Guid.NewGuid().ToString("N") + ".json");

                var startInfo = new ProcessStartInfo(curl)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                };

                startInfo.ArgumentList.Add("-sS");
                startInfo.ArgumentList.Add("-L");
                if (headOnly == true)
                {
                    startInfo.ArgumentList.Add("-I");
                }

                startInfo.ArgumentList.Add("--ssl-no-revoke");
                startInfo.ArgumentList.Add("--max-time");
                startInfo.ArgumentList.Add(timeoutSeconds.ToString());
                startInfo.ArgumentList.Add("-A");
                startInfo.ArgumentList.Add("SAM-Modern-Updater");
                startInfo.ArgumentList.Add("-o");
                startInfo.ArgumentList.Add(temp);
                startInfo.ArgumentList.Add(url);

                string text = null;

                using (var process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return null;
                    }

                    if (track == true)
                    {
                        lock (_manifestProcs)
                        {
                            _manifestProcs.Add(process);
                        }
                    }

                    var errorTask = process.StandardError.ReadToEndAsync();
                    process.StandardOutput.ReadToEnd();

                    bool exited = process.WaitForExit((timeoutSeconds + 2) * 1000);
                    if (exited == false)
                    {
                        try
                        {
                            process.Kill(true);
                        }
                        catch (Exception)
                        {
                        }
                    }
                    else if (process.ExitCode == 0)
                    {
                        try
                        {
                            text = File.ReadAllText(temp, Encoding.UTF8);
                        }
                        catch (IOException)
                        {
                        }
                    }

                    GC.KeepAlive(errorTask);
                }

                try
                {
                    File.Delete(temp);
                }
                catch (Exception)
                {
                }

                return text;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
