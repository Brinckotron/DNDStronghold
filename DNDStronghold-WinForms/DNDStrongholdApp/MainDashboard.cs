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

public partial class MainDashboard : Form
{
    // Reference to the game state service
    private GameStateService _gameStateService;
    
    // Reference to the current stronghold
    private Stronghold _stronghold => _gameStateService?.GetCurrentStronghold() ?? throw new InvalidOperationException("GameStateService not initialized");
    
    // UI controls that need to be updated
    private StatusStrip _statusStrip;
    private ToolStripStatusLabel _weekLabel;
    private ToolStripStatusLabel _yearLabel;
    private ToolStripStatusLabel _seasonLabel;
    private ToolStripStatusLabel _goldLabel;
    private TabControl _tabControl;
    private Button _nextTurnButton;
    private readonly List<ToolStripItem> _dmToolMenuItems = new();

    // Spells out what an NPC's traits actually do on hover.
    private readonly ToolTip _npcDetailsTooltip = new();

    // Track last created building/NPC for selection after refresh
    private string _lastCreatedNpcId = null;

    // Add these fields at class level
    private string _selectedBuildingId;
    private int _lastSortedColumn = -1;
    private SortOrder _lastSortOrder = SortOrder.None;
    
    // Dashboard sorting state
    private int _dashboardBuildingsSortedColumn = -1;
    private SortOrder _dashboardBuildingsSortOrder = SortOrder.None;
    private int _dashboardNPCsSortedColumn = -1;
    private SortOrder _dashboardNPCsSortOrder = SortOrder.None;
    private int _skillsSortedColumn = 1; // Default to Level column
    private SortOrder _skillsSortOrder = SortOrder.Descending;

    // Journal / weekly report selection
    private string _selectedJournalEntryId;
    private string _selectedWeeklyReportId;
    private bool _openWeeklyReportAfterTurn;
    private bool _suppressJournalRefresh;
    private Font _weeklyReportBoldFont;

    private const int TabIndexJournal = 5;
    private const int TabIndexWeeklyReport = 6;
    private const int TabIndexMissions = 7;

    // Add CurrentProject property to track building projects
    private Building CurrentProject => _stronghold?.Buildings.FirstOrDefault(b => 
        b.ConstructionStatus == BuildingStatus.UnderConstruction || 
        b.ConstructionStatus == BuildingStatus.Repairing || 
        b.ConstructionStatus == BuildingStatus.Upgrading);

