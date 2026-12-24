/* Steam Achievement Manager — 挂时长成绩单（本文件为新增代码）
 *
 * 8.20.0：以前只显示游戏自带的累计时长，看不出「这个工具这两天帮我挂了多久」。
 * 这里按天记账（本地文件，不上传）：%LOCALAPPDATA%\SAM-Modern\idle-stats.json
 *   Days   日期(yyyy-MM-dd) → 当天挂的分钟数
 *   Apps   AppID → 累计分钟数
 *
 * 记账点只有一个：子进程正常退出时（RunChildInline），界面和命令行走的是同一条路。
 * 目标达成判断也只读这份文件，跟谁拉起的子进程无关。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SAM.Idle
{
    internal sealed class IdleStats
    {
        private const int KeepDays = 180;

        public Dictionary<string, int> Days { get; set; } = new(StringComparer.Ordinal);

        public Dictionary<string, int> Apps { get; set; } = new(StringComparer.Ordinal);

        private static string FilePath
        {
            get
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(root, "SAM-Modern", "idle-stats.json");
            }
        }

        public static IdleStats Load()
        {
            try
            {
                string file = FilePath;
                if (File.Exists(file) == false)
                {
                    return new IdleStats();
                }

                var stats = JsonSerializer.Deserialize<IdleStats>(File.ReadAllText(file));
                if (stats == null)
                {
                    return new IdleStats();
                }

                stats.Days ??= new Dictionary<string, int>(StringComparer.Ordinal);
                stats.Apps ??= new Dictionary<string, int>(StringComparer.Ordinal);
                return stats;
            }
            catch (Exception)
            {
                return new IdleStats();
            }
        }

        public void Save()
        {
            try
            {
                string file = FilePath;
                string directory = Path.GetDirectoryName(file);
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                // 只留最近 180 天，免得一年后这个文件变成几百 KB
                if (this.Days.Count > KeepDays)
                {
                    foreach (string key in this.Days.Keys.OrderBy(key => key, StringComparer.Ordinal).Take(this.Days.Count - KeepDays).ToList())
                    {
                        this.Days.Remove(key);
                    }
                }

                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                };
                File.WriteAllText(file, JsonSerializer.Serialize(this, options));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>记一笔：某款游戏挂了 minutes 分钟。</summary>
        public void Add(uint appId, int minutes)
        {
            if (minutes <= 0)
            {
                return;
            }

            string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            this.Days[today] = (this.Days.TryGetValue(today, out int day) == true ? day : 0) + minutes;

            string key = appId.ToString(CultureInfo.InvariantCulture);
            this.Apps[key] = (this.Apps.TryGetValue(key, out int app) == true ? app : 0) + minutes;
            this.Save();
        }

        public int TodayMinutes => this.Days.TryGetValue(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), out int value) == true ? value : 0;

        public int TotalMinutes
        {
            get
            {
                long total = 0;
                foreach (int value in this.Days.Values)
                {
                    total += value;
                }

                return (int)Math.Min(int.MaxValue, total);
            }
        }

        public int MinutesFor(uint appId)
        {
            return this.Apps.TryGetValue(appId.ToString(CultureInfo.InvariantCulture), out int value) == true ? value : 0;
        }

        public int DaysCount => this.Days.Count;

        /// <summary>导出 CSV：日期,当天分钟数；另附一段每款游戏的累计。</summary>
        public string Export(string path)
        {
            var builder = new System.Text.StringBuilder();
            builder.AppendLine("date,minutes");
            foreach (var pair in this.Days.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                builder.AppendLine(pair.Key + "," + pair.Value.ToString(CultureInfo.InvariantCulture));
            }

            builder.AppendLine();
            builder.AppendLine("appId,minutes");
            foreach (var pair in this.Apps.OrderByDescending(pair => pair.Value))
            {
                builder.AppendLine(pair.Key + "," + pair.Value.ToString(CultureInfo.InvariantCulture));
            }

            File.WriteAllText(path, builder.ToString(), new System.Text.UTF8Encoding(true));
            return path;
        }
    }
}
