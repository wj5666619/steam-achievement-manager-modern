namespace SAM.Picker
{
    partial class GamePicker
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
            this._LogoImageList = new System.Windows.Forms.ImageList(this.components);
            this._CallbackTimer = new System.Windows.Forms.Timer(this.components);
            this._PickerToolStrip = new SAM.UI.ThemedToolStrip();
            this._RefreshGamesButton = new System.Windows.Forms.ToolStripButton();
            this._AddGameTextBox = new System.Windows.Forms.ToolStripTextBox();
            this._AddGameButton = new System.Windows.Forms.ToolStripButton();
            this._FindGamesLabel = new System.Windows.Forms.ToolStripLabel();
            this._SearchGameTextBox = new System.Windows.Forms.ToolStripTextBox();
            this._FilterDropDownButton = new System.Windows.Forms.ToolStripDropDownButton();
            this._FilterGamesMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._FilterDemosMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._FilterModsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._FilterJunkMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this._GameListView = new SAM.Picker.MyListView();
            this._PickerStatusStrip = new SAM.UI.ThemedStatusStrip();
            this._PickerStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
            this._DownloadStatusLabel = new System.Windows.Forms.ToolStripStatusLabel();
            this._LogoWorker = new System.ComponentModel.BackgroundWorker();
            this._ListWorker = new System.ComponentModel.BackgroundWorker();
            _ToolStripSeparator1 = new System.Windows.Forms.ToolStripSeparator();
            _ToolStripSeparator2 = new System.Windows.Forms.ToolStripSeparator();
            this._PickerToolStrip.SuspendLayout();
            this._PickerStatusStrip.SuspendLayout();
            this.SuspendLayout();
            //
            // _ToolStripSeparator1
            //
            _ToolStripSeparator1.Name = "_ToolStripSeparator1";
            _ToolStripSeparator1.Margin = new System.Windows.Forms.Padding(8, 12, 8, 12);
            //
            // _ToolStripSeparator2
            //
            _ToolStripSeparator2.Name = "_ToolStripSeparator2";
            _ToolStripSeparator2.Margin = new System.Windows.Forms.Padding(8, 12, 8, 12);
            //
            // _LogoImageList
            //
            this._LogoImageList.ColorDepth = System.Windows.Forms.ColorDepth.Depth24Bit;
            this._LogoImageList.ImageSize = new System.Drawing.Size(184, 69);
            this._LogoImageList.TransparentColor = System.Drawing.Color.Transparent;
            //
            // _CallbackTimer
            //
            this._CallbackTimer.Enabled = true;
            this._CallbackTimer.Interval = 100;
            this._CallbackTimer.Tick += new System.EventHandler(this.OnTimer);
            //
            // _PickerToolStrip
            //
            this._PickerToolStrip.Dock = System.Windows.Forms.DockStyle.Top;
            this._PickerToolStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._RefreshGamesButton,
            _ToolStripSeparator1,
            this._AddGameTextBox,
            this._AddGameButton,
            _ToolStripSeparator2,
            this._SearchGameTextBox,
            this._FindGamesLabel,
            this._FilterDropDownButton});
            this._PickerToolStrip.Location = new System.Drawing.Point(0, 0);
            this._PickerToolStrip.Name = "_PickerToolStrip";
            this._PickerToolStrip.Padding = new System.Windows.Forms.Padding(14, 0, 14, 0);
            this._PickerToolStrip.Size = new System.Drawing.Size(1080, 58);
            this._PickerToolStrip.TabIndex = 1;
            //
            // _RefreshGamesButton
            //
            this._RefreshGamesButton.AutoSize = false;
            this._RefreshGamesButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._RefreshGamesButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Refresh, 16, SAM.UI.Theme.TextDim, global::SAM.Picker.Resources.Refresh);
            this._RefreshGamesButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._RefreshGamesButton.Margin = new System.Windows.Forms.Padding(2, 12, 2, 12);
            this._RefreshGamesButton.Name = "_RefreshGamesButton";
            this._RefreshGamesButton.Padding = new System.Windows.Forms.Padding(10, 0, 14, 0);
            this._RefreshGamesButton.Size = new System.Drawing.Size(146, 34);
            this._RefreshGamesButton.Text = "Refresh Games";
            this._RefreshGamesButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._RefreshGamesButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._RefreshGamesButton.Click += new System.EventHandler(this.OnRefresh);
            //
            // _AddGameTextBox
            //
            this._AddGameTextBox.BackColor = SAM.UI.Theme.SurfaceAlt;
            this._AddGameTextBox.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this._AddGameTextBox.Font = SAM.UI.Theme.FontBase;
            this._AddGameTextBox.ForeColor = SAM.UI.Theme.Text;
            this._AddGameTextBox.Margin = new System.Windows.Forms.Padding(4, 17, 2, 12);
            this._AddGameTextBox.Name = "_AddGameTextBox";
            this._AddGameTextBox.Size = new System.Drawing.Size(160, 24);
            this._AddGameTextBox.ToolTipText = "Enter a Steam app id to manage directly";
            //
            // _AddGameButton
            //
            this._AddGameButton.AutoSize = false;
            this._AddGameButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.ImageAndText;
            this._AddGameButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Add, 16, SAM.UI.Theme.TextDim, global::SAM.Picker.Resources.Search);
            this._AddGameButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._AddGameButton.Margin = new System.Windows.Forms.Padding(2, 12, 2, 12);
            this._AddGameButton.Name = "_AddGameButton";
            this._AddGameButton.Padding = new System.Windows.Forms.Padding(10, 0, 12, 0);
            this._AddGameButton.Size = new System.Drawing.Size(112, 34);
            this._AddGameButton.Text = "Add Game";
            this._AddGameButton.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this._AddGameButton.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this._AddGameButton.Click += new System.EventHandler(this.OnAddGame);
            //
            // _FindGamesLabel
            //
            this._FindGamesLabel.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this._FindGamesLabel.Font = SAM.UI.Theme.FontSmall;
            this._FindGamesLabel.ForeColor = SAM.UI.Theme.TextMuted;
            this._FindGamesLabel.Margin = new System.Windows.Forms.Padding(4, 12, 4, 12);
            this._FindGamesLabel.Name = "_FindGamesLabel";
            this._FindGamesLabel.Size = new System.Drawing.Size(45, 34);
            this._FindGamesLabel.Text = "Filter";
            //
            // _SearchGameTextBox
            //
            this._SearchGameTextBox.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this._SearchGameTextBox.BackColor = SAM.UI.Theme.SurfaceAlt;
            this._SearchGameTextBox.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this._SearchGameTextBox.Font = SAM.UI.Theme.FontBase;
            this._SearchGameTextBox.ForeColor = SAM.UI.Theme.Text;
            this._SearchGameTextBox.Margin = new System.Windows.Forms.Padding(4, 17, 8, 12);
            this._SearchGameTextBox.Name = "_SearchGameTextBox";
            this._SearchGameTextBox.Size = new System.Drawing.Size(240, 24);
            this._SearchGameTextBox.ToolTipText = "Filter games by name";
            this._SearchGameTextBox.KeyUp += new System.Windows.Forms.KeyEventHandler(this.OnFilterUpdate);
            //
            // _FilterDropDownButton
            //
            this._FilterDropDownButton.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this._FilterDropDownButton.AutoSize = false;
            this._FilterDropDownButton.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Image;
            this._FilterDropDownButton.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._FilterGamesMenuItem,
            this._FilterDemosMenuItem,
            this._FilterModsMenuItem,
            this._FilterJunkMenuItem});
            this._FilterDropDownButton.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Filter, 16, SAM.UI.Theme.TextDim, global::SAM.Picker.Resources.Filter);
            this._FilterDropDownButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this._FilterDropDownButton.Margin = new System.Windows.Forms.Padding(2, 12, 2, 12);
            this._FilterDropDownButton.Name = "_FilterDropDownButton";
            this._FilterDropDownButton.Size = new System.Drawing.Size(38, 34);
            this._FilterDropDownButton.Text = "Game filtering";
            //
            // _FilterGamesMenuItem
            //
            this._FilterGamesMenuItem.Checked = true;
            this._FilterGamesMenuItem.CheckOnClick = true;
            this._FilterGamesMenuItem.CheckState = System.Windows.Forms.CheckState.Checked;
            this._FilterGamesMenuItem.Name = "_FilterGamesMenuItem";
            this._FilterGamesMenuItem.Size = new System.Drawing.Size(180, 22);
            this._FilterGamesMenuItem.Text = "Show &games";
            this._FilterGamesMenuItem.CheckedChanged += new System.EventHandler(this.OnFilterUpdate);
            //
            // _FilterDemosMenuItem
            //
            this._FilterDemosMenuItem.CheckOnClick = true;
            this._FilterDemosMenuItem.Name = "_FilterDemosMenuItem";
            this._FilterDemosMenuItem.Size = new System.Drawing.Size(180, 22);
            this._FilterDemosMenuItem.Text = "Show &demos";
            this._FilterDemosMenuItem.CheckedChanged += new System.EventHandler(this.OnFilterUpdate);
            //
            // _FilterModsMenuItem
            //
            this._FilterModsMenuItem.CheckOnClick = true;
            this._FilterModsMenuItem.Name = "_FilterModsMenuItem";
            this._FilterModsMenuItem.Size = new System.Drawing.Size(180, 22);
            this._FilterModsMenuItem.Text = "Show &mods";
            this._FilterModsMenuItem.CheckedChanged += new System.EventHandler(this.OnFilterUpdate);
            //
            // _FilterJunkMenuItem
            //
            this._FilterJunkMenuItem.CheckOnClick = true;
            this._FilterJunkMenuItem.Name = "_FilterJunkMenuItem";
            this._FilterJunkMenuItem.Size = new System.Drawing.Size(180, 22);
            this._FilterJunkMenuItem.Text = "Show &junk";
            this._FilterJunkMenuItem.CheckedChanged += new System.EventHandler(this.OnFilterUpdate);
            //
            // _GameListView
            //
            this._GameListView.BackColor = SAM.UI.Theme.ListBackground;
            this._GameListView.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this._GameListView.Dock = System.Windows.Forms.DockStyle.Fill;
            this._GameListView.ForeColor = SAM.UI.Theme.Text;
            this._GameListView.HideSelection = false;
            this._GameListView.LargeImageList = this._LogoImageList;
            this._GameListView.Location = new System.Drawing.Point(0, 58);
            this._GameListView.MultiSelect = false;
            this._GameListView.Name = "_GameListView";
            this._GameListView.OwnerDraw = true;
            this._GameListView.Size = new System.Drawing.Size(1080, 522);
            this._GameListView.SmallImageList = this._LogoImageList;
            this._GameListView.Sorting = System.Windows.Forms.SortOrder.Ascending;
            this._GameListView.TabIndex = 0;
            this._GameListView.TileSize = new System.Drawing.Size(184, 69);
            this._GameListView.UseCompatibleStateImageBehavior = false;
            this._GameListView.VirtualMode = true;
            this._GameListView.DrawItem += new System.Windows.Forms.DrawListViewItemEventHandler(this.OnGameListViewDrawItem);
            this._GameListView.ItemActivate += new System.EventHandler(this.OnActivateGame);
            this._GameListView.RetrieveVirtualItem += new System.Windows.Forms.RetrieveVirtualItemEventHandler(this.OnGameListViewRetrieveVirtualItem);
            this._GameListView.SearchForVirtualItem += new System.Windows.Forms.SearchForVirtualItemEventHandler(this.OnGameListViewSearchForVirtualItem);
            //
            // _PickerStatusStrip
            //
            this._PickerStatusStrip.Dock = System.Windows.Forms.DockStyle.Bottom;
            this._PickerStatusStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this._PickerStatusLabel,
            this._DownloadStatusLabel});
            this._PickerStatusStrip.Location = new System.Drawing.Point(0, 580);
            this._PickerStatusStrip.Name = "_PickerStatusStrip";
            this._PickerStatusStrip.Size = new System.Drawing.Size(1080, 30);
            this._PickerStatusStrip.TabIndex = 2;
            //
            // _PickerStatusLabel
            //
            this._PickerStatusLabel.Name = "_PickerStatusLabel";
            this._PickerStatusLabel.Size = new System.Drawing.Size(960, 25);
            this._PickerStatusLabel.Spring = true;
            this._PickerStatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // _DownloadStatusLabel
            //
            this._DownloadStatusLabel.Image = SAM.UI.Glyphs.Create(SAM.UI.Glyphs.Download, 14, SAM.UI.Theme.Accent, global::SAM.Picker.Resources.Download);
            this._DownloadStatusLabel.Name = "_DownloadStatusLabel";
            this._DownloadStatusLabel.Size = new System.Drawing.Size(111, 25);
            this._DownloadStatusLabel.Text = "Download status";
            this._DownloadStatusLabel.Visible = false;
            //
            // _LogoWorker
            //
            this._LogoWorker.WorkerSupportsCancellation = true;
            this._LogoWorker.DoWork += new System.ComponentModel.DoWorkEventHandler(this.DoDownloadLogo);
            this._LogoWorker.RunWorkerCompleted += new System.ComponentModel.RunWorkerCompletedEventHandler(this.OnDownloadLogo);
            //
            // _ListWorker
            //
            this._ListWorker.WorkerSupportsCancellation = true;
            this._ListWorker.DoWork += new System.ComponentModel.DoWorkEventHandler(this.DoDownloadList);
            this._ListWorker.RunWorkerCompleted += new System.ComponentModel.RunWorkerCompletedEventHandler(this.OnDownloadList);
            //
            // GamePicker
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = SAM.UI.Theme.Window;
            this.ClientSize = new System.Drawing.Size(1080, 610);
            this.Controls.Add(this._GameListView);
            this.Controls.Add(this._PickerStatusStrip);
            this.Controls.Add(this._PickerToolStrip);
            this.Font = SAM.UI.Theme.FontBase;
            this.ForeColor = SAM.UI.Theme.Text;
            this.Icon = SAM.UI.Theme.PickerIcon;
            this.MinimumSize = new System.Drawing.Size(820, 420);
            this.Name = "GamePicker";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Steam Achievement Manager " + SAM.UI.Theme.TitleVersion + " | Pick a game... Any game...";
            this._PickerToolStrip.ResumeLayout(false);
            this._PickerToolStrip.PerformLayout();
            this._PickerStatusStrip.ResumeLayout(false);
            this._PickerStatusStrip.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

            SAM.UI.Theme.EnableDarkFrame(this);
        }

        private MyListView _GameListView;
        private System.Windows.Forms.ImageList _LogoImageList;
        private System.Windows.Forms.Timer _CallbackTimer;
        private SAM.UI.ThemedToolStrip _PickerToolStrip;
        private System.Windows.Forms.ToolStripButton _RefreshGamesButton;
        private System.Windows.Forms.ToolStripTextBox _AddGameTextBox;
        private System.Windows.Forms.ToolStripButton _AddGameButton;
        private System.Windows.Forms.ToolStripDropDownButton _FilterDropDownButton;
        private System.Windows.Forms.ToolStripMenuItem _FilterGamesMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _FilterJunkMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _FilterDemosMenuItem;
        private System.Windows.Forms.ToolStripMenuItem _FilterModsMenuItem;
        private SAM.UI.ThemedStatusStrip _PickerStatusStrip;
        private System.Windows.Forms.ToolStripStatusLabel _DownloadStatusLabel;
        private System.Windows.Forms.ToolStripStatusLabel _PickerStatusLabel;
        private System.ComponentModel.BackgroundWorker _LogoWorker;
        private System.ComponentModel.BackgroundWorker _ListWorker;
        private System.Windows.Forms.ToolStripTextBox _SearchGameTextBox;
        private System.Windows.Forms.ToolStripLabel _FindGamesLabel;

        #endregion
    }
}
