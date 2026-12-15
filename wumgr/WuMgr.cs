using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WUApiLib;//this is required to use the Interfaces given by microsoft. 
using System.Collections;
using Microsoft.Win32;
using System.Security.AccessControl;
using System.Runtime.InteropServices;
using System.IO;
using System.Diagnostics;
using System.Globalization;

namespace wumgr
{
    public partial class WuMgr : Form
    {

        WuAgent agent;

        void LineLogger(object sender, AppLog.LogEventArgs args)
        {
            logBox.AppendText(args.line + Environment.NewLine);
            logBox.ScrollToCaret();
        }

        private bool allowshowdisplay = true;

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(allowshowdisplay ? value : allowshowdisplay);
        }

        private bool mSuspendUpdate = false;
        GPO.Respect mGPORespect = GPO.Respect.Unknown;
        float mWinVersion = 0.0f;

        enum AutoUpdateOptions
        {
            No = 0,
            EveryDay,
            EveryWeek,
            EveryMonth
        }

        AutoUpdateOptions AutoUpdate = AutoUpdateOptions.No;
        int IdleDelay = 0;
        DateTime LastCheck = DateTime.MaxValue;

        float mSearchBoxHeight = 0.0f;
        string mSearchFilter = null;
        bool bUpdateList = false;

