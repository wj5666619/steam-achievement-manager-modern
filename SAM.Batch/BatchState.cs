/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 批量解锁的进度账本，用来做两件事：
 *   1. 断点续跑：中途点了「停止」或程序崩了，下次打开知道哪些已经跑过；
 *   2. 增量：上次明确「没有成就数据 / 不是自己的」的游戏，30 天内不再白跑一遍。
 *
 * 存在 %LOCALAPPDATA%\SAM-Modern\batch-state.json，按键是 AppID。
 * 刻意做成「只记结果、不记流程」：删掉这个文件不会影响解锁，只是下次会重新全跑。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace SAM.Batch
{
    internal sealed class BatchRecord
    {
        /// <summary>最后一次结果：ok / protected / empty / not-owned / failed。</summary>
        public string Result { get; set; }

        public int Unlocked { get; set; }

        /// <summary>最后一次处理时间（UTC，ISO 8601）。</summary>
        public string At { get; set; }
    }

    internal sealed class BatchState
    {
        private const int SkipDays = 30;

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = false,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public string Version { get; set; } = "1";

        public Dictionary<string, BatchRecord> Games { get; set; } = new(StringComparer.Ordinal);

        public static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SAM-Modern",
            "batch-state.json");

        public static BatchState Load()
        {
            try
            {
                if (File.Exists(FilePath) == false)
                {
                    return new BatchState();
                }

                BatchState state = JsonSerializer.Deserialize<BatchState>(File.ReadAllText(FilePath), Options);
                if (state == null)
                {
                    return new BatchState();
                }

                state.Games ??= new Dictionary<string, BatchRecord>(StringComparer.Ordinal);

                // 8.10.1：旧版本用「子进程探针」判拥有，探针大面积超时，账本里留着几千条
                // not-owned 的假结论，会把真正该跑的游戏也按「已知无成就」跳掉。
                // 现在拥有关系由 GameScanner 直接问 Steam，这类旧结论一律作废。
                var stale = new List<string>();
                foreach (KeyValuePair<string, BatchRecord> pair in state.Games)
                {
                    if (pair.Value != null &&
                        string.Equals(pair.Value.Result, "not-owned", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        stale.Add(pair.Key);
                    }
                }

                foreach (string key in stale)
                {
                    state.Games.Remove(key);
                }

                return state;
            }
            catch (Exception)
            {
                // 文件坏了就当作没有：宁可多跑一遍，也不要因为解析失败卡住整个批量
                return new BatchState();
            }
        }

        public void Record(uint appId, string result, int unlocked)
        {
            Games[appId.ToString(CultureInfo.InvariantCulture)] = new BatchRecord
            {
                Result = result,
                Unlocked = unlocked,
                At = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            };
        }

        public void Save()
        {
            try
            {
                string path = FilePath;
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                // 先写临时文件再替换：中途被杀掉也不会留下半个 JSON。
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(this, Options), new System.Text.UTF8Encoding(false));
                File.Move(temp, path, true);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// 增量跳过：上次结论是「没有成就数据」或「不是自己的」，且还在 30 天内，就直接跳过。
        /// ok / protected / failed 一律重跑——游戏更新加成就、受保护解除、上次失败重试都需要它。
        /// </summary>
        public bool ShouldSkip(uint appId)
        {
            if (Games.TryGetValue(appId.ToString(CultureInfo.InvariantCulture), out BatchRecord record) == false ||
                record == null)
            {
                return false;
            }

            if (string.Equals(record.Result, "empty", StringComparison.OrdinalIgnoreCase) == false &&
                string.Equals(record.Result, "unsupported", StringComparison.OrdinalIgnoreCase) == false &&
                string.Equals(record.Result, "refused", StringComparison.OrdinalIgnoreCase) == false &&
                string.Equals(record.Result, "not-owned", StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            if (DateTime.TryParse(
                    record.At,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                    out DateTime stamp) == false)
            {
                return false;
            }

            return (DateTime.UtcNow - stamp).TotalDays < SkipDays;
        }

        /// <summary>上次跑失败的那些 AppID，给「只重试失败」用。</summary>
        public HashSet<uint> FailedAppIds()
        {
            var ids = new HashSet<uint>();
            foreach (KeyValuePair<string, BatchRecord> pair in Games)
            {
                if (pair.Value == null ||
                    string.Equals(pair.Value.Result, "failed", StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                if (uint.TryParse(pair.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == true)
                {
                    ids.Add(appId);
                }
            }

            return ids;
        }
    }
}
