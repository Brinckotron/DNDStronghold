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
