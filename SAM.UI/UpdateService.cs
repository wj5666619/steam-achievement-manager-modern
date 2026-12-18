using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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

            foreach (string url in ManifestSources)
            {
                string captured = url;
                tasks.Add(System.Threading.Tasks.Task.Run(() =>
                {
                    string text = FetchText(captured, 6);
                    return string.IsNullOrWhiteSpace(text) == true ? null : Parse(text);
                }));
            }

            var deadline = DateTime.UtcNow.AddSeconds(9);
            var pending = new List<System.Threading.Tasks.Task<UpdateInfo>>(tasks);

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
                        return info;
                    }
                }
                catch (Exception)
                {
                }
            }

            return null;
        }

        /// <summary>国内优先返回镜像地址，海外优先返回官方地址。</summary>
        public static string PickDownload(UpdateInfo info, bool preferMirror)
        {
            if (info == null)
            {
                return ReleasesPage;
            }

            if (info.Downloads != null && info.Downloads.Length > 0)
            {
                if (preferMirror == true)
                {
                    for (int index = info.Downloads.Length - 1; index >= 0; index--)
                    {
                        string candidate = info.Downloads[index];
                        if (string.IsNullOrWhiteSpace(candidate) == false && candidate.StartsWith("https://gh", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            return candidate;
                        }
                    }
                }

                return info.Downloads[0];
            }

            return string.IsNullOrWhiteSpace(info.PageUrl) == true ? ReleasesPage : info.PageUrl;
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
                    string asset = "https://github.com/" + Owner + "/" + Repo + "/releases/download/" + tag + "/SAM-Modern-" + version.ToString(3) + "-win-x86.zip";
                    downloads.Add(asset);
                    downloads.Add("https://ghproxy.net/" + asset);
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

        /// <summary>用系统 curl.exe 取文本：单独进程，不碰本进程的 TLS。</summary>
        private static string FetchText(string url, int timeoutSeconds)
        {
            try
            {
                if (_curlPath == null)
                {
                    string system = Path.Combine(Environment.SystemDirectory, "curl.exe");
                    _curlPath = File.Exists(system) ? system : "curl.exe";
                }

                string temp = Path.Combine(Path.GetTempPath(), "sam-update-" + Guid.NewGuid().ToString("N") + ".json");

                var startInfo = new ProcessStartInfo(_curlPath)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                };

                startInfo.ArgumentList.Add("-sS");
                startInfo.ArgumentList.Add("-L");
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
