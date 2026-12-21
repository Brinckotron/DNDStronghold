using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    public class AvailableProjectsDialog : Form
    {
        private readonly Building _building;
        private readonly BuildingInfo? _buildingInfo;
        private readonly List<Project> _availableProjects;
        private readonly List<NPC> _allNPCs;
        private readonly List<Resource> _availableResources;
        private readonly Stronghold _stronghold;

        private ListView _projectsListView;
        private TextBox _descriptionTextBox;
        private Label _costsLabel;
        private Label _durationLabel;
        private Label _bonusLabel;
        private Label _hintLabel;
        private ListView _workersListView;
        private ComboBox _difficultyCombo;
        private TextBox _commissionBox;
        private ListView _routeList;
        private Panel _establishPanel;
        private Panel _missionPanel;
        private Button _beginProjectButton;
        private Button _cancelButton;
        private CheckBox _repeatCheck;
        private Panel _setupPanel;
        private readonly string? _preselectProjectName;
        private readonly string? _preselectRouteId;
        private readonly bool _checkFirstWorker;
        private readonly AssignmentImpact _impact;
        private readonly Button _switchPage = new() { Text = "Workers and setup", AutoSize = true };
        private bool _showSetup;
        private bool _loading = true;

        public Project SelectedProject { get; private set; }

        public AvailableProjectsDialog(
            Building building,
            List<Project> availableProjects,
            List<NPC> allNPCs,
            List<Resource> availableResources,
            Stronghold stronghold,
            string? preselectProjectName = null,
            string? preselectRouteId = null,
            bool checkFirstWorker = false)
        {
            _building = building;
            _availableProjects = availableProjects;
            _allNPCs = allNPCs;
            _availableResources = availableResources;
            _stronghold = stronghold;
            _impact = new AssignmentImpact(stronghold);
            _preselectProjectName = preselectProjectName;
            _preselectRouteId = preselectRouteId;
            _checkFirstWorker = checkFirstWorker;
            var data = BuildingTypeService.GetInstance().GetBuildingData();
            _buildingInfo = building != null ? data.buildings.Find(b => b.type == building.TypeName) : null;

            InitializeComponent();
            LoadProjects();
            Shown += (_, _) =>
            {
                ApplyInitialSelection();
                _loading = false;
                RefreshSetup();
                if (_checkFirstWorker && CurrentSelection != null && _switchPage.Visible && !_showSetup)
                    _switchPage.PerformClick();
            };
        }

        private Project? CurrentSelection =>
            _projectsListView.SelectedItems.Count == 0 ? null : _projectsListView.SelectedItems[0].Tag as Project;

        private void InitializeComponent()
        {
            this.Text = $"Available Projects - {_building.Name}";
            DesktopLayout.Dialog(this, new Size(1150, 850), new Size(950, 700));

            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6,
                Padding = new Padding(10)
            };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var projectsGroup = new GroupBox { Text = "Available Projects", Dock = DockStyle.Fill, Padding = new Padding(8) };
            _projectsListView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            _projectsListView.Columns.Add("Project", 200);
            _projectsListView.Columns.Add("Duration", 90);
            _projectsListView.Columns.Add("Cost", 180);
            _projectsListView.Columns.Add("Roll", 80);
            DesktopLayout.Columns(_projectsListView, 33, 25, 27, 15);
            _projectsListView.HideSelection = false;
            _projectsListView.SelectedIndexChanged += (_, _) => { if (!_loading) RefreshSetup(); };
            _projectsListView.DoubleClick += (_, _) => { if (_switchPage.Visible && CurrentSelection != null) _switchPage.PerformClick(); };
            projectsGroup.Controls.Add(_projectsListView);

            var detailsGroup = new GroupBox { Text = "Details", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var detailsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _descriptionTextBox = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
            _durationLabel = new Label { Text = "Duration:", AutoSize = true, Dock = DockStyle.Fill };
            _costsLabel = new Label { Text = "Cost:", AutoSize = true, Dock = DockStyle.Fill };
            detailsLayout.Controls.Add(_descriptionTextBox, 0, 0);
            detailsLayout.Controls.Add(_durationLabel, 0, 1);
            detailsLayout.Controls.Add(_costsLabel, 0, 2);
            detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            detailsGroup.Controls.Add(detailsLayout);

            _setupPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            BuildSetupControls();

            var buttonPanel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3 };
            buttonPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            buttonPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _repeatCheck = new CheckBox
            {
                Text = "Repeat until cancelled",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Visible = false
            };
            _beginProjectButton = new Button
            {
                Text = "Begin Project",
                AutoSize = true,
                Padding = new Padding(10, 4, 10, 4),
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                Enabled = false
            };
            _cancelButton = new Button
            {
                Text = "Cancel",
                AutoSize = true,
                Padding = new Padding(10, 4, 10, 4),
                Anchor = AnchorStyles.Right | AnchorStyles.Top,
                DialogResult = DialogResult.Cancel
            };
            _beginProjectButton.Click += BeginProjectButton_Click;
            buttonPanel.Controls.Add(_repeatCheck);
            buttonPanel.Controls.Add(_beginProjectButton);
            buttonPanel.Controls.Add(_cancelButton);

            var pages = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            pages.Controls.Add(_switchPage);
            mainLayout.Controls.Add(pages, 0, 0);
            mainLayout.SetColumnSpan(pages, 2);
            mainLayout.Controls.Add(projectsGroup, 0, 1);
            mainLayout.Controls.Add(detailsGroup, 1, 1);
            mainLayout.Controls.Add(_setupPanel, 0, 2);
            mainLayout.SetColumnSpan(_setupPanel, 2);
            mainLayout.Controls.Add(_hintLabel, 0, 3);
            mainLayout.SetColumnSpan(_hintLabel, 2);
            mainLayout.Controls.Add(_impact, 0, 4);
            mainLayout.SetColumnSpan(_impact, 2);
            mainLayout.Controls.Add(buttonPanel, 0, 5);
            mainLayout.SetColumnSpan(buttonPanel, 2);

            (bool Short, bool Setup)? previous = null;
            bool pending = false;
            void ScheduleReflow(object? sender, EventArgs e)
            {
                // Child sizes change during the table's layout pass. Switching rows inside
                // that pass leaves stale bounds when maximizing from a single page.
                if (pending || !mainLayout.IsHandleCreated || !mainLayout.Visible) return;
                pending = true;
                mainLayout.BeginInvoke(() =>
                {
                    pending = false;
                    if (!mainLayout.IsDisposed) Reflow();
                });
            }
            void Reflow()
            {
                if (!mainLayout.Visible) return;
                int body = mainLayout.ClientSize.Height - mainLayout.Padding.Vertical
                    - buttonPanel.PreferredSize.Height - _impact.Height - _hintLabel.Height;
                bool compact = body < 29 * Font.Height || mainLayout.ClientSize.Width < 50 * Font.Height;
                if (compact && previous?.Short != true)
                    _showSetup = _setupPanel.ContainsFocus || (_checkFirstWorker && CurrentSelection != null && !projectsGroup.ContainsFocus);
                bool setup = _showSetup;
                if (previous == (compact, setup)) return;
                previous = (compact, setup);
                mainLayout.SuspendLayout();
                try
                {
                    pages.Visible = compact;
                    _switchPage.Text = setup ? "Choose project" : "Workers and setup";
                    projectsGroup.Visible = detailsGroup.Visible = !compact || !setup;
                    _setupPanel.Visible = !compact || setup;
                    mainLayout.RowStyles[1].SizeType = compact && setup ? SizeType.Absolute : SizeType.Percent;
                    mainLayout.RowStyles[2].SizeType = compact && !setup ? SizeType.Absolute : SizeType.Percent;
                    mainLayout.RowStyles[1].Height = compact ? (setup ? 0 : 100) : 40;
                    mainLayout.RowStyles[2].Height = compact ? (setup ? 100 : 0) : 60;
                }
                finally { mainLayout.ResumeLayout(true); }
            }
            _switchPage.Click += (_, _) =>
            {
                _showSetup = !_showSetup;
                Reflow();
                if (_showSetup) _workersListView.Focus();
                else _projectsListView.Focus();
            };
            mainLayout.SizeChanged += ScheduleReflow;
            mainLayout.VisibleChanged += ScheduleReflow;
            mainLayout.FontChanged += ScheduleReflow;
            mainLayout.DpiChangedAfterParent += ScheduleReflow;
            _impact.SizeChanged += ScheduleReflow;
            _hintLabel.SizeChanged += ScheduleReflow;
            this.Controls.Add(mainLayout);
            this.CancelButton = _cancelButton;
        }

        private void BuildSetupControls()
        {
            _setupPanel.Controls.Clear();
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(4)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var workersGroup = new GroupBox { Text = "Workers (check at least one)", Dock = DockStyle.Fill, Padding = new Padding(6) };
            _workersListView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                GridLines = true
            };
            _workersListView.Columns.Add("Worker", 140);
            _workersListView.Columns.Add("Type", 90);
            _workersListView.Columns.Add("Skills", 180);
            DesktopLayout.Columns(_workersListView, 38, 24, 38);
            _workersListView.ItemChecked += (_, _) => { if (!_loading) UpdateLiveFields(); };
            workersGroup.Controls.Add(_workersListView);

            var extras = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            extras.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            extras.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            extras.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            extras.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            extras.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _bonusLabel = new Label { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false };

            var difficultyRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            difficultyRow.Controls.Add(new Label { Text = "Difficulty:", AutoSize = true, Padding = new Padding(0, 6, 8, 0) });
            _difficultyCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            foreach (DifficultyTier tier in Enum.GetValues<DifficultyTier>())
                _difficultyCombo.Items.Add(tier.DisplayName());
            _difficultyCombo.SelectedIndex = 2;
            _difficultyCombo.SelectedIndexChanged += (_, _) => UpdateLiveFields();
            difficultyRow.Controls.Add(_difficultyCombo);

            var commissionRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            commissionRow.Controls.Add(new Label { Text = "Commission:", AutoSize = true, Padding = new Padding(0, 6, 8, 0) });
            _commissionBox = new TextBox { Width = 220 };
            commissionRow.Controls.Add(_commissionBox);

            _establishPanel = BuildEstablishPanel();
            _missionPanel = BuildMissionPanel();
            _establishPanel.Visible = false;
            _missionPanel.Visible = false;

            var optionsHost = new Panel { Dock = DockStyle.Fill };
            _establishPanel.Dock = DockStyle.Fill;
            _missionPanel.Dock = DockStyle.Fill;
            optionsHost.Controls.Add(_missionPanel);
            optionsHost.Controls.Add(_establishPanel);

            extras.Controls.Add(_bonusLabel, 0, 0);
            extras.Controls.Add(difficultyRow, 0, 1);
            extras.Controls.Add(commissionRow, 0, 2);
            extras.Controls.Add(optionsHost, 0, 3);

            _hintLabel = new Label { Dock = DockStyle.Fill, AutoSize = true, UseMnemonic = false };

            layout.Controls.Add(workersGroup, 0, 0);
            layout.Controls.Add(extras, 1, 0);
            _setupPanel.Controls.Add(layout);

            LoadWorkers();
            LoadRoutes();
        }

        private Panel BuildEstablishPanel()
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            var box = new GroupBox
            {
                Text = "Destination",
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };
            var label = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Click Begin Project to choose a destination from the catalog, or create a custom route with its own rates, demand, and specialty."
            };
            box.Controls.Add(label);
            panel.Controls.Add(box);
            return panel;
        }

        private Panel BuildMissionPanel()
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            var box = new GroupBox { Text = "Established route", Dock = DockStyle.Fill, Padding = new Padding(6) };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _routeList = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            _routeList.Columns.Add("Route", 140);
            _routeList.Columns.Add("Weeks", 60);
            _routeList.Columns.Add("Status", 140);
            DesktopLayout.Columns(_routeList, 46, 18, 36);
            _routeList.HideSelection = false;
            _routeList.SelectedIndexChanged += (_, _) => { if (!_loading) UpdateLiveFields(); };

            var hint = new Label
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Text = "Select a route to set trip duration."
            };

            layout.Controls.Add(_routeList, 0, 0);
            layout.Controls.Add(hint, 0, 1);
            box.Controls.Add(layout);
            panel.Controls.Add(box);
            return panel;
        }

        private void LoadWorkers()
        {
            _workersListView.Items.Clear();
            var assigned = _building.AssignedWorkers
                .Select(id => _allNPCs.Find(n => n.Id == id))
                .Where(n => n != null)
                .Cast<NPC>();
            foreach (var worker in assigned)
            {
                var item = new ListViewItem(worker.Name);
                item.SubItems.Add(worker.Type.ToString());
                var skillsText = worker.Skills.Any()
                    ? string.Join(", ", worker.Skills.Where(s => s.Level > 0).Select(s => $"{s.Name} {s.Level}"))
                    : "—";
                item.SubItems.Add(skillsText);
                item.Tag = worker.Id;
                _workersListView.Items.Add(item);
            }
        }

        private void LoadRoutes()
        {
            _routeList.Items.Clear();
            foreach (var route in (_stronghold.TradeRoutes ?? new List<TradeRoute>()).Where(r => r.Status == TradeRouteStatus.Open))
            {
                bool busy = route.IsOccupied;
                bool quarantine = TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine);
                var item = new ListViewItem(route.Name);
                item.SubItems.Add($"{route.DistanceWeeks}w");
                item.SubItems.Add(busy ? "Caravan in transit" : quarantine ? "Quarantine" : "Ready");
                item.Tag = route.Id;
                if (busy || quarantine) item.ForeColor = Color.Gray;
                _routeList.Items.Add(item);
            }
        }

        private void LoadProjects()
        {
            _projectsListView.Items.Clear();
            foreach (var project in _availableProjects)
            {
                string costText = project.InitialCost.Any()
                    ? ProjectResolutionService.FormatCosts(project.InitialCost)
                    : (project.RequiresCargo ? "Cargo (set below)" : "No cost");
                string duration = project.Duration > 0 ? $"{project.Duration} wk" : "From destination";
                var item = new ListViewItem(project.Name);
                item.SubItems.Add(duration);
                item.SubItems.Add(costText);
                item.SubItems.Add(project.RollMode.ToString());
                item.Tag = project;
                _projectsListView.Items.Add(item);
            }
        }

        private void ApplyInitialSelection()
        {
            if (!string.IsNullOrEmpty(_preselectProjectName))
            {
                foreach (ListViewItem item in _projectsListView.Items)
                {
                    if (item.Tag is Project project &&
                        string.Equals(project.Name, _preselectProjectName, StringComparison.OrdinalIgnoreCase))
                    {
                        item.Selected = true;
                        item.Focused = true;
                        item.EnsureVisible();
                        break;
                    }
                }
            }

            if (_checkFirstWorker && _workersListView.Items.Count > 0)
            {
                var first = _workersListView.Items[0];
                first.Checked = true;
                first.Selected = true;
                first.Focused = true;
            }
        }

        private List<string> SelectedWorkerIds()
        {
            return _workersListView.Items.Cast<ListViewItem>()
                .Where(i => i.Checked)
                .Select(i => (string)i.Tag!)
                .Distinct()
                .ToList();
        }

        private TradeRoute? SelectedRoute()
        {
            if (_routeList.SelectedItems.Count == 0) return null;
            string id = (string)_routeList.SelectedItems[0].Tag;
            return _stronghold.TradeRoutes.Find(r => r.Id == id);
        }

        private void RefreshSetup()
        {
            var project = CurrentSelection;
            if (project == null)
            {
                _impact.Clear();
                _switchPage.Enabled = false;
                _bonusLabel.Text = "";
                _difficultyCombo.Parent!.Visible = _commissionBox.Parent!.Visible = false;
                _descriptionTextBox.Text = "";
                _durationLabel.Text = "Duration:";
                _costsLabel.Text = "Cost:";
                _beginProjectButton.Enabled = false;
                _establishPanel.Visible = false;
                _missionPanel.Visible = false;
                _repeatCheck.Visible = false;
                _hintLabel.Text = "Select a project, then check workers in setup.";
                return;
            }

            _switchPage.Enabled = true;
            _descriptionTextBox.Text = project.Description;
            _difficultyCombo.Enabled = project.RequiresDifficulty;
            _commissionBox.Enabled = project.RequiresCommission || project.OutcomeType != ProjectOutcomeType.InApp;
            _difficultyCombo.Parent!.Visible = _difficultyCombo.Enabled;
            _commissionBox.Parent!.Visible = _commissionBox.Enabled;

            bool isEstablish = string.Equals(project.Name, "Establish Trade Route", StringComparison.OrdinalIgnoreCase);
            bool isMission = string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase);
            _establishPanel.Visible = isEstablish;
            _missionPanel.Visible = isMission;
            _repeatCheck.Visible = project.CanRepeat;
            _repeatCheck.Checked = project.CanRepeat;
            if (isMission && _routeList.Items.Count > 0 && _routeList.SelectedItems.Count == 0)
            {
                // Routes are populated once. Preserve the selected ID across project changes.
                _loading = true;
                try
                {
                    ListViewItem? preferred = null;
                    if (!string.IsNullOrEmpty(_preselectRouteId))
                    {
                        preferred = _routeList.Items.Cast<ListViewItem>()
                            .FirstOrDefault(i => string.Equals((string)i.Tag, _preselectRouteId, StringComparison.Ordinal));
                    }
                    preferred ??= _routeList.Items.Cast<ListViewItem>().FirstOrDefault(i => i.ForeColor != Color.Gray);
                    var pick = preferred ?? _routeList.Items[0];
                    pick.Selected = true;
                    pick.Focused = true;
                    pick.EnsureVisible();
                }
                finally { _loading = false; }
            }

            UpdateLiveFields();
        }

        private void UpdateLiveFields()
        {
            var project = CurrentSelection;
            if (project == null) return;

            project.AssignedWorkers = SelectedWorkerIds();
            int bonus = ProjectResolutionService.ComputeBonus(_building, _buildingInfo, project, _allNPCs);
            string extra = "";
            int duration = project.Duration;
            List<ResourceCost> cost = project.InitialCost.ToList();

            var route = SelectedRoute();
            if (project.IsTradeMission) project.TradeRouteId = route?.Id;
            if (string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase) && route != null)
            {
                duration = route.DistanceWeeks;
                extra = $"  Trip: {duration} wk";
            }

            if (project.RequiresDifficulty)
            {
                var tier = (DifficultyTier)_difficultyCombo.SelectedIndex;
                extra += $"  DC {tier.GetDC()} ({tier.DisplayName()})";
            }

            _bonusLabel.Text = $"{project.Name}  |  Roll bonus: +{bonus}{extra}";
            _durationLabel.Text = duration > 0 ? $"Duration: {duration} wk" : "Duration: from destination";
            _costsLabel.Text = project.IsTradeMission ? "Cost: set in cargo" : $"Cost: {ProjectResolutionService.FormatCosts(cost)}";
            var preview = _impact.ShowDraft(new(_building.Id, AssignmentOperation.Project, project.AssignedWorkers, project));

            bool workersOk = project.AssignedWorkers.Count >= Math.Max(1, project.MinWorkers);
            if (project.MaxWorkers > 0 && project.AssignedWorkers.Count > project.MaxWorkers)
                workersOk = false;

            bool destOk = true;
            if (string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase))
                destOk = route != null && TradeService.CanSendCaravan(route, _stronghold);

            bool canAfford = CanAfford(cost);
            _beginProjectButton.Enabled = workersOk && destOk && canAfford && preview.Issue == null;
            _beginProjectButton.Text = !canAfford ? "Insufficient Resources" : "Begin Project";

            if (!workersOk)
                _hintLabel.Text = _workersListView.Items.Count == 0
                    ? "No staff. Assign workers to this building first." : "Check workers in setup.";
            else if (string.Equals(project.Name, "Establish Trade Route", StringComparison.OrdinalIgnoreCase))
                _hintLabel.Text = "Begin Project opens a destination list (catalog or custom route).";
            else if (string.Equals(project.Name, "Trade Fair", StringComparison.OrdinalIgnoreCase))
                _hintLabel.Text = "Begin Project asks which good the fair is focused on. If Repeat is checked, that cost is paid again each time the fair finishes.";
            else if (string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase) && _routeList.Items.Count == 0)
                _hintLabel.Text = "No open trade routes. Finish Establish Trade Route first.";
            else if (string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase) && !destOk)
            {
                _hintLabel.Text = route != null && TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine)
                    ? "This settlement is under quarantine. No caravan can leave until it lifts."
                    : "Select an open route that is not already carrying a caravan.";
            }
            else if (string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase) && destOk)
                _hintLabel.Text = "Begin Project opens the cargo dialog for this route's rates.";
            else if (!canAfford)
                _hintLabel.Text = "Not enough resources for the listed cost.";
            else if (project.CanRepeat)
                _hintLabel.Text = "Checked projects pay their cost again each time they finish, until you stop them.";
            else
                _hintLabel.Text = "";
        }

        private bool CanAfford(List<ResourceCost> costs)
        {
            foreach (var cost in costs)
            {
                var resource = _availableResources.Find(r => r.Type == cost.ResourceType);
                if (resource == null || resource.Amount < cost.Amount) return false;
            }
            return true;
        }

        private void BeginProjectButton_Click(object sender, EventArgs e)
        {
            var project = CurrentSelection;
            if (project == null) return;

            var workers = _impact.CommitWorkerIds.ToList();
            if (workers.Count == 0)
            {
                MessageBox.Show("Assign at least one worker.", "No Workers", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            project.AssignedWorkers = workers;
            if (project.RequiresDifficulty)
            {
                project.Difficulty = (DifficultyTier)_difficultyCombo.SelectedIndex;
                project.DC = project.Difficulty.GetDC();
            }
            project.Commission = _commissionBox.Text.Trim();
            project.Repeat = project.CanRepeat && _repeatCheck.Checked;

            if (string.Equals(project.Name, "Trade Fair", StringComparison.OrdinalIgnoreCase))
            {
                using var focusDialog = new TradeFairFocusDialog(_building.Level);
                if (focusDialog.ShowDialog(this) != DialogResult.OK)
                    return;

                var focus = focusDialog.SelectedResource;
                project.FairFocusResource = focus;
                int amount = ProjectResolutionService.RollTradeFairFocusAmount(focus);
                project.ExpectedReturn = amount > 0
                    ? new List<ResourceCost> { new ResourceCost { ResourceType = focus, Amount = amount } }
                    : new List<ResourceCost>();
            }
            else if (string.Equals(project.Name, "Establish Trade Route", StringComparison.OrdinalIgnoreCase))
            {
                using var picker = new TradeDestinationPickerDialog(_stronghold);
                if (picker.ShowDialog(this) != DialogResult.OK || picker.SelectedDestination == null)
                    return;

                var dest = picker.SelectedDestination;
                if (TradeService.HasOpenRouteTo(_stronghold, dest.Id))
                {
                    MessageBox.Show($"A route to {dest.Name} is already open.", "Destination",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (TradeService.HasPendingEstablish(_stronghold, dest.Id, _building.Id))
                {
                    MessageBox.Show($"Another Trade Office is already establishing a route to {dest.Name}.",
                        "Destination", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                project.TradeDestinationId = dest.Id;
                project.CustomDestination = dest;
                project.Duration = Math.Max(1, dest.DistanceWeeks);
                project.TimeRemaining = project.Duration;
            }
            else if (string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase))
            {
                var route = SelectedRoute();
                if (route == null || !TradeService.CanSendCaravan(route, _stronghold))
                {
                    string message = route != null && TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine)
                        ? "This settlement is under quarantine. No caravan can leave until it lifts."
                        : "Select an open route that is not already carrying a caravan.";
                    MessageBox.Show(message, "Route", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using var cargoDialog = new TradeMissionCargoDialog(
                    route, _stronghold, _allNPCs, _availableResources, workers, _building, project);
                if (cargoDialog.ShowDialog(this) != DialogResult.OK)
                    return;

                project.TradeRouteId = route.Id;
                project.CargoOut = cargoDialog.CargoOut;
                project.RequestedReturns = cargoDialog.RequestedReturns;
                project.ExpectedReturn = cargoDialog.ExpectedReturn;
                project.InitialCost = cargoDialog.CargoOut;
                project.Duration = route.DistanceWeeks;
                project.TimeRemaining = project.Duration;
            }

            if ((project.IsTradeMission || project.IsEstablishTradeRoute) &&
                !TradeGuidance.CanLaunch(_stronghold, _building, project))
            {
                MessageBox.Show("The office, workers or destination are no longer available. Reopen Projects to review the current choices.",
                    "Trade unavailable", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!_building.StartProject(project, _availableResources))
            {
                MessageBox.Show("Failed to start project. Check resources and building status.", "Project Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!string.IsNullOrEmpty(project.TradeRouteId))
            {
                var occupied = _stronghold.TradeRoutes.Find(r => r.Id == project.TradeRouteId);
                if (occupied != null)
                {
                    TradeService.EnsureRouteStock(occupied);
                    occupied.ActiveMissionProjectId = project.Id;
                }
            }

            var gold = _availableResources.Find(r => r.Type == ResourceType.Gold);
            if (gold != null)
                _stronghold.Treasury = gold.Amount;

            SelectedProject = project;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
