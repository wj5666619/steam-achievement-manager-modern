/* SAM-Modern · 性能基准（不参与发布）
 *
 * 用途：把「扫描」里最贵的那几段纯本地枚举单独计时，先量再改，避免"感觉快了"。
 * 用法：
 *   dotnet run -c Release --project tools\Bench            # 3 次取中位数，输出 JSON
 *   dotnet run -c Release --project tools\Bench -- 5        # 跑 5 次
 * 依赖本机已装 Steam 且库里有游戏；CI 只编译不运行。
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using SAM.UI;

namespace SAM.Bench
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            int rounds = 3;
            if (args.Length > 0 && int.TryParse(args[0], out int parsed) == true && parsed > 0)
            {
                rounds = Math.Min(parsed, 9);
            }

            string steamPath = SteamLibrary.GetInstallPath();
            if (string.IsNullOrEmpty(steamPath) == true || Directory.Exists(steamPath) == false)
            {
                Console.Error.WriteLine("找不到 Steam 安装目录——基准需要在装了 Steam 的机器上跑。");
                return 2;
            }

            var results = new List<Dictionary<string, object>>();

            results.Add(Measure("扫描·只看有成就的（快速模式）", rounds, () =>
            {
                HashSet<uint> ids = SteamLibrary.CollectLocalAchievementAppIds(steamPath);
                return ids == null ? 0 : ids.Count;
            }));

            results.Add(Measure("扫描·全库候选（含库目录 + localconfig）", rounds, () =>
            {
                List<uint> ids = SteamLibrary.GetCandidateAppIds(steamPath, includeRegistry: false);
                return ids == null ? 0 : ids.Count;
            }));

            results.Add(Measure("扫描·库内游戏目录（librarycache）", rounds, () =>
            {
                List<uint> ids = SteamLibrary.GetLibraryAppIds(steamPath);
                return ids == null ? 0 : ids.Count;
            }));

            results.Add(Measure("扫描·本地名字表", rounds, () =>
            {
                Dictionary<uint, string> names = SteamLibrary.CollectLocalNames(steamPath);
                return names == null ? 0 : names.Count;
            }));

            var report = new
            {
                tool = "SAM.Bench",
                version = Theme.FullVersion,
                steamPath,
                rounds,
                machine = new
                {
                    os = Environment.OSVersion.VersionString,
                    cores = Environment.ProcessorCount,
                    memoryMb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024 / 1024,
                },
                results,
            };

            string json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine(json);

            // 顺便落一份，方便和上一次的跑分对比
            try
            {
                string outDir = Path.Combine(Path.GetTempPath(), "sam-bench");
                Directory.CreateDirectory(outDir);
                string file = Path.Combine(outDir, "bench-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                File.WriteAllText(file, json, new UTF8Encoding(false));
                Console.Error.WriteLine("已写入：" + file);
            }
            catch (Exception)
            {
            }

            return 0;
        }

        /// <summary>跑 rounds 次，取中位数（毫秒），顺带记下条目数。</summary>
        private static Dictionary<string, object> Measure(string name, int rounds, Func<int> action)
        {
            var samples = new List<double>();
            int items = 0;

            // 第一次当预热丢掉：JIT、文件系统缓存都会让首轮明显偏慢
            items = action();

            for (int i = 0; i < rounds; i++)
            {
                var watch = Stopwatch.StartNew();
                items = action();
                watch.Stop();
                samples.Add(watch.Elapsed.TotalMilliseconds);
            }

            samples.Sort();
            double median = samples[samples.Count / 2];

            return new Dictionary<string, object>
            {
                ["name"] = name,
                ["items"] = items,
                ["medianMs"] = Math.Round(median, 2),
                ["minMs"] = Math.Round(samples.First(), 2),
                ["maxMs"] = Math.Round(samples.Last(), 2),
            };
        }
    }
}
