/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace SAM.UI
{
    /// <summary>一款游戏的本地游玩痕迹（都来自 Steam 自己的 localconfig.vdf，只读不写）。</summary>
    public sealed class PlayRecord
    {
        /// <summary>累计游玩分钟数（Steam 里那个「小时」= 这个值 / 60）。</summary>
        public int Minutes { get; set; }

        /// <summary>最近一次启动的 Unix 秒；0 表示没记录。</summary>
        public long LastPlayed { get; set; }

        public double Hours => this.Minutes / 60.0;
    }

    /// <summary>
    /// 8.18.0：从 `userdata\&lt;账号&gt;\config\localconfig.vdf` 读每款游戏的 `Playtime` / `LastPlayed`。
    ///
    /// 只做只读解析：这段结构是 `"apps" { "440" { "LastPlayed" "..." "Playtime" "155" ... } }`，
    /// 缩进和顺序都可能变，所以按「apps 段内的花括号层级 + 行首 AppID 键」来定位，不假设固定行号。
    /// 读不出来就返回空表，选择器的排序/筛选自然回落成按名字。
    /// </summary>
    public static class SteamPlayInfo
    {
        private static readonly Regex AppKeyRegex = new("^\"(\\d+)\"\\s*\\{?$", RegexOptions.Compiled);

        private static readonly Regex FieldRegex = new("\"(Playtime|LastPlayed)\"\\s+\"(\\d+)\"", RegexOptions.Compiled);

        /// <summary>找到最近写过的那个账号的 localconfig.vdf 并解析；失败返回空表。</summary>
        public static Dictionary<uint, PlayRecord> Load(string steamPath)
        {
            var map = new Dictionary<uint, PlayRecord>();

            if (string.IsNullOrEmpty(steamPath) == true)
            {
                return map;
            }

            try
            {
                string userdata = Path.Combine(steamPath, "userdata");
                if (Directory.Exists(userdata) == false)
                {
                    return map;
                }

                string best = null;
                long bestStamp = 0;
                foreach (string directory in Directory.EnumerateDirectories(userdata))
                {
                    string file = Path.Combine(directory, "config", "localconfig.vdf");
                    if (File.Exists(file) == false)
                    {
                        continue;
                    }

                    long stamp = File.GetLastWriteTimeUtc(file).Ticks;
                    if (stamp > bestStamp)
                    {
                        bestStamp = stamp;
                        best = file;
                    }
                }

                if (string.IsNullOrEmpty(best) == true)
                {
                    return map;
                }

                return Parse(best);
            }
            catch (Exception)
            {
                return map;
            }
        }

        /// <summary>解析一份 localconfig.vdf 的 apps 段。</summary>
        public static Dictionary<uint, PlayRecord> Parse(string file)
        {
            var map = new Dictionary<uint, PlayRecord>();

            string text = File.ReadAllText(file);
            int apps = text.IndexOf("\"apps\"", StringComparison.Ordinal);
            if (apps < 0)
            {
                return map;
            }

            int start = text.IndexOf('{', apps);
            if (start < 0)
            {
                return map;
            }

            uint current = 0;
            PlayRecord record = null;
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

                    // 退出这一款的块：收尾
                    if (depth == 1)
                    {
                        Flush(map, current, record);
                        current = 0;
                        record = null;
                    }

                    if (depth == 0)
                    {
                        break;
                    }

                    continue;
                }

                if (c != '\n')
                {
                    continue;
                }

                if (depth == 1)
                {
                    Match key = AppKeyRegex.Match(text.Substring(lineStart, i - lineStart).Trim());
                    if (key.Success == true &&
                        uint.TryParse(key.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint appId) == true)
                    {
                        Flush(map, current, record);
                        current = appId;
                        record = new PlayRecord();
                    }
                }
                else if (depth == 2 && current != 0)
                {
                    // 只认这一款块内的直接字段：再深一层是 BadgeData 之类的嵌套块，
                    // 里面的 "Playtime" 不是总时长，混进来会把小时数算错。
                    Match field = FieldRegex.Match(text.Substring(lineStart, i - lineStart));
                    if (field.Success == true &&
                        long.TryParse(field.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) == true)
                    {
                        record ??= new PlayRecord();
                        if (string.Equals(field.Groups[1].Value, "Playtime", StringComparison.Ordinal) == true)
                        {
                            record.Minutes = (int)Math.Min(int.MaxValue, value);
                        }
                        else
                        {
                            record.LastPlayed = value;
                        }
                    }
                }

                lineStart = i + 1;
            }

            Flush(map, current, record);
            return map;
        }

        private static void Flush(Dictionary<uint, PlayRecord> map, uint appId, PlayRecord record)
        {
            if (appId == 0 || record == null)
            {
                return;
            }

            if (record.Minutes <= 0 && record.LastPlayed <= 0)
            {
                return;
            }

            map[appId] = record;
        }
    }
}
