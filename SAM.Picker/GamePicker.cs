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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.XPath;
using static SAM.Picker.InvariantShorthand;
using APITypes = SAM.API.Types;

namespace SAM.Picker
{
    internal partial class GamePicker : Form
    {
        private const int LvmGetTopIndex = 0x1027;

        // 封面图在 ImageList 里的条目上限（约 900 × 38 KB ≈ 34 MB），超过就不再加新图，避免整库预载吃内存
        private const int MaxCovers = 900;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly API.Client _SteamClient;

        private readonly Dictionary<uint, GameInfo> _Games;
        private readonly List<GameInfo> _FilteredGames;

        private readonly object _LogoLock;

        // 封面：只给“看得见”的磁贴排队，最多 6 个同时在飞，结果落磁盘缓存
        private readonly ConcurrentQueue<GameInfo> _CoverQueue;
        private readonly ConcurrentDictionary<uint, byte> _CoverQueued;
        private CancellationTokenSource _CoverCancellation;
        private int _CoverRunning;

        private string _SteamPath;
        private string _CoverLanguage;

        /// <summary>8.17.0：自有 / 家人共享的判定结果；没配 API Key 时是 Unknown，界面就不标注。</summary>
        private SAM.UI.OwnershipSnapshot _Ownership = SAM.UI.OwnershipSnapshot.Unknown;

        /// <summary>8.18.0：进度筛选（数据来自批量扫描落在本地的 library-cache.json）。</summary>
        private ProgressFilter _ProgressFilter = ProgressFilter.All;

        /// <summary>8.18.0：自有 / 共享筛选；没拿到自有集合时强制保持 All。</summary>
        private OwnerFilter _OwnerFilter = OwnerFilter.All;

        /// <summary>8.18.0：排序方式。</summary>
        private GameSort _Sort = GameSort.Name;

        /// <summary>8.23.0：是否只显示收藏的游戏。</summary>
        private bool _FavoritesOnly;

        /// <summary>8.18.0：本地的成就进度快照（AppID → 条目），扫描前为空。</summary>
        private Dictionary<uint, SAM.UI.LibraryEntry> _Progress = new();

        /// <summary>8.18.0：localconfig.vdf 里的游玩时长 / 最近启动。</summary>
        private Dictionary<uint, SAM.UI.PlayRecord> _PlayInfo = new();

        private readonly List<ToolStripMenuItem> _ProgressItems = new();
        private readonly List<ToolStripMenuItem> _OwnerItems = new();
        private readonly List<ToolStripMenuItem> _SortItems = new();
        private readonly List<SAM.UI.ChipToolStripButton> _ProgressChips = new();
        private ToolStripMenuItem _ProgressMenu;
        private ToolStripMenuItem _OwnerMenu;
        private ToolStripMenuItem _SortMenu;

        /// <summary>8.23.0：工具条上「只看收藏」的常驻 Chip。</summary>
        private SAM.UI.ChipToolStripButton _FavoriteChip;

        /// <summary>8.24.0：卡片 / 列表两个互斥视图切换 Chip。</summary>
        private SAM.UI.ChipToolStripButton _CardsViewChip;
        private SAM.UI.ChipToolStripButton _ListViewChip;

        /// <summary>8.24.0：true 为卡片磁贴，false 为紧凑列表；启动时恢复上次选择。</summary>
        private bool _CardView = SAM.UI.AppSettings.PickerCardsView;

        /// <summary>当前悬停的磁贴索引；仅用于卡片视图的轻量 hover 高亮。</summary>
        private int _HoveredIndex = -1;

        /// <summary>8.23.0：磁贴右键菜单里的收藏切换项。</summary>
        private ContextMenuStrip _PickerContextMenu;
        private ToolStripMenuItem _FavoriteMenuItem;

        /// <summary>状态栏里「共 N 款」那段，选中详情拼在它后面。</summary>
        private string _CountsText;

        private enum ProgressFilter
        {
            All,
            Pending,
            Nearly,
            Complete,
            HasStats,
            NoStats,
        }

        private enum OwnerFilter
        {
            All,
            Owned,
            Shared,
        }

        private enum GameSort
        {
            Name,
            Remaining,
            Completion,
            Recent,
            Playtime,
        }

        private SAM.UI.ThemedToolStrip _PickerFilterToolStrip;

        private readonly API.Callbacks.AppDataChanged _AppDataChangedCallback;

        public GamePicker(API.Client client)
        {
            this._Games = new();
            this._FilteredGames = new();
            this._LogoLock = new();
            this._CoverQueue = new();
            this._CoverQueued = new();
            this._CoverCancellation = new();

            this.InitializeComponent();

            // 将快速筛选与视图切换独立成第二行，避免搜索 / AppID / Chip 在窄窗口里互相挤压。
            this._PickerFilterToolStrip = new SAM.UI.ThemedToolStrip
            {
                Dock = DockStyle.Top,
                Height = 50,
            };
            this.Controls.Add(this._PickerFilterToolStrip);
            this.Controls.SetChildIndex(this._PickerToolStrip, 0);
            this.Controls.SetChildIndex(this._PickerFilterToolStrip, 1);

            // 8.25.0：卡片视图使用更宽松的封面卡片画布；封面原始比例不变。
            this._GameListView.TileSize = new Size(
                SAM.UI.Theme.Scale(this._GameListView, 258),
                SAM.UI.Theme.Scale(this._GameListView, 166));

            Bitmap blank = new(this._LogoImageList.ImageSize.Width, this._LogoImageList.ImageSize.Height);
            using (var g = Graphics.FromImage(blank))
            {
                g.Clear(Color.DimGray);
            }

            this._LogoImageList.Images.Add("Blank", blank);

            this._SteamClient = client;

            this._LanguageButton = SAM.UI.LanguageMenu.CreateToolStripButton();
            this._LanguageButton.Alignment = ToolStripItemAlignment.Right;
            this._PickerToolStrip.Items.Add(this._LanguageButton);

            this.BuildFilterMenus();
            this.BuildFilterChips();
            this.BuildFavoriteControls();
            this.BuildViewControls();

            SAM.UI.Lang.Changed += this.OnLanguageChanged;
            this.ApplyLanguage();

            this._AppDataChangedCallback = client.CreateAndRegisterCallback<API.Callbacks.AppDataChanged>();
            this._AppDataChangedCallback.OnRun += this.OnAppDataChanged;

            this._GameListView.SelectedIndexChanged += (sender, e) => this.UpdateStatus();

            this.KeyPreview = true;
            this.KeyDown += this.OnFormKeyDown;

            // 记住上次窗口位置与尺寸，恢复时校验仍在可见屏幕内。
            this.Load += (sender, e) => SAM.UI.WindowBounds.TryRestore(this, SAM.UI.AppSettings.PickerBounds);
            this.FormClosing += (sender, e) =>
            {
                SAM.UI.AppSettings.PickerBounds = SAM.UI.WindowBounds.Serialize(this);
                SAM.UI.AppSettings.Save();
            };

            // 滚动 / 改尺寸时补排队看得见的封面，不再一次性下载全部
            this._GameListView.Scroll += (sender, e) => this.PumpVisibleCovers();
            this._GameListView.Resize += (sender, e) => this.PumpVisibleCovers();
            this._GameListView.MouseMove += (sender, e) =>
            {
                int index = this._GameListView.GetItemAt(e.X, e.Y)?.Index ?? -1;
                if (index != this._HoveredIndex)
                {
                    this._HoveredIndex = index;
                    if (this._CardView) this._GameListView.Invalidate();
                }
            };
            this._GameListView.MouseLeave += (sender, e) =>
            {
                if (this._HoveredIndex != -1)
                {
                    this._HoveredIndex = -1;
                    if (this._CardView) this._GameListView.Invalidate();
                }
            };

            SAM.UI.Perf.Mark("picker:start");
            this.AddGames();
        }