    public MainDashboard()
    {
        try
        {
            if (Program.DebugMode)
                MessageBox.Show("Starting MainDashboard initialization...", "Debug");
            InitializeComponent();
            
            if (Program.DebugMode)
                MessageBox.Show("Getting GameStateService instance...", "Debug");
            // Get reference to game state service first
            _gameStateService = GameStateService.GetInstance();
            _gameStateService.GameStateChanged += GameStateService_GameStateChanged;
            
            if (Program.DebugMode)
                MessageBox.Show("Initializing dashboard...", "Debug");
            InitializeDashboard();
            if (Program.DebugMode)
                MessageBox.Show("MainDashboard initialization complete.", "Debug");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error in MainDashboard initialization: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}", 
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            throw;
        }
    }

    private void InitializeDashboard()
    {
        // Set window title
        this.Text = "D&D Stronghold Management";
        
        // Set window size (20% larger)
        this.Width = (int)(1024 * 1.2); // 1228
        this.Height = (int)(768 * 1.2); // 921
        
        // Center the form on screen
        this.StartPosition = FormStartPosition.CenterScreen;

        // Create main menu
        CreateMainMenu();

        // Initialize UI components in the correct order for proper layering
        CreateStatusBar();
        CreateNextTurnButton();
        CreateTabControl();
        
        // Ensure proper Z-order of controls
        this.Controls.SetChildIndex(_tabControl, 0); // Tab control at the back
        this.Controls.SetChildIndex(_nextTurnButton, 1); // Next turn button above tab control
        this.Controls.SetChildIndex(_statusStrip, 2); // Status strip on top
    }

    private void CreateMainMenu()
    {
        MenuStrip menuStrip = new MenuStrip();
        menuStrip.Dock = DockStyle.Top;

        // File menu
        ToolStripMenuItem fileMenu = new ToolStripMenuItem("File");
        
        ToolStripMenuItem newStrongholdItem = new ToolStripMenuItem("New Stronghold");
        newStrongholdItem.Click += NewStrongholdItem_Click;
        
        ToolStripMenuItem saveGameItem = new ToolStripMenuItem("Save State");
        saveGameItem.Click += SaveButton_Click;
        
        ToolStripMenuItem loadGameItem = new ToolStripMenuItem("Load State");
        loadGameItem.Click += LoadButton_Click;
        
        ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (s, e) => this.Close();

        fileMenu.DropDownItems.Add(newStrongholdItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(saveGameItem);
        fileMenu.DropDownItems.Add(loadGameItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(exitItem);

        // Tools menu
        ToolStripMenuItem toolsMenu = new ToolStripMenuItem("Tools");
        
        ToolStripMenuItem buildingDataEditorItem = new ToolStripMenuItem("Building Data Editor");
        buildingDataEditorItem.Click += (s, e) =>
        {
            using (var editor = new Forms.BuildingDataEditor())
            {
                editor.ShowDialog();
            }
        };

        ToolStripMenuItem tradeDataEditorItem = new ToolStripMenuItem("Trade Data Editor");
        tradeDataEditorItem.Click += (s, e) =>
        {
            using (var editor = new Forms.TradeDataEditor())
            {
                editor.ShowDialog();
            }
            RefreshTradeTab();
        };
        
        toolsMenu.DropDownItems.Add(buildingDataEditorItem);
        toolsMenu.DropDownItems.Add(tradeDataEditorItem);

        ToolStripMenuItem factionEditorItem = new ToolStripMenuItem("Enemy Factions");
        factionEditorItem.Click += (s, e) =>
        {
            using (var editor = new FactionEditor(_gameStateService))
            {
                editor.ShowDialog(this);
            }
        };
        ToolStripMenuItem availableBuildingsItem = new ToolStripMenuItem("Available Buildings");
        availableBuildingsItem.Click += (s, e) =>
        {
            if (_stronghold == null) return;
            using var dialog = new Forms.AvailableBuildingsDialog(_stronghold);
            dialog.ShowDialog(this);
        };
        ToolStripMenuItem triggerRaidItem = new ToolStripMenuItem("Trigger Raid");
        triggerRaidItem.Click += TriggerRaidItem_Click;
        ToolStripMenuItem standingItem = new ToolStripMenuItem("Standing Income and Upkeep");
        standingItem.Click += (_, _) => ShowStandingAdjustments();
        ToolStripMenuItem moraleItem = new ToolStripMenuItem("Morale");
        moraleItem.Click += (_, _) => ShowDmMorale();
        ToolStripMenuItem marketEventsItem = new ToolStripMenuItem("Market Events");
        marketEventsItem.Click += (_, _) => ShowMarketEvents();
        ToolStripMenuItem eventDataItem = new ToolStripMenuItem("Event Data Editor");
        eventDataItem.Click += (_, _) => ShowEventDataEditor();
        ToolStripMenuItem strongholdEventsItem = new ToolStripMenuItem("Stronghold Events");
        strongholdEventsItem.Click += (_, _) => ShowStrongholdEvents();
        toolsMenu.DropDownItems.Add(factionEditorItem);
        toolsMenu.DropDownItems.Add(availableBuildingsItem);
        toolsMenu.DropDownItems.Add(triggerRaidItem);
        toolsMenu.DropDownItems.Add(standingItem);
        toolsMenu.DropDownItems.Add(moraleItem);
        toolsMenu.DropDownItems.Add(marketEventsItem);
        toolsMenu.DropDownItems.Add(eventDataItem);
        toolsMenu.DropDownItems.Add(strongholdEventsItem);

        var dmToolsSeparator = new ToolStripSeparator();
        toolsMenu.DropDownItems.Add(dmToolsSeparator);

        _dmToolMenuItems.Add(buildingDataEditorItem);
        _dmToolMenuItems.Add(tradeDataEditorItem);
        _dmToolMenuItems.Add(factionEditorItem);
        _dmToolMenuItems.Add(availableBuildingsItem);
        _dmToolMenuItems.Add(triggerRaidItem);
        _dmToolMenuItems.Add(standingItem);
        _dmToolMenuItems.Add(moraleItem);
        _dmToolMenuItems.Add(marketEventsItem);
        _dmToolMenuItems.Add(eventDataItem);
        _dmToolMenuItems.Add(strongholdEventsItem);
        _dmToolMenuItems.Add(dmToolsSeparator);

        // Add DM Mode toggle
        ToolStripMenuItem dmModeItem = new ToolStripMenuItem("DM Mode");
        dmModeItem.CheckOnClick = true;
        dmModeItem.Checked = _gameStateService.DMMode;
        dmModeItem.Click += (s, e) =>
        {
            if (dmModeItem.Checked)
            {
                using var prompt = new TextInputDialog("DM Mode", "Enter DM password:", password: true);
                if (prompt.ShowDialog(this) != DialogResult.OK || prompt.InputText != "crit")
                {
                    dmModeItem.Checked = false;
                    if (prompt.DialogResult == DialogResult.OK)
                    {
                        MessageBox.Show("Incorrect password.", "DM Mode",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    return;
                }
            }

            _gameStateService.DMMode = dmModeItem.Checked;
            UpdateDMButtonVisibility();
        };
        toolsMenu.DropDownItems.Add(dmModeItem);

        menuStrip.Items.Add(fileMenu);
        menuStrip.Items.Add(toolsMenu);
        
        this.Controls.Add(menuStrip);
        this.MainMenuStrip = menuStrip;
        UpdateDMToolMenuVisibility();
    }

    private void CreateNextTurnButton()
    {
        _nextTurnButton = new Button();
        _nextTurnButton.Text = "Next Turn";
        _nextTurnButton.Font = new Font(_nextTurnButton.Font.FontFamily, 12, FontStyle.Bold);
        _nextTurnButton.BackColor = Color.FromArgb(200, 230, 200); // Light green color
        _nextTurnButton.FlatStyle = FlatStyle.Flat;
        _nextTurnButton.Dock = DockStyle.Bottom;
        _nextTurnButton.Height = 40;
        _nextTurnButton.Click += NextTurnButton_Click;
        
        this.Controls.Add(_nextTurnButton);
    }

    private void CreateTabControl()
    {
        // Create tab control
        _tabControl = new TabControl();
        _tabControl.Dock = DockStyle.Fill;
        _tabControl.Visible = true; // Ensure tab control is visible
        _tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;
        
        // Create tabs
        TabPage dashboardTab = new TabPage("Dashboard");
        TabPage buildingsTab = new TabPage("Buildings");
        TabPage npcsTab = new TabPage("NPCs");
        TabPage resourcesTab = new TabPage("Resources");
        TabPage tradeTab = new TabPage("Trade");
        TabPage journalTab = new TabPage("Journal");
        TabPage weeklyReportTab = new TabPage("Weekly Report");
        TabPage missionsTab = new TabPage("Missions");
        
        // Add tabs to tab control
        _tabControl.TabPages.Add(dashboardTab);
        _tabControl.TabPages.Add(buildingsTab);
        _tabControl.TabPages.Add(npcsTab);
        _tabControl.TabPages.Add(resourcesTab);
        _tabControl.TabPages.Add(tradeTab);
        _tabControl.TabPages.Add(journalTab);
        _tabControl.TabPages.Add(weeklyReportTab);
        _tabControl.TabPages.Add(missionsTab);
        
        // Add tab control to form
        this.Controls.Add(_tabControl);
        
        // Initialize tab contents
        InitializeDashboardTab(dashboardTab);
        InitializeBuildingsTab(buildingsTab);
        InitializeNPCsTab(npcsTab);
        InitializeResourcesTab(resourcesTab);
        InitializeTradeTab(tradeTab);
        InitializeJournalTab(journalTab);
        InitializeWeeklyReportTab(weeklyReportTab);
        InitializeMissionsTab(missionsTab);
    }

    private void CreateStatusBar()
    {
        // Create status strip
        _statusStrip = new StatusStrip();
        _statusStrip.Dock = DockStyle.Bottom;
        
        // Add status labels
        _weekLabel = new ToolStripStatusLabel($"Week: {_stronghold.CurrentWeek}");
        _yearLabel = new ToolStripStatusLabel($"Year: {_stronghold.YearsSinceFoundation}");
        _seasonLabel = new ToolStripStatusLabel($"Season: {_stronghold.CurrentSeason}");
        _goldLabel = new ToolStripStatusLabel($"Gold: {_stronghold.Treasury}");
        
        // Add labels to status strip
        _statusStrip.Items.Add(_weekLabel);
        _statusStrip.Items.Add(new ToolStripSeparator());
        _statusStrip.Items.Add(_yearLabel);
        _statusStrip.Items.Add(new ToolStripSeparator());
        _statusStrip.Items.Add(_seasonLabel);
        _statusStrip.Items.Add(new ToolStripSeparator());
        _statusStrip.Items.Add(_goldLabel);
        
        // Add status strip to form
        this.Controls.Add(_statusStrip);
    }

    #region Tab Initialization Methods

    private void InitializeDashboardTab(TabPage tab)
    {
        // Main layout: 2 columns, 1 row
        TableLayoutPanel mainLayout = new TableLayoutPanel();
        mainLayout.Dock = DockStyle.Fill;
        mainLayout.ColumnCount = 2;
        mainLayout.RowCount = 1;
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        
        // Left column: vertical stack (Stronghold Info, Buildings, Recent Events)
        TableLayoutPanel leftLayout = new TableLayoutPanel();
        leftLayout.Dock = DockStyle.Fill;
        leftLayout.ColumnCount = 1;
        leftLayout.RowCount = 3;
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 30F)); // Stronghold Info
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F)); // Buildings
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 25F)); // Recent Events
        
        GroupBox strongholdInfoPanel = CreateStrongholdInfoPanel();
        GroupBox buildingSummaryPanel = CreateBuildingSummaryPanel();
        GroupBox recentEventsPanel = CreateRecentEventsPanel();
        leftLayout.Controls.Add(strongholdInfoPanel, 0, 0);
        leftLayout.Controls.Add(buildingSummaryPanel, 0, 1);
        leftLayout.Controls.Add(recentEventsPanel, 0, 2);
        
        // Right column: vertical stack (Resources, NPCs, Controls)
        TableLayoutPanel rightLayout = new TableLayoutPanel();
        rightLayout.Dock = DockStyle.Fill;
        rightLayout.ColumnCount = 1;
        rightLayout.RowCount = 4;
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 32F)); // Resources
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 38F)); // NPCs
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 18F)); // Trade
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 12F)); // Controls
        
        GroupBox resourceSummaryPanel = CreateResourceSummaryPanel();
        GroupBox npcSummaryPanel = CreateNPCSummaryPanel();
        GroupBox tradeSummaryPanel = CreateTradeSummaryPanel();
        GroupBox controlsPanel = CreateControlsPanel();
        rightLayout.Controls.Add(resourceSummaryPanel, 0, 0);
        rightLayout.Controls.Add(npcSummaryPanel, 0, 1);
        rightLayout.Controls.Add(tradeSummaryPanel, 0, 2);
        rightLayout.Controls.Add(controlsPanel, 0, 3);
        
        // Add left and right layouts to main layout
        mainLayout.Controls.Add(leftLayout, 0, 0);
        mainLayout.Controls.Add(rightLayout, 1, 0);
        
        // Add main layout to tab
        tab.Controls.Add(mainLayout);
    }

    private GroupBox CreateStrongholdInfoPanel()
    {
        GroupBox groupBox = new GroupBox();
        groupBox.Text = "Stronghold Information";
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        groupBox.Tag = "StrongholdInfoPanel";

        // Left: stats. Right: food/payroll management (uses the empty space).
        var outer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(4)
        };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));

        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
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
        
        layout.Controls.Add(new Label { Text = "Morale:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true }, 0, 3);
        layout.Controls.Add(new Label { Text = $"{_stronghold.CurrentMorale}/100", TextAlign = ContentAlignment.MiddleLeft, Tag = "StrongholdMorale", AutoSize = true }, 1, 3);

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

        var managePanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 4, 4, 4),
            Tag = "StrongholdManagePanel"
        };
        AddManagementButtons(managePanel);

        outer.Controls.Add(layout, 0, 0);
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
        
        // Dynamic column widths (40%, 25%, 35%)
        void ResizeResourceColumns(object s, EventArgs e)
        {
            int totalWidth = listView.ClientSize.Width;
            listView.Columns[0].Width = (int)(totalWidth * 0.4);
            listView.Columns[1].Width = (int)(totalWidth * 0.25);
            listView.Columns[2].Width = (int)(totalWidth * 0.35);
        }
        listView.Resize += ResizeResourceColumns;
        // Initial sizing
        ResizeResourceColumns(null, null);
        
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
        
        // Dynamic column widths (25%, 17%, 15%, 10%, 33%)
        void ResizeBuildingColumns(object s, EventArgs e)
        {
            int totalWidth = listView.ClientSize.Width;
            listView.Columns[0].Width = (int)(totalWidth * 0.25);
            listView.Columns[1].Width = (int)(totalWidth * 0.17);
            listView.Columns[2].Width = (int)(totalWidth * 0.15);
            listView.Columns[3].Width = (int)(totalWidth * 0.10);
            listView.Columns[4].Width = (int)(totalWidth * 0.33);
        }
        listView.Resize += ResizeBuildingColumns;
        ResizeBuildingColumns(null, null);
        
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
        
        // Dynamic column widths (40%, 20%, 25%, 15%)
        void ResizeNPCColumns(object s, EventArgs e)
        {
            int totalWidth = listView.ClientSize.Width;
            listView.Columns[0].Width = (int)(totalWidth * 0.4);
            listView.Columns[1].Width = (int)(totalWidth * 0.2);
            listView.Columns[2].Width = (int)(totalWidth * 0.25);
            listView.Columns[3].Width = (int)(totalWidth * 0.15);
        }
        listView.Resize += ResizeNPCColumns;
        ResizeNPCColumns(null, null);
        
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
        
        // Dynamic column widths (30%, 70%)
        void ResizeEventColumns(object s, EventArgs e)
        {
            int totalWidth = listView.ClientSize.Width;
            listView.Columns[0].Width = (int)(totalWidth * 0.3);
            listView.Columns[1].Width = (int)(totalWidth * 0.7);
        }
        listView.Resize += ResizeEventColumns;
        ResizeEventColumns(null, null);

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
        groupBox.Dock = DockStyle.Fill;
        groupBox.Margin = new Padding(5);
        
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 2;
        layout.RowCount = 1;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        
        // Add Save and Load buttons side by side, narrower
        Button saveButton = new Button();
        saveButton.Text = "Save State";
        saveButton.Dock = DockStyle.None;
        saveButton.Width = 100;
        saveButton.Height = 32;
        saveButton.Margin = new Padding(10, 10, 5, 10);
        saveButton.Click += SaveButton_Click;
        
        Button loadButton = new Button();
        loadButton.Text = "Load State";
        loadButton.Dock = DockStyle.None;
        loadButton.Width = 100;
        loadButton.Height = 32;
        loadButton.Margin = new Padding(5, 10, 10, 10);
        loadButton.Click += LoadButton_Click;
        
        layout.Controls.Add(saveButton, 0, 0);
        layout.Controls.Add(loadButton, 1, 0);
        
        groupBox.Controls.Add(layout);
        return groupBox;
    }

    private void InitializeResourcesTab(TabPage tab)
    {
        // Create layout panel
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 2;
        layout.RowCount = 2;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F)); // Main list 65%
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F)); // Details 35%
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 70F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));

        // Create resources list view
        ListView resourcesListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = true,
            Tag = "ResourcesListView"
        };
        resourcesListView.Columns.AddRange(new[]
        {
            new ColumnHeader { Text = "Resource", Width = 150 },
            new ColumnHeader { Text = "Amount", Width = 100 },
            new ColumnHeader { Text = "Net Change", Width = 100 },
            new ColumnHeader { Text = "Production", Width = 100 },
            new ColumnHeader { Text = "Consumption", Width = 100 }
        });
        // Dynamic column widths (25%, 15%, 20%, 20%, 20%)
        void ResizeResourceColumns(object s, EventArgs e)
        {
            int totalWidth = resourcesListView.ClientSize.Width;
            resourcesListView.Columns[0].Width = (int)(totalWidth * 0.25);
            resourcesListView.Columns[1].Width = (int)(totalWidth * 0.15);
            resourcesListView.Columns[2].Width = (int)(totalWidth * 0.20);
            resourcesListView.Columns[3].Width = (int)(totalWidth * 0.20);
            resourcesListView.Columns[4].Width = (int)(totalWidth * 0.20);
        }
        resourcesListView.Resize += ResizeResourceColumns;
        ResizeResourceColumns(null, null);
        resourcesListView.SelectedIndexChanged += ResourcesListView_SelectedIndexChanged;

        // Create resource details panel
        Panel detailsPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        // Create resource details controls
        GroupBox detailsGroupBox = new GroupBox
        {
            Text = "Resource Details",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        // 2 columns: label (right), value (left)
        TableLayoutPanel detailsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 9,
            Padding = new Padding(0),
            Margin = new Padding(0)
        };
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Name
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Amount
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Net Change
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Weekly Production
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F)); // Production Sources
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Weekly Consumption
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F)); // Consumption Sources
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 0F)); // Spacer
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Adjust Button

        var boldFont = new Font(SystemFonts.DefaultFont, FontStyle.Bold);
        Label nameLabel = new Label { Text = "Name:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label amountLabel = new Label { Text = "Current Amount:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label netChangeLabel = new Label { Text = "Net Weekly Change:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label productionLabel = new Label { Text = "Weekly Production:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label consumptionLabel = new Label { Text = "Weekly Consumption:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        // Value labels remain unchanged
        Label nameValueLabel = new Label { Text = "", Tag = "ResourceName", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label amountValueLabel = new Label { Text = "", Tag = "ResourceAmount", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label netChangeValueLabel = new Label { Text = "", Tag = "ResourceNetChange", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label productionValueLabel = new Label { Text = "", Tag = "ResourceProduction", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label consumptionValueLabel = new Label { Text = "", Tag = "ResourceConsumption", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };

        // Production sources list view
        ListView productionSourcesListView = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = true,
            Dock = DockStyle.Fill,
            Tag = "ProductionSourcesListView",
            Margin = new Padding(0, 2, 0, 2)
        };
        productionSourcesListView.Columns.AddRange(new[]
        {
            new ColumnHeader { Text = "Source", Width = 150 },
            new ColumnHeader { Text = "Type", Width = 100 },
            new ColumnHeader { Text = "Amount", Width = 100 }
        });
        void ResizeProductionSourcesColumns(object s, EventArgs e)
        {
            int totalWidth = productionSourcesListView.ClientSize.Width;
            productionSourcesListView.Columns[0].Width = (int)(totalWidth * 0.5);
            productionSourcesListView.Columns[1].Width = (int)(totalWidth * 0.25);
            productionSourcesListView.Columns[2].Width = (int)(totalWidth * 0.25);
        }
        productionSourcesListView.Resize += ResizeProductionSourcesColumns;
        ResizeProductionSourcesColumns(null, null);
        productionSourcesListView.DoubleClick += ProductionSourcesListView_DoubleClick;

        // Consumption sources list view
        ListView consumptionSourcesListView = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = true,
            Dock = DockStyle.Fill,
            Tag = "ConsumptionSourcesListView",
            Margin = new Padding(0, 2, 0, 2)
        };
        consumptionSourcesListView.Columns.AddRange(new[]
        {
            new ColumnHeader { Text = "Source", Width = 150 },
            new ColumnHeader { Text = "Type", Width = 100 },
            new ColumnHeader { Text = "Amount", Width = 100 }
        });
        void ResizeConsumptionSourcesColumns(object s, EventArgs e)
        {
            int totalWidth = consumptionSourcesListView.ClientSize.Width;
            consumptionSourcesListView.Columns[0].Width = (int)(totalWidth * 0.5);
            consumptionSourcesListView.Columns[1].Width = (int)(totalWidth * 0.25);
            consumptionSourcesListView.Columns[2].Width = (int)(totalWidth * 0.25);
        }
        consumptionSourcesListView.Resize += ResizeConsumptionSourcesColumns;
        ResizeConsumptionSourcesColumns(null, null);
        consumptionSourcesListView.DoubleClick += ConsumptionSourcesListView_DoubleClick;

        Button adjustButton = new Button
        {
            Text = "Adjust Amount",
            Width = 120,
            Height = 38,
            Tag = "AdjustResourceButton",
            Margin = new Padding(0, 8, 0, 0),
            Visible = _gameStateService.DMMode
        };
        adjustButton.Click += AdjustResourceButton_Click;

        Button standingButton = new Button
        {
            Text = "Standing income and upkeep",
            Width = 200,
            Height = 38,
            Tag = "StandingAdjustmentsButton",
            Margin = new Padding(8, 8, 0, 0),
            Visible = _gameStateService.DMMode
        };
        standingButton.Click += (_, _) => ShowStandingAdjustments();

        var buttonRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true
        };
        buttonRow.Controls.Add(adjustButton);
        buttonRow.Controls.Add(standingButton);

        // Add controls to details layout (label, value)
        detailsLayout.Controls.Add(nameLabel, 0, 0);
        detailsLayout.Controls.Add(nameValueLabel, 1, 0);
        detailsLayout.Controls.Add(amountLabel, 0, 1);
        detailsLayout.Controls.Add(amountValueLabel, 1, 1);
        detailsLayout.Controls.Add(netChangeLabel, 0, 2);
        detailsLayout.Controls.Add(netChangeValueLabel, 1, 2);
        detailsLayout.Controls.Add(productionLabel, 0, 3);
        detailsLayout.Controls.Add(productionValueLabel, 1, 3);
        detailsLayout.Controls.Add(productionSourcesListView, 0, 4);
        detailsLayout.SetColumnSpan(productionSourcesListView, 2);
        detailsLayout.Controls.Add(consumptionLabel, 0, 5);
        detailsLayout.Controls.Add(consumptionValueLabel, 1, 5);
        detailsLayout.Controls.Add(consumptionSourcesListView, 0, 6);
        detailsLayout.SetColumnSpan(consumptionSourcesListView, 2);
        detailsLayout.Controls.Add(buttonRow, 0, 8);
        detailsLayout.SetColumnSpan(buttonRow, 2);

        detailsGroupBox.Controls.Add(detailsLayout);
        detailsPanel.Controls.Add(detailsGroupBox);

        // Add controls to main layout
        layout.Controls.Add(resourcesListView, 0, 0);
        layout.Controls.Add(detailsPanel, 1, 0);

        tab.Controls.Add(layout);

        // Populate the resources list directly - use the enhanced refresh method
        RefreshResourcesTab();
    }

    private void InitializeNPCsTab(TabPage tab)
    {
        // Create main layout
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 2;
        layout.RowCount = 1;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F)); // List 55%
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F)); // Details 45%
        
        // Left side panel (contains ListView and Add button)
        TableLayoutPanel leftPanel = new TableLayoutPanel();
        leftPanel.Dock = DockStyle.Fill;
        leftPanel.ColumnCount = 1;
        leftPanel.RowCount = 2;
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // ListView takes all available space
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F)); // Fixed height for button
        
        // NPCs list view
        ListView npcsListView = new ListView();
        npcsListView.Dock = DockStyle.Fill;
        npcsListView.View = View.Details;
        npcsListView.FullRowSelect = true;
        npcsListView.MultiSelect = false;
        npcsListView.Tag = "NPCsListView";
        
        // Add columns
        npcsListView.Columns.Add("Name", 140);
        npcsListView.Columns.Add("Type", 70);
        npcsListView.Columns.Add("Level", 45);
        npcsListView.Columns.Add("Assignment", 110);
        npcsListView.Columns.Add("Status", 70);
        
        // Dynamic column widths
        void ResizeNPCsTabColumns(object s, EventArgs e)
        {
            int totalWidth = npcsListView.ClientSize.Width;
            npcsListView.Columns[0].Width = (int)(totalWidth * 0.34);
            npcsListView.Columns[1].Width = (int)(totalWidth * 0.16);
            npcsListView.Columns[2].Width = (int)(totalWidth * 0.10);
            npcsListView.Columns[3].Width = (int)(totalWidth * 0.26);
            npcsListView.Columns[4].Width = (int)(totalWidth * 0.14);
        }
        npcsListView.Resize += ResizeNPCsTabColumns;
        ResizeNPCsTabColumns(null, null);
        
        // Add items for each NPC
        foreach (var npc in _stronghold.NPCs)
        {
            npcsListView.Items.Add(CreateNpcListItem(npc));
        }
        
        npcsListView.SelectedIndexChanged += NPCsListView_SelectedIndexChanged;
        
        // Create button panel for Add and Delete buttons
        FlowLayoutPanel buttonPanel = new FlowLayoutPanel();
        buttonPanel.Dock = DockStyle.Fill;
        buttonPanel.FlowDirection = FlowDirection.LeftToRight;
        buttonPanel.Margin = new Padding(0, 8, 0, 0);
        buttonPanel.Height = 30;
        
        // Create Add NPC button (only visible in DM Mode)
        Button addNPCButton = new Button();
        addNPCButton.Text = "Add NPC";
        addNPCButton.Height = 30;
        addNPCButton.Width = 80;
        addNPCButton.Margin = new Padding(0, 0, 5, 0);
        addNPCButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        addNPCButton.Tag = "AddNPCButton";
        addNPCButton.Click += AddNPCButton_Click;
        
        // Create Edit NPC button (only visible in DM Mode)
        Button editNPCButton = new Button();
        editNPCButton.Text = "Edit NPC";
        editNPCButton.Height = 30;
        editNPCButton.Width = 80;
        editNPCButton.Margin = new Padding(0, 0, 5, 0);
        editNPCButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        editNPCButton.Tag = "EditNPCButton";
        editNPCButton.Click += EditNPCButton_Click;
        
        // Create Delete NPC button (only visible in DM Mode)
        Button deleteNPCButton = new Button();
        deleteNPCButton.Text = "Delete NPC";
        deleteNPCButton.Height = 30;
        deleteNPCButton.Width = 90;
        deleteNPCButton.Margin = new Padding(0, 0, 0, 0);
        deleteNPCButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        deleteNPCButton.Tag = "DeleteNPCButton";
        deleteNPCButton.Click += DeleteNPCButton_Click;
        
        // Add buttons to button panel
        buttonPanel.Controls.Add(addNPCButton);
        buttonPanel.Controls.Add(editNPCButton);
        buttonPanel.Controls.Add(deleteNPCButton);
        
        // Add controls to left panel
        leftPanel.Controls.Add(npcsListView, 0, 0);
        leftPanel.Controls.Add(buttonPanel, 0, 1);
        
        // Details panel
        GroupBox detailsGroupBox = new GroupBox();
        detailsGroupBox.Text = "NPC Details";
        detailsGroupBox.Dock = DockStyle.Fill;
        detailsGroupBox.Padding = new Padding(10);
        
        TableLayoutPanel detailsLayout = new TableLayoutPanel();
        detailsLayout.Dock = DockStyle.Fill;
        detailsLayout.ColumnCount = 2;
        detailsLayout.RowCount = 9;
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Name
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Type
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Level
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // State
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Assignment
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Magic
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Traits
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F)); // Skills ListView (reduced to 50%)
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F)); // Bio section (new 50%)
        
        // Labels for details
        Label nameLabel = new Label { Text = "Name:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label nameValueLabel = new Label { Text = "", Tag = "NPCName", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label typeLabel = new Label { Text = "Type:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label typeValueLabel = new Label { Text = "", Tag = "NPCType", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label levelLabel = new Label { Text = "Level:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label levelValueLabel = new Label { Text = "", Tag = "NPCLevel", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label stateLabel = new Label { Text = "State:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label stateValueLabel = new Label { Text = "", Tag = "NPCState", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label assignmentLabel = new Label { Text = "Assignment:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label assignmentValueLabel = new Label { Text = "", Tag = "NPCAssignment", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label magicLabel = new Label { Text = "Magic:", Tag = "NPCMagicLabel", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5), Visible = false };
        Label magicValueLabel = new Label { Text = "", Tag = "NPCMagic", AutoSize = true, Margin = new Padding(0, 5, 0, 5), Visible = false };
        
        Label traitsLabel = new Label { Text = "Traits:", Tag = "NPCTraitsLabel", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5), Visible = false };
        Label traitsValueLabel = new Label { Text = "", Tag = "NPCTraits", AutoSize = true, Margin = new Padding(0, 5, 0, 5), Visible = false };
        
        Label skillsLabel = new Label { Text = "Skills:", TextAlign = ContentAlignment.TopRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        
        // Skills ListView
        ListView skillsListView = new ListView();
        skillsListView.Dock = DockStyle.Fill;
        skillsListView.View = View.Details;
        skillsListView.FullRowSelect = true;
        skillsListView.GridLines = true;
        skillsListView.Tag = "NPCSkillsListView";
        skillsListView.Margin = new Padding(0, 5, 0, 0);
        skillsListView.ColumnClick += SkillsListView_ColumnClick;
        
        // Add columns for skills
        skillsListView.Columns.Add("Skill", 100);
        skillsListView.Columns.Add("Level", 50);
        skillsListView.Columns.Add("XP", 80);
        
        // Dynamic column widths for skills (50%, 20%, 30%)
        void ResizeSkillsColumns(object s, EventArgs e)
        {
            int totalWidth = skillsListView.ClientSize.Width;
            skillsListView.Columns[0].Width = (int)(totalWidth * 0.50);
            skillsListView.Columns[1].Width = (int)(totalWidth * 0.20);
            skillsListView.Columns[2].Width = (int)(totalWidth * 0.30);
        }
        skillsListView.Resize += ResizeSkillsColumns;
        ResizeSkillsColumns(null, null);
        
        // Bio section
        Label bioLabel = new Label { Text = "Bio:", TextAlign = ContentAlignment.TopRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        
        // Bio panel to contain the TextBox and Edit button
        TableLayoutPanel bioPanel = new TableLayoutPanel();
        bioPanel.Dock = DockStyle.Fill;
        bioPanel.ColumnCount = 1;
        bioPanel.RowCount = 2;
        bioPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // TextBox
        bioPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Button
        bioPanel.Margin = new Padding(0, 5, 0, 0);
        
        // Bio TextBox (read-only display)
        TextBox bioTextBox = new TextBox();
        bioTextBox.Dock = DockStyle.Fill;
        bioTextBox.Multiline = true;
        bioTextBox.ScrollBars = ScrollBars.Vertical;
        bioTextBox.ReadOnly = true;
        bioTextBox.BackColor = SystemColors.Control;
        bioTextBox.Tag = "NPCBioTextBox";
        bioTextBox.Text = "";
        
        // Magic Healing button (shown for eligible Faith casters, see UpdateNPCDetails)
        Button magicHealingButton = new Button();
        magicHealingButton.Text = "Magic Healing";
        magicHealingButton.Width = 110;
        magicHealingButton.Height = 25;
        magicHealingButton.Tag = "MagicHealingButton";
        magicHealingButton.Margin = new Padding(0, 5, 5, 0);
        magicHealingButton.Visible = false;
        magicHealingButton.Click += MagicHealingButton_Click;

        // Edit Bio button (only visible in DM Mode)
        Button editBioButton = new Button();
        editBioButton.Text = "Edit Bio";
        editBioButton.Width = 80;
        editBioButton.Height = 25;
        editBioButton.Tag = "EditBioButton";
        editBioButton.Margin = new Padding(0, 5, 0, 0);
        editBioButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        editBioButton.Click += EditBioButton_Click;

        FlowLayoutPanel bioButtonPanel = new FlowLayoutPanel();
        bioButtonPanel.Dock = DockStyle.Fill;
        bioButtonPanel.FlowDirection = FlowDirection.RightToLeft;
        bioButtonPanel.WrapContents = false;
        bioButtonPanel.AutoSize = true;
        bioButtonPanel.Margin = new Padding(0);
        bioButtonPanel.Controls.Add(editBioButton);
        bioButtonPanel.Controls.Add(magicHealingButton);
        
        bioPanel.Controls.Add(bioTextBox, 0, 0);
        bioPanel.Controls.Add(bioButtonPanel, 0, 1);
        
        // Add to details layout
        detailsLayout.Controls.Add(nameLabel, 0, 0);
        detailsLayout.Controls.Add(nameValueLabel, 1, 0);
        detailsLayout.Controls.Add(typeLabel, 0, 1);
        detailsLayout.Controls.Add(typeValueLabel, 1, 1);
        detailsLayout.Controls.Add(levelLabel, 0, 2);
        detailsLayout.Controls.Add(levelValueLabel, 1, 2);
        detailsLayout.Controls.Add(stateLabel, 0, 3);
        detailsLayout.Controls.Add(stateValueLabel, 1, 3);
        detailsLayout.Controls.Add(assignmentLabel, 0, 4);
        detailsLayout.Controls.Add(assignmentValueLabel, 1, 4);
        detailsLayout.Controls.Add(magicLabel, 0, 5);
        detailsLayout.Controls.Add(magicValueLabel, 1, 5);
        detailsLayout.Controls.Add(traitsLabel, 0, 6);
        detailsLayout.Controls.Add(traitsValueLabel, 1, 6);
        detailsLayout.Controls.Add(skillsLabel, 0, 7);
        detailsLayout.Controls.Add(skillsListView, 1, 7);
        detailsLayout.Controls.Add(bioLabel, 0, 8);
        detailsLayout.Controls.Add(bioPanel, 1, 8);
        
        detailsGroupBox.Controls.Add(detailsLayout);
        
        // Add controls to layout
        layout.Controls.Add(leftPanel, 0, 0);
        layout.Controls.Add(detailsGroupBox, 1, 0);
        
        tab.Controls.Add(layout);
    }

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

    private void InitializeWeeklyReportTab(TabPage tab)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(10)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 55F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220F));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var weekLabel = new Label { Text = "Week:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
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
        resourcesList.Resize += (_, _) =>
        {
            if (resourcesList.Columns.Count >= 5)
                resourcesList.Columns[4].Width = Math.Max(120, resourcesList.ClientSize.Width - 345);
        };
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
        scheduleSplit.Controls.Add(finishedList, 0, 0);
        scheduleSplit.Controls.Add(upcomingList, 1, 0);
        scheduleBox.Controls.Add(scheduleSplit);
        leftSplit.Controls.Add(scheduleBox, 0, 2);

        layout.Controls.Add(leftSplit, 0, 1);

        var journalBox = new GroupBox { Text = "This turn's journal", Dock = DockStyle.Fill };
        var journalLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        journalLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        journalLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        journalLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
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

    private void InitializeMissionsTab(TabPage tab)
    {
        // To be implemented
        Label placeholder = new Label();
        placeholder.Text = "Missions tab content will be implemented here";
        placeholder.Dock = DockStyle.Fill;
        placeholder.TextAlign = ContentAlignment.MiddleCenter;
        tab.Controls.Add(placeholder);
    }

    private void InitializeTradeTab(TabPage tab)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(10)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 68F));

        var eventsBox = new GroupBox { Text = "Market events", Dock = DockStyle.Fill, Tag = "TradeEventsBox" };
        var eventsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            Tag = "TradeEventsLayout"
        };
        eventsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        eventsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, _gameStateService.DMMode ? 40F : 0F));
        var eventsList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            ShowItemToolTips = true,
            Tag = "TradeEventsList"
        };
        eventsList.Columns.Add("Event", 640);
        eventsList.Columns.Add("Weeks", 110);
        var manageEventsButton = new Button
        {
            Text = "Manage events",
            Dock = DockStyle.Fill,
            Tag = "ManageMarketEventsButton",
            Visible = _gameStateService.DMMode,
            Margin = new Padding(0, 4, 0, 0)
        };
        manageEventsButton.Click += (_, _) => ShowMarketEvents();
        eventsLayout.Controls.Add(eventsList, 0, 0);
        eventsLayout.Controls.Add(manageEventsButton, 0, 1);
        eventsBox.Controls.Add(eventsLayout);
        eventsBox.Resize += (_, _) =>
        {
            if (eventsList.Columns.Count >= 2)
                eventsList.Columns[0].Width = Math.Max(200, eventsList.ClientSize.Width - 80);
        };
        layout.Controls.Add(eventsBox, 0, 0);
        layout.SetColumnSpan(eventsBox, 2);

        var routesBox = new GroupBox { Text = "Established routes", Dock = DockStyle.Fill };
        var routesLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        routesLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        routesLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        var routeButtons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        routeButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        routeButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        var routesList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "TradeRoutesList"
        };
        routesList.Columns.Add("Name", 130);
        routesList.Columns.Add("Type", 70);
        routesList.Columns.Add("Distance", 70);
        routesList.Columns.Add("Status", 70);
        routesList.Columns.Add("Demand", 110);
        routesList.Columns.Add("Caravan", 140);
        routesList.Columns.Add("Send", 70);
        routesList.SelectedIndexChanged += TradeRoutesList_SelectedIndexChanged;
        routesList.MouseClick += TradeRoutesList_MouseClick;
        routesList.DoubleClick += (_, _) => SendCaravanForSelectedRoute();
        var sendButton = new Button
        {
            Text = "Send caravan",
            Dock = DockStyle.Fill,
            Tag = "SendCaravanButton",
            Enabled = false
        };
        sendButton.Click += (_, _) => SendCaravanForSelectedRoute();
        var editButton = new Button
        {
            Text = "Edit route",
            Dock = DockStyle.Fill,
            Tag = "EditTradeRouteButton",
            Visible = _gameStateService.DMMode,
            Enabled = false
        };
        editButton.Click += (_, _) => EditSelectedTradeRoute();
        routeButtons.Controls.Add(sendButton, 0, 0);
        routeButtons.Controls.Add(editButton, 1, 0);
        routesLayout.Controls.Add(routesList, 0, 0);
        routesLayout.Controls.Add(routeButtons, 0, 1);
        routesBox.Controls.Add(routesLayout);
        layout.Controls.Add(routesBox, 0, 1);

        var detailBox = new GroupBox { Text = "Route details", Dock = DockStyle.Fill };
        var detailLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        detailLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150F));
        detailLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72F));
        detailLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var routeSummary = new Label
        {
            Dock = DockStyle.Fill,
            Tag = "TradeRouteSummaryLabel",
            Padding = new Padding(4, 4, 4, 0),
            Text = "Select a route."
        };
        var caravanSummary = new Label
        {
            Dock = DockStyle.Fill,
            Tag = "TradeCaravanSummaryLabel",
            Padding = new Padding(4, 0, 4, 4),
            Text = "No caravan on this route."
        };
        var ratesList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Tag = "TradeRatesList"
        };
        ratesList.Columns.Add("Resource", 90);
        ratesList.Columns.Add("Buy", 60);
        ratesList.Columns.Add("Sell", 60);
        ratesList.Columns.Add("Can buy", 70);
        ratesList.Columns.Add("Available", 70);
        ratesList.Columns.Add("Notes", 160);
        detailLayout.Controls.Add(routeSummary, 0, 0);
        detailLayout.Controls.Add(caravanSummary, 0, 1);
        detailLayout.Controls.Add(ratesList, 0, 2);
        detailBox.Controls.Add(detailLayout);
        detailBox.Resize += (_, _) =>
        {
            if (ratesList.Columns.Count >= 6)
                ratesList.Columns[5].Width = Math.Max(80, ratesList.ClientSize.Width - 360);
        };

        layout.Controls.Add(detailBox, 1, 1);
        tab.Controls.Add(layout);
    }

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

    #endregion

    #region Event Handlers

    private void NewStrongholdItem_Click(object sender, EventArgs e)
    {
        // Show stronghold setup dialog
        using (var setupDialog = new StrongholdSetupDialog())
        {
            if (setupDialog.ShowDialog() == DialogResult.OK)
            {
                // Create new stronghold with the specified settings
                _gameStateService.CreateNewStronghold(
                    setupDialog.StrongholdName,
                    setupDialog.StrongholdLocation,
                    setupDialog.Buildings,
                    setupDialog.NPCs,
                    setupDialog.StartingResources
                );
            }
        }
    }

    private void NextTurnButton_Click(object sender, EventArgs e)
    {
        // Same kind of stop as the rationing warning: this press does not start the week.
        if (PresentDueDecisions())
            return;

        var confirm = MessageBox.Show(
            this,
            $"Advance to week {_stronghold.CurrentWeek + 1}?\n\nThis cannot be undone.",
            "Next Turn",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes)
            return;

        // Finish any project already at 0 weeks (dismissed dialog, food-block last turn, etc.)
        ResolveCompletedProjects();

        // Check for food shortage or starving NPCs before advancing
        if (CheckForFoodShortage() || CheckForStarvingNPCs())
        {
            ShowPreTurnDialog();
            return;
        }

        if (UpkeepService.HasAnyUpkeepShortfall(_stronghold))
        {
            ShowPayrollPreTurnDialog();
            return;
        }

        AdvanceWeekWithEvents();
    }

    private void AdvanceWeekWithEvents()
    {
        // Set before AdvanceWeek so the GameStateChanged refresh selects the new report.
        _openWeeklyReportAfterTurn = true;
        MaybeShowBankruptcyNotice();
        _gameStateService.BeginTurnJournalCapture();
        ResolveRaids();
        _gameStateService.AdvanceWeek();
        PresentPendingEvent();
        ResolveCompletedProjects();
        if (_tabControl != null && _tabControl.TabPages.Count > TabIndexWeeklyReport)
        {
            _tabControl.SelectedIndex = TabIndexWeeklyReport;
            // SelectedIndexChanged does not fire when already on this tab.
            RefreshWeeklyReportTab();
        }
    }

    /// <summary>Shows every decision whose wait is up. True when one was shown, so this press does not advance the week.</summary>
    private bool PresentDueDecisions()
    {
        bool shown = false;
        var seen = new HashSet<string>();
        while (true)
        {
            _stronghold.SyncPendingDecisions();
            var next = _stronghold.PendingDecisions
                .Where(p => !seen.Contains(p.Id) && DecisionDueThisTurn(p))
                .OrderBy(p => p.WeeksWaiting)
                .ThenBy(p => p.Id)
                .FirstOrDefault();
            if (next == null) break;
            seen.Add(next.Id);
            shown = true;
            PresentOnePending(next.Id, forceNow: true);
        }
        return shown;
    }

    private bool DecisionDueThisTurn(PendingStrongholdDecision pending)
    {
        var ev = EventCatalogService.GetInstance().Find(pending.EventId);
        ev?.Normalize();
        return ev != null && ev.DecisionDueThisTurn(pending.WeeksWaiting);
    }

    private void PresentPendingEvent()
    {
        var seen = new HashSet<string>();
        while (true)
        {
            _stronghold.SyncPendingDecisions();
            var next = _stronghold.PendingDecisions
                .Where(p => !seen.Contains(p.Id))
                .OrderBy(p => p.WeeksWaiting)
                .ThenBy(p => p.Id)
                .FirstOrDefault();
            if (next == null) break;
            seen.Add(next.Id);
            PresentOnePending(next.Id);
        }
    }

    private void PresentOnePending(string pendingId, bool forceNow = false)
    {
        _stronghold.SyncPendingDecisions();
        var pending = _stronghold.PendingDecisions.Find(p => p.Id == pendingId);
        if (pending == null) return;
        var ev = EventCatalogService.GetInstance().Find(pending.EventId);
        if (ev == null || ev.Choices.Count == 0)
        {
            _stronghold.PendingDecisions.Remove(pending);
            _stronghold.SyncPendingDecisions();
            return;
        }
        ev.Normalize();
        bool applyRules = true;
        while (true)
        {
            if (applyRules)
            {
                EventService.ApplyProgressRules(_stronghold, ev, pending);
                _gameStateService.NoteEventProgress(pending.Id);
            }
            applyRules = true;
            bool allowLater = !forceNow && ev.AllowLaterDecision && !ev.DecisionIsDue(pending.WeeksWaiting);
            var place = _gameStateService.SettlementForPending(pending.Id);
            string story = _gameStateService.StoryForPending(pending, ev, place);
            var choices = ev.Choices.Where(c => EventPlaces.ChoiceAvailable(_stronghold, c, pending.Progress, pending.Id)).ToList();
            using var dialog = new EventDecisionDialog(ev, story, choices, allowLater, pending.WeeksWaiting);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Choice == null)
                return;
            if (dialog.Choice.KeepsPending)
            {
                _gameStateService.ApplyPendingChoice(pending.Id, dialog.Choice);
                EventService.ApplyChoiceProgress(_stronghold, pending, dialog.Choice);
                applyRules = true;
                continue;
            }
            _gameStateService.ResolvePendingDecision(pending.Id, dialog.Choice.Id);
            return;
        }
    }

    private void OpenPendingFromJournal(string? entryId)
    {
        if (string.IsNullOrEmpty(entryId)) return;
        var entry = _stronghold.Journal?.Find(j => j.Id == entryId);
        if (entry == null) return;
        _stronghold.SyncPendingDecisions();
        PendingStrongholdDecision? pending = null;
        var related = entry.RelatedEntities?.FirstOrDefault(r => r.Type == EntityType.PendingDecision);
        if (related != null)
            pending = _stronghold.PendingDecisions.Find(p => p.Id == related.Id);
        if (pending == null && entry.Type == JournalEntryType.Event)
        {
            pending = _stronghold.PendingDecisions.FirstOrDefault(p =>
            {
                var ev = EventCatalogService.GetInstance().Find(p.EventId);
                return ev != null && entry.Title != null
                    && entry.Title.Contains(ev.Name, StringComparison.OrdinalIgnoreCase);
            });
        }
        if (pending == null) return;
        PresentOnePending(pending.Id);
    }

    /// <summary>
    /// When Next Turn proceeds and the stronghold is structurally insolvent
    /// (no cuttable payroll left; available gold &lt; Keep + Steward upkeep),
    /// show a bankruptcy notice. The flag and weekly abandonments are applied in AdvanceWeek.
    /// </summary>
    private void MaybeShowBankruptcyNotice()
    {
        if (!UpkeepService.IsStructurallyBankrupt(_stronghold))
            return;

        int unavoidable = UpkeepService.GetUnavoidableGoldUpkeep(_stronghold);
        int available = UpkeepService.GetGoldAvailable(_stronghold);
        bool already = _stronghold.IsBankrupt;

        MessageBox.Show(
            this,
            (already
                ? "The stronghold remains BANKRUPT.\n\n"
                : "BANKRUPTCY\n\n") +
            $"Unavoidable upkeep (Keep + Steward): {unavoidable} gold/week\n" +
            $"Available gold (coffers + production): {available}\n\n" +
            "While bankrupt, one inhabitant abandons the stronghold each week " +
            "(in addition to any abandonments from hunger or other causes).\n\n" +
            "Recover by filling the coffers or raising income above unavoidable upkeep.",
            already ? "Bankruptcy Continues" : "Bankruptcy",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void ResolveRaids()
    {
        foreach (var faction in _gameStateService.DrawWeeklyRaids())
        {
            var party = CombatService.CreateDetectedParty(_stronghold, faction);
            ShowRaid(party);
        }
    }

    private void ShowRaid(RaidingParty party)
    {
        _gameStateService.NoteIncomingRaid(party);
        using var dialog = new RaidEventDialog(_stronghold, party, _gameStateService);
        dialog.ShowDialog(this);
        _gameStateService.RecordRaid(dialog.Battle);
    }

    private void TriggerRaidItem_Click(object? sender, EventArgs e)
    {
        _stronghold.EnsureCombatDefaults();
        if (_stronghold.EnemyFactions.Count == 0)
        {
            MessageBox.Show("No enemy factions exist. Add one in Tools > Enemy Factions.",
                "Trigger Raid", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var picker = new TriggerRaidDialog(_stronghold);
        if (picker.ShowDialog(this) != DialogResult.OK || picker.Party == null)
            return;
        ShowRaid(picker.Party);
    }

    private void ShowStandingAdjustments()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new StandingAdjustmentsDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void ShowDmMorale()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new DmMoraleDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void ShowMarketEvents()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new DmMarketEventsDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void ShowEventDataEditor()
    {
        if (!_gameStateService.DMMode) return;
        using var editor = new EventDataEditor(_stronghold);
        editor.ShowDialog(this);
    }

    private void ShowStrongholdEvents()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new StrongholdEventsDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void CustomJournalEntryItem_Click(object? sender, EventArgs e)
    {
        if (!_gameStateService.DMMode) return;

        using var dialog = new CustomJournalEntryDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var entry = _gameStateService.AddCustomJournalEntry(
            dialog.EntryTitle,
            dialog.EntryDescription,
            dialog.EntryImportance);

        MessageBox.Show(this,
            $"Journal entry recorded for Week {_stronghold.CurrentWeek}.",
            "Custom Journal Entry",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);

        if (_tabControl != null && _tabControl.TabPages.Count > 0)
            RefreshAllTabs();
        ShowJournalEntry(entry.Id);
    }

    private void ResolveCompletedProjects()
    {
        var pending = _gameStateService.DrainPendingProjectCompletions();
        foreach (var (building, project) in pending)
        {
            using var dialog = new ProjectCompletionDialog(building, project, _stronghold, _gameStateService);
            dialog.ShowDialog(this);
        }
        if (pending.Count > 0)
            _gameStateService.OnGameStateChanged();
    }

    private void SaveButton_Click(object sender, EventArgs e)
    {
        // Show save file dialog
        SaveFileDialog saveFileDialog = new SaveFileDialog();
        saveFileDialog.Filter = "Stronghold Save Files (*.stronghold)|*.stronghold|All Files (*.*)|*.*";
        saveFileDialog.Title = "Save Stronghold";
        saveFileDialog.DefaultExt = "stronghold";
        
        if (saveFileDialog.ShowDialog() == DialogResult.OK)
        {
            _gameStateService.SaveGame(saveFileDialog.FileName);
        }
    }

    private void LoadButton_Click(object sender, EventArgs e)
    {
        // Show open file dialog
        OpenFileDialog openFileDialog = new OpenFileDialog();
        openFileDialog.Filter = "Stronghold Save Files (*.stronghold)|*.stronghold|All Files (*.*)|*.*";
        openFileDialog.Title = "Load Stronghold";
        
        if (openFileDialog.ShowDialog() == DialogResult.OK)
        {
            _gameStateService.LoadGame(openFileDialog.FileName);
        }
    }

    private void GameStateService_GameStateChanged(object sender, EventArgs e)
    {
        // Update UI when game state changes
        UpdateStatusBar();
        RefreshAllTabs();
    }

    private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
    {
        // Refresh the selected tab when switching tabs
        RefreshSelectedTab();
    }

    private void UpdateStatusBar()
    {
        _weekLabel.Text = $"Week: {_stronghold.CurrentWeek}";
        _yearLabel.Text = $"Year: {_stronghold.YearsSinceFoundation}";
        _seasonLabel.Text = $"Season: {_stronghold.CurrentSeason}";
        _goldLabel.Text = $"Gold: {_stronghold.Treasury}";
    }

    private void RefreshAllTabs()
    {
        _stronghold.EnsureCombatDefaults();
        // Refresh each surface independently so one null-ref cannot skip Resources/rates UI.
        TryRefreshTab(RefreshDashboardTab);
        TryRefreshTab(RefreshBuildingsTab);
        TryRefreshTab(RefreshNPCsTab);
        TryRefreshTab(RefreshResourcesTab);
        TryRefreshTab(RefreshTradeTab);
        TryRefreshTab(RefreshJournalTab);
        TryRefreshTab(RefreshWeeklyReportTab);
        TryRefreshTab(RefreshMissionsTab);
    }

    private static void TryRefreshTab(Action refresh)
    {
        try
        {
            refresh();
        }
        catch (Exception)
        {
            // Keep other tabs updating; avoid modal error spam during layoff refresh.
        }
    }

    private void RefreshSelectedTab()
    {
        if (_tabControl == null || _stronghold == null) return;
        _stronghold.EnsureCombatDefaults();

        switch (_tabControl.SelectedIndex)
        {
            case 0: // Dashboard
                RefreshDashboardTab();
                break;
            case 1: // Buildings
                RefreshBuildingsTab();
                break;
            case 2: // NPCs
                RefreshNPCsTab();
                break;
            case 3: // Resources
                RefreshResourcesTab();
                break;
            case 4: // Trade
                RefreshTradeTab();
                break;
            case TabIndexJournal:
                RefreshJournalTab();
                break;
            case TabIndexWeeklyReport:
                RefreshWeeklyReportTab();
                break;
            case TabIndexMissions:
                RefreshMissionsTab();
                break;
        }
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
            if (moraleLabel != null)
            {
                var moraleStatus = _gameStateService.GetMoraleStatus();
                moraleLabel.Text = $"{_stronghold.CurrentMorale}/100 ({moraleStatus})";
                
                // Color coding based on morale level
                moraleLabel.ForeColor = moraleStatus switch
                {
                    MoraleStatus.Excellent => Color.DarkGreen,
                    MoraleStatus.Good => Color.Green,
                    MoraleStatus.Fair => Color.Black,
                    MoraleStatus.Poor => Color.Orange,
                    MoraleStatus.Critical => Color.Red,
                    _ => Color.Black
                };
            }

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
            var rationingButton = FindControl<Button>(strongholdInfoPanel, "RationingButton");
            if (rationingButton != null)
                UpdateRationingButtonState(rationingButton);
            var payrollButton = FindControl<Button>(strongholdInfoPanel, "PayrollButton");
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

    private void RefreshNPCsTab()
    {
        // Store selected NPC ID (if any)
        string selectedNpcId = null;
        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView != null && npcsListView.SelectedItems.Count > 0)
        {
            selectedNpcId = npcsListView.SelectedItems[0].Tag as string;
        }

        // Refresh the ListView
        if (npcsListView != null)
        {
            npcsListView.Items.Clear();
            foreach (var npc in _stronghold.NPCs)
                npcsListView.Items.Add(CreateNpcListItem(npc));

            // Restore selected NPC if it still exists
            if (selectedNpcId != null)
            {
                foreach (ListViewItem item in npcsListView.Items)
                {
                    if ((string)item.Tag == selectedNpcId)
                    {
                        item.Selected = true;
                        item.Focused = true;
                        npcsListView.Select();
                        npcsListView.EnsureVisible(item.Index);
                        break;
                    }
                }
            }
            // Or select newly created NPC if applicable
            else if (_lastCreatedNpcId != null)
            {
                foreach (ListViewItem item in npcsListView.Items)
                {
                    if ((string)item.Tag == _lastCreatedNpcId)
                    {
                        item.Selected = true;
                        item.Focused = true;
                        npcsListView.Select();
                        npcsListView.EnsureVisible(item.Index);
                        break;
                    }
                }
                _lastCreatedNpcId = null;
            }
        }
    }

    private static ListViewItem CreateNpcListItem(NPC npc)
    {
        var item = new ListViewItem(FormatNpcNameWithSymbols(npc));
        item.SubItems.Add(npc.Type.ToString());
        item.SubItems.Add(npc.Level.ToString());
        item.SubItems.Add(npc.Assignment.Type == AssignmentType.Unassigned ? "Unassigned" : npc.Assignment.TargetName);
        item.SubItems.Add(FormatNpcStatusSymbols(npc));
        item.Tag = npc.Id;
        return item;
    }

    private static string FormatNpcNameWithSymbols(NPC npc)
    {
        string name = npc.Name ?? string.Empty;
        if (npc.Hero)
            name += " ★";
        if (npc.Spellcaster)
            name += " ✦";
        return name;
    }

    private static string FormatNpcStatusSymbols(NPC npc)
    {
        if (npc?.States == null || npc.States.Count == 0)
            return string.Empty;

        var parts = new List<string>();
        if (npc.States.Any(s => s.Type == NPCStateType.GravelyInjured))
            parts.Add("✝"); // gravely wounded
        if (npc.States.Any(s => s.Type == NPCStateType.LightlyInjured))
            parts.Add("✚"); // lightly wounded
        if (npc.States.Any(s => s.Type == NPCStateType.Sick))
            parts.Add("☠"); // sick
        return string.Join(" ", parts);
    }

    private void RefreshResourcesTab()
    {
        var resourcesListView = FindControl<ListView>(_tabControl.TabPages[3], "ResourcesListView");
        if (resourcesListView == null) return;

        // Store selected resource
        Resource selectedResource = null;
        if (resourcesListView.SelectedItems.Count > 0)
        {
            selectedResource = (Resource)resourcesListView.SelectedItems[0].Tag;
        }

        // Note: Production/consumption calculations are updated automatically when game state changes

        // Refresh list with updated data
        resourcesListView.Items.Clear();
        foreach (var resource in _stronghold.Resources)
        {
            var item = new ListViewItem(resource.Type.ToString());
            item.SubItems.Add(resource.Amount.ToString());
            
            // Color-code the net change
            string netChangeText = $"{(resource.NetWeeklyChange >= 0 ? "+" : "")}{resource.NetWeeklyChange}";
            item.SubItems.Add(netChangeText);
            item.SubItems.Add($"+{resource.WeeklyProduction}");
            item.SubItems.Add($"-{resource.WeeklyConsumption}");
            
            // Set color based on net change for the entire row
            if (resource.NetWeeklyChange > 0)
                item.ForeColor = Color.DarkGreen;
            else if (resource.NetWeeklyChange < 0)
                item.ForeColor = Color.DarkRed;
            else
                item.ForeColor = Color.Black;
            
            // Add color to specific sub-items
            item.SubItems[3].ForeColor = Color.Green; // Production in green
            item.SubItems[4].ForeColor = Color.Red; // Consumption in red
            
            item.Tag = resource;
            resourcesListView.Items.Add(item);

            // Restore selection if this was the previously selected resource
            if (selectedResource != null && resource.Type == selectedResource.Type)
            {
                item.Selected = true;
                resourcesListView.EnsureVisible(item.Index);
                // Manually trigger the selection changed event to update details
                ResourcesListView_SelectedIndexChanged(resourcesListView, EventArgs.Empty);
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

                int projected = GetOutlookAmount(selectedReport, change.ResourceType, isLatest);
                int projectedNet = projected - current;

                string netText = netChange > 0 ? $"+{netChange}" : netChange.ToString();
                string projectedNetText = projectedNet > 0 ? $"+{projectedNet}" : projectedNet.ToString();

                var item = new ListViewItem(change.ResourceType.ToString());
                item.UseItemStyleForSubItems = false;
                item.SubItems.Add(current.ToString());
                item.SubItems.Add(lastTurn.ToString());
                item.SubItems.Add(netText);
                item.SubItems.Add($"{projected} ({projectedNetText})");
                item.Tag = change.ResourceType;

                item.SubItems[1].Font = _weeklyReportBoldFont;
                item.SubItems[3].ForeColor = netChange > 0 ? Color.DarkGreen
                    : netChange < 0 ? Color.DarkRed
                    : Color.Black;
                item.SubItems[4].ForeColor = GetProjectedResourceColor(current, projected);

                resourcesList.Items.Add(item);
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

    private int GetOutlookAmount(WeeklyReport report, ResourceType type, bool isLatest)
    {
        if (isLatest)
        {
            var resource = _stronghold.Resources.Find(r => r.Type == type);
            if (resource == null) return 0;
            return Math.Max(0, resource.Amount + resource.WeeklyProduction - resource.WeeklyConsumption);
        }

        var saved = report.SavedOutlook?.Find(o => o.ResourceType == type);
        return saved?.ProjectedAmount ?? 0;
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

    private static Color GetProjectedResourceColor(int current, int projected)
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

    private void RefreshMissionsTab()
    {
        if (_tabControl.TabPages.Count <= TabIndexMissions) return;
        var missionsListView = FindControl<ListView>(_tabControl.TabPages[TabIndexMissions], "MissionsListView");
        if (missionsListView == null) return;

        missionsListView.Items.Clear();
        foreach (var mission in _stronghold.ActiveMissions)
        {
            ListViewItem item = new ListViewItem(mission.Name);
            item.SubItems.Add(mission.Status.ToString());
            item.SubItems.Add($"{mission.WeeksRemaining} weeks");
            item.Tag = mission;
            missionsListView.Items.Add(item);
        }
    }

    private void RefreshTradeTab()
    {
        if (_tabControl.TabPages.Count < 5) return;
        var tradeTab = _tabControl.TabPages[4];
        var routesList = FindControl<ListView>(tradeTab, "TradeRoutesList");
        var eventsList = FindControl<ListView>(tradeTab, "TradeEventsList");
        if (routesList == null) return;

        string? selectedId = routesList.SelectedItems.Count > 0 ? routesList.SelectedItems[0].Tag as string : null;
        routesList.Items.Clear();
        _stronghold.TradeRoutes ??= new List<TradeRoute>();
        foreach (var route in _stronghold.TradeRoutes)
        {
            string caravan = "—";
            if (route.IsOccupied)
            {
                var building = _stronghold.Buildings.Find(b => b.CurrentProject?.Id == route.ActiveMissionProjectId);
                caravan = building?.CurrentProject != null
                    ? $"{building.CurrentProject.TimeRemaining}w · {ProjectResolutionService.FormatCosts(building.CurrentProject.CargoOut)}"
                    : "in transit";
            }
            var item = new ListViewItem(route.Name);
            item.SubItems.Add(route.SettlementType.ToString());
            item.SubItems.Add($"{route.DistanceWeeks}w");
            item.SubItems.Add(route.Status == TradeRouteStatus.Open && route.HoldMarket
                ? "Open · held"
                : route.Status.ToString());
            item.SubItems.Add(TradeService.FormatDemand(route, _stronghold));
            item.SubItems.Add(caravan);
            bool canSend = TradeService.CanSendCaravan(route, _stronghold);
            item.UseItemStyleForSubItems = false;
            var sendCell = item.SubItems.Add(canSend ? "Send" : "—");
            if (canSend)
                sendCell.ForeColor = Color.RoyalBlue;
            item.Tag = route.Id;
            if (route.Status == TradeRouteStatus.Closed) item.ForeColor = Color.Gray;
            else if (TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine))
                item.ForeColor = Color.DimGray;
            routesList.Items.Add(item);
            if (selectedId == route.Id) item.Selected = true;
        }

        if (eventsList != null)
        {
            eventsList.Items.Clear();
            _stronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
            foreach (var ev in _stronghold.TradeMarketEvents)
            {
                var item = new ListViewItem(ev.Summary);
                item.SubItems.Add(ev.DurationText);
                item.ToolTipText = string.IsNullOrWhiteSpace(ev.Notes) ? ev.Summary : ev.Notes;
                eventsList.Items.Add(item);
            }
            if (eventsList.Items.Count == 0)
                eventsList.Items.Add(new ListViewItem("No notable market events"));
        }

        if (routesList.SelectedItems.Count == 0 && routesList.Items.Count > 0)
            routesList.Items[0].Selected = true;
        else
            ShowSelectedTradeRoute();
    }

    private void TradeRoutesList_SelectedIndexChanged(object? sender, EventArgs e)
    {
        ShowSelectedTradeRoute();
    }

    private void TradeRoutesList_MouseClick(object? sender, MouseEventArgs e)
    {
        var list = sender as ListView;
        if (list == null) return;
        var hit = list.HitTest(e.Location);
        if (hit.Item == null || hit.SubItem == null) return;
        if (hit.Item.SubItems.IndexOf(hit.SubItem) != 6) return;
        OpenTradeMissionForRoute(hit.Item.Tag as string);
    }

    private void SendCaravanForSelectedRoute()
    {
        var tradeTab = _tabControl.TabPages[4];
        var routesList = FindControl<ListView>(tradeTab, "TradeRoutesList");
        if (routesList == null || routesList.SelectedItems.Count == 0) return;
        OpenTradeMissionForRoute(routesList.SelectedItems[0].Tag as string);
    }

    private void EditSelectedTradeRoute()
    {
        if (!_gameStateService.DMMode) return;
        var tradeTab = _tabControl.TabPages[4];
        var routesList = FindControl<ListView>(tradeTab, "TradeRoutesList");
        if (routesList == null || routesList.SelectedItems.Count == 0) return;
        var routeId = routesList.SelectedItems[0].Tag as string;
        var route = _stronghold.TradeRoutes.Find(r => r.Id == routeId);
        if (route == null) return;

        using var dialog = new DmTradeRouteDialog(route, _stronghold);
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        if (dialog.CreatedEvent != null)
            _gameStateService.RecordTradeMarketEvent(dialog.CreatedEvent, notify: false);

        _gameStateService.OnGameStateChanged();
    }

    private void TradeOfficeRoutesList_DoubleClick(object? sender, EventArgs e)
    {
        var list = sender as ListView;
        if (list == null || list.SelectedItems.Count == 0) return;
        OpenTradeMissionForRoute(list.SelectedItems[0].Tag as string);
    }

    private void OpenTradeMissionForRoute(string? routeId)
    {
        if (string.IsNullOrEmpty(routeId)) return;

        var route = _stronghold.TradeRoutes.Find(r => r.Id == routeId);
        if (route != null && route.IsOccupied)
        {
            MessageBox.Show("A caravan is already on this route.", "Trade Mission",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var offices = _stronghold.Buildings
            .Where(b => b.TypeName == "TradeOffice" && b.ConstructionStatus == BuildingStatus.Complete)
            .ToList();
        if (offices.Count == 0)
        {
            bool hasOffice = _stronghold.Buildings.Any(b => b.TypeName == "TradeOffice");
            MessageBox.Show(
                hasOffice
                    ? "The Trade Office must be intact before a new caravan can leave. A caravan already on the road will still return."
                    : "Build a Trade Office before sending a caravan.",
                "Trade Mission",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Building? office = null;
        if (!string.IsNullOrEmpty(_selectedBuildingId))
        {
            var selected = _stronghold.Buildings.Find(b => b.Id == _selectedBuildingId);
            if (selected != null && offices.Contains(selected) && selected.CurrentProject == null)
                office = selected;
        }
        office ??= offices.FirstOrDefault(b => b.CurrentProject == null && b.AssignedWorkers.Count > 0)
            ?? offices.FirstOrDefault(b => b.CurrentProject == null);
        if (office == null)
        {
            MessageBox.Show("The Trade Office is already running a project.", "Trade Mission",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        OpenAvailableProjectsDialog(
            preselectProjectName: "Trade Mission",
            preselectRouteId: routeId,
            checkFirstWorker: true,
            building: office);
    }

    private void ShowSelectedTradeRoute()
    {
        var tradeTab = _tabControl.TabPages[4];
        var routesList = FindControl<ListView>(tradeTab, "TradeRoutesList");
        var ratesList = FindControl<ListView>(tradeTab, "TradeRatesList");
        var routeSummary = FindControl<Label>(tradeTab, "TradeRouteSummaryLabel");
        var caravanSummary = FindControl<Label>(tradeTab, "TradeCaravanSummaryLabel");
        if (routesList == null || ratesList == null) return;
        ratesList.Items.Clear();
        if (routeSummary != null)
            routeSummary.Text = "Select a route.";
        if (caravanSummary != null)
            caravanSummary.Text = "No caravan on this route.";
        var sendButton = FindControl<Button>(tradeTab, "SendCaravanButton");
        if (sendButton != null)
            sendButton.Enabled = false;
        var editButton = FindControl<Button>(tradeTab, "EditTradeRouteButton");
        if (editButton != null)
            editButton.Enabled = false;
        if (routesList.SelectedItems.Count == 0) return;
        var route = _stronghold.TradeRoutes.Find(r => r.Id == (string)routesList.SelectedItems[0].Tag);
        if (route == null) return;
        TradeService.EnsureRouteStock(route);
        if (sendButton != null)
            sendButton.Enabled = TradeService.CanSendCaravan(route, _stronghold);
        if (editButton != null)
            editButton.Enabled = true;

        if (routeSummary != null)
        {
            string specialty = route.Specialty.Count == 0 ? "—" : string.Join(", ", route.Specialty);
            string demand = TradeService.FormatDemand(route, _stronghold);
            string founded = $"Founded: {route.FoundingQuality}";
            if (route.EstablishedWeek > 0)
                founded += $"  ·  Week {route.EstablishedWeek}, Year {route.EstablishedYear}";
            var dest = TradeDestinationService.GetInstance().GetById(route.DestinationId);
            string notes = !string.IsNullOrWhiteSpace(route.Notes)
                ? route.Notes.Trim()
                : (dest?.Notes ?? "").Trim();
            if (!string.IsNullOrEmpty(notes))
                notes = "\n" + notes;
            string extra = "";
            if (TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine))
                extra += "  ·  Quarantine";
            else if (TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Bandits))
                extra += "  ·  Bandits on the road";
            routeSummary.Text =
                $"{route.Name}  ·  {route.SettlementType}  ·  {route.DistanceWeeks} week trip  ·  {route.Status}{extra}\n" +
                $"{founded}\n" +
                $"Specialty (cheap to buy): {specialty}\n" +
                $"Demand (pays well for what you send): {demand}" +
                notes;
        }

        if (caravanSummary != null && !route.IsOccupied)
        {
            if (TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine))
                caravanSummary.Text = "Quarantine: no new caravans until it lifts.";
            else if (TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Bandits))
                caravanSummary.Text = "Bandits on the road. Caravans are more likely to lose cargo.";
        }

        if (caravanSummary != null && route.IsOccupied)
        {
            var host = _stronghold.Buildings.Find(b => b.CurrentProject?.Id == route.ActiveMissionProjectId);
            var project = host?.CurrentProject;
            if (project != null)
            {
                caravanSummary.Text =
                    $"{project.TimeRemaining} weeks remaining.\n" +
                    $"Sent: {ProjectResolutionService.FormatCosts(project.CargoOut)}\n" +
                    $"Expected return: {ProjectResolutionService.FormatCosts(project.ExpectedReturn)}";
            }
            else
            {
                caravanSummary.Text = "Caravan in transit.";
            }
        }

        foreach (var rate in route.Rates.OrderBy(r => r.ResourceType))
        {
            var notes = new List<string>();
            if (rate.ResourceType != ResourceType.Gold)
            {
                if (TradeService.HasDemand(route, rate.ResourceType, _stronghold)) notes.Add("Demand");
                if (route.Specialty.Contains(rate.ResourceType)) notes.Add("Specialty");
                if (!rate.CanBuy) notes.Add("Not sold here");
                else if (rate.Available <= 0) notes.Add("Sold out");
            }
            var item = new ListViewItem(rate.ResourceType.ToString());
            item.SubItems.Add(rate.ResourceType == ResourceType.Gold ? "1.00" : rate.BuyRate.ToString("0.00"));
            item.SubItems.Add(rate.ResourceType == ResourceType.Gold
                ? "1.00"
                : (rate.CanBuy ? rate.SellRate.ToString("0.00") : "—"));
            item.SubItems.Add(rate.CanBuy || rate.ResourceType == ResourceType.Gold ? "Yes" : "No");
            item.SubItems.Add(rate.CanBuy || rate.ResourceType == ResourceType.Gold ? rate.Available.ToString() : "—");
            item.SubItems.Add(rate.ResourceType == ResourceType.Gold || notes.Count == 0 ? "—" : string.Join(", ", notes));
            ratesList.Items.Add(item);
        }
    }

    #region NPCs Tab Event Handlers

    private void NPCsListView_SelectedIndexChanged(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count > 0)
        {
            string npcId = (string)listView.SelectedItems[0].Tag;
            NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
            if (selectedNpc != null)
            {
                UpdateNPCDetails(selectedNpc);
            }
        }
    }

    private void UpdateNPCDetails(NPC npc)
    {
        if (npc == null) return;

        // Find the existing controls and update them
        var nameValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCName");
        var typeValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCType");
        var levelValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCLevel");
        var stateValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCState");
        var assignmentValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCAssignment");
        var skillsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCSkillsListView");
        var bioTextBox = FindControl<TextBox>(_tabControl.TabPages[2], "NPCBioTextBox");

        // Update basic info
        if (nameValueLabel != null) nameValueLabel.Text = npc.Hero ? $"{npc.Name}  (Hero)" : npc.Name;
        if (typeValueLabel != null) typeValueLabel.Text = npc.Type.ToString();
        if (levelValueLabel != null) levelValueLabel.Text = npc.Level.ToString();

        // Update state - show health status and hunger status
        if (stateValueLabel != null)
        {
            var stateTexts = new List<string>();
            
            // Add health states
            if (npc.States != null && npc.States.Any())
            {
                stateTexts.AddRange(npc.States.Select(s => s.Type.ToString()));
            }
            
            // Add hunger status
            if (npc.HungerState != HungerStatus.WellFed)
            {
                string hungerText = npc.HungerState.ToString();
                if (npc.StarvationProgress > 0)
                {
                    hungerText += $" ({npc.StarvationProgress})";
                }
                stateTexts.Add(hungerText);
            }
            
            if (stateTexts.Any())
            {
                stateValueLabel.Text = string.Join(", ", stateTexts);
                
                // Set color based on most severe condition
                if (npc.HungerState == HungerStatus.Starving || 
                    (npc.States?.Any(s => s.Type.ToString().Contains("Gravely") || s.Type.ToString().Contains("Grave")) ?? false))
                    stateValueLabel.ForeColor = Color.Red;
                else if (npc.HungerState == HungerStatus.Hungry || 
                        (npc.States?.Any(s => s.Type.ToString().Contains("Injured") || s.Type.ToString().Contains("Sick")) ?? false))
                    stateValueLabel.ForeColor = Color.Orange;
                else
                    stateValueLabel.ForeColor = Color.Black;
            }
            else
            {
                stateValueLabel.Text = "Healthy";
                stateValueLabel.ForeColor = Color.Green;
            }
        }

        // Update assignment
        if (assignmentValueLabel != null)
        {
            assignmentValueLabel.Text = npc.Assignment.Type == AssignmentType.Unassigned 
                ? "Unassigned" 
                : $"{npc.Assignment.Type}: {npc.Assignment.TargetName}";
        }

        // Update skills ListView - only show skills with XP > 0
        if (skillsListView != null)
        {
            skillsListView.Items.Clear();
            
            var skillsWithXP = npc.Skills.Where(s => s.Experience > 0 || s.Level > 0).ToList();
            
            if (skillsWithXP.Any())
            {
                foreach (var skill in skillsWithXP)
                {
                    var item = new ListViewItem(skill.Name);
                    int requiredXP = (skill.Level + 1) * 100;
                    item.SubItems.Add(skill.Level.ToString());
                    item.SubItems.Add($"{skill.Experience}/{requiredXP}");
                    item.Tag = skill; // Store the skill object for sorting
                    skillsListView.Items.Add(item);
                }
                
                // Apply sorting (default is by Level descending)
                skillsListView.ListViewItemSorter = new SkillsListViewSorter(_skillsSortedColumn, _skillsSortOrder);
                skillsListView.Sort();
            }
            else
            {
                // Show a placeholder if no skills with XP
                var noSkillsItem = new ListViewItem("No skills learned");
                noSkillsItem.SubItems.Add("");
                noSkillsItem.SubItems.Add("");
                noSkillsItem.ForeColor = Color.Gray;
                skillsListView.Items.Add(noSkillsItem);
            }
        }

        // Update bio display
        if (bioTextBox != null)
        {
            bioTextBox.Text = npc.Bio?.Text ?? "";
        }

        UpdateNPCMagicRow(npc);
        UpdateNPCTraitsRow(npc);
    }

    // Traits are rare, so the row stays hidden entirely for the ordinary majority.
    private void UpdateNPCTraitsRow(NPC npc)
    {
        var traitsLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCTraitsLabel");
        var traitsValue = FindControl<Label>(_tabControl.TabPages[2], "NPCTraits");

        bool hasTraits = npc != null && npc.Traits != null && npc.Traits.Count > 0;

        if (traitsLabel != null) traitsLabel.Visible = hasTraits;
        if (traitsValue != null)
        {
            traitsValue.Visible = hasTraits;
            traitsValue.Text = hasTraits
                ? string.Join(", ", npc!.Traits.Select(t => t.Type.ToString()))
                : string.Empty;
            if (hasTraits)
            {
                _npcDetailsTooltip.SetToolTip(traitsValue,
                    string.Join(Environment.NewLine, npc!.Traits.Select(t => $"{t.Type}: {t.GetDescription()}")));
            }
        }
    }

    // Spellcaster row and the Magic Healing button. Rule-driven rather than DM-gated,
    // so it is refreshed here instead of in UpdateDMButtonVisibility.
    private void UpdateNPCMagicRow(NPC npc)
    {
        var magicLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCMagicLabel");
        var magicValue = FindControl<Label>(_tabControl.TabPages[2], "NPCMagic");
        var healButton = FindControl<Button>(_tabControl.TabPages[2], "MagicHealingButton");

        bool isCaster = npc != null && npc.Spellcaster;

        if (magicLabel != null) magicLabel.Visible = isCaster;
        if (magicValue != null)
        {
            magicValue.Visible = isCaster;
            if (isCaster)
            {
                var parts = new List<string>();
                if (npc.FaithLevel > 0)
                    parts.Add($"Faith {npc.FaithLevel} ({npc.HealPointsRemaining}/{npc.FaithLevel} heal points)");
                if (npc.ArcanaLevel > 0)
                    parts.Add($"Arcana {npc.ArcanaLevel} ({npc.SpellPointsRemaining}/{npc.ArcanaLevel} spell points)");
                if (npc.MagicAssist)
                    parts.Add("Magic Assist");
                magicValue.Text = parts.Count > 0
                    ? string.Join(", ", parts)
                    : "Spellcaster (no Faith or Arcana yet)";
            }
        }

        if (healButton != null)
        {
            bool canHeal = npc != null && MagicService.IsEligibleHealer(npc, _stronghold);
            healButton.Visible = canHeal;
            healButton.Enabled = canHeal && npc.HealPointsRemaining > 0;
        }
    }

    private void MagicHealingButton_Click(object sender, EventArgs e)
    {
        var listView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (listView == null || listView.SelectedItems.Count == 0) return;

        string npcId = (string)listView.SelectedItems[0].Tag;
        var healer = _stronghold.NPCs.Find(n => n.Id == npcId);
        if (healer == null || !MagicService.IsEligibleHealer(healer, _stronghold)) return;

        using (var dialog = new MagicHealingDialog(_stronghold, healer, raidMode: false))
        {
            dialog.ShowDialog(this);
            if (dialog.AnyHealingDone)
            {
                _gameStateService.OnGameStateChanged();
                RefreshNPCsTab();
            }
        }

        UpdateNPCDetails(healer);
    }

    private void UpdateDMButtonVisibility()
    {
        // NPCs tab buttons
        var editBioButton = FindControl<Button>(_tabControl.TabPages[2], "EditBioButton");
        if (editBioButton != null)
        {
            editBioButton.Visible = _gameStateService.DMMode;
        }
        
        var addNPCButton = FindControl<Button>(_tabControl.TabPages[2], "AddNPCButton");
        if (addNPCButton != null)
        {
            addNPCButton.Visible = _gameStateService.DMMode;
        }
        
        var editNPCButton = FindControl<Button>(_tabControl.TabPages[2], "EditNPCButton");
        if (editNPCButton != null)
        {
            editNPCButton.Visible = _gameStateService.DMMode;
        }
        
        var deleteNPCButton = FindControl<Button>(_tabControl.TabPages[2], "DeleteNPCButton");
        if (deleteNPCButton != null)
        {
            deleteNPCButton.Visible = _gameStateService.DMMode;
        }
        
        // Resources tab button
        var adjustResourceButton = FindControl<Button>(_tabControl.TabPages[3], "AdjustResourceButton");
        if (adjustResourceButton != null)
        {
            adjustResourceButton.Visible = _gameStateService.DMMode;
        }

        var addCustomJournalButton = FindControl<Button>(_tabControl.TabPages[TabIndexJournal], "AddCustomJournalButton");
        if (addCustomJournalButton != null)
            addCustomJournalButton.Visible = _gameStateService.DMMode;

        var editTradeRouteButton = FindControl<Button>(_tabControl.TabPages[4], "EditTradeRouteButton");
        if (editTradeRouteButton != null)
        {
            editTradeRouteButton.Visible = _gameStateService.DMMode;
        }

        var standingButton = FindControl<Button>(_tabControl.TabPages[3], "StandingAdjustmentsButton");
        if (standingButton != null)
            standingButton.Visible = _gameStateService.DMMode;

        var manageEventsButton = FindControl<Button>(_tabControl.TabPages[4], "ManageMarketEventsButton");
        if (manageEventsButton != null)
            manageEventsButton.Visible = _gameStateService.DMMode;
        var eventsLayout = FindControl<TableLayoutPanel>(_tabControl.TabPages[4], "TradeEventsLayout");
        if (eventsLayout != null && eventsLayout.RowStyles.Count >= 2)
            eventsLayout.RowStyles[1].Height = _gameStateService.DMMode ? 40F : 0F;

        var moraleButton = FindControl<Button>(_tabControl.TabPages[0], "AdjustMoraleButton");
        if (moraleButton != null)
            moraleButton.Visible = _gameStateService.DMMode;
        var manageStack = FindControl<TableLayoutPanel>(_tabControl.TabPages[0], "StrongholdManageStack");
        if (manageStack != null && manageStack.RowStyles.Count >= 3)
            manageStack.RowStyles[2].Height = _gameStateService.DMMode ? 36F : 0F;

        UpdateDMToolMenuVisibility();
        if (!string.IsNullOrEmpty(_selectedJournalEntryId))
            ShowJournalDetail(_selectedJournalEntryId);
        if (_tabControl != null && _tabControl.TabPages.Count > TabIndexWeeklyReport)
        {
            var turnJournal = FindControl<ListView>(_tabControl.TabPages[TabIndexWeeklyReport], "WeeklyReportJournalList");
            if (turnJournal != null && turnJournal.SelectedItems.Count > 0)
                WeeklyReportJournalList_SelectedIndexChanged(turnJournal, EventArgs.Empty);
        }
    }

    private void UpdateDMToolMenuVisibility()
    {
        bool dm = _gameStateService.DMMode;
        foreach (var item in _dmToolMenuItems)
            item.Visible = dm;
    }

    private void EditNPCButton_Click(object sender, EventArgs e)
    {
        if (!_gameStateService.DMMode) return;

        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView == null || npcsListView.SelectedItems.Count == 0)
        {
            MessageBox.Show("Select an NPC to edit.", "Edit NPC",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string npcId = (string)npcsListView.SelectedItems[0].Tag;
        NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
        if (selectedNpc == null) return;

        using (var dialog = new EditNPCDialog(selectedNpc))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
        }

        // Skills feed production and defense; skills and traits both feed upkeep.
        // A health change can leave a project with nobody who can work it.
        _gameStateService.StopProjectsWithNoWorkers();
        _gameStateService.OnGameStateChanged();
        RefreshNPCsTab();
        ShowNPCInTab(npcId);
        UpdateNPCDetails(selectedNpc);
    }

    private void EditBioButton_Click(object sender, EventArgs e)
    {
        // Find the currently selected NPC
        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView?.SelectedItems.Count > 0)
        {
            string npcId = (string)npcsListView.SelectedItems[0].Tag;
            NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
            
            if (selectedNpc != null)
            {
                using (var bioDialog = new BioEditDialog(selectedNpc.Name, selectedNpc.Bio, selectedNpc))
                {
                    if (bioDialog.ShowDialog() == DialogResult.OK)
                    {
                        // Update the NPC's bio
                        selectedNpc.Bio = bioDialog.GetUpdatedBio();
                        
                        // Update the bio display
                        UpdateNPCDetails(selectedNpc);
                    }
                }
            }
        }
    }

    // Helper to switch to NPCs tab and select an NPC
    private void ShowNPCInTab(string npcId)
    {
        // Find the NPCs tab
        for (int i = 0; i < _tabControl.TabPages.Count; i++)
        {
            if (_tabControl.TabPages[i].Text == "NPCs")
            {
                _tabControl.SelectedIndex = i;
                // Find the NPCs list view
                ListView npcsListView = FindControl<ListView>(_tabControl.TabPages[i], "NPCsListView");
                if (npcsListView != null)
                {
                    foreach (ListViewItem item in npcsListView.Items)
                    {
                        if ((string)item.Tag == npcId)
                        {
                            item.Selected = true;
                            item.Focused = true;
                            npcsListView.Select();
                            npcsListView.EnsureVisible(item.Index);
                            break;
                        }
                    }
                }
                break;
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

    // For now, add to NewStrongholdItem_Click for initial NPCs, and expose a method for future use
    public void NotifyNpcCreated(string npcId)
    {
        _lastCreatedNpcId = npcId;
    }

    private void ResourcesListView_SelectedIndexChanged(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count == 0) return;

        Resource selectedResource = (Resource)listView.SelectedItems[0].Tag;
        if (selectedResource == null) return;

        // Update resource details
        Label nameValueLabel = FindControl<Label>(listView.Parent, "ResourceName");
        Label amountValueLabel = FindControl<Label>(listView.Parent, "ResourceAmount");
        Label productionValueLabel = FindControl<Label>(listView.Parent, "ResourceProduction");
        Label consumptionValueLabel = FindControl<Label>(listView.Parent, "ResourceConsumption");
        Label netChangeValueLabel = FindControl<Label>(listView.Parent, "ResourceNetChange");
        ListView productionSourcesListView = FindControl<ListView>(listView.Parent, "ProductionSourcesListView");
        ListView consumptionSourcesListView = FindControl<ListView>(listView.Parent, "ConsumptionSourcesListView");

        if (nameValueLabel != null) 
        {
            // Add resource symbol to name
            string symbol = selectedResource.Type.GetSymbol();
            nameValueLabel.Text = $"{symbol} {selectedResource.Type}";
        }
        
        if (amountValueLabel != null) 
        {
            // Add time estimate if resource is being depleted
            string amountText = selectedResource.Amount.ToString();
            if (selectedResource.NetWeeklyChange < 0 && selectedResource.Amount > 0)
            {
                int weeksUntilEmpty = selectedResource.Amount / Math.Abs(selectedResource.NetWeeklyChange);
                if (weeksUntilEmpty <= 4)
                {
                    amountText += $" (⚠️ {weeksUntilEmpty} weeks left)";
                    amountValueLabel.ForeColor = Color.Red;
                }
                else if (weeksUntilEmpty <= 8)
                {
                    amountText += $" ({weeksUntilEmpty} weeks left)";
                    amountValueLabel.ForeColor = Color.Orange;
                }
                else
                {
                    amountValueLabel.ForeColor = Color.Black;
                }
            }
            else
            {
                amountValueLabel.ForeColor = Color.Black;
            }
            amountValueLabel.Text = amountText;
        }
        
        if (productionValueLabel != null) 
        {
            productionValueLabel.Text = $"+{selectedResource.WeeklyProduction} per week";
            productionValueLabel.ForeColor = selectedResource.WeeklyProduction > 0 ? Color.Green : Color.Gray;
        }
        
        if (consumptionValueLabel != null) 
        {
            consumptionValueLabel.Text = $"-{selectedResource.WeeklyConsumption} per week";
            consumptionValueLabel.ForeColor = selectedResource.WeeklyConsumption > 0 ? Color.Red : Color.Gray;
        }
        
        if (netChangeValueLabel != null)
        {
            int netChange = selectedResource.NetWeeklyChange;
            string changeText = $"{(netChange >= 0 ? "+" : "")}{netChange} per week";
            
            if (netChange > 0)
            {
                changeText += " 📈";
                netChangeValueLabel.ForeColor = Color.Green;
            }
            else if (netChange < 0)
            {
                changeText += " 📉";
                netChangeValueLabel.ForeColor = Color.Red;
            }
            else
            {
                changeText += " ⚖️";
                netChangeValueLabel.ForeColor = Color.Orange;
            }
            
            netChangeValueLabel.Text = changeText;
        }

        // Update production sources list
        if (productionSourcesListView != null)
        {
            productionSourcesListView.Items.Clear();
            var prodSources = (selectedResource.Sources ?? new List<ResourceSource>())
                .Where(s => s.IsProduction).OrderByDescending(s => s.Amount).ToList();
            if (prodSources.Count == 0)
            {
                var placeholder = new ListViewItem("No production sources");
                placeholder.SubItems.Add("None");
                placeholder.SubItems.Add("0");
                placeholder.ForeColor = Color.Gray;
                productionSourcesListView.Items.Add(placeholder);
            }
            else
            {
                foreach (var source in prodSources)
                {
                    var item = new ListViewItem(source.SourceName);
                    
                    // Show building level if it's a building
                    string typeText = source.SourceType.ToString();
                    if (source.SourceType == ResourceSourceType.Standing)
                        typeText = "Income";
                    else if (source.SourceType == ResourceSourceType.Building)
                    {
                        var building = _stronghold.Buildings.Find(b => b.Id == source.SourceId);
                        if (building != null)
                        {
                            int workerCount = building.AssignedWorkers?.Count ?? 0;
                            typeText = $"Building (Lvl {building.Level}, {workerCount} workers)";
                        }
                    }
                    
                    item.SubItems.Add(typeText);
                    item.SubItems.Add($"+{source.Amount}");
                    item.Tag = source; // Store source for potential navigation
                    productionSourcesListView.Items.Add(item);
                }
            }
        }
        // Update consumption sources list
        if (consumptionSourcesListView != null)
        {
            consumptionSourcesListView.Items.Clear();
            var consSources = (selectedResource.Sources ?? new List<ResourceSource>())
                .Where(s => !s.IsProduction).OrderByDescending(s => s.Amount).ToList();
            if (consSources.Count == 0)
            {
                var placeholder = new ListViewItem("No consumption sources");
                placeholder.SubItems.Add("None");
                placeholder.SubItems.Add("0");
                placeholder.ForeColor = Color.Gray;
                consumptionSourcesListView.Items.Add(placeholder);
            }
            else
            {
                foreach (var source in consSources)
                {
                    var item = new ListViewItem(source.SourceName);
                    
                    // Show building level if it's a building
                    string typeText = source.SourceType.ToString();
                    if (source.SourceType == ResourceSourceType.Standing)
                        typeText = "Upkeep";
                    else if (source.SourceType == ResourceSourceType.Building)
                    {
                        var building = _stronghold.Buildings.Find(b => b.Id == source.SourceId);
                        if (building != null)
                        {
                            int workerCount = building.AssignedWorkers?.Count ?? 0;
                            typeText = $"Building (Lvl {building.Level}, {workerCount} workers)";
                        }
                    }
                    else if (source.SourceType == ResourceSourceType.Manual && source.SourceId == "NPCs")
                    {
                        typeText = $"Population ({_stronghold.NPCs.Count} NPCs)";
                    }
                    
                    item.SubItems.Add(typeText);
                    item.SubItems.Add($"-{source.Amount}");
                    item.Tag = source; // Store source for potential navigation
                    consumptionSourcesListView.Items.Add(item);
                }
            }
        }
    }

    private void ProductionSourcesListView_DoubleClick(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count == 0) return;

        var source = (ResourceSource)listView.SelectedItems[0].Tag;
        if (source == null) return;

        if (source.SourceType == ResourceSourceType.Standing && _gameStateService.DMMode)
        {
            ShowStandingAdjustments();
            return;
        }

        // Navigate to building if it's a building source
        if (source.SourceType == ResourceSourceType.Building)
        {
            ShowBuildingInTab(source.SourceId);
        }
    }

    private void ConsumptionSourcesListView_DoubleClick(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count == 0) return;

        var source = (ResourceSource)listView.SelectedItems[0].Tag;
        if (source == null) return;

        if (source.SourceType == ResourceSourceType.Standing && _gameStateService.DMMode)
        {
            ShowStandingAdjustments();
            return;
        }

        // Navigate to building if it's a building source
        if (source.SourceType == ResourceSourceType.Building)
        {
            ShowBuildingInTab(source.SourceId);
        }
        // For NPCs, could potentially navigate to NPCs tab
        else if (source.SourceType == ResourceSourceType.Manual && source.SourceId == "NPCs")
        {
            _tabControl.SelectedIndex = 2; // NPCs tab
        }
    }

    private void AdjustResourceButton_Click(object sender, EventArgs e)
    {
        // Try to find the ListView by going up the control hierarchy to the tab page
        Control current = (Button)sender;
        TabPage resourcesTab = null;
        
        // Navigate up to find the TabPage
        while (current != null && !(current is TabPage))
        {
            current = current.Parent;
        }
        resourcesTab = current as TabPage;
        
        ListView resourcesListView = null;
        if (resourcesTab != null)
        {
            resourcesListView = FindControl<ListView>(resourcesTab, "ResourcesListView");
        }
        
        if (resourcesListView == null || resourcesListView.SelectedItems.Count == 0)
        {
            MessageBox.Show("Please select a resource first.", "No Resource Selected", 
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Resource selectedResource = (Resource)resourcesListView.SelectedItems[0].Tag;
        if (selectedResource == null) return;

        using (var dialog = new NumericInputDialog(
            $"Adjust {selectedResource.Type} Amount",
            "New Amount:",
            0,
            10000,
            selectedResource.Amount))
        {
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                // Use command to modify resource
                int difference = dialog.Value - selectedResource.Amount;
                var command = new ModifyResourceCommand(_gameStateService, selectedResource.Type, difference);
                _gameStateService.GetCommandInvoker().ExecuteCommand(command);

                // Injected gold can lift bankruptcy without waiting for Next Turn.
                if (selectedResource.Type == ResourceType.Gold)
                    _gameStateService.TryClearBankruptcyFromCoffers();

                RefreshResourcesTab();
                _gameStateService.OnGameStateChanged();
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

    private void AddNPCButton_Click(object sender, EventArgs e)
    {
        using (var addNPCDialog = new AddNPCDialog())
        {
            if (addNPCDialog.ShowDialog() == DialogResult.OK)
            {
                // Get the created NPC from the dialog
                var createdNPC = addNPCDialog.CreatedNPC;
                if (createdNPC != null)
                {
                    // Add the NPC to the stronghold
                    _stronghold.NPCs.Add(createdNPC);
                    
                    // Store the created NPC ID for selection after refresh
                    _lastCreatedNpcId = createdNPC.Id;
                    
                    // Trigger game state change to refresh UI
                    _gameStateService.OnGameStateChanged();
                }
            }
        }
    }

    private void DeleteNPCButton_Click(object sender, EventArgs e)
    {
        // Find the currently selected NPC
        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView?.SelectedItems.Count > 0)
        {
            string npcId = (string)npcsListView.SelectedItems[0].Tag;
            NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
            
            if (selectedNpc != null)
            {
                // Confirm deletion
                var result = MessageBox.Show(
                    $"Are you sure you want to delete '{selectedNpc.Name}'?\n\nThis action cannot be undone.",
                    "Delete NPC",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                
                if (result == DialogResult.Yes)
                {
                    // Check if NPC is assigned to any buildings or missions
                    var assignedBuildings = _stronghold.Buildings.Where(b => 
                        b.AssignedWorkers.Contains(npcId) || 
                        b.DedicatedConstructionCrew.Contains(npcId)).ToList();
                    
                    if (assignedBuildings.Any())
                    {
                        var buildingNames = string.Join(", ", assignedBuildings.Select(b => b.Name));
                        var unassignResult = MessageBox.Show(
                            $"'{selectedNpc.Name}' is currently assigned to: {buildingNames}\n\n" +
                            "Do you want to unassign them from all buildings and continue with deletion?",
                            "NPC Is Assigned",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);
                        
                        if (unassignResult != DialogResult.Yes)
                        {
                            return; // Cancel deletion
                        }
                        
                        // Unassign from all buildings
                        foreach (var building in assignedBuildings)
                        {
                            building.AssignedWorkers.Remove(npcId);
                            building.DedicatedConstructionCrew.Remove(npcId);
                        }
                    }
                    
                    // Remove the NPC from the stronghold
                    _stronghold.NPCs.Remove(selectedNpc);
                    
                    // Trigger game state change to refresh UI
                    _gameStateService.OnGameStateChanged();
                }
            }
        }
        else
        {
            MessageBox.Show("Please select an NPC to delete.", "No NPC Selected", 
                MessageBoxButtons.OK, MessageBoxIcon.Information);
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

    private void ShowResourceInTab(ResourceType resourceType)
    {
        // Find the Resources tab
        for (int i = 0; i < _tabControl.TabPages.Count; i++)
        {
            if (_tabControl.TabPages[i].Text == "Resources")
            {
                _tabControl.SelectedIndex = i;
                // Find the resources list view
                ListView resourcesListView = FindControl<ListView>(_tabControl.TabPages[i], "ResourcesListView");
                if (resourcesListView != null)
                {
                    foreach (ListViewItem item in resourcesListView.Items)
                    {
                        var resource = (Resource)item.Tag;
                        if (resource.Type == resourceType)
                        {
                            item.Selected = true;
                            item.Focused = true;
                            resourcesListView.Select();
                            resourcesListView.EnsureVisible(item.Index);
                            break;
                        }
                    }
                }
                break;
            }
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

    private void SkillsListView_ColumnClick(object sender, ColumnClickEventArgs e)
    {
        ListView listView = (ListView)sender;
        
        // Determine sort order
        if (e.Column == _skillsSortedColumn)
        {
            _skillsSortOrder = _skillsSortOrder == SortOrder.Ascending ? SortOrder.Descending : SortOrder.Ascending;
        }
        else
        {
            _skillsSortedColumn = e.Column;
            _skillsSortOrder = SortOrder.Ascending;
        }
        
        // Apply the sort
        listView.ListViewItemSorter = new SkillsListViewSorter(_skillsSortedColumn, _skillsSortOrder);
        listView.Sort();
    }

    private class SkillsListViewSorter : System.Collections.IComparer
    {
        private int _column;
        private SortOrder _sortOrder;

        public SkillsListViewSorter(int column, SortOrder sortOrder)
        {
            _column = column;
            _sortOrder = sortOrder;
        }

        public int Compare(object x, object y)
        {
            ListViewItem item1 = (ListViewItem)x;
            ListViewItem item2 = (ListViewItem)y;

            int result = 0;

            // Handle placeholder items (no skills learned)
            if (item1.ForeColor == Color.Gray || item2.ForeColor == Color.Gray)
            {
                if (item1.ForeColor == Color.Gray && item2.ForeColor == Color.Gray)
                    return 0;
                if (item1.ForeColor == Color.Gray)
                    return _sortOrder == SortOrder.Ascending ? 1 : -1;
                if (item2.ForeColor == Color.Gray)
                    return _sortOrder == SortOrder.Ascending ? -1 : 1;
            }

            // Get the skill objects from the Tag property
            var skill1 = item1.Tag as Skill;
            var skill2 = item2.Tag as Skill;

            switch (_column)
            {
                case 0: // Skill Name
                    result = string.Compare(skill1?.Name ?? item1.Text, skill2?.Name ?? item2.Text, StringComparison.OrdinalIgnoreCase);
                    break;
                case 1: // Level
                    int level1 = skill1?.Level ?? 0;
                    int level2 = skill2?.Level ?? 0;
                    result = level1.CompareTo(level2);
                    break;
                case 2: // XP
                    int xp1 = skill1?.Experience ?? 0;
                    int xp2 = skill2?.Experience ?? 0;
                    result = xp1.CompareTo(xp2);
                    break;
            }

            return _sortOrder == SortOrder.Ascending ? result : -result;
        }
    }

    #endregion

    #endregion

    #region Food Rationing Management

    private void AddManagementButtons(Panel host)
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0)
        };
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, _gameStateService.DMMode ? 36F : 0F));

        var rationingButton = new Button
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 4),
            Tag = "RationingButton",
            FlatStyle = FlatStyle.Flat
        };
        rationingButton.Click += RationingButton_Click;

        var payrollButton = new Button
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 0),
            Tag = "PayrollButton",
            FlatStyle = FlatStyle.Flat
        };
        payrollButton.Click += PayrollButton_Click;

        stack.Tag = "StrongholdManageStack";
        stack.Controls.Add(rationingButton, 0, 0);
        stack.Controls.Add(payrollButton, 0, 1);
        var moraleButton = new Button
        {
            Text = "Adjust morale",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 0),
            Tag = "AdjustMoraleButton",
            Visible = _gameStateService.DMMode
        };
        moraleButton.Click += (_, _) => ShowDmMorale();
        stack.Controls.Add(moraleButton, 0, 2);
        host.Controls.Add(stack);

        UpdateRationingButtonState(rationingButton);
        UpdatePayrollButtonState(payrollButton);
    }

    private void UpdatePayrollButtonState(Button payrollButton)
    {
        if (payrollButton == null) return;
        bool material = UpkeepService.HasMaterialOperatingShortfall(_stronghold);
        bool gold = UpkeepService.HasGoldShortfall(_stronghold);
        var baseFont = payrollButton.Font;
        if (material || gold)
        {
            var shuttered = UpkeepService.ListShutteredBuildings(_stronghold);
            if (material && gold)
                payrollButton.Text = $"⚠️ UPKEEP SHORT - Manage ({shuttered.Count} idle)";
            else if (material)
                payrollButton.Text = $"⚠️ MATERIALS SHORT - Manage ({shuttered.Count} idle)";
            else
            {
                var snap = UpkeepService.GetGoldPayroll(_stronghold);
                payrollButton.Text = $"⚠️ GOLD SHORT - Manage Payroll (−{snap.Shortfall})";
            }
            payrollButton.BackColor = Color.FromArgb(180, 120, 20);
            payrollButton.ForeColor = Color.White;
            try { payrollButton.Font = new Font(baseFont, FontStyle.Bold); }
            catch (ArgumentException) { /* font may not support bold */ }
        }
        else
        {
            payrollButton.Text = "Manage Payroll";
            payrollButton.BackColor = SystemColors.Control;
            payrollButton.ForeColor = SystemColors.ControlText;
            try { payrollButton.Font = new Font(baseFont, FontStyle.Regular); }
            catch (ArgumentException) { }
        }
    }

    private void PayrollButton_Click(object? sender, EventArgs e)
    {
        ShowPayrollDialog();
    }

    private void ShowPayrollDialog()
    {
        using var dialog = new ManagePayrollDialog(_stronghold, _gameStateService);
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _gameStateService.OnGameStateChanged();
    }

    private void ShowPayrollPreTurnDialog()
    {
        var snap = UpkeepService.GetGoldPayroll(_stronghold);
        var shuttered = UpkeepService.ListShutteredBuildings(_stronghold);
        var lines = new List<string>();

        if (shuttered.Count > 0)
        {
            lines.Add("⚠️ BUILDINGS CANNOT OPERATE — material upkeep (Wood/Stone/Iron/Luxury):\n");
            foreach (var b in shuttered)
            {
                string name = string.IsNullOrWhiteSpace(b.Name) ? b.TypeName : b.Name;
                lines.Add($"• {name}: {UpkeepService.FormatMaterialGaps(b, _stronghold)}");
            }
            lines.Add("\nA building only runs if current stocks cover its materials for this coming week.");
            lines.Add("Unassign workers or obtain the materials. Idle buildings produce nothing and pay no upkeep.\n");
        }

        if (snap.HasShortfall)
        {
            lines.Add("⚠️ GOLD SHORTFALL:\n");
            lines.Add($"• Available Gold: {snap.Available}");
            lines.Add($"• Required Gold: {snap.Needed}");
            lines.Add($"• Shortfall: {snap.Shortfall}");
            lines.Add($"• Salaries: {snap.SalaryGoldUpkeep}  |  base: {snap.BaseGoldUpkeep}\n");
        }

        lines.Add("Use Manage Payroll to auto-unassign least-important workers first.");

        string message = string.Join("\n", lines);
        int messageHeight = Math.Max(180, message.Split('\n').Length * 18 + 40);
        var dialog = new Form
        {
            Text = "Upkeep Warning",
            Size = new Size(540, messageHeight + 120),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var messageLabel = new Label
        {
            Text = message,
            Location = new Point(20, 16),
            Size = new Size(480, messageHeight),
            Font = new Font("Microsoft Sans Serif", 9)
        };

        var manageButton = new Button
        {
            Text = "Manage Payroll",
            Location = new Point(120, messageHeight + 24),
            Size = new Size(140, 30),
            DialogResult = DialogResult.OK
        };

        // Continue if nothing left to cut (only protected workers / unavoidable gold base).
        bool canContinue = UpkeepService.ListCutCandidates(_stronghold).Count == 0;
        bool structuralBankruptcy = UpkeepService.IsStructurallyBankrupt(_stronghold);

        if (structuralBankruptcy)
        {
            int unavoidable = UpkeepService.GetUnavoidableGoldUpkeep(_stronghold);
            int available = UpkeepService.GetGoldAvailable(_stronghold);
            lines.Add(
                $"\n⚠️ BANKRUPTCY: available gold ({available}) cannot cover " +
                $"unavoidable upkeep ({unavoidable}/week). Continuing will flag bankruptcy — " +
                "one inhabitant abandons each week until coffers or income recover.");
            message = string.Join("\n", lines);
            messageHeight = Math.Max(180, message.Split('\n').Length * 18 + 40);
            dialog.Size = new Size(540, messageHeight + 120);
            messageLabel.Text = message;
            messageLabel.Size = new Size(480, messageHeight);
            manageButton.Location = new Point(120, messageHeight + 24);
        }

        dialog.Controls.Add(messageLabel);
        dialog.Controls.Add(manageButton);

        if (canContinue)
        {
            var continueButton = new Button
            {
                Text = structuralBankruptcy ? "Continue (Bankrupt)" : "Continue Anyway",
                Location = new Point(280, messageHeight + 24),
                Size = new Size(150, 30),
                DialogResult = DialogResult.Cancel
            };
            dialog.Controls.Add(continueButton);
        }
        else
        {
            manageButton.Location = new Point(190, messageHeight + 24);
        }

        dialog.AcceptButton = manageButton;
        var result = dialog.ShowDialog(this);

        if (result == DialogResult.OK)
            ShowPayrollDialog();
        else if (result == DialogResult.Cancel && canContinue)
            AdvanceWeekWithEvents();
    }

    private void UpdateRationingButtonState(Button rationingButton)
    {
        if (rationingButton == null) return;
        
        bool hasShortage = CheckForFoodShortage();
        bool hasStarvingNPCs = CheckForStarvingNPCs();
        
        if (hasShortage && hasStarvingNPCs)
        {
            // Critical crisis mode styling
            rationingButton.Text = "🚨 CRITICAL - Manage Rations";
            rationingButton.BackColor = Color.FromArgb(180, 20, 20); // Darker red
            rationingButton.ForeColor = Color.White;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Bold);
        }
        else if (hasShortage)
        {
            // Food shortage styling
            rationingButton.Text = "⚠️ FOOD CRISIS - Manage Rations";
            rationingButton.BackColor = Color.FromArgb(220, 60, 60); // Red
            rationingButton.ForeColor = Color.White;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Bold);
        }
        else if (hasStarvingNPCs)
        {
            // Starving NPCs styling
            rationingButton.Text = "⚠️ STARVING NPCs - Manage Rations";
            rationingButton.BackColor = Color.FromArgb(255, 140, 0); // Orange
            rationingButton.ForeColor = Color.White;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Bold);
        }
        else
        {
            // Normal mode styling  
            rationingButton.Text = "Manage Food Rationing";
            rationingButton.BackColor = SystemColors.Control; // Default gray
            rationingButton.ForeColor = SystemColors.ControlText;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Regular);
        }
    }

    private bool CheckForFoodShortage()
    {
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return false;
        
        // Check if projected shortage: (stores + production) < consumption
        int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
        int neededFood = foodResource.WeeklyConsumption;
        
        return availableFood < neededFood;
    }

    private bool CheckForStarvingNPCs()
    {
        return _stronghold.NPCs.Any(npc => npc.HungerState == HungerStatus.Starving);
    }

    private List<NPC> GetStarvingNPCs()
    {
        return _stronghold.NPCs.Where(npc => npc.HungerState == HungerStatus.Starving).ToList();
    }

    private string GetShortageTooltip()
    {
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return "Food data not available";
        
        int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
        int neededFood = foodResource.WeeklyConsumption;
        int shortage = neededFood - availableFood;
        
        return $"Food shortage detected!\n" +
               $"Available: {availableFood}\n" +
               $"Needed: {neededFood}\n" +
               $"Short: {shortage}";
    }

    private void RationingButton_Click(object sender, EventArgs e)
    {
        bool hasShortage = CheckForFoodShortage();
        ShowRationingDialog(emergencyMode: hasShortage);
    }

    private void ShowRationingDialog(bool emergencyMode = false)
    {
        using (var rationingDialog = new FoodRationingDialog(_stronghold, _gameStateService, emergencyMode))
        {
            if (rationingDialog.ShowDialog() == DialogResult.OK)
            {
                // Rationing changes have been applied
                // Refresh the UI to reflect changes
                _gameStateService.OnGameStateChanged();
            }
        }
    }

    private void ShowPreTurnDialog()
    {
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return;

        bool hasFoodShortage = CheckForFoodShortage();
        bool hasStarvingNPCs = CheckForStarvingNPCs();
        var starvingNPCs = GetStarvingNPCs();

        string message = "";
        string title = "";

        if (hasFoodShortage && hasStarvingNPCs)
        {
            title = "Food Crisis & Starving NPCs";
            message = $"🚨 CRITICAL SITUATION DETECTED!\n\n" +
                     $"You have both a food shortage AND starving NPCs:\n\n" +
                     $"FOOD SHORTAGE:\n" +
                     $"• Available Food: {foodResource.Amount + foodResource.WeeklyProduction} (Stores: {foodResource.Amount} + Production: {foodResource.WeeklyProduction})\n" +
                     $"• Required Food: {foodResource.WeeklyConsumption}\n" +
                     $"• Shortage: {foodResource.WeeklyConsumption - (foodResource.Amount + foodResource.WeeklyProduction)} food\n\n" +
                     $"You have {starvingNPCs.Count} NPC(s) who are currently starving.\n\n" +
                     $"\n⚠️ Starving NPCs may abandon the stronghold!\n\n" +
                     $"Please manage your food rations immediately.";
        }
        else if (hasFoodShortage)
        {
            title = "Food Shortage Warning";
            int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
            int neededFood = foodResource.WeeklyConsumption;
            int shortage = neededFood - availableFood;

            message = $"⚠️ FOOD SHORTAGE DETECTED!\n\n" +
                     $"You are about to advance to the next turn, but a food shortage is projected:\n\n" +
                     $"• Available Food: {availableFood} (Stores: {foodResource.Amount} + Production: {foodResource.WeeklyProduction})\n" +
                     $"• Required Food: {neededFood}\n" +
                     $"• Shortage: {shortage} food\n\n" +
                     $"Some NPCs will not be fed adequately and may become hungry or starve.\n\n" +
                     $"Please manage your food rations before proceeding.";
        }
        else if (hasStarvingNPCs)
        {
            title = "Starving NPCs Warning";
            message = $"⚠️ STARVING NPCs DETECTED!\n\n" +
                     $"You have {starvingNPCs.Count} NPC(s) who are currently starving.\n\n" +
                     $"🚨 WARNING: These NPCs may abandon the stronghold if not fed!\n\n" +
                     $"Please manage your food rations immediately.";
        }

        // Calculate dialog size based on message content
        int messageHeight = Math.Max(180, message.Split('\n').Length * 20 + 80);
        int dialogHeight = Math.Max(320, messageHeight + 120);

        // Create simple dialog with one button
        var dialog = new Form()
        {
            Text = title,
            Size = new Size(500, dialogHeight),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var messageLabel = new Label()
        {
            Text = message,
            Location = new Point(20, 20),
            Size = new Size(440, messageHeight),
            Font = new Font("Microsoft Sans Serif", 9)
        };

        var manageRationsButton = new Button()
        {
            Text = "Manage Rations",
            Location = new Point(90, messageHeight + 20),
            Size = new Size(150, 30),
            DialogResult = DialogResult.OK
        };

        dialog.Controls.Add(messageLabel);
        dialog.Controls.Add(manageRationsButton);

        // Add "Continue Anyway" button only when there's no food shortage predicted
        if (!hasFoodShortage)
        {
            var continueButton = new Button()
            {
                Text = "Continue Anyway",
                Location = new Point(240, messageHeight + 20),
                Size = new Size(150, 30),
                DialogResult = DialogResult.Cancel
            };
            dialog.Controls.Add(continueButton);
        }
        else
        {
            // When there's a food shortage, make the Manage Rations button centered and wider
            manageRationsButton.Location = new Point(155, messageHeight + 20);
            manageRationsButton.Size = new Size(150, 30);
        }

        dialog.AcceptButton = manageRationsButton;

        var result = dialog.ShowDialog();

        if (result == DialogResult.OK)
        {
            // User chose to manage rations
            ShowRationingDialog(emergencyMode: hasFoodShortage);
        }
        else if (result == DialogResult.Cancel && !hasFoodShortage)
        {
            // User chose to continue anyway (only available when no food shortage)
            if (UpkeepService.HasAnyUpkeepShortfall(_stronghold))
                ShowPayrollPreTurnDialog();
            else
                AdvanceWeekWithEvents();
        }
        // If result is Cancel with food shortage, do nothing (user closed dialog without action)
    }

    private void ApplyEmergencyRationing()
    {
        // Apply the tiered emergency rationing logic
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return;

        int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
        int neededFood = foodResource.WeeklyConsumption;
        
        if (availableFood >= neededFood) return; // No shortage, no action needed

        // Tier 1: Keep food-producing NPCs well-fed
        var foodProducingNPCs = _stronghold.NPCs.Where(npc => 
            npc.Assignment.Type == AssignmentType.Building && 
            _stronghold.Buildings.Any(b => b.Id == npc.Assignment.TargetId && 
                (b.TypeName.ToLower().Contains("farm") || 
                 b.TypeName.ToLower().Contains("garden") ||
                 b.TypeName.ToLower().Contains("orchard")))).ToList();

        foreach (var npc in foodProducingNPCs)
        {
            npc.RationLevel = RationLevel.Full;
            npc.HungerState = HungerStatus.WellFed;
        }

        // Tier 2: Cut non-assigned NPCs to half rations
        var unassignedNPCs = _stronghold.NPCs.Where(npc => 
            npc.Assignment.Type == AssignmentType.Unassigned && !foodProducingNPCs.Contains(npc)).ToList();

        foreach (var npc in unassignedNPCs)
        {
            npc.RationLevel = RationLevel.Half;
            npc.HungerState = HungerStatus.Hungry;
        }

        // Tier 3: If still short, cut unassigned NPCs to no rations
        int remainingShortage = neededFood - availableFood;
        if (remainingShortage > 0)
        {
            foreach (var npc in unassignedNPCs)
            {
                npc.RationLevel = RationLevel.None;
                npc.HungerState = HungerStatus.Hungry;
            }
        }

        // Tier 4: If still short, cut luxury workers to half rations
        var luxuryWorkers = _stronghold.NPCs.Where(npc => 
            npc.Assignment.Type == AssignmentType.Building && 
            !foodProducingNPCs.Contains(npc) &&
            _stronghold.Buildings.Any(b => b.Id == npc.Assignment.TargetId && 
                (b.TypeName.ToLower().Contains("tavern") || 
                 b.TypeName.ToLower().Contains("inn") ||
                 b.TypeName.ToLower().Contains("shop")))).ToList();

        if (remainingShortage > 0)
        {
            foreach (var npc in luxuryWorkers)
            {
                npc.RationLevel = RationLevel.Half;
                npc.HungerState = HungerStatus.Hungry;
            }
        }

        // Tier 5: If still short, cut luxury workers to no rations
        if (remainingShortage > 0)
        {
            foreach (var npc in luxuryWorkers)
            {
                npc.RationLevel = RationLevel.None;
                npc.HungerState = HungerStatus.Hungry;
            }
        }

        // Log the emergency rationing
        _stronghold.Journal.Add(new JournalEntry(
            _stronghold.CurrentWeek,
            _stronghold.YearsSinceFoundation,
            JournalEntryType.Event,
            "🚨 Emergency Rationing Applied",
            $"Due to food shortage, emergency rationing has been automatically applied. Food-producing workers kept well-fed, others rationed based on priority."
        ));
    }

    #endregion

    // Utility method to find a control by tag
    private T FindControl<T>(Control parent, string tag) where T : Control
    {
        if (parent == null) return null;
        
        if (parent is T && parent.Tag?.ToString() == tag)
            return (T)parent;
            
        foreach (Control control in parent.Controls)
        {
            T found = FindControl<T>(control, tag);
            if (found != null)
                return found;
        }
        
        return null;
    }
}
