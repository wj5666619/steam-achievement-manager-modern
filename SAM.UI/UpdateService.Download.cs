using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace SAM.UI
{
    /// <summary>下载与安装那一段：多源抢答、分块、校验、解包。从 UpdateService.cs 拆出来，两边都是 partial。</summary>
    public static partial class UpdateService
    {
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
                    bool ok = DownloadRange(captured, temp, 0, probeBytes - 1, probeBytes, 6);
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
                System.Threading.Tasks.Task.WaitAll(tasks.ToArray(), TimeSpan.FromSeconds(8));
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
    }
}