        private ToolStripDropDownButton _LanguageButton;

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            this.ApplyLanguage();
        }

        /// <summary>按当前语言重写全部可见文案。</summary>
        private void ApplyLanguage()
        {
            this.Text = SAM.UI.Lang.T("app.pickerTitle", SAM.UI.Theme.TitleVersion);

            this._RefreshGamesButton.Text = SAM.UI.Lang.T("picker.refresh");
            this._AddGameButton.Text = SAM.UI.Lang.T("picker.add");
            this._AddGameTextBox.ToolTipText = SAM.UI.Lang.T("picker.tipAdd");
            this._SearchGameTextBox.ToolTipText = SAM.UI.Lang.T("picker.tipSearch");
            this._FindGamesLabel.Text = SAM.UI.Lang.T("picker.find");
            this._FilterDropDownButton.ToolTipText = SAM.UI.Lang.T("picker.gameFiltering");

            this._FilterGamesMenuItem.Text = SAM.UI.Lang.T("picker.menuGames");
            this._FilterDemosMenuItem.Text = SAM.UI.Lang.T("picker.menuDemos");
            this._FilterModsMenuItem.Text = SAM.UI.Lang.T("picker.menuMods");
            this._FilterJunkMenuItem.Text = SAM.UI.Lang.T("picker.menuJunk");

            if (this._ProgressMenu != null)
            {
                this._ProgressMenu.Text = SAM.UI.Lang.T("picker.progress");
                this._OwnerMenu.Text = SAM.UI.Lang.T("picker.owner");
                this._SortMenu.Text = SAM.UI.Lang.T("picker.sort");

                foreach (ToolStripMenuItem item in this._ProgressItems)
                {
                    item.Text = ProgressText((ProgressFilter)item.Tag);
                }

                foreach (ToolStripMenuItem item in this._OwnerItems)
                {
                    item.Text = OwnerText((OwnerFilter)item.Tag);
                }

                foreach (ToolStripMenuItem item in this._SortItems)
                {
                    item.Text = SortText((GameSort)item.Tag);
                }

                foreach (var chip in this._ProgressChips)
                {
                    chip.Text = ProgressText((ProgressFilter)chip.Tag);
                }

                if (this._FavoriteChip != null)
                {
                    this._FavoriteChip.Text = SAM.UI.Lang.T("picker.favoriteOnly");
                }

                if (this._CardsViewChip != null)
                {
                    this._CardsViewChip.Text = SAM.UI.Lang.T("picker.viewCards");
                    this._ListViewChip.Text = SAM.UI.Lang.T("picker.viewList");
                }

                if (this._GameListView.Columns.Count >= 4)
                {
                    this._GameListView.Columns[0].Text = SAM.UI.Lang.T("picker.colGame");
                    this._GameListView.Columns[1].Text = SAM.UI.Lang.T("picker.colProgress");
                    this._GameListView.Columns[2].Text = SAM.UI.Lang.T("picker.colPlaytime");
                    this._GameListView.Columns[3].Text = SAM.UI.Lang.T("picker.colRecent");
                }
            }

            SAM.UI.LanguageMenu.Refresh(this._LanguageButton);
            this.UpdateStatus();
        }

        /// <summary>8.18.0：在原有「显示类型」菜单下面接三段——进度 / 归属 / 排序。</summary>
        private void BuildFilterMenus()
        {
            var dropdown = this._FilterDropDownButton;
            dropdown.DropDownItems.Add(new ToolStripSeparator());

            this._ProgressMenu = new ToolStripMenuItem();
            foreach (ProgressFilter value in Enum.GetValues<ProgressFilter>())
            {
                var item = new ToolStripMenuItem { Tag = value };
                item.Click += (sender, e) => this.SetProgressFilter((ProgressFilter)((ToolStripMenuItem)sender).Tag);
                this._ProgressItems.Add(item);
                this._ProgressMenu.DropDownItems.Add(item);
            }

            dropdown.DropDownItems.Add(this._ProgressMenu);

            this._OwnerMenu = new ToolStripMenuItem();
            foreach (OwnerFilter value in Enum.GetValues<OwnerFilter>())
            {
                var item = new ToolStripMenuItem { Tag = value };
                item.Click += (sender, e) => this.SetOwnerFilter((OwnerFilter)((ToolStripMenuItem)sender).Tag);
                this._OwnerItems.Add(item);
                this._OwnerMenu.DropDownItems.Add(item);
            }

            dropdown.DropDownItems.Add(this._OwnerMenu);

            this._SortMenu = new ToolStripMenuItem();
            foreach (GameSort value in Enum.GetValues<GameSort>())
            {
                var item = new ToolStripMenuItem { Tag = value };
                item.Click += (sender, e) => this.SetSort((GameSort)((ToolStripMenuItem)sender).Tag);
                this._SortItems.Add(item);
                this._SortMenu.DropDownItems.Add(item);
            }

            dropdown.DropDownItems.Add(this._SortMenu);

            this.SyncMenuChecks();
        }

        /// <summary>最常用的三个进度筛选做成常驻 Chip，直接摆在工具条上；其余筛选项仍在下拉菜单里。</summary>
        private void BuildFilterChips()
        {
            this.AddProgressChip(ProgressFilter.All, "picker.progressAll");
            this.AddProgressChip(ProgressFilter.Pending, "picker.progressPending");
            this.AddProgressChip(ProgressFilter.Complete, "picker.progressComplete");
        }

        private void AddProgressChip(ProgressFilter value, string textKey)
        {
            var chip = new SAM.UI.ChipToolStripButton
            {
                Tag = value,
                Text = SAM.UI.Lang.T(textKey),
                AutoSize = false,
                Size = new Size(86, 32),
                Checked = false,
            };
            chip.Click += (sender, e) => this.SetProgressFilter(value);

            this._ProgressChips.Add(chip);
            this._PickerFilterToolStrip.Items.Add(chip);
        }

        /// <summary>8.23.0：收藏 Chip（只看收藏）+ 磁贴右键收藏菜单。</summary>
        private void BuildFavoriteControls()
        {
            this._FavoriteChip = new SAM.UI.ChipToolStripButton
            {
                Text = SAM.UI.Lang.T("picker.favoriteOnly"),
                AutoSize = false,
                Size = new Size(116, 32),
                Checked = false,
            };
            this._FavoriteChip.Click += (sender, e) => this.ToggleFavoritesOnly();

            this._PickerFilterToolStrip.Items.Add(this._FavoriteChip);

            this._FavoriteMenuItem = new ToolStripMenuItem();
            this._FavoriteMenuItem.Click += (sender, e) => this.ToggleSelectedFavorite();

            this._PickerContextMenu = new ContextMenuStrip();
            this._PickerContextMenu.Items.Add(this._FavoriteMenuItem);
            this._PickerContextMenu.Opening += (sender, e) => this.RefreshContextMenu();
            this._GameListView.ContextMenuStrip = this._PickerContextMenu;
        }

