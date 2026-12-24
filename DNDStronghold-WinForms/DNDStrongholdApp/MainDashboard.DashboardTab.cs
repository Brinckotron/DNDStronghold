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
    private void InitializeDashboardTab(TabPage tab)
    {
        var mainLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3 };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 0));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 230));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var info = CreateStrongholdInfoPanel(out var infoGrid, out var management);
        var controls = CreateControlsPanel();
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        body.Controls.Add(CreateBuildingSummaryPanel(), 0, 0);
        body.Controls.Add(CreateNPCSummaryPanel(), 1, 0);
        body.Controls.Add(CreateRecentEventsPanel(), 0, 1);
        body.Controls.Add(CreateTradeSummaryPanel(), 1, 1);
        mainLayout.Controls.Add(info, 0, 0);
        mainLayout.Controls.Add(CreateResourceSummaryPanel(), 1, 0);
        mainLayout.Controls.Add(body, 0, 1);
        mainLayout.SetColumnSpan(body, 3);
        mainLayout.Controls.Add(controls, 0, 2);
        mainLayout.SetColumnSpan(controls, 3);

        DesktopLayout.Adapt(mainLayout, view =>
        {
            bool wide = view == DesktopView.Expanded;
            float left = wide ? 31 : view == DesktopView.Compact ? 54 : 50;
            mainLayout.ColumnStyles[0].Width = left;
            mainLayout.ColumnStyles[1].Width = wide ? 38 : 100 - left;
            mainLayout.ColumnStyles[2].Width = wide ? 31 : 0;
            mainLayout.RowStyles[0].Height = Math.Max(230, Font.Height * (wide ? 12 : 10) + 30);
            mainLayout.SetColumnSpan(controls, wide ? 1 : 3);
            mainLayout.SetCellPosition(controls, wide ? new(2, 0) : new(0, 2));
            controls.AutoSize = !wide;
            infoGrid.ColumnStyles[0].Width = wide ? 100 : 52;
            infoGrid.ColumnStyles[1].Width = wide ? 0 : 48;
            if (wide && management.Parent != controls)
            {
                var focused = management.ContainsFocus ? ActiveControl : null;
                controls.Controls.Add(management);
                management.BringToFront();
                focused?.Focus();
            }
            else if (!wide && management.Parent != infoGrid)
            {
                var focused = management.ContainsFocus ? ActiveControl : null;
                infoGrid.Controls.Add(management, 1, 0);
                focused?.Focus();
            }
        });
        tab.Controls.Add(mainLayout);
    }

    private string StandingSummary() =>
        $"Morale {_stronghold.CurrentMorale}/100 ({_gameStateService.GetMoraleStatus()})  |  Reputation {_stronghold.Reputation}";

    private void ShowStandingDetails(LinkLabel origin)
    {
        using var dialog = new StandingDetailsDialog(_stronghold);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            if (dialog.NavigateTo == StandingTab.Reputation)
            {
                ShowTradeInTab();
                return;
            }
            if (dialog.NavigateTo == StandingTab.Morale)
                ShowRationingDialog(CheckForFoodShortage());
        }
        origin.Focus();
    }

    private GroupBox CreateStrongholdInfoPanel(out TableLayoutPanel outer, out Panel managePanel)
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "Stronghold Information";
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        groupBox.Tag = "StrongholdInfoPanel";

        // Left: stats. Right: food/payroll management (uses the empty space).
        outer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(4)
        };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));

        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Top;
        layout.AutoSize = true;
        layout.ColumnCount = 2;
        layout.RowCount = 7;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        
        // Add labels
        layout.Controls.Add(new Label { Text = "Name:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true }, 0, 0);
        layout.Controls.Add(new Label { Text = _stronghold.Name, TextAlign = ContentAlignment.MiddleLeft, Tag = "StrongholdName", AutoSize = true }, 1, 0);
        
        layout.Controls.Add(new Label { Text = "Location:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true }, 0, 1);
        layout.Controls.Add(new Label { Text = _stronghold.Location, TextAlign = ContentAlignment.MiddleLeft, Tag = "StrongholdLocation", AutoSize = true }, 1, 1);
        
        layout.Controls.Add(new Label { Text = "Level:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true }, 0, 2);
        layout.Controls.Add(new Label { Text = _stronghold.Level.ToString(), TextAlign = ContentAlignment.MiddleLeft, Tag = "StrongholdLevel", AutoSize = true }, 1, 2);
        
        var standing = new LinkLabel
        {
            Text = StandingSummary(), Tag = "StrongholdMorale", AutoSize = true,
            Dock = DockStyle.Fill, TabStop = true, UseMnemonic = false, LinkColor = SystemColors.HotTrack
        };
        standing.LinkClicked += (_, _) => ShowStandingDetails(standing);
        standing.KeyDown += (_, e) =>
        {
            if (e.KeyData != Keys.Space) return;
            e.SuppressKeyPress = true;
            ShowStandingDetails(standing);
        };
        layout.Controls.Add(standing, 0, 3);
        layout.SetColumnSpan(standing, 2);

        layout.Controls.Add(new Label { Text = "Status:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true }, 0, 4);
        layout.Controls.Add(new Label
        {
            Text = _stronghold.IsBankrupt ? "BANKRUPT" : "Solvent",
            TextAlign = ContentAlignment.MiddleLeft,
            Tag = "StrongholdBankruptcy",
            AutoSize = true,
            ForeColor = _stronghold.IsBankrupt ? Color.Firebrick : Color.DarkGreen
        }, 1, 4);

        var defenseSnapshot = CombatService.Calculate(_stronghold);
        layout.Controls.Add(new Label { Text = "Defense:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true }, 0, 5);
        layout.Controls.Add(new Label
        {
            Text = $"{defenseSnapshot.TotalDefense}  ({defenseSnapshot.BuildingDefense}+{defenseSnapshot.NpcCombat})",
            TextAlign = ContentAlignment.MiddleLeft,
            Tag = "StrongholdDefense",
            AutoEllipsis = true,
            AutoSize = true
        }, 1, 5);
        layout.Controls.Add(new Label { Text = "Perception:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true }, 0, 6);
        layout.Controls.Add(new Label { Text = defenseSnapshot.Perception.ToString(), TextAlign = ContentAlignment.MiddleLeft, Tag = "StrongholdPerception", AutoSize = true }, 1, 6);

        managePanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 4, 4),
            Tag = "StrongholdManagePanel"
        };
        AddManagementButtons(managePanel);

        var stats = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        stats.Controls.Add(layout);
        outer.Controls.Add(stats, 0, 0);
        outer.Controls.Add(managePanel, 1, 0);
        groupBox.Controls.Add(outer);
        return groupBox;
    }

    private GroupBox CreateResourceSummaryPanel()
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "Resources";
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        groupBox.Tag = "ResourceSummaryPanel";
        
        ListView listView = new ListView();
        listView.Dock = DockStyle.Fill;
        listView.View = View.Details;
        listView.FullRowSelect = true;
        listView.Tag = "ResourceSummaryList";
        
        // Add columns
        listView.Columns.Add("Resource", 100);
        listView.Columns.Add("Amount", 70);
        listView.Columns.Add("Weekly Change", 100);
        
        DesktopLayout.Columns(listView, 40, 25, 35);
        
        // Add items for each resource with enhanced display
        foreach (var resource in _stronghold.Resources)
        {
            // Add resource symbol to name
            string symbol = resource.Type.GetSymbol();
            ListViewItem item = new ListViewItem($"{symbol} {resource.Type}");
            item.SubItems.Add(resource.Amount.ToString());
            
            // Enhanced weekly change display
            string changeText = $"{(resource.NetWeeklyChange >= 0 ? "+" : "")}{resource.NetWeeklyChange}";
            item.SubItems.Add(changeText);
            
            // Color coding based on net change
            if (resource.NetWeeklyChange > 0)
                item.ForeColor = Color.DarkGreen;
            else if (resource.NetWeeklyChange < 0)
                item.ForeColor = Color.DarkRed;
            else
                item.ForeColor = Color.Black;
            
            item.Tag = resource; // Store resource for navigation
            listView.Items.Add(item);
        }
        
        // Double-click to open in Resources tab
        listView.DoubleClick += (s, e) => {
            if (listView.SelectedItems.Count > 0)
            {
                var resource = (Resource)listView.SelectedItems[0].Tag;
                ShowResourceInTab(resource.Type);
            }
        };
        
        groupBox.Controls.Add(listView);
        
        return groupBox;
    }

    private GroupBox CreateBuildingSummaryPanel()
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "Buildings";
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        groupBox.Tag = "BuildingSummaryPanel";
        
        ListView listView = new ListView();
        listView.Dock = DockStyle.Fill;
        listView.View = View.Details;
        listView.FullRowSelect = true;
        listView.Tag = "BuildingSummaryList";
        
        // Add columns
        listView.Columns.Add("Name", 120);
        listView.Columns.Add("Type", 80);
        listView.Columns.Add("Workers", 70);
        listView.Columns.Add("Level", 50);
        listView.Columns.Add("Status", 130);
        
        DesktopLayout.Columns(listView, 23, 18, 15, 10, 34);
        
        // Add items for each building
        foreach (var building in _stronghold.Buildings)
        {
            string statusText = building.ConstructionStatus.ToString();
            if (building.ConstructionStatus == BuildingStatus.UnderConstruction ||
                building.ConstructionStatus == BuildingStatus.Repairing ||
                building.ConstructionStatus == BuildingStatus.Upgrading)
            {
                if (building.AssignedWorkers.Count == 0)
                {
                    statusText += " (No Workers)";
                }
                else
            {
                statusText += $" ({building.ConstructionProgress}%)";
                }
            }
            ListViewItem item = new ListViewItem(building.Name);
            item.SubItems.Add(building.TypeName);
            
            // Show regular workers (not including construction crew)
            int regularWorkers = building.AssignedWorkers.Count;
            string workerText = $"{regularWorkers}/{building.GetWorkerSlots()}";
            if (building.DedicatedConstructionCrew.Count > 0)
            {
                workerText += $" (+{building.DedicatedConstructionCrew.Count})";
            }
            item.SubItems.Add(workerText);
            
            item.SubItems.Add(building.Level.ToString());
            item.SubItems.Add(statusText);
            item.Tag = building.Id; // Add building ID as Tag
            
            // Set color based on building status
            if (building.ConstructionStatus == BuildingStatus.Damaged)
            {
                item.ForeColor = Color.Red;
            }
            else if (building.ConstructionStatus == BuildingStatus.UnderConstruction)
            {
                item.ForeColor = Color.Blue;
            }
            else if (building.ConstructionStatus == BuildingStatus.Repairing)
            {
                item.ForeColor = Color.Orange;
            }
            
            listView.Items.Add(item);
        }
        
        // Double-click to open in Buildings tab
        listView.DoubleClick += (s, e) => {
            if (listView.SelectedItems.Count > 0)
            {
                string buildingId = (string)listView.SelectedItems[0].Tag;
                ShowBuildingInTab(buildingId);
            }
        };
        
        // Add column click handler for sorting
        listView.ColumnClick += DashboardBuildingsListView_ColumnClick;
        
        groupBox.Controls.Add(listView);
        return groupBox;
    }

    private GroupBox CreateTradeSummaryPanel()
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "Trade";
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        groupBox.Tag = "TradeSummaryPanel";

        ListView listView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            Tag = "TradeSummaryList"
        };
        listView.Columns.Add("Item", 220);
        listView.Columns.Add("Detail", 180);
        DesktopLayout.Columns(listView, 68, 32);
        groupBox.Controls.Add(listView);
        return groupBox;
    }

    private GroupBox CreateNPCSummaryPanel()
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "NPCs";
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        groupBox.Tag = "NPCSummaryPanel";
        
        ListView listView = new ListView();
        listView.Dock = DockStyle.Fill;
        listView.View = View.Details;
        listView.FullRowSelect = true;
        listView.Tag = "NPCSummaryList";
        
        // Add columns
        listView.Columns.Add("Name", 150);
        listView.Columns.Add("Type", 100);
        listView.Columns.Add("Assignment", 150);
        listView.Columns.Add("Status", 100);
        
        DesktopLayout.Columns(listView, 27, 19, 34, 20);
        
        // Add items for each NPC
        foreach (var npc in _stronghold.NPCs)
        {
            ListViewItem item = new ListViewItem(npc.Name);
            item.SubItems.Add(npc.Type.ToString());
            item.SubItems.Add(npc.Assignment.Type == AssignmentType.Unassigned ? "Unassigned" : npc.Assignment.TargetName);
            // Status column: show health states and hunger status
            var statusTexts = new List<string>();
            
            // Add health states
            if (npc.States != null && npc.States.Any())
            {
                statusTexts.AddRange(npc.States.Select(s => s.Type.ToString()));
            }
            
            // Add hunger status
            if (npc.HungerState != HungerStatus.WellFed)
            {
                string hungerText = npc.HungerState.ToString();
                if (npc.StarvationProgress > 0)
                {
                    hungerText += $" ({npc.StarvationProgress})";
                }
                statusTexts.Add(hungerText);
            }
            
            string status = statusTexts.Any() ? string.Join(", ", statusTexts) : "Healthy";
            item.SubItems.Add(status);
            
            // Color-code based on hunger status
            if (npc.HungerState == HungerStatus.Starving)
                item.ForeColor = Color.Red;
            else if (npc.HungerState == HungerStatus.Hungry)
                item.ForeColor = Color.Orange;
            item.Tag = npc.Id;
            listView.Items.Add(item);
        }
        // Double-click to open in NPCs tab
        listView.DoubleClick += (s, e) => {
            if (listView.SelectedItems.Count > 0)
            {
                string npcId = (string)listView.SelectedItems[0].Tag;
                ShowNPCInTab(npcId);
            }
        };
        
        // Add column click handler for sorting
        listView.ColumnClick += DashboardNPCsListView_ColumnClick;
        
        groupBox.Controls.Add(listView);
        return groupBox;
    }

    private GroupBox CreateRecentEventsPanel()
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "Recent Events";
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        groupBox.Tag = "RecentEventsPanel";
        
        ListView listView = new ListView();
        listView.Dock = DockStyle.Fill;
        listView.View = View.Details;
        listView.FullRowSelect = true;
        listView.ShowItemToolTips = true;
        listView.Tag = "RecentEventsList";
        
        // Add columns
        listView.Columns.Add("Date", 100);
        listView.Columns.Add("Event", 300);
        
        DesktopLayout.Columns(listView, 30, 70);

        listView.DoubleClick += RecentEventsList_DoubleClick;
        
        groupBox.Controls.Add(listView);
        return groupBox;
    }

    private void RecentEventsList_DoubleClick(object sender, EventArgs e)
    {
        if (sender is not ListView listView || listView.SelectedItems.Count == 0)
            return;
        if (listView.SelectedItems[0].Tag is not string entryId)
            return;
        ShowJournalEntry(entryId);
    }

    private GroupBox CreateControlsPanel()
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "Controls";
        groupBox.AutoSize = true;
        groupBox.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Bottom;
        layout.AutoSize = true;
        layout.ColumnCount = 2;
        layout.RowCount = 1;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        
        // Add Save and Load buttons side by side, narrower
        Button saveButton = new Button();
        saveButton.Text = "Save State";
        saveButton.Dock = DockStyle.None;
        saveButton.AutoSize = true;
        saveButton.Anchor = AnchorStyles.None;
        saveButton.Padding = new Padding(10, 2, 10, 2);
        saveButton.Click += SaveButton_Click;
        
        Button loadButton = new Button();
        loadButton.Text = "Load State";
        loadButton.Dock = DockStyle.None;
        loadButton.AutoSize = true;
        loadButton.Anchor = AnchorStyles.None;
        loadButton.Padding = new Padding(10, 2, 10, 2);
        loadButton.Click += LoadButton_Click;
        
        layout.Controls.Add(saveButton, 0, 0);
        layout.Controls.Add(loadButton, 1, 0);
        
        groupBox.Controls.Add(layout);
        return groupBox;
    }

    private void RefreshDashboardTab()
    {
        // Update Stronghold Info Panel
        var strongholdInfoPanel = FindControl<GroupBox>(_tabControl.TabPages[0], "StrongholdInfoPanel");
        if (strongholdInfoPanel != null)
        {
            var nameLabel = FindControl<Label>(strongholdInfoPanel, "StrongholdName");
            var locationLabel = FindControl<Label>(strongholdInfoPanel, "StrongholdLocation");
            var levelLabel = FindControl<Label>(strongholdInfoPanel, "StrongholdLevel");
            var moraleLabel = FindControl<Label>(strongholdInfoPanel, "StrongholdMorale");
            var bankruptcyLabel = FindControl<Label>(strongholdInfoPanel, "StrongholdBankruptcy");
            var defenseLabel = FindControl<Label>(strongholdInfoPanel, "StrongholdDefense");
            var perceptionLabel = FindControl<Label>(strongholdInfoPanel, "StrongholdPerception");
            
            if (nameLabel != null) nameLabel.Text = _stronghold.Name;
            if (locationLabel != null) locationLabel.Text = _stronghold.Location;
            if (levelLabel != null) levelLabel.Text = _stronghold.Level.ToString();
            if (moraleLabel != null) moraleLabel.Text = StandingSummary();

            if (bankruptcyLabel != null)
            {
                bankruptcyLabel.Text = _stronghold.IsBankrupt ? "BANKRUPT" : "Solvent";
                bankruptcyLabel.ForeColor = _stronghold.IsBankrupt ? Color.Firebrick : Color.DarkGreen;
            }

            var snapshot = CombatService.Calculate(_stronghold);
            if (defenseLabel != null)
            {
                defenseLabel.Text = $"{snapshot.TotalDefense}  ({snapshot.BuildingDefense}+{snapshot.NpcCombat})";
                defenseLabel.AutoEllipsis = true;
            }
            if (perceptionLabel != null)
                perceptionLabel.Text = snapshot.Perception.ToString();
        }

        // Update Building Summary Panel
        var buildingSummaryPanel = FindControl<GroupBox>(_tabControl.TabPages[0], "BuildingSummaryPanel");
        if (buildingSummaryPanel != null)
        {
            var listView = FindControl<ListView>(buildingSummaryPanel, "BuildingSummaryList");
            if (listView != null)
            {
                listView.Items.Clear();
                foreach (var building in _stronghold.Buildings)
                {
                    string statusText = building.ConstructionStatus.ToString();
                    if (building.ConstructionStatus == BuildingStatus.UnderConstruction ||
                        building.ConstructionStatus == BuildingStatus.Repairing ||
                        building.ConstructionStatus == BuildingStatus.Upgrading)
                    {
                        statusText += $" ({building.ConstructionProgress}%)";
                    }
                    ListViewItem item = new ListViewItem(building.Name);
                    item.SubItems.Add(building.TypeName);
                    
                    // Show regular workers (not including construction crew)
                    int regularWorkers = building.AssignedWorkers.Count;
                    string workerText = $"{regularWorkers}/{building.GetWorkerSlots()}";
                    if (building.DedicatedConstructionCrew.Count > 0)
                    {
                        workerText += $" (+{building.DedicatedConstructionCrew.Count})";
                    }
                    item.SubItems.Add(workerText);
                    
                    item.SubItems.Add(building.Level.ToString());
                    item.SubItems.Add(statusText);
                    item.Tag = building.Id; // Add building ID as Tag
                    
                    if (building.ConstructionStatus == BuildingStatus.Damaged)
                        item.ForeColor = Color.Red;
                    else if (building.ConstructionStatus == BuildingStatus.UnderConstruction)
                        item.ForeColor = Color.Blue;
                    else if (building.ConstructionStatus == BuildingStatus.Repairing)
                        item.ForeColor = Color.Orange;
                    
                    listView.Items.Add(item);
                }
                
                // Maintain sorting if a column was previously sorted
                if (_dashboardBuildingsSortedColumn != -1)
                {
                    listView.ListViewItemSorter = new DashboardBuildingsListViewSorter(_dashboardBuildingsSortedColumn, _dashboardBuildingsSortOrder);
                }
            }
        }

        // Update Resource Summary Panel
            
        var resourceSummaryPanel = FindControl<GroupBox>(_tabControl.TabPages[0], "ResourceSummaryPanel");
        if (resourceSummaryPanel != null)
        {
            var listView = FindControl<ListView>(resourceSummaryPanel, "ResourceSummaryList");
            if (listView != null)
            {
                listView.Items.Clear();
                foreach (var resource in _stronghold.Resources)
                {
                    // Add resource symbol to name
                    string symbol = resource.Type.GetSymbol();
                    ListViewItem item = new ListViewItem($"{symbol} {resource.Type}");
                    item.SubItems.Add(resource.Amount.ToString());
                    
                    // Enhanced weekly change display
                    string changeText = $"{(resource.NetWeeklyChange >= 0 ? "+" : "")}{resource.NetWeeklyChange}";
                    item.SubItems.Add(changeText);
                    
                    // Color coding based on net change
                    if (resource.NetWeeklyChange > 0)
                        item.ForeColor = Color.DarkGreen;
                    else if (resource.NetWeeklyChange < 0)
                        item.ForeColor = Color.DarkRed;
                    else
                        item.ForeColor = Color.Black;
                    
                    item.Tag = resource; // Store resource for navigation
                    listView.Items.Add(item);
                }
            }
        }

        // Update NPC Summary Panel
        var npcSummaryPanel = FindControl<GroupBox>(_tabControl.TabPages[0], "NPCSummaryPanel");
        if (npcSummaryPanel != null)
        {
            var listView = FindControl<ListView>(npcSummaryPanel, "NPCSummaryList");
            if (listView != null)
            {
                listView.Items.Clear();
                foreach (var npc in _stronghold.NPCs)
                {
                    ListViewItem item = new ListViewItem(npc.Name);
                    item.SubItems.Add(npc.Type.ToString());
                    item.SubItems.Add(npc.Assignment.Type == AssignmentType.Unassigned ? "Unassigned" : npc.Assignment.TargetName);
                    
                    // Status column: show health states and hunger status
                    var statusTexts = new List<string>();
                    
                    // Add health states
                    if (npc.States != null && npc.States.Any())
                    {
                        statusTexts.AddRange(npc.States.Select(s => s.Type.ToString()));
                    }
                    
                    // Add hunger status
                    if (npc.HungerState != HungerStatus.WellFed)
                    {
                        string hungerText = npc.HungerState.ToString();
                if (npc.StarvationProgress > 0)
                {
                    hungerText += $" ({npc.StarvationProgress})";
                }
                        statusTexts.Add(hungerText);
                    }
                    
                    string status = statusTexts.Any() ? string.Join(", ", statusTexts) : "Healthy";
                    item.SubItems.Add(status);
                    
                    // Color-code based on hunger status
                    if (npc.HungerState == HungerStatus.Starving)
                        item.ForeColor = Color.Red;
                    else if (npc.HungerState == HungerStatus.Hungry)
                        item.ForeColor = Color.Orange;
                    item.Tag = npc.Id;
                    listView.Items.Add(item);
                }
                
                // Maintain sorting if a column was previously sorted
                if (_dashboardNPCsSortedColumn != -1)
                {
                    listView.ListViewItemSorter = new DashboardNPCsListViewSorter(_dashboardNPCsSortedColumn, _dashboardNPCsSortOrder);
                }
            }
        }

        // Update Recent Events Panel
        var recentEventsPanel = FindControl<GroupBox>(_tabControl.TabPages[0], "RecentEventsPanel");
        if (recentEventsPanel != null)
        {
            var listView = FindControl<ListView>(recentEventsPanel, "RecentEventsList");
            if (listView != null)
            {
                listView.Items.Clear();
                _stronghold.ActiveEvents ??= new System.Collections.Generic.List<ActiveStrongholdEvent>();
                foreach (var ev in _stronghold.ActiveEvents)
                {
                    var active = new ListViewItem(ev.UntilRemoved ? "Until removed" : $"{ev.WeeksRemaining}w left");
                    active.SubItems.Add(ev.Name);
                    active.ToolTipText = string.IsNullOrWhiteSpace(ev.Description) ? ev.Name : ev.Description;
                    active.ForeColor = ev.Kind switch
                    {
                        EventTemplateKind.Disaster => Color.Firebrick,
                        EventTemplateKind.Criminal => Color.DarkRed,
                        EventTemplateKind.Weather => Color.SteelBlue,
                        EventTemplateKind.Morale => Color.DarkOrange,
                        EventTemplateKind.Arrival => Color.DarkGreen,
                        _ => Color.DimGray
                    };
                    listView.Items.Add(active);
                }
                foreach (var entry in GetJournalNewestFirst().Take(20))
                {
                    ListViewItem item = new ListViewItem(entry.Date);
                    item.SubItems.Add(entry.Title);
                    item.Tag = entry.Id;
                    listView.Items.Add(item);
                }
            }
        }

        // Update rationing / payroll button state (beside Stronghold Information)
        if (strongholdInfoPanel != null)
        {
            var rationingButton = FindControl<Button>(_tabControl.TabPages[0], "RationingButton");
            if (rationingButton != null)
                UpdateRationingButtonState(rationingButton);
            var payrollButton = FindControl<Button>(_tabControl.TabPages[0], "PayrollButton");
            if (payrollButton != null)
                UpdatePayrollButtonState(payrollButton);
        }

        RefreshDashboardTradeSummary();
    }

    private void RefreshDashboardTradeSummary()
    {
        var panel = FindControl<GroupBox>(_tabControl.TabPages[0], "TradeSummaryPanel");
        if (panel == null) return;
        var listView = FindControl<ListView>(panel, "TradeSummaryList");
        if (listView == null) return;
        listView.Items.Clear();

        _stronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
        _stronghold.TradeRoutes ??= new List<TradeRoute>();
        foreach (var ev in _stronghold.TradeMarketEvents.Where(e => e.WeeksRemaining > 0))
        {
            var item = new ListViewItem(ev.Summary);
            item.SubItems.Add(ev.DurationText);
            item.ForeColor = Color.DarkGoldenrod;
            item.ToolTipText = string.IsNullOrWhiteSpace(ev.Notes) ? ev.Summary : ev.Notes;
            listView.Items.Add(item);
        }

        foreach (var building in _stronghold.Buildings.Where(b => b.CurrentProject != null && b.CurrentProject.Name == "Trade Mission"))
        {
            var project = building.CurrentProject;
            var route = _stronghold.TradeRoutes.Find(r => r.Id == project.TradeRouteId);
            var item = new ListViewItem($"Caravan to {route?.Name ?? "destination"}");
            item.SubItems.Add($"{project.TimeRemaining}w · sent {ProjectResolutionService.FormatCosts(project.CargoOut)} → {ProjectResolutionService.FormatCosts(project.ExpectedReturn)}");
            item.ToolTipText = $"Sent: {ProjectResolutionService.FormatCosts(project.CargoOut)}\nExpected: {ProjectResolutionService.FormatCosts(project.ExpectedReturn)}";
            listView.Items.Add(item);
        }

        if (listView.Items.Count == 0)
        {
            listView.Items.Add(new ListViewItem("No active caravans or market events"));
        }
    }

    private void DashboardBuildingsListView_ColumnClick(object sender, ColumnClickEventArgs e)
    {
        ListView listView = (ListView)sender;
        
        // Figure out the new sorting order
        SortOrder newSortOrder;
        
        // If we clicked the same column that was clicked last time,
        // reverse the sort order. Otherwise, default to ascending.
        if (_dashboardBuildingsSortedColumn == e.Column)
        {
            newSortOrder = _dashboardBuildingsSortOrder == SortOrder.Ascending ? 
                          SortOrder.Descending : SortOrder.Ascending;
        }
        else
        {
            newSortOrder = SortOrder.Ascending;
        }
        
        // Sort the items
        listView.ListViewItemSorter = new DashboardBuildingsListViewSorter(e.Column, newSortOrder);
        
        // Remember the new sorting column and order
        _dashboardBuildingsSortedColumn = e.Column;
        _dashboardBuildingsSortOrder = newSortOrder;
    }

    private void DashboardNPCsListView_ColumnClick(object sender, ColumnClickEventArgs e)
    {
        ListView listView = (ListView)sender;
        
        // Figure out the new sorting order
        SortOrder newSortOrder;
        
        // If we clicked the same column that was clicked last time,
        // reverse the sort order. Otherwise, default to ascending.
        if (_dashboardNPCsSortedColumn == e.Column)
        {
            newSortOrder = _dashboardNPCsSortOrder == SortOrder.Ascending ? 
                          SortOrder.Descending : SortOrder.Ascending;
        }
        else
        {
            newSortOrder = SortOrder.Ascending;
        }
        
        // Sort the items
        listView.ListViewItemSorter = new DashboardNPCsListViewSorter(e.Column, newSortOrder);
        
        // Remember the new sorting column and order
        _dashboardNPCsSortedColumn = e.Column;
        _dashboardNPCsSortOrder = newSortOrder;
    }

    private class DashboardBuildingsListViewSorter : System.Collections.IComparer
    {
        private int _column;
        private SortOrder _sortOrder;

        public DashboardBuildingsListViewSorter(int column, SortOrder sortOrder)
        {
            _column = column;
            _sortOrder = sortOrder;
        }

        public int Compare(object x, object y)
        {
            ListViewItem itemX = (ListViewItem)x;
            ListViewItem itemY = (ListViewItem)y;
            
            int compareResult;
            
            // Different comparison logic based on column
            // Dashboard buildings columns: Name, Type, Workers, Level, Status
            switch (_column)
            {
                case 0: // Name
                case 1: // Type
                    compareResult = String.Compare(
                        itemX.SubItems[_column].Text,
                        itemY.SubItems[_column].Text
                    );
                    break;
                    
                case 2: // Workers
                    // Extract current worker count
                    int workersX = int.Parse(itemX.SubItems[_column].Text.Split('/')[0]);
                    int workersY = int.Parse(itemY.SubItems[_column].Text.Split('/')[0]);
                    compareResult = workersX.CompareTo(workersY);
                    break;
                    
                case 3: // Level
                    int levelX = int.Parse(itemX.SubItems[_column].Text);
                    int levelY = int.Parse(itemY.SubItems[_column].Text);
                    compareResult = levelX.CompareTo(levelY);
                    break;
                    
                case 4: // Status
                    // Get the status without progress info
                    string statusX = itemX.SubItems[_column].Text.Split(' ')[0];
                    string statusY = itemY.SubItems[_column].Text.Split(' ')[0];
                    
                    // Convert status to priority number
                    int priorityX = GetStatusPriority(statusX);
                    int priorityY = GetStatusPriority(statusY);
                    
                    compareResult = priorityX.CompareTo(priorityY);
                    break;
                    
                default:
                    compareResult = 0;
                    break;
            }
            
            // Return the result based on sort order
            return _sortOrder == SortOrder.Ascending ? compareResult : -compareResult;
        }
        
        private int GetStatusPriority(string status)
        {
            return status switch
            {
                "Complete" => 0,
                "UnderConstruction" => 1,
                "Planning" => 2,
                "Upgrading" => 3,
                "Repairing" => 4,
                "Damaged" => 5,
                _ => 6
            };
        }
    }

    private class DashboardNPCsListViewSorter : System.Collections.IComparer
    {
        private int _column;
        private SortOrder _sortOrder;

        public DashboardNPCsListViewSorter(int column, SortOrder sortOrder)
        {
            _column = column;
            _sortOrder = sortOrder;
        }

        public int Compare(object x, object y)
        {
            ListViewItem itemX = (ListViewItem)x;
            ListViewItem itemY = (ListViewItem)y;
            
            int compareResult;
            
            // Different comparison logic based on column
            // Dashboard NPCs columns: Name, Type, Assignment, Status
            switch (_column)
            {
                case 0: // Name
                case 1: // Type
                case 2: // Assignment
                case 3: // Status
                    compareResult = String.Compare(
                        itemX.SubItems[_column].Text,
                        itemY.SubItems[_column].Text
                    );
                    break;
                    
                default:
                    compareResult = 0;
                    break;
            }
            
            // Return the result based on sort order
            return _sortOrder == SortOrder.Ascending ? compareResult : -compareResult;
        }
    }
}
