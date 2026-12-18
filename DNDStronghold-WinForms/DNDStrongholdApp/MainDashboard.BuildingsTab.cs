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
    private void InitializeBuildingsTab(TabPage tab)
    {
        // Create main layout with fixed 65/35 split
        TableLayoutPanel mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(10),
            BackColor = SystemColors.Control
        };
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58.5F));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 41.5F));

        // Left side panel (contains ListView and Add button)
        TableLayoutPanel leftPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0)
        };
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // ListView takes all available space
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F)); // Fixed height for button

        // Create and configure ListView
        ListView buildingsListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            Tag = "BuildingsListView"
        };
        buildingsListView.SelectedIndexChanged += BuildingsListView_SelectedIndexChanged;
        buildingsListView.ColumnClick += BuildingsListView_ColumnClick;

        // Add columns
        buildingsListView.Columns.Add("Name", 150);
        buildingsListView.Columns.Add("Type", 100);
        buildingsListView.Columns.Add("Workers", 80);
        buildingsListView.Columns.Add("State", 210);
        buildingsListView.Columns.Add("Condition", 80);
        buildingsListView.Columns.Add("Level", 60);

        // Add items for each building
        foreach (var building in _stronghold.Buildings)
        {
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
            
            item.SubItems.Add(FormatBuildingState(building));
            item.SubItems.Add($"{building.Condition}%");
            item.SubItems.Add(building.Level.ToString());
            item.Tag = building.Id;

            // Set color based on building status
            switch (building.ConstructionStatus)
            {
                case BuildingStatus.Damaged:
                    item.ForeColor = Color.Red;
                    break;
                case BuildingStatus.UnderConstruction:
                    item.ForeColor = Color.Blue;
                    break;
                case BuildingStatus.Repairing:
                    item.ForeColor = Color.Orange;
                    break;
            }

            buildingsListView.Items.Add(item);
        }

        // Create Add New Building button
        Button addBuildingButton = new Button
        {
            Text = "Add New Building",
            Height = 30,
            Width = 120,
            Margin = new Padding(0, 8, 0, 0),
            Anchor = AnchorStyles.Left
        };
        addBuildingButton.Click += AddBuildingButton_Click;

        // Add controls to left panel
        leftPanel.Controls.Add(buildingsListView, 0, 0);
        leftPanel.Controls.Add(addBuildingButton, 0, 1);

        // Right side panel (placeholder for now)
        Panel rightPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(10, 0, 0, 0),
            BackColor = SystemColors.Control,
            AutoScroll = true
        };

        // Create a container panel for sections
        TableLayoutPanel sectionsPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 4,
            Margin = new Padding(0)
        };

        // Basic Information GroupBox
        GroupBox basicInfoGroup = new GroupBox
        {
            Text = "Basic Information",
            Dock = DockStyle.Top,
            Height = 265,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 10)
        };

        TableLayoutPanel basicInfoLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 7,
            Padding = new Padding(5)
        };

        // Set column styles
        basicInfoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));  // Labels
        basicInfoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));  // Values
        basicInfoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));  // Buttons

        // Add rows with equal height
        for (int i = 0; i < 7; i++)
        {
            basicInfoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / 7F));
        }

        // Name row
        Label nameLabel = new Label { Text = "Name:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        TextBox nameValue = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Tag = "BuildingNameValue" };
        Button renameButton = new Button { Text = "Rename", Dock = DockStyle.Fill, Tag = "RenameButton" };
        renameButton.Click += RenameBuilding_Click;

        // Type row
        Label typeLabel = new Label { Text = "Type:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        Label typeValue = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "BuildingTypeValue" };

        // Level row
        Label levelLabel = new Label { Text = "Level:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        Label levelValue = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "BuildingLevelValue" };
        Button upgradeButton = new Button { Text = "Upgrade", Dock = DockStyle.Fill, Tag = "UpgradeButton" };
        upgradeButton.Click += UpgradeBuilding_Click;

        // Status row
        Label statusLabel = new Label { Text = "Status:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        Label statusValue = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "BuildingStatusValue" };
        Button cancelButton = new Button { Text = "Cancel", Dock = DockStyle.Fill, Tag = "CancelButton", Visible = false };
        cancelButton.Click += CancelBuilding_Click;

        // Condition row
        Label conditionLabel = new Label { Text = "Condition:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        Label conditionValue = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "BuildingConditionValue" };
        Button repairButton = new Button { Text = "Repair", Dock = DockStyle.Fill, Tag = "RepairButton" };
        repairButton.Click += RepairBuilding_Click;

        // Add controls to layout
        basicInfoLayout.Controls.Add(nameLabel, 0, 0);
        basicInfoLayout.Controls.Add(nameValue, 1, 0);
        basicInfoLayout.Controls.Add(renameButton, 2, 0);

        basicInfoLayout.Controls.Add(typeLabel, 0, 1);
        basicInfoLayout.Controls.Add(typeValue, 1, 1);

        basicInfoLayout.Controls.Add(levelLabel, 0, 2);
        basicInfoLayout.Controls.Add(levelValue, 1, 2);
        basicInfoLayout.Controls.Add(upgradeButton, 2, 2);

        basicInfoLayout.Controls.Add(statusLabel, 0, 3);
        basicInfoLayout.Controls.Add(statusValue, 1, 3);
        basicInfoLayout.Controls.Add(cancelButton, 2, 3);

        basicInfoLayout.Controls.Add(conditionLabel, 0, 4);
        basicInfoLayout.Controls.Add(conditionValue, 1, 4);
        basicInfoLayout.Controls.Add(repairButton, 2, 4);

        Label defenseLabel = new Label { Text = "Defense:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        Label defenseValue = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "BuildingDefenseValue" };
        basicInfoLayout.Controls.Add(defenseLabel, 0, 5);
        basicInfoLayout.Controls.Add(defenseValue, 1, 5);
        basicInfoLayout.SetColumnSpan(defenseValue, 2);

        // Magic Assist row: only shown while an assigned spellcaster can boost the work
        Label magicAssistLabel = new Label { Text = "Magic:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "BuildingMagicAssistLabel", Visible = false };
        Label magicAssistValue = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Tag = "BuildingMagicAssistValue", Visible = false };
        Button magicAssistButton = new Button { Text = "Magic Assist", Dock = DockStyle.Fill, Tag = "MagicAssistButton", Visible = false };
        magicAssistButton.Click += MagicAssistButton_Click;
        basicInfoLayout.Controls.Add(magicAssistLabel, 0, 6);
        basicInfoLayout.Controls.Add(magicAssistValue, 1, 6);
        basicInfoLayout.Controls.Add(magicAssistButton, 2, 6);

        basicInfoGroup.Controls.Add(basicInfoLayout);
        sectionsPanel.Controls.Add(basicInfoGroup, 0, 0);

        // Production Section
        GroupBox productionGroup = new GroupBox
        {
            Text = "Production",
            Dock = DockStyle.Top,
            Height = 250, // Increased from 150 to show more rows
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 10)
        };

        // Create a header panel for the title and collapse button
        Panel headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 35, // Increased from 30 to fully show the button
            Padding = new Padding(0)
        };

        // Add production summary label
        Label productionSummaryLabel = new Label
        {
            AutoSize = false,
            Height = 24,
            Width = headerPanel.Width - 40, // Leave space for the button
            TextAlign = ContentAlignment.MiddleLeft,
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            Tag = "ProductionSummaryLabel"
        };
        headerPanel.Resize += (s, e) => productionSummaryLabel.Width = headerPanel.Width - 40;

        // Add collapse/expand button
        Button collapseButton = new Button
        {
            Text = "▼",
            Font = new Font("Segoe UI", 6),
            Width = 24,
            Height = 24,
            FlatStyle = FlatStyle.Flat,
            Tag = "ProductionCollapseButton",
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };
        collapseButton.Location = new Point(headerPanel.Width - collapseButton.Width - 10, 5); // Added vertical offset
        headerPanel.Resize += (s, e) => collapseButton.Location = new Point(headerPanel.Width - collapseButton.Width - 10, 5);

        // Create collapsible content panel
        Panel contentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 200 // Increased to show more rows
        };

        // Create production list view
        ListView productionListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "ProductionListView"
        };

        // Add columns in new order with new widths
        productionListView.Columns.Add("Resource", 120);
        productionListView.Columns.Add("Workers", 120);
        productionListView.Columns.Add("Total", 70);
        productionListView.Columns.Add("Base", 60);
        productionListView.Columns.Add("Bonus", 250);

        // Dynamic column widths (20%, 20%, 10%, 10%, 40%)
        void ResizeProductionColumns(object s, EventArgs e)
        {
            int totalWidth = productionListView.ClientSize.Width;
            productionListView.Columns[0].Width = (int)(totalWidth * 0.17);
            productionListView.Columns[1].Width = (int)(totalWidth * 0.30);
            productionListView.Columns[2].Width = (int)(totalWidth * 0.11);
            productionListView.Columns[3].Width = (int)(totalWidth * 0.10);
            productionListView.Columns[4].Width = (int)(totalWidth * 0.70);
        }
        productionListView.Resize += ResizeProductionColumns;
        ResizeProductionColumns(null, null);

        // Add double-click handler for resource and worker navigation
        productionListView.DoubleClick += (s, e) =>
        {
            var listView = (ListView)s;
            if (listView.SelectedItems.Count == 0) return;

            var selectedItem = listView.SelectedItems[0];
            
            // Skip empty rows (used for spacing)
            if (selectedItem.SubItems.Cast<ListViewItem.ListViewSubItem>()
                .All(subItem => string.IsNullOrWhiteSpace(subItem.Text)))
            {
                return;
            }

            try
            {
                // If this is a resource header row (has all columns filled and first column is a valid resource type)
                if (!string.IsNullOrWhiteSpace(selectedItem.SubItems[0].Text) && 
                    !string.IsNullOrWhiteSpace(selectedItem.SubItems[1].Text) &&
                    !string.IsNullOrWhiteSpace(selectedItem.SubItems[2].Text) &&
                    Enum.TryParse<ResourceType>(selectedItem.SubItems[0].Text, out var resourceType))
                {
                    ShowResourceInTab(resourceType);
                }
                // If this is a worker row (second column has worker name)
                else if (selectedItem.SubItems.Count > 1 && 
                       !string.IsNullOrWhiteSpace(selectedItem.SubItems[1].Text))
                {
                    var workerName = selectedItem.SubItems[1].Text.Trim();
                    
                    // Get the building and its assigned workers to ensure we get the right NPC
                    var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
                    if (building != null)
                    {
                        // Find all NPCs with this name that are assigned to this building
                        var matchingNPCs = _stronghold.NPCs
                            .Where(n => n.Name == workerName && 
                                   building.AssignedWorkers.Contains(n.Id))
                            .ToList();

                        if (matchingNPCs.Count == 1)
                        {
                            // If exactly one match, show that NPC
                            ShowNPCInTab(matchingNPCs[0].Id);
                        }
                        else if (matchingNPCs.Count > 1)
                        {
                            // If multiple matches, show a selection dialog
                            using (var dialog = new SelectNPCDialog(matchingNPCs))
                            {
                                if (dialog.ShowDialog() == DialogResult.OK && dialog.SelectedNPC != null)
                                {
                                    ShowNPCInTab(dialog.SelectedNPC.Id);
                                }
                            }
                        }
                        else
                        {
                            MessageBox.Show(
                                "Could not find the worker in the stronghold's records.",
                                "Worker Not Found",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Warning);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"An error occurred while trying to show the details: {ex.Message}",
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        };

        // Start collapsed
        contentPanel.Visible = false;
        productionGroup.Height = 70;
        collapseButton.Text = "▶";

        collapseButton.Click += (s, e) =>
        {
            Button btn = (Button)s;
            if (contentPanel.Visible)
            {
                contentPanel.Visible = false;
                productionGroup.Height = 70;
                btn.Text = "▶";
            }
            else
            {
                contentPanel.Visible = true;
                productionGroup.Height = 250;
                btn.Text = "▼";
            }
        };

        // Add controls to panels
        contentPanel.Controls.Add(productionListView);
        headerPanel.Controls.Add(productionSummaryLabel);
        headerPanel.Controls.Add(collapseButton);
        productionGroup.Controls.Add(contentPanel);
        productionGroup.Controls.Add(headerPanel);

        // Add groups to sections panel in order
        sectionsPanel.Controls.Add(basicInfoGroup, 0, 0);
        sectionsPanel.Controls.Add(productionGroup, 0, 1);

        // Add sections panel to right panel
        rightPanel.Controls.Add(sectionsPanel);

        // Add panels to main layout
        mainLayout.Controls.Add(leftPanel, 0, 0);
        mainLayout.Controls.Add(rightPanel, 1, 0);

        // Upkeep Section
        GroupBox upkeepGroup = new GroupBox
        {
            Text = "Upkeep",
            Dock = DockStyle.Top,
            Height = 250,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 10)
        };

        // Create a header panel for the title and collapse button
        Panel upkeepHeaderPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 35,
            Padding = new Padding(0)
        };

        // Add upkeep summary label
        Label upkeepSummaryLabel = new Label
        {
            AutoSize = false,
            Height = 24,
            Width = upkeepHeaderPanel.Width - 40,
            TextAlign = ContentAlignment.MiddleLeft,
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            Tag = "UpkeepSummaryLabel"
        };
        upkeepHeaderPanel.Resize += (s, e) => upkeepSummaryLabel.Width = upkeepHeaderPanel.Width - 40;

        // Add collapse/expand button
        Button upkeepCollapseButton = new Button
        {
            Text = "▶",
            Width = 24,
            Height = 24,
            Font = new Font("Segoe UI", 6),
            FlatStyle = FlatStyle.Flat,
            Tag = "UpkeepCollapseButton",
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };
        upkeepCollapseButton.Location = new Point(upkeepHeaderPanel.Width - upkeepCollapseButton.Width - 10, 5);
        upkeepHeaderPanel.Resize += (s, e) => upkeepCollapseButton.Location = new Point(upkeepHeaderPanel.Width - upkeepCollapseButton.Width - 10, 5);

        // Create collapsible content panel
        Panel upkeepContentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 200
        };

        // Create upkeep list view
        ListView upkeepListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "UpkeepListView"
        };

        // Add columns with correct names and initial widths
        upkeepListView.Columns.Add("Resource", 120);
        upkeepListView.Columns.Add("Source", 120);
        upkeepListView.Columns.Add("Amt", 70);
        upkeepListView.Columns.Add("Info", 250);

        // Dynamic column widths
        void ResizeUpkeepColumns(object s, EventArgs e)
        {
            int totalWidth = upkeepListView.ClientSize.Width;
            upkeepListView.Columns[0].Width = (int)(totalWidth * 0.17);
            upkeepListView.Columns[1].Width = (int)(totalWidth * 0.30);
            upkeepListView.Columns[2].Width = (int)(totalWidth * 0.10);
            upkeepListView.Columns[3].Width = (int)(totalWidth * 0.70);
        }
        upkeepListView.Resize += ResizeUpkeepColumns;
        ResizeUpkeepColumns(null, null);

        // Add double-click handler for resource navigation
        upkeepListView.DoubleClick += (s, e) =>
        {
            var listView = (ListView)s;
            if (listView.SelectedItems.Count == 0) return;

            var selectedItem = listView.SelectedItems[0];
            
            // Skip empty rows (used for spacing)
            if (selectedItem.SubItems.Cast<ListViewItem.ListViewSubItem>()
                .All(subItem => string.IsNullOrWhiteSpace(subItem.Text)))
            {
                return;
            }

            try
            {
                // If this is a resource header row (has all columns filled and first column is a valid resource type)
                if (!string.IsNullOrWhiteSpace(selectedItem.SubItems[0].Text) && 
                    !string.IsNullOrWhiteSpace(selectedItem.SubItems[1].Text) &&
                    !string.IsNullOrWhiteSpace(selectedItem.SubItems[2].Text) &&
                    Enum.TryParse<ResourceType>(selectedItem.SubItems[0].Text, out var resourceType))
                {
                    ShowResourceInTab(resourceType);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"An error occurred while trying to show the resource details: {ex.Message}",
                    "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        };

        // Start collapsed
        upkeepContentPanel.Visible = false;
        upkeepGroup.Height = 70;

        upkeepCollapseButton.Click += (s, e) =>
        {
            Button btn = (Button)s;
            if (upkeepContentPanel.Visible)
            {
                upkeepContentPanel.Visible = false;
                upkeepGroup.Height = 70;
                btn.Text = "▶";
            }
            else
            {
                upkeepContentPanel.Visible = true;
                upkeepGroup.Height = 250;
                btn.Text = "▼";
            }
        };

        // Add controls to panels
        upkeepContentPanel.Controls.Add(upkeepListView);
        upkeepHeaderPanel.Controls.Add(upkeepSummaryLabel);
        upkeepHeaderPanel.Controls.Add(upkeepCollapseButton);
        upkeepGroup.Controls.Add(upkeepContentPanel);
        upkeepGroup.Controls.Add(upkeepHeaderPanel);

        // Add groups to sections panel in order
        sectionsPanel.Controls.Add(basicInfoGroup, 0, 0);
        sectionsPanel.Controls.Add(productionGroup, 0, 1);
        sectionsPanel.Controls.Add(upkeepGroup, 0, 2);

        // Workforce Section
        GroupBox workforceGroup = new GroupBox
        {
            Text = "Workforce",
            Dock = DockStyle.Top,
            Height = 250,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 10)
        };

        // Create a header panel for the title and manage button
        Panel workforceHeaderPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 50,
            Padding = new Padding(0)
        };

        // Add workforce summary label
        Label workforceSummaryLabel = new Label
        {
            AutoSize = false,
            Height = 24,
            Width = workforceHeaderPanel.Width - 200, // Leave space for both buttons
            TextAlign = ContentAlignment.MiddleLeft,
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            Tag = "WorkforceSummaryLabel"
        };
        workforceHeaderPanel.Resize += (s, e) => workforceSummaryLabel.Width = workforceHeaderPanel.Width - 200;

        // Add collapse/expand button
        Button workforceCollapseButton = new Button
        {
            Text = "▼",
            Font = new Font("Segoe UI", 6),
            Width = 24,
            Height = 24,
            FlatStyle = FlatStyle.Flat,
            Tag = "WorkforceCollapseButton",
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };
        workforceCollapseButton.Location = new Point(workforceHeaderPanel.Width - workforceCollapseButton.Width - 10, 5);
        workforceHeaderPanel.Resize += (s, e) => workforceCollapseButton.Location = new Point(workforceHeaderPanel.Width - workforceCollapseButton.Width - 10, 5);


        // Add manage crew button (for construction/repair/upgrade)
        Button manageCrewButton = new Button
        {
            Text = "Crew",
            Width = 70,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            Tag = "ManageCrewButton",
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Visible = false
        };
        manageCrewButton.Click += ManageConstructionCrew_Click;

        // Add manage button
        Button manageButton = new Button
        {
            Text = "Manage",
            Width = 80,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            Tag = "WorkforceManageButton",
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };
        
        // Position buttons: crew button first, then manage button, then collapse button
        manageButton.Location = new Point(workforceHeaderPanel.Width - manageButton.Width - workforceCollapseButton.Width - 15, 5);
        manageCrewButton.Location = new Point(workforceHeaderPanel.Width - manageCrewButton.Width - manageButton.Width - workforceCollapseButton.Width - 20, 5);
        
        workforceHeaderPanel.Resize += (s, e) => 
        {
            manageButton.Location = new Point(workforceHeaderPanel.Width - manageButton.Width - workforceCollapseButton.Width - 15, 5);
            manageCrewButton.Location = new Point(workforceHeaderPanel.Width - manageCrewButton.Width - manageButton.Width - workforceCollapseButton.Width - 20, 5);
        };
        
        manageButton.Click += ManageWorkforce_Click;

        // Create collapsible content panel
        Panel workforceContentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 200
        };

        // Create workers list view
        ListView workersListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "WorkersListView"
        };

        // Add columns with relative sizes
        workersListView.Columns.Add("Name", 120); // 25%
        workersListView.Columns.Add("Type", 100); // 20%
        workersListView.Columns.Add("Lvl", 50);   // 10%
        workersListView.Columns.Add("Skills", 300); // 70%

        // Dynamic column widths
        void ResizeWorkforceColumns(object s, EventArgs e)
        {
            int totalWidth = workersListView.ClientSize.Width;
            workersListView.Columns[0].Width = (int)(totalWidth * 0.25);
            workersListView.Columns[1].Width = (int)(totalWidth * 0.20);
            workersListView.Columns[2].Width = (int)(totalWidth * 0.10);
            workersListView.Columns[3].Width = (int)(totalWidth * 0.70);
        }
        workersListView.Resize += ResizeWorkforceColumns;
        ResizeWorkforceColumns(null, null);

        // Add double-click handler for NPC navigation
        workersListView.DoubleClick += (s, e) =>
        {
            var listView = (ListView)s;
            if (listView.SelectedItems.Count == 0) return;

            var selectedItem = listView.SelectedItems[0];
            string npcId = selectedItem.Tag?.ToString();
            if (!string.IsNullOrEmpty(npcId))
            {
                ShowNPCInTab(npcId);
            }
        };

        // Start collapsed
        workforceContentPanel.Visible = false;
        workforceGroup.Height = 90;
        workforceCollapseButton.Text = "▶";

        workforceCollapseButton.Click += (s, e) =>
        {
            Button btn = (Button)s;
            if (workforceContentPanel.Visible)
            {
                workforceContentPanel.Visible = false;
                workforceGroup.Height = 90;
                btn.Text = "▶";
            }
            else
            {
                workforceContentPanel.Visible = true;
                workforceGroup.Height = 250;
                btn.Text = "▼";
            }
        };

        // Add controls to panels
        workforceContentPanel.Controls.Add(workersListView);
        workforceHeaderPanel.Controls.Add(workforceSummaryLabel);
        workforceHeaderPanel.Controls.Add(manageCrewButton);
        workforceHeaderPanel.Controls.Add(manageButton);
        workforceHeaderPanel.Controls.Add(workforceCollapseButton);
        workforceGroup.Controls.Add(workforceContentPanel);
        workforceGroup.Controls.Add(workforceHeaderPanel);

        // Add workforce group to sections panel
        sectionsPanel.Controls.Add(workforceGroup, 0, 3);

        // Projects Section
        GroupBox projectsGroup = new GroupBox
        {
            Text = "Projects",
            Dock = DockStyle.Top,
            Height = 250,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 10)
        };

        // Create a header panel for the title and projects button
        Panel projectsHeaderPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 50,
            Padding = new Padding(0)
        };

        // Add projects summary label
        Label projectsSummaryLabel = new Label
        {
            AutoSize = false,
            Height = 24,
            Width = projectsHeaderPanel.Width - 140, // Leave space for buttons
            TextAlign = ContentAlignment.MiddleLeft,
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            Tag = "ProjectsSummaryLabel"
        };
        projectsHeaderPanel.Resize += (s, e) => projectsSummaryLabel.Width = projectsHeaderPanel.Width - 140;

        // Add collapse/expand button
        Button projectsCollapseButton = new Button
        {
            Text = "▼",
            Font = new Font("Segoe UI", 6),
            Width = 24,
            Height = 24,
            FlatStyle = FlatStyle.Flat,
            Tag = "ProjectsCollapseButton",
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };
        projectsCollapseButton.Location = new Point(projectsHeaderPanel.Width - projectsCollapseButton.Width - 10, 5);
        projectsHeaderPanel.Resize += (s, e) => projectsCollapseButton.Location = new Point(projectsHeaderPanel.Width - projectsCollapseButton.Width - 10, 5);

        // Add Available Projects button
        Button availableProjectsButton = new Button
        {
            Text = "Available",
            Width = 100,
            Height = 34,
            FlatStyle = FlatStyle.Flat,
            Tag = "AvailableProjectsButton",
            Anchor = AnchorStyles.Right | AnchorStyles.Top
        };
        availableProjectsButton.Location = new Point(projectsHeaderPanel.Width - availableProjectsButton.Width - projectsCollapseButton.Width - 15, 5);
        projectsHeaderPanel.Resize += (s, e) => availableProjectsButton.Location = new Point(projectsHeaderPanel.Width - availableProjectsButton.Width - projectsCollapseButton.Width - 15, 5);
        availableProjectsButton.Click += AvailableProjects_Click;

        // Create collapsible content panel
        Panel projectsContentPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Height = 200
        };

        // Create projects information panel
        TableLayoutPanel projectsInfoPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(5)
        };
        projectsInfoPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 175F)); // Current project info
        projectsInfoPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // Project workers list

        // Current project info panel
        Panel currentProjectPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle
        };

        Label currentProjectLabel = new Label
        {
            Text = "Current Project:",
            Font = new Font(Font, FontStyle.Bold),
            Location = new Point(10, 10),
            AutoSize = true
        };

        Label projectNameLabel = new Label
        {
            Tag = "ProjectNameLabel",
            Location = new Point(10, 35),
            Size = new Size(250, 20),
            Text = "None"
        };

        Label projectTimeLabel = new Label
        {
            Tag = "ProjectTimeLabel",
            Location = new Point(10, 60),
            Size = new Size(250, 20),
            Text = "Time Remaining: N/A"
        };

        Label projectBonusLabel = new Label
        {
            Tag = "ProjectBonusLabel",
            Location = new Point(10, 80),
            Size = new Size(280, 20),
            Text = ""
        };

        Label projectCargoLabel = new Label
        {
            Tag = "ProjectCargoLabel",
            Location = new Point(10, 100),
            Size = new Size(280, 32),
            Text = ""
        };

        Label projectReturnLabel = new Label
        {
            Tag = "ProjectReturnLabel",
            Location = new Point(10, 132),
            Size = new Size(280, 32),
            Text = ""
        };

        Button cancelProjectButton = new Button
        {
            Text = "Cancel",
            Size = new Size(80, 30),
            Location = new Point(currentProjectPanel.Width - 90, 45),
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Tag = "CancelProjectButton",
            Visible = false
        };
        cancelProjectButton.Click += CancelProject_Click;

        currentProjectPanel.Controls.Add(currentProjectLabel);
        currentProjectPanel.Controls.Add(projectNameLabel);
        currentProjectPanel.Controls.Add(projectTimeLabel);
        currentProjectPanel.Controls.Add(projectBonusLabel);
        currentProjectPanel.Controls.Add(projectCargoLabel);
        currentProjectPanel.Controls.Add(projectReturnLabel);
        currentProjectPanel.Controls.Add(cancelProjectButton);
        projectsInfoPanel.Controls.Add(currentProjectPanel, 0, 0);

        // Project workers list view
        ListView projectWorkersListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "ProjectWorkersListView"
        };

        // Add columns for project workers
        projectWorkersListView.Columns.Add("Worker", 120);
        projectWorkersListView.Columns.Add("Type", 100);
        projectWorkersListView.Columns.Add("Lvl", 50);
        projectWorkersListView.Columns.Add("Status", 150);

        // Dynamic column widths for project workers
        void ResizeProjectWorkersColumns(object s, EventArgs e)
        {
            int totalWidth = projectWorkersListView.ClientSize.Width;
            projectWorkersListView.Columns[0].Width = (int)(totalWidth * 0.30);
            projectWorkersListView.Columns[1].Width = (int)(totalWidth * 0.25);
            projectWorkersListView.Columns[2].Width = (int)(totalWidth * 0.15);
            projectWorkersListView.Columns[3].Width = (int)(totalWidth * 0.30);
        }
        projectWorkersListView.Resize += ResizeProjectWorkersColumns;
        ResizeProjectWorkersColumns(null, null);

        // Add double-click handler for NPC navigation
        projectWorkersListView.DoubleClick += (s, e) =>
        {
            var listView = (ListView)s;
            if (listView.SelectedItems.Count == 0) return;

            var selectedItem = listView.SelectedItems[0];
            string npcId = selectedItem.Tag?.ToString();
            if (!string.IsNullOrEmpty(npcId))
            {
                ShowNPCInTab(npcId);
            }
        };

        projectsInfoPanel.Controls.Add(projectWorkersListView, 0, 1);
        projectsContentPanel.Controls.Add(projectsInfoPanel);

        // Start collapsed
        projectsContentPanel.Visible = false;
        projectsGroup.Height = 90;
        projectsCollapseButton.Text = "▶";

        projectsCollapseButton.Click += (s, e) =>
        {
            Button btn = (Button)s;
            if (projectsContentPanel.Visible)
            {
                projectsContentPanel.Visible = false;
                projectsGroup.Height = 90;
                btn.Text = "▶";
            }
            else
            {
                projectsContentPanel.Visible = true;
                projectsGroup.Height = 420;
                btn.Text = "▼";
            }
        };

        // Add controls to panels
        projectsHeaderPanel.Controls.Add(projectsSummaryLabel);
        projectsHeaderPanel.Controls.Add(availableProjectsButton);
        projectsHeaderPanel.Controls.Add(projectsCollapseButton);
        projectsGroup.Controls.Add(projectsContentPanel);
        projectsGroup.Controls.Add(projectsHeaderPanel);

        // Trade Office compact route list
        GroupBox tradeOfficeRoutesGroup = new GroupBox
        {
            Text = "Trade Routes",
            Dock = DockStyle.Top,
            Height = 140,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 10),
            Tag = "TradeOfficeRoutesGroup",
            Visible = false
        };
        ListView tradeOfficeRoutesList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "TradeOfficeRoutesListView"
        };
        tradeOfficeRoutesList.Columns.Add("Route", 120);
        tradeOfficeRoutesList.Columns.Add("Status", 70);
        tradeOfficeRoutesList.Columns.Add("Caravan", 90);
        tradeOfficeRoutesList.DoubleClick += TradeOfficeRoutesList_DoubleClick;
        tradeOfficeRoutesGroup.Controls.Add(tradeOfficeRoutesList);

        // Update sections panel to have 6 rows
        sectionsPanel.RowCount = 6;
        sectionsPanel.Controls.Add(tradeOfficeRoutesGroup, 0, 4);
        sectionsPanel.Controls.Add(projectsGroup, 0, 5);

        tab.Controls.Add(mainLayout);
    }

    private string FormatBuildingState(Building building)
    {
        string stateText = building.ConstructionStatus.ToString();
        bool inProgress = building.ConstructionStatus == BuildingStatus.UnderConstruction
            || building.ConstructionStatus == BuildingStatus.Repairing
            || building.ConstructionStatus == BuildingStatus.Upgrading;
        bool planningWithMagic = building.ConstructionStatus == BuildingStatus.Planning
            && MagicService.PledgedPoints(building) > 0;

        if (!inProgress && !planningWithMagic)
            return stateText;

        if (building.GetTotalAssignedWorkers() == 0)
            return stateText + " (No Workers)";

        int weeks = MagicService.EstimatedWeeksRemaining(building, _stronghold);
        string weeksText = weeks == int.MaxValue ? "stalled" : $"{weeks}w";
        if (planningWithMagic)
            return $"{stateText} (~{weeksText})";

        return $"{stateText} ({building.ConstructionProgress}%, {weeksText})";
    }

    private void RefreshBuildingsTab()
    {
        var buildingsListView = FindControl<ListView>(_tabControl.TabPages[1], "BuildingsListView");
        if (buildingsListView == null) return;

        string keepSelectedId = _selectedBuildingId;
        buildingsListView.Items.Clear();

        foreach (var building in _stronghold.Buildings)
        {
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
            
            item.SubItems.Add(FormatBuildingState(building));
            item.SubItems.Add($"{building.Condition}%");
            item.SubItems.Add(building.Level.ToString());
            item.Tag = building.Id;

            // Set color based on building status
            switch (building.ConstructionStatus)
            {
                case BuildingStatus.Damaged:
                    item.ForeColor = Color.Red;
                    break;
                case BuildingStatus.UnderConstruction:
                    item.ForeColor = Color.Blue;
                    break;
                case BuildingStatus.Repairing:
                    item.ForeColor = Color.Orange;
                    break;
            }

            buildingsListView.Items.Add(item);
        }

        // Maintain sorting if a column was previously sorted
        if (_lastSortedColumn != -1)
        {
            buildingsListView.ListViewItemSorter = new BuildingsListViewSorter(_lastSortedColumn, _lastSortOrder);
        }

        if (!string.IsNullOrEmpty(keepSelectedId))
        {
            foreach (ListViewItem item in buildingsListView.Items)
            {
                if ((string)item.Tag == keepSelectedId)
                {
                    item.Selected = true;
                    item.EnsureVisible();
                    break;
                }
            }
        }
    }

    private void UpdateAllBuildingProductionAndUpkeep()
    {
        foreach (var building in _stronghold.Buildings)
        {
            if (building.IsFunctional())
            {
                // Get assigned NPCs for this building
                var assignedNPCs = building.AssignedWorkers
                    .Select(workerId => _stronghold.NPCs.Find(n => n.Id == workerId))
                    .Where(npc => npc != null)
                    .ToList();

                // Update production based on current workers
                building.UpdateProduction(assignedNPCs);

                // Note: Upkeep is now calculated by GameStateService.UpdateProductionAndConsumptionRates()
                // which includes both regular worker costs and construction crew costs
            }
        }
    }

    private void ShowBuildingInTab(string buildingId)
    {
        // Find the Buildings tab
        for (int i = 0; i < _tabControl.TabPages.Count; i++)
        {
            if (_tabControl.TabPages[i].Text == "Buildings")
            {
                _tabControl.SelectedIndex = i;
                // Find the Buildings list view
                ListView buildingsListView = FindControl<ListView>(_tabControl.TabPages[i], "BuildingsListView");
                if (buildingsListView != null)
                {
                    foreach (ListViewItem item in buildingsListView.Items)
                    {
                        if ((string)item.Tag == buildingId)
                        {
                            item.Selected = true;
                            item.Focused = true;
                            buildingsListView.Select();
                            buildingsListView.EnsureVisible(item.Index);
                            break;
                        }
                    }
                }
                break;
            }
        }
    }

    private void AddBuildingButton_Click(object sender, EventArgs e)
    {
        using (var addBuildingForm = new AddBuildingForm(_stronghold))
        {
            if (addBuildingForm.ShowDialog() == DialogResult.OK
                && !string.IsNullOrEmpty(addBuildingForm.CreatedBuildingId))
            {
                _selectedBuildingId = addBuildingForm.CreatedBuildingId;
                ShowBuildingInTab(_selectedBuildingId);
            }
        }
    }

    private void BuildingsListView_SelectedIndexChanged(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count > 0)
        {
            string buildingId = (string)listView.SelectedItems[0].Tag;
            _selectedBuildingId = buildingId;
            
            try
            {
                // Find the selected building
                var building = _stronghold.Buildings.Find(b => b.Id == buildingId);
                if (building == null) return;

                // Get assigned NPCs for production calculation
                building.AssignedWorkers ??= new List<string>();
                var assignedNPCs = building.AssignedWorkers
                    .Select(workerId => _stronghold.NPCs.Find(n => n.Id == workerId))
                    .OfType<NPC>()
                    .ToList();

                // Update building's production based on current workers
                building.UpdateProduction(assignedNPCs);

                // Update production list view with detailed breakdown
                var productionListView = FindControl<ListView>(_tabControl.TabPages[1], "ProductionListView");
                if (productionListView != null)
                {
                    productionListView.Items.Clear();
                    if (building.IsFunctional())
                    {
                        // Get building info for bonus calculations
                        string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "BuildingData.json");
                        if (File.Exists(jsonPath))
                        {
                            string json = File.ReadAllText(jsonPath);
                            var buildingData = System.Text.Json.JsonSerializer.Deserialize<BuildingData>(json);
                            var buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);
                        
                        if (buildingInfo != null)
                        {
                            var prodAtLevel = buildingInfo.productionScaling.FirstOrDefault(p => p.level == building.Level);
                            if (prodAtLevel != null)
                            {
                                // For each resource type produced
                                foreach (var resource in prodAtLevel.resources)
                                {
                                        var resourceType = (ResourceType)Enum.Parse(typeof(ResourceType), resource.resourceType);
                                        var applicableBonuses = buildingInfo.workerProductionBonus
                                            .Where(b => b.resourceType == resource.resourceType);

                                        // Add a header row for this resource
                                        var headerItem = new ListViewItem(resourceType.ToString());
                                        var availableWorkers = assignedNPCs.Where(w =>
                                            building.CurrentProject == null
                                            || building.CurrentProject.AssignedWorkers == null
                                            || !building.CurrentProject.AssignedWorkers.Contains(w.Id)).ToList();
                                        headerItem.SubItems.Add(availableWorkers.Count.ToString());
                                        
                                        // Calculate totals
                                        decimal totalBase = resource.perWorkerValue * availableWorkers.Count;
                                        decimal totalBonus = 0m;
                                        foreach (var worker in availableWorkers)
                                        {
                                            foreach (var bonus in applicableBonuses)
                                            {
                                                var skill = worker.Skills?.Find(s => s.Name == bonus.skill);
                                                if (skill != null)
                                                {
                                                    totalBonus += skill.Level * bonus.bonusValue;
                                                }
                                            }
                                        }
                                        decimal total = totalBase + totalBonus;
                                        
                                        headerItem.SubItems.Add(((int)total).ToString());
                                        headerItem.SubItems.Add(totalBase.ToString("0.#"));
                                        headerItem.SubItems.Add(totalBonus.ToString("0.#"));
                                        
                                        headerItem.BackColor = Color.LightGray;
                                        try
                                        {
                                            headerItem.Font = new Font(productionListView.Font, FontStyle.Bold);
                                        }
                                        catch (ArgumentException)
                                        {
                                            // Some fonts cannot be bolded.
                                        }
                                        productionListView.Items.Add(headerItem);

                                        // For each worker
                                        foreach (var worker in assignedNPCs)
                                        {
                                            // Skip workers assigned to projects
                                            if (building.CurrentProject?.AssignedWorkers?.Contains(worker.Id) ?? false)
                                                continue;

                                            decimal baseProduction = resource.perWorkerValue;
                                            decimal bonusProduction = 0m;
                                            string bonusBreakdown = "";

                                            // Calculate bonuses from skills
                                            foreach (var bonus in applicableBonuses)
                                            {
                                                var skill = worker.Skills.Find(s => s.Name == bonus.skill);
                                                if (skill != null)
                                                {
                                                    decimal skillBonus = skill.Level * bonus.bonusValue;
                                                    bonusProduction += skillBonus;
                                                    bonusBreakdown += $"{bonus.skill}({skill.Level}): +{skillBonus:0.#}, ";
                                                }
                                            }

                                            decimal totalWorkerProduction = baseProduction + bonusProduction;

                                            // Add worker row
                                            var workerItem = new ListViewItem("");
                                            workerItem.SubItems.Add(worker.Name);
                                            workerItem.SubItems.Add(totalWorkerProduction % 1 == 0 ? 
                                                ((int)totalWorkerProduction).ToString() : 
                                                totalWorkerProduction.ToString("0.#"));
                                            workerItem.SubItems.Add(baseProduction.ToString("0.#"));
                                            workerItem.SubItems.Add(bonusBreakdown.TrimEnd(',', ' '));
                                            productionListView.Items.Add(workerItem);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        ListViewItem item = new ListViewItem("Not Producing");
                        item.SubItems.Add("-");
                        item.SubItems.Add("-");
                        item.SubItems.Add("-");
                        item.SubItems.Add("-");
                        item.ForeColor = Color.Gray;
                        productionListView.Items.Add(item);
                    }
                }

                // Update production summary label
                var productionSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "ProductionSummaryLabel");
                if (productionSummaryLabel != null)
                {
                    if (building.IsFunctional() && building.ActualProduction.Any())
                    {
                        var summaryText = string.Join("; ", building.ActualProduction
                            .Select(p => $"{p.ResourceType}: +{p.Amount}/week"));
                        productionSummaryLabel.Text = summaryText;
                    }
                    else
                    {
                        productionSummaryLabel.Text = "Not Producing";
                    }
                }

                // Update upkeep list view with detailed breakdown
                var upkeepListView = FindControl<ListView>(_tabControl.TabPages[1], "UpkeepListView");
                if (upkeepListView != null)
                {
                    upkeepListView.Items.Clear();
                    
                    if (building.IsFunctional() && assignedNPCs.Count > 0)
                    {
                        // For functional buildings with workers, show base upkeep + salaries
                        string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "BuildingData.json");
                        if (File.Exists(jsonPath))
                        {
                            string json = File.ReadAllText(jsonPath);
                            var buildingData = System.Text.Json.JsonSerializer.Deserialize<BuildingData>(json);
                            var buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);
                            
                            if (buildingInfo != null)
                            {
                                foreach (var component in building.GetFunctionalUpkeep(buildingInfo, assignedNPCs))
                                {
                                    if (component.Total <= 0) continue;

                                    var headerItem = new ListViewItem(component.ResourceType);
                                    headerItem.SubItems.Add("Total");
                                    headerItem.SubItems.Add(component.Total.ToString());
                                    headerItem.SubItems.Add(component.Describe());
                                    headerItem.BackColor = Color.LightGray;
                                    headerItem.Font = new Font(upkeepListView.Font, FontStyle.Bold);
                                    upkeepListView.Items.Add(headerItem);

                                    if (component.Salaries <= 0) continue;

                                    foreach (var worker in assignedNPCs)
                                    {
                                        int salary = UpkeepService.WorkerSalary(worker);
                                        var highestSkill = worker.Skills.Any()
                                            ? worker.Skills.OrderByDescending(s => s.Level).First()
                                            : null;

                                        var salaryItem = new ListViewItem("");
                                        salaryItem.SubItems.Add(worker.Name);
                                        salaryItem.SubItems.Add(salary.ToString());
                                        salaryItem.SubItems.Add(highestSkill != null
                                            ? $"{highestSkill.Name} ({highestSkill.Level})"
                                            : "No Skills (1)");
                                        upkeepListView.Items.Add(salaryItem);
                                    }
                                }
                            }
                        }
                    }
                    else if (building.ConstructionStatus == BuildingStatus.Planning ||
                             building.ConstructionStatus == BuildingStatus.UnderConstruction ||
                             building.ConstructionStatus == BuildingStatus.Repairing ||
                             building.ConstructionStatus == BuildingStatus.Upgrading)
                    {
                        // For non-functional buildings in construction states, show all workers contributing to construction
                        int totalConstructionSalaries = 0;
                        var allConstructionWorkers = new List<(NPC worker, string role)>();
                        
                        // Get regular workers contributing to construction
                        var regularWorkerNPCs = assignedNPCs;
                        foreach (var worker in regularWorkerNPCs)
                        {
                            int salary = Math.Max(1, (int)Math.Ceiling((worker.Skills.Any() ? worker.Skills.Max(s => s.Level) : 1) / 2.0));
                            totalConstructionSalaries += salary;
                            allConstructionWorkers.Add((worker, "Worker"));
                        }
                        
                        // Get construction crew members
                        var constructionCrewNPCs = building.DedicatedConstructionCrew
                            .Select(crewId => _stronghold.NPCs.Find(n => n.Id == crewId))
                            .Where(npc => npc != null)
                            .ToList();
                        
                        foreach (var worker in constructionCrewNPCs)
                        {
                            int salary = Math.Max(1, (int)Math.Ceiling((worker.Skills.Any() ? worker.Skills.Max(s => s.Level) : 1) / 2.0));
                            totalConstructionSalaries += salary;
                            allConstructionWorkers.Add((worker, "Crew"));
                        }

                        if (totalConstructionSalaries > 0)
                        {
                            var headerItem = new ListViewItem("Gold");
                            headerItem.SubItems.Add("Total");
                            headerItem.SubItems.Add(totalConstructionSalaries.ToString());
                            
                            // Build breakdown string
                            var breakdownParts = new List<string>();
                            if (regularWorkerNPCs.Count > 0)
                                breakdownParts.Add($"Workers[{regularWorkerNPCs.Sum(w => Math.Max(1, w.Skills.Any() ? w.Skills.Max(s => s.Level) : 1))}]");
                            if (constructionCrewNPCs.Count > 0)
                                breakdownParts.Add($"Crew[{constructionCrewNPCs.Sum(w => Math.Max(1, w.Skills.Any() ? w.Skills.Max(s => s.Level) : 1))}]");
                            
                            headerItem.SubItems.Add(string.Join(" + ", breakdownParts));
                            headerItem.BackColor = Color.LightGray;
                            headerItem.Font = new Font(upkeepListView.Font, FontStyle.Bold);
                            upkeepListView.Items.Add(headerItem);

                            // Add individual worker rows
                            foreach (var (worker, role) in allConstructionWorkers)
                            {
                                int salary = Math.Max(1, (int)Math.Ceiling((worker.Skills.Any() ? worker.Skills.Max(s => s.Level) : 1) / 2.0));
                                var highestSkill = worker.Skills.Any() ? 
                                    worker.Skills.OrderByDescending(s => s.Level).First() : null;

                                var salaryItem = new ListViewItem("");  // Empty resource column
                                salaryItem.SubItems.Add(worker.Name);
                                salaryItem.SubItems.Add(salary.ToString());
                                salaryItem.SubItems.Add(highestSkill != null ? 
                                    $"{role} - {highestSkill.Name} ({highestSkill.Level})" : 
                                    $"{role} - No Skills (1)");
                                upkeepListView.Items.Add(salaryItem);
                            }
                        }
                    }
                }

                // Update upkeep summary label
                var upkeepSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "UpkeepSummaryLabel");
                if (upkeepSummaryLabel != null)
                {
                    var summaryParts = new List<string>();

                    if (building.IsFunctional() && assignedNPCs.Count > 0)
                    {
                        // For functional buildings with workers, show base upkeep + salaries
                        string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "BuildingData.json");
                        if (File.Exists(jsonPath))
                        {
                            string json = File.ReadAllText(jsonPath);
                            var buildingData = System.Text.Json.JsonSerializer.Deserialize<BuildingData>(json);
                            var buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);
                            
                            if (buildingInfo != null)
                            {
                                foreach (var component in building.GetFunctionalUpkeep(buildingInfo, assignedNPCs))
                                {
                                    if (component.Total <= 0) continue;
                                    summaryParts.Add($"{component.ResourceType}: -{component.Total}/week");
                                }
                            }
                        }
                    }
                    else if (building.ConstructionStatus == BuildingStatus.Planning ||
                             building.ConstructionStatus == BuildingStatus.UnderConstruction ||
                             building.ConstructionStatus == BuildingStatus.Repairing ||
                             building.ConstructionStatus == BuildingStatus.Upgrading)
                    {
                        // For non-functional buildings in construction states, show all workers contributing to construction
                        int totalConstructionSalaries = 0;
                        
                        // Add regular worker salaries
                        totalConstructionSalaries += assignedNPCs.Sum(worker => 
                            Math.Max(1, worker.Skills.Any() ? worker.Skills.Max(s => s.Level) : 1));
                        
                        // Add construction crew salaries
                        var constructionCrewNPCs = building.DedicatedConstructionCrew
                            .Select(crewId => _stronghold.NPCs.Find(n => n.Id == crewId))
                            .Where(npc => npc != null)
                            .ToList();

                        totalConstructionSalaries += constructionCrewNPCs.Sum(worker => 
                            Math.Max(1, worker.Skills.Any() ? worker.Skills.Max(s => s.Level) : 1));

                        if (totalConstructionSalaries > 0)
                        {
                            summaryParts.Add($"Gold: -{totalConstructionSalaries}/week");
                        }
                    }

                    upkeepSummaryLabel.Text = summaryParts.Any() ? string.Join("; ", summaryParts) : "No Upkeep";
                }

                // Update building details in the right panel
                var buildingNameValue = FindControl<TextBox>(_tabControl.TabPages[1], "BuildingNameValue");
                var buildingTypeValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingTypeValue");
                var buildingLevelValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingLevelValue");
                var buildingStatusValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingStatusValue");
                var buildingConditionValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingConditionValue");

                var upgradeButton = FindControl<Button>(_tabControl.TabPages[1], "UpgradeButton");
                var repairButton = FindControl<Button>(_tabControl.TabPages[1], "RepairButton");
                var cancelButton = FindControl<Button>(_tabControl.TabPages[1], "CancelButton");
                var manageCrewButton = FindControl<Button>(_tabControl.TabPages[1], "ManageCrewButton");

                if (buildingNameValue != null) buildingNameValue.Text = building.Name;
                if (buildingTypeValue != null) buildingTypeValue.Text = building.TypeName;
                if (buildingLevelValue != null) buildingLevelValue.Text = building.Level.ToString();
                
                // Update status with progress and time if applicable
                if (buildingStatusValue != null)
                    buildingStatusValue.Text = FormatBuildingState(building);

                UpdateMagicAssistRow(building);

                if (buildingConditionValue != null)
                    buildingConditionValue.Text = $"{building.Condition}%";

                var buildingDefenseValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingDefenseValue");
                if (buildingDefenseValue != null)
                    buildingDefenseValue.Text = CombatService.DescribeBuildingDefense(building);

                // Update workforce section
                var workforceSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "WorkforceSummaryLabel");
                var workersListView = FindControl<ListView>(_tabControl.TabPages[1], "WorkersListView");
                
                if (workforceSummaryLabel != null)
                {
                    int regularWorkers = building.AssignedWorkers.Count;
                    string summaryText = $"{regularWorkers}/{building.GetWorkerSlots()} Workers";
                    if (building.DedicatedConstructionCrew.Count > 0)
                    {
                        summaryText += $" (+{building.DedicatedConstructionCrew.Count} construction crew)";
                    }
                    workforceSummaryLabel.Text = summaryText;
                }

                // Update construction crew button visibility
                bool showConstructionCrew = building.ConstructionStatus == BuildingStatus.Planning ||
                                          building.ConstructionStatus == BuildingStatus.UnderConstruction ||
                                          building.ConstructionStatus == BuildingStatus.Repairing ||
                                          building.ConstructionStatus == BuildingStatus.Upgrading;

                if (manageCrewButton != null)
                {
                    manageCrewButton.Visible = showConstructionCrew;
                    manageCrewButton.Enabled = showConstructionCrew;
                }

                if (workersListView != null)
                {
                    workersListView.Items.Clear();

                    // Get building info for skill relevance
                    string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "BuildingData.json");
                    if (File.Exists(jsonPath))
                    {
                        string json = File.ReadAllText(jsonPath);
                        var buildingData = System.Text.Json.JsonSerializer.Deserialize<BuildingData>(json);
                        var buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);

                        // Add regular workers first (workers not assigned to current project)
                        foreach (var workerId in building.AssignedWorkers)
                        {
                            // Skip workers assigned to the current project - we'll add them below
                            if (building.CurrentProject?.AssignedWorkers.Contains(workerId) ?? false)
                                continue;

                            var worker = _stronghold.NPCs.Find(n => n.Id == workerId);
                            if (worker == null) continue;

                            var item = new ListViewItem(worker.Name);
                            item.SubItems.Add(worker.Type.ToString());
                            item.SubItems.Add(worker.Level.ToString());
                            
                            // Get relevant skills
                            var relevantSkills = new List<string>();
                            if (buildingInfo != null)
                            {
                                // Check primary skill first
                                var primarySkill = worker.Skills.FirstOrDefault(s => s.Name == buildingInfo.primarySkill);
                                if (primarySkill != null)
                                    relevantSkills.Add($"{primarySkill.Name} ({primarySkill.Level})");
                                
                                // Then secondary skill
                                var secondarySkill = worker.Skills.FirstOrDefault(s => s.Name == buildingInfo.secondarySkill);
                                if (secondarySkill != null)
                                    relevantSkills.Add($"{secondarySkill.Name} ({secondarySkill.Level})");
                                
                                // Finally tertiary skill
                                var tertiarySkill = worker.Skills.FirstOrDefault(s => s.Name == buildingInfo.tertiarySkill);
                                if (tertiarySkill != null)
                                    relevantSkills.Add($"{tertiarySkill.Name} ({tertiarySkill.Level})");
                            }
                            item.SubItems.Add(string.Join(", ", relevantSkills));
                            item.Tag = worker.Id;
                            workersListView.Items.Add(item);
                        }

                        // If there's an active project, add project section below regular workers
                        if (building.CurrentProject != null)
                        {
                            // Add a blank row for separation
                            var separator = new ListViewItem("");
                            separator.SubItems.Add("");
                            separator.SubItems.Add("");
                            separator.SubItems.Add("");
                            workersListView.Items.Add(separator);

                            // Add project header row
                            var projectHeader = new ListViewItem(building.CurrentProject.Name);
                            projectHeader.SubItems.Add("Project");
                            projectHeader.SubItems.Add(""); // Empty level column
                            projectHeader.SubItems.Add(building.CurrentProject.Repeat
                                ? $"{building.CurrentProject.TimeRemaining} weeks left · repeating"
                                : $"{building.CurrentProject.TimeRemaining} weeks left");
                            projectHeader.BackColor = Color.LightGray;
                            projectHeader.Font = new Font(workersListView.Font, FontStyle.Bold);
                            workersListView.Items.Add(projectHeader);

                            // Add project workers
                            foreach (var workerId in building.CurrentProject.AssignedWorkers)
                            {
                                var worker = _stronghold.NPCs.Find(n => n.Id == workerId);
                                if (worker == null) continue;

                                var item = new ListViewItem(worker.Name);
                                item.SubItems.Add(worker.Type.ToString());
                                item.SubItems.Add(worker.Level.ToString());
                                
                                // Get relevant skills
                                var relevantSkills = new List<string>();
                                if (buildingInfo != null)
                                {
                                    // Check primary skill first
                                    var primarySkill = worker.Skills.FirstOrDefault(s => s.Name == buildingInfo.primarySkill);
                                    if (primarySkill != null)
                                        relevantSkills.Add($"{primarySkill.Name} ({primarySkill.Level})");
                                    
                                    // Then secondary skill
                                    var secondarySkill = worker.Skills.FirstOrDefault(s => s.Name == buildingInfo.secondarySkill);
                                    if (secondarySkill != null)
                                        relevantSkills.Add($"{secondarySkill.Name} ({secondarySkill.Level})");
                                    
                                    // Finally tertiary skill
                                    var tertiarySkill = worker.Skills.FirstOrDefault(s => s.Name == buildingInfo.tertiarySkill);
                                    if (tertiarySkill != null)
                                        relevantSkills.Add($"{tertiarySkill.Name} ({tertiarySkill.Level})");
                                }
                                item.SubItems.Add(string.Join(", ", relevantSkills));
                                item.Tag = worker.Id;
                                item.ForeColor = Color.Gray; // Indicate they're assigned to project
                                workersListView.Items.Add(item);
                            }
                        }
                        
                        // Add construction crew section if there are construction crew workers
                        if (building.DedicatedConstructionCrew.Count > 0)
                        {
                            // Add a blank row for separation
                            var separator = new ListViewItem("");
                            separator.SubItems.Add("");
                            separator.SubItems.Add("");
                            separator.SubItems.Add("");
                            workersListView.Items.Add(separator);

                            // Add construction crew header row
                            var crewHeader = new ListViewItem("Construction Crew");
                            crewHeader.SubItems.Add("Dedicated");
                            crewHeader.SubItems.Add(""); // Empty level column
                            crewHeader.SubItems.Add($"{building.DedicatedConstructionCrew.Count} workers");
                            crewHeader.BackColor = Color.LightBlue;
                            crewHeader.Font = new Font(workersListView.Font, FontStyle.Bold);
                            workersListView.Items.Add(crewHeader);

                            // Add construction crew workers
                            foreach (var workerId in building.DedicatedConstructionCrew)
                            {
                                var worker = _stronghold.NPCs.Find(n => n.Id == workerId);
                                if (worker == null) continue;

                                var item = new ListViewItem(worker.Name);
                                item.SubItems.Add(worker.Type.ToString());
                                item.SubItems.Add(worker.Level.ToString());
                                
                                // Show construction-related skills for crew members
                                var relevantSkills = new List<string>();
                                var constructionSkill = worker.Skills.FirstOrDefault(s => s.Name == "Construction");
                                if (constructionSkill != null)
                                    relevantSkills.Add($"Construction ({constructionSkill.Level})");
                                
                                var laborSkill = worker.Skills.FirstOrDefault(s => s.Name == "Labor");
                                if (laborSkill != null)
                                    relevantSkills.Add($"Labor ({laborSkill.Level})");
                                
                                item.SubItems.Add(string.Join(", ", relevantSkills));
                                item.Tag = worker.Id;
                                item.BackColor = Color.LightBlue; // Distinguish construction crew
                                workersListView.Items.Add(item);
                            }
                        }
                    }
                }

                // Update button states
                if (upgradeButton != null)
                {
                    string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "BuildingData.json");
                    if (File.Exists(jsonPath))
                    {
                        string json = File.ReadAllText(jsonPath);
                        var buildingData = System.Text.Json.JsonSerializer.Deserialize<BuildingData>(json);
                        var buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);
                        bool isMaxLevel = buildingInfo != null && building.Level >= buildingInfo.maxLevel;
                        bool canUpgrade = building.ConstructionStatus == BuildingStatus.Complete && 
                                        buildingInfo != null && 
                                        !isMaxLevel &&
                                        building.GetTotalAssignedWorkers() > 0;
                        upgradeButton.Enabled = canUpgrade;
                        upgradeButton.Text = isMaxLevel ? "Max Lvl" : "Upgrade";
                    }
                }

                if (repairButton != null)
                    repairButton.Enabled = building.Condition < 100 && building.ConstructionStatus != BuildingStatus.Repairing;

                if (cancelButton != null)
                    cancelButton.Visible = building.ConstructionStatus == BuildingStatus.Planning;

                // Update Projects section
                var projectsSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectsSummaryLabel");
                var projectNameLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectNameLabel");
                var projectTimeLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectTimeLabel");
                var projectBonusLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectBonusLabel");
                var projectCargoLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectCargoLabel");
                var projectReturnLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectReturnLabel");
                var cancelProjectButton = FindControl<Button>(_tabControl.TabPages[1], "CancelProjectButton");
                var availableProjectsButton = FindControl<Button>(_tabControl.TabPages[1], "AvailableProjectsButton");
                var projectWorkersListView = FindControl<ListView>(_tabControl.TabPages[1], "ProjectWorkersListView");
                var tradeOfficeGroup = FindControl<GroupBox>(_tabControl.TabPages[1], "TradeOfficeRoutesGroup");
                var tradeOfficeList = FindControl<ListView>(_tabControl.TabPages[1], "TradeOfficeRoutesListView");

                if (tradeOfficeGroup != null)
                {
                    bool isTradeOffice = building?.TypeName == "TradeOffice";
                    tradeOfficeGroup.Visible = isTradeOffice;
                    if (isTradeOffice && tradeOfficeList != null)
                    {
                        tradeOfficeList.Items.Clear();
                        foreach (var route in _stronghold.TradeRoutes)
                        {
                            string caravan = "—";
                            if (route.IsOccupied)
                            {
                                var host = _stronghold.Buildings.Find(b => b.CurrentProject?.Id == route.ActiveMissionProjectId);
                                caravan = host?.CurrentProject != null
                                    ? $"{host.CurrentProject.TimeRemaining}w · {ProjectResolutionService.FormatCosts(host.CurrentProject.CargoOut)}"
                                    : "in transit";
                            }
                            var item = new ListViewItem(route.Name);
                            item.SubItems.Add(
                                TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine)
                                    ? "Quarantine"
                                    : route.Status.ToString());
                            item.SubItems.Add(caravan);
                            item.Tag = route.Id;
                            tradeOfficeList.Items.Add(item);
                        }
                        if (tradeOfficeList.Items.Count == 0)
                            tradeOfficeList.Items.Add(new ListViewItem("No established routes"));
                    }
                }

                // Add null check for building to prevent crashes when expanding sections without a building selected
                if (building == null)
                {
                    if (projectsSummaryLabel != null) projectsSummaryLabel.Text = "No building selected";
                    if (projectNameLabel != null) projectNameLabel.Text = "None";
                    if (projectTimeLabel != null) projectTimeLabel.Text = "Time Remaining: N/A";
                    if (projectCargoLabel != null) projectCargoLabel.Text = "";
                    if (projectReturnLabel != null) projectReturnLabel.Text = "";
                    if (cancelProjectButton != null) cancelProjectButton.Visible = false;
                    if (availableProjectsButton != null) availableProjectsButton.Enabled = false;
                    if (projectWorkersListView != null) projectWorkersListView.Items.Clear();
                    return;
                }

                if (building.CurrentProject != null)
                {
                    // Building has an active project
                    if (projectsSummaryLabel != null)
                        projectsSummaryLabel.Text = building.CurrentProject.Repeat
                            ? $"Active Project: {building.CurrentProject.Name} · repeating"
                            : $"Active Project: {building.CurrentProject.Name}";
                    
                    if (projectNameLabel != null)
                        projectNameLabel.Text = building.CurrentProject.Name;
                    
                    if (projectTimeLabel != null)
                        projectTimeLabel.Text = building.CurrentProject.Repeat
                            ? $"Time Remaining: {building.CurrentProject.TimeRemaining} weeks · repeats until stopped"
                            : $"Time Remaining: {building.CurrentProject.TimeRemaining} weeks";

                    if (projectBonusLabel != null)
                    {
                        var data = new LoadBuildingDataCommand().Execute();
                        var info = data.buildings.Find(b => b.type == building.TypeName);
                        int bonus = ProjectResolutionService.ComputeBonus(building, info, building.CurrentProject, _stronghold.NPCs);
                        projectBonusLabel.Text = building.CurrentProject.RollMode == ProjectRollMode.None
                            ? "No table roll"
                            : $"DC {building.CurrentProject.DC}, bonus +{bonus}";
                    }

                    if (string.Equals(building.CurrentProject.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase))
                    {
                        if (projectCargoLabel != null)
                            projectCargoLabel.Text = $"Sent: {ProjectResolutionService.FormatCosts(building.CurrentProject.CargoOut)}";
                        if (projectReturnLabel != null)
                            projectReturnLabel.Text = $"Expected: {ProjectResolutionService.FormatCosts(building.CurrentProject.ExpectedReturn)}";
                    }
                    else if (string.Equals(building.CurrentProject.Name, "Trade Fair", StringComparison.OrdinalIgnoreCase)
                        && building.CurrentProject.FairFocusResource is ResourceType fairFocus)
                    {
                        if (projectCargoLabel != null)
                            projectCargoLabel.Text = $"Focus: {fairFocus}";
                        if (projectReturnLabel != null)
                        {
                            string take = ProjectResolutionService.FormatCosts(building.CurrentProject.ExpectedReturn);
                            projectReturnLabel.Text = take == "None"
                                ? "From stalls: none this week"
                                : $"From stalls: {take}";
                        }
                    }
                    else
                    {
                        if (projectCargoLabel != null) projectCargoLabel.Text = "";
                        if (projectReturnLabel != null) projectReturnLabel.Text = "";
                    }
                    
                    if (cancelProjectButton != null)
                    {
                        if (building.CurrentProject.TimeRemaining <= 0)
                        {
                            cancelProjectButton.Visible = true;
                            cancelProjectButton.Text = "Complete";
                        }
                        else if (building.CurrentProject.CanCancelSameTurn)
                        {
                            cancelProjectButton.Visible = true;
                            cancelProjectButton.Text = "Cancel";
                        }
                        else if (building.CurrentProject.CanStopRepeat)
                        {
                            cancelProjectButton.Visible = true;
                            cancelProjectButton.Text = "Stop";
                        }
                        else
                        {
                            cancelProjectButton.Visible = false;
                        }
                    }

                    if (availableProjectsButton != null)
                        availableProjectsButton.Enabled = false;

                    // Update project workers list
                    if (projectWorkersListView != null)
                    {
                        projectWorkersListView.Items.Clear();
                        
                        foreach (var workerId in building.CurrentProject.AssignedWorkers)
                        {
                            var worker = _stronghold.NPCs.Find(n => n.Id == workerId);
                            if (worker == null) continue;

                            var item = new ListViewItem(worker.Name);
                            item.SubItems.Add(worker.Type.ToString());
                            item.SubItems.Add(worker.Level.ToString());
                            item.SubItems.Add("Working on Project");
                            item.Tag = worker.Id;
                            projectWorkersListView.Items.Add(item);
                        }
                    }
                }
                else
                {
                    // No active project
                    if (projectsSummaryLabel != null)
                        projectsSummaryLabel.Text = "No active project";
                    
                    if (projectNameLabel != null)
                        projectNameLabel.Text = "None";
                    
                    if (projectTimeLabel != null)
                        projectTimeLabel.Text = "Time Remaining: N/A";
                    if (projectBonusLabel != null)
                        projectBonusLabel.Text = "";
                    if (projectCargoLabel != null) projectCargoLabel.Text = "";
                    if (projectReturnLabel != null) projectReturnLabel.Text = "";
                    
                    if (cancelProjectButton != null)
                    {
                        cancelProjectButton.Visible = false;
                        cancelProjectButton.Text = "Cancel";
                    }

                    // Check if projects are available - add null check for building
                    bool hasAvailableProjects = false;
                    if (building != null)
                    {
                        var getProjectsCommand = new GetAvailableProjectsCommand(building);
                        var availableProjects = getProjectsCommand.Execute();
                        hasAvailableProjects = availableProjects.Any() && building.ConstructionStatus == BuildingStatus.Complete;
                    }
                    
                    if (availableProjectsButton != null)
                        availableProjectsButton.Enabled = hasAvailableProjects;

                    // Clear project workers list
                    if (projectWorkersListView != null)
                    {
                        projectWorkersListView.Items.Clear();
                        
                        if (!hasAvailableProjects)
                        {
                            var noProjectsItem = new ListViewItem("No projects available");
                            noProjectsItem.SubItems.Add("at current level");
                            noProjectsItem.SubItems.Add("");
                            noProjectsItem.SubItems.Add("");
                            noProjectsItem.ForeColor = Color.Gray;
                            projectWorkersListView.Items.Add(noProjectsItem);
                        }
                    }
                }

                // Update button states
            }
            catch (Exception ex)
            {
                MessageBox.Show($"An error occurred while updating building details: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        else
        {
            _selectedBuildingId = null;
            ClearBuildingDetails();
        }
    }

    private void ClearBuildingDetails()
    {
        var buildingNameValue = FindControl<TextBox>(_tabControl.TabPages[1], "BuildingNameValue");
        var buildingTypeValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingTypeValue");
        var buildingLevelValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingLevelValue");
        var buildingStatusValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingStatusValue");
        var buildingConditionValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingConditionValue");
        var buildingDefenseValue = FindControl<Label>(_tabControl.TabPages[1], "BuildingDefenseValue");
        var productionListView = FindControl<ListView>(_tabControl.TabPages[1], "ProductionListView");
        var upkeepListView = FindControl<ListView>(_tabControl.TabPages[1], "UpkeepListView");
        var productionSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "ProductionSummaryLabel");
        var upkeepSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "UpkeepSummaryLabel");
        var workforceSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "WorkforceSummaryLabel");
        var workersListView = FindControl<ListView>(_tabControl.TabPages[1], "WorkersListView");

        // Projects section controls
        var projectsSummaryLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectsSummaryLabel");
        var projectNameLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectNameLabel");
        var projectTimeLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectTimeLabel");
        var projectCargoLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectCargoLabel");
        var projectReturnLabel = FindControl<Label>(_tabControl.TabPages[1], "ProjectReturnLabel");
        var cancelProjectButton = FindControl<Button>(_tabControl.TabPages[1], "CancelProjectButton");
        var availableProjectsButton = FindControl<Button>(_tabControl.TabPages[1], "AvailableProjectsButton");
        var projectWorkersListView = FindControl<ListView>(_tabControl.TabPages[1], "ProjectWorkersListView");

        if (buildingNameValue != null) buildingNameValue.Text = string.Empty;
        if (buildingTypeValue != null) buildingTypeValue.Text = string.Empty;
        if (buildingLevelValue != null) buildingLevelValue.Text = string.Empty;
        if (buildingStatusValue != null) buildingStatusValue.Text = string.Empty;
        if (buildingConditionValue != null) buildingConditionValue.Text = string.Empty;
        if (buildingDefenseValue != null) buildingDefenseValue.Text = string.Empty;
        UpdateMagicAssistRow(null);
        if (productionListView != null) productionListView.Items.Clear();
        if (upkeepListView != null) upkeepListView.Items.Clear();
        if (productionSummaryLabel != null) productionSummaryLabel.Text = "Not Producing";
        if (upkeepSummaryLabel != null) upkeepSummaryLabel.Text = "No Upkeep";
        if (workforceSummaryLabel != null) workforceSummaryLabel.Text = "0/0 Workers";
        if (workersListView != null) workersListView.Items.Clear();

        // Clear projects section
        if (projectsSummaryLabel != null) projectsSummaryLabel.Text = "No building selected";
        if (projectNameLabel != null) projectNameLabel.Text = "None";
        if (projectTimeLabel != null) projectTimeLabel.Text = "Time Remaining: N/A";
        if (projectCargoLabel != null) projectCargoLabel.Text = "";
        if (projectReturnLabel != null) projectReturnLabel.Text = "";
        if (cancelProjectButton != null)
        {
            cancelProjectButton.Visible = false;
            cancelProjectButton.Text = "Cancel";
        }
        if (availableProjectsButton != null) availableProjectsButton.Enabled = false;
        if (projectWorkersListView != null) projectWorkersListView.Items.Clear();

        var upgradeButton = FindControl<Button>(_tabControl.TabPages[1], "UpgradeButton");
        var repairButton = FindControl<Button>(_tabControl.TabPages[1], "RepairButton");
        var cancelButton = FindControl<Button>(_tabControl.TabPages[1], "CancelButton");
        var manageCrewButton = FindControl<Button>(_tabControl.TabPages[1], "ManageCrewButton");

        if (upgradeButton != null) upgradeButton.Enabled = false;
        if (repairButton != null) repairButton.Enabled = false;
        if (cancelButton != null) cancelButton.Visible = false;
        if (manageCrewButton != null) manageCrewButton.Visible = false;
    }

    private void RenameBuilding_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null) return;

        using (var renameDialog = new TextInputDialog("Rename Building", "Enter new name:", building.Name))
        {
            if (renameDialog.ShowDialog() == DialogResult.OK)
            {
                string newName = renameDialog.InputText.Trim();
                if (!string.IsNullOrEmpty(newName))
                {
                    building.Name = newName;
                    RefreshBuildingsTab();
                }
            }
        }
    }

    private void UpgradeBuilding_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null) return;
        
        // Get building info from BuildingData.json
        string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "BuildingData.json");
        if (!File.Exists(jsonPath))
        {
            MessageBox.Show(
                "Building data file not found. Cannot proceed with upgrade.",
                "Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        string json = File.ReadAllText(jsonPath);
        var buildingData = System.Text.Json.JsonSerializer.Deserialize<BuildingData>(json);
        var buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);
            
        if (buildingInfo == null)
        {
            MessageBox.Show(
                "Building type information not found. Cannot proceed with upgrade.",
                "Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        if (building.Level >= buildingInfo.maxLevel)
        {
            MessageBox.Show(
                "Building is already at maximum level.",
                "Cannot Upgrade",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        // Check if workers are assigned
        if (building.AssignedWorkers.Count == 0)
        {
            MessageBox.Show(
                "Assign workers to the building to start Upgrading",
                "Workers Required",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        using (var confirmDialog = new UpgradeBuildingDialog(building))
        {
                if (confirmDialog.ShowDialog() == DialogResult.OK)
                {
                    if (building.StartUpgrade(_stronghold.Resources))
                    {
                        // Calculate initial construction time based on currently assigned workers
                        building.UpdateConstructionProgress(_stronghold.NPCs);
                        
                        // Show construction crew assignment dialog for upgrade
                        using (var crewDialog = new ConstructionCrewAssignmentDialog(_stronghold.NPCs, building, "Upgrade"))
                        {
                            if (crewDialog.ShowDialog() == DialogResult.OK && crewDialog.AssignedCrewIds.Count > 0)
                            {
                                _gameStateService.AssignConstructionCrewToBuilding(building.Id, crewDialog.AssignedCrewIds);
                                // Recalculate time after crew assignment
                                building.UpdateConstructionProgress(_stronghold.NPCs);
                            }
                        }
                        
                        _gameStateService.OnGameStateChanged();
                        RefreshBuildingsTab();
                        
                        // Re-select the same building to update the details
                        var buildingsListView = FindControl<ListView>(_tabControl.TabPages[1], "BuildingsListView");
                        if (buildingsListView != null)
                        {
                            foreach (ListViewItem item in buildingsListView.Items)
                            {
                                if ((string)item.Tag == _selectedBuildingId)
                                {
                                    item.Selected = true;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        MessageBox.Show(
                            "Failed to start upgrade. Please check resource requirements and building status.",
                            "Upgrade Failed",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                }
            }
    }

    // Shows the Magic Assist row when an assigned spellcaster can boost the current work.
    private void UpdateMagicAssistRow(Building? building)
    {
        var label = FindControl<Label>(_tabControl.TabPages[1], "BuildingMagicAssistLabel");
        var value = FindControl<Label>(_tabControl.TabPages[1], "BuildingMagicAssistValue");
        var button = FindControl<Button>(_tabControl.TabPages[1], "MagicAssistButton");

        bool available = building != null && MagicService.CanOfferMagicAssist(building, _stronghold);

        if (label != null) label.Visible = available;
        int remaining = available ? MagicService.MaxAssistIncrements(building!, _stronghold) : 0;

        if (value != null)
        {
            value.Visible = available;
            if (available)
            {
                int pledged = MagicService.PledgedPoints(building!);
                int casters = MagicService.AssistCasters(building!, _stronghold).Count;
                value.Text = pledged > 0
                    ? $"{pledged} pts pledged, {remaining} increment(s) left"
                    : $"{casters} caster(s), up to {remaining} increment(s)";
            }
        }
        if (button != null)
        {
            button.Visible = available;
            button.Enabled = available && remaining > 0;
        }
    }

    private void MagicAssistButton_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null || !MagicService.CanOfferMagicAssist(building, _stronghold)) return;

        if (MagicService.MaxAssistIncrements(building, _stronghold) <= 0)
        {
            MessageBox.Show("The assigned spellcasters have already committed everything they can this week.",
                "Magic Assist", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using (var dialog = new MagicAssistDialog(building, _stronghold))
        {
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _gameStateService.OnGameStateChanged();
                RefreshBuildingsTab();
            }
        }
    }

    private void RepairBuilding_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null || building.Condition >= 100) return;

        using (var confirmDialog = new RepairBuildingDialog(building))
        {
            if (confirmDialog.ShowDialog() == DialogResult.OK)
            {
                if (_gameStateService.StartBuildingRepair(_selectedBuildingId))
                {
                    // Show construction crew assignment dialog for repair
                    using (var crewDialog = new ConstructionCrewAssignmentDialog(_stronghold.NPCs, building, "Repair"))
                    {
                        if (crewDialog.ShowDialog() == DialogResult.OK && crewDialog.AssignedCrewIds.Count > 0)
                        {
                            _gameStateService.AssignConstructionCrewToBuilding(building.Id, crewDialog.AssignedCrewIds);
                        }
                    }
                }
                RefreshBuildingsTab();
            }
        }
    }

    private void CancelBuilding_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null || building.ConstructionStatus != BuildingStatus.Planning) return;

        var result = MessageBox.Show(
            "Are you sure you want to cancel construction? All resources will be refunded.",
            "Cancel Construction",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (result == DialogResult.Yes)
        {
            _gameStateService.CancelBuildingConstruction(_selectedBuildingId);
            RefreshBuildingsTab();
            
            // Get the buildings list view
            var buildingsListView = FindControl<ListView>(_tabControl.TabPages[1], "BuildingsListView");
            if (buildingsListView != null && buildingsListView.Items.Count > 0)
            {
                // Select the first item
                buildingsListView.Items[0].Selected = true;
                buildingsListView.Items[0].Focused = true;
            }
        }
    }

    private void ManageWorkforce_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null) return;

        // Get currently assigned workers to this building
        var assignedWorkers = building.AssignedWorkers
            .Select(workerId => _stronghold.NPCs.Find(n => n.Id == workerId))
            .Where(npc => npc != null)
            .ToList();

        using (var dialog = new WorkerAssignmentDialog(building, _stronghold.NPCs))
        {
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                // Actually assign the workers selected in the dialog
                _gameStateService.AssignWorkersToBuilding(building.Id, dialog.AssignedWorkerIds);
                
                // Refresh the display
                RefreshBuildingsTab();
                
                // Re-select the same building to update the details
                var buildingsListView = FindControl<ListView>(_tabControl.TabPages[1], "BuildingsListView");
                if (buildingsListView != null)
                {
                    foreach (ListViewItem item in buildingsListView.Items)
                    {
                        if ((string)item.Tag == _selectedBuildingId)
                        {
                            item.Selected = true;
                            break;
                        }
                    }
                }
            }
        }
    }

    private void ManageConstructionCrew_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null) return;

        // Determine operation type based on building status
        string operationType = building.ConstructionStatus switch
        {
            BuildingStatus.Planning => "Construction",
            BuildingStatus.UnderConstruction => "Construction",
            BuildingStatus.Repairing => "Repair",
            BuildingStatus.Upgrading => "Upgrade",
            _ => "Construction"
        };

        using (var crewDialog = new ConstructionCrewAssignmentDialog(_stronghold.NPCs, building, operationType))
        {
            if (crewDialog.ShowDialog() == DialogResult.OK)
            {
                // Assign the selected construction crew
                _gameStateService.AssignConstructionCrewToBuilding(building.Id, crewDialog.AssignedCrewIds);
                
                // Refresh the display
                RefreshBuildingsTab();
                
                // Re-select the same building to update the details
                var buildingsListView = FindControl<ListView>(_tabControl.TabPages[1], "BuildingsListView");
                if (buildingsListView != null)
                {
                    foreach (ListViewItem item in buildingsListView.Items)
                    {
                        if ((string)item.Tag == _selectedBuildingId)
                        {
                            item.Selected = true;
                            break;
                        }
                    }
                }
            }
        }
    }

    private void AvailableProjects_Click(object sender, EventArgs e)
    {
        OpenAvailableProjectsDialog();
    }

    private void OpenAvailableProjectsDialog(
        string? preselectProjectName = null,
        string? preselectRouteId = null,
        bool checkFirstWorker = false,
        Building? building = null)
    {
        building ??= string.IsNullOrEmpty(_selectedBuildingId)
            ? null
            : _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null || building.ConstructionStatus != BuildingStatus.Complete) return;

        if (building.CurrentProject != null)
        {
            MessageBox.Show("This building already has an active project. Please cancel it first.",
                "Project Already Active", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var getProjectsCommand = new GetAvailableProjectsCommand(building);
        var availableProjects = getProjectsCommand.Execute();
        if (!availableProjects.Any())
        {
            MessageBox.Show("No projects are available for this building at its current level.",
                "No Projects Available", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using (var projectDialog = new AvailableProjectsDialog(
            building,
            availableProjects,
            _stronghold.NPCs,
            _stronghold.Resources,
            _stronghold,
            preselectProjectName,
            preselectRouteId,
            checkFirstWorker))
        {
            if (projectDialog.ShowDialog() == DialogResult.OK)
            {
                _gameStateService.OnGameStateChanged();
                RefreshBuildingsTab();
                RefreshTradeTab();

                var buildingsListView = FindControl<ListView>(_tabControl.TabPages[1], "BuildingsListView");
                if (buildingsListView != null)
                {
                    foreach (ListViewItem item in buildingsListView.Items)
                    {
                        if ((string)item.Tag == _selectedBuildingId)
                        {
                            item.Selected = true;
                            break;
                        }
                    }
                }
            }
        }
    }

    private void CancelProject_Click(object sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedBuildingId)) return;

        var building = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
        if (building == null || building.CurrentProject == null) return;

        if (building.CurrentProject.TimeRemaining <= 0)
        {
            ResolveCompletedProjects();
            return;
        }

        if (building.CurrentProject.CanStopRepeat)
        {
            var stop = MessageBox.Show(
                $"Stop '{building.CurrentProject.Name}'?\n\n" +
                "This run ends now and it will not start again. Resources already spent are not returned.",
                "Stop repeating project",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (stop != DialogResult.Yes) return;
            _gameStateService.CancelBuildingProject(building.Id);
            _gameStateService.OnGameStateChanged();
            ReselectBuilding();
            return;
        }

        if (!building.CurrentProject.CanCancelSameTurn)
        {
            MessageBox.Show(
                "This project has already left. It can only be canceled on the same week it was started.",
                "Cannot cancel",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        string refund = ProjectResolutionService.FormatCosts(building.CurrentProject.InitialCost);
        var result = MessageBox.Show(
            $"Cancel '{building.CurrentProject.Name}' this week?\n\n" +
            $"It has not left yet, so resources will be returned: {refund}.",
            "Cancel Project",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (result == DialogResult.Yes)
        {
            _gameStateService.CancelBuildingProject(building.Id);
            _gameStateService.OnGameStateChanged();
            ReselectBuilding();
        }
    }

    private void ReselectBuilding()
    {
        var buildingsListView = FindControl<ListView>(_tabControl.TabPages[1], "BuildingsListView");
        if (buildingsListView == null) return;
        foreach (ListViewItem item in buildingsListView.Items)
        {
            if ((string)item.Tag == _selectedBuildingId)
            {
                item.Selected = true;
                break;
            }
        }
    }

    private List<Project> GetAvailableProjectsForBuilding(Building building)
    {
        var command = new GetAvailableProjectsCommand(building);
        return command.Execute();
    }

    private string GetProjectDescription(string projectName)
    {
        // Default descriptions for common projects
        return projectName switch
        {
            "Patrol" => "Send workers to patrol the surrounding area, increasing security and providing early warning of threats.",
            "Reconnaissance" => "Conduct detailed scouting of distant areas to gather intelligence and identify opportunities.",
            "Craft Equipment" => "Produce specialized equipment and tools to improve stronghold efficiency.",
            "Craft Alchemical Item" => "Create potions, reagents, and other alchemical items for the stronghold.",
            _ => $"Execute the {projectName} project to benefit the stronghold."
        };
    }

    private int GetProjectDuration(string projectName)
    {
        // Default durations for common projects (in weeks)
        return projectName switch
        {
            "Patrol" => 1,
            "Reconnaissance" => 4,
            "Craft Equipment" => 3,
            "Craft Alchemical Item" => 2,
            _ => 3 // Default duration
        };
    }

    private List<ResourceCost> GetProjectCosts(string projectName)
    {
        // Default costs for common projects
        return projectName switch
        {
            "Patrol" => new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Food, Amount = 5 }
            },
            "Reconnaissance" => new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Food, Amount = 10 },
                new ResourceCost { ResourceType = ResourceType.Gold, Amount = 20 }
            },
            "Craft Equipment" => new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Iron, Amount = 5 },
                new ResourceCost { ResourceType = ResourceType.Wood, Amount = 3 }
            },
            "Craft Alchemical Item" => new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Gold, Amount = 15 }
            },
            _ => new List<ResourceCost>() // No cost by default
        };
    }

    private void BuildingsListView_ColumnClick(object sender, ColumnClickEventArgs e)
    {
        ListView listView = (ListView)sender;
        
        // Get the new sorting column
        ColumnHeader newSortingColumn = listView.Columns[e.Column];
        
        // Figure out the new sorting order
        SortOrder newSortOrder;
        
        // If we clicked the same column that was clicked last time,
        // reverse the sort order. Otherwise, default to ascending.
        if (_lastSortedColumn == e.Column)
        {
            newSortOrder = _lastSortOrder == SortOrder.Ascending ? 
                          SortOrder.Descending : SortOrder.Ascending;
        }
        else
        {
            newSortOrder = SortOrder.Ascending;
        }
        
        // Sort the items
        listView.ListViewItemSorter = new BuildingsListViewSorter(e.Column, newSortOrder);
        
        // Remember the new sorting column and order
        _lastSortedColumn = e.Column;
        _lastSortOrder = newSortOrder;
    }

    private class BuildingsListViewSorter : System.Collections.IComparer
    {
        private int _column;
        private SortOrder _sortOrder;

        public BuildingsListViewSorter(int column, SortOrder sortOrder)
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
                    
                case 3: // State
                    // Get the status without progress info
                    string statusX = itemX.SubItems[_column].Text.Split(' ')[0];
                    string statusY = itemY.SubItems[_column].Text.Split(' ')[0];
                    
                    // Convert status to priority number
                    int priorityX = GetStatusPriority(statusX);
                    int priorityY = GetStatusPriority(statusY);
                    
                    compareResult = priorityX.CompareTo(priorityY);
                    break;
                    
                case 4: // Condition
                    // Extract percentage value
                    int conditionX = int.Parse(itemX.SubItems[_column].Text.TrimEnd('%'));
                    int conditionY = int.Parse(itemY.SubItems[_column].Text.TrimEnd('%'));
                    compareResult = conditionX.CompareTo(conditionY);
                    break;
                    
                case 5: // Level
                    int levelX = int.Parse(itemX.SubItems[_column].Text);
                    int levelY = int.Parse(itemY.SubItems[_column].Text);
                    compareResult = levelX.CompareTo(levelY);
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
}
