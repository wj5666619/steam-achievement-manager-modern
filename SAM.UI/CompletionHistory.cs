/* Steam Achievement Manager — 完成度历史（8.21.0 新增）
 *
 * 每次扫描完记一行「到今天为止整库解锁了多少 / 一共多少」。同一天多次扫描只留最后一次，
 * 于是这张表就是「每天一个点」，画出来能看到这几周涨了多少。
 * 只存数字，不存游戏名。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SAM.UI
{
    public sealed class HistoryPoint
    {
        /// <summary>日期（yyyy-MM-dd，本地时间）。</summary>
        public string Day { get; set; }

        public int Unlocked { get; set; }

        public int Total { get; set; }

        /// <summary>0–100，Total 为 0 时是 0。</summary>
        public double Percent => Total <= 0 ? 0 : Math.Round(Unlocked * 100.0 / Total, 2);
    }

    public static class CompletionHistory
    {
        private const int MaxPoints = 730;

        public static string PathFile => AppPaths.Data("history.json");

        public static List<HistoryPoint> Load()
        {
            try
            {
                if (File.Exists(PathFile) == false)
                {
                    return new List<HistoryPoint>();
                }

                List<HistoryPoint> list = JsonSerializer.Deserialize<List<HistoryPoint>>(File.ReadAllText(PathFile));
                return (list ?? new List<HistoryPoint>()).OrderBy(point => point.Day, StringComparer.Ordinal).ToList();
            }
            catch (Exception)
            {
                return new List<HistoryPoint>();
            }
        }

        /// <summary>记一个点（同一天覆盖）；数字没变就不重复写盘。</summary>
        public static void Record(int unlocked, int total)
        {
            if (total <= 0)
            {
                return;
            }

            try
            {
                List<HistoryPoint> list = Load();
                string today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                HistoryPoint existing = list.FirstOrDefault(point => point.Day == today);
                if (existing != null && existing.Unlocked == unlocked && existing.Total == total)
                {
                    return;
                }

                if (existing != null)
                {
                    list.Remove(existing);
                }

                list.Add(new HistoryPoint { Day = today, Unlocked = unlocked, Total = total });
                if (list.Count > MaxPoints)
                {
                    list = list.Skip(list.Count - MaxPoints).ToList();
                }

                Directory.CreateDirectory(Path.GetDirectoryName(PathFile) ?? AppPaths.DataDirectory);
                File.WriteAllText(PathFile, JsonSerializer.Serialize(list.OrderBy(point => point.Day, StringComparer.Ordinal).ToList()));
            }
            catch (Exception e)
            {
                Log.Write("history", "记录失败", e);
            }
        }
    }
}
