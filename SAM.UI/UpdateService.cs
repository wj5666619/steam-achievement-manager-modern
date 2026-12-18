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

        /// <summary>
        /// 清单地址：国内可用的镜像与海外直连混着排，运行时并行抢答，谁先回来用谁。
        /// </summary>
        private static readonly string[] ManifestSources =
        {
            // 海外直连 / 全球 CDN
            "https://api.github.com/repos/" + Owner + "/" + Repo + "/releases/latest",
            "https://cdn.jsdelivr.net/gh/" + Owner + "/" + Repo + "@" + Branch + "/version.json",
            "https://fastly.jsdelivr.net/gh/" + Owner + "/" + Repo + "@" + Branch + "/version.json",
            "https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/version.json",
            // 国内镜像 / 反代
            "https://gh-proxy.com/https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/version.json",
            "https://" + Owner + ".github.io/" + Repo + "/version.json",
            "https://ghproxy.net/https://raw.githubusercontent.com/" + Owner + "/" + Repo + "/" + Branch + "/version.json",
        };

        private static string _curlPath;

        public static string ReleasesPage => "https://github.com/" + Owner + "/" + Repo + "/releases/latest";

        /// <summary>
        /// 依次问每个更新源，拿到第一个能解析的结果。整体阻塞，调用方放到后台线程上。
        /// 全部失败返回 null（调用方按「检查失败」处理，不影响主流程）。
        /// </summary>
        public static UpdateInfo Check()
        {
            // 并行抢答：被墙的源最多耗掉自己的 6 秒，不会拖住整体；
            // 先回来的那个有效结果直接用，其余子进程由 curl 自己超时退出。
            var tasks = new List<System.Threading.Tasks.Task<UpdateInfo>>();

            // 测试钩子：设了 SAM_UPDATE_MANIFEST 就只问这一个地址（本地 file:// 也能用），正常使用不会设置。
            string custom = Environment.GetEnvironmentVariable("SAM_UPDATE_MANIFEST");
            string[] sources = string.IsNullOrWhiteSpace(custom) == true ? ManifestSources : new[] { custom };

            foreach (string url in sources)
            {
                string captured = url;
                tasks.Add(System.Threading.Tasks.Task.Run(() =>
                {
                    string text = FetchText(captured, 6);
                    return string.IsNullOrWhiteSpace(text) == true ? null : Parse(text);
                }));
            }

            var deadline = DateTime.UtcNow.AddSeconds(9);
            // CDN 可能还缓存着上一个版本号，所以第一个到的结果不当最终答案：
            // 再等 1.4 秒把其它源也收回来，取版本号最大的那个。
            var settle = DateTime.UtcNow.AddMilliseconds(1400);
            var pending = new List<System.Threading.Tasks.Task<UpdateInfo>>(tasks);
            var found = new List<UpdateInfo>();

            while (pending.Count > 0)
            {
                int remaining = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                if (remaining <= 0)
                {
                    break;
                }

                var finished = System.Threading.Tasks.Task.WhenAny(pending).GetAwaiter().GetResult();
                pending.Remove(finished);

                try
                {
                    var info = finished.GetAwaiter().GetResult();
                    if (info != null && info.Version != null)
                    {
                        found.Add(info);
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

            UpdateInfo best = null;
            foreach (UpdateInfo candidate in found)
            {
                if (best == null || candidate.Version > best.Version)
                {
                    best = candidate;
                }
            }

            return best;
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
            if (info == null || info.Downloads == null || info.Downloads.Length == 0)
            {
                return new[] { ReleasesPage };
            }

            var ordered = new List<string>();

            if (preferMirror == true)
            {
                for (int index = info.Downloads.Length - 1; index >= 0; index--)
                {
                    string candidate = info.Downloads[index];
                    if (string.IsNullOrWhiteSpace(candidate) == false &&
                        candidate.StartsWith("https://gh", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        ordered.Add(candidate);
                    }
                }
            }

            foreach (string candidate in info.Downloads)
            {
                if (string.IsNullOrWhiteSpace(candidate) == false && ordered.Contains(candidate) == false)
                {
                    ordered.Add(candidate);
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

        private static UpdateInfo Parse(string text)
        {
            try
            {
                using var document = JsonDocument.Parse(text);
                var root = document.RootElement;

                string versionText = null;
                string tag = null;
                string page = null;
                var downloads = new List<string>();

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
                    // GitHub API 只给 tag，这里按发布约定补全地址：官方直链 + 两个国内反代。
                    string asset = "https://github.com/" + Owner + "/" + Repo + "/releases/download/" + tag + "/SAM-Modern-" + version.ToString(3) + "-win-x86.zip";
                    downloads.Add(asset);
                    downloads.Add("https://ghproxy.net/" + asset);
                    downloads.Add("https://gh-proxy.com/" + asset);
                }

                return new UpdateInfo
                {
                    Version = version,
                    Tag = tag,
                    PageUrl = page,
                    Downloads = downloads.ToArray(),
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
        private static string FetchText(string url, int timeoutSeconds, bool headOnly = false)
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
