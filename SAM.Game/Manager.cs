/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SAM.UI;
using static SAM.Game.InvariantShorthand;
using APITypes = SAM.API.Types;

namespace SAM.Game
{
    internal partial class Manager : Form
    {
        private readonly long _GameId;
        private readonly API.Client _SteamClient;

        // 图标：同一张图只下载一次，内存里按文件名记下标，磁盘缓存见 SAM.UI.ImageCache
        private readonly Dictionary<string, int> _IconIndexByName = new(StringComparer.Ordinal);
        private CancellationTokenSource _IconCancellation;
        private int _IconTotal;
        private int _IconDone;

        private readonly List<Stats.StatDefinition> _StatDefinitions = new();

        // 成就稀有度（全站解锁率）：磁盘缓存在 SAM.UI.GlobalRarity，这里只管这一屏的呈现与排序
        private static readonly Dictionary<string, double> EmptyRarity = new(StringComparer.Ordinal);
        // 成就列表排序：_SortColumn -1=默认(名称升序)，0=名称，2=解锁时间，3=稀有度；_SortDirection ±1
        private int _SortColumn = -1;
        private int _SortDirection = 1;
        private long _RarityGameId;

        private readonly List<Stats.AchievementDefinition> _AchievementDefinitions = new();

        private readonly BindingList<Stats.StatInfo> _Statistics = new();

        private readonly API.Callbacks.UserStatsReceived _UserStatsReceivedCallback;

        //private API.Callback<APITypes.UserStatsStored> UserStatsStoredCallback;

        // 无人值守模式（SAM.Batch 用）：读到数据后自动解锁、提交、写报告、退出
        private readonly bool _AutoUnlock;
        private readonly string _ReportPath;

        // 还原模式（SAM.exe restore）：按快照把成就状态改回去，然后退出
        private readonly string _RestorePath;
        private string _GameName;
        private string _GameSuffix;
        private ToolStripDropDownButton _LanguageButton;

        // 成就列表右键菜单（复制标识 / 名称 / 描述 / AppID、打开商店页、复制整表）
        private ContextMenuStrip _achievementMenu;
        private ToolStripMenuItem _menuCopyId;
        private ToolStripMenuItem _menuCopyName;
        private ToolStripMenuItem _menuCopyDesc;
        private ToolStripMenuItem _menuCopyAppId;
        private ToolStripMenuItem _menuOpenStore;
        private ToolStripMenuItem _menuCopyList;

        public Manager(long gameId, API.Client client, bool autoUnlock = false, string reportPath = null, string restorePath = null)
        {
            this.InitializeComponent();

            this._AutoUnlock = autoUnlock;
            this._ReportPath = reportPath;
            this._RestorePath = restorePath;

            this._MainTabControl.SelectedTab = this._AchievementsTabPage;
            //this.statisticsList.Enabled = this.checkBox1.Checked;

            this._AchievementImageList.Images.Add("Blank", new Bitmap(64, 64));

            this._StatisticsDataGridView.AutoGenerateColumns = false;

            this._StatisticsDataGridView.Columns.Add("name", Lang.T("manager.col.statName"));
            this._StatisticsDataGridView.Columns[0].ReadOnly = true;
            this._StatisticsDataGridView.Columns[0].Width = 200;
            this._StatisticsDataGridView.Columns[0].DataPropertyName = "DisplayName";

            this._StatisticsDataGridView.Columns.Add("value", Lang.T("manager.col.statValue"));
            this._StatisticsDataGridView.Columns[1].ReadOnly = this._EnableStatsEditingCheckBox.Checked == false;
            this._StatisticsDataGridView.Columns[1].Width = 90;
            this._StatisticsDataGridView.Columns[1].DataPropertyName = "Value";

            this._StatisticsDataGridView.Columns.Add("extra", Lang.T("manager.col.statExtra"));
            this._StatisticsDataGridView.Columns[2].ReadOnly = true;
            this._StatisticsDataGridView.Columns[2].Width = 200;
            this._StatisticsDataGridView.Columns[2].DataPropertyName = "Extra";

            this._StatisticsDataGridView.DataSource = new BindingSource()
            {
                DataSource = this._Statistics,
            };

            this._GameId = gameId;
            this._SteamClient = client;

            this._OverviewMeter.Paint += this.OnOverviewMeterPaint;
            this._OverviewBar.SizeChanged += this.OnOverviewBarResize;
            this.OnOverviewBarResize(this._OverviewBar, EventArgs.Empty);

            this._GameName = this._SteamClient.SteamApps001.GetAppData((uint)this._GameId, "name");
            this._GameSuffix = " | " + (this._GameName ?? this._GameId.ToString(CultureInfo.InvariantCulture));

            // 语言切换：工具条右侧的地球按钮，五个工作语言随手切
            this._LanguageButton = LanguageMenu.CreateToolStripButton();
            this._LanguageButton.Alignment = ToolStripItemAlignment.Right;
            this._MainToolStrip.Items.Add(this._LanguageButton);

            Lang.Changed += this.OnLanguageChanged;
            this.BuildAchievementMenu();
            this.ApplyLanguage();

            if (autoUnlock == true)
            {
                // 批量模式不显示窗口，只跑流程
                this.Opacity = 0;
                this.ShowInTaskbar = false;
            }
            else
            {
                // 记住上次窗口位置与尺寸；无人值守批量模式不参与。
                this.Load += (sender, e) => SAM.UI.WindowBounds.TryRestore(this, SAM.UI.AppSettings.ManagerBounds);
                this.FormClosing += (sender, e) =>
                {
                    SAM.UI.AppSettings.ManagerBounds = SAM.UI.WindowBounds.Serialize(this);
                    SAM.UI.AppSettings.Save();
                };
            }

            this._UserStatsReceivedCallback = client.CreateAndRegisterCallback<API.Callbacks.UserStatsReceived>();
            this._UserStatsReceivedCallback.OnRun += this.OnUserStatsReceived;

            //this.UserStatsStoredCallback = new API.Callback(1102, new API.Callback.CallbackFunction(this.OnUserStatsStored));

            this.RefreshStats();

            if (autoUnlock == true)
            {
                // RequestUserStats 落到「不属于自己 / 已下架」的 App 上，Steam 要十几秒才回失败。
                // 批量跑几千款时这是纯粹的空等，给个 6 秒止损点，超时按 not-owned 交报告。
                this._StatsWatchdog = new System.Windows.Forms.Timer { Interval = 6000 };
                this._StatsWatchdog.Tick += (sender, e) =>
                {
                    this._StatsWatchdog.Stop();
                    if (this._StatsArrived == false)
                    {
                        this.CompleteAutoRun("not-owned", 0, 0, null);
                    }
                };

                this._StatsWatchdog.Start();
            }
        }

        private bool _StatsArrived;
        private System.Windows.Forms.Timer _StatsWatchdog;

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            this.ApplyLanguage();
        }

