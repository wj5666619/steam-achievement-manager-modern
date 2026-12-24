/* Steam Achievement Manager — 批量模块（本文件为新增代码）
 *
 * 无人值守模式：不建任何窗口，进度写 stdout，结果写报告，退出码给脚本判断。
 *
 *   SAM.exe batch --headless --yes
 *   SAM.exe batch --headless --yes --only-failed --report out.json
 *   SAM.exe batch --headless --yes --quick          # 只跑本机已有成就数据的那几款
 *
 * 退出码：0 = 全部成功（含正常的跳过）；1 = 有失败；2 = 前置条件不满足（Steam 没开、找不到自己等）。
 * 这里刻意不复用 BatchForm：窗口那套逻辑缠着控件与进度条，脚本场景只需要「扫 → 跑 → 记账 → 出报告」。
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SAM.Batch
{
    /// <summary>按机器能力决定并发：不再写死 8 路。</summary>
    internal static class BatchThrottle
    {
        /// <summary>单款游戏子进程的实测峰值内存（MB），留一点余量。</summary>
        private const double PeakMb = 130;

        /// <summary>
        /// 默认并发 = min(上限, 可用内存 / 单款峰值 * 0.55, CPU 核数 * 2)；
        /// 环境变量 SAM_BATCH_WORKERS 显式指定时优先。
        /// </summary>
        public static int Resolve(int total)
        {
            if (total <= 0)
            {
                return 1;
            }

            string setting = Environment.GetEnvironmentVariable("SAM_BATCH_WORKERS");
            if (int.TryParse(setting, out int wanted) == true && wanted > 0)
            {
                return Math.Max(1, Math.Min(Math.Min(wanted, 16), total));
            }

            // 8.21.0：设置页里显式填了就听它的（0 = 自动）
            int configured = SAM.UI.AppSettings.BatchWorkers;
            if (configured > 0)
            {
                return Math.Max(1, Math.Min(configured, total));
            }

            int byMemory = 8;
            try
            {
                long available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
                if (available > 0)
                {
                    double megabytes = available / 1024d / 1024d;
                    byMemory = (int)Math.Floor(megabytes * 0.55d / PeakMb);
                }
            }
            catch (Exception)
            {
            }

            int byCpu = Environment.ProcessorCount * 2;

            int workers = Math.Min(Math.Min(byMemory, byCpu), 12);
            workers = Math.Max(2, workers);

            return Math.Max(1, Math.Min(workers, total));
        }
    }

    /// <summary>命令行批量的选项。</summary>
    internal sealed class BatchCliOptions
    {
        public bool OnlyFailed { get; set; }

        /// <summary>只列清单，不解锁（--dry-run）。</summary>
        public bool DryRun { get; set; }
        public bool QuickOnly { get; set; }

        /// <summary>--rescan：先清掉本地名单缓存再扫描。</summary>
        public bool Rescan { get; set; }
        public bool Incremental { get; set; } = true;
        public int Limit { get; set; }
        public string ReportPath { get; set; }
        public bool JsonToStdout { get; set; }

        /// <summary>8.20.0：白名单（--apps / --from-file）。空表示整库。</summary>
        public HashSet<uint> Only { get; } = new();
    }

    internal static class BatchCli
    {
        /// <summary>接上父进程控制台并切 UTF-8，实现放在 SAM.UI.CliConsole（update 命令共用）。</summary>
        private static void EnableConsoleOutput()
        {
            SAM.UI.CliConsole.Enable();
        }

        /// <summary>读 --from-file 的名单：每行取第一个数字当 appId，# 开头跳过，空行忽略。</summary>
        public static HashSet<uint> ReadAppIdFile(string path)
        {
            var ids = new HashSet<uint>();
            try
            {
                string full = Path.GetFullPath(path);
                foreach (string line in File.ReadLines(full))
                {
                    string text = (line ?? string.Empty).Trim();
                    if (text.Length == 0 || text.StartsWith("#", StringComparison.Ordinal) == true)
                    {
                        continue;
                    }

                    // 必须整段数字才算 appId：10 位订单号/哈希不该被截成前 7 位当成游戏
                    var match = System.Text.RegularExpressions.Regex.Match(text, @"(?<!\d)\d{2,7}(?!\d)");
                    if (match.Success == true && uint.TryParse(match.Value, out uint appId) == true && appId > 0)
                    {
                        ids.Add(appId);
                    }
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("读名单失败：" + path + " (" + e.Message + ")");
            }

            return ids;
        }

        public static int Run(API.Client client, BatchCliOptions options)
        {
            EnableConsoleOutput();

            var state = BatchState.Load();
            string exePath = Environment.GetEnvironmentVariable("SAM_BATCH_GAME_EXE");
            if (string.IsNullOrWhiteSpace(exePath) == true)
            {
                exePath = SAM.UI.Self.ExecutablePath;
            }

            if (File.Exists(exePath) == false)
            {
                Console.Error.WriteLine("找不到可执行文件：" + exePath);
                return 2;
            }

            if (options.Rescan == true)
            {
                SAM.UI.ScanCache.Clear();
            }

            Console.WriteLine("扫描 Steam 库…");
            var watch = Stopwatch.StartNew();
            List<GameEntry> all = GameScanner.Scan(client, options.QuickOnly, null, CancellationToken.None);
            Console.WriteLine($"扫描完成：{all.Count} 款，用时 {watch.ElapsedMilliseconds} ms");

            HashSet<uint> failedIds = state.FailedAppIds();
            var work = new List<GameEntry>(all.Count);
            foreach (GameEntry entry in all)
            {
                // 8.10.1：列表是整个库，但只有「有成就 + 没全解锁」的值得起子进程。
                // 8.20.0：显式点了名（--apps / --from-file）的就不预筛了，让它自己跑一遍给结论。
                if (options.OnlyFailed == false && options.Only.Count == 0 &&
                    (entry.HasAchievementData == false || entry.Completed == true))
                {
                    continue;
                }

                if (options.OnlyFailed == true && failedIds.Contains(entry.AppId) == false)
                {
                    continue;
                }

                // --apps / --from-file 白名单：不在名单里的一律不跑（只跑你点名的那些）
                if (options.Only.Count > 0 && options.Only.Contains(entry.AppId) == false)
                {
                    continue;
                }

                work.Add(entry);
            }

            if (work.Count == 0)
            {
                Console.WriteLine(options.OnlyFailed == true ? "没有待重试的失败项。" : "库里没有可处理的游戏。");
                return 0;
            }

            if (options.Limit > 0 && work.Count > options.Limit)
            {
                work = work.Take(options.Limit).ToList();
            }

            if (options.DryRun == true)
            {
                foreach (GameEntry entry in work)
                {
                    Console.WriteLine($"{entry.AppId}\t{entry.Name}");
                }

                Console.WriteLine($"共 {work.Count} 款（dry-run，未做任何修改）");
                return 0;
            }

            int total = work.Count;
            int workers = BatchThrottle.Resolve(total);

            // 8.21.0：这一趟的 session —— 每款游戏写快照时带上，事后能「撤销本次」。
            string session = SAM.UI.Sessions.NewId();
            Console.WriteLine("会话：" + session);

            // 8.12.0：和 GUI 一样的「计划」一行，脚本里也能看出跳过了多少。
            Console.WriteLine($"全库 {all.Count} 款 · 本次处理 {total} 款 · 跳过 {Math.Max(0, all.Count - total)} 款（无成就 / 已全解锁）");
            Console.WriteLine($"开始处理 {total} 款，并发 {workers} 路。");

            int ok = 0;
            int skipped = 0;
            int failed = 0;
            int unlockedTotal = 0;
            int done = 0;
            int next = -1;
            var rows = new BatchRow[total];
            var gate = new object();
            var started = Stopwatch.StartNew();

            var jobs = new List<Task>(workers);
            for (int slot = 0; slot < workers; slot++)
            {
                jobs.Add(Task.Run(async () =>
                {
                    while (true)
                    {
                        int index = Interlocked.Increment(ref next);
                        if (index >= total)
                        {
                            return;
                        }

                        GameEntry entry = work[index];

                        if (options.OnlyFailed == false && options.Incremental == true && state.ShouldSkip(entry.AppId) == true)
                        {
                            lock (gate)
                            {
                                skipped++;
                                done++;
                                rows[index] = new BatchRow(entry.AppId, entry.Name, "known", 0, 0, "30 天内已确认无成就数据");
                            }

                            continue;
                        }

                        BatchResult result = await GameRunner.RunAsync(entry.AppId, exePath, CancellationToken.None, session).ConfigureAwait(false);

                        string kind = result.Kind;
                        if (string.Equals(kind, "failed", StringComparison.OrdinalIgnoreCase) == true &&
                            string.Equals(result.Message, "schema", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            kind = "empty";
                        }

                        if (string.Equals(kind, "failed", StringComparison.OrdinalIgnoreCase) == true &&
                            result.Message != null &&
                            result.Message.StartsWith("exit 3", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            kind = "unsupported";
                        }

                        lock (gate)
                        {
                            switch (kind)
                            {
                                case "ok":
                                    ok++;
                                    unlockedTotal += result.Unlocked;
                                    break;
                                case "failed":
                                    failed++;
                                    failedIds.Add(entry.AppId);
                                    break;
                                default:
                                    skipped++;
                                    failedIds.Remove(entry.AppId);
                                    break;
                            }

                            state.Record(entry.AppId, kind, result.Unlocked);
                            done++;
                            rows[index] = new BatchRow(entry.AppId, entry.Name, kind, result.Unlocked, result.ProtectedSkipped, result.Message);

                            Console.WriteLine($"[{done}/{total}] {entry.Name} ({entry.AppId}) → {kind} {result.Unlocked} 项");

                            if (done % 25 == 0)
                            {
                                state.Save();
                            }
                        }
                    }
                }));
            }

            Task.WhenAll(jobs).GetAwaiter().GetResult();
            state.Save();

            var report = new BatchReport
            {
                GeneratedAt = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss"),
                Total = total,
                Ok = ok,
                Skipped = skipped,
                Failed = failed,
                Unlocked = unlockedTotal,
                ElapsedSeconds = Math.Round(started.Elapsed.TotalSeconds, 1),
                Workers = workers,
                Session = session,
                ByReason = BuildReasons(rows),
                Games = rows.Where(row => row != null).ToList(),
            };

            Console.WriteLine($"完成：{ok} 款解锁 · {skipped} 款跳过 · {failed} 款失败 · 共 {unlockedTotal} 项成就 · {report.ElapsedSeconds} s");
            if (report.ByReason.Count > 0)
            {
                Console.WriteLine("按原因汇总：" + string.Join(" ",
                    report.ByReason.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(pair => pair.Key + "=" + pair.Value)));
            }

            // 8.10.1：把「已经没有可写的了」的结论落盘，下次扫描不再把它们算进待处理。
            var finishedIds = new List<uint>();
            foreach (BatchRow row in rows)
            {
                if (row == null)
                {
                    continue;
                }

                if (row.Result == "empty" || row.Result == "protected" || row.Result == "refused" || row.Result == "not-owned")
                {
                    finishedIds.Add(row.AppId);
                }
            }

            if (finishedIds.Count > 0)
            {
                SAM.UI.ScanCache.MarkCompleted(finishedIds);
            }

            if (string.IsNullOrWhiteSpace(options.ReportPath) == false)
            {
                WriteReport(report, options.ReportPath);
                Console.WriteLine("报告：" + Path.GetFullPath(options.ReportPath));
            }

            if (options.JsonToStdout == true)
            {
                Console.WriteLine(JsonSerializer.Serialize(report, ReportJson));
            }

            // 8.20.0：脚本场景同样推送一条（没配地址 / 关了这个事件时 Webhook 自己会跳过）
            try
            {
                SAM.UI.Webhook.NotifyAsync(
                    failed > 0 ? "fail" : "done",
                    $"batch: {total} 处理 · {ok} 成功 · {skipped} 跳过 · {failed} 失败 · {unlockedTotal} 项成就 · {report.ElapsedSeconds}s")
                    .GetAwaiter().GetResult();
            }
            catch (Exception)
            {
            }

            return failed > 0 ? 1 : 0;
        }

        private static readonly JsonSerializerOptions ReportJson = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>按 result 统计一遍（ok / empty / protected / refused / unsupported / known / failed）。</summary>
        private static Dictionary<string, int> BuildReasons(BatchRow[] rows)
        {
            var reasons = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (BatchRow row in rows)
            {
                if (row == null || string.IsNullOrEmpty(row.Result) == true)
                {
                    continue;
                }

                reasons[row.Result] = reasons.TryGetValue(row.Result, out int seen) == true ? seen + 1 : 1;
            }

            return reasons;
        }

        /// <summary>按扩展名出 json / csv / txt；未知扩展名按 json 写。</summary>
        private static void WriteReport(BatchReport report, string path)
        {
            string full = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(directory) == false)
            {
                Directory.CreateDirectory(directory);
            }

            string extension = Path.GetExtension(full).ToLowerInvariant();
            if (extension == ".csv")
            {
                var builder = new StringBuilder("appId,name,result,unlocked,protectedSkipped,message\n");
                foreach (BatchRow row in report.Games)
                {
                    builder.Append(row.AppId).Append(',')
                        .Append(Quote(row.Name)).Append(',')
                        .Append(row.Result).Append(',')
                        .Append(row.Unlocked).Append(',')
                        .Append(row.ProtectedSkipped).Append(',')
                        .Append(Quote(row.Message)).Append('\n');
                }

                File.WriteAllText(full, builder.ToString(), new UTF8Encoding(true));
                return;
            }

            if (extension == ".txt")
            {
                var builder = new StringBuilder();
                builder.AppendLine($"Steam Achievement Manager · 批量报告 {report.GeneratedAt}");
                builder.AppendLine($"共 {report.Total} 款：解锁 {report.Ok} · 跳过 {report.Skipped} · 失败 {report.Failed} · 成就 {report.Unlocked} 项 · {report.ElapsedSeconds} s · 并发 {report.Workers}");
                builder.AppendLine(new string('-', 80));
                foreach (BatchRow row in report.Games)
                {
                    builder.AppendLine($"{row.Name}\t{row.AppId}\t{row.Result}\t{row.Unlocked}\t{row.ProtectedSkipped}\t{row.Message}");
                }

                File.WriteAllText(full, builder.ToString(), new UTF8Encoding(true));
                return;
            }

            File.WriteAllText(full, JsonSerializer.Serialize(report, ReportJson), new UTF8Encoding(false));

            // 8.21.0：给 .json 就顺手在旁边多写一份 .csv —— 表格软件直接能开，省得再导一次
            if (extension == ".json")
            {
                try
                {
                    string csv = Path.ChangeExtension(full, ".csv");
                    var builder = new StringBuilder("appId,name,result,unlocked,protectedSkipped,message\n");
                    foreach (BatchRow row in report.Games)
                    {
                        builder.Append(row.AppId).Append(',')
                            .Append(Quote(row.Name)).Append(',')
                            .Append(row.Result).Append(',')
                            .Append(row.Unlocked).Append(',')
                            .Append(row.ProtectedSkipped).Append(',')
                            .Append(Quote(row.Message)).Append('\n');
                    }

                    File.WriteAllText(csv, builder.ToString(), new UTF8Encoding(true));
                }
                catch (Exception)
                {
                }
            }
        }

        private static string Quote(string value)
        {
            if (string.IsNullOrEmpty(value) == true)
            {
                return "";
            }

            return value.Contains(',') == true || value.Contains('"') == true
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }
    }

    internal sealed class BatchRow
    {
        public BatchRow(uint appId, string name, string result, int unlocked, int protectedSkipped, string message)
        {
            AppId = appId;
            Name = name;
            Result = result;
            Unlocked = unlocked;
            ProtectedSkipped = protectedSkipped;
            Message = message;
        }

        public uint AppId { get; }
        public string Name { get; }
        public string Result { get; }
        public int Unlocked { get; }
        public int ProtectedSkipped { get; }
        public string Message { get; }
    }

    internal sealed class BatchReport
    {
        public string GeneratedAt { get; set; }
        public int Total { get; set; }
        public int Ok { get; set; }
        public int Skipped { get; set; }
        public int Failed { get; set; }
        public int Unlocked { get; set; }
        public double ElapsedSeconds { get; set; }
        public int Workers { get; set; }

        /// <summary>8.21.0：这一趟的会话 ID，和快照里的 Session 对上就能「撤销本次」。</summary>
        public string Session { get; set; }

        /// <summary>按原因汇总（ok=74 empty=253 …），和 GUI 报告里那一行同源。</summary>
        public Dictionary<string, int> ByReason { get; set; } = new();

        public List<BatchRow> Games { get; set; } = new();
    }
}