        /// <summary>8.24.0：卡片 / 列表视图两个互斥切换 Chip。</summary>
        private void BuildViewControls()
        {
            // OwnerDraw 下自绘深色列头；系统默认列头在深色主题下是白底，刺眼。
            this._GameListView.DrawColumnHeader += this.OnDrawPickerColumnHeader;
            this._GameListView.Resize += (sender, e) => this.FillLastColumn();

            this._CardsViewChip = new SAM.UI.ChipToolStripButton
            {
                Text = SAM.UI.Lang.T("picker.viewCards"),
                AutoSize = false,
                Size = new Size(72, 32),
                Checked = this._CardView,
            };
            this._CardsViewChip.Click += (sender, e) => this.SetCardView(true);

            this._ListViewChip = new SAM.UI.ChipToolStripButton
            {
                Text = SAM.UI.Lang.T("picker.viewList"),
                AutoSize = false,
                Size = new Size(72, 32),
                Checked = !this._CardView,
            };
            this._ListViewChip.Click += (sender, e) => this.SetCardView(false);

            this._PickerFilterToolStrip.Items.Add(new ToolStripSeparator
            {
                Margin = new Padding(8, 12, 8, 12),
            });
            this._PickerFilterToolStrip.Items.Add(this._CardsViewChip);
            this._PickerFilterToolStrip.Items.Add(this._ListViewChip);

            this.EnsureDetailsColumns();
            this.ApplyViewMode();
        }

        /// <summary>列表视图的列只建一次；标题文案在语言切换时刷新。</summary>
        private void EnsureDetailsColumns()
        {
            if (this._GameListView.Columns.Count > 0)
            {
                return;
            }

            this._GameListView.Columns.Add("colGame", SAM.UI.Lang.T("picker.colGame"), 320);
            this._GameListView.Columns.Add("colProgress", SAM.UI.Lang.T("picker.colProgress"), 180);
            this._GameListView.Columns.Add("colPlaytime", SAM.UI.Lang.T("picker.colPlaytime"), 120);
            this._GameListView.Columns.Add("colRecent", SAM.UI.Lang.T("picker.colRecent"), 120);
        }

        /// <summary>按当前视图模式应用 ListView 外观，同步两个 Chip 的勾选态。</summary>
        private void ApplyViewMode()
        {
            this._GameListView.View = this._CardView ? View.Tile : View.Details;
            // 列表是纯文字表格：横胶囊封面不适合做小图标，摘 SmallImageList 压成行高；卡片再挂回。
            this._GameListView.SmallImageList = this._CardView ? this._LogoImageList : null;
            this._GameListView.FullRowSelect = !this._CardView;
            this._CardsViewChip.Checked = this._CardView;
            this._ListViewChip.Checked = !this._CardView;
            this.FillLastColumn();
            this._GameListView.Invalidate();
            this.PumpVisibleCovers();
        }

        /// <summary>列表视图把末列拉到视口右缘，避免右侧露出未覆盖的空白区。</summary>
        private void FillLastColumn()
        {
            var cols = this._GameListView.Columns;
            if (this._CardView || cols.Count == 0)
            {
                return;
            }

            int fixedWidth = 0;
            for (int i = 0; i < cols.Count - 1; i++)
            {
                fixedWidth += cols[i].Width;
            }

            cols[cols.Count - 1].Width = Math.Max(120, this._GameListView.ClientRectangle.Width - fixedWidth);
        }

        private void SetCardView(bool cards)
        {
            if (this._CardView == cards)
            {
                return;
            }

            this._CardView = cards;
            SAM.UI.AppSettings.PickerCardsView = cards;
            SAM.UI.AppSettings.Save();
            this.ApplyViewMode();
        }

        /// <summary>列表视图列头：深底 + 弱化文字 + 底部细分隔线，与整体深色主题一致。</summary>
        private void OnDrawPickerColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            if (e.Graphics == null)
            {
                return;
            }

            using (var bg = new SolidBrush(SAM.UI.Theme.Surface))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            using (var line = new Pen(SAM.UI.Theme.Border))
            {
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }

            var format = new StringFormat
            {
                LineAlignment = StringAlignment.Center,
                Alignment = e.Header.TextAlign == HorizontalAlignment.Right ? StringAlignment.Far : StringAlignment.Near,
            };