        /// <summary>把所有可见文案按当前语言重写一遍（切换语言时也会再调一次）。</summary>
        private void ApplyLanguage()
        {
            this.Text = Lang.T("app.managerTitle", Theme.TitleVersion) + this._GameSuffix;

            this._ReloadButton.Text = Lang.T("manager.refresh");
            this._ReloadButton.ToolTipText = Lang.T("manager.tipRefresh");
            this._ResetButton.Text = Lang.T("manager.reset");
            this._ResetButton.ToolTipText = Lang.T("manager.tipReset");
            this._StoreButton.Text = Lang.T("manager.commit");
            this._StoreButton.ToolTipText = Lang.T("manager.tipCommit");

            this._LockAllButton.Text = Lang.T("manager.lock");
            this._LockAllButton.ToolTipText = Lang.T("manager.tipLock");
            this._InvertAllButton.Text = Lang.T("manager.invert");
            this._InvertAllButton.ToolTipText = Lang.T("manager.tipInvert");
            this._UnlockAllButton.Text = Lang.T("manager.unlock");
            this._UnlockAllButton.ToolTipText = Lang.T("manager.tipUnlock");
            this._UnlockAllAndStoreButton.Text = Lang.T("manager.unlockSave");
            this._UnlockAllAndStoreButton.ToolTipText = Lang.T("manager.tipUnlockSave");

            this._ExportJsonButton.Text = Lang.T("manager.exportJson");
            this._ExportJsonButton.ToolTipText = Lang.T("manager.tipExportJson");
            this._ImportJsonButton.Text = Lang.T("manager.importJson");
            this._ImportJsonButton.ToolTipText = Lang.T("manager.tipImportJson");

            this._DisplayLabel.Text = Lang.T("manager.show");
            this._DisplayLockedOnlyButton.Text = Lang.T("manager.locked");
            this._DisplayUnlockedOnlyButton.Text = Lang.T("manager.unlocked");
            this._DisplayHiddenOnlyButton.Text = Lang.T("manager.hidden");
            this._DisplayEditedOnlyButton.Text = Lang.T("manager.edited");
            this._MatchingStringLabel.Text = Lang.T("manager.filter");
            this._MatchingStringTextBox.ToolTipText = Lang.T("manager.tipFilter");

            this._AchievementsTabPage.Text = Lang.T("manager.tab.achievements");
            this._StatisticsTabPage.Text = Lang.T("manager.tab.statistics");
            this._AchievementNameColumnHeader.Text = Lang.T("manager.col.name");
            this._AchievementDescriptionColumnHeader.Text = Lang.T("manager.col.description");
            this._AchievementUnlockTimeColumnHeader.Text = Lang.T("manager.col.unlockTime");
            this._AchievementRarityColumnHeader.Text = Lang.T("manager.col.rarity");

            this._EnableStatsEditingCheckBox.Text = Lang.T("manager.statsAgreement");

            if (this._StatisticsDataGridView.Columns.Count >= 3)
            {
                this._StatisticsDataGridView.Columns[0].HeaderText = Lang.T("manager.col.statName");
                this._StatisticsDataGridView.Columns[1].HeaderText = Lang.T("manager.col.statValue");
                this._StatisticsDataGridView.Columns[2].HeaderText = Lang.T("manager.col.statExtra");
            }

            this._menuCopyId.Text = Lang.T("manager.menu.copyId");
            this._menuCopyName.Text = Lang.T("manager.menu.copyName");
            this._menuCopyDesc.Text = Lang.T("manager.menu.copyDesc");
            this._menuCopyAppId.Text = Lang.T("manager.menu.copyAppId");
            this._menuOpenStore.Text = Lang.T("manager.menu.openStore");
            this._menuCopyList.Text = Lang.T("manager.menu.copyList");

            LanguageMenu.Refresh(this._LanguageButton);
        }

        /// <summary>
        /// 稀有度：一条后台线程去拿（缓存 7 天，网络失败就用上次的），拿到后一次性刷到第 4 列。
        /// 它只是展示信息，任何失败都不该影响解锁 / 提交。
        /// </summary>
        private void StartRarityLoading(uint appId)
        {
            this._RarityGameId = appId;

            var thread = new System.Threading.Thread(() =>
            {
                Dictionary<string, double> map;
                try
                {
                    map = SAM.UI.GlobalRarity.GetAsync(appId).GetAwaiter().GetResult();
                }
                catch (Exception)
                {
                    return;
                }

                if (map == null || map.Count == 0 || this.IsDisposed == true || this.Disposing == true)
                {
                    return;
                }

                try
                {
                    this.BeginInvoke((Action)(() => this.ApplyRarity(appId, map)));
                }
                catch (Exception)
                {
                }
            })
            {
                IsBackground = true,
                Name = "SAM rarity",
            };

            thread.Start();
        }

        private void ApplyRarity(uint appId, Dictionary<string, double> map)
        {
            // 期间可能已经切到别的游戏（刷新很快），对不上就丢掉这一批
            if (appId != this._RarityGameId || this.IsDisposed == true)
            {
                return;
            }

            this._AchievementListView.BeginUpdate();
            try
            {
                foreach (ListViewItem item in this._AchievementListView.Items)
                {
                    if (item.Tag is not Stats.AchievementInfo info || item.SubItems.Count < 4)
                    {
                        continue;
                    }

                    if (map.TryGetValue(info.Id ?? string.Empty, out double percent) == false)
                    {
                        continue;
                    }

                    info.Rarity = percent;
                    item.SubItems[3].Text = SAM.UI.GlobalRarity.Format(percent);
                    item.SubItems[3].Tag = percent;
                }
            }
            finally
            {
                this._AchievementListView.EndUpdate();
            }

            if (this._SortColumn != -1)
            {
                this._AchievementListView.Sort();
            }

            this._AchievementListView.Invalidate();
        }

        /// <summary>点表头切换排序：名称 / 解锁时间 / 稀有度三列可来回切升降序；说明列不参与排序。</summary>
        private void OnAchievementColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (e.Column != 0 && e.Column != 2 && e.Column != 3)
            {
                return;
            }

            if (this._SortColumn == e.Column)
            {
                this._SortDirection = -this._SortDirection;
            }
            else
            {
                this._SortColumn = e.Column;
                this._SortDirection = 1;
            }

