/* Steam Achievement Manager — 成就 / 统计 JSON 传输格式（8.22.0 新增）
 *
 * 一款游戏的成就与统计导出成一份 JSON，可备份、可在机器间迁移；导入时只应用
 * 「成就解锁与否」，不回放历史解锁时间（Steam 不支持逐条写解锁时间戳）。
 * 纯数据与解析，不碰 Steam、不碰界面，方便单测。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace SAM.UI
{
    /// <summary>导出文件里的一条成就。</summary>
    public sealed class TransferAchievement
    {
        public string Id { get; set; }

        public string Name { get; set; }

        public string Description { get; set; }

        public bool Unlocked { get; set; }

        /// <summary>解锁时间，ISO 8601；未解锁为 null。仅记录，导入不回放。</summary>
        public string UnlockTime { get; set; }

        public double? Rarity { get; set; }
    }

    /// <summary>导出文件里的一条统计。</summary>
    public sealed class TransferStat
    {
        public string Id { get; set; }

        public string Name { get; set; }

        /// <summary>int / float。</summary>
        public string Kind { get; set; }

        public string Value { get; set; }
    }

    /// <summary>一份导出文件。</summary>
    public sealed class TransferFile
    {
        public long AppId { get; set; }

        public string GameName { get; set; }

        public string ExportedAt { get; set; }

        public List<TransferAchievement> Achievements { get; set; } = new();

        public List<TransferStat> Stats { get; set; } = new();

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        /// <summary>解析一份导出文件；坏 JSON / 结构不符返回 false。</summary>
        public static bool TryParse(string json, out TransferFile file)
        {
            file = null;
            if (string.IsNullOrWhiteSpace(json) == true)
            {
                return false;
            }

            try
            {
                file = JsonSerializer.Deserialize<TransferFile>(json);
                return file != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>导出为 JSON 文本。</summary>
        public string ToJson() => JsonSerializer.Serialize(this, Options);

        /// <summary>成就目标状态（Id → 是否解锁）；空 Id 自动剔除。</summary>
        public Dictionary<string, bool> TargetStates()
        {
            var map = new Dictionary<string, bool>(StringComparer.Ordinal);
            if (this.Achievements == null)
            {
                return map;
            }

            foreach (TransferAchievement achievement in this.Achievements)
            {
                if (achievement != null && string.IsNullOrEmpty(achievement.Id) == false)
                {
                    map[achievement.Id] = achievement.Unlocked;
                }
            }

            return map;
        }

        /// <summary>当前时间戳（导出时刻），ISO 8601 本地时间。</summary>
        public static string NowStamp() =>
            DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
    }
}
