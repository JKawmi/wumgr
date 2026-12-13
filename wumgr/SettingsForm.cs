using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace wumgr
{
    // settings of WuMgr itself; the Windows Update options stay in the main window
    class SettingsForm : Form
    {
        private WuMgr mMain;
        private GroupBox mStartup;
        private Control mStartupParent;
        private Point mStartupLocation;
        private int mStartupWidth;

        private ComboBox dlLang;
        private CheckBox chkDark;
        private CheckBox chkNewVersion;

        private class LangItem
        {
            public string Code;
            public string Name;
            public override string ToString() { return Name; }
        }

        // startup is the "Startup" group of the main window: it is borrowed while this window is open,
        // so its controls keep their behavior from the main window
        public SettingsForm(WuMgr main, GroupBox startup)
        {
            mMain = main;
            mStartup = startup;

            Text = Translate.fmt("lbl_settings");
            Font = main.Font;
            Icon = main.Icon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(LogicalToDeviceUnits(8));

            FlowLayoutPanel page = new FlowLayoutPanel();
            page.FlowDirection = FlowDirection.TopDown;
            page.WrapContents = false;
            page.AutoSize = true;
            page.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Controls.Add(page);

            // General
            GroupBox general = new GroupBox();
            general.Text = Translate.fmt("lbl_general");
            general.AutoSize = true;
            general.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            general.MinimumSize = new Size(mStartup.Width, 0);
            page.Controls.Add(general);

            TableLayoutPanel grid = new TableLayoutPanel();
            grid.ColumnCount = 1;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.Location = new Point(LogicalToDeviceUnits(3), LogicalToDeviceUnits(16));
            general.Controls.Add(grid);

            grid.Controls.Add(new Label { Text = Translate.fmt("lbl_lang"), AutoSize = true, Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(2)) });
            dlLang = new ComboBox();
            dlLang.DropDownStyle = ComboBoxStyle.DropDownList;
            dlLang.Width = mStartup.Width - LogicalToDeviceUnits(10);
            dlLang.Margin = new Padding(0);
            grid.Controls.Add(dlLang);
            Label note = new Label { Text = Translate.fmt("lbl_lang_restart"), AutoSize = true, MaximumSize = new Size(dlLang.Width, 0), Margin = new Padding(0, LogicalToDeviceUnits(2), 0, LogicalToDeviceUnits(6)) };
            grid.Controls.Add(note);

            chkDark = new CheckBox { Text = main.DarkModeText, AutoSize = true, Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(2)) };
            grid.Controls.Add(chkDark);
            chkNewVersion = new CheckBox { Text = Translate.fmt("menu_new_ver"), AutoSize = true, Margin = new Padding(0, 0, 0, LogicalToDeviceUnits(4)) };
            grid.Controls.Add(chkNewVersion);

            // Startup, moved over from the main window
            mStartupParent = mStartup.Parent;
            mStartupLocation = mStartup.Location;
            mStartupWidth = mStartup.Width;
            mStartupParent.Controls.Remove(mStartup);
            mStartup.Margin = new Padding(0, LogicalToDeviceUnits(6), 0, 0);
            mStartup.Visible = true;
            mStartup.Enabled = !Program.TestArg("-provisioned");
            page.Controls.Add(mStartup);

            Button btnClose = new Button { Text = Translate.fmt("lbl_close"), AutoSize = true, DialogResult = DialogResult.OK };
            btnClose.Anchor = AnchorStyles.Right;
            btnClose.Margin = new Padding(0, LogicalToDeviceUnits(8), 0, 0);
            page.Controls.Add(btnClose);
            AcceptButton = CancelButton = btnClose;

            LoadValues();

            dlLang.SelectedIndexChanged += delegate { main.SetConfig("Lang", ((LangItem)dlLang.SelectedItem).Code); };
            chkDark.Click += delegate { main.SetDarkMode(chkDark.Checked); ApplyTheme(); };
            chkNewVersion.Click += delegate { main.SetCheckNewVersion(chkNewVersion.Checked); };

            ApplyTheme();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // both groups as wide as the wider one, the close button on the right
            int width = Math.Max(mStartup.Width, mStartup.Parent.Controls[0].Width);
            mStartup.Width = width;
            mStartup.Parent.Controls[0].MinimumSize = new Size(width, 0);
            Control close = mStartup.Parent.Controls[2];
            close.Margin = new Padding(width - close.Width, close.Margin.Top, 0, 0);
        }

        private void LoadValues()
        {
            string current = mMain.GetConfig("Lang", "");
            List<LangItem> items = new List<LangItem>();
            items.Add(new LangItem { Code = "", Name = Translate.fmt("lbl_lang_auto", CultureInfo.CurrentUICulture.NativeName) });
            foreach (string code in Program.IniEnumSections(Program.appPath + @"\Translation.ini"))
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

            chkDark.Checked = Theme.Dark;
            chkNewVersion.Checked = MiscFunc.parseInt(mMain.GetConfig("CheckNewVersion", "0")) != 0;
        }

        private void ApplyTheme()
        {
            Theme.Apply(this);
            Theme.SetTitleBar(Handle);
        }

        // gives the Startup group back to the main window
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            mStartup.Parent.Controls.Remove(mStartup);
            mStartup.Width = mStartupWidth;
            mStartup.Location = mStartupLocation;
            mStartup.Visible = false;
            mStartupParent.Controls.Add(mStartup);
            Theme.Apply(mStartup);
            base.OnFormClosed(e);
        }
    }
}
