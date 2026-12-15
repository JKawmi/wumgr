using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace wumgr
{
    // the details of one update, opened by a double click on it: the list's columns, Windows' description of it,
    // and links to its KB article and to Microsoft's page for it
    class UpdateDetailsForm : Form
    {
        const int ContentWidth = 480;

        private Font mTitleFont;
        private TextBox mDescription;

        public UpdateDetailsForm(Form main, ListView list, ListViewItem item)
        {
            MsUpdate update = (MsUpdate)item.Tag;

            Text = Translate.fmt("lbl_details");
            Font = main.Font;
            Icon = main.Icon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Px(20), Px(14), Px(20), Px(16));
            mTitleFont = new Font(Font.FontFamily, Font.Size * 1.2f, FontStyle.Bold);

            int width = Px(ContentWidth);
            TableLayoutPanel page = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width));
            page.Location = new Point(Padding.Left, Padding.Top); // Padding only places docked controls
            Controls.Add(page);

            page.Controls.Add(new Label { Text = update.Title, Font = mTitleFont, AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, Px(10)) });

            // the other columns of the list, in the order they are shown, e.g. category, KB, date, size, state
            TableLayoutPanel fields = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, Dock = DockStyle.Fill };
            fields.ColumnStyles.Add(new ColumnStyle());
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Controls.Add(fields);
            foreach (ColumnHeader col in list.Columns.Cast<ColumnHeader>().OrderBy(c => c.DisplayIndex))
            {
                if (col.Index == 0 || col.Index >= item.SubItems.Count)
                    continue;
                string value = item.SubItems[col.Index].Text;
                if (value.Length == 0)
                    continue;
                fields.Controls.Add(new Label { Text = col.Text + ":", AutoSize = true, Margin = new Padding(0, 0, Px(12), Px(4)) });

                // a KB number links to its support article
                Match kb = Regex.Match(value, @"^KB(\d+)$");
                if (kb.Success)
                {
                    string url = "https://support.microsoft.com/help/" + kb.Groups[1].Value;
                    LinkLabel link = new LinkLabel { Text = value, AutoSize = true, Margin = new Padding(0, 0, 0, Px(4)) };
                    link.LinkClicked += delegate { Program.OpenUrl(url); };
                    new ToolTip().SetToolTip(link, url);
                    fields.Controls.Add(link);
                }
                else
                    fields.Controls.Add(new Label { Text = value, AutoSize = true, MaximumSize = new Size(width - Px(120), 0), Margin = new Padding(0, 0, 0, Px(4)) });
            }

            if (!string.IsNullOrWhiteSpace(update.Description))
            {
                // selectable, to copy from; long descriptions scroll
                TextBox description = new TextBox
                {
                    Text = update.Description.Replace("\r\n", "\n").Replace("\n", "\r\n"),
                    ReadOnly = true,
                    Multiline = true,
                    WordWrap = true,
                    BorderStyle = BorderStyle.None,
                    TabStop = false,
                    Width = width - Px(3),
                    Margin = new Padding(Px(3), Px(10), 0, 0) // a label's text starts a little in, a text box's does not
                };
                int lines = TextRenderer.MeasureText(description.Text, Font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height;
                int max = Px(180);
                description.Height = Math.Min(lines + Px(4), max);
                if (lines + Px(4) > max)
                    description.ScrollBars = ScrollBars.Vertical;
                page.Controls.Add(description);
                mDescription = description;
            }

            // Microsoft's page for the update, when Windows names one
            TableLayoutPanel bottom = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, Px(16), 0, 0), Dock = DockStyle.Fill };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle());
            page.Controls.Add(bottom);
            string supportUrl = update.SupportUrl;
            if (!string.IsNullOrWhiteSpace(supportUrl) && Uri.TryCreate(supportUrl, UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            {
                LinkLabel more = new LinkLabel { Text = Translate.fmt("lbl_more_info"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
                more.LinkClicked += delegate { Program.OpenUrl(supportUrl); };
                new ToolTip().SetToolTip(more, supportUrl);
                bottom.Controls.Add(more, 0, 0);
            }
            Button close = new Button { Text = Translate.fmt("lbl_close"), AutoSize = true, MinimumSize = new Size(Px(88), 0), DialogResult = DialogResult.OK, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            bottom.Controls.Add(close, 1, 0);
            AcceptButton = CancelButton = close;
            ActiveControl = close;

            Theme.Apply(this);
            Theme.SetTitleBar(Handle);
            // read-only text, on the window's background like the labels
            if (mDescription != null)
                mDescription.BackColor = BackColor;
        }

        private int Px(int logical) { return LogicalToDeviceUnits(logical); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            mTitleFont.Dispose();
            base.OnFormClosed(e);
        }
    }
}