            var textBounds = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
            using (var brush = new SolidBrush(SAM.UI.Theme.TextMuted))
            {
                e.Graphics.DrawString(e.Header.Text, SAM.UI.Theme.FontSmall, brush, textBounds, format);
            }
        }

        /// <summary>Ctrl+F 聚焦搜索框；Esc 清空搜索（与管理器一致）。</summary>
        private void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control == true && e.KeyCode == Keys.F)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                this._SearchGameTextBox.Focus();
                this._SearchGameTextBox.SelectAll();
                return;
            }

            if (e.KeyCode == Keys.Escape && string.IsNullOrEmpty(this._SearchGameTextBox.Text) == false)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                this._SearchGameTextBox.Clear();
                this.RefreshGames();
            }
        }

        /// <summary>当前选中的游戏；没选中返回 null。</summary>
        private GameInfo SelectedGame()        {
            int index = this._GameListView.SelectedIndices.Count > 0 ? this._GameListView.SelectedIndices[0] : -1;
            if (index < 0 || index >= this._FilteredGames.Count)
            {
                return null;
            }

            return this._FilteredGames[index];
        }

        /// <summary>切换「只看收藏」筛选。</summary>
        private void ToggleFavoritesOnly()
        {
            this._FavoritesOnly = !this._FavoritesOnly;
            this._FavoriteChip.Checked = this._FavoritesOnly;
            this.RefreshGames();
            this._SearchGameTextBox.Focus();
        }

        /// <summary>切换当前选中游戏的收藏状态，持久化后刷新列表。</summary>
        private void ToggleSelectedFavorite()
        {
            GameInfo info = this.SelectedGame();
            if (info == null)
            {
                return;
            }

            bool on = !info.Favorite;
            if (SAM.UI.AppSettings.SetFavorite(info.Id, on) == true)
            {
                info.Favorite = on;
                SAM.UI.AppSettings.Save();
                this.RefreshGames();
            }
        }

        /// <summary>右键菜单打开前按当前选中项刷新文案与勾选。</summary>
        private void RefreshContextMenu()
        {
            GameInfo info = this.SelectedGame();
            this._FavoriteMenuItem.Enabled = info != null;
            if (info == null)
            {
                return;
            }

            this._FavoriteMenuItem.Checked = info.Favorite;
            this._FavoriteMenuItem.Text = info.Favorite
                ? SAM.UI.Lang.T("picker.favoriteOff")
                : SAM.UI.Lang.T("picker.favoriteOn");
        }

        private static string ProgressText(ProgressFilter value) => value switch
        {
            ProgressFilter.Pending => SAM.UI.Lang.T("picker.progressPending"),
            ProgressFilter.Nearly => SAM.UI.Lang.T("picker.progressNearly"),
            ProgressFilter.Complete => SAM.UI.Lang.T("picker.progressComplete"),
            ProgressFilter.HasStats => SAM.UI.Lang.T("picker.progressHasStats"),
            ProgressFilter.NoStats => SAM.UI.Lang.T("picker.progressNoStats"),
            _ => SAM.UI.Lang.T("picker.progressAll"),
        };

        private static string OwnerText(OwnerFilter value) => value switch
        {
            OwnerFilter.Owned => SAM.UI.Lang.T("picker.ownerOwned"),
            OwnerFilter.Shared => SAM.UI.Lang.T("picker.ownerShared"),
            _ => SAM.UI.Lang.T("picker.ownerAll"),
        };

        private static string SortText(GameSort value) => value switch
        {
            GameSort.Remaining => SAM.UI.Lang.T("picker.sortRemaining"),
            GameSort.Completion => SAM.UI.Lang.T("picker.sortCompletion"),
            GameSort.Recent => SAM.UI.Lang.T("picker.sortRecent"),
            GameSort.Playtime => SAM.UI.Lang.T("picker.sortPlaytime"),
            _ => SAM.UI.Lang.T("picker.sortName"),
        };

        private void SyncMenuChecks()
        {
            foreach (ToolStripMenuItem item in this._ProgressItems)
            {
                item.Checked = (ProgressFilter)item.Tag == this._ProgressFilter;
            }

            foreach (ToolStripMenuItem item in this._OwnerItems)
            {
                item.Checked = (OwnerFilter)item.Tag == this._OwnerFilter;
                item.Enabled = this._Ownership.Known == true;
            }

            foreach (ToolStripMenuItem item in this._SortItems)
            {
                item.Checked = (GameSort)item.Tag == this._Sort;
            }

            foreach (var chip in this._ProgressChips)
            {
                chip.Checked = (ProgressFilter)chip.Tag == this._ProgressFilter;
            }
        }

        private void SetProgressFilter(ProgressFilter value)
        {
            this._ProgressFilter = value;
            this.SyncMenuChecks();
            this.RefreshGames();
            this._SearchGameTextBox.Focus();
        }

        private void SetOwnerFilter(OwnerFilter value)
        {
            // 没有自有集合时不允许按归属筛：否则「我的」会把整库都算进来，等于骗人。
            this._OwnerFilter = this._Ownership.Known == true ? value : OwnerFilter.All;
            this.SyncMenuChecks();
            this.RefreshGames();
            this._SearchGameTextBox.Focus();
        }

        private void SetSort(GameSort value)
        {
            this._Sort = value;
            this.SyncMenuChecks();
            this.RefreshGames();
            this._SearchGameTextBox.Focus();
        }

        private void OnAppDataChanged(APITypes.AppDataChanged param)
        {
            if (param.Result == false)
            {
                return;
            }

            if (this._Games.TryGetValue(param.Id, out var game) == false)
            {
                return;
            }

            game.Name = this._SteamClient.SteamApps001.GetAppData(game.Id, "name");
        }

        private void SetStatus(string text)
        {
            if (this.IsDisposed == true)
            {
                return;
            }

            if (this.InvokeRequired == true)
            {
                this.BeginInvoke((Action)(() => this._PickerStatusLabel.Text = text));
                return;
            }

            this._PickerStatusLabel.Text = text;
        }

        /// <summary>
        /// 列表来源改为本地 appcache\stats\UserGameStatsSchema_&lt;appId&gt;.bin：
        /// 只有带成就定义的游戏才列出来（其余游戏打开了也读不到成就），
        /// 顺带把 STORE 名字从 Steam 本机缓存取，整份列表通常 0.3 秒内出完，
        /// 不再依赖 gib.me/sam/games.xml 那个经常 20 秒以上、还会失联的远端列表。
        /// 本地一款都扫不到时才回落到远端列表。
        /// </summary>
        private void DoDownloadList(object sender, DoWorkEventArgs e)
        {
            var pairs = new List<KeyValuePair<uint, string>>();

            string steamPath = null;
            try
            {
                steamPath = API.Steam.GetInstallPath();
            }
            catch (Exception)
            {
                // Steam 路径读不到就走远端回落
            }

            this._SteamPath = steamPath;

            if (string.IsNullOrEmpty(steamPath) == false)
            {
                // 8.17.0：先拿一次自有集合（本地缓存命中就不联网），用来标注哪些是家人共享。
                try
                {
                    this._Ownership = SAM.UI.SteamOwnership.Load(this._SteamClient.SteamUser.GetSteamId(), false);
                }
                catch (Exception)
                {
                    this._Ownership = SAM.UI.OwnershipSnapshot.Unknown;
                }

                // 8.18.0：成就进度（批量扫描落在本地的快照）+ 游玩时长（localconfig.vdf），
                // 纯本地读取：快照缺失就当作「进度未知」，筛选菜单会给出提示。
                try
                {
                    this._Progress = SAM.UI.ScanCache.Load();
                }
                catch (Exception)
                {
                    this._Progress = new Dictionary<uint, SAM.UI.LibraryEntry>();
                }

                try
                {
                    this._PlayInfo = SAM.UI.SteamPlayInfo.Load(steamPath);
                }
                catch (Exception)
                {
                    this._PlayInfo = new Dictionary<uint, SAM.UI.PlayRecord>();
                }

                // 真实库名单：appcache\librarycache + localconfig + 已安装 + 有成就定义的
                var ids = SAM.UI.SteamLibrary.GetCandidateAppIds(steamPath);

                if (ids.Count > 0)
                {
                    this.SetStatus(SAM.UI.Lang.T("picker.statusChecking"));
                }

                foreach (uint appId in ids)
                {
                    try
                    {
                        if (this.OwnsGame(appId) == false)
                        {
                            continue;
                        }
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    if (this.IsGameType(appId) == false)
                    {
                        continue;
                    }

                    pairs.Add(new(appId, "normal"));
                }
            }

            e.Result = pairs;
        }

        private void OnDownloadList(object sender, RunWorkerCompletedEventArgs e)
        {
            var pairs = e.Error == null && e.Cancelled == false
                ? e.Result as List<KeyValuePair<uint, string>>
                : null;

            if (pairs == null || pairs.Count == 0)
            {
                // 本地缓存里没有可用游戏：才回落到远端列表（老路径，慢但兜底）
                this.SetStatus(SAM.UI.Lang.T("picker.statusDownloading"));
                try
                {
                    pairs = this.DownloadRemoteGameList();
                }
                catch (Exception)
                {
                    pairs = null;
                }
            }

            if (pairs != null)
            {
                foreach (var kv in pairs)
                {
                    this.AddGame(kv.Key, kv.Value);
                }
            }

            try
            {
            this.RefreshGames();
            }
            catch (Exception exception)
            {
                SAM.UI.Perf.Mark($"picker:refresh-error {exception.GetType().Name} {exception.Message}");
            }

            // 自有集合是这一轮才拿到的：把「我的 / 家人共享」两项的可用状态刷一下。
            this.SyncMenuChecks();
            this._RefreshGamesButton.Enabled = true;

            if (this._Games.Count == 0)
            {
                this.SetStatus(SAM.UI.Lang.T("picker.statusNoGames"));
            }

            SAM.UI.Perf.Mark($"picker:list-ready games={this._Games.Count}");
        }

        private List<KeyValuePair<uint, string>> DownloadRemoteGameList()
        {
            using var http = new System.Net.Http.HttpClient();
            http.Timeout = TimeSpan.FromSeconds(15);
            var bytes = http.GetByteArrayAsync(new Uri("https://gib.me/sam/games.xml")).GetAwaiter().GetResult();

            var pairs = new List<KeyValuePair<uint, string>>();
            using var stream = new MemoryStream(bytes, false);
            XPathDocument document = new(stream);
            var navigator = document.CreateNavigator();
            var nodes = navigator.Select("/games/game");
            while (nodes.MoveNext() == true)
            {
                string type = nodes.Current.GetAttribute("type", "");
                if (string.IsNullOrEmpty(type) == true)
                {
                    type = "normal";
                }

                pairs.Add(new((uint)nodes.Current.ValueAsLong, type));
            }

            return pairs;
        }

        private void RefreshGames()
        {
            var nameSearch = this._SearchGameTextBox.Text.Length > 0
                ? this._SearchGameTextBox.Text
                : null;

            var wantNormals = this._FilterGamesMenuItem.Checked == true;
            var wantDemos = this._FilterDemosMenuItem.Checked == true;
            var wantMods = this._FilterModsMenuItem.Checked == true;
            var wantJunk = this._FilterJunkMenuItem.Checked == true;

            this._FilteredGames.Clear();
            foreach (var info in this._Games.Values)
            {
                if (nameSearch != null &&
                    info.Name.IndexOf(nameSearch, StringComparison.OrdinalIgnoreCase) < 0 &&
                    info.Id.ToString(CultureInfo.InvariantCulture).IndexOf(nameSearch, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                bool wanted = info.Type switch
                {
                    "normal" => wantNormals,
                    "demo" => wantDemos,
                    "mod" => wantMods,
                    "junk" => wantJunk,
                    _ => true,
                };
                if (wanted == false)
                {
                    continue;
                }

                if (this.PassesProgress(info) == false)
                {
                    continue;
                }

                if (this._FavoritesOnly && info.Favorite == false)
                {
                    continue;
                }

                this._FilteredGames.Add(info);
            }

            this.SortGames();

            this._GameListView.VirtualListSize = this._FilteredGames.Count;
            this.UpdateStatus();

            if (this._GameListView.Items.Count > 0)
            {
                this._GameListView.Items[0].Selected = true;
                this._GameListView.Select();
            }

            this.PumpVisibleCovers();
        }

        /// <summary>8.18.0：进度 / 归属两道筛选。</summary>
        private bool PassesProgress(GameInfo info)
        {
            bool hasStats = info.HasStats == true;
            bool complete = hasStats == true && info.Total > 0 && info.Unlocked >= info.Total;

            bool ok = this._ProgressFilter switch
            {
                ProgressFilter.Pending => hasStats == true && complete == false,
                ProgressFilter.Nearly => hasStats == true && complete == false && info.Remaining >= 1 && info.Remaining <= 3,
                ProgressFilter.Complete => complete == true,
                ProgressFilter.HasStats => hasStats == true,
                ProgressFilter.NoStats => hasStats == false,
                _ => true,
            };

            if (ok == false)
            {
                return false;
            }

            return this._OwnerFilter switch
            {
                OwnerFilter.Owned => info.Shared == false,
                OwnerFilter.Shared => info.Shared == true,
                _ => true,
            };
        }

        /// <summary>8.18.0：排序。进度/时间未知的条目一律沉到最后，用名字兜底；8.23.0：收藏始终置顶。</summary>
        private void SortGames()
        {
            Comparison<GameInfo> byName = (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);

            Comparison<GameInfo> inner = this._Sort switch
            {
                GameSort.Remaining => (a, b) =>
                {
                    if (a.Remaining != b.Remaining)
                    {
                        return a.Remaining.CompareTo(b.Remaining);
                    }

                    return byName(a, b);
                },
                GameSort.Completion => (a, b) =>
                {
                    if (a.Completion != b.Completion)
                    {
                        return b.Completion.CompareTo(a.Completion);
                    }

                    return byName(a, b);
                },
                GameSort.Recent => (a, b) =>
                {
                    if (a.LastPlayed != b.LastPlayed)
                    {
                        return b.LastPlayed.CompareTo(a.LastPlayed);
                    }

                    return byName(a, b);
                },
                GameSort.Playtime => (a, b) =>
                {
                    if (a.PlayMinutes != b.PlayMinutes)
                    {
                        return b.PlayMinutes.CompareTo(a.PlayMinutes);
                    }

                    return byName(a, b);
                },
                _ => byName,
            };

            this._FilteredGames.Sort((a, b) =>
            {
                if (a.Favorite != b.Favorite)
                {
                    return a.Favorite ? -1 : 1;
                }

                return inner(a, b);
            });
        }

        /// <summary>8.18.0：状态栏 = 「共 N 款（其中共享 M 款）」+ 选中这行的进度/时长。</summary>
        private void UpdateStatus()
        {
            string counts = this._Ownership.Known == true
                ? SAM.UI.Lang.T("picker.statusDisplayingShared", this._GameListView.Items.Count, this._Games.Count, SharedCount())
                : SAM.UI.Lang.T("picker.statusDisplaying", this._GameListView.Items.Count, this._Games.Count);

            if (this._Progress.Count == 0 && this._Games.Count > 0)
            {
                counts += "  ·  " + SAM.UI.Lang.T("picker.hintNoProgress");
            }

            this._CountsText = counts;

            string selected = this.SelectedInfo();
            this._PickerStatusLabel.Text = selected == null ? counts : counts + "  ·  " + selected;
        }

        /// <summary>选中那款的进度与游玩时长；没选中返回 null。</summary>
        private string SelectedInfo()
        {
            int index = this._GameListView.SelectedIndices.Count > 0 ? this._GameListView.SelectedIndices[0] : -1;
            if (index < 0 || index >= this._FilteredGames.Count)
            {
                return null;
            }

            GameInfo info = this._FilteredGames[index];
            var parts = new List<string>();

            if (info.Total > 0)
            {
                parts.Add(SAM.UI.Lang.T(
                    "picker.selectedProgress",
                    info.Unlocked,
                    info.Total,
                    (int)Math.Round(100.0 * info.Unlocked / info.Total)));
            }
            else
            {
                parts.Add(SAM.UI.Lang.T("picker.selectedUnknown"));
            }

            if (info.PlayMinutes > 0)
            {
                parts.Add(SAM.UI.Lang.T("picker.selectedPlayed", (info.PlayMinutes / 60.0).ToString("0.#", CultureInfo.CurrentCulture)));
            }

            if (info.LastPlayed > 0)
            {
                try
                {
                    parts.Add(SAM.UI.Lang.T(
                        "picker.selectedRecent",
                        DateTimeOffset.FromUnixTimeSeconds(info.LastPlayed).ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.CurrentCulture)));
                }
                catch (ArgumentOutOfRangeException)
                {
                }
            }

            if (info.Shared == true)
            {
                parts.Add(SAM.UI.Lang.T("picker.selectedShared"));
            }

            return info.Name + " — " + string.Join(" · ", parts);
        }

        private void OnGameListViewRetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
        {
            var info = this._FilteredGames[e.ItemIndex];
            e.Item = info.Item = new()
            {
                ImageIndex = info.ImageIndex,
            };

            if (this._CardView)
            {
                e.Item.Text = this.RowText(info);
                return;
            }

            e.Item.Text = this.ListTitleText(info);
            e.Item.SubItems.Add(this.ListProgressText(info));
            e.Item.SubItems.Add(this.ListPlaytimeText(info));
            e.Item.SubItems.Add(this.ListRecentText(info));
        }

        private string ListTitleText(GameInfo info)
        {
            string text = info.Favorite ? "★ " + info.Name : info.Name;

            if (info.Shared == true)
            {
                text = SAM.UI.Lang.T("owned.tagFmt", text);
            }

            return text;
        }

        private string ListProgressText(GameInfo info)
        {
            if (info.Total > 0)
            {
                int percent = (int)Math.Round(100.0 * info.Unlocked / info.Total);
                return SAM.UI.Lang.T("picker.selectedProgress", info.Unlocked, info.Total, percent);
            }

            return SAM.UI.Lang.T("picker.selectedUnknown");
        }

        private string ListPlaytimeText(GameInfo info)
        {
            return info.PlayMinutes > 0
                ? SAM.UI.Lang.T("picker.selectedPlayed", (info.PlayMinutes / 60.0).ToString("0.#", CultureInfo.CurrentCulture))
                : "—";
        }

        private string ListRecentText(GameInfo info)
        {
            if (info.LastPlayed > 0)
            {
                try
                {
                    return DateTimeOffset.FromUnixTimeSeconds(info.LastPlayed).ToLocalTime()
                        .ToString("yyyy-MM-dd", CultureInfo.CurrentCulture);
                }
                catch (ArgumentOutOfRangeException)
                {
                }
            }

            return "—";
        }

        /// <summary>8.18.0：磁贴文字。「差 N」只在「就差一点」视图里加，平时保持名字干净。</summary>
        private string RowText(GameInfo info)
        {
            string text = info.Favorite ? "★ " + info.Name : info.Name;

            if (this._ProgressFilter == ProgressFilter.Nearly && info.Total > 0)
            {
                text = SAM.UI.Lang.T("picker.rowRemaining", text, info.Remaining);
            }

            // 已知进度时在标题后挂完成度，列表里不用点开就看得出哪款接近完美。
            if (info.Total > 0)
            {
                int percent = (int)Math.Round(100.0 * info.Unlocked / info.Total);
                text = $"{text}  ·  {percent}% ({info.Unlocked}/{info.Total})";
            }

            if (info.Shared == true)
            {
                text = SAM.UI.Lang.T("owned.tagFmt", text);
            }

            return text;
        }

        private void OnGameListViewSearchForVirtualItem(object sender, SearchForVirtualItemEventArgs e)
        {
            if (e.Direction != SearchDirectionHint.Down || e.IsTextSearch == false)
            {
                return;
            }

            var count = this._FilteredGames.Count;
            if (count < 2)
            {
                return;
            }

            var text = e.Text;
            int startIndex = e.StartIndex;

            Predicate<GameInfo> predicate;
            /*if (e.IsPrefixSearch == true)*/
            {
                predicate = gi => gi.Name != null && gi.Name.StartsWith(text, StringComparison.CurrentCultureIgnoreCase);
            }
            /*else
            {
                predicate = gi => gi.Name != null && string.Compare(gi.Name, text, StringComparison.CurrentCultureIgnoreCase) == 0;
            }*/

            int index;
            if (e.StartIndex >= count)
            {
                // starting from the last item in the list
                index = this._FilteredGames.FindIndex(0, startIndex - 1, predicate);
            }
            else if (startIndex <= 0)
            {
                // starting from the first item in the list
                index = this._FilteredGames.FindIndex(0, count, predicate);
            }
            else
            {
                index = this._FilteredGames.FindIndex(startIndex, count - startIndex, predicate);
                if (index < 0)
                {
                    index = this._FilteredGames.FindIndex(0, startIndex - 1, predicate);
                }
            }

            e.Index = index < 0 ? -1 : index;
        }

        /// <summary>只给看得见的磁贴排队取封面；已在队列里的会去重。</summary>
        private void EnsureCover(GameInfo info)
        {
            if (info.ImageIndex > 0)
            {
                return;
            }

            // 8.16.0 内存上限：一张封面在 ImageList 里约占 38 KB，滚很久也不让它无限涨。
            if (this._LogoImageList.Images.Count >= MaxCovers)
            {
                return;
            }

            if (this._CoverQueued.TryAdd(info.Id, 0) == false)
            {
                return;
            }

            this._CoverQueue.Enqueue(info);
            this.PumpCoverQueue();
        }

        private void PumpCoverQueue()
        {
            while (Volatile.Read(ref this._CoverRunning) < SAM.UI.ImageCache.MaxParallel &&
                   this._CoverQueue.TryDequeue(out var info) == true)
            {
                Interlocked.Increment(ref this._CoverRunning);

                var token = this._CoverCancellation.Token;
                var urls = this.GetGameImageUrls(info.Id);
                var localArt = SAM.UI.SteamLibrary.FindLocalArt(this._SteamPath, info.Id);

                SAM.UI.Perf.Mark("cover:start-task");

                // 用专用线程取图：SAM 进程装过 steamclient.dll 之后，线程池上的异步网络
                // 完成回调会被一直挂着不回，专用线程 + 同步下载才稳定。
                var coverThread = new System.Threading.Thread(() =>
                {
                    SAM.UI.Perf.Mark("cover:task-enter");
                    System.Drawing.Image image = null;
                    try
                    {
                        image = SAM.UI.ImageCache.GetCover(info.Id, localArt, urls, token);
                    }
                    catch (OperationCanceledException)
                    {
                        // 换列表 / 关窗口，直接丢弃
                    }
                    catch (Exception)
                    {
                        // 单张封面失败不影响其他磁贴
                    }
                    finally
                    {
                        Interlocked.Decrement(ref this._CoverRunning);
                    }

                    if (this.IsDisposed == true || this.Disposing == true)
                    {
                        image?.Dispose();
                        return;
                    }

                    try
                    {
                        this.BeginInvoke((Action)(() => this.ApplyCover(info, image)));
                    }
                    catch (Exception)
                    {
                        image?.Dispose();
                    }
                })
                {
                    IsBackground = true,
                    Name = "SAM cover"
                };

                coverThread.Start();
            }

            this.UpdateCoverStatus();
        }

        private void ApplyCover(GameInfo info, System.Drawing.Image image)
        {
            this._CoverQueued.TryRemove(info.Id, out var _unused);

            if (image != null && this._Games.ContainsKey(info.Id) == true)
            {
                int imageIndex = this._LogoImageList.Images.Count;
                this._LogoImageList.Images.Add(image);
                info.ImageIndex = imageIndex;
                if (info.Item != null)
                {
                    info.Item.ImageIndex = imageIndex;
                }

                this._GameListView.Invalidate();
            }

            if (this._CoverQueue.Count == 0 && Volatile.Read(ref this._CoverRunning) == 0)
            {
                SAM.UI.Perf.Mark($"picker:covers-idle covers={this._LogoImageList.Images.Count - 1}");
            }

            this.PumpCoverQueue();
            this.PumpVisibleCovers();
        }

        /// <summary>把当前视口里的磁贴排进封面队列（滚动、改尺寸、刷新后都会调）。</summary>
        private void PumpVisibleCovers()
        {
            if (this._FilteredGames.Count == 0)
            {
                return;
            }

            // VirtualMode 下 TopItem 会抛 InvalidOperationException，直接问 Win32 要第一个可见项
            int start = 0;
            try
            {
                start = (int)SendMessage(this._GameListView.Handle, LvmGetTopIndex, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception)
            {
                start = 0;
            }

            if (start < 0)
            {
                start = 0;
            }

            var client = this._GameListView.ClientRectangle;
            int tileWidth = Math.Max(1, this._GameListView.TileSize.Width);
            int tileHeight = Math.Max(1, this._GameListView.TileSize.Height);
            int columns = Math.Max(1, client.Width / tileWidth);
            int rows = (client.Height / tileHeight) + 2;
            int end = Math.Min(this._FilteredGames.Count, start + (columns * rows));

            for (int i = start; i < end; i++)
            {
                this.EnsureCover(this._FilteredGames[i]);
            }
        }

        private void UpdateCoverStatus()
        {
            int pending = this._CoverQueue.Count + Volatile.Read(ref this._CoverRunning);
            if (pending <= 0)
            {
                this._DownloadStatusLabel.Visible = false;
                return;
            }

            this._DownloadStatusLabel.Text = SAM.UI.Lang.T("picker.statusDownloadingIcons", pending);
            this._DownloadStatusLabel.Visible = true;
        }

        /// <summary>
        /// 候选封面地址，按“最可能成功 + 体积最小”排序：
        /// 1. 商店 231×87 小胶囊（和 184×69 磁贴同比例，单张 10~20 KB，直连 CDN 最快）
        /// 2. 本地 appdata 里的本地化 small_capsule
        /// 3. appdata 里的英文 small_capsule
        /// 4. 社区 logo 图
        /// 5. 商店 header（460×215，兜底但偏大）
        /// </summary>
        private string[] GetGameImageUrls(uint id)
        {
            var urls = new List<string>(5)
            {
                _($"https://cdn.cloudflare.steamstatic.com/steam/apps/{id}/capsule_231x87.jpg"),
            };

            string language = this._CoverLanguage;
            if (string.IsNullOrEmpty(language) == true)
            {
                try
                {
                    language = this._CoverLanguage = this._SteamClient.SteamApps008.GetCurrentGameLanguage();
                }
                catch (Exception)
                {
                    language = "english";
                }
            }

            string candidate = this._SteamClient.SteamApps001.GetAppData(id, _($"small_capsule/{language}"));
            if (string.IsNullOrEmpty(candidate) == false)
            {
                urls.Add(_($"https://shared.cloudflare.steamstatic.com/store_item_assets/steam/apps/{id}/{candidate}"));
            }

            if (language != "english")
            {
                candidate = this._SteamClient.SteamApps001.GetAppData(id, "small_capsule/english");
                if (string.IsNullOrEmpty(candidate) == false)
                {
                    urls.Add(_($"https://shared.cloudflare.steamstatic.com/store_item_assets/steam/apps/{id}/{candidate}"));
                }
            }

            candidate = this._SteamClient.SteamApps001.GetAppData(id, "logo");
            if (string.IsNullOrEmpty(candidate) == false)
            {
                urls.Add(_($"https://cdn.steamstatic.com/steamcommunity/public/images/apps/{id}/{candidate}.jpg"));
            }

            urls.Add(_($"https://cdn.cloudflare.steamstatic.com/steam/apps/{id}/header.jpg"));

            return urls.ToArray();
        }

        /// <summary>
        /// 只要游戏本体（含 beta 分支、应用程序），过滤掉 DLC / 原声集 / 工具 / 试玩等内容，
        /// 让列表口径贴近 Steam 客户端的「所有游戏」。
        /// </summary>
        private bool IsGameType(uint appId)
        {
            string type;

            try
            {
                type = this._SteamClient.SteamApps001.GetAppData(appId, "type");
            }
            catch (Exception)
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(type) == true)
            {
                return true;
            }

            return type.Equals("game", StringComparison.OrdinalIgnoreCase) == true ||
                   type.Equals("beta", StringComparison.OrdinalIgnoreCase) == true ||
                   type.Equals("application", StringComparison.OrdinalIgnoreCase) == true;
        }

        private bool OwnsGame(uint id)
        {
            return this._SteamClient.SteamApps008.IsSubscribedApp(id);
        }

        /// <summary>列表里家人共享的款数（只影响状态栏文案）。</summary>
        private int SharedCount()
        {
            int shared = 0;
            foreach (GameInfo info in this._Games.Values)
            {
                if (info.Shared == true)
                {
                    shared++;
                }
            }

            return shared;
        }

        private void AddGame(uint id, string type)
        {
            if (this._Games.ContainsKey(id) == true)
            {
                return;
            }

            if (this.OwnsGame(id) == false)
            {
                return;
            }

            GameInfo info = new(id, type);
            info.Name = this._SteamClient.SteamApps001.GetAppData(info.Id, "name");
            info.Shared = this._Ownership != null && this._Ownership.IsShared(id);
            info.Favorite = SAM.UI.AppSettings.IsFavorite(id);

            if (this._Progress.TryGetValue(id, out SAM.UI.LibraryEntry entry) == true)
            {
                info.Unlocked = entry.Unlocked;
                info.Total = entry.Total;
                info.HasStats = entry.HasStats;
            }

            if (this._PlayInfo.TryGetValue(id, out SAM.UI.PlayRecord play) == true)
            {
                info.PlayMinutes = play.Minutes;
                info.LastPlayed = play.LastPlayed;
            }

            this._Games.Add(id, info);
        }

        private void AddGames()
        {
            this._Games.Clear();

            // 换列表时把还没回来的封面请求全部作废，避免旧图落到新列表上
            this._CoverCancellation.Cancel();
            this._CoverCancellation.Dispose();
            this._CoverCancellation = new();
            while (this._CoverQueue.TryDequeue(out var discardedCover) == true)
            {
            }
            this._CoverQueued.Clear();

            this._RefreshGamesButton.Enabled = false;
            this._ListWorker.RunWorkerAsync();
        }

        private void OnTimer(object sender, EventArgs e)
        {
            this._CallbackTimer.Enabled = false;
            this._SteamClient.RunCallbacks(false);
            this._CallbackTimer.Enabled = true;
        }

        private void OnActivateGame(object sender, EventArgs e)
        {
            var focusedItem = (sender as MyListView)?.FocusedItem;
            var index = focusedItem != null ? focusedItem.Index : -1;
            if (index < 0 || index >= this._FilteredGames.Count)
            {
                return;
            }

            var info = this._FilteredGames[index];
            if (info == null)
            {
                return;
            }

            try
            {
                // 合并成单 exe 后：带 game 子命令重新拉起自己，新进程只处理这一款游戏
                SAM.UI.Self.Start(
                    SAM.UI.Self.GameCommand,
                    info.Id.ToString(CultureInfo.InvariantCulture));
            }
            catch (Win32Exception)
            {
                MessageBox.Show(
                    this,
                    SAM.UI.Lang.T("picker.msgFailedStart"),
                    SAM.UI.Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void OnRefresh(object sender, EventArgs e)
        {
            this._AddGameTextBox.Text = "";
            SAM.UI.Perf.Mark("picker:start");
            this.AddGames();
        }

        private void OnAddGame(object sender, EventArgs e)
        {
            // 输入框既可以填纯 AppID，也可以直接粘贴商店 / 社区链接，这里统一提取数字。
            if (SAM.UI.SteamAppId.TryParse(this._AddGameTextBox.Text, out uint id) == false)
            {
                MessageBox.Show(
                    this,
                    SAM.UI.Lang.T("picker.msgBadId"),
                    SAM.UI.Lang.T("common.error"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            if (this.OwnsGame(id) == false)
            {
                MessageBox.Show(this, SAM.UI.Lang.T("picker.msgNotOwned"), SAM.UI.Lang.T("common.error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            while (this._CoverQueue.TryDequeue(out var discardedCover) == true)
            {
                // 只看这一款：丢掉其他磁贴的排队请求
            }
            this._CoverQueued.Clear();

            this._AddGameTextBox.Text = "";
            this._Games.Clear();
            this.AddGame(id, "normal");
            this._FilterGamesMenuItem.Checked = true;
            this.RefreshGames();
        }

        private void OnFilterUpdate(object sender, EventArgs e)
        {
            this.RefreshGames();

            // Compatibility with _GameListView SearchForVirtualItemEventHandler (otherwise _SearchGameTextBox loose focus on KeyUp)
            this._SearchGameTextBox.Focus();
        }

        private void OnGameListViewDrawItem(object sender, DrawListViewItemEventArgs e)
        {
            if (e.Item.Bounds.IntersectsWith(this._GameListView.ClientRectangle) == false)
            {
                e.DrawDefault = true;
                return;
            }

            var info = this._FilteredGames[e.ItemIndex];
            if (info.ImageIndex <= 0)
            {
                this.EnsureCover(info);
            }

            // 紧凑列表继续使用系统列绘制；卡片视图改为真正的封面卡片，
            // 避免原生 Tile 把窄胶囊图和文字挤成一块。
            if (this._CardView == false)
            {
                e.DrawDefault = true;
                return;
            }

            e.DrawDefault = false;
            var graphics = e.Graphics;
            var bounds = e.Bounds;
            int pad = SAM.UI.Theme.Scale(this._GameListView, 7);
            int radius = SAM.UI.Theme.Scale(this._GameListView, 9);
            var card = Rectangle.Inflate(bounds, -pad, -pad);
            if (card.Width <= 0 || card.Height <= 0)
            {
                return;
            }

            bool selected = e.Item.Selected;
            bool hovered = e.ItemIndex == this._HoveredIndex;
            Color fill = selected ? SAM.UI.Theme.RowSelected
                : hovered ? SAM.UI.Theme.RowHover
                : SAM.UI.Theme.SurfaceAlt;
            Color stroke = selected ? SAM.UI.Theme.Accent
                : hovered ? SAM.UI.Theme.BorderStrong
                : SAM.UI.Theme.Border;

            SAM.UI.Theme.FillRounded(graphics, card, radius, fill);

            int inner = SAM.UI.Theme.Scale(this._GameListView, 8);
            int coverHeight = SAM.UI.Theme.Scale(this._GameListView, 88);
            var cover = new Rectangle(
                card.Left + inner,
                card.Top + inner,
                card.Width - inner * 2,
                Math.Min(coverHeight, Math.Max(1, card.Height - inner * 2)));

            if (info.ImageIndex >= 0 && info.ImageIndex < this._LogoImageList.Images.Count)
            {
                graphics.DrawImage(this._LogoImageList.Images[info.ImageIndex], cover);
            }
            else
            {
                using (var brush = new SolidBrush(SAM.UI.Theme.Surface))
                {
                    graphics.FillRectangle(brush, cover);
                }
            }

            int textTop = cover.Bottom + SAM.UI.Theme.Scale(this._GameListView, 5);
            int nameHeight = SAM.UI.Theme.Scale(this._GameListView, 18);
            string name = info.Favorite ? "★ " + info.Name : info.Name;
            TextRenderer.DrawText(
                graphics,
                name,
                SAM.UI.Theme.FontStrong,
                new Rectangle(card.Left + inner, textTop, card.Width - inner * 2, nameHeight),
                SAM.UI.Theme.Text,
                TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            if (info.Total > 0)
            {
                int percent = (int)Math.Round(100.0 * info.Unlocked / info.Total);
                string progressText = $"{info.Unlocked}/{info.Total}  ·  {percent}%";
                int progressTop = textTop + nameHeight;
                int progressHeight = SAM.UI.Theme.Scale(this._GameListView, 13);
                TextRenderer.DrawText(
                    graphics,
                    progressText,
                    SAM.UI.Theme.FontSmall,
                    new Rectangle(card.Left + inner, progressTop, card.Width - inner * 2, progressHeight),
                    SAM.UI.Theme.TextDim,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                int barHeight = SAM.UI.Theme.Scale(this._GameListView, 3);
                int barTop = card.Bottom - inner - barHeight;
                var bar = new Rectangle(card.Left + inner, barTop, card.Width - inner * 2, barHeight);
                using (var track = new SolidBrush(SAM.UI.Theme.Field))
                using (var value = new SolidBrush(SAM.UI.Theme.Accent))
                {
                    graphics.FillRectangle(track, bar);
                    int fillWidth = (int)Math.Round(bar.Width * Math.Max(0, Math.Min(100, percent)) / 100.0);
                    if (fillWidth > 0)
                    {
                        graphics.FillRectangle(value, new Rectangle(bar.Left, bar.Top, fillWidth, bar.Height));
                    }
                }
            }
            else
            {
                int progressTop = textTop + nameHeight;
                TextRenderer.DrawText(
                    graphics,
                    SAM.UI.Lang.T("picker.selectedUnknown"),
                    SAM.UI.Theme.FontSmall,
                    new Rectangle(card.Left + inner, progressTop, card.Width - inner * 2, SAM.UI.Theme.Scale(this._GameListView, 13)),
                    SAM.UI.Theme.TextMuted,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            if (info.Shared)
            {
                int badgeSize = SAM.UI.Theme.Scale(this._GameListView, 5);
                using (var marker = new SolidBrush(SAM.UI.Theme.Warning))
                {
                    graphics.FillEllipse(marker, card.Right - inner - badgeSize, textTop + SAM.UI.Theme.Scale(this._GameListView, 5), badgeSize, badgeSize);
                }
            }

            SAM.UI.Theme.DrawRounded(graphics, card, radius, stroke, selected ? 1.6f : 1f);
        }
    }
}
