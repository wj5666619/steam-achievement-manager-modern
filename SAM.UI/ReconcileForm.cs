/* Steam Achievement Manager — 库对账（本文件为新增代码）
 *
 * 8.20.0： 「扫描出来的数到底是不是我 Steam 库的真实数量」这件事，以前只能人工核对。
 * 这页把本地四路来源分开报：库封面缓存 / 本地配置玩过 / 已安装清单 / 有成就定义，
 * 再加上注册表里「这台机器见过的应用」（含商店页残留），并把差异列出来：
 *   · 有成就定义、但库封面缓存里没有 → 多半是共享 / 刚买还没打开过
 *   · 已安装、但没有成就定义 → 跑批量时会直接跳过
 *   · 只在注册表里 → 商店页残留、试玩、DLC，不属于库
 *
 * 官方库数量以 Steam 客户端显示为准；这里给的是「本机能查到什么、差在哪」。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace SAM.UI
{
    internal sealed class ReconcileForm : Form
    {
        private readonly ThemedDataGridView _grid;
        private readonly Label _status;

        public ReconcileForm()
        {
            var form = ToolKit.Form(Lang.T("tools.reconcile.title"), 780, 520);

            Text = form.Text;
            ClientSize = form.ClientSize;
            BackColor = form.BackColor;
            ForeColor = form.ForeColor;
            Font = form.Font;
            FormBorderStyle = form.FormBorderStyle;
            MaximizeBox = form.MaximizeBox;
            MinimizeBox = form.MinimizeBox;
            StartPosition = form.StartPosition;
            ShowInTaskbar = form.ShowInTaskbar;
            Icon = form.Icon;
            Theme.EnableDarkFrame(this);

            Controls.Add(ToolKit.Label(Lang.T("tools.reconcile.subtitle"), 20, 14, 740, 18, true));

            _grid = ToolKit.Grid(20, 40, 740, 380);
            ToolKit.Columns(
                _grid,
                ("source", Lang.T("tools.reconcile.colSource"), 46),
                ("count", Lang.T("tools.reconcile.colCount"), 14),
                ("note", Lang.T("tools.reconcile.colNote"), 40));
            Controls.Add(_grid);

            _status = ToolKit.Label("", 20, 428, 740, 34, true);
            Controls.Add(_status);

            var refresh = ToolKit.Button(Lang.T("tools.reconcile.refresh"), 20, 468, 130, 36, true);
            refresh.Click += (sender, e) => Reload();
            Controls.Add(refresh);

            var copy = ToolKit.Button(Lang.T("tools.reconcile.copy"), 160, 468, 150, 36);
            copy.Click += (sender, e) => CopyReport();
            Controls.Add(copy);

            var close = ToolKit.Button(Lang.T("idle.close"), 660, 468, 100, 36);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += (sender, e) => Reload();
            _lastReport = string.Empty;
        }

        private string _lastReport;

        private void Reload()
        {
            _grid.Rows.Clear();
            string steam = SteamLibrary.GetInstallPath();
            if (string.IsNullOrEmpty(steam) == true)
            {
                _status.Text = Lang.T("tools.reconcile.noSteam");
                return;
            }

            SteamLibrary.Breakdown breakdown = SteamLibrary.GetBreakdown(steam, true);
            HashSet<uint> candidates = breakdown.Candidates;
            var cached = ScanCache.Load();

            var rows = new List<(string Source, int Count, string Note)>
            {
                (Lang.T("tools.reconcile.srcCache"), breakdown.LibraryCache.Count, Lang.T("tools.reconcile.noteCache")),
                (Lang.T("tools.reconcile.srcLocalConfig"), breakdown.LocalConfig.Count, Lang.T("tools.reconcile.noteLocalConfig")),
                (Lang.T("tools.reconcile.srcManifest"), breakdown.Manifest.Count, Lang.T("tools.reconcile.noteManifest")),
                (Lang.T("tools.reconcile.srcStats"), breakdown.StatsSchema.Count, Lang.T("tools.reconcile.noteStats")),
                (Lang.T("tools.reconcile.srcRegistry"), breakdown.Registry.Count, Lang.T("tools.reconcile.noteRegistry")),
                (Lang.T("tools.reconcile.srcCandidates"), candidates.Count, Lang.T("tools.reconcile.noteCandidates")),
                (Lang.T("tools.reconcile.srcScan"), cached.Count, Lang.T("tools.reconcile.noteScan")),
            };

            foreach (var row in rows)
            {
                _grid.Rows.Add(row.Source, row.Count.ToString(CultureInfo.InvariantCulture), row.Note);
            }

            // 差异：有成就定义但库封面缓存里没有、已安装但没成就定义、只在注册表里的
            var statsOnly = breakdown.StatsSchema.Where(id => breakdown.LibraryCache.Contains(id) == false).ToList();
            var installedNoStats = breakdown.Manifest.Where(id => breakdown.StatsSchema.Contains(id) == false).ToList();
            var registryOnly = breakdown.Registry.Where(id => candidates.Contains(id) == false).ToList();
            var scanMissing = candidates.Where(id => cached.Count > 0 && cached.ContainsKey(id) == false).ToList();

            var builder = new System.Text.StringBuilder();
            builder.AppendLine(Lang.T("tools.reconcile.title") + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            builder.AppendLine(Lang.T("tools.reconcile.steamPath", steam));
            foreach (var row in rows)
            {
                builder.AppendLine(row.Source + "\t" + row.Count.ToString(CultureInfo.InvariantCulture));
            }

            builder.AppendLine(Lang.T("tools.reconcile.diffStatsOnly", statsOnly.Count, Sample(statsOnly, cached)));
            builder.AppendLine(Lang.T("tools.reconcile.diffInstalledNoStats", installedNoStats.Count, Sample(installedNoStats, cached)));
            builder.AppendLine(Lang.T("tools.reconcile.diffRegistryOnly", registryOnly.Count));
            builder.AppendLine(Lang.T("tools.reconcile.diffScanMissing", scanMissing.Count, Sample(scanMissing, cached)));

            _lastReport = builder.ToString();
            _status.Text = Lang.T("tools.reconcile.summary", candidates.Count, cached.Count);
        }

        /// <summary>差集里挑前 5 个带名字的样本，方便一眼认出是什么。</summary>
        private static string Sample(IEnumerable<uint> ids, Dictionary<uint, LibraryEntry> cache)
        {
            var parts = new List<string>();
            foreach (uint id in ids.Take(5))
            {
                if (cache != null && cache.TryGetValue(id, out LibraryEntry entry) == true && string.IsNullOrEmpty(entry.Name) == false)
                {
                    parts.Add(entry.Name + "(" + id.ToString(CultureInfo.InvariantCulture) + ")");
                }
                else
                {
                    parts.Add(id.ToString(CultureInfo.InvariantCulture));
                }
            }

            return parts.Count == 0 ? "-" : string.Join(", ", parts);
        }

        private void CopyReport()
        {
            try
            {
                Clipboard.SetText(string.IsNullOrEmpty(_lastReport) == true ? _status.Text : _lastReport);
                _status.Text = Lang.T("tools.reconcile.copied");
            }
            catch (Exception)
            {
            }
        }
    }
}
