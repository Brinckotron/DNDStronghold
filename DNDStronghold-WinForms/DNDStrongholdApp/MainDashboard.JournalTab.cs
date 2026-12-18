using System;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using DNDStrongholdApp.Commands;
using System.Linq;
using DNDStrongholdApp.Forms;
using System.IO;
using System.Text.Json;

namespace DNDStrongholdApp;

public partial class MainDashboard
{
    private void InitializeJournalTab(TabPage tab)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(10)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var filterBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1
        };
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 45F));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 45F));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120F));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55F));
        filterBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var kindLabel = new Label { Text = "Show:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        var kindCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Tag = "JournalKindFilter"
        };
        foreach (JournalKindGroup group in Enum.GetValues(typeof(JournalKindGroup)))
            kindCombo.Items.Add(JournalDisplay.KindGroupLabel(group));
        kindCombo.SelectedIndex = 0;
        kindCombo.SelectedIndexChanged += (_, _) => RefreshJournalTab();

        var weekLabel = new Label { Text = "Week:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        var weekCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Tag = "JournalWeekFilter"
        };
        weekCombo.SelectedIndexChanged += (_, _) => RefreshJournalTab();

        var searchLabel = new Label { Text = "Search:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        var searchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Tag = "JournalSearchBox"
        };
        searchBox.TextChanged += (_, _) => RefreshJournalTab();

        filterBar.Controls.Add(kindLabel, 0, 0);
        filterBar.Controls.Add(kindCombo, 1, 0);
        filterBar.Controls.Add(weekLabel, 2, 0);
        filterBar.Controls.Add(weekCombo, 3, 0);
        filterBar.Controls.Add(searchLabel, 4, 0);
        filterBar.Controls.Add(searchBox, 5, 0);
        layout.Controls.Add(filterBar, 0, 0);
        layout.SetColumnSpan(filterBar, 2);

        var journalList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false,
            Tag = "JournalListView"
        };
        journalList.Columns.Add("Week", 70);
        journalList.Columns.Add("Kind", 130);
        journalList.Columns.Add("Title", 280);
        journalList.SelectedIndexChanged += JournalListView_SelectedIndexChanged;
        journalList.DoubleClick += JournalEntry_DoubleClick;
        journalList.Resize += (_, _) =>
        {
            if (journalList.Columns.Count >= 3)
                journalList.Columns[2].Width = Math.Max(120, journalList.ClientSize.Width - 210);
        };
        layout.Controls.Add(journalList, 0, 1);

        var detailPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        detailPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        detailPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        var detailBox = new GroupBox { Text = "Entry details", Dock = DockStyle.Fill };
        var detailText = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Tag = "JournalDetailText",
            Text = "Select a journal entry."
        };
        detailBox.Controls.Add(detailText);
        detailPanel.Controls.Add(detailBox, 0, 0);

        var addCustomEntryButton = new Button
        {
            Text = "Add Custom Entry…",
            Dock = DockStyle.Fill,
            Tag = "AddCustomJournalButton",
            Visible = _gameStateService.DMMode,
            Margin = new Padding(0, 6, 0, 0)
        };
        addCustomEntryButton.Click += CustomJournalEntryItem_Click;
        detailPanel.Controls.Add(addCustomEntryButton, 0, 1);

        layout.Controls.Add(detailPanel, 1, 1);

        tab.Controls.Add(layout);
    }

    private void RefreshJournalTab()
    {
        if (_suppressJournalRefresh) return;
        if (_tabControl.TabPages.Count <= TabIndexJournal) return;
        var journalTab = _tabControl.TabPages[TabIndexJournal];
        var journalListView = FindControl<ListView>(journalTab, "JournalListView");
        var detailText = FindControl<TextBox>(journalTab, "JournalDetailText");
        var kindCombo = FindControl<ComboBox>(journalTab, "JournalKindFilter");
        var weekCombo = FindControl<ComboBox>(journalTab, "JournalWeekFilter");
        var searchBox = FindControl<TextBox>(journalTab, "JournalSearchBox");
        if (journalListView == null) return;

        _suppressJournalRefresh = true;
        try
        {
            PopulateJournalWeekFilter(weekCombo);
        }
        finally
        {
            _suppressJournalRefresh = false;
        }

        var kindGroup = JournalKindGroup.All;
        if (kindCombo != null && kindCombo.SelectedIndex >= 0
            && kindCombo.SelectedIndex < Enum.GetValues(typeof(JournalKindGroup)).Length)
        {
            kindGroup = (JournalKindGroup)kindCombo.SelectedIndex;
        }

        int? weekFilter = null;
        bool thisWeekOnly = false;
        if (weekCombo?.SelectedItem is string weekText)
        {
            if (weekText == "This week")
                thisWeekOnly = true;
            else if (weekText != "All" && weekText.StartsWith("Week "))
            {
                var parts = weekText.Split(',');
                if (parts.Length > 0 && int.TryParse(parts[0].Replace("Week ", "").Trim(), out int weekNum))
                    weekFilter = weekNum;
            }
        }

        string search = searchBox?.Text?.Trim() ?? string.Empty;

        journalListView.BeginUpdate();
        journalListView.Items.Clear();
        ListViewItem selectedItem = null;
        foreach (var entry in GetJournalNewestFirst())
        {
            if (kindGroup != JournalKindGroup.All && JournalDisplay.GetKindGroup(entry) != kindGroup)
                continue;
            if (thisWeekOnly && (entry.Week != _stronghold.CurrentWeek || entry.Year != _stronghold.YearsSinceFoundation))
                continue;
            if (weekFilter.HasValue && entry.Week != weekFilter.Value)
                continue;
            if (!string.IsNullOrEmpty(search)
                && (entry.Title?.IndexOf(search, StringComparison.OrdinalIgnoreCase) ?? -1) < 0
                && (JournalDisplay.VisibleText(entry.Description, _gameStateService.DMMode).IndexOf(search, StringComparison.OrdinalIgnoreCase)) < 0)
                continue;

            var item = new ListViewItem(entry.Week.ToString());
            item.SubItems.Add(JournalDisplay.KindLabel(entry.Type));
            item.SubItems.Add(entry.Title);
            item.Tag = entry.Id;
            journalListView.Items.Add(item);
            if (entry.Id == _selectedJournalEntryId)
                selectedItem = item;
        }
        journalListView.EndUpdate();

        if (journalListView.Items.Count == 0)
        {
            if (detailText != null)
                detailText.Text = "No entries match.";
            return;
        }

        if (selectedItem != null)
        {
            selectedItem.Selected = true;
            selectedItem.EnsureVisible();
        }
        else if (detailText != null && journalListView.SelectedItems.Count == 0)
        {
            detailText.Text = "Select a journal entry.";
        }
    }

    private void PopulateJournalWeekFilter(ComboBox weekCombo)
    {
        if (weekCombo == null) return;
        string previous = weekCombo.SelectedItem as string ?? "All";
        var weeks = GetJournalNewestFirst()
            .Select(e => $"Week {e.Week}, Year {e.Year}")
            .Distinct()
            .ToList();

        weekCombo.BeginUpdate();
        weekCombo.Items.Clear();
        weekCombo.Items.Add("All");
        weekCombo.Items.Add("This week");
        foreach (var week in weeks)
            weekCombo.Items.Add(week);

        int index = weekCombo.Items.IndexOf(previous);
        weekCombo.SelectedIndex = index >= 0 ? index : 0;
        weekCombo.EndUpdate();
    }

    private void JournalEntry_DoubleClick(object sender, EventArgs e)
    {
        if (sender is not ListView listView || listView.SelectedItems.Count == 0) return;
        OpenPendingFromJournal(listView.SelectedItems[0].Tag as string);
    }

    private void JournalListView_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (sender is not ListView listView || listView.SelectedItems.Count == 0)
            return;
        ShowJournalDetail(listView.SelectedItems[0].Tag as string);
    }

    private void ShowJournalDetail(string entryId)
    {
        if (_tabControl.TabPages.Count <= TabIndexJournal) return;
        var detailText = FindControl<TextBox>(_tabControl.TabPages[TabIndexJournal], "JournalDetailText");
        if (detailText == null) return;

        var entry = _stronghold.Journal?.Find(j => j.Id == entryId);
        if (entry == null)
        {
            detailText.Text = "Select a journal entry.";
            _selectedJournalEntryId = null;
            return;
        }

        _selectedJournalEntryId = entry.Id;
        detailText.Text =
            $"{entry.Date}\r\n" +
            $"{JournalDisplay.KindLabel(entry.Type)}\r\n\r\n" +
            $"{entry.Title}\r\n\r\n" +
            JournalDisplay.VisibleText(entry.Description, _gameStateService.DMMode);
    }

    public void ShowJournalEntry(string entryId)
    {
        _selectedJournalEntryId = entryId;
        if (_tabControl != null && _tabControl.TabPages.Count > TabIndexJournal)
            _tabControl.SelectedIndex = TabIndexJournal;
        RefreshJournalTab();
        ShowJournalDetail(entryId);
    }

    private IEnumerable<JournalEntry> GetJournalNewestFirst()
    {
        _stronghold.Journal ??= new List<JournalEntry>();
        return _stronghold.Journal
            .Select((entry, index) => (entry, index))
            .OrderByDescending(x => x.entry.Year)
            .ThenByDescending(x => x.entry.Week)
            .ThenByDescending(x => x.index)
            .Select(x => x.entry);
    }
}