            this._AchievementListView.ListViewItemSorter = new AchievementComparer(this._SortColumn, this._SortDirection);
            this._AchievementListView.Sorting = SortOrder.None;
            this._AchievementListView.Sort();
        }

        /// <summary>按名称 / 解锁时间 / 稀有度排；未解锁、缺稀有度的排最后。</summary>
        private sealed class AchievementComparer : System.Collections.IComparer
        {
            private readonly int _column;
            private readonly int _direction;

            public AchievementComparer(int column, int direction)
            {
                this._column = column;
                this._direction = direction;
            }

            public int Compare(object x, object y)
            {
                var ix = x as ListViewItem;
                var iy = y as ListViewItem;
                if (ix == null || iy == null)
                {
                    return 0;
                }

                int cmp;
                switch (this._column)
                {
                    case 0:
                        cmp = string.Compare(NameOf(ix), NameOf(iy), StringComparison.CurrentCultureIgnoreCase);
                        break;
                    case 2:
                        cmp = CompareTime(ix.Tag as Stats.AchievementInfo, iy.Tag as Stats.AchievementInfo);
                        break;
                    case 3:
                        cmp = RarityOf(ix).CompareTo(RarityOf(iy));
                        break;
                    default:
                        cmp = 0;
                        break;
                }

                return cmp * this._direction;
            }

            private static string NameOf(ListViewItem item)
            {
                return (item.Tag as Stats.AchievementInfo)?.Name ?? item.Text;
            }

            private static int CompareTime(Stats.AchievementInfo left, Stats.AchievementInfo right)
            {
                long leftTicks = left?.UnlockTime?.Ticks ?? long.MaxValue;
                long rightTicks = right?.UnlockTime?.Ticks ?? long.MaxValue;
                return leftTicks.CompareTo(rightTicks);
            }

            private static double RarityOf(ListViewItem item)
            {
                return item.SubItems.Count > 3 && item.SubItems[3].Tag is double percent
                    ? percent
                    : double.MaxValue;
            }
        }

        /// <summary>
        /// 图标加载：同一张图标只请求一次（一个图标常被多个成就共用）；
        /// 6 个并发 + 磁盘缓存，第二次打开同一款游戏基本是瞬时。
        /// </summary>
        private void StartIconLoading(Dictionary<string, List<Stats.AchievementInfo>> pending)
        {
            this._IconCancellation?.Cancel();
            this._IconCancellation = new CancellationTokenSource();
            var token = this._IconCancellation.Token;

            this._IconDone = 0;
            this._IconTotal = pending.Count;

            if (this._IconTotal == 0)
            {
                this._DownloadStatusLabel.Visible = false;
                return;
            }

            this._DownloadStatusLabel.Text = Lang.T("manager.statusDownloadingIcons", this._IconTotal);
            this._DownloadStatusLabel.Visible = true;

            var entries = pending.ToArray();
            uint appId = (uint)this._GameId;

            // 专用线程池取图：进程内异步网络回调会被挂住，同步下载放在自己的线程上最稳。
            int next = -1;
            int workers = Math.Min(ImageCache.MaxParallel, entries.Length);

            for (int w = 0; w < workers; w++)
            {
                var iconThread = new System.Threading.Thread(() =>
                {
                    while (true)
                    {
                        int index = Interlocked.Increment(ref next);
                        if (index >= entries.Length || token.IsCancellationRequested == true)
                        {
                            return;
                        }

                        var entry = entries[index];
                        Image image = null;
                        try
                        {
                            image = ImageCache.GetIcon(appId, entry.Key, token);
                        }
                        catch (OperationCanceledException)
                        {
                            return;
                        }
                        catch (Exception)
                        {
                            // 单张图标失败不影响其他成就
                        }

                        if (token.IsCancellationRequested == true || this.IsDisposed == true || this.Disposing == true)
                        {
                            image?.Dispose();
                            return;
                        }

                        try
                        {
                            this.BeginInvoke((Action)(() => this.ApplyIcon(entry.Key, entry.Value, image)));
                        }
                        catch (Exception)
                        {
                            image?.Dispose();
                        }
                    }
                })
                {
                    IsBackground = true,
                    Name = "SAM icon"
                };

                iconThread.Start();
            }
        }

        private void ApplyIcon(string iconName, List<Stats.AchievementInfo> infos, Image image)
        {
            int index = 0;

            if (image != null)
            {
                if (this._IconIndexByName.TryGetValue(iconName, out int existing) == true)
                {
                    image.Dispose();
                    index = existing;
                }
                else
                {
                    index = this._AchievementImageList.Images.Count;
                    this._AchievementImageList.Images.Add(image);
                    this._IconIndexByName[iconName] = index;
                }
            }

            foreach (var info in infos)
            {
                if (info.ImageIndex == 0)
                {
                    info.ImageIndex = index;
                }
            }

            this._IconDone++;
            int remaining = Math.Max(0, this._IconTotal - this._IconDone);

            if (remaining > 0)
            {
                this._DownloadStatusLabel.Text = Lang.T("manager.statusDownloadingIcons", remaining);
            }
            else
            {
                this._DownloadStatusLabel.Visible = false;
            }

            // 图标是一张一张到的，每张重绘一次太浪费，攒 4 张刷一次
            if ((this._IconDone % 4) == 0 || remaining == 0)
            {
                this._AchievementListView.Invalidate();
            }

            if (remaining == 0)
            {
                SAM.UI.Perf.Mark($"manager:icons-done icons={this._AchievementImageList.Images.Count}");
                this.FinishIconLoading();
            }
        }

        private void FinishIconLoading()
        {
            if (this._IconDone >= this._IconTotal)
            {
                this._DownloadStatusLabel.Visible = false;
            }

            this._AchievementListView.Invalidate();
            SAM.UI.Perf.Mark($"manager:icons-done icons={this._IconTotal}");
        }

        private static string TranslateError(int id) => id switch
        {
            2 => Lang.T("manager.genericNotOwned"),
            _ => _($"{id}"),
        };

        private bool LoadUserGameStatsSchema()
        {
            this._AchievementDefinitions.Clear();
            this._StatDefinitions.Clear();

            return GameSchema.Load(this._SteamClient, this._GameId, this._AchievementDefinitions, this._StatDefinitions);
        }

        // 解析 schema 的实现已经收进 GameSchema（批量模式要在无窗口的情况下复用同一份代码）。
        private void OnUserStatsReceived(APITypes.UserStatsReceived param)
        {
            this._StatsArrived = true;
            this._StatsWatchdog?.Stop();

            if (param.Result != 1)
            {
                string reason = TranslateError(param.Result);
                this._GameStatusLabel.Text = Lang.T("manager.statusStatsError", reason);
                this.EnableInput();

                if (param.Result == 2)
                {
                    this.CompleteAutoRun("not-owned", 0, 0, null);
                }
                else
                {
                    this.CompleteAutoRun("failed", 0, 0, reason);
                }

                return;
            }

            if (this.LoadUserGameStatsSchema() == false)
            {
                this._GameStatusLabel.Text = Lang.T("manager.statusSchemaFailed");
                this.EnableInput();
                this.CompleteAutoRun("failed", 0, 0, "schema");
                return;
            }

            try
            {
                this.GetAchievements();
            }
            catch (Exception e)
            {
                this._GameStatusLabel.Text = Lang.T("manager.statusAchievementsError");
                this.EnableInput();
                this.ShowError(Lang.T("manager.msgAchievementsError", e));
                this.CompleteAutoRun("failed", 0, 0, "achievements");
                return;
            }

            // 批处理只看成就、不显示统计数据，这一段整块省掉（几百行 DataGridView 挺贵）。
            if (this._AutoUnlock == false)
            {
                try
                {
                    this.GetStatistics();
                }
                catch (Exception e)
                {
                    this._GameStatusLabel.Text = Lang.T("manager.statusStatsHandleError");
                    this.EnableInput();
                    this.ShowError(Lang.T("manager.msgStatsError", e));
                    this.CompleteAutoRun("failed", 0, 0, "statistics");
                    return;
                }
            }

            int protectedCount = this.CountProtectedAchievements();
            this._GameStatusLabel.Text = protectedCount > 0
                ? Lang.T(
                    "manager.statusRetrievedProtected",
                    this._AchievementListView.Items.Count,
                    protectedCount,
                    this._StatisticsDataGridView.Rows.Count)
                : Lang.T(
                    "manager.statusRetrieved",
                    this._AchievementListView.Items.Count,
                    this._StatisticsDataGridView.Rows.Count);
            this.EnableInput();

            if (this._AutoUnlock == true)
            {
                if (string.IsNullOrEmpty(this._RestorePath) == false)
                {
                    this.RunRestore(this._RestorePath);
                    return;
                }

                this.RunAutoUnlock();
            }
        }

        /// <summary>批量模式下弹窗会卡死流程，这里统一静音。</summary>
        private void ShowError(string message)
        {
            if (this._AutoUnlock == true)
            {
                return;
            }

            MessageBox.Show(this, message, Lang.T("common.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // ---------------------------------------------------------------- 无人值守解锁（SAM.Batch 调用）

        /// <summary>
        /// 解锁当前游戏里 Steam 允许修改的全部成就并提交；受保护的成就跳过并计入报告。
        /// 写一份 JSON 报告给 SAM.Batch，然后自己退出。
        /// </summary>
        private void RunAutoUnlock()
        {
            // 先留一张解锁前的快照：万一误点，能用 `SAM.exe restore <appId>` 整体还原。
            string backup = StateBackup.Save(this._GameId, this.CollectAchievementInfos());

            int changed = this.ApplyBulkCheck(BulkAction.Unlock);
            int protectedSkipped = this._SkippedProtectedCount;

            if (changed == 0)
            {
                string result = this._AchievementListView.Items.Count > 0 && protectedSkipped > 0
                    ? "protected"
                    : "empty";

                this.CompleteAutoRun(result, 0, protectedSkipped, null, backup);
                return;
            }

            int stored = this.StoreAchievements();
            if (stored < 0)
            {
                this.CompleteAutoRun("failed", 0, protectedSkipped, "set-achievement", backup);
                return;
            }

            if (this.Store() == false)
            {
                this.CompleteAutoRun("failed", 0, protectedSkipped, "store", backup);
                return;
            }

            this._PendingAchievementChecks.Clear();
            this.CompleteAutoRun("ok", changed, protectedSkipped, null, backup);
        }

        /// <summary>
        /// 按快照还原：快照里记着每个成就当时是「已解锁」还是「没解锁」，这里逐条改回去再提交。
        /// 受保护成就（Steam 不让写）照样跳过。用 `SAM.exe restore <appId> --from <json>` 触发。
        /// </summary>
        private void RunRestore(string path)
        {
            AchievementSnapshot snapshot = StateBackup.Load(path);
            if (snapshot == null || snapshot.Achievements.Count == 0)
            {
                this.CompleteAutoRun("failed", 0, 0, "backup");
                return;
            }

            var wanted = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (AchievementState state in snapshot.Achievements)
            {
                if (string.IsNullOrEmpty(state.Id) == false)
                {
                    wanted[state.Id] = state.Unlocked;
                }
            }

            int skippedProtected = 0;
            int changed = 0;
            this._PendingAchievementChecks.Clear();

            this._AchievementListView.BeginUpdate();
            try
            {
                foreach (ListViewItem item in this._AchievementListView.Items)
                {
                    if (item.Tag is not Stats.AchievementInfo info)
                    {
                        continue;
                    }

                    if ((info.Permission & 3) != 0)
                    {
                        skippedProtected++;
                        continue;
                    }

                    if (wanted.TryGetValue(info.Id, out bool target) == false)
                    {
                        continue; // 快照之后才新增的成就，保持现状
                    }

                    if (item.Checked != target)
                    {
                        changed++;
                    }

                    item.Checked = target;
                    this._PendingAchievementChecks[info.Id] = target;
                }
            }
            finally
            {
                this._AchievementListView.EndUpdate();
            }

            if (changed == 0)
            {
                this.CompleteAutoRun("empty", 0, skippedProtected, null);
                return;
            }

            if (this.StoreAchievements() < 0 || this.Store() == false)
            {
                this.CompleteAutoRun("failed", 0, skippedProtected, "store");
                return;
            }

            this._PendingAchievementChecks.Clear();
            this.CompleteAutoRun("restored", changed, skippedProtected, null);
        }

        /// <summary>把成就列表里的状态对象收集出来（快照用）。</summary>
        private List<Stats.AchievementInfo> CollectAchievementInfos()
        {
            var list = new List<Stats.AchievementInfo>(this._AchievementListView.Items.Count);
            foreach (ListViewItem item in this._AchievementListView.Items)
            {
                if (item.Tag is Stats.AchievementInfo info)
                {
                    list.Add(info);
                }
            }

            return list;
        }

        /// <summary>写报告（可选）并关闭窗口；批量模式靠它把结果交回 SAM.Batch。</summary>
        private void CompleteAutoRun(string result, int unlocked, int protectedSkipped, string message, string backup = null)
        {
            if (string.IsNullOrEmpty(this._ReportPath) == false)
            {
                try
                {
                    var report = new Dictionary<string, object>()
                    {
                        { "appId", this._GameId },
                        { "name", this._GameName ?? this._GameId.ToString(CultureInfo.InvariantCulture) },
                        { "result", result },
                        { "unlocked", unlocked },
                        { "protectedSkipped", protectedSkipped },
                        { "total", this._AchievementDefinitions.Count },
                        { "message", message },
                        { "backup", backup },
                    };

                    var json = System.Text.Json.JsonSerializer.Serialize(
                        report,
                        new System.Text.Json.JsonSerializerOptions
                        {
                            WriteIndented = true,
                            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                        });

                    File.WriteAllText(this._ReportPath, json, new System.Text.UTF8Encoding(false));
                }
                catch (Exception)
                {
                    // 报告写不出来不影响已经提交的成绩，忽略。
                }
            }

            if (this._AutoUnlock == false)
            {
                return;
            }

            this.Close();
        }

        private void RefreshStats()
        {
            this._AchievementListView.Items.Clear();
            this._StatisticsDataGridView.Rows.Clear();
            this._BulkStatusLabel.Visible = false;

            var steamId = this._SteamClient.SteamUser.GetSteamId();

            // This still triggers the UserStatsReceived callback, in addition to the callresult.
            // No need to implement callresults for the time being.
            var callHandle = this._SteamClient.SteamUserStats.RequestUserStats(steamId);
            if (callHandle == API.CallHandle.Invalid)
            {
                this.ShowError(Lang.T("manager.msgFailed"));
                return;
            }

            this._GameStatusLabel.Text = Lang.T("manager.statusRetrieving");
            this.DisableInput();
        }

        private bool _IsUpdatingAchievementList;

        // 批量勾选（Unlock all / Lock all / Invert）进行中：不弹单个受保护成就的错误框
        private bool _IsBulkCheckUpdate;
        private int _SkippedProtectedCount;

        // 待提交的勾选状态，按成就 Id 记录；列表重建（切换筛选、刷新图标）后不会丢
        private readonly Dictionary<string, bool> _PendingAchievementChecks = new();

        private void GetAchievements()
        {
            var textSearch = this._MatchingStringTextBox.Text.Length > 0
                ? this._MatchingStringTextBox.Text
                : null;

            this._IsUpdatingAchievementList = true;

            this._AchievementListView.Items.Clear();
            this._AchievementListView.BeginUpdate();
            //this.Achievements.Clear();

            this._OverviewAllTotal = 0;
            this._OverviewAllUnlocked = 0;
            this._PendingChangeCount = 0;

            bool wantLocked = this._DisplayLockedOnlyButton.Checked == true;
            bool wantUnlocked = this._DisplayUnlockedOnlyButton.Checked == true;
            bool wantHidden = this._DisplayHiddenOnlyButton.Checked == true;
            bool wantEdited = this._DisplayEditedOnlyButton.Checked == true;

            // 稀有度先只用磁盘缓存（纯文件读，不联网），这样列表能立刻出来；
            // 需要刷新时由 StartRarityLoading 在后台补一次网络请求。
            uint rarityAppId = (uint)this._GameId;
            var rarityCache = this._AutoUnlock == true
                ? EmptyRarity
                : SAM.UI.GlobalRarity.LoadCached(rarityAppId);

            // 本次需要联网拉的图标：文件名 → 共用它的成就
            var pendingIcons = new Dictionary<string, List<Stats.AchievementInfo>>(StringComparer.Ordinal);

            foreach (var def in this._AchievementDefinitions)
            {
                if (string.IsNullOrEmpty(def.Id) == true)
                {
                    continue;
                }

                if (this._SteamClient.SteamUserStats.GetAchievementAndUnlockTime(
                    def.Id,
                    out bool isAchieved,
                    out var unlockTime) == false)
                {
                    continue;
                }

                this._OverviewAllTotal++;
                if (isAchieved == true)
                {
                    this._OverviewAllUnlocked++;
                }

                bool hasDraft = this._PendingAchievementChecks.TryGetValue(def.Id, out bool draft);
                bool pendingChange = hasDraft && draft != isAchieved;
                if (pendingChange == true)
                {
                    this._PendingChangeCount++;
                }

                bool wanted = wantEdited
                    ? pendingChange
                    : wantHidden
                        ? def.IsHidden
                        : (wantLocked == false && wantUnlocked == false) || isAchieved switch
                        {
                            true => wantUnlocked,
                            false => wantLocked,
                        };
                if (wanted == false)
                {
                    continue;
                }

                if (textSearch != null)
                {
                    if (def.Name.IndexOf(textSearch, StringComparison.OrdinalIgnoreCase) < 0 &&
                        def.Description.IndexOf(textSearch, StringComparison.OrdinalIgnoreCase) < 0 &&
                        def.Id.IndexOf(textSearch, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                }

                Stats.AchievementInfo info = new()
                {
                    Id = def.Id,
                    IsAchieved = isAchieved,
                    UnlockTime = isAchieved == true && unlockTime > 0
                        ? DateTimeOffset.FromUnixTimeSeconds(unlockTime).LocalDateTime
                        : null,
                    IconNormal = string.IsNullOrEmpty(def.IconNormal) ? null : def.IconNormal,
                    IconLocked = string.IsNullOrEmpty(def.IconLocked) ? def.IconNormal : def.IconLocked,
                    Permission = def.Permission,
                    Name = def.Name,
                    Description = def.Description,
                    IsHidden = def.IsHidden,
                };

                // 有待提交的修改时以本地修改为准，避免切换筛选/刷新后改动丢失
                bool isChecked = this._PendingAchievementChecks.TryGetValue(def.Id, out bool pending) == true
                    ? pending
                    : isAchieved;

                // 本地草稿与 Steam 当前态不一致 = 还没提交的变更，标题前挂箭头标出
                string pendingMark = pendingChange ? (draft ? "▲ " : "▽ ") : "";

                ListViewItem item = new()
                {
                    Checked = isChecked,
                    Tag = info,
                    Text = pendingMark + info.Name,
                    Name = (def.Permission & 3) == 0 ? string.Empty : "protected",
                };

                info.Item = item;

                if (info.Name.StartsWith("#", StringComparison.InvariantCulture) == true)
                {
                    item.Text = pendingMark + info.Id;
                    item.SubItems.Add("");
                }
                else
                {
                    item.SubItems.Add(info.Description);
                }

                item.SubItems.Add(info.UnlockTime.HasValue == true
                    ? info.UnlockTime.Value.ToString()
                    : "");

                // 第 4 列：全站解锁率（有没有缓存先填，联网结果回来再覆盖）
                var rarityCell = item.SubItems.Add("");
                if (rarityCache.TryGetValue(def.Id, out double percent) == true)
                {
                    info.Rarity = percent;
                    rarityCell.Text = SAM.UI.GlobalRarity.Format(percent);
                    rarityCell.Tag = percent;
                }

                info.ImageIndex = 0;

                // 图标已在内存里就直接用，否则按文件名收集起来，最后统一并发加载。
                // 批量模式不显示窗口，图标一张都不需要下载——这一步在成就多的游戏上
                // 能吃掉一两秒，全库逐款跑时是主要开销。
                string iconName = this._AutoUnlock == true
                    ? null
                    : info.IsAchieved == true ? info.IconNormal : info.IconLocked;
                if (string.IsNullOrEmpty(iconName) == false)
                {
                    if (this._IconIndexByName.TryGetValue(iconName, out int cachedIndex) == true)
                    {
                        info.ImageIndex = cachedIndex;
                    }
                    else
                    {
                        if (pendingIcons.TryGetValue(iconName, out var shareList) == false)
                        {
                            pendingIcons[iconName] = shareList = new();
                        }

                        shareList.Add(info);
                    }
                }

                this._AchievementListView.Items.Add(item);
            }

            this._AchievementListView.EndUpdate();
            this._IsUpdatingAchievementList = false;

            this.UpdateOverview();

            if (this._AutoUnlock == false)
            {
                this.StartIconLoading(pendingIcons);
                this.StartRarityLoading(rarityAppId);
            }

            if (this._SortColumn != -1)
            {
                this._AchievementListView.Sort();
            }

            SAM.UI.Perf.Mark($"manager:list-ready items={this._AchievementListView.Items.Count} icons={pendingIcons.Count}");
        }

        private void GetStatistics()
        {
            this._Statistics.Clear();
            foreach (var stat in this._StatDefinitions)
            {
                if (string.IsNullOrEmpty(stat.Id) == true)
                {
                    continue;
                }

                if (stat is Stats.IntegerStatDefinition intStat)
                {
                    if (this._SteamClient.SteamUserStats.GetStatValue(intStat.Id, out int value) == false)
                    {
                        continue;
                    }
                    this._Statistics.Add(new Stats.IntStatInfo()
                    {
                        Id = intStat.Id,
                        DisplayName = intStat.DisplayName,
                        IntValue = value,
                        OriginalValue = value,
                        IsIncrementOnly = intStat.IncrementOnly,
                        Permission = intStat.Permission,
                        MinValue = intStat.MinValue,
                        MaxValue = intStat.MaxValue,
                    });
                }
                else if (stat is Stats.FloatStatDefinition floatStat)
                {
                    if (this._SteamClient.SteamUserStats.GetStatValue(floatStat.Id, out float value) == false)
                    {
                        continue;
                    }
                    this._Statistics.Add(new Stats.FloatStatInfo()
                    {
                        Id = floatStat.Id,
                        DisplayName = floatStat.DisplayName,
                        FloatValue = value,
                        OriginalValue = value,
                        IsIncrementOnly = floatStat.IncrementOnly,
                        Permission = floatStat.Permission,
                        MinValue = floatStat.MinValue,
                        MaxValue = floatStat.MaxValue,
                    });
                }
            }
        }

        private int StoreAchievements()
        {
            if (this._AchievementListView.Items.Count == 0)
            {
                return 0;
            }

            List<Stats.AchievementInfo> achievements = new();
            foreach (ListViewItem item in this._AchievementListView.Items)
            {
                if (item.Tag is not Stats.AchievementInfo achievementInfo ||
                    achievementInfo.IsAchieved == item.Checked)
                {
                    continue;
                }

                achievementInfo.IsAchieved = item.Checked;
                achievements.Add(achievementInfo);
            }

            if (achievements.Count == 0)
            {
                return 0;
            }

            foreach (var info in achievements)
            {
                if (this._SteamClient.SteamUserStats.SetAchievement(info.Id, info.IsAchieved) == false)
                {
                    this.ShowError(Lang.T("manager.msgSetAchievement", info.Id));
                    return -1;
                }
            }

            return achievements.Count;
        }

        private int StoreStatistics()
        {
            if (this._Statistics.Count == 0)
            {
                return 0;
            }

            var statistics = this._Statistics.Where(stat => stat.IsModified == true).ToList();
            if (statistics.Count == 0)
            {
                return 0;
            }

            foreach (var stat in statistics)
            {
                if (stat is Stats.IntStatInfo intStat)
                {
                    if (this._SteamClient.SteamUserStats.SetStatValue(
                        intStat.Id,
                        intStat.IntValue) == false)
                    {
                        this.ShowError(Lang.T("manager.msgSetValue", stat.Id));
                        return -1;
                    }
                }
                else if (stat is Stats.FloatStatInfo floatStat)
                {
                    if (this._SteamClient.SteamUserStats.SetStatValue(
                        floatStat.Id,
                        floatStat.FloatValue) == false)
                    {
                        this.ShowError(Lang.T("manager.msgSetValue", stat.Id));
                        return -1;
                    }
                }
                else
                {
                    throw new InvalidOperationException("unsupported stat type");
                }
            }

            return statistics.Count;
        }

        private void DisableInput()
        {
            this._ReloadButton.Enabled = false;
            this._StoreButton.Enabled = false;
            this._LockAllButton.Enabled = false;
            this._InvertAllButton.Enabled = false;
            this._UnlockAllButton.Enabled = false;
            this._UnlockAllAndStoreButton.Enabled = false;
        }

        private void EnableInput()
        {
            this._ReloadButton.Enabled = true;
            this._StoreButton.Enabled = true;
            this._LockAllButton.Enabled = true;
            this._InvertAllButton.Enabled = true;
            this._UnlockAllButton.Enabled = true;
            this._UnlockAllAndStoreButton.Enabled = true;
        }

        private void OnTimer(object sender, EventArgs e)
        {
            this._CallbackTimer.Enabled = false;
            this._SteamClient.RunCallbacks(false);
            this._CallbackTimer.Enabled = true;
        }

        private void OnRefresh(object sender, EventArgs e)
        {
            this.RefreshStats();
        }

        private void OnLockAll(object sender, EventArgs e)
        {
            this.ApplyBulkCheck(BulkAction.Lock);
        }

        private void OnInvertAll(object sender, EventArgs e)
        {
            this.ApplyBulkCheck(BulkAction.Invert);
        }

        private void OnUnlockAll(object sender, EventArgs e)
        {
            this.ApplyBulkCheck(BulkAction.Unlock);
        }

        private void OnUnlockAllAndStore(object sender, EventArgs e)
        {
            int changed = this.ApplyBulkCheck(BulkAction.Unlock);
            if (changed > 0)
            {
                this.OnStore(sender, e);
                return;
            }

            this._BulkStatusLabel.Text = Lang.T("manager.bulkNothing");
            this._BulkStatusLabel.Visible = true;
        }

        private enum BulkAction
        {
            Unlock,
            Lock,
            Invert,
        }

        /// <summary>
        /// 批量勾选：受保护成就（Permission &amp; 3）Steam 不允许修改，这里直接跳过并计数，
        /// 全部处理完只在状态栏汇总一次，不再为每个受保护成就弹一个错误框。
        /// </summary>
        private int ApplyBulkCheck(BulkAction action)
        {
            this._SkippedProtectedCount = 0;
            this._IsBulkCheckUpdate = true;

            int changed = 0;

            this._AchievementListView.BeginUpdate();
            try
            {
                foreach (ListViewItem item in this._AchievementListView.Items)
                {
                    if (item.Tag is not Stats.AchievementInfo info)
                    {
                        continue;
                    }

                    if ((info.Permission & 3) != 0)
                    {
                        this._SkippedProtectedCount++;
                        item.Checked = info.IsAchieved;
                        continue;
                    }

                    bool target = action switch
                    {
                        BulkAction.Unlock => true,
                        BulkAction.Lock => false,
                        _ => !item.Checked,
                    };

                    if (item.Checked != target)
                    {
                        changed++;
                    }

                    item.Checked = target;
                    this._PendingAchievementChecks[info.Id] = target;
                }
            }
            finally
            {
                this._AchievementListView.EndUpdate();
                this._IsBulkCheckUpdate = false;
            }

            int checkedCount = this.CountCheckedAchievements();
            string title = action switch
            {
                BulkAction.Unlock => Lang.T("manager.bulkUnlocked"),
                BulkAction.Lock => Lang.T("manager.bulkLocked"),
                _ => Lang.T("manager.bulkInverted"),
            };

            this._BulkStatusLabel.Text = this._SkippedProtectedCount > 0
                ? Lang.T("manager.bulkSummary", title, checkedCount, this._SkippedProtectedCount)
                : Lang.T("manager.bulkSummaryPlain", title, checkedCount);
            this._BulkStatusLabel.Visible = true;

            this.RecountPending();
            this.UpdateOverview();

            return changed;
        }

        private int CountCheckedAchievements()
        {
            int count = 0;
            foreach (ListViewItem item in this._AchievementListView.Items)
            {
                if (item.Checked == true)
                {
                    count++;
                }
            }

            return count;
        }

        private int CountProtectedAchievements()
        {
            int count = 0;
            foreach (var def in this._AchievementDefinitions)
            {
                if (string.IsNullOrEmpty(def.Id) == false && (def.Permission & 3) != 0)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>全量重算待提交成就数（批量勾选 / 提交后调用），不重建列表。</summary>
        private void RecountPending()
        {
            int n = 0;
            foreach (var def in this._AchievementDefinitions)
            {
                if (string.IsNullOrEmpty(def.Id) == true)
                {
                    continue;
                }

                if (this._SteamClient.SteamUserStats.GetAchievementAndUnlockTime(def.Id, out bool achieved, out uint unlockStamp) == false)
                {
                    continue;
                }

                if (this._PendingAchievementChecks.TryGetValue(def.Id, out bool draft) && draft != achieved)
                {
                    n++;
                }
            }

            this._PendingChangeCount = n;
        }

        /// <summary>横幅完成度概览：全量已解锁 / 总数（百分比）+ 统计数。</summary>
        private void UpdateOverview()
        {
            int total = this._OverviewAllTotal;
            int unlocked = this._OverviewAllUnlocked;

            int statCount = this._StatisticsDataGridView.Rows.Count;
            this._OverviewTitle.Text = this._GameName ?? this._GameId.ToString(CultureInfo.InvariantCulture);

            if (total <= 0)
            {
                this._OverviewSub.Text = string.Empty;
                this._OverviewPercent = 0;
                this._OverviewMeter.Invalidate();
                return;
            }

            int percent = (int)Math.Round(100.0 * unlocked / total);
            this._OverviewPercent = percent;
            string sub = Lang.T("manager.overviewSub", unlocked, total, percent, statCount);
            if (this._PendingChangeCount > 0)
            {
                sub += "  ·  " + Lang.T("manager.overviewPending", this._PendingChangeCount);
            }

            this._OverviewSub.Text = sub;
            this._OverviewMeter.Invalidate();
        }

        /// <summary>横幅文字随窗口宽度自适应，避免标题 / 说明文字压到右侧进度条。</summary>
        private void OnOverviewBarResize(object sender, EventArgs e)
        {
            int available = this._OverviewBar.ClientSize.Width - this._OverviewMeter.Width - 48;
            int width = Math.Max(120, available);
            this._OverviewTitle.Width = width;
            this._OverviewSub.Width = width;
        }

        private int _OverviewPercent;
        private int _OverviewAllUnlocked;
        private int _OverviewAllTotal;

        /// <summary>本次列表构建时，本地草稿与 Steam 当前态不一致的成就数（不受筛选影响）。</summary>
        private int _PendingChangeCount;

        /// <summary>横幅右侧完成度进度条：底槽 + 主题色填充 + 百分比文字。</summary>
        private void OnOverviewMeterPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var rect = this._OverviewMeter.ClientRectangle;
            int barHeight = 10;
            var bar = new Rectangle(0, (rect.Height - barHeight) / 2, rect.Width, barHeight);

            SAM.UI.Theme.FillRounded(g, bar, 5, SAM.UI.Theme.Mix(SAM.UI.Theme.Surface, Color.White, 0.06f));

            int fillWidth = (int)Math.Round(bar.Width * this._OverviewPercent / 100.0);
            if (fillWidth > 0)
            {
                var fill = new Rectangle(bar.X, bar.Y, Math.Min(fillWidth, bar.Width), bar.Height);
                SAM.UI.Theme.FillRounded(g, fill, 5, SAM.UI.Theme.Accent);
            }

            string text = this._OverviewPercent + "%";
            var textRect = new Rectangle(bar.Right - 56, 0, 50, rect.Height);
            TextRenderer.DrawText(g, text, SAM.UI.Theme.FontSmallStrong, textRect, SAM.UI.Theme.TextDim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.U:
                    this.OnUnlockAll(this, EventArgs.Empty);
                    return true;
                case Keys.Control | Keys.Shift | Keys.U:
                    this.OnUnlockAllAndStore(this, EventArgs.Empty);
                    return true;
                case Keys.Control | Keys.L:
                    this.OnLockAll(this, EventArgs.Empty);
                    return true;
                case Keys.Control | Keys.I:
                    this.OnInvertAll(this, EventArgs.Empty);
                    return true;
                case Keys.Control | Keys.S:
                    this.OnStore(this, EventArgs.Empty);
                    return true;
                case Keys.Control | Keys.R:
                    this.OnRefresh(this, EventArgs.Empty);
                    return true;
                case Keys.Control | Keys.F:
                    this._MainTabControl.SelectedTab = this._AchievementsTabPage;
                    this._MatchingStringTextBox.Focus();
                    this._MatchingStringTextBox.SelectAll();
                    return true;
                case Keys.Control | Keys.D1:
                    this._MainTabControl.SelectedTab = this._AchievementsTabPage;
                    return true;
                case Keys.Control | Keys.D2:
                    this._MainTabControl.SelectedTab = this._StatisticsTabPage;
                    return true;
                case Keys.Escape:
                    if (string.IsNullOrEmpty(this._MatchingStringTextBox.Text) == false)
                    {
                        this._MatchingStringTextBox.Clear();
                        this.GetAchievements();
                        return true;
                    }
                    break;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private bool Store()
        {
            if (this._SteamClient.SteamUserStats.StoreStats() == false)
            {
                this.ShowError(Lang.T("manager.msgStoreFailed"));
                return false;
            }

            return true;
        }

        private void OnStore(object sender, EventArgs e)
        {
            int achievements = this.StoreAchievements();
            if (achievements < 0)
            {
                this.RefreshStats();
                return;
            }

            int stats = this.StoreStatistics();
            if (stats < 0)
            {
                this.RefreshStats();
                return;
            }

            if (this.Store() == false)
            {
                this.RefreshStats();
                return;
            }

            // 已成功写入 Steam：回读一遍，核对期望解锁的条目是否真的落库；被静默拒绝的单独计数，不假装成功。
            Dictionary<string, bool> expected = new(this._PendingAchievementChecks);
            this._PendingAchievementChecks.Clear();
            this._PendingChangeCount = 0;
            this.UpdateOverview();

            int rejected = this.ReconcileAfterStore(expected);

            if (rejected > 0)
            {
                MessageBox.Show(
                    this,
                    Lang.T("manager.msgStoredRejected", achievements, stats, rejected),
                    Lang.T("common.warning"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            else
            {
                MessageBox.Show(
                    this,
                    Lang.T("manager.msgStored", achievements, stats),
                    Lang.T("common.information"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            this.RefreshStats();
        }

        /// <summary>提交后回读：期望解锁但 Steam 里仍未解锁的条目计为被拒，打备查标记。返回被拒条数。</summary>
        private int ReconcileAfterStore(Dictionary<string, bool> expected)
        {
            if (expected == null || expected.Count == 0)
            {
                return 0;
            }

            int rejected = 0;
            try
            {
                foreach (ListViewItem item in this._AchievementListView.Items)
                {
                    if (item.Tag is not Stats.AchievementInfo info)
                    {
                        continue;
                    }

                    if (expected.TryGetValue(info.Id, out bool target) == false || target == false)
                    {
                        continue;
                    }

                    if (this._SteamClient.SteamUserStats.GetAchievementAndUnlockTime(info.Id, out bool isAchieved, out uint unlockStamp) == false)
                    {
                        continue;
                    }

                    if (isAchieved == false)
                    {
                        info.RejectedAfterStore = true;
                        rejected++;
                    }
                }
            }
            catch (Exception)
            {
                // 回读失败不影响已经提交的结果，静默回落。
            }

            return rejected;
        }

        private void OnStatDataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            if (e.Context != DataGridViewDataErrorContexts.Commit)
            {
                return;
            }

            var view = (DataGridView)sender;
            if (e.Exception is Stats.StatIsProtectedException)
            {
                e.ThrowException = false;
                e.Cancel = true;
                view.Rows[e.RowIndex].ErrorText = Lang.T("manager.protectedStat");
            }
            else if (e.Exception is Stats.StatRejectedException rejected)
            {
                e.ThrowException = false;
                e.Cancel = true;
                view.Rows[e.RowIndex].ErrorText = rejected.Reason == Stats.StatRejectReason.DecreaseNotAllowed
                    ? Lang.T("manager.statDecreaseOnly")
                    : Lang.T("manager.statOutOfRange");
            }
            else
            {
                e.ThrowException = false;
                e.Cancel = true;
                view.Rows[e.RowIndex].ErrorText = Lang.T("manager.invalidValue");
            }
        }

        private void OnStatAgreementChecked(object sender, EventArgs e)
        {
            this._StatisticsDataGridView.Columns[1].ReadOnly = this._EnableStatsEditingCheckBox.Checked == false;
        }

        private void OnStatCellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            var view = (DataGridView)sender;
            view.Rows[e.RowIndex].ErrorText = "";
        }

        private void OnExportJson(object sender, EventArgs e)
        {
            try
            {
                var file = new SAM.UI.TransferFile
                {
                    AppId = this._GameId,
                    GameName = this._GameName ?? this._GameId.ToString(CultureInfo.InvariantCulture),
                    ExportedAt = SAM.UI.TransferFile.NowStamp(),
                };

                foreach (Stats.AchievementInfo info in this.CollectAchievementInfos())
                {
                    if (string.IsNullOrEmpty(info.Id) == true)
                    {
                        continue;
                    }

                    file.Achievements.Add(new SAM.UI.TransferAchievement
                    {
                        Id = info.Id,
                        Name = info.Name,
                        Description = info.Description,
                        Unlocked = info.IsAchieved,
                        UnlockTime = info.UnlockTime?.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
                        Rarity = info.Rarity,
                    });
                }

                foreach (Stats.StatInfo stat in this._Statistics)
                {
                    if (string.IsNullOrEmpty(stat.Id) == true)
                    {
                        continue;
                    }

                    file.Stats.Add(new SAM.UI.TransferStat
                    {
                        Id = stat.Id,
                        Name = stat.DisplayName,
                        Kind = stat is Stats.FloatStatInfo ? "float" : "int",
                        Value = stat.Value?.ToString(),
                    });
                }

                using var dialog = new SaveFileDialog
                {
                    Filter = "JSON (*.json)|*.json",
                    FileName = "game-" + this._GameId.ToString(CultureInfo.InvariantCulture) + ".json",
                };

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                File.WriteAllText(dialog.FileName, file.ToJson(), new System.Text.UTF8Encoding(false));
                this._BulkStatusLabel.Text = Lang.T("manager.jsonExported", Path.GetFileName(dialog.FileName));
                this._BulkStatusLabel.Visible = true;
            }
            catch (Exception ex)
            {
                this.ShowError(Lang.T("manager.jsonExportFailed", ex.Message));
            }
        }

        private void OnImportJson(object sender, EventArgs e)
        {
            try
            {
                using var dialog = new OpenFileDialog
                {
                    Filter = "JSON (*.json)|*.json",
                };

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                string json = File.ReadAllText(dialog.FileName);
                if (SAM.UI.TransferFile.TryParse(json, out SAM.UI.TransferFile file) == false)
                {
                    this.ShowError(Lang.T("manager.jsonBadFile"));
                    return;
                }

                Dictionary<string, bool> states = file.TargetStates();
                if (states.Count == 0)
                {
                    this.ShowError(Lang.T("manager.jsonNoAchievements"));
                    return;
                }

                int applied = 0;
                int skippedProtected = 0;
                this._AchievementListView.BeginUpdate();
                try
                {
                    foreach (ListViewItem item in this._AchievementListView.Items)
                    {
                        if (item.Tag is not Stats.AchievementInfo info)
                        {
                            continue;
                        }

                        if (states.TryGetValue(info.Id, out bool target) == false)
                        {
                            continue;
                        }

                        if ((info.Permission & 3) != 0)
                        {
                            skippedProtected++;
                            continue;
                        }

                        this._PendingAchievementChecks[info.Id] = target;
                        item.Checked = target;
                        applied++;
                    }
                }
                finally
                {
                    this._AchievementListView.EndUpdate();
                }

                this._BulkStatusLabel.Text = skippedProtected > 0
                    ? Lang.T("manager.jsonImportedProtected", applied, skippedProtected)
                    : Lang.T("manager.jsonImported", applied);
                this._BulkStatusLabel.Visible = true;
            }
            catch (Exception ex)
            {
                this.ShowError(Lang.T("manager.jsonImportFailed", ex.Message));
            }
        }

        private void OnResetAllStats(object sender, EventArgs e)
        {
            if (MessageBox.Show(
                Lang.T("manager.resetConfirm"),
                Lang.T("common.warning"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) == DialogResult.No)
            {
                return;
            }

            bool achievementsToo = DialogResult.Yes == MessageBox.Show(
                Lang.T("manager.resetAchievementsToo"),
                Lang.T("common.warning"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (MessageBox.Show(
                Lang.T("manager.resetReally"),
                Lang.T("common.warning"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Error) == DialogResult.No)
            {
                return;
            }

            if (this._SteamClient.SteamUserStats.ResetAllStats(achievementsToo) == false)
            {
                this.ShowError(Lang.T("manager.msgFailed"));
                return;
            }

            this.RefreshStats();
        }

        private void OnCheckAchievement(object sender, ItemCheckEventArgs e)
        {
            if (sender != this._AchievementListView)
            {
                return;
            }

            if (this._IsUpdatingAchievementList == true)
            {
                return;
            }

            if (this._IsBulkCheckUpdate == true)
            {
                // 批量勾选时由 ApplyBulkCheck 统一处理，这里不拦截、不弹窗
                return;
            }

            if (this._AchievementListView.Items[e.Index].Tag is not Stats.AchievementInfo info)
            {
                return;
            }

            if ((info.Permission & 3) != 0)
            {
                MessageBox.Show(
                    this,
                    Lang.T("manager.protectedAchievement"),
                    Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                e.NewValue = e.CurrentValue;
                return;
            }

            // 记下待提交状态，切换筛选或刷新图标后仍然保留
            bool oldDraft = this._PendingAchievementChecks.TryGetValue(info.Id, out bool oldD) && oldD;
            bool wasPending = oldDraft != info.IsAchieved;
            bool draft = e.NewValue == CheckState.Checked;
            this._PendingAchievementChecks[info.Id] = draft;
            bool nowPending = draft != info.IsAchieved;

            this._PendingChangeCount += (nowPending ? 1 : 0) - (wasPending ? 1 : 0);
            this.UpdateOverview();
        }

        private void OnDisplayUncheckedOnly(object sender, EventArgs e)
        {
            if ((sender as ToolStripButton).Checked == true)
            {
                this._DisplayLockedOnlyButton.Checked = false;
                this._DisplayHiddenOnlyButton.Checked = false;
                this._DisplayEditedOnlyButton.Checked = false;
            }

            this.GetAchievements();
        }

        private void OnDisplayCheckedOnly(object sender, EventArgs e)
        {
            if ((sender as ToolStripButton).Checked == true)
            {
                this._DisplayUnlockedOnlyButton.Checked = false;
                this._DisplayHiddenOnlyButton.Checked = false;
                this._DisplayEditedOnlyButton.Checked = false;
            }

            this.GetAchievements();
        }

        private void OnDisplayHiddenOnly(object sender, EventArgs e)
        {
            if ((sender as ToolStripButton).Checked == true)
            {
                this._DisplayLockedOnlyButton.Checked = false;
                this._DisplayUnlockedOnlyButton.Checked = false;
                this._DisplayEditedOnlyButton.Checked = false;
            }

            this.GetAchievements();
        }

        private void OnDisplayEditedOnly(object sender, EventArgs e)
        {
            if ((sender as ToolStripButton).Checked == true)
            {
                this._DisplayLockedOnlyButton.Checked = false;
                this._DisplayUnlockedOnlyButton.Checked = false;
                this._DisplayHiddenOnlyButton.Checked = false;
            }

            this.GetAchievements();
        }

        private void OnAchievementDoubleClick(object sender, EventArgs e)
        {
            var item = this._AchievementListView.FocusedItem;
            if (item == null)
            {
                return;
            }

            if (item.Tag is Stats.AchievementInfo info && (info.Permission & 3) != 0)
            {
                this._BulkStatusLabel.Text = Lang.T("manager.protectedHint");
                this._BulkStatusLabel.Visible = true;
                return;
            }

            // 双击整行即可切换勾选，省得对准小方框
            item.Checked = !item.Checked;
        }

        /// <summary>构建成就列表右键菜单；深色样式与其它窗口一致。</summary>
        private void BuildAchievementMenu()
        {
            this._achievementMenu = new ContextMenuStrip
            {
                Renderer = new DarkToolStripRenderer(),
                BackColor = Theme.SurfaceAlt,
                ForeColor = Theme.Text,
                ShowImageMargin = false,
            };

            this._menuCopyId = new ToolStripMenuItem();
            this._menuCopyName = new ToolStripMenuItem();
            this._menuCopyDesc = new ToolStripMenuItem();
            this._menuCopyAppId = new ToolStripMenuItem();
            this._menuOpenStore = new ToolStripMenuItem();
            this._menuCopyList = new ToolStripMenuItem();

            this._menuCopyId.Click += (s, e) => { var info = CurrentAchievementInfo(); if (info != null) { CopyToClipboard(info.Id); } };
            this._menuCopyName.Click += (s, e) => { var info = CurrentAchievementInfo(); if (info != null) { CopyToClipboard(info.Name); } };
            this._menuCopyDesc.Click += (s, e) => { var info = CurrentAchievementInfo(); if (info != null) { CopyToClipboard(info.Description); } };
            this._menuCopyAppId.Click += (s, e) => CopyToClipboard(this._GameId.ToString(CultureInfo.InvariantCulture));
            this._menuOpenStore.Click += (s, e) => OpenStorePage();
            this._menuCopyList.Click += (s, e) => CopyAchievementList();

            this._achievementMenu.Items.Add(this._menuCopyId);
            this._achievementMenu.Items.Add(this._menuCopyName);
            this._achievementMenu.Items.Add(this._menuCopyDesc);
            this._achievementMenu.Items.Add(new ToolStripSeparator());
            this._achievementMenu.Items.Add(this._menuCopyAppId);
            this._achievementMenu.Items.Add(this._menuOpenStore);
            this._achievementMenu.Items.Add(new ToolStripSeparator());
            this._achievementMenu.Items.Add(this._menuCopyList);

            this._achievementMenu.Opening += (s, e) =>
            {
                bool has = CurrentAchievementInfo() != null;
                this._menuCopyId.Enabled = has;
                this._menuCopyName.Enabled = has;
                this._menuCopyDesc.Enabled = has;
                this._menuOpenStore.Enabled = has;
                this._menuCopyList.Enabled = this._AchievementListView.Items.Count > 0;
            };

            // 右键先把命中行选中，再弹菜单
            this._AchievementListView.MouseUp += (s, e) =>
            {
                if (e.Button != MouseButtons.Right)
                {
                    return;
                }

                ListViewItem hit = this._AchievementListView.HitTest(e.X, e.Y).Item;
                if (hit != null)
                {
                    this._AchievementListView.SelectedItems.Clear();
                    hit.Selected = true;
                    this._AchievementListView.FocusedItem = hit;
                }
            };

            this._AchievementListView.ContextMenuStrip = this._achievementMenu;
        }

        private Stats.AchievementInfo CurrentAchievementInfo()
        {
            ListViewItem item = this._AchievementListView.SelectedItems.Count > 0
                ? this._AchievementListView.SelectedItems[0]
                : this._AchievementListView.FocusedItem;
            return item?.Tag as Stats.AchievementInfo;
        }

        private static void CopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return;
            }

            try
            {
                Clipboard.SetText(text);
            }
            catch (Exception)
            {
                // 剪贴板被别的进程占用时不打断操作
            }
        }

        private void OpenStorePage()
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "https://store.steampowered.com/app/" + this._GameId.ToString(CultureInfo.InvariantCulture) + "/",
                    UseShellExecute = true,
                });
            }
            catch (Exception)
            {
                this._BulkStatusLabel.Text = Lang.T("common.error");
                this._BulkStatusLabel.Visible = true;
            }
        }

        private void CopyAchievementList()
        {
            var lines = new System.Text.StringBuilder();
            lines.Append(Lang.T("manager.col.name")).Append('\t')
                 .Append(Lang.T("manager.col.description")).Append('\t')
                 .Append(Lang.T("manager.col.state")).Append('\t')
                 .Append(Lang.T("manager.col.rarity")).AppendLine();

            foreach (ListViewItem item in this._AchievementListView.Items)
            {
                if (item.Tag is not Stats.AchievementInfo info)
                {
                    continue;
                }

                string state = info.IsAchieved ? Lang.T("manager.unlocked") : Lang.T("manager.locked");
                string rarity = info.Rarity.HasValue ? SAM.UI.GlobalRarity.Format(info.Rarity.Value) : "";
                lines.Append(EscapeCell(info.Name)).Append('\t')
                     .Append(EscapeCell(info.Description)).Append('\t')
                     .Append(state).Append('\t')
                     .Append(rarity).AppendLine();
            }

            CopyToClipboard(lines.ToString());
        }

        private static string EscapeCell(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return "";
            }

            return text.Replace('\t', ' ').Replace("\r", " ").Replace("\n", " ");
        }

        private void OnFilterUpdate(object sender, KeyEventArgs e)
        {
            this.GetAchievements();
        }
    }
}
