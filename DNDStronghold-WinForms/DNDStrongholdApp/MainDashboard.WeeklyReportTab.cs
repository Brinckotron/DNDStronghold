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
    private void InitializeWeeklyReportTab(TabPage tab)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(10)
        };
        DesktopLayout.Split(layout, 58, 56, 54);
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1
        };
        header.AutoSize = true;
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var weekLabel = new Label { Text = "Week:", AutoSize = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        var weekCombo = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Tag = "WeeklyReportWeekCombo"
        };
        weekCombo.SelectedIndexChanged += WeeklyReportWeekCombo_SelectedIndexChanged;
        var summaryLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Tag = "WeeklyReportSummaryLabel",
            AutoSize = true,
            Text = "No weekly report yet. Advance a turn to generate one."
        };
        header.Controls.Add(weekLabel, 0, 0);
        header.Controls.Add(weekCombo, 1, 0);
        header.Controls.Add(summaryLabel, 2, 0);
        layout.Controls.Add(header, 0, 0);
        layout.SetColumnSpan(header, 2);

        var leftSplit = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        leftSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        leftSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
        leftSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));

        var resourcesBox = new GroupBox { Text = "Resources", Dock = DockStyle.Fill };
        var resourcesList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false,
            Tag = "WeeklyReportResourcesList"
        };
        resourcesList.Columns.Add("Resource", 90);
        resourcesList.Columns.Add("Current", 75);
        resourcesList.Columns.Add("Last Turn", 85);
        resourcesList.Columns.Add("Net Change", 95);
        resourcesList.Columns.Add("Projected", 150);
        resourcesList.DoubleClick += WeeklyReportResourcesList_DoubleClick;
        var forecast = new Button { Text = "Forecast", AutoSize = true, Enabled = false, Padding = new Padding(6, 2, 6, 2) };
        resourcesList.SelectedIndexChanged += (_, _) => forecast.Enabled = resourcesList.SelectedItems.Count > 0;
        forecast.Click += (_, _) =>
        {
            if (resourcesList.SelectedItems.Count > 0 && resourcesList.SelectedItems[0].Tag is ResourceType type
                && weekCombo.SelectedItem is WeeklyReportComboItem item)
                ShowResourceForecast(resourcesList, type, item.Report);
        };
        header.Controls.Add(forecast, 3, 0);
        DesktopLayout.Columns(resourcesList, 18, 15, 16, 20, 31);
        resourcesBox.Controls.Add(resourcesList);
        leftSplit.Controls.Add(resourcesBox, 0, 0);

        var strongholdBox = new GroupBox { Text = "Stronghold", Dock = DockStyle.Fill };
        var strongholdText = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Tag = "WeeklyReportStrongholdText"
        };
        strongholdBox.Controls.Add(strongholdText);
        leftSplit.Controls.Add(strongholdBox, 0, 1);

        var scheduleBox = new GroupBox { Text = "Schedule", Dock = DockStyle.Fill };
        var scheduleSplit = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        scheduleSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        scheduleSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        var finishedList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "WeeklyReportFinishedList"
        };
        finishedList.Columns.Add("Finished this turn", 220);
        finishedList.Columns.Add("Type", 100);
        DesktopLayout.Columns(finishedList, 70, 30);
        var upcomingList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "WeeklyReportUpcomingList"
        };
        upcomingList.Columns.Add("Due next / remaining", 180);
        upcomingList.Columns.Add("Weeks", 50);
        upcomingList.Columns.Add("Type", 90);
        DesktopLayout.Columns(upcomingList, 58, 20, 22);
        scheduleSplit.Controls.Add(finishedList, 0, 0);
        scheduleSplit.Controls.Add(upcomingList, 1, 0);
        scheduleBox.Controls.Add(scheduleSplit);
        leftSplit.Controls.Add(scheduleBox, 0, 2);

        layout.Controls.Add(leftSplit, 0, 1);

        var journalBox = new GroupBox { Text = "This turn's journal", Dock = DockStyle.Fill };
        var journalLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        journalLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        journalLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        journalLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var turnJournalList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false,
            Tag = "WeeklyReportJournalList"
        };
        turnJournalList.Columns.Add("Kind", 110);
        turnJournalList.Columns.Add("Title", 220);
        DesktopLayout.Columns(turnJournalList, 32, 68);
        turnJournalList.SelectedIndexChanged += WeeklyReportJournalList_SelectedIndexChanged;
        turnJournalList.DoubleClick += JournalEntry_DoubleClick;
        var turnJournalDetail = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Tag = "WeeklyReportJournalDetail",
            Text = "Select an entry."
        };
        var openJournalButton = new Button
        {
            Text = "Open in Journal",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Tag = "WeeklyReportOpenJournalButton",
            Enabled = false
        };
        openJournalButton.Click += WeeklyReportOpenJournalButton_Click;
        journalLayout.Controls.Add(turnJournalList, 0, 0);
        journalLayout.Controls.Add(turnJournalDetail, 0, 1);
        journalLayout.Controls.Add(openJournalButton, 0, 2);
        journalBox.Controls.Add(journalLayout);
        layout.Controls.Add(journalBox, 1, 1);

        tab.Controls.Add(layout);
    }

    private void RefreshWeeklyReportTab()
    {
        if (_tabControl.TabPages.Count <= TabIndexWeeklyReport) return;
        var tab = _tabControl.TabPages[TabIndexWeeklyReport];
        var weekCombo = FindControl<ComboBox>(tab, "WeeklyReportWeekCombo");
        var summaryLabel = FindControl<Label>(tab, "WeeklyReportSummaryLabel");
        var resourcesList = FindControl<ListView>(tab, "WeeklyReportResourcesList");
        var strongholdText = FindControl<TextBox>(tab, "WeeklyReportStrongholdText");
        var finishedList = FindControl<ListView>(tab, "WeeklyReportFinishedList");
        var upcomingList = FindControl<ListView>(tab, "WeeklyReportUpcomingList");
        var journalList = FindControl<ListView>(tab, "WeeklyReportJournalList");
        var journalDetail = FindControl<TextBox>(tab, "WeeklyReportJournalDetail");
        var openButton = FindControl<Button>(tab, "WeeklyReportOpenJournalButton");

        _stronghold.WeeklyReports ??= new List<WeeklyReport>();

        if (weekCombo != null)
        {
            weekCombo.SelectedIndexChanged -= WeeklyReportWeekCombo_SelectedIndexChanged;
            weekCombo.Items.Clear();
            for (int i = _stronghold.WeeklyReports.Count - 1; i >= 0; i--)
            {
                var report = _stronghold.WeeklyReports[i];
                weekCombo.Items.Add(new WeeklyReportComboItem(report));
            }

            if (_openWeeklyReportAfterTurn && _stronghold.CurrentWeeklyReport != null)
            {
                _selectedWeeklyReportId = _stronghold.CurrentWeeklyReport.Id;
                _openWeeklyReportAfterTurn = false;
            }

            int selectIndex = 0;
            if (!string.IsNullOrEmpty(_selectedWeeklyReportId))
            {
                for (int i = 0; i < weekCombo.Items.Count; i++)
                {
                    if (weekCombo.Items[i] is WeeklyReportComboItem item && item.Report.Id == _selectedWeeklyReportId)
                    {
                        selectIndex = i;
                        break;
                    }
                }
            }
            if (weekCombo.Items.Count > 0)
                weekCombo.SelectedIndex = selectIndex;
            weekCombo.SelectedIndexChanged += WeeklyReportWeekCombo_SelectedIndexChanged;
        }

        var selectedReport = GetSelectedWeeklyReport(weekCombo);
        if (selectedReport == null)
        {
            if (summaryLabel != null)
                summaryLabel.Text = "No weekly report yet. Advance a turn to generate one.";
            resourcesList?.Items.Clear();
            finishedList?.Items.Clear();
            upcomingList?.Items.Clear();
            journalList?.Items.Clear();
            if (strongholdText != null) strongholdText.Text = string.Empty;
            if (journalDetail != null) journalDetail.Text = "Select an entry.";
            if (openButton != null) openButton.Enabled = false;
            return;
        }

        _selectedWeeklyReportId = selectedReport.Id;
        bool isLatest = _stronghold.CurrentWeeklyReport != null
            && selectedReport.Id == _stronghold.CurrentWeeklyReport.Id;

        if (summaryLabel != null)
        {
            summaryLabel.Text = $"Week {selectedReport.Week}, Year {selectedReport.Year} · {selectedReport.Season}"
                + (isLatest ? "  (latest)" : "  (archived)");
        }

        if (resourcesList != null)
        {
            _weeklyReportBoldFont ??= new Font(resourcesList.Font, FontStyle.Bold);
            var selectedType = resourcesList.SelectedItems.Count > 0 ? resourcesList.SelectedItems[0].Tag : null;
            resourcesList.BeginUpdate();
            resourcesList.Items.Clear();
            foreach (var change in selectedReport.ResourceChanges)
            {
                int lastTurn = change.PreviousAmount;
                int turnEndAmount = change.CurrentAmount;
                int netChange = turnEndAmount - lastTurn;
                int current = turnEndAmount;
                if (isLatest)
                {
                    var live = _stronghold.Resources.Find(r => r.Type == change.ResourceType);
                    if (live != null)
                        current = live.Amount;
                }

                long? projected = isLatest
                    ? ResourceForecastService.Trend(_stronghold, change.ResourceType)?.Projected
                    : selectedReport.SavedOutlook?.Find(o => o.ResourceType == change.ResourceType)?.ProjectedAmount;
                long projectedNet = projected.GetValueOrDefault() - current;

                string netText = netChange > 0 ? $"+{netChange}" : netChange.ToString();
                string projectedNetText = projectedNet > 0 ? $"+{projectedNet}" : projectedNet.ToString();

                var item = new ListViewItem(change.ResourceType.ToString());
                item.UseItemStyleForSubItems = false;
                item.SubItems.Add(current.ToString());
                item.SubItems.Add(lastTurn.ToString());
                item.SubItems.Add(netText);
                item.SubItems.Add(projected.HasValue ? $"{projected} ({projectedNetText})" : "Unavailable");
                item.Tag = change.ResourceType;

                item.SubItems[1].Font = _weeklyReportBoldFont;
                item.SubItems[3].ForeColor = netChange > 0 ? Color.DarkGreen
                    : netChange < 0 ? Color.DarkRed
                    : Color.Black;
                if (projected.HasValue) item.SubItems[4].ForeColor = GetProjectedResourceColor(current, projected.Value);

                resourcesList.Items.Add(item);
                if (Equals(selectedType, item.Tag)) item.Selected = item.Focused = true;
            }
            resourcesList.EndUpdate();
        }

        if (strongholdText != null)
        {
            var departed = selectedReport.DepartedNpcNames != null && selectedReport.DepartedNpcNames.Count > 0
                ? string.Join(", ", selectedReport.DepartedNpcNames)
                : "None";
            strongholdText.Text =
                $"Morale: {selectedReport.MoraleBefore} → {selectedReport.MoraleAfter}\r\n" +
                $"Population: {selectedReport.PopulationBefore} → {selectedReport.PopulationAfter}\r\n" +
                $"Hungry: {selectedReport.HungryAfter}   Starving: {selectedReport.StarvingAfter}\r\n" +
                $"Departed: {departed}";
        }

        if (finishedList != null)
        {
            finishedList.BeginUpdate();
            finishedList.Items.Clear();
            foreach (var done in selectedReport.CompletedProjects)
            {
                var item = new ListViewItem(done.Name);
                item.SubItems.Add(done.Type);
                finishedList.Items.Add(item);
            }
            if (finishedList.Items.Count == 0)
                finishedList.Items.Add(new ListViewItem("None this turn"));
            finishedList.EndUpdate();
        }

        if (upcomingList != null)
        {
            upcomingList.BeginUpdate();
            upcomingList.Items.Clear();
            IEnumerable<UpcomingCompletion> upcoming = selectedReport.UpcomingCompletions;
            if (isLatest)
                upcoming = BuildLiveUpcomingCompletions();

            foreach (var next in upcoming.OrderBy(u => u.WeeksRemaining).ThenBy(u => u.Name))
            {
                var item = new ListViewItem(next.Name);
                item.SubItems.Add(next.WeeksRemaining.ToString());
                item.SubItems.Add(next.Type);
                upcomingList.Items.Add(item);
            }
            if (upcomingList.Items.Count == 0)
                upcomingList.Items.Add(new ListViewItem("None scheduled"));
            upcomingList.EndUpdate();
        }

        if (journalList != null)
        {
            journalList.BeginUpdate();
            journalList.Items.Clear();
            var linked = new HashSet<string>(selectedReport.TurnJournalEntryIds ?? new List<string>());
            var seen = new HashSet<string>();
            foreach (var entry in _stronghold.Journal ?? new List<JournalEntry>())
            {
                if (entry == null || string.IsNullOrEmpty(entry.Id) || !seen.Add(entry.Id)) continue;
                bool datedHere = entry.Week == selectedReport.Week && entry.Year == selectedReport.Year;
                if (!datedHere && !linked.Contains(entry.Id)) continue;
                var item = new ListViewItem(JournalDisplay.KindLabel(entry.Type));
                item.SubItems.Add(entry.Title);
                item.Tag = entry.Id;
                journalList.Items.Add(item);
            }
            journalList.EndUpdate();
            if (journalDetail != null)
                journalDetail.Text = journalList.Items.Count == 0
                    ? "No journal entries were written during this turn."
                    : "Select an entry.";
            if (openButton != null) openButton.Enabled = false;
        }
    }

    private List<UpcomingCompletion> BuildLiveUpcomingCompletions()
    {
        var list = new List<UpcomingCompletion>();
        foreach (var building in _stronghold.Buildings)
        {
            if (building.ConstructionStatus == BuildingStatus.UnderConstruction)
            {
                list.Add(new UpcomingCompletion
                {
                    Id = building.Id,
                    Name = building.Name,
                    Type = "Building Construction",
                    WeeksRemaining = building.ConstructionTimeRemaining
                });
            }
            else if (building.ConstructionStatus == BuildingStatus.Repairing)
            {
                list.Add(new UpcomingCompletion
                {
                    Id = building.Id,
                    Name = building.Name,
                    Type = "Building Repair",
                    WeeksRemaining = building.RepairTimeRemaining
                });
            }
            else if (building.ConstructionStatus == BuildingStatus.Upgrading)
            {
                list.Add(new UpcomingCompletion
                {
                    Id = building.Id,
                    Name = building.Name,
                    Type = "Building Upgrade",
                    WeeksRemaining = building.ConstructionTimeRemaining
                });
            }

            if (building.CurrentProject != null)
            {
                list.Add(new UpcomingCompletion
                {
                    Id = building.CurrentProject.Id,
                    Name = $"{building.CurrentProject.Name} ({building.Name})",
                    Type = building.CurrentProject.TimeRemaining <= 0
                        ? "Project (ready to resolve)"
                        : "Project",
                    WeeksRemaining = building.CurrentProject.TimeRemaining
                });
            }
        }

        foreach (var mission in _stronghold.ActiveMissions)
        {
            list.Add(new UpcomingCompletion
            {
                Id = mission.Id,
                Name = mission.Name,
                Type = "Mission",
                WeeksRemaining = mission.WeeksRemaining
            });
        }

        return list;
    }

    private WeeklyReport GetSelectedWeeklyReport(ComboBox weekCombo)
    {
        if (weekCombo?.SelectedItem is WeeklyReportComboItem item)
            return item.Report;
        return _stronghold.CurrentWeeklyReport;
    }

    private static Color GetProjectedResourceColor(int current, long projected)
    {
        if (projected <= 0)
            return Color.Red;
        if (projected > current)
            return Color.Green;
        if (projected < current)
            return Color.Goldenrod; // readable yellow on light backgrounds
        return Color.Black;
    }

    private void WeeklyReportWeekCombo_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (sender is ComboBox combo && combo.SelectedItem is WeeklyReportComboItem item)
            _selectedWeeklyReportId = item.Report.Id;
        RefreshWeeklyReportTab();
    }

    private void WeeklyReportResourcesList_DoubleClick(object sender, EventArgs e)
    {
        if (sender is not ListView listView || listView.SelectedItems.Count == 0)
            return;
        if (listView.SelectedItems[0].Tag is ResourceType resourceType)
            ShowResourceInTab(resourceType);
    }

    private void WeeklyReportJournalList_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (_tabControl.TabPages.Count <= TabIndexWeeklyReport) return;
        var detail = FindControl<TextBox>(_tabControl.TabPages[TabIndexWeeklyReport], "WeeklyReportJournalDetail");
        var openButton = FindControl<Button>(_tabControl.TabPages[TabIndexWeeklyReport], "WeeklyReportOpenJournalButton");
        if (detail == null) return;

        if (sender is not ListView listView || listView.SelectedItems.Count == 0)
        {
            detail.Text = "Select an entry.";
            if (openButton != null) openButton.Enabled = false;
            return;
        }

        string entryId = listView.SelectedItems[0].Tag as string;
        var entry = _stronghold.Journal.Find(j => j.Id == entryId);
        if (entry == null)
        {
            detail.Text = "Entry not found.";
            if (openButton != null) openButton.Enabled = false;
            return;
        }

        detail.Text = $"{entry.Date}\r\n{JournalDisplay.KindLabel(entry.Type)}\r\n\r\n{entry.Title}\r\n\r\n{JournalDisplay.VisibleText(entry.Description, _gameStateService.DMMode)}";
        if (openButton != null)
        {
            openButton.Enabled = true;
            openButton.Tag = entry.Id;
        }
    }

    private void WeeklyReportOpenJournalButton_Click(object sender, EventArgs e)
    {
        if (sender is Button button && button.Tag is string entryId)
            ShowJournalEntry(entryId);
    }

    private sealed class WeeklyReportComboItem
    {
        public WeeklyReport Report { get; }
        public WeeklyReportComboItem(WeeklyReport report) => Report = report;
        public override string ToString() => $"Week {Report.Week}, Year {Report.Year}";
    }
}
