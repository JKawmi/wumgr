using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace wumgr
{
    // settings of WuMgr itself; the Windows Update options stay in the main window
    class SettingsForm : Form
    {
        // content width and spacing in logical pixels (96 DPI)
        private const int ContentWidth = 340;
        private const int Indent = 18;

        private WuMgr mMain;
        private Font mHeaderFont;

        private ComboBox dlLang;
        private Label lblLangNote;
        private CheckBox chkNewVersion;
        private CheckBox chkRestorePoint;
        private Button btnClose;
        private Label lblCache;
        private LinkLabel lnkCacheParts; // its own label: a line break inside a LinkLabel shifts the links
        private ToolTip mToolTip = new ToolTip();
        private Button btnClean;
        private Label lblHistory;
        private Button btnReset;

        // the startup controls are the main window's own, borrowed while this window is open,
        // so they keep their behavior; this is where they go back to
        private class Borrowed
        {
            public Control Ctl;
            public Control Parent;
            public Point Location;
            public Size Size;
            public AnchorStyles Anchor;
            public Padding Margin;
            public bool AutoSize;
        }
        private List<Borrowed> mBorrowed = new List<Borrowed>();

        private class LangItem
        {
            public string Code;
            public string Name;
            public override string ToString() { return Name; }
        }

        public SettingsForm(WuMgr main, CheckBox autoRun, ComboBox autoCheck, CheckBox noUac)
        {
            mMain = main;

            Text = Translate.fmt("lbl_settings");
            Font = main.Font;
            Icon = main.Icon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Px(20), Px(14), Px(20), Px(16));
            mHeaderFont = new Font(Font.FontFamily, Font.Size * 1.2f, FontStyle.Bold);

            int width = Px(ContentWidth);
            TableLayoutPanel page = new TableLayoutPanel();
            page.ColumnCount = 1;
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
            page.AutoSize = true;
            page.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            page.Margin = Padding.Empty;
            page.Location = new Point(Padding.Left, Padding.Top); // Padding only places docked controls
            Controls.Add(page);

            // General
            page.Controls.Add(Header(Translate.fmt("lbl_general"), true));

            page.Controls.Add(new Label { Text = Translate.fmt("lbl_lang"), AutoSize = true, Margin = new Padding(0, 0, 0, Px(4)) });
            dlLang = new ComboBoxEx { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Margin = Padding.Empty };
            page.Controls.Add(dlLang);
            lblLangNote = new Label { Text = Translate.fmt("lbl_lang_restart"), AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(0, Px(4), 0, Px(10)) };
            page.Controls.Add(lblLangNote);

            chkNewVersion = new CheckBox { Text = Translate.fmt("menu_new_ver"), AutoSize = true, Margin = Padding.Empty };
            page.Controls.Add(chkNewVersion);
            chkRestorePoint = new CheckBox { Text = Translate.fmt("lbl_rp"), AutoSize = true, Margin = new Padding(0, Px(4), 0, 0) };
            mToolTip.SetToolTip(chkRestorePoint, Translate.fmt("tip_rp"));
            page.Controls.Add(chkRestorePoint);

            // Startup
            page.Controls.Add(Header(Translate.fmt("lbl_start"), false));
            // in their own box, so they can be locked together like the Options tab is with -provisioned
            TableLayoutPanel startup = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
            startup.Enabled = !Program.TestArg("-provisioned");
            page.Controls.Add(startup);
            Borrow(startup, autoRun, new Padding(0, 0, 0, Px(4)), 0);
            Borrow(startup, autoCheck, new Padding(Px(Indent), 0, 0, Px(8)), width - Px(Indent));
            Borrow(startup, noUac, Padding.Empty, 0);

            // Tools: the Windows Update service, and the entries of a Tools folder next to wumgr.exe if there is one
            page.Controls.Add(Header(Translate.fmt("menu_tools"), false));
            CheckBox chkWuAu = new CheckBox { Text = Translate.fmt("menu_wuau").Replace("&", ""), AutoSize = true, Margin = Padding.Empty };
            chkWuAu.Checked = main.IsWuAuServEnabled();
            chkWuAu.Click += delegate
            {
                main.SetWuAuServ(chkWuAu.Checked);
                chkWuAu.Checked = main.IsWuAuServEnabled(); // shows what the service really is, if it could not be changed
            };
            page.Controls.Add(chkWuAu);

            // downloaded updates: their size, and a button that deletes them
            TableLayoutPanel cache = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, Px(8), 0, 0), Dock = DockStyle.Fill };
            cache.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            cache.ColumnStyles.Add(new ColumnStyle());
            page.Controls.Add(cache);
            lblCache = new Label { Text = Translate.fmt("lbl_dl_cache", "..."), AutoSize = true, Anchor = AnchorStyles.Left, MaximumSize = new Size(width - Px(110), 0), Margin = Padding.Empty };
            cache.Controls.Add(lblCache, 0, 0);
            lnkCacheParts = new LinkLabel { Text = "", AutoSize = true, Anchor = AnchorStyles.Left, MaximumSize = new Size(width - Px(110), 0), Margin = Padding.Empty, LinkArea = new LinkArea(0, 0) };
            lnkCacheParts.LinkClicked += (s, e) => Program.OpenUrl((string)e.Link.LinkData); // opens the folder in Explorer
            cache.Controls.Add(lnkCacheParts, 0, 1);
            btnClean = new Button { Text = Translate.fmt("btn_clean"), AutoSize = true, MinimumSize = new Size(Px(88), 0), Anchor = AnchorStyles.Right, Margin = Padding.Empty, Enabled = false };
            btnClean.Click += btnClean_Click;
            cache.Controls.Add(btnClean, 1, 0);
            cache.SetRowSpan(btnClean, 2);
            Shown += async delegate { await ShowCacheSize(); };

            // the update history: how many entries, and a button that resets Windows Update's database
            TableLayoutPanel history = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, Px(8), 0, 0), Dock = DockStyle.Fill };
            history.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            history.ColumnStyles.Add(new ColumnStyle());
            page.Controls.Add(history);
            lblHistory = new Label { Text = Translate.fmt("lbl_reset_hist", main.HistoryCount), AutoSize = true, Anchor = AnchorStyles.Left, MaximumSize = new Size(width - Px(110), 0), Margin = Padding.Empty };
            history.Controls.Add(lblHistory, 0, 0);
            btnReset = new Button { Text = Translate.fmt("btn_reset_hist"), AutoSize = true, MinimumSize = new Size(Px(88), 0), Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            btnReset.Enabled = MiscFunc.IsAdministrator();
            if (!btnReset.Enabled)
                mToolTip.SetToolTip(lblHistory, Translate.fmt("msg_reset_admin"));
            btnReset.Click += btnReset_Click;
            history.Controls.Add(btnReset, 1, 0);

            List<ToolStripMenuItem> tools = main.GetTools();
            if (tools.Count > 0)
            {
                FlowLayoutPanel toolButtons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MaximumSize = new Size(width, 0), Margin = new Padding(0, Px(10), 0, 0) };
                page.Controls.Add(toolButtons);
                foreach (ToolStripMenuItem tool in tools)
                {
                    Button btn = new Button { Text = tool.Text, AutoSize = true, MinimumSize = new Size(Px(88), 0), Margin = new Padding(0, 0, Px(6), Px(6)) };
                    ToolStripMenuItem item = tool;
                    if (item.DropDownItems.Count == 0)
                        btn.Click += delegate { item.PerformClick(); };
                    else
                    {
                        // an entry with entries of its own opens them as a menu below its button
                        ContextMenuStrip menu = new ContextMenuStrip();
                        ToolStripItem[] entries = new ToolStripItem[item.DropDownItems.Count];
                        item.DropDownItems.CopyTo(entries, 0);
                        menu.Items.AddRange(entries);
                        btn.Text += " ▾";
                        btn.Click += delegate { menu.Show(btn, new Point(0, btn.Height)); };
                        btn.Disposed += delegate { menu.Dispose(); };
                    }
                    toolButtons.Controls.Add(btn);
                }
            }

            // About on the left and Close on the right, below a little air
            TableLayoutPanel bottom = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, Px(20), 0, 0), Dock = DockStyle.Fill };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle());
            page.Controls.Add(bottom);
            LinkLabel lnkAbout = new LinkLabel { Text = Translate.fmt("menu_about").Replace("&", ""), AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
            lnkAbout.LinkClicked += delegate { main.ShowAbout(); };
            bottom.Controls.Add(lnkAbout, 0, 0);
            btnClose = new Button { Text = Translate.fmt("lbl_close"), AutoSize = true, MinimumSize = new Size(Px(88), 0), DialogResult = DialogResult.OK };
            btnClose.Anchor = AnchorStyles.Right;
            btnClose.Margin = Padding.Empty;
            bottom.Controls.Add(btnClose, 1, 0);
            AcceptButton = CancelButton = btnClose;
            ActiveControl = btnClose; // otherwise the language list opens focused, with its text highlighted

            LoadValues();

            dlLang.SelectedIndexChanged += delegate { main.SetConfig("Lang", ((LangItem)dlLang.SelectedItem).Code); };
            chkNewVersion.Click += delegate { main.SetCheckNewVersion(chkNewVersion.Checked); };
            chkRestorePoint.Click += delegate { main.SetConfig("RestorePoint", chkRestorePoint.Checked ? "1" : "0"); };

            ApplyTheme();
        }

        private int Px(int logical) { return LogicalToDeviceUnits(logical); }

        private Label Header(string text, bool first)
        {
            return new Label { Text = text.Replace("&", ""), Font = mHeaderFont, AutoSize = true, Margin = new Padding(0, first ? 0 : Px(22), 0, Px(8)) };
        }

        private void Borrow(TableLayoutPanel page, Control ctl, Padding margin, int width)
        {
            mBorrowed.Add(new Borrowed { Ctl = ctl, Parent = ctl.Parent, Location = ctl.Location, Size = ctl.Size, Anchor = ctl.Anchor, Margin = ctl.Margin, AutoSize = ctl.AutoSize });
            ctl.Parent.Controls.Remove(ctl);
            ctl.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            ctl.Margin = margin;
            if (width > 0)
                ctl.Width = width;
            page.Controls.Add(ctl);
        }

        private void LoadValues()
        {
            string current = mMain.GetConfig("Lang", "");
            List<LangItem> items = new List<LangItem>();
            items.Add(new LangItem { Code = "", Name = Translate.fmt("lbl_lang_auto", CultureInfo.CurrentUICulture.NativeName) });
            foreach (string code in Translate.Languages)
            {
                if (code.Length == 0)
                    continue;
                string name = code;
                try { name = CultureInfo.GetCultureInfo(code).NativeName; } catch { } // unknown code, show it as is
                if (name.Length > 0)
                    name = char.ToUpper(name[0]) + name.Substring(1);
                items.Add(new LangItem { Code = code, Name = name });
            }
            // a language set by hand in wumgr.ini that has no section
            if (current.Length > 0 && !items.Exists(i => i.Code.Equals(current, StringComparison.OrdinalIgnoreCase)))
                items.Add(new LangItem { Code = current, Name = current });

            foreach (LangItem item in items)
            {
                dlLang.Items.Add(item);
                if (item.Code.Equals(current, StringComparison.OrdinalIgnoreCase))
                    dlLang.SelectedItem = item;
            }
            if (dlLang.SelectedIndex < 0)
                dlLang.SelectedIndex = 0;

            chkNewVersion.Checked = MiscFunc.parseInt(mMain.GetConfig("CheckNewVersion", "0")) != 0;
            chkRestorePoint.Checked = MiscFunc.parseInt(mMain.GetConfig("RestorePoint", "0")) != 0;
        }

        private async Task ShowCacheSize()
        {
            UpdateCache.Sizes sizes = await mMain.MeasureDownloadsAsync();
            if (IsDisposed)
                return;
            string windows = TransferMeter.Size(sizes.Windows), wumgr = TransferMeter.Size(sizes.WuMgr);
            lblCache.Text = Translate.fmt("lbl_dl_cache", TransferMeter.Size(sizes.Total));
            string parts = Translate.fmt("lbl_dl_cache_parts", windows, wumgr);
            lnkCacheParts.Text = parts;
            // the two sizes open their folders
            lnkCacheParts.Links.Clear();
            int at = parts.IndexOf(windows);
            int at2 = parts.IndexOf(wumgr, at < 0 ? 0 : at + windows.Length);
            string wumgrPath = mMain.DownloadPath;
            if (at >= 0 && Directory.Exists(UpdateCache.WindowsPath))
                lnkCacheParts.Links.Add(at, windows.Length, UpdateCache.WindowsPath);
            if (at2 >= 0 && Directory.Exists(wumgrPath))
                lnkCacheParts.Links.Add(at2, wumgr.Length, wumgrPath);
            mToolTip.SetToolTip(lnkCacheParts, UpdateCache.WindowsPath + "\r\n" + wumgrPath);
            btnClean.Enabled = sizes.Total > 0;
        }

        private async void btnClean_Click(object sender, EventArgs e)
        {
            if (mMain.IsAgentBusy())
            {
                MessageBox.Show(this, Translate.fmt("msg_clean_busy"), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, Translate.fmt("msg_clean_ask"), Program.mName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            btnClean.Enabled = btnClose.Enabled = false;
            lnkCacheParts.Links.Clear();
            lnkCacheParts.Text = "";
            lblCache.Text = Translate.fmt("lbl_clean_running");
            Cursor = Cursors.WaitCursor;
            try
            {
                await mMain.CleanDownloadsAsync();
            }
            finally
            {
                if (!IsDisposed)
                {
                    Cursor = Cursors.Default;
                    btnClose.Enabled = true;
                }
            }
            if (!IsDisposed)
                await ShowCacheSize();
        }

        private async void btnReset_Click(object sender, EventArgs e)
        {
            if (mMain.IsAgentBusy())
            {
                MessageBox.Show(this, Translate.fmt("msg_clean_busy"), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, Translate.fmt("msg_reset_ask"), Program.mName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            btnReset.Enabled = btnClean.Enabled = btnClose.Enabled = false;
            lblHistory.Text = Translate.fmt("lbl_reset_running");
            Cursor = Cursors.WaitCursor;
            try
            {
                await mMain.ResetHistoryAsync();
            }
            finally
            {
                if (!IsDisposed)
                {
                    Cursor = Cursors.Default;
                    btnClose.Enabled = btnReset.Enabled = true;
                    lblHistory.Text = Translate.fmt("lbl_reset_hist", mMain.HistoryCount);
                }
            }
            if (!IsDisposed)
                await ShowCacheSize();
        }

        private void ApplyTheme()
        {
            Theme.Apply(this);
            Theme.SetTitleBar(Handle);
            lblLangNote.ForeColor = Theme.Dark ? Theme.DimText : SystemColors.GrayText;
        }

        // gives the startup controls back to the main window
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (Borrowed b in mBorrowed)
            {
                b.Ctl.Parent.Controls.Remove(b.Ctl);
                b.Ctl.Anchor = b.Anchor;
                b.Ctl.Margin = b.Margin;
                b.Ctl.AutoSize = b.AutoSize;
                b.Ctl.Location = b.Location;
                b.Ctl.Size = b.Size;
                b.Parent.Controls.Add(b.Ctl);
                Theme.Apply(b.Ctl);
            }
            mHeaderFont.Dispose();
            base.OnFormClosed(e);
        }
    }
}
