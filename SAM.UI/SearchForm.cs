/* Steam Achievement Manager — 全库成就搜索（8.21.0 新增）
 *
 * 一款游戏里找成就是原版就有的；这里跨「全库所有游戏」按名字/描述搜，
 * 数据来自 AchievementSearch（读 Steam 本地缓存），不联网、不打 Steam 接口。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SAM.UI
{
    public sealed class SearchForm : Form
    {
        private readonly TextBox _box;
        private readonly CheckBox _onlyLocked;
        private readonly ThemedDataGridView _grid;
        private readonly Label _status;
        private readonly RoundedButton _open;
        private readonly List<AchievementHit> _view = new();
        private Dictionary<uint, string> _names = new();

        public SearchForm()
        {
            var form = ToolKit.Form(Lang.T("tools.search.title"), 780, 540);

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

            Controls.Add(ToolKit.Label(Lang.T("tools.search.subtitle"), 20, 14, 740, 18, true));

            _box = new TextBox
            {
                Bounds = new Rectangle(20, 42, 470, 30),
                BackColor = Theme.ListBackground,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.FontBase,
            };
            _box.KeyDown += (sender, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    RunSearch();
                }
            };
            Controls.Add(_box);

            _onlyLocked = new CheckBox
            {
                Text = Lang.T("tools.search.onlyLocked"),
                Bounds = new Rectangle(500, 44, 150, 26),
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Font = Theme.FontSmall,
                Checked = true,
            };
            _onlyLocked.CheckedChanged += (sender, e) => RunSearch();
            Controls.Add(_onlyLocked);

            var go = ToolKit.Button(Lang.T("tools.search.run"), 660, 42, 100, 30, true);
            go.Click += (sender, e) => RunSearch();
            Controls.Add(go);

            _grid = ToolKit.Grid(20, 82, 740, 384);
            ToolKit.Columns(
                _grid,
                ("game", Lang.T("tools.search.colGame"), 30),
                ("name", Lang.T("tools.search.colName"), 26),
                ("desc", Lang.T("tools.search.colDesc"), 34),
                ("state", Lang.T("tools.search.colState"), 10));
            _grid.CellDoubleClick += async (sender, e) => await OpenAsync();
            Controls.Add(_grid);

            _status = ToolKit.Label("", 20, 474, 740, 18, true);
            Controls.Add(_status);

            _open = ToolKit.Button(Lang.T("tools.search.openGame"), 20, 500, 150, 30);
            _open.Click += async (sender, e) => await OpenAsync();
            Controls.Add(_open);

            var close = ToolKit.Button(Lang.T("idle.close"), 660, 500, 100, 30, true);
            close.Click += (sender, e) => Close();
            Controls.Add(close);

            Load += async (sender, e) => await WarmAsync();
        }

        /// <summary>开窗先把索引建起来（读盘一次，之后都是内存查找）。</summary>
        private async Task WarmAsync()
        {
            _status.Text = Lang.T("tools.search.indexing");
            _box.Enabled = false;

            int total = await Task.Run(() =>
            {
                try
                {
                    return AchievementSearch.All().Count;
                }
                catch (Exception e)
                {
                    Log.Write("search", "索引失败", e);
                    return 0;
                }
            });

            _names = await Task.Run(() =>
            {
                var map = new Dictionary<uint, string>();

                // 先吃上次扫描的库快照（整库都有名字，包括没装的），再补本机清单里的名字。
                try
                {
                    foreach (KeyValuePair<uint, LibraryEntry> item in ScanCache.Load())
                    {
                        if (item.Value != null && string.IsNullOrWhiteSpace(item.Value.Name) == false)
                        {
                            map[item.Key] = item.Value.Name;
                        }
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    string steam = SteamLibrary.GetInstallPath();
                    if (string.IsNullOrEmpty(steam) == false)
                    {
                        foreach (KeyValuePair<uint, string> item in SteamLibrary.CollectLocalNames(steam))
                        {
                            if (map.ContainsKey(item.Key) == false && string.IsNullOrWhiteSpace(item.Value) == false)
                            {
                                map[item.Key] = item.Value;
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }

                return map;
            });

            _box.Enabled = true;
            _box.Focus();
            _status.Text = Lang.T("tools.search.indexed", total);
            RunSearch();
        }

        private async void RunSearch()
        {
            string text = _box.Text;
            bool onlyLocked = _onlyLocked.Checked;

            // 空关键词不刷屏：以前会把「按 AppID 排第一的那款游戏」的 400 条全倒出来，看着像只有一款游戏。
            if (string.IsNullOrWhiteSpace(text))
            {
                _view.Clear();
                _grid.Rows.Clear();
                _status.Text = Lang.T("tools.search.hint");
                return;
            }

            _status.Text = Lang.T("tools.search.searching");
            List<AchievementHit> hits = await Task.Run(() => AchievementSearch.Find(text, onlyLocked));

            _view.Clear();
            _view.AddRange(hits);
            _grid.Rows.Clear();

            foreach (AchievementHit hit in hits)
            {
                string game = _names.TryGetValue(hit.AppId, out string name) == true
                    ? name + " · " + hit.AppId.ToString(CultureInfo.InvariantCulture)
                    : hit.AppId.ToString(CultureInfo.InvariantCulture);

                _grid.Rows.Add(
                    game,
                    hit.Name ?? hit.ApiName,
                    hit.Description ?? string.Empty,
                    hit.Unlocked == true ? Lang.T("tools.search.unlocked") : Lang.T("tools.search.locked"));
            }

            _status.Text = Lang.T("tools.search.found", hits.Count);
        }

        private async Task OpenAsync()
        {
            if (_grid.CurrentRow == null)
            {
                return;
            }

            int index = _grid.CurrentRow.Index;
            if (index < 0 || index >= _view.Count)
            {
                return;
            }

            uint appId = _view[index].AppId;
            _status.Text = Lang.T("tools.search.opening", appId);
            Self.Start(Self.GameCommand, appId.ToString(CultureInfo.InvariantCulture));
            await Task.Delay(300);
        }
    }
}