        public WuMgr()
        {
            InitializeComponent();

            //notifyIcon1.Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
            notifyIcon.Text = Program.mName;

            if (Program.TestArg("-tray"))
            {
                allowshowdisplay = false;
                notifyIcon.Visible = true;
            }

            if(!MiscFunc.IsRunningAsUwp())
                this.Text = string.Format("{0} v{1}", Program.mName, Program.mVersion);

            Localize();
            // changed to high res option for high res DPI awareness
            SetButtonImages(DeviceDpi);

            AppLog.Logger += LineLogger;

            foreach (string line in AppLog.GetLog())
                logBox.AppendText(line + Environment.NewLine);
            logBox.ScrollToCaret();

            ContextMenuStrip logMenu = new ContextMenuStrip();
            ToolStripMenuItem logCopy = new ToolStripMenuItem(Translate.fmt("lbl_copy"), null, (s, e) => {
                // the whole log when nothing is selected
                string text = logBox.SelectionLength > 0 ? logBox.SelectedText : logBox.Text;
                if (text.Length > 0)
                    Clipboard.SetText(text);
            });
            logMenu.Items.Add(logCopy);
            logMenu.Items.Add(Translate.fmt("lbl_all"), null, (s, e) => logBox.SelectAll());
            logMenu.Opening += (s, e) => logCopy.Text = Translate.fmt(logBox.SelectionLength > 0 ? "lbl_copy" : "lbl_copy_all");
            logBox.ContextMenuStrip = logMenu;

            ContextMenuStrip listMenu = new ContextMenuStrip();
            ToolStripMenuItem listDetails = new ToolStripMenuItem(Translate.fmt("lbl_details_menu"), null, (s, e) => ShowDetails(updateView.FocusedItem ?? (updateView.SelectedItems.Count > 0 ? updateView.SelectedItems[0] : null)));
            listDetails.Font = new Font(listDetails.Font, FontStyle.Bold); // what a double click does
            listMenu.Items.Add(listDetails);
            listMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem listCopy = new ToolStripMenuItem(Translate.fmt("lbl_copy"), null, (s, e) => CopySelectedUpdates());
            listMenu.Items.Add(listCopy);
            ToolStripMenuItem listExport = new ToolStripMenuItem(Translate.fmt("lbl_export_csv"), null, (s, e) => ExportCsv());
            listMenu.Items.Add(listExport);
            listMenu.Opening += (s, e) => { listDetails.Enabled = updateView.SelectedItems.Count > 0; listCopy.Enabled = updateView.SelectedItems.Count > 0; listExport.Enabled = updateView.Items.Count > 0; };
            updateView.ContextMenuStrip = listMenu;
            updateView.ItemDoubleClicked += (s, item) => ShowDetails(item);

            // the gap above the log box works as a splitter to resize it
            panelList.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && OnLogSplitter(e.Y)) mLogDragOffset = logBox.Top - e.Y; };
            panelList.MouseUp += (s, e) => mLogDragOffset = null;
            panelList.SizeChanged += (s, e) => SetLogHeight((int)panelList.RowStyles[3].Height);
            panelList.MouseLeave += (s, e) => { if (mLogDragOffset == null) panelList.Cursor = Cursors.Default; };
            panelList.MouseMove += (s, e) => {
                if (mLogDragOffset != null)
                    SetLogHeight(panelList.ClientSize.Height - (e.Y + mLogDragOffset.Value) - logBox.Margin.Bottom);
                else
                    panelList.Cursor = OnLogSplitter(e.Y) ? Cursors.HSplit : Cursors.Default;
            };


            agent = WuAgent.GetInstance();
            agent.Progress += OnProgress;
            agent.UpdatesChaged += OnUpdates;
            agent.Finished += OnFinished;

            if (!agent.IsActive())
            {
                if (MessageBox.Show(Translate.fmt("msg_wuau"), Program.mName, MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    agent.EnableWuAuServ();
                    agent.Init();
                }
            }

            mSuspendUpdate = true;
            chkDrivers.CheckState = (CheckState)GPO.GetDriverAU();

            mGPORespect = GPO.GetRespect();
            mWinVersion = GPO.GetWinVersion();

            if (mWinVersion < 10) // 8.1 or below
                chkHideWU.Enabled = false;
            chkHideWU.Checked = GPO.IsUpdatePageHidden();

            if (mGPORespect == GPO.Respect.Partial || mGPORespect == GPO.Respect.None)
                radSchedule.Enabled = radDownload.Enabled = radNotify.Enabled = false;
            else if (mGPORespect == GPO.Respect.Unknown)
                AppLog.Line("Unrecognized Windows Edition, respect for GPO settings is unknown.");

            if (mGPORespect == GPO.Respect.None)
                chkBlockMS.Enabled = false;
            chkBlockMS.CheckState = (CheckState)GPO.GetBlockMS();

            int day, time;
            switch (GPO.GetAU(out day, out time))
            {
                case GPO.AUOptions.Default: radDefault.Checked = true; break;
                case GPO.AUOptions.Disabled: radDisable.Checked = true; break;
                case GPO.AUOptions.Notification: radNotify.Checked = true; break;
                case GPO.AUOptions.Download: radDownload.Checked = true; break;
                case GPO.AUOptions.Scheduled: radSchedule.Checked = true; break;
            }
            try{
                dlShDay.SelectedIndex = day; dlShTime.SelectedIndex = time;
            }catch{ }

            if (mWinVersion >= 10) // 10 or abive
                chkDisableAU.Checked = GPO.GetDisableAU();

            if (mWinVersion < 6.2) // win 7 or below
                chkStore.Enabled = false;
            chkStore.Checked = GPO.GetStoreAU();

            try{
                dlAutoCheck.SelectedIndex = MiscFunc.parseInt(GetConfig("AutoUpdate", "0"));
            }catch{ }
            chkAutoRun.Checked = Program.IsAutoStart();
            if (MiscFunc.IsRunningAsUwp() && chkAutoRun.CheckState == CheckState.Checked)
                chkAutoRun.Enabled = false;
            IdleDelay = MiscFunc.parseInt(GetConfig("IdleDelay", "20"));
            chkNoUAC.Checked = Program.IsSkipUacRun();
            chkNoUAC.Enabled = MiscFunc.IsAdministrator();
            chkNoUAC.Visible = chkNoUAC.Enabled || chkNoUAC.Checked || !MiscFunc.IsRunningAsUwp();


            chkOffline.Checked = MiscFunc.parseInt(GetConfig("Offline", "0")) != 0;
            chkDownload.Checked = MiscFunc.parseInt(GetConfig("Download", "1")) != 0;
            chkManual.Checked = MiscFunc.parseInt(GetConfig("Manual", "0")) != 0;
            if (!MiscFunc.IsAdministrator())
            {
                if (MiscFunc.IsRunningAsUwp())
                {
                    chkOffline.Enabled = false;
                    chkOffline.Checked = false;

                    chkManual.Enabled = false;
                    chkManual.Checked = true;
                }
                chkMsUpd.Enabled = false;
            }
            chkMsUpd.Checked = agent.IsActive() && agent.TestService(WuAgent.MsUpdGUID);

            // Note: when running in the UWP sandbox we cant write the real registry even as admins
            if (!MiscFunc.IsAdministrator() || MiscFunc.IsRunningAsUwp())
            {
                foreach (Control ctl in tabAU.Controls)
                    ctl.Enabled = false;
            }

            chkOld.Checked = MiscFunc.parseInt(GetConfig("IncludeOld", "0")) != 0;
            int deferIndex = Array.IndexOf(mDeferOptions, MiscFunc.parseInt(GetConfig("DeferDays", "0")));
            dlDefer.SelectedIndex = deferIndex == -1 ? 0 : deferIndex;
            chkDeferDefs.Checked = MiscFunc.parseInt(GetConfig("DeferDefinitions", "0")) == 0;
            string source = GetConfig("Source", "Windows Update");

            string Online = Program.GetArg("-online");
            if (Online != null)
            {
                chkOffline.Checked = false;
                if (Online.Length > 0)
                    source = agent.GetServiceName(Online, true);
            }

            string Offline = Program.GetArg("-offline");
            if (Offline != null)
            {
                chkOffline.Checked = true;
                if (Offline.Equals("download", StringComparison.CurrentCultureIgnoreCase))
                    chkDownload.Checked = true;
                else if (Offline.Equals("no_download", StringComparison.CurrentCultureIgnoreCase))
                    chkDownload.Checked = false;
            }

            if (Program.TestArg("-manual"))
                chkManual.Checked = true;

            try {
                LastCheck = MiscFunc.parseDate(GetConfig("LastCheck", "")).Value;
                AppLog.Line("Last Checked for updates: {0}", MiscFunc.showDate(LastCheck));
            } catch {
                LastCheck = DateTime.Now;
            }

            LoadProviders(source);

            // stored unscaled so it can be rescaled for the current DPI
            mSearchBoxHeight = this.panelList.RowStyles[2].Height * 96 / DeviceDpi;
            this.panelList.RowStyles[2].Height = 0;

            chkGrupe.Checked = MiscFunc.parseInt(GetConfig("GroupUpdates", "1")) != 0;
            updateView.ShowGroups = chkGrupe.Checked;

            mSuspendUpdate = false;


            if (Program.TestArg("-provisioned"))
                tabs.Enabled = false;



            ToolStripMenuItem menuSettings = new ToolStripMenuItem(Translate.fmt("menu_settings"), null, delegate { ShowSettings(); });
            ToolStripMenuItem menuAbout = new ToolStripMenuItem(Translate.fmt("menu_about"), null, menuAbout_Click);
            ToolStripMenuItem menuExit = new ToolStripMenuItem(Translate.fmt("menu_exit"), null, menuExit_Click);

            notifyIcon.ContextMenuStrip = new ContextMenuStrip();
            notifyIcon.ContextMenuStrip.Items.AddRange(new ToolStripItem[] { menuSettings, menuAbout, new ToolStripSeparator(), menuExit });

            AddSettingsLink();

            // the scroll bar theme is lost when a control recreates its handle
            updateView.HandleCreated += (s, e) => Theme.SetScrollBars(updateView);
            logBox.HandleCreated += (s, e) => Theme.SetScrollBars(logBox);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            ApplyTheme();


            UpdateCounts();
            SwitchList(UpdateLists.UpdateHistory);

            doUpdte = Program.TestArg("-update");

            mTimer = new Timer();
            mTimer.Interval = 250; // 4 times per second
            mTimer.Tick += OnTimedEvent;
            mTimer.Enabled = true;

            Program.ipc.PipeMessage += new PipeIPC.DelegateMessage(PipesMessageHandler);
            Program.ipc.Listen();
        }

        private void PipesMessageHandler(PipeIPC.PipeServer pipe, string data)
        {
            if (data.Equals("show", StringComparison.CurrentCultureIgnoreCase))
            {
                notifyIcon_BalloonTipClicked(null, null);
                pipe.Send("ok");
            }
            else
            {
                pipe.Send("unknown");
            }
        }

        private static Timer mTimer = null;
        private bool doUpdte = false;
        private DateTime LastBaloon = DateTime.MinValue;

        private void OnTimedEvent(Object source, EventArgs e)
        {
            CheckNewVersion();

            bool updateNow = false;
            if (notifyIcon.Visible)
            { 
                int daysDue = GetAutoUpdateDue();
                if (daysDue != 0 && !agent.IsBusy())
                {
                    // ensure we only start a check when user is not doing anything
                    uint idleTime = MiscFunc.GetIdleTime();
                    if (IdleDelay * 60 < idleTime)
                    {
                        AppLog.Line("Starting automatic search for updates.");
                        updateNow = true;
                    }
                    else if(daysDue > GetGraceDays())
                    {
                        if (LastBaloon < DateTime.Now.AddHours(-4))
                        {
                            LastBaloon = DateTime.Now;
                            notifyIcon.ShowBalloonTip(int.MaxValue, Translate.fmt("cap_chk_upd"), Translate.fmt("msg_chk_upd", Program.mName, daysDue), ToolTipIcon.Warning);
                        }
                    }
                }

                // deferred updates are not announced until their deferral period is over
                int newCount = agent.mPendingUpdates.Count(u => !IsDeferred(u));
                if (newCount > 0)
                {
                    if (LastBaloon < DateTime.Now.AddHours(-4))
                    {
                        LastBaloon = DateTime.Now;
                        notifyIcon.ShowBalloonTip(int.MaxValue, Translate.fmt("cap_new_upd"), Translate.fmt("msg_new_upd", Program.mName, newCount), ToolTipIcon.Info);
                    }
                }
            }

            // no new search while an error box is open, a failing search would stack up error boxes
            if ((doUpdte || updateNow) && !ResultShown && agent.IsActive())
            {
                doUpdte = false;
                if (chkOffline.Checked)
                    agent.SearchForUpdates(chkDownload.Checked, chkOld.Checked);
                else
                    agent.SearchForUpdates(dlSource.Text, chkOld.Checked);
            }

            if (bUpdateList)
            {
                bUpdateList = false;
                LoadList();
            }

            ShowWaitingTime();

            if (checkChecks)
                UpdateState();
        }

        private void WuMgr_Load(object sender, EventArgs e)
        {
            // changed from hard coded value
            this.Width = LogicalToDeviceUnits(900);
            LoadLayout();
        }

        private void SetButtonImages(int dpi)
        {
            Size size = new Size(25 * dpi / 96, 25 * dpi / 96);
            btnSearch.Image = Theme.ScaleImage(global::wumgr.Properties.Resources.icons8_available_updates_32, size);
            btnInstall.Image = Theme.ScaleImage(global::wumgr.Properties.Resources.icons8_software_installer_32, size);
            btnDownload.Image = Theme.ScaleImage(global::wumgr.Properties.Resources.icons8_downloading_updates_32, size);
            btnUnInstall.Image = Theme.ScaleImage(global::wumgr.Properties.Resources.icons8_trash_32, size);
            btnHide.Image = Theme.ScaleImage(global::wumgr.Properties.Resources.icons8_hide_32, size);
            btnGetLink.Image = Theme.ScaleImage(global::wumgr.Properties.Resources.icons8_link_32, size);
            btnCancel.Image = Theme.ScaleImage(global::wumgr.Properties.Resources.icons8_cancel_32, size);
        }

        private void ApplyTheme()
        {
            // 0 light, 1 dark, anything else follows the Windows setting until the box is clicked
            int mode = MiscFunc.parseInt(GetConfig("DarkMode", "2"));
            bool dark = mode == 1 || (mode != 0 && Theme.IsSystemDark());
            chkDark.Checked = dark;
            if (dark == Theme.Dark)
                return;

            Theme.Dark = dark;
            Theme.Apply(this);
            Theme.SetToolTip(toolTip);
            Theme.SetTitleBar(this.Handle);
            Theme.SetScrollBars(updateView);
            Theme.SetScrollBars(logBox);
            // the sunken border is drawn white on a dark background
            logBox.BorderStyle = dark ? BorderStyle.None : BorderStyle.Fixed3D;
            SetButtonImages(DeviceDpi);
            bUpdateList = true;
        }

        private void chkDark_Click(object sender, EventArgs e)
        {
            SetConfig("DarkMode", chkDark.Checked ? "1" : "0");
            ApplyTheme();
        }

        // Windows switched between light and dark app mode
        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General)
                ApplyTheme();
        }

        // button images are not rescaled by WinForms when the window moves to a monitor with a different DPI
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            SetButtonImages(e.DeviceDpiNew);
        }

        // window position in screen pixels, sizes in 96 DPI units so they fit any scaling
        private void LoadLayout()
        {
            string[] bounds = GetConfig("WindowBounds", "").Split(',');
            if (bounds.Length == 4)
            {
                Rectangle rect = new Rectangle(MiscFunc.parseInt(bounds[0]), MiscFunc.parseInt(bounds[1]),
                    LogicalToDeviceUnits(MiscFunc.parseInt(bounds[2])), LogicalToDeviceUnits(MiscFunc.parseInt(bounds[3])));
                // only restore it when it is still visible, e.g. a monitor may have been removed
                if (rect.Width > 0 && rect.Height > 0 && Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(rect)))
                {
                    this.StartPosition = FormStartPosition.Manual;
                    this.Bounds = rect;
                }
            }
            if (MiscFunc.parseInt(GetConfig("WindowMaximized", "0")) != 0)
                this.WindowState = FormWindowState.Maximized;

            int logHeight = MiscFunc.parseInt(GetConfig("LogHeight", "0"));
            // not limited to the current size yet, the window gets its final size later; SizeChanged keeps it in range
            // a readable log by default (about 9 lines), and never smaller than about 5 lines
            panelList.RowStyles[3].Height = LogicalToDeviceUnits(Math.Max(LogMinHeight, logHeight > 0 ? logHeight : 150));

            string[] columns = GetConfig("Columns", "").Split('|');
            if (columns.Length == updateView.Columns.Count)
            {
                for (int i = 0; i < columns.Length; i++)
                {
                    string[] col = columns[i].Split(':');
                    if (col.Length != 2)
                        return;
                    int width = MiscFunc.parseInt(col[0]);
                    if (width > 0)
                        updateView.Columns[i].Width = LogicalToDeviceUnits(width);
                }
                // display indexes are set in order of position so they do not push each other around
                foreach (int i in Enumerable.Range(0, columns.Length).OrderBy(i => MiscFunc.parseInt(columns[i].Split(':')[1])))
                {
                    int index = MiscFunc.parseInt(columns[i].Split(':')[1]);
                    if (index >= 0 && index < updateView.Columns.Count)
                        updateView.Columns[i].DisplayIndex = index;
                }
            }
        }

        private int? mLogDragOffset = null;

        private bool OnLogSplitter(int y)
        {
            return y >= logBox.Top - logBox.Margin.Top - updateView.Margin.Bottom && y < logBox.Top;
        }

        // height of the log row in pixels, kept between a few lines and most of the list area
        private const int LogMinHeight = 80;

        private void SetLogHeight(int height)
        {
            int min = LogicalToDeviceUnits(LogMinHeight);
            int max = Math.Max(min, panelList.ClientSize.Height - LogicalToDeviceUnits(150));
            panelList.RowStyles[3].Height = Math.Max(min, Math.Min(max, height));
        }

        private void SaveLayout()
        {
            SetConfig("LogHeight", ((int)panelList.RowStyles[3].Height * 96 / DeviceDpi).ToString());

            Rectangle rect = this.WindowState == FormWindowState.Normal ? this.Bounds : this.RestoreBounds;
            int dpi = DeviceDpi;
            SetConfig("WindowBounds", string.Format("{0},{1},{2},{3}", rect.X, rect.Y, rect.Width * 96 / dpi, rect.Height * 96 / dpi));
            SetConfig("WindowMaximized", this.WindowState == FormWindowState.Maximized ? "1" : "0");

            List<string> columns = new List<string>();
            foreach (ColumnHeader col in updateView.Columns)
                columns.Add(string.Format("{0}:{1}", col.Width * 96 / dpi, col.DisplayIndex));
            SetConfig("Columns", string.Join("|", columns));
        }

        // a window started without the foreground right (e.g. through the no UAC scheduled task) opens behind other windows
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            this.Activate();
            if (Form.ActiveForm != this)
            {
                this.TopMost = true;
                this.TopMost = false;
            }
        }

        private int GetAutoUpdateDue()
        {
            try
            {
                DateTime NextUpdate = DateTime.MaxValue;
                switch (AutoUpdate)
                {
                    case AutoUpdateOptions.EveryDay: NextUpdate = LastCheck.AddDays(1); break;
                    case AutoUpdateOptions.EveryWeek: NextUpdate = LastCheck.AddDays(7); break;
                    case AutoUpdateOptions.EveryMonth: NextUpdate = LastCheck.AddMonths(1); break;
                }
                if (NextUpdate >= DateTime.Now)
                    return 0;
                return (int)Math.Ceiling((DateTime.Now - NextUpdate).TotalDays);
            }
            catch
            {
                LastCheck = DateTime.Now;
                return 0;
            }
        }

        private int GetGraceDays()
        {
            switch (AutoUpdate)
            {
                case AutoUpdateOptions.EveryMonth: return 15;
                default: return 3;
            }
        }

        private void WuMgr_FormClosing(object sender, FormClosingEventArgs e)
        {
            // the form is only visible when there is a layout to save, it stays hidden when started in the tray
            if (allowshowdisplay)
                SaveLayout();

            if (notifyIcon.Visible && allowshowdisplay)
            {
                e.Cancel = true;
                allowshowdisplay = false;
                this.Hide();
                return;
            }

            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            agent.Progress -= OnProgress;
            agent.UpdatesChaged -= OnUpdates;
            agent.Finished -= OnFinished;
        }

        private void notifyIcon1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (allowshowdisplay)
            {
                allowshowdisplay = false;
                this.Hide();
            }
            else
            {
                allowshowdisplay = true;
                this.Show();
            }
        }

        private void LoadProviders(string source = null)
        {
            dlSource.Items.Clear();
            for (int i = 0; i < agent.mServiceList.Count; i++)
            {
                string service = agent.mServiceList[i];
                dlSource.Items.Add(service);

                if (source != null && service.Equals(source, StringComparison.CurrentCultureIgnoreCase))
                    dlSource.SelectedIndex = i;
            }
        }

        void UpdateCounts()
        {
            btnWinUpd.Text = Translate.fmt("lbl_fnd_upd", agent.mPendingUpdates.Count);
            btnInstalled.Text = Translate.fmt("lbl_inst_upd", agent.mInstalledUpdates.Count);
            btnHidden.Text = Translate.fmt("lbl_block_upd", agent.mHiddenUpdates.Count);
            btnHistory.Text = Translate.fmt("lbl_old_upd", agent.mUpdateHistory.Count);
        }

        void LoadList()
        {
            ignoreChecks = true;
            updateView.CheckBoxes = CurrentList != UpdateLists.UpdateHistory;
            ignoreChecks = false;
            updateView.ForeColor = updateView.CheckBoxes && !agent.IsValid() ? Theme.ListDimText : Theme.ListText;

            switch (CurrentList)
            {
                case UpdateLists.PendingUpdates:    LoadList(agent.mPendingUpdates); break;
                case UpdateLists.InstaledUpdates:   LoadList(agent.mInstalledUpdates); break;
                case UpdateLists.HiddenUpdates:     LoadList(agent.mHiddenUpdates); break;
                case UpdateLists.UpdateHistory:     LoadList(agent.mUpdateHistory); break;
            }
        }

        void LoadList(List<MsUpdate> List)
        {
            // the per update settings, read once instead of several times for every update
            IniFile ini = IniFile.Load(Program.wrkPath + @"\Updates.ini");

            updateView.Items.Clear();
            List<ListViewItem> items = new List<ListViewItem>();
            for (int i = 0; i < List.Count; i++)
            {
                MsUpdate Update = List[i];
                string State = "";
                switch (Update.State)
                {
                    case MsUpdate.UpdateState.History:
                        switch ((OperationResultCode)Update.ResultCode)
                        {
                            case OperationResultCode.orcNotStarted: State = Translate.fmt("stat_not_start"); break;
                            case OperationResultCode.orcInProgress: State = Translate.fmt("stat_in_prog"); break;
                            case OperationResultCode.orcSucceeded: State = Translate.fmt("stat_success"); break;
                            case OperationResultCode.orcSucceededWithErrors: State = Translate.fmt("stat_success_2"); break;
                            case OperationResultCode.orcFailed: State = Translate.fmt("stat_failed"); break;
                            case OperationResultCode.orcAborted: State = Translate.fmt("stat_abbort"); break;
                        }
                        State += " (0x" + String.Format("{0:X8}", Update.HResult) + ")";
                        break;

                    default:
                        if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Beta) != 0)
                            State = Translate.fmt("stat_beta" + " ");

                        if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Installed) != 0)
                        {
                            State += Translate.fmt("stat_install");
                            if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Uninstallable) != 0)
                                State += " " + Translate.fmt("stat_rem");
                        }
                        else if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Hidden) != 0)
                        {
                            State += Translate.fmt("stat_block"); 
                            if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Downloaded) != 0)
                                State += " " + Translate.fmt("stat_dl");
                        }
                        else
                        {
                            if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Downloaded) != 0)
                                State += Translate.fmt("stat_dl");
                            else
                                State += Translate.fmt("stat_pending");
                            if ((Update.Attributes & (int)MsUpdate.UpdateAttr.AutoSelect) != 0)
                                State += " " + Translate.fmt("stat_sel");
                            if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Mandatory) != 0)
                                State += " " + Translate.fmt("stat_mand");
                        }

                        if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Exclusive) != 0)
                            State += ", " + Translate.fmt("stat_excl");

                        if ((Update.Attributes & (int)MsUpdate.UpdateAttr.Reboot) != 0)
                            State += ", " + Translate.fmt("stat_reboot");

                        if (CurrentList == UpdateLists.PendingUpdates && IsDeferred(Update))
                            State = Translate.fmt("stat_deferred", MiscFunc.showDate(DeferredUntil(Update))) + ", " + State;
                        break;
                }


                string[] strings = new string[] {
                    Update.Title,
                    Update.Category,
                    CurrentList == UpdateLists.UpdateHistory ? Update.ApplicationID : Update.KB,
                    MiscFunc.showDate(Update.Date),
                    FileOps.FormatSize(Update.Size),
                    State};

                if (mSearchFilter != null)
                {
                    bool match = false;
                    foreach (string str in strings)
                    {
                        if (str.IndexOf(mSearchFilter, StringComparison.CurrentCultureIgnoreCase) != -1)
                        {
                            match = true;
                            break;
                        }
                    }
                    if (!match)
                        continue;
                }

                ListViewItem item = new ListViewItem(strings);
                item.SubItems[3].Tag = Update.Date;
                item.SubItems[4].Tag = Update.Size;


                item.Tag = Update;

                if (CurrentList == UpdateLists.PendingUpdates)
                {
                    if (MiscFunc.parseInt(ini.Get(Update.KB, "BlackList", "0")) != 0)
                        item.Font = new Font(item.Font.FontFamily, item.Font.Size, FontStyle.Strikeout);
                    else if (MiscFunc.parseInt(ini.Get(Update.KB, "Select", "0")) != 0)
                        item.Checked = true;

                    if (IsDeferred(Update))
                        item.ForeColor = Theme.ListDimText;
                }
                else if (CurrentList == UpdateLists.InstaledUpdates)
                {
                    if (MiscFunc.parseInt(ini.Get(Update.KB, "Remove", "0")) != 0)
                        item.Checked = true;
                }

                string colorStr = ini.Get(Update.KB, "Color", "");
                if (colorStr.Length > 0)
                {
                    Color? color = MiscFunc.parseColor(colorStr);
                    if (color != null)
                    {
                        item.BackColor = (Color)color;
                        // custom colors are picked for black text
                        if (Theme.Dark)
                            item.ForeColor = Color.Black;
                    }
                }

                ListViewGroup lvg = updateView.Groups[Update.Category];
                if (lvg == null)
                {
                    lvg = updateView.Groups.Add(Update.Category, Update.Category);
                    ListViewExtended.setGrpState(lvg, ListViewGroupState.Collapsible);
                }
                item.Group = lvg;
                items.Add(item);
            }
            // items added already checked raise ItemChecked while the list is half filled, with null entries in Items
            ignoreChecks = true;
            updateView.Items.AddRange(items.ToArray());
            ignoreChecks = false;
            UpdateSelectAll();

            // Note: this has caused issues in the past
            //updateView.SetGroupState(ListViewGroupState.Collapsible);
        }

        public List<MsUpdate> GetUpdates()
        {
            List<MsUpdate> updates = new List<MsUpdate>();
            foreach (ListViewItem item in updateView.CheckedItems)
                updates.Add((MsUpdate)item.Tag);
            return updates;
        }

        enum UpdateLists {
            PendingUpdates,
            InstaledUpdates,
            HiddenUpdates,
            UpdateHistory
        };

        private UpdateLists CurrentList = UpdateLists.UpdateHistory;

        private bool suspendChange = false;

        void SwitchList(UpdateLists List)
        {
            if (suspendChange)
                return;

            suspendChange = true;
            btnWinUpd.CheckState = List == UpdateLists.PendingUpdates ? CheckState.Checked : CheckState.Unchecked;
            btnInstalled.CheckState = List == UpdateLists.InstaledUpdates ? CheckState.Checked : CheckState.Unchecked;
            btnHidden.CheckState = List == UpdateLists.HiddenUpdates ? CheckState.Checked : CheckState.Unchecked;
            btnHistory.CheckState = List == UpdateLists.UpdateHistory ? CheckState.Checked : CheckState.Unchecked;
            suspendChange = false;

            CurrentList = List;

            updateView.Columns[2].Text = (CurrentList == UpdateLists.UpdateHistory) ? Translate.fmt("col_app_id") : Translate.fmt("col_kb");

            LoadList();

            UpdateState();
        }

        private void UpdateState()
        {
            checkChecks = false;

            bool isChecked = updateView.CheckedItems.Count > 0;

            bool busy = IsAgentBusy();
            btnCancel.Visible = agent.IsBusy(); // a restore point cannot be cancelled
            progTotal.Visible = busy;
            lblStatus.Visible = busy;

            bool isValid = agent.IsValid();
            bool isValid2 = isValid || chkManual.Checked;

            bool admin = MiscFunc.IsAdministrator() || !MiscFunc.IsRunningAsUwp();

            bool enable = agent.IsActive() && !busy;
            btnSearch.Enabled = enable;
            btnDownload.Enabled = isChecked && enable && isValid2 && (CurrentList == UpdateLists.PendingUpdates);
            btnInstall.Enabled = isChecked && admin && enable && isValid2 && (CurrentList == UpdateLists.PendingUpdates);
            btnUnInstall.Enabled = isChecked && admin && enable && (CurrentList == UpdateLists.InstaledUpdates);
            btnHide.Enabled = isChecked && enable && isValid && (CurrentList == UpdateLists.PendingUpdates || CurrentList == UpdateLists.HiddenUpdates);
            btnGetLink.Enabled = isChecked && CurrentList != UpdateLists.UpdateHistory;
        }

        // the entries of the Tools folder next to wumgr.exe, shown in the settings window;
        // an entry runs a program, or holds entries of its own
        public List<ToolStripMenuItem> GetTools()
        {
            List<ToolStripMenuItem> items = new List<ToolStripMenuItem>();
            if (Directory.Exists(Program.GetToolsPath()))
            {
                foreach (string subDir in Directory.GetDirectories(Program.GetToolsPath()))
                {
                    string Name = Path.GetFileName(subDir);
                    string INIPath = subDir + @"\" + Name + ".ini";

                    ToolStripMenuItem toolMenu = new ToolStripMenuItem();
                    toolMenu.Text = Program.IniReadValue("Root", "Name", Name, INIPath);

                    string Exec = Program.IniReadValue("Root", "Exec", "", INIPath);
                    bool Silent = MiscFunc.parseInt(Program.IniReadValue("Root", "Silent", "0", INIPath)) != 0;
                    if (Exec.Length > 0)
                        toolMenu.Click += delegate (object sender, EventArgs e) { menuExec_Click(sender, e, Exec, subDir, Silent); };
                    else
                    {
                        int count = MiscFunc.parseInt(Program.IniReadValue("Root", "Entries", "", INIPath), 99);
                        for (int i = 1; i <= count; i++)
                        {
                            string name = Program.IniReadValue("Entry" + i.ToString(), "Name", "", INIPath);
                            if (name.Length == 0)
                            {
                                if (count != 99)
                                    continue;
                                break;
                            }

                            ToolStripMenuItem subMenu = new ToolStripMenuItem();
                            subMenu.Text = name;

                            string exec = Program.IniReadValue("Entry" + i.ToString(), "Exec", "", INIPath);
                            bool silent = MiscFunc.parseInt(Program.IniReadValue("Entry" + i.ToString(), "Silent", "0", INIPath)) != 0;
                            subMenu.Click += delegate (object sender, EventArgs e) { menuExec_Click(sender, e, exec, subDir, silent); };

                            toolMenu.DropDownItems.Add(subMenu);
                        }
                    }

                    items.Add(toolMenu);
                }
            }
            return items;
        }

        private void menuExec_Click(object Sender, EventArgs e, string exec, string dir, bool silent = false)
        {
            ProcessStartInfo startInfo = Program.PrepExec(exec, silent);
            startInfo.WorkingDirectory = dir;
            if(!Program.DoExec(startInfo))
                MessageBox.Show(Translate.fmt("msg_tool_err"), Program.mName);
        }

        private void menuExit_Click(object Sender, EventArgs e)
        {
            Application.Exit();
        }

        private void menuAbout_Click(object Sender, EventArgs e)
        {
            ShowAbout();
        }

        public void ShowAbout()
        {
            string About = "";
            About += "Original author: \tDavid Xanatos\r\n";
            About += "Licence: \tGNU General Public License v3\r\n";
            About += "             \thttps://www.gnu.org/licenses/gpl-3.0.html\r\n";
            About += string.Format("Version: \t{0}\r\n", Program.mVersion);
            About += "\r\n";
            About += string.Format("Source: \t{0}\r\n", Program.mHomeUrl);
            About += "Original: \thttps://github.com/DavidXanatos/wumgr\r\n";
            About += "\r\n";
            About += "Icons from: https://icons8.com/";
            MessageBox.Show(Form.ActiveForm ?? this, About, Program.mName);
        }

        private DateTime mLastVersionCheck = DateTime.MinValue;
        private Version mAnnouncedVersion = null;

        // opt-in, asks GitHub for the latest release at startup and once a day
        private async void CheckNewVersion(bool force = false)
        {
            // called from the timer, so the cheap time check comes before reading the setting
            if (!force && mLastVersionCheck > DateTime.Now.AddDays(-1))
                return;
            mLastVersionCheck = DateTime.Now;
            if (!force && MiscFunc.parseInt(GetConfig("CheckNewVersion", "0")) == 0)
                return;

            VersionCheck.Result latest = await VersionCheck.GetLatestAsync();
            if (latest == null)
                return;
            if (!VersionCheck.IsNewer(latest.Version))
            {
                if (force)
                    AppLog.Line(Translate.fmt("msg_ver_current", Program.mVersion));
                return;
            }

            string version = VersionCheck.Format(latest.Version);
            AppLog.Line(Translate.fmt("msg_new_ver", Program.mName, version) + ": " + latest.Url);
            lblPatreon.Text = Translate.fmt("lbl_new_ver", version);
            toolTip.SetToolTip(lblPatreon, latest.Url);

            // announce each version only once per run
            if (latest.Version.Equals(mAnnouncedVersion))
                return;
            mAnnouncedVersion = latest.Version;
            if (notifyIcon.Visible)
                notifyIcon.ShowBalloonTip(int.MaxValue, Program.mName, Translate.fmt("msg_new_ver", Program.mName, version), ToolTipIcon.Info);
        }

        public bool IsWuAuServEnabled()
        {
            return agent.TestWuAuServ();
        }

        // WuMgr's folder of downloaded updates
        public string DownloadPath { get { return agent.dlPath; } }

        public bool IsAgentBusy()
        {
            return agent.IsBusy() || mCreatingRestorePoint;
        }

        public Task<UpdateCache.Sizes> MeasureDownloadsAsync()
        {
            string path = agent.dlPath;
            return Task.Run(() => UpdateCache.Measure(path));
        }

        // empties the folders of downloaded updates; Windows' own one needs administrator rights and the
        // Windows Update service is stopped meanwhile, so WuMgr lets go of it like when the service is turned off
        public async Task<UpdateCache.Result> CleanDownloadsAsync()
        {
            bool windows = MiscFunc.IsAdministrator();
            bool wasActive = agent.IsActive();
            if (windows && wasActive)
                agent.UnInit();

            string path = agent.dlPath;
            UpdateCache.Result result = await Task.Run(() => UpdateCache.Clean(path, windows));

            if (windows && wasActive)
                agent.Init();

            AppLog.Line(Translate.fmt("msg_clean_done", FileOps.FormatSize(result.Freed).Length > 0 ? FileOps.FormatSize(result.Freed) : "0 B"));
            if (result.InUse > 0)
                AppLog.Line(Translate.fmt("msg_clean_in_use", result.InUse));
            if (result.Error != null)
                AppLog.Line("Error: {0}", result.Error);
            if (!windows)
                AppLog.Line(Translate.fmt("msg_clean_admin"));
            UpdateState();
            return result;
        }

        public int HistoryCount { get { return agent.mUpdateHistory.Count; } }

        // deletes Windows Update's database with the update history; it also holds the hidden updates and the
        // registered update services, so Microsoft Update is registered again when it was before
        public async Task<UpdateCache.Result> ResetHistoryAsync()
        {
            bool wasActive = agent.IsActive();
            bool msUpdate = wasActive && agent.TestService(WuAgent.MsUpdGUID);
            if (wasActive)
                agent.UnInit();

            UpdateCache.Result result = await Task.Run(() => UpdateCache.ResetHistory());

            if (wasActive && agent.Init() && msUpdate && !agent.TestService(WuAgent.MsUpdGUID))
                agent.EnableService(WuAgent.MsUpdGUID, true);

            if (result.Error != null)
                AppLog.Line("Error: {0}", result.Error);
            if (result.InUse > 0)
                AppLog.Line(Translate.fmt("msg_clean_in_use", result.InUse));
            if (result.Error == null && result.InUse == 0)
                AppLog.Line(Translate.fmt("msg_reset_done"));
            UpdateCounts();
            LoadList();
            UpdateState();
            return result;
        }

        // turns the Windows Update service on or off, from the settings window
        public void SetWuAuServ(bool enable)
        {
            if (enable)
            {
                agent.EnableWuAuServ(true);
                agent.Init();
            }
            else
            {
                agent.UnInit();
                agent.EnableWuAuServ(false);
            }
            UpdateState();
        }

        private void btnWinUpd_CheckedChanged(object sender, EventArgs e)
        {
            SwitchList(UpdateLists.PendingUpdates);
        }

        private void btnInstalled_CheckedChanged(object sender, EventArgs e)
        {
            SwitchList(UpdateLists.InstaledUpdates);
        }

        private void btnHidden_CheckedChanged(object sender, EventArgs e)
        {
            SwitchList(UpdateLists.HiddenUpdates);
        }

        private void btnHistory_CheckedChanged(object sender, EventArgs e)
        {
            if (agent.IsActive())
                agent.UpdateHistory();
            SwitchList(UpdateLists.UpdateHistory);
        }
        
        private void btnSearch_Click(object sender, EventArgs e)
        {
            if (!agent.IsActive() || agent.IsBusy())
                return;
            WuAgent.RetCodes ret = WuAgent.RetCodes.Undefined;
            if (chkOffline.Checked)
                ret = agent.SearchForUpdates(chkDownload.Checked, chkOld.Checked);
            else
                ret = agent.SearchForUpdates(dlSource.Text, chkOld.Checked);
            ShowResult(WuAgent.AgentOperation.CheckingUpdates, ret);
        }

        private void btnDownload_Click(object sender, EventArgs e)
        {
            if (!chkManual.Checked && !MiscFunc.IsAdministrator())
            {
                MessageBox.Show(Translate.fmt("msg_admin_dl"), Program.mName);
                return;
            }

            if (!agent.IsActive() || agent.IsBusy())
                return;
            WuAgent.RetCodes ret = WuAgent.RetCodes.Undefined;
            if (chkManual.Checked)
                ret = agent.DownloadUpdatesManually(GetUpdates());
            else
                ret = agent.DownloadUpdates(GetUpdates());
            ShowResult(WuAgent.AgentOperation.DownloadingUpdates, ret);
        }

        private async void btnInstall_Click(object sender, EventArgs e)
        {
            if (!MiscFunc.IsAdministrator())
            {
                MessageBox.Show(Translate.fmt("msg_admin_inst"), Program.mName);
                return;
            }

            if (!agent.IsActive() || IsAgentBusy())
                return;
            List<MsUpdate> updates = GetUpdates(); // before waiting, the checkboxes stay clickable meanwhile

            if (MiscFunc.parseInt(GetConfig("RestorePoint", "0")) != 0 && !await CreateRestorePoint())
                return;
            if (!agent.IsActive() || agent.IsBusy())
                return;

            WuAgent.RetCodes ret = WuAgent.RetCodes.Undefined;
            if (chkManual.Checked)
                ret = agent.DownloadUpdatesManually(updates, true);
            else
                ret = agent.DownloadUpdates(updates, true);
            ShowResult(WuAgent.AgentOperation.InstallingUpdates, ret);
        }

        private bool mCreatingRestorePoint = false;

        // a System Restore point before installing, when set in the settings; false when the install should not go on
        private async Task<bool> CreateRestorePoint()
        {
            mCreatingRestorePoint = true;
            UpdateState();
            progTotal.Style = ProgressBarStyle.Marquee;
            progTotal.MarqueeAnimationSpeed = 30;
            lblStatus.Text = Translate.fmt("lbl_rp_running");
            toolTip.SetToolTip(lblStatus, "");
            AppLog.Line(Translate.fmt("lbl_rp_running"));

            string description = Translate.fmt("lbl_rp_desc");
            int error = await Task.Run(() => SystemRestore.Create(description));

            mCreatingRestorePoint = false;
            lblStatus.Text = "";
            UpdateState();

            if (error == 0)
            {
                AppLog.Line(Translate.fmt("msg_rp_done"));
                return true;
            }
            AppLog.Line(Translate.fmt("msg_rp_failed", SystemRestore.ErrorText(error)));
            return MessageBox.Show(this, Translate.fmt("msg_rp_ask", SystemRestore.ErrorText(error)), Program.mName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        private void btnUnInstall_Click(object sender, EventArgs e)
        {
            if (!MiscFunc.IsAdministrator())
            {
                MessageBox.Show(Translate.fmt("msg_admin_rem"), Program.mName);
                return;
            }

            if (!agent.IsActive() || agent.IsBusy())
                return;
            WuAgent.RetCodes ret = WuAgent.RetCodes.Undefined;
            ret = agent.UnInstallUpdatesManually(GetUpdates());
            ShowResult(WuAgent.AgentOperation.RemoveingUpdates, ret);
        }

        private void btnHide_Click(object sender, EventArgs e)
        {
            if (!agent.IsActive() || agent.IsBusy())
                return;
            switch (CurrentList)
            {
                case UpdateLists.PendingUpdates: agent.HideUpdates(GetUpdates(), true); break;
                case UpdateLists.HiddenUpdates: agent.HideUpdates(GetUpdates(), false); break;
            }
        }

        private void btnGetLink_Click(object sender, EventArgs e)
        {
            string Links = "";
            foreach (MsUpdate Update in GetUpdates())
            {
                Links += Update.Title + "\r\n";
                foreach (string url in Update.Downloads)
                    Links += url + "\r\n";
                Links += "\r\n";
            }

            if (Links.Length != 0)
            {
                Clipboard.SetText(Links);
                AppLog.Line("Update Download Links copyed to clipboard");
            }
            else
                AppLog.Line("No updates selected");
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            // canceling an installation can take a long time to complete, so make sure it was intended
            if (MessageBox.Show(Translate.fmt("msg_cancel"), Program.mName, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            agent.CancelOperations();
        }

        string GetOpStr(WuAgent.AgentOperation op)
        {
            switch (op)
            {
                case WuAgent.AgentOperation.CheckingUpdates: return Translate.fmt("op_check");
                case WuAgent.AgentOperation.PreparingCheck: return Translate.fmt("op_prep"); 
                case WuAgent.AgentOperation.PreparingUpdates:
                case WuAgent.AgentOperation.DownloadingUpdates: return Translate.fmt("op_dl"); 
                case WuAgent.AgentOperation.InstallingUpdates: return Translate.fmt("op_inst"); 
                case WuAgent.AgentOperation.RemoveingUpdates: return Translate.fmt("op_rem"); 
                case WuAgent.AgentOperation.CancelingOperation: return Translate.fmt("op_cancel"); 
            }
            return Translate.fmt("op_unk");
        }

        private TransferMeter mTransfer = new TransferMeter(); // bytes and speed of a download

        // an operation without progress, like the search: since when, and its status text
        private DateTime? mWaitingSince = null;
        private string mWaitingText = "";

        // "Checking for Updates... 0:15", updated by the timer
        private void ShowWaitingTime()
        {
            if (mWaitingSince == null)
                return;
            if (!agent.IsBusy())
            {
                mWaitingSince = null;
                return;
            }
            TimeSpan time = DateTime.Now - mWaitingSince.Value;
            lblStatus.Text = mWaitingText + " " + (int)time.TotalMinutes + ":" + time.Seconds.ToString("00");
        }

        void OnProgress(object sender, WuAgent.ProgressArgs args)
        {
            string Status = GetOpStr(agent.CurOperation());

            if (args.TotalCount == -1)
            {
                progTotal.Style = ProgressBarStyle.Marquee;
                progTotal.MarqueeAnimationSpeed = 30;
                Status += "...";
                // the timer adds how long it has been running, a search can take minutes without any progress
                if (mWaitingSince == null || Status != mWaitingText)
                    mWaitingSince = DateTime.Now;
                mWaitingText = Status;
            }
            else
            {
                mWaitingSince = null;
                progTotal.Style = ProgressBarStyle.Continuous;
                progTotal.MarqueeAnimationSpeed = 0;

                if(args.TotalPercent >= 0 && args.TotalPercent <= 100)
                    progTotal.Value = args.TotalPercent;

                if (args.TotalCount > 1)
                    Status += " " + args.CurrentIndex + "/" + args.TotalCount;
                if (args.TotalPercent >= 0 && args.TotalPercent <= 100)
                    Status += ", " + args.TotalPercent + "%";

                string transfer = mTransfer.Format(args.Bytes, args.BytesTotal, Environment.TickCount64);
                if (transfer.Length > 0)
                    Status += "\r\n" + transfer;
            }
            if (args.TotalCount == -1)
                mTransfer.Reset();
            lblStatus.Text = Status;
            toolTip.SetToolTip(lblStatus, args.Info);

            UpdateState();
        }

        void OnUpdates(object sender, WuAgent.UpdatesArgs args)
        {
            UpdateCounts();
            if (args.Found) // if (agent.CurOperation() == WuAgent.AgentOperation.CheckingUpdates)
            {
                LastCheck = DateTime.Now;
                SetConfig("LastCheck", MiscFunc.storeDate(LastCheck));
                SwitchList(UpdateLists.PendingUpdates);
            }
            else
            {
                LoadList();

                if (MiscFunc.parseInt(Program.IniReadValue("Options", "Refresh", "0")) == 1 && (agent.CurOperation() == WuAgent.AgentOperation.InstallingUpdates || agent.CurOperation() == WuAgent.AgentOperation.RemoveingUpdates))
                    doUpdte = true;
            }
        }

        void OnFinished(object sender, WuAgent.FinishedArgs args)
        {
            UpdateState();
            lblStatus.Text = "";
            toolTip.SetToolTip(lblStatus, "");

            ShowResult(args.Op, args.Ret, args.RebootNeeded);
        }

        bool ResultShown = false;

        private void ShowResult(WuAgent.AgentOperation op, WuAgent.RetCodes ret, bool reboot = false)
        {
            if (op == WuAgent.AgentOperation.DownloadingUpdates && chkManual.Checked)
            {
                if (ret == WuAgent.RetCodes.Success)
                {
                    MessageBox.Show(Translate.fmt("msg_dl_done", agent.dlPath), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                else if (ret == WuAgent.RetCodes.DownloadFailed)
                {
                    MessageBox.Show(Translate.fmt("msg_dl_err", agent.dlPath), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                    return;
                }
            }

            if (op == WuAgent.AgentOperation.InstallingUpdates && reboot)
            {
                if (ret == WuAgent.RetCodes.Success)
                {
                    MessageBox.Show(Translate.fmt("msg_inst_done", agent.dlPath), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                else if (ret == WuAgent.RetCodes.InstallFailed)
                {
                    MessageBox.Show(Translate.fmt("msg_inst_err", agent.dlPath), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                    return;
                }
            }

            string status = "";
            switch (ret)
            {
                case WuAgent.RetCodes.Success:
                case WuAgent.RetCodes.Abborted:
                case WuAgent.RetCodes.InProgress: return;
                case WuAgent.RetCodes.AccessError: status = Translate.fmt("err_admin"); break;
                case WuAgent.RetCodes.Busy: status = Translate.fmt("err_busy"); break;
                case WuAgent.RetCodes.DownloadFailed: status = Translate.fmt("err_dl"); break;
                case WuAgent.RetCodes.InstallFailed: status = Translate.fmt("err_inst"); break;
                case WuAgent.RetCodes.NoUpdated: status = Translate.fmt("err_no_sel"); break;
                case WuAgent.RetCodes.InternalError: status = Translate.fmt("err_int"); break;
                case WuAgent.RetCodes.FileNotFound: status = Translate.fmt("err_file"); break;
            }

            string action = GetOpStr(op);

            // only one error box at a time, further errors only go to the log
            if (ResultShown)
            {
                AppLog.Line(Translate.fmt("msg_err", action, status));
                return;
            }

            ResultShown = true;
            MessageBox.Show(Translate.fmt("msg_err", action, status), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            ResultShown = false;
        }

        private void dlSource_SelectedIndexChanged(object sender, EventArgs e)
        {
            SetConfig("Source", dlSource.Text);
        }

        private void chkOffline_CheckedChanged(object sender, EventArgs e)
        {
            dlSource.Enabled = !chkOffline.Checked;
            chkDownload.Enabled = chkOffline.Checked;

            SetConfig("Offline", chkOffline.Checked ? "1" : "0");
        }

        private void chkDownload_CheckedChanged(object sender, EventArgs e)
        {
            SetConfig("Download", chkDownload.Checked ? "1" : "0");
        }

        private static readonly int[] mDeferOptions = { 0, 3, 7, 14, 30 };

        private int DeferDays { get { return dlDefer.SelectedIndex > 0 ? mDeferOptions[dlDefer.SelectedIndex] : 0; } }

        // a pending update released less than DeferDays ago, it is listed but not selected by Select All and not announced
        private bool IsDeferred(MsUpdate Update)
        {
            if (DeferDays == 0 || Update.Date == DateTime.MinValue)
                return false;
            if ((Update.Attributes & (int)(MsUpdate.UpdateAttr.Installed | MsUpdate.UpdateAttr.Hidden)) != 0)
                return false;
            if (chkDeferDefs.Checked && (Update.Attributes & (int)MsUpdate.UpdateAttr.Definition) != 0)
                return false;
            return DeferredUntil(Update) > DateTime.Now;
        }

        private DateTime DeferredUntil(MsUpdate Update)
        {
            return Update.Date.Date.AddDays(DeferDays);
        }

        private void dlDefer_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            SetConfig("DeferDays", DeferDays.ToString());
            LoadList();
        }

        private void chkDeferDefs_CheckedChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            SetConfig("DeferDefinitions", chkDeferDefs.Checked ? "0" : "1");
            LoadList();
        }

        private void chkOld_CheckedChanged(object sender, EventArgs e)
        {
            SetConfig("IncludeOld", chkOld.Checked ? "1" : "0");
        }

        private void chkDrivers_CheckStateChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            GPO.ConfigDriverAU((int)chkDrivers.CheckState);
        }

        private void dlShDay_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            GPO.ConfigAU(GPO.AUOptions.Scheduled, dlShDay.SelectedIndex, dlShTime.SelectedIndex);
        }

        private void dlShTime_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            GPO.ConfigAU(GPO.AUOptions.Scheduled, dlShDay.SelectedIndex, dlShTime.SelectedIndex);
        }

        private void radGPO_CheckedChanged(object sender, EventArgs e)
        {
            dlShDay.Enabled = dlShTime.Enabled = radSchedule.Checked;

            if (radDisable.Checked)
            {
                switch (mGPORespect)
                {
                    case GPO.Respect.Partial:
                        if (chkBlockMS.Checked == true)
                        {
                            chkDisableAU.Enabled = true;
                            break;
                        }
                        goto case GPO.Respect.None;
                    case GPO.Respect.None:
                        chkDisableAU.Enabled = false;
                        chkDisableAU.Checked = true;
                        break;
                    case GPO.Respect.Full: // we can do whatever we want
                        chkDisableAU.Enabled = mWinVersion >= 10;
                        break;
                }
            }
            else
                chkDisableAU.Enabled = false;

            if (mSuspendUpdate)
                return;

            if (radDisable.Checked)
            {
                if (chkDisableAU.Checked)
                {
                    bool test = GPO.GetDisableAU();
                    GPO.DisableAU(true);
                    if(!test)
                        MessageBox.Show(Translate.fmt("msg_disable_au"));
                }

                GPO.ConfigAU(GPO.AUOptions.Disabled);
            }
            else
            {
                chkDisableAU.Checked = false; // Note: this triggers chkDisableAU_CheckedChanged

                if (radNotify.Checked)
                    GPO.ConfigAU(GPO.AUOptions.Notification);
                else if (radDownload.Checked)
                    GPO.ConfigAU(GPO.AUOptions.Download);
                else if (radSchedule.Checked)
                    GPO.ConfigAU(GPO.AUOptions.Scheduled, dlShDay.SelectedIndex, dlShTime.SelectedIndex);
                else //if (radDefault.Checked)
                    GPO.ConfigAU(GPO.AUOptions.Default);
            }
        }

        private void chkBlockMS_CheckedChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;

            if (radDisable.Checked && mGPORespect == GPO.Respect.Partial)
            {
                if (chkBlockMS.Checked)
                {
                    chkDisableAU.Enabled = true;
                }
                else
                {
                    if (!chkDisableAU.Checked)
                    {
                        switch (MessageBox.Show(Translate.fmt("msg_gpo"), Program.mName, MessageBoxButtons.YesNoCancel))
                        {
                            case DialogResult.Yes:
                                chkDisableAU.Checked = true; // Note: this triggers chkDisableAU_CheckedChanged
                                break;
                            case DialogResult.No:
                                radDefault.Checked = true;
                                break;
                            case DialogResult.Cancel:
                                mSuspendUpdate = true;
                                chkBlockMS.Checked = true;
                                mSuspendUpdate = false;
                                return;
                        }
                    }
                    chkDisableAU.Enabled = false;
                }
            }

            GPO.BlockMS(chkBlockMS.Checked);
        }

        private void chkDisableAU_CheckedChanged(object sender, EventArgs e)
        {
            if (chkDisableAU.Checked)
            {
                chkHideWU.Checked = true;
                chkHideWU.Enabled = false;
            }
            else
            {
                //chkHideWU.Checked = false;
                chkHideWU.Enabled = true;
            }

            if (mSuspendUpdate)
                return;
            bool test = GPO.GetDisableAU();
            GPO.DisableAU(chkDisableAU.Checked);
            if(test != chkDisableAU.Checked)
                MessageBox.Show(Translate.fmt("msg_disable_au"));
        }

        private void chkAutoRun_CheckedChanged(object sender, EventArgs e)
        {
            notifyIcon.Visible = dlAutoCheck.Enabled = chkAutoRun.Checked;
            AutoUpdate = chkAutoRun.Checked ? (AutoUpdateOptions)dlAutoCheck.SelectedIndex : AutoUpdateOptions.No;
            if (mSuspendUpdate)
                return;
            if (chkAutoRun.CheckState == CheckState.Indeterminate)
                return;
            if (MiscFunc.IsRunningAsUwp())
            {
                if (chkAutoRun.CheckState == CheckState.Checked)
                {
                    mSuspendUpdate = true;
                    chkAutoRun.CheckState = CheckState.Indeterminate;
                    mSuspendUpdate = false;
                }
                return;
            }
            Program.AutoStart(chkAutoRun.Checked);
        }

        private void dlAutoCheck_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            SetConfig("AutoUpdate", dlAutoCheck.SelectedIndex.ToString());
            AutoUpdate = (AutoUpdateOptions)dlAutoCheck.SelectedIndex;
        }

        private void chkNoUAC_CheckedChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            // only where wumgr.exe can not be replaced by other programs
            if (chkNoUAC.Checked && !Program.CanSkipUac())
                MessageBox.Show(Translate.fmt("msg_no_uac_folder", chkNoUAC.Text.Replace("&", "")), Program.mName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if ((chkNoUAC.Checked && !Program.CanSkipUac()) || !Program.SkipUacEnable(chkNoUAC.Checked))
            {
                mSuspendUpdate = true;
                chkNoUAC.Checked = Program.IsSkipUacRun();
                mSuspendUpdate = false;
            }
        }

        private void chkMsUpd_CheckedChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            string source = dlSource.Text;
            agent.EnableService(WuAgent.MsUpdGUID, chkMsUpd.Checked);
            LoadProviders(source);
        }

        private void chkManual_CheckedChanged(object sender, EventArgs e)
        {
            UpdateState();
            SetConfig("Manual", chkManual.Checked ? "1" : "0");
        }
        
        private void chkHideWU_CheckedChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            GPO.HideUpdatePage(chkHideWU.Checked);
        }

        private void chkStore_CheckedChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;
            GPO.SetStoreAU(chkStore.Checked);
        }

        public string GetConfig(string name, string def = "")
        {
            return Program.IniReadValue("Options", name, def);
            //var subKey = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Xanatos\Windows Update Manager", true);
            //return subKey.GetValue(name, def).ToString();
        }

        public void SetConfig(string name, string value)
        {
            if (mSuspendUpdate)
                return;
            Program.IniWriteValue("Options", name, value.ToString());
            //var subKey = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Xanatos\Windows Update Manager", true);
            //subKey.SetValue(name, value);
        }

        [DllImport("User32.dll")]
        public static extern Int32 SetForegroundWindow(int hWnd);

        // WuMgr's own settings, with the Tools, open from a link at the right end of the bar above the list;
        // the Startup group lives in the settings window, so the Search tab only holds update options
        private LinkLabel lnkSettings = null;

        private void AddSettingsLink()
        {
            lnkSettings = AddBarLink(Translate.fmt("btn_settings"));
            lnkSettings.LinkClicked += delegate { ShowSettings(); };
            gbStartup.Visible = false;
        }

        private LinkLabel AddBarLink(string text)
        {
            LinkLabel link = new LinkLabel();
            link.Text = text;
            link.AutoSize = true;
            link.Anchor = lblPatreon.Anchor;
            link.Margin = lblPatreon.Margin;
            tableLayoutPanel7.ColumnCount += 1;
            tableLayoutPanel7.ColumnStyles.Add(new ColumnStyle());
            tableLayoutPanel7.Controls.Add(link, tableLayoutPanel7.ColumnCount - 1, 0);
            return link;
        }

        private SettingsForm mSettings = null;

        public void ShowSettings()
        {
            if (mSettings != null)
            {
                mSettings.Activate();
                return;
            }
            notifyIcon_BalloonTipClicked(null, null); // from the tray, show the main window first
            using (mSettings = new SettingsForm(this, chkAutoRun, dlAutoCheck, chkNoUAC))
                mSettings.ShowDialog(this);
            mSettings = null;
        }

        public void SetCheckNewVersion(bool enable)
        {
            SetConfig("CheckNewVersion", enable ? "1" : "0");
            if (enable)
                CheckNewVersion(true);
        }

        private void notifyIcon_BalloonTipClicked(object sender, EventArgs e)
        {
            if (!allowshowdisplay)
            {
                allowshowdisplay = true;
                this.Show();
            }
            if(this.WindowState == FormWindowState.Minimized)
                this.WindowState = FormWindowState.Normal;   
            SetForegroundWindow(this.Handle.ToInt32());
        }

        private void updateView_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if(updateView.ListViewItemSorter == null)
                updateView.ListViewItemSorter = new ListViewItemComparer();
            ((ListViewItemComparer)updateView.ListViewItemSorter).Update(e.Column);
            updateView.Sort();
        }

        // Implements the manual sorting of items by columns.
        class ListViewItemComparer : IComparer
        {
            private int col;
            private int inv;
            public ListViewItemComparer()
            {
                col = 0;
                inv = 1;
            }
            public void Update(int column)
            {
                if (col == column)
                    inv = -inv;
                else
                    inv = 1;
                col = column;
            }

            public int Compare(object x, object y)
            {
                if (col == 3) // date
                    return ((DateTime)((ListViewItem)y).SubItems[col].Tag).CompareTo(((DateTime)((ListViewItem)x).SubItems[col].Tag)) * inv;
                if (col == 4) // size
                    return ((decimal)((ListViewItem)y).SubItems[col].Tag).CompareTo(((decimal)((ListViewItem)x).SubItems[col].Tag)) * inv;
                return String.Compare(((ListViewItem)x).SubItems[col].Text, ((ListViewItem)y).SubItems[col].Text) * inv;
            }
        }


        private void Localize()
        {

            btnWinUpd.Text = Translate.fmt("lbl_fnd_upd", 0);
            btnInstalled.Text = Translate.fmt("lbl_inst_upd", 0);
            btnHidden.Text = Translate.fmt("lbl_block_upd", 0);
            btnHistory.Text = Translate.fmt("lbl_old_upd", 0);

            toolTip.SetToolTip(btnSearch, Translate.fmt("tip_search"));
            toolTip.SetToolTip(btnInstall, Translate.fmt("tip_inst"));
            toolTip.SetToolTip(btnDownload, Translate.fmt("tip_dl"));
            toolTip.SetToolTip(btnHide, Translate.fmt("tip_hide"));
            toolTip.SetToolTip(btnGetLink, Translate.fmt("tip_lnk"));
            toolTip.SetToolTip(btnUnInstall, Translate.fmt("tip_rem"));
            toolTip.SetToolTip(btnCancel, Translate.fmt("tip_cancel"));

            updateView.Columns[0].Text = Translate.fmt("col_title");
            updateView.Columns[1].Text = Translate.fmt("col_cat");
            updateView.Columns[2].Text = Translate.fmt("col_kb");
            updateView.Columns[3].Text = Translate.fmt("col_date");
            updateView.Columns[4].Text = Translate.fmt("col_site");
            updateView.Columns[5].Text = Translate.fmt("col_stat");

            chkGrupe.Text = Translate.fmt("lbl_group");
            chkAll.Text = Translate.fmt("lbl_all");
            chkDark.Text = Translate.fmt("lbl_dark");
            toolTip.SetToolTip(chkDark, Translate.fmt("tip_dark"));

            lblPatreon.Text = Translate.fmt("lbl_github");
            //string cc = "";
            //toolTip.SetToolTip(lblPatreon, cc);

            lblSearch.Text = Translate.fmt("lbl_search");

            tabOptions.Text = Translate.fmt("lbl_opt");

            chkOffline.Text = Translate.fmt("lbl_off");
            chkDownload.Text = Translate.fmt("lbl_dl");
            chkManual.Text = Translate.fmt("lbl_man");
            chkOld.Text = Translate.fmt("lbl_old");
            chkMsUpd.Text = Translate.fmt("lbl_ms");

            gbStartup.Text = Translate.fmt("lbl_start");
            chkAutoRun.Text = Translate.fmt("lbl_auto");
            dlAutoCheck.Items.Clear();
            dlAutoCheck.Items.Add(Translate.fmt("lbl_ac_no"));
            dlAutoCheck.Items.Add(Translate.fmt("lbl_ac_day"));
            dlAutoCheck.Items.Add(Translate.fmt("lbl_ac_week"));
            dlAutoCheck.Items.Add(Translate.fmt("lbl_ac_month"));
            chkNoUAC.Text = Translate.fmt("lbl_uac");


            tabAU.Text = Translate.fmt("lbl_au");

            tabDefer.Text = Translate.fmt("lbl_defer_tab");
            lblDefer.Text = Translate.fmt("lbl_defer");
            dlDefer.Items.Clear();
            foreach (int days in mDeferOptions)
                dlDefer.Items.Add(days == 0 ? Translate.fmt("lbl_defer_off") : Translate.fmt("lbl_defer_days", days));
            chkDeferDefs.Text = Translate.fmt("lbl_defer_defs");
            lblDeferInfo.Text = Translate.fmt("lbl_defer_info");
            toolTip.SetToolTip(dlDefer, Translate.fmt("tip_defer"));
            toolTip.SetToolTip(chkDeferDefs, Translate.fmt("tip_defer_defs"));

            chkBlockMS.Text = Translate.fmt("lbl_block_ms");
            radDisable.Text = Translate.fmt("lbl_au_off");
            chkDisableAU.Text = Translate.fmt("lbl_au_dissable");
            radNotify.Text = Translate.fmt("lbl_au_notify");
            radDownload.Text = Translate.fmt("lbl_au_dl");
            radSchedule.Text = Translate.fmt("lbl_au_time");
            radDefault.Text = Translate.fmt("lbl_au_def");
            chkHideWU.Text = Translate.fmt("lbl_hide");
            chkStore.Text = Translate.fmt("lbl_store");
            chkDrivers.Text = Translate.fmt("lbl_drv");

            // tooltips for the controls that had none
            toolTip.SetToolTip(btnWinUpd, Translate.fmt("tip_wu"));
            toolTip.SetToolTip(btnInstalled, Translate.fmt("tip_installed"));
            toolTip.SetToolTip(btnHidden, Translate.fmt("tip_hidden"));
            toolTip.SetToolTip(btnHistory, Translate.fmt("tip_history"));
            toolTip.SetToolTip(chkAll, Translate.fmt("tip_all"));
            toolTip.SetToolTip(chkGrupe, Translate.fmt("tip_group"));
            toolTip.SetToolTip(lblPatreon, Program.mHomeUrl + "/releases");
            toolTip.SetToolTip(txtFilter, Translate.fmt("tip_filter"));
            toolTip.SetToolTip(btnSearchOff, Translate.fmt("tip_filter_off"));
            toolTip.SetToolTip(dlSource, Translate.fmt("tip_source"));
            toolTip.SetToolTip(chkOffline, Translate.fmt("tip_off"));
            toolTip.SetToolTip(chkDownload, Translate.fmt("tip_cab"));
            toolTip.SetToolTip(chkManual, Translate.fmt("tip_man"));
            toolTip.SetToolTip(chkOld, Translate.fmt("tip_old"));
            toolTip.SetToolTip(chkMsUpd, Translate.fmt("tip_ms"));
            toolTip.SetToolTip(dlAutoCheck, Translate.fmt("tip_ac"));
            toolTip.SetToolTip(chkNoUAC, Translate.fmt("tip_uac"));
            toolTip.SetToolTip(chkBlockMS, Translate.fmt("tip_block_ms"));
            toolTip.SetToolTip(radDisable, Translate.fmt("tip_au_off"));
            toolTip.SetToolTip(radNotify, Translate.fmt("tip_au_notify"));
            toolTip.SetToolTip(radDownload, Translate.fmt("tip_au_dl"));
            toolTip.SetToolTip(radSchedule, Translate.fmt("tip_au_time"));
            toolTip.SetToolTip(radDefault, Translate.fmt("tip_au_def"));
            toolTip.SetToolTip(dlShDay, Translate.fmt("tip_sh_day"));
            toolTip.SetToolTip(dlShTime, Translate.fmt("tip_sh_time"));
            toolTip.SetToolTip(chkDisableAU, Translate.fmt("tip_au_dissable"));
            toolTip.SetToolTip(chkHideWU, Translate.fmt("tip_hide_wu"));
            toolTip.SetToolTip(chkStore, Translate.fmt("tip_store"));
            toolTip.SetToolTip(chkDrivers, Translate.fmt("tip_drv"));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                // scaled to the DPI of the monitor the window is on
                this.panelList.RowStyles[2].Height = mSearchBoxHeight * DeviceDpi / 96;
                this.txtFilter.SelectAll();
                this.txtFilter.Focus();
                return true;
            }

            // only copies the update list, other controls like the log box handle their own copy
            if (keyData == (Keys.Control | Keys.C) && updateView.Focused)
            {
                CopySelectedUpdates();
                return true;
            }

            if (keyData == Keys.Enter && updateView.Focused && updateView.FocusedItem != null)
            {
                ShowDetails(updateView.FocusedItem);
                return true;
            }

            // F5 searches, like refreshing in Explorer
            if (keyData == Keys.F5)
            {
                if (btnSearch.Enabled)
                    btnSearch.PerformClick();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ShowDetails(ListViewItem item)
        {
            if (item == null || !(item.Tag is MsUpdate))
                return;
            using (UpdateDetailsForm details = new UpdateDetailsForm(this, updateView, item))
                details.ShowDialog(this);
        }

        private void CopySelectedUpdates()
        {
            string Info = "";
            foreach (ListViewItem item in updateView.SelectedItems)
            {
                if (Info.Length != 0)
                    Info += "\r\n";
                Info += item.Text;
                for (int i = 1; i < item.SubItems.Count; i++)
                    Info += "; " + item.SubItems[i].Text;
            }

            if (Info.Length != 0)
                Clipboard.SetText(Info);
        }

        // saves the list as shown, filtered and sorted, for a spreadsheet: with the list separator of the
        // user's region, as Excel expects it, dates sortable as 2026-12-15 13:05, UTF-8 with a BOM for Excel
        private void ExportCsv()
        {
            string list;
            switch (CurrentList)
            {
                case UpdateLists.InstaledUpdates: list = "Installed updates"; break;
                case UpdateLists.HiddenUpdates: list = "Hidden updates"; break;
                case UpdateLists.UpdateHistory: list = "Update history"; break;
                default: list = "Updates"; break;
            }

            string path;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = Translate.fmt("lbl_csv_files") + " (*.csv)|*.csv";
                dlg.FileName = "WuMgr " + list + " " + DateTime.Now.ToString("yyyy-MM-dd") + ".csv";
                dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dlg.ShowDialog(this) != DialogResult.OK)
                    return;
                path = dlg.FileName;
            }

            string sep = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ListSeparator;
            List<ColumnHeader> columns = updateView.Columns.Cast<ColumnHeader>().OrderBy(c => c.DisplayIndex).ToList();
            StringBuilder csv = new StringBuilder();
            csv.AppendLine(string.Join(sep, columns.Select(c => CsvField(c.Text, sep))));
            foreach (ListViewItem item in updateView.Items)
            {
                csv.AppendLine(string.Join(sep, columns.Select(c =>
                {
                    ListViewItem.ListViewSubItem sub = item.SubItems[c.Index];
                    if (sub.Tag is DateTime)
                    {
                        DateTime date = (DateTime)sub.Tag;
                        return date == DateTime.MinValue ? "" : date.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
                    }
                    return CsvField(sub.Text, sep);
                })));
            }

            try
            {
                File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
                AppLog.Line(Translate.fmt("msg_export_done", updateView.Items.Count, path));
            }
            catch (Exception err)
            {
                AppLog.Line(Translate.fmt("msg_export_failed", err.Message));
            }
        }

        static string CsvField(string text, string sep)
        {
            if (text == null)
                return "";
            if (text.Contains(sep) || text.Contains("\"") || text.Contains("\n") || text.Contains("\r"))
                return "\"" + text.Replace("\"", "\"\"") + "\"";
            return text;
        }

        private void btnSearchOff_Click(object sender, EventArgs e)
        {
            this.panelList.RowStyles[2].Height = 0;
            mSearchFilter = null;
            LoadList();
        }

        private void txtFilter_TextChanged(object sender, EventArgs e)
        {
            mSearchFilter = txtFilter.Text;
            bUpdateList = true;
        }

        private void chkGrupe_CheckedChanged(object sender, EventArgs e)
        {
            if (mSuspendUpdate)
                return;

            updateView.ShowGroups = chkGrupe.Checked;
            SetConfig("GroupUpdates", chkGrupe.Checked ? "1" : "0");
        }

        bool checkChecks = false;
        bool ignoreChecks = false;

        private bool IsDeferredItem(ListViewItem item)
        {
            return item != null && CurrentList == UpdateLists.PendingUpdates && item.Tag is MsUpdate && IsDeferred((MsUpdate)item.Tag);
        }

        private void chkAll_CheckedChanged(object sender, EventArgs e)
        {
            if (ignoreChecks)
                return;

            ignoreChecks = true;

            // deferred updates are only installed when checked one by one
            foreach (ListViewItem item in updateView.Items)
                item.Checked = chkAll.Checked && !IsDeferredItem(item);

            ignoreChecks = false;

            checkChecks = true;
        }

        private void updateView_ItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (ignoreChecks)
                return;

            UpdateSelectAll();
        }

        // the Select All box shows whether none, some or all selectable updates are checked
        private void UpdateSelectAll()
        {
            ignoreChecks = true;

            int selectable = updateView.Items.Cast<ListViewItem>().Count(item => !IsDeferredItem(item));
            if (updateView.CheckedItems.Count == 0)
                chkAll.CheckState = CheckState.Unchecked;
            else if (updateView.CheckedItems.Count >= selectable)
                chkAll.CheckState = CheckState.Checked;
            else
                chkAll.CheckState = CheckState.Indeterminate;

            ignoreChecks = false;

            checkChecks = true;
        }

        private void lblPatreon_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // the releases page, for new versions
            Program.OpenUrl(Program.mHomeUrl + "/releases");
        }
    }
}
