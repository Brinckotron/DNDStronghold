using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms;

internal sealed class StandingDetailsDialog : Form
{
    private readonly Font heading;
    public StandingTab? NavigateTo { get; private set; }

    public StandingDetailsDialog(Stronghold hold)
    {
        Text = "Morale and reputation";
        ShowInTaskbar = false;
        DesktopLayout.Dialog(this, new Size(790, 660), new Size(520, 420));
        heading = new Font(Font, FontStyle.Bold);
        var sections = StandingDetails.Read(hold);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(10) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var tabs = new TabControl { Dock = DockStyle.Fill };
        foreach (var tab in Enum.GetValues<StandingTab>())
        {
            var page = new TabPage(tab.ToString()) { Tag = tab, Padding = new Padding(8), BackColor = SystemColors.Window };
            page.Controls.Add(CreateBody(tab, sections));
            tabs.TabPages.Add(page);
        }

        var close = new Button { Text = "Close", DialogResult = DialogResult.Cancel };
        var rations = new Button { Text = "Manage rations" };
        var trade = new Button { Text = "Open Trade" };
        bool starving = hold.NPCs.Any(n => n.HungerState == HungerStatus.Starving);
        void UpdateActions()
        {
            rations.Visible = starving && tabs.SelectedTab?.Tag is StandingTab.Morale;
            trade.Visible = tabs.SelectedTab?.Tag is StandingTab.Reputation;
        }
        tabs.SelectedIndexChanged += (_, _) => UpdateActions();
        rations.Click += (_, _) => { NavigateTo = StandingTab.Morale; DialogResult = DialogResult.OK; };
        trade.Click += (_, _) => { NavigateTo = StandingTab.Reputation; DialogResult = DialogResult.OK; };
        layout.Controls.Add(tabs, 0, 0);
        layout.Controls.Add(DesktopLayout.Actions(close, trade, rations), 0, 1);
        Controls.Add(layout);
        CancelButton = close;
        Shown += (_, _) => { UpdateActions(); tabs.Focus(); };
        UpdateActions();
    }

    private RichTextBox CreateBody(StandingTab tab, IReadOnlyList<StandingSection> sections)
    {
        var body = new RichTextBox
        {
            AccessibleName = $"{tab} effects", Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
            ReadOnly = true, DetectUrls = false, BackColor = SystemColors.Window, ForeColor = SystemColors.WindowText,
            ScrollBars = RichTextBoxScrollBars.Vertical, WordWrap = true
        };
        foreach (var section in sections.Where(s => s.Tab == tab))
        {
            body.SelectionFont = heading;
            body.AppendText(section.Title + "\n");
            body.SelectionFont = Font;
            body.AppendText(section.Text + "\n\n");
        }
        body.Select(0, 0);
        body.ScrollToCaret();
        return body;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) heading?.Dispose();
        base.Dispose(disposing);
    }
}
