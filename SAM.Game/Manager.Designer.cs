namespace SAM.Game
{
    partial class Manager
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.Windows.Forms.ToolStripSeparator _ToolStripSeparator1;
            System.Windows.Forms.ToolStripSeparator _ToolStripSeparator2;
            System.Windows.Forms.ToolStripSeparator _ToolStripSeparator3;
            this._MainToolStrip = new SAM.UI.ThemedToolStrip();
            this._ReloadButton = new System.Windows.Forms.ToolStripButton();
            this._ResetButton = new System.Windows.Forms.ToolStripButton();
            this._ExportJsonButton = new System.Windows.Forms.ToolStripButton();
            this._ImportJsonButton = new System.Windows.Forms.ToolStripButton();
            this._StoreButton = new SAM.UI.AccentToolStripButton();
            this._AchievementImageList = new System.Windows.Forms.ImageList(this.components);
            this._MainStatusStrip = new SAM.UI.ThemedStatusStrip();
            this._CountryStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
            this._GameStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
            this._BulkStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
            this._DownloadStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
            this._CallbackTimer = new System.Windows.Forms.Timer(this.components);
            this._MainTabControl = new SAM.UI.ThemedTabControl();
            this._AchievementsTabPage = new System.Windows.Forms.TabPage();
            this._AchievementListView = new SAM.UI.AchievementListView();
            this._AchievementNameColumnHeader = new System.Windows.Forms.ColumnHeader();
            this._AchievementDescriptionColumnHeader = new System.Windows.Forms.ColumnHeader();
            this._AchievementUnlockTimeColumnHeader = new System.Windows.Forms.ColumnHeader();
        this._AchievementRarityColumnHeader = new System.Windows.Forms.ColumnHeader();
            this._AchievementsToolStrip = new SAM.UI.ThemedToolStrip();
            this._LockAllButton = new System.Windows.Forms.ToolStripButton();
            this._InvertAllButton = new System.Windows.Forms.ToolStripButton();
            this._UnlockAllButton = new System.Windows.Forms.ToolStripButton();
            this._UnlockAllAndStoreButton = new SAM.UI.AccentToolStripButton();
            this._DisplayLabel = new System.Windows.Forms.ToolStripLabel();
            this._DisplayLockedOnlyButton = new SAM.UI.ChipToolStripButton();
            this._DisplayUnlockedOnlyButton = new SAM.UI.ChipToolStripButton();
            this._DisplayHiddenOnlyButton = new SAM.UI.ChipToolStripButton();
            this._DisplayEditedOnlyButton = new SAM.UI.ChipToolStripButton();
            this._MatchingStringLabel = new System.Windows.Forms.ToolStripLabel();
            this._MatchingStringTextBox = new System.Windows.Forms.ToolStripTextBox();
            this._OverviewBar = new System.Windows.Forms.Panel();
            this._OverviewTitle = new System.Windows.Forms.Label();
            this._OverviewSub = new System.Windows.Forms.Label();
            this._OverviewMeter = new System.Windows.Forms.Panel();
            this._StatisticsTabPage = new System.Windows.Forms.TabPage();
            this._StatsPanel = new System.Windows.Forms.Panel();
            this._StatisticsDataGridView = new SAM.UI.ThemedDataGridView();
            this._EnableStatsEditingCheckBox = new SAM.UI.ThemedCheckBox();
            _ToolStripSeparator1 = new System.Windows.Forms.ToolStripSeparator();
            _ToolStripSeparator2 = new System.Windows.Forms.ToolStripSeparator();
            _ToolStripSeparator3 = new System.Windows.Forms.ToolStripSeparator();
            this._MainToolStrip.SuspendLayout();
            this._MainStatusStrip.SuspendLayout();
            this._MainTabControl.SuspendLayout();
            this._AchievementsTabPage.SuspendLayout();
            this._AchievementsToolStrip.SuspendLayout();
            this._StatisticsTabPage.SuspendLayout();
            this._StatsPanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this._StatisticsDataGridView)).BeginInit();
            this.SuspendLayout();
            // 
            // _ToolStripSeparator1
            // 
            _ToolStripSeparator1.Name = "_ToolStripSeparator1";
            _ToolStripSeparator1.Margin = new System.Windows.Forms.Padding(6, 10, 6, 10);
            // 
            // _ToolStripSeparator2
            // 
            _ToolStripSeparator2.Name = "_ToolStripSeparator2";
            _ToolStripSeparator2.Margin = new System.Windows.Forms.Padding(6, 10, 6, 10);
            // 
            // _ToolStripSeparator3
            // 
            _ToolStripSeparator3.Name = "_ToolStripSeparator3";
            _ToolStripSeparator3.Margin = new System.Windows.Forms.Padding(6, 10, 6, 10);
            //
            // _OverviewBar
            //
            this._OverviewBar.Dock = System.Windows.Forms.DockStyle.Top;
            this._OverviewBar.Height = 64;
            this._OverviewBar.BackColor = SAM.UI.Theme.Surface;
            this._OverviewBar.Padding = new System.Windows.Forms.Padding(16, 10, 16, 10);
            this._OverviewBar.Controls.Add(this._OverviewTitle);
            this._OverviewBar.Controls.Add(this._OverviewSub);
            this._OverviewBar.Controls.Add(this._OverviewMeter);
            //
            // _OverviewTitle
            //
            this._OverviewTitle.AutoSize = false;
            this._OverviewTitle.BackColor = System.Drawing.Color.Transparent;
            this._OverviewTitle.ForeColor = SAM.UI.Theme.Text;
            this._OverviewTitle.Font = SAM.UI.Theme.FontStrong;
            this._OverviewTitle.Location = new System.Drawing.Point(16, 11);
            this._OverviewTitle.Size = new System.Drawing.Size(620, 24);
            this._OverviewTitle.Text = "";
            //
            // _OverviewSub
            //
            this._OverviewSub.AutoSize = false;
            this._OverviewSub.BackColor = System.Drawing.Color.Transparent;
            this._OverviewSub.ForeColor = SAM.UI.Theme.TextDim;
            this._OverviewSub.Font = SAM.UI.Theme.FontSmall;
            this._OverviewSub.Location = new System.Drawing.Point(16, 37);
            this._OverviewSub.Size = new System.Drawing.Size(620, 18);
            this._OverviewSub.Text = "";
            //
            // _OverviewMeter
            //
            this._OverviewMeter.Dock = System.Windows.Forms.DockStyle.Right;
            this._OverviewMeter.Width = 210;
            this._OverviewMeter.BackColor = System.Drawing.Color.Transparent;
            //
            // _MainToolStrip
            //
            this._MainToolStrip.Dock = System.Windows.Forms.DockStyle.Top;
            this._MainToolStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._ReloadButton,
            this._ResetButton,
            this._ExportJsonButton,
            this._ImportJsonButton,
            this._StoreButton});
            this._MainToolStrip.Location = new System.Drawing.Point(0, 0);
            this._MainToolStrip.Name = "_MainToolStrip";
            this._MainToolStrip.Padding = new System.Windows.Forms.Padding(14, 0, 14, 0);
            this._MainToolStrip.Size = new System.Drawing.Size(1040, 56);
            this._MainToolStrip.TabIndex = 1;
            // 
            // _ReloadButton
            // 
            this._ReloadButton.AutoSize = false;
            this._ReloadButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._ReloadButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Refresh, 16, SAM.UI.Theme.TextDim, global::SAM.Game.Resources.Refresh);
            this._ReloadButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._ReloadButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._ReloadButton.Name = "_ReloadButton";
            this._ReloadButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._ReloadButton.Size = new System.Drawing.Size(106, 34);
            this._ReloadButton.Text = "Refresh";
            this._ReloadButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._ReloadButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._ReloadButton.ToolTipText = "Refresh achievements and statistics for active game.";
            this._ReloadButton.Click += new System.EventHandler(this.OnRefresh);
            // 
            // _ResetButton
            // 
            this._ResetButton.AutoSize = false;
            this._ResetButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._ResetButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Reset, 16, SAM.UI.Theme.TextDim, global::SAM.Game.Resources.Reset);
            this._ResetButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._ResetButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._ResetButton.Name = "_ResetButton";
            this._ResetButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._ResetButton.Size = new System.Drawing.Size(92, 34);
            this._ResetButton.Text = "Reset";
            this._ResetButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._ResetButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._ResetButton.ToolTipText = "Reset achievements and/or statistics for active game.";
            this._ResetButton.Click += new System.EventHandler(this.OnResetAllStats);
            //
            // _ExportJsonButton
            //
            this._ExportJsonButton.AutoSize = false;
            this._ExportJsonButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._ExportJsonButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._ExportJsonButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._ExportJsonButton.Name = "_ExportJsonButton";
            this._ExportJsonButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._ExportJsonButton.Size = new System.Drawing.Size(106, 34);
            this._ExportJsonButton.Text = "Export JSON";
            this._ExportJsonButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._ExportJsonButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._ExportJsonButton.ToolTipText = "Save achievements and statistics of this game to a JSON file.";
            this._ExportJsonButton.Click += new System.EventHandler(this.OnExportJson);
            //
            // _ImportJsonButton
            //
            this._ImportJsonButton.AutoSize = false;
            this._ImportJsonButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._ImportJsonButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._ImportJsonButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._ImportJsonButton.Name = "_ImportJsonButton";
            this._ImportJsonButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._ImportJsonButton.Size = new System.Drawing.Size(106, 34);
            this._ImportJsonButton.Text = "Import JSON";
            this._ImportJsonButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._ImportJsonButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._ImportJsonButton.ToolTipText = "Apply achievement states from a JSON file; commit afterwards.";
            this._ImportJsonButton.Click += new System.EventHandler(this.OnImportJson);
            //
            // _StoreButton
            // 
            this._StoreButton.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this._StoreButton.AutoSize = false;
            this._StoreButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._StoreButton.Enabled = false;
            this._StoreButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Save, 16, SAM.UI.Theme.AccentText, global::SAM.Game.Resources.Save);
            this._StoreButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._StoreButton.Margin = new System.Windows.Forms.Padding(2, 11, 0, 11);
            this._StoreButton.Name = "_StoreButton";
            this._StoreButton.Padding = new System.Windows.Forms.Padding(14, 0, 16, 0);
            this._StoreButton.Size = new System.Drawing.Size(158, 34);
            this._StoreButton.Text = "Commit Changes";
            this._StoreButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._StoreButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._StoreButton.ToolTipText = "Store achievements and statistics for active game.";
            this._StoreButton.Click += new System.EventHandler(this.OnStore);
            // 
            // _AchievementImageList
            // 
            this._AchievementImageList.ColorDepth = System.Windows.Forms.ColorDepth.Depth24Bit;
            this._AchievementImageList.ImageSize = new System.Drawing.Size(64, 64);
            this._AchievementImageList.TransparentColor = System.Drawing.Color.Transparent;
            // 
            // _MainStatusStrip
            // 
            this._MainStatusStrip.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._MainStatusStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._CountryStatusLabel,
            this._GameStatusLabel,
            this._BulkStatusLabel,
            this._DownloadStatusLabel});
            this._MainStatusStrip.Location = new System.Drawing.Point(0, 650);
            this._MainStatusStrip.Name = "_MainStatusStrip";
            this._MainStatusStrip.Size = new System.Drawing.Size(1040, 30);
            this._MainStatusStrip.TabIndex = 4;
            // 
            // _CountryStatusLabel
            // 
            this._CountryStatusLabel.Name = "_CountryStatusLabel";
            this._CountryStatusLabel.Size = new System.Drawing.Size(0, 25);
            // 
            // _GameStatusLabel
            // 
            this._GameStatusLabel.Name = "_GameStatusLabel";
            this._GameStatusLabel.Size = new System.Drawing.Size(900, 25);
            this._GameStatusLabel.Spring = true;
            this._GameStatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // _BulkStatusLabel
            // 
            this._BulkStatusLabel.ForeColor = SAM.UI.Theme.TextDim;
            this._BulkStatusLabel.Margin = new System.Windows.Forms.Padding(0, 3, 10, 2);
            this._BulkStatusLabel.Name = "_BulkStatusLabel";
            this._BulkStatusLabel.Size = new System.Drawing.Size(200, 25);
            this._BulkStatusLabel.Text = "";
            this._BulkStatusLabel.Visible = false;
            // 
            // _DownloadStatusLabel
            // 
            this._DownloadStatusLabel.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Download, 14, SAM.UI.Theme.Accent, global::SAM.Game.Resources.Download);
            this._DownloadStatusLabel.Name = "_DownloadStatusLabel";
            this._DownloadStatusLabel.Size = new System.Drawing.Size(111, 25);
            this._DownloadStatusLabel.Text = "Download status";
            this._DownloadStatusLabel.Visible = false;
            // 
            // _CallbackTimer
            // 
            this._CallbackTimer.Enabled = true;
            this._CallbackTimer.Interval = 100;
            this._CallbackTimer.Tick += new System.EventHandler(this.OnTimer);
            // 
            // _MainTabControl
            // 
            this._MainTabControl.Dock = System.Windows.Forms.DockStyle.Fill;
            this._MainTabControl.Controls.Add(this._AchievementsTabPage);
            this._MainTabControl.Controls.Add(this._StatisticsTabPage);
            this._MainTabControl.ItemSize = new System.Drawing.Size(132, 42);
            this._MainTabControl.Location = new System.Drawing.Point(0, 56);
            this._MainTabControl.Name = "_MainTabControl";
            this._MainTabControl.Padding = new System.Drawing.Point(12, 6);
            this._MainTabControl.SelectedIndex = 0;
            this._MainTabControl.Size = new System.Drawing.Size(1040, 594);
            this._MainTabControl.TabIndex = 5;
            // 
            // _AchievementsTabPage
            // 
            this._AchievementsTabPage.BackColor = SAM.UI.Theme.Surface;
            this._AchievementsTabPage.Controls.Add(this._AchievementListView);
            this._AchievementsTabPage.Controls.Add(this._AchievementsToolStrip);
            this._AchievementsTabPage.Location = new System.Drawing.Point(4, 46);
            this._AchievementsTabPage.Name = "_AchievementsTabPage";
            this._AchievementsTabPage.Padding = new System.Windows.Forms.Padding(0);
            this._AchievementsTabPage.Size = new System.Drawing.Size(1032, 544);
            this._AchievementsTabPage.TabIndex = 0;
            this._AchievementsTabPage.Text = "Achievements";
            this._AchievementsTabPage.UseVisualStyleBackColor = false;
            // 
            // _AchievementListView
            // 
            this._AchievementListView.BackColor = SAM.UI.Theme.ListBackground;
            this._AchievementListView.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this._AchievementListView.CheckBoxes = true;
            this._AchievementListView.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this._AchievementNameColumnHeader,
            this._AchievementDescriptionColumnHeader,
            this._AchievementUnlockTimeColumnHeader,
            this._AchievementRarityColumnHeader});
            this._AchievementListView.Dock = System.Windows.Forms.DockStyle.Fill;
            this._AchievementListView.ForeColor = SAM.UI.Theme.Text;
            this._AchievementListView.FullRowSelect = true;
            this._AchievementListView.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Clickable;
            this._AchievementListView.HideSelection = false;
            this._AchievementListView.LargeImageList = this._AchievementImageList;
            this._AchievementListView.Location = new System.Drawing.Point(0, 54);
            this._AchievementListView.Name = "_AchievementListView";
            this._AchievementListView.OwnerDraw = true;
            this._AchievementListView.Size = new System.Drawing.Size(1032, 490);
            this._AchievementListView.SmallImageList = this._AchievementImageList;
            this._AchievementListView.Sorting = System.Windows.Forms.SortOrder.Ascending;
            this._AchievementListView.TabIndex = 4;
            this._AchievementListView.UseCompatibleStateImageBehavior = false;
            this._AchievementListView.View = System.Windows.Forms.View.Details;
            this._AchievementListView.ItemCheck += new System.Windows.Forms.ItemCheckEventHandler(this.OnCheckAchievement);
            this._AchievementListView.ColumnClick += new System.Windows.Forms.ColumnClickEventHandler(this.OnAchievementColumnClick);
            this._AchievementListView.DoubleClick += new System.EventHandler(this.OnAchievementDoubleClick);
            // 
            // _AchievementNameColumnHeader
            // 
            this._AchievementNameColumnHeader.Text = "Name";
            this._AchievementNameColumnHeader.Width = 300;
            // 
            // _AchievementDescriptionColumnHeader
            // 
            this._AchievementDescriptionColumnHeader.Text = "Description";
            this._AchievementDescriptionColumnHeader.Width = 460;
            // 
            // _AchievementUnlockTimeColumnHeader
            // 
            this._AchievementUnlockTimeColumnHeader.Text = "Unlock Time";
            this._AchievementUnlockTimeColumnHeader.Width = 170;
            // 
            // _AchievementRarityColumnHeader
            // 
            this._AchievementRarityColumnHeader.Text = "Rarity";
            this._AchievementRarityColumnHeader.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this._AchievementRarityColumnHeader.Width = 92;
            // 
            // _AchievementsToolStrip
            // 
            this._AchievementsToolStrip.Dock = System.Windows.Forms.DockStyle.Top;
            this._AchievementsToolStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._LockAllButton,
            this._InvertAllButton,
            this._UnlockAllButton,
            _ToolStripSeparator3,
            this._UnlockAllAndStoreButton,
            _ToolStripSeparator1,
            this._DisplayLabel,
            this._DisplayLockedOnlyButton,
            this._DisplayUnlockedOnlyButton,
            this._DisplayHiddenOnlyButton,
            this._DisplayEditedOnlyButton,
            _ToolStripSeparator2,
            this._MatchingStringTextBox,
            this._MatchingStringLabel});
            this._AchievementsToolStrip.Location = new System.Drawing.Point(0, 0);
            this._AchievementsToolStrip.Name = "_AchievementsToolStrip";
            this._AchievementsToolStrip.Padding = new System.Windows.Forms.Padding(14, 0, 14, 0);
            this._AchievementsToolStrip.Size = new System.Drawing.Size(1032, 54);
            this._AchievementsToolStrip.TabIndex = 5;
            // 
            // _LockAllButton
            // 
            this._LockAllButton.AutoSize = false;
            this._LockAllButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._LockAllButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Lock, 16, SAM.UI.Theme.TextDim, global::SAM.Game.Resources.Lock);
            this._LockAllButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._LockAllButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._LockAllButton.Name = "_LockAllButton";
            this._LockAllButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._LockAllButton.Size = new System.Drawing.Size(78, 32);
            this._LockAllButton.Text = "Lock";
            this._LockAllButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._LockAllButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._LockAllButton.ToolTipText = "Lock all achievements.";
            this._LockAllButton.Click += new System.EventHandler(this.OnLockAll);
            // 
            // _InvertAllButton
            // 
            this._InvertAllButton.AutoSize = false;
            this._InvertAllButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._InvertAllButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Invert, 16, SAM.UI.Theme.TextDim, global::SAM.Game.Resources.Invert);
            this._InvertAllButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._InvertAllButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._InvertAllButton.Name = "_InvertAllButton";
            this._InvertAllButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._InvertAllButton.Size = new System.Drawing.Size(84, 32);
            this._InvertAllButton.Text = "Invert";
            this._InvertAllButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._InvertAllButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._InvertAllButton.ToolTipText = "Invert all achievements.";
            this._InvertAllButton.Click += new System.EventHandler(this.OnInvertAll);
            // 
            // _UnlockAllButton
            // 
            this._UnlockAllButton.AutoSize = false;
            this._UnlockAllButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._UnlockAllButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Unlock, 16, SAM.UI.Theme.Accent, global::SAM.Game.Resources.Unlock);
            this._UnlockAllButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._UnlockAllButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._UnlockAllButton.Name = "_UnlockAllButton";
            this._UnlockAllButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._UnlockAllButton.Size = new System.Drawing.Size(96, 32);
            this._UnlockAllButton.Text = "Unlock";
            this._UnlockAllButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._UnlockAllButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._UnlockAllButton.ToolTipText = "Unlock all achievements.";
            this._UnlockAllButton.Click += new System.EventHandler(this.OnUnlockAll);
            // 
            // _UnlockAllAndStoreButton
            // 
            this._UnlockAllAndStoreButton.AutoSize = false;
            this._UnlockAllAndStoreButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._UnlockAllAndStoreButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Flash, 16, SAM.UI.Theme.AccentText);
            this._UnlockAllAndStoreButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._UnlockAllAndStoreButton.Margin = new System.Windows.Forms.Padding(2, 11, 2, 11);
            this._UnlockAllAndStoreButton.Name = "_UnlockAllAndStoreButton";
            this._UnlockAllAndStoreButton.Padding = new System.Windows.Forms.Padding(12, 0, 14, 0);
            this._UnlockAllAndStoreButton.Size = new System.Drawing.Size(152, 32);
            this._UnlockAllAndStoreButton.Text = "Unlock && Save";
            this._UnlockAllAndStoreButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._UnlockAllAndStoreButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._UnlockAllAndStoreButton.ToolTipText = "Unlock every achievement that Steam allows and commit immediately (Ctrl+Shift+U). Protected achievements are skipped.";
            this._UnlockAllAndStoreButton.Click += new System.EventHandler(this.OnUnlockAllAndStore);
            // 
            // _DisplayLabel
            // 
            this._DisplayLabel.Font = SAM.UI.Theme.FontSmall;
            this._DisplayLabel.ForeColor = SAM.UI.Theme.TextMuted;
            this._DisplayLabel.Margin = new System.Windows.Forms.Padding(4, 11, 4, 11);
            this._DisplayLabel.Name = "_DisplayLabel";
            this._DisplayLabel.Size = new System.Drawing.Size(39, 32);
            this._DisplayLabel.Text = "Show";
            // 
            // _DisplayLockedOnlyButton
            // 
            this._DisplayLockedOnlyButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this._DisplayLockedOnlyButton.Name = "_DisplayLockedOnlyButton";
            this._DisplayLockedOnlyButton.Padding = new System.Windows.Forms.Padding(12, 0, 12, 0);
            this._DisplayLockedOnlyButton.Size = new System.Drawing.Size(68, 32);
            this._DisplayLockedOnlyButton.Text = "locked";
            this._DisplayLockedOnlyButton.Click += new System.EventHandler(this.OnDisplayCheckedOnly);
            // 
            // _DisplayUnlockedOnlyButton
            // 
            this._DisplayUnlockedOnlyButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this._DisplayUnlockedOnlyButton.Name = "_DisplayUnlockedOnlyButton";
            this._DisplayUnlockedOnlyButton.Padding = new System.Windows.Forms.Padding(12, 0, 12, 0);
            this._DisplayUnlockedOnlyButton.Size = new System.Drawing.Size(80, 32);
            this._DisplayUnlockedOnlyButton.Text = "unlocked";
            this._DisplayUnlockedOnlyButton.Click += new System.EventHandler(this.OnDisplayUncheckedOnly);
            //
            // _DisplayHiddenOnlyButton
            //
            this._DisplayHiddenOnlyButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this._DisplayHiddenOnlyButton.Name = "_DisplayHiddenOnlyButton";
            this._DisplayHiddenOnlyButton.Padding = new System.Windows.Forms.Padding(12, 0, 12, 0);
            this._DisplayHiddenOnlyButton.Size = new System.Drawing.Size(80, 32);
            this._DisplayHiddenOnlyButton.Text = "hidden";
            this._DisplayHiddenOnlyButton.Click += new System.EventHandler(this.OnDisplayHiddenOnly);
            //
            // _DisplayEditedOnlyButton
            //
            this._DisplayEditedOnlyButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this._DisplayEditedOnlyButton.Name = "_DisplayEditedOnlyButton";
            this._DisplayEditedOnlyButton.Padding = new System.Windows.Forms.Padding(12, 0, 12, 0);
            this._DisplayEditedOnlyButton.Size = new System.Drawing.Size(80, 32);
            this._DisplayEditedOnlyButton.Text = "edited";
            this._DisplayEditedOnlyButton.Click += new System.EventHandler(this.OnDisplayEditedOnly);
            // 
            // _MatchingStringLabel
            // 
            this._MatchingStringLabel.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this._MatchingStringLabel.Font = SAM.UI.Theme.FontSmall;
            this._MatchingStringLabel.ForeColor = SAM.UI.Theme.TextMuted;
            this._MatchingStringLabel.Margin = new System.Windows.Forms.Padding(4, 11, 4, 11);
            this._MatchingStringLabel.Name = "_MatchingStringLabel";
            this._MatchingStringLabel.Size = new System.Drawing.Size(45, 32);
            this._MatchingStringLabel.Text = "Filter";
            // 
            // _MatchingStringTextBox
            // 
            this._MatchingStringTextBox.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this._MatchingStringTextBox.BackColor = SAM.UI.Theme.SurfaceAlt;
            this._MatchingStringTextBox.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this._MatchingStringTextBox.Font = SAM.UI.Theme.FontBase;
            this._MatchingStringTextBox.ForeColor = SAM.UI.Theme.Text;
            this._MatchingStringTextBox.Margin = new System.Windows.Forms.Padding(4, 15, 2, 11);
            this._MatchingStringTextBox.Name = "_MatchingStringTextBox";
            this._MatchingStringTextBox.Size = new System.Drawing.Size(210, 24);
            this._MatchingStringTextBox.ToolTipText = "Filter by name, description or internal ID";
            this._MatchingStringTextBox.KeyUp += new System.Windows.Forms.KeyEventHandler(this.OnFilterUpdate);
            // 
            // _StatisticsTabPage
            // 
            this._StatisticsTabPage.BackColor = SAM.UI.Theme.Surface;
            this._StatisticsTabPage.Controls.Add(this._StatsPanel);
            this._StatisticsTabPage.Location = new System.Drawing.Point(4, 46);
            this._StatisticsTabPage.Name = "_StatisticsTabPage";
            this._StatisticsTabPage.Padding = new System.Windows.Forms.Padding(0);
            this._StatisticsTabPage.Size = new System.Drawing.Size(1032, 544);
            this._StatisticsTabPage.TabIndex = 1;
            this._StatisticsTabPage.Text = "Statistics";
            this._StatisticsTabPage.UseVisualStyleBackColor = false;
            // 
            // _StatsPanel
            // 
            this._StatsPanel.BackColor = SAM.UI.Theme.Surface;
            this._StatsPanel.Controls.Add(this._StatisticsDataGridView);
            this._StatsPanel.Controls.Add(this._EnableStatsEditingCheckBox);
            this._StatsPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this._StatsPanel.Location = new System.Drawing.Point(0, 0);
            this._StatsPanel.Name = "_StatsPanel";
            this._StatsPanel.Padding = new System.Windows.Forms.Padding(16, 14, 16, 8);
            this._StatsPanel.Size = new System.Drawing.Size(1032, 544);
            this._StatsPanel.TabIndex = 0;
            // 
            // _StatisticsDataGridView
            // 
            this._StatisticsDataGridView.AllowUserToAddRows = false;
            this._StatisticsDataGridView.AllowUserToDeleteRows = false;
            this._StatisticsDataGridView.BackgroundColor = SAM.UI.Theme.ListBackground;
            this._StatisticsDataGridView.Dock = System.Windows.Forms.DockStyle.Fill;
            this._StatisticsDataGridView.Location = new System.Drawing.Point(16, 14);
            this._StatisticsDataGridView.Name = "_StatisticsDataGridView";
            this._StatisticsDataGridView.RowHeadersVisible = false;
            this._StatisticsDataGridView.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this._StatisticsDataGridView.MultiSelect = false;
            this._StatisticsDataGridView.ColumnHeadersHeight = 42;
            this._StatisticsDataGridView.RowTemplate.Height = 38;
            this._StatisticsDataGridView.Size = new System.Drawing.Size(1000, 484);
            this._StatisticsDataGridView.TabIndex = 0;
            this._StatisticsDataGridView.CellEndEdit += new System.Windows.Forms.DataGridViewCellEventHandler(this.OnStatCellEndEdit);
            this._StatisticsDataGridView.DataError += new System.Windows.Forms.DataGridViewDataErrorEventHandler(this.OnStatDataError);
            // 
            // _EnableStatsEditingCheckBox
            // 
            this._EnableStatsEditingCheckBox.AutoSize = false;
            this._EnableStatsEditingCheckBox.BackColor = System.Drawing.Color.Transparent;
            this._EnableStatsEditingCheckBox.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._EnableStatsEditingCheckBox.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this._EnableStatsEditingCheckBox.ForeColor = SAM.UI.Theme.TextDim;
            this._EnableStatsEditingCheckBox.Location = new System.Drawing.Point(16, 498);
            this._EnableStatsEditingCheckBox.Name = "_EnableStatsEditingCheckBox";
            this._EnableStatsEditingCheckBox.Padding = new System.Windows.Forms.Padding(2, 0, 0, 0);
            this._EnableStatsEditingCheckBox.Size = new System.Drawing.Size(1000, 44);
            this._EnableStatsEditingCheckBox.TabIndex = 1;
            this._EnableStatsEditingCheckBox.Text = "I understand by modifying the values of stats, I may screw things up and can't blame anyone but myself.";
            this._EnableStatsEditingCheckBox.UseVisualStyleBackColor = false;
            this._EnableStatsEditingCheckBox.CheckedChanged += new System.EventHandler(this.OnStatAgreementChecked);
            // 
            // Manager
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = SAM.UI.Theme.Window;
            this.ClientSize = new System.Drawing.Size(1180, 760);
            this.Controls.Add(this._MainTabControl);
            this.Controls.Add(this._MainStatusStrip);
            this.Controls.Add(this._OverviewBar);
            this.Controls.Add(this._MainToolStrip);
            this.DoubleBuffered = true;
            this.Font = SAM.UI.Theme.FontBase;
            this.ForeColor = SAM.UI.Theme.Text;
            this.Icon = SAM.UI.Theme.AppIcon;
            this.MinimumSize = new System.Drawing.Size(880, 560);
            this.Name = "Manager";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Steam Achievement Manager " + SAM.UI.Theme.TitleVersion;
            this._MainToolStrip.ResumeLayout(false);
            this._MainToolStrip.PerformLayout();
            this._MainStatusStrip.ResumeLayout(false);
            this._MainStatusStrip.PerformLayout();
            this._MainTabControl.ResumeLayout(false);
            this._AchievementsTabPage.ResumeLayout(false);
            this._AchievementsToolStrip.ResumeLayout(false);
            this._AchievementsToolStrip.PerformLayout();
            this._StatisticsTabPage.ResumeLayout(false);
            this._StatsPanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this._StatisticsDataGridView)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();

            SAM.UI.Theme.EnableDarkFrame(this);
        }

        #endregion

        private SAM.UI.ThemedToolStrip _MainToolStrip;
        private System.Windows.Forms.ToolStripButton _ReloadButton;
        private System.Windows.Forms.ToolStripButton _ResetButton;
        private System.Windows.Forms.ToolStripButton _ExportJsonButton;
        private System.Windows.Forms.ToolStripButton _ImportJsonButton;
        private SAM.UI.AccentToolStripButton _StoreButton;
        private SAM.UI.ThemedStatusStrip _MainStatusStrip;
        private System.Windows.Forms.ToolStripStatusLabel _CountryStatusLabel;
        private System.Windows.Forms.ToolStripStatusLabel _GameStatusLabel;
        private System.Windows.Forms.ToolStripStatusLabel _DownloadStatusLabel;
        private System.Windows.Forms.ImageList _AchievementImageList;
        private System.Windows.Forms.Timer _CallbackTimer;
        private SAM.UI.ThemedTabControl _MainTabControl;
        private System.Windows.Forms.TabPage _AchievementsTabPage;
        private System.Windows.Forms.TabPage _StatisticsTabPage;
        private SAM.UI.AchievementListView _AchievementListView;
        private System.Windows.Forms.ColumnHeader _AchievementNameColumnHeader;
        private System.Windows.Forms.ColumnHeader _AchievementDescriptionColumnHeader;
        private System.Windows.Forms.ColumnHeader _AchievementUnlockTimeColumnHeader;
        private System.Windows.Forms.ColumnHeader _AchievementRarityColumnHeader;
        private SAM.UI.ThemedToolStrip _AchievementsToolStrip;
        private System.Windows.Forms.ToolStripButton _LockAllButton;
        private System.Windows.Forms.ToolStripButton _InvertAllButton;
        private System.Windows.Forms.ToolStripButton _UnlockAllButton;
        private SAM.UI.AccentToolStripButton _UnlockAllAndStoreButton;
        private System.Windows.Forms.ToolStripStatusLabel _BulkStatusLabel;
        private System.Windows.Forms.ToolStripLabel _DisplayLabel;
        private SAM.UI.ChipToolStripButton _DisplayLockedOnlyButton;
        private SAM.UI.ChipToolStripButton _DisplayUnlockedOnlyButton;
        private SAM.UI.ChipToolStripButton _DisplayHiddenOnlyButton;
        private SAM.UI.ChipToolStripButton _DisplayEditedOnlyButton;
        private System.Windows.Forms.ToolStripLabel _MatchingStringLabel;
        private System.Windows.Forms.ToolStripTextBox _MatchingStringTextBox;
        private System.Windows.Forms.Panel _OverviewBar;
        private System.Windows.Forms.Label _OverviewTitle;
        private System.Windows.Forms.Label _OverviewSub;
        private System.Windows.Forms.Panel _OverviewMeter;
        private System.Windows.Forms.Panel _StatsPanel;
        private SAM.UI.ThemedDataGridView _StatisticsDataGridView;
        private SAM.UI.ThemedCheckBox _EnableStatsEditingCheckBox;
    }
}
