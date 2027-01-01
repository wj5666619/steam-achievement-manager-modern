using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SAM.Batch
{
    /// <summary>单个游戏的处理结果。</summary>
    internal sealed class BatchResult
    {
        public string Kind { get; init; }    // ok / protected / empty / probe / not-owned / failed
        public int Unlocked { get; init; }
        public int ProtectedSkipped { get; init; }

        /// <summary>本来是解锁状态的条数（没什么可写的常见原因）。</summary>
        public int AlreadyUnlocked { get; init; }

        /// <summary>连状态都读不到的条数（服务端托管 / 该 App 未下发）。</summary>
        public int NoData { get; init; }
        public string Message { get; init; }

        /// <summary>探针回传：成就总数与还剩几条没解锁（其它结果里这两个字段没意义）。</summary>
        public int Total { get; init; }

        public int Locked { get; init; }

        /// <summary>解锁前那份快照的路径（用于「撤销本次解锁」）。</summary>
        public string Backup { get; init; }

        public static BatchResult Failed(string message) => new() { Kind = "failed", Message = message };
    }

    /// <summary>
    /// 真正干活的地方：为每款游戏拉起一个 SAM.Game.exe 子进程（Steam 的 AppID 是进程级的，
    /// 一个进程只能处理一款游戏），等它写完报告再继续下一款。
    /// </summary>
    internal static class GameRunner
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(3);

        /// <summary>
        /// 按快照还原一款游戏：`SAM.exe restore &lt;appId&gt; --from &lt;backup&gt; --report &lt;json&gt;`。
        /// </summary>
        public static async Task<BatchResult> RestoreAsync(uint appId, string gameExePath, string backupPath, CancellationToken token)
        {
            return await RunChildAsync(
                gameExePath,
                $"restore {appId} --from \"{backupPath}\"",
                token).ConfigureAwait(false);
        }

        /// <summary>
        /// 8 条流水线同时跑时，子进程和 Steam 客户端、以及用户正在玩的游戏抢 CPU，
        /// 压到 BelowNormal：桌面不卡，总量几乎不变。
        /// </summary>
        private static void LowerPriority(Process process)
        {
            try
            {
                process.PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (Exception)
            {
                // 权限不够就算了，优先级只是锦上添花
            }
        }

        public static async Task<BatchResult> RunAsync(uint appId, string gameExePath, CancellationToken token, string session = null)
        {
            // 8.21.0：把这一轮的 session 带进子进程，快照按它分组，「撤销本次」才有据可依
            string extra = string.IsNullOrEmpty(session) == true ? string.Empty : $" --session \"{session}\"";
            return await RunChildAsync(gameExePath, $"game {appId} --auto-unlock{extra}", token, appId).ConfigureAwait(false);
        }

        /// <summary>
        /// 只读探针：问这款「一共几条成就、还剩几条没解锁」，不写 Steam。
        /// 列表要靠它跳过「没成就」和「已经全解锁」的游戏。
        /// </summary>
        public static async Task<BatchResult> ProbeAsync(uint appId, string gameExePath, CancellationToken token)
        {
            return await RunChildAsync(gameExePath, $"game {appId} --probe", token, appId, TimeSpan.FromSeconds(25)).ConfigureAwait(false);
        }

        private static async Task<BatchResult> RunChildAsync(string gameExePath, string arguments, CancellationToken token, uint? appId = null, TimeSpan? timeout = null)
        {
            string reportPath = Path.Combine(
                Path.GetTempPath(),
                string.Format("sam-batch-{0}-{1}.json", appId, Guid.NewGuid().ToString("N")));

            try
            {
                var startInfo = new ProcessStartInfo(gameExePath, arguments + $" --report \"{reportPath}\"")
                {
                    WorkingDirectory = Path.GetDirectoryName(gameExePath),
                    UseShellExecute = false,
                };

                // 单文件 exe 每次启动都要把 46 MB 运行时解到临时目录，一款游戏几百毫秒。
                // 指定固定解包目录后，整库游戏只解一次，后面全是命中缓存。
                try
                {
                    string bundle = SAM.UI.AppPaths.Data("bundle");
                    Directory.CreateDirectory(bundle);
                    startInfo.Environment["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = bundle;

                    // 解锁节奏（条间延迟 + 抖动），子进程 AutoRunner 逐条解锁前读取
                    startInfo.Environment["SAM_UNLOCK_DELAY_MS"] = SAM.UI.AppSettings.UnlockDelayMs.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    startInfo.Environment["SAM_UNLOCK_JITTER_MS"] = SAM.UI.AppSettings.UnlockJitterMs.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                catch (Exception)
                {
                    // 设不上就按默认走，只是慢一点
                }

                using Process process = Process.Start(startInfo);
                if (process == null)
                {
                    return BatchResult.Failed("start");
                }

                LowerPriority(process);

                Task exitTask = process.WaitForExitAsync(token);
                Task finished = await Task.WhenAny(exitTask, Task.Delay(timeout ?? Timeout, token)).ConfigureAwait(false);

                if (finished != exitTask)
                {
                    try
                    {
                        process.Kill(true);
                    }
                    catch (Exception)
                    {
                        // 进程可能已经自己退了，忽略
                    }

                    return BatchResult.Failed(token.IsCancellationRequested == true ? "cancelled" : "timeout");
                }

                await exitTask.ConfigureAwait(false);

                if (File.Exists(reportPath) == false)
                {
                    return BatchResult.Failed("exit " + process.ExitCode);
                }

                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(reportPath));
                JsonElement root = document.RootElement;

                string kind = root.TryGetProperty("result", out JsonElement resultElement) == true
                    ? resultElement.GetString()
                    : "failed";

                int unlocked = root.TryGetProperty("unlocked", out JsonElement unlockedElement) == true
                    ? unlockedElement.GetInt32()
                    : 0;

                int protectedSkipped = root.TryGetProperty("protectedSkipped", out JsonElement protectedElement) == true
                    ? protectedElement.GetInt32()
                    : 0;

                string message = null;
                if (root.TryGetProperty("message", out JsonElement messageElement) == true &&
                    messageElement.ValueKind == JsonValueKind.String)
                {
                    message = messageElement.GetString();
                }

                string backup = null;
                if (root.TryGetProperty("backup", out JsonElement backupElement) == true &&
                    backupElement.ValueKind == JsonValueKind.String)
                {
                    backup = backupElement.GetString();
                }

                int total = root.TryGetProperty("total", out JsonElement totalElement) == true
                    ? totalElement.GetInt32()
                    : 0;

                int alreadyUnlocked = root.TryGetProperty("alreadyUnlocked", out JsonElement alreadyElement) == true
                    ? alreadyElement.GetInt32()
                    : 0;

                int noData = root.TryGetProperty("noData", out JsonElement noDataElement) == true
                    ? noDataElement.GetInt32()
                    : 0;

                return new BatchResult
                {
                    Kind = kind,
                    Unlocked = unlocked,
                    ProtectedSkipped = protectedSkipped,
                    AlreadyUnlocked = alreadyUnlocked,
                    NoData = noData,
                    Message = message,
                    Backup = backup,
                    Total = total,
                    Locked = kind == "probe" ? unlocked : 0,
                };
            }
            catch (OperationCanceledException)
            {
                return BatchResult.Failed("cancelled");
            }
            catch (Exception error)
            {
                return BatchResult.Failed(error.GetType().Name);
            }
            finally
            {
                try
                {
                    if (File.Exists(reportPath) == true)
                    {
                        File.Delete(reportPath);
                    }
                }
                catch (Exception)
                {
                    // 临时文件删不掉无所谓，系统会清
                }
            }
        }
    }
}
