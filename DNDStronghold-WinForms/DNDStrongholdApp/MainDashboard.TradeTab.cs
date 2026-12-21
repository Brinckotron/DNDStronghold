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
    private bool _refreshingRoutes;
    private readonly Label _tradeHint = new() { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _dispatchHint = new() { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false };
    private readonly Button _tradeNext = new() { AutoSize = true, Anchor = AnchorStyles.Right, Padding = new Padding(6, 2, 6, 2) };
    private readonly Button _switchTradePage = new() { AutoSize = true, Anchor = AnchorStyles.Right };
    private Action? _showTradePage;
    private void ShowTradeInTab(string? routeId = null)
    {
        _tabControl.SelectedIndex = 4;
        var routes = FindControl<ListView>(_tabControl.TabPages[4], "TradeRoutesList");
        if (routes == null) return;
        routes.Focus();
        if (routeId == null) return;
        foreach (ListViewItem item in routes.Items)
        {
            if (!Equals(item.Tag, routeId)) continue;
            routes.SelectedItems.Clear();
            item.Selected = item.Focused = true;
            item.EnsureVisible();
            break;
        }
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
        DesktopLayout.Split(layout, 48, 49, 46);
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 29F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 71F));

        var eventsBox = new GroupBox { Text = "Market events", Dock = DockStyle.Fill, Tag = "TradeEventsBox" };
        var eventsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1,
            Tag = "TradeEventsLayout"
        };
        eventsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        eventsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        eventsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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
            AutoSize = true,
            Dock = DockStyle.Fill,
            Tag = "ManageMarketEventsButton",
            Visible = _gameStateService.DMMode,
            Margin = new Padding(0, 4, 0, 0)
        };
        manageEventsButton.Click += (_, _) => ShowMarketEvents();
        eventsLayout.Controls.Add(eventsList, 0, 0);
        eventsLayout.Controls.Add(manageEventsButton, 0, 1);
        eventsBox.Controls.Add(eventsLayout);
        DesktopLayout.Columns(eventsList, 90, 10);
        layout.Controls.Add(eventsBox, 0, 0);
        layout.SetColumnSpan(eventsBox, 2);

        var routesBox = new GroupBox { Text = "Established routes", Dock = DockStyle.Fill };
        var routesLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        routesLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        routesLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        routesLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        routesLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var routesList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false,
            Tag = "TradeRoutesList"
        };
        routesList.Columns.Add("Name", 130);
        routesList.Columns.Add("Type", 70);
        routesList.Columns.Add("Distance", 70);
        routesList.Columns.Add("Status", 70);
        routesList.Columns.Add("Demand", 110);
        routesList.Columns.Add("Caravan", 140);
        routesList.Columns.Add("Send", 70);
        DesktopLayout.Columns(routesList, 19, 12, 14, 13, 14, 18, 10);
        routesList.SelectedIndexChanged += TradeRoutesList_SelectedIndexChanged;
        routesList.MouseClick += TradeRoutesList_MouseClick;
        routesList.DoubleClick += (_, _) => SendCaravanForSelectedRoute();
        var sendButton = new Button
        {
            Text = "Send caravan",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Tag = "SendCaravanButton",
            Enabled = false
        };
        sendButton.Click += (_, _) => SendCaravanForSelectedRoute();
        var editButton = new Button
        {
            Text = "Edit route",
            AutoSize = true,
            Padding = new Padding(12, 2, 12, 2),
            Dock = DockStyle.Fill,
            Tag = "EditTradeRouteButton",
            Visible = _gameStateService.DMMode,
            Enabled = false
        };
        editButton.Click += (_, _) => EditSelectedTradeRoute();
        var routeButtons = DesktopLayout.Actions(sendButton, editButton);
        routeButtons.FlowDirection = FlowDirection.LeftToRight;
        routesLayout.Controls.Add(routesList, 0, 0);
        routesLayout.Controls.Add(_dispatchHint, 0, 1);
        routesLayout.Controls.Add(routeButtons, 0, 2);
        routesBox.Controls.Add(routesLayout);
        layout.Controls.Add(routesBox, 0, 1);

        var detailBox = new GroupBox { Text = "Route details", Dock = DockStyle.Fill };
        var detailLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
        detailLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        detailLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        detailLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 51F));
        detailLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 49F));
        var guidance = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1 };
        guidance.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        guidance.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        guidance.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        guidance.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        guidance.Controls.Add(_tradeHint, 0, 0);
        guidance.Controls.Add(_tradeNext, 1, 0);
        guidance.Controls.Add(_switchTradePage, 2, 0);
        _tradeNext.Click += (_, _) => FollowTradeGuidance();
        detailLayout.Controls.Add(guidance, 0, 0);
        var summaryBody = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var summaries = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
        summaries.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        summaryBody.Controls.Add(summaries);
        var routeSummary = new Label
        {
            Dock = DockStyle.Fill,
            Tag = "TradeRouteSummaryLabel",
            AutoSize = true,
            UseMnemonic = false,
            Padding = new Padding(4, 4, 4, 0),
            Text = "Select a route."
        };
        var caravanSummary = new Label
        {
            Dock = DockStyle.Fill,
            Tag = "TradeCaravanSummaryLabel",
            AutoSize = true,
            UseMnemonic = false,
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
        summaries.Controls.Add(routeSummary, 0, 0);
        summaries.Controls.Add(caravanSummary, 0, 1);
        detailLayout.Controls.Add(summaryBody, 0, 1);
        detailLayout.Controls.Add(ratesList, 0, 2);
        bool compact = false, showRates = false;
        void ShowPage()
        {
            bool selected = routesList.SelectedItems.Count > 0;
            bool ratesOnly = compact && selected && showRates;
            bool detailsOnly = !selected || (compact && !showRates);
            detailLayout.SuspendLayout();
            try
            {
                _switchTradePage.Visible = compact && selected;
                _switchTradePage.Text = ratesOnly ? "Show details" : "Show rates";
                summaryBody.Visible = !ratesOnly;
                ratesList.Visible = !detailsOnly;
                detailLayout.RowStyles[1].Height = ratesOnly ? 0 : 51;
                detailLayout.RowStyles[2].Height = detailsOnly ? 0 : 49;
            }
            finally { detailLayout.ResumeLayout(true); }
        }
        DesktopLayout.Adapt(layout, view =>
        {
            compact = view == DesktopView.Compact;
            ShowPage();
        });
        _switchTradePage.Click += (_, _) => { showRates = !showRates; ShowPage(); };
        _showTradePage = ShowPage;
        detailBox.Controls.Add(detailLayout);
        DesktopLayout.Columns(ratesList, 17, 11, 11, 15, 16, 30);

        layout.Controls.Add(detailBox, 1, 1);
        tab.Controls.Add(layout);
    }

    private void RefreshTradeTab()
    {
        if (_tabControl.TabPages.Count < 5) return;
        var tradeTab = _tabControl.TabPages[4];
        var routesList = FindControl<ListView>(tradeTab, "TradeRoutesList");
        var eventsList = FindControl<ListView>(tradeTab, "TradeEventsList");
        if (routesList == null) return;

        string? selectedId = routesList.SelectedItems.Count > 0 ? routesList.SelectedItems[0].Tag as string : null;
        _refreshingRoutes = true;
        routesList.BeginUpdate();
        try
        {
            routesList.Items.Clear();
            FillTradeRoutes(routesList);
        }
        finally
        {
            routesList.EndUpdate();
            _refreshingRoutes = false;
        }

        var selected = routesList.Items.Cast<ListViewItem>().FirstOrDefault(i => Equals(i.Tag, selectedId))
            ?? routesList.Items.Cast<ListViewItem>().FirstOrDefault();
        if (selected != null)
        {
            selected.Selected = selected.Focused = true;
            selected.EnsureVisible();
        }
        else ShowSelectedTradeRoute();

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
    }

    private void FillTradeRoutes(ListView routesList)
    {
        bool staffed = TradeGuidance.Office(_stronghold, TradeGuidance.Mission, _gameStateService.DMMode).Step == TradeStep.Dispatch;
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
            bool canSend = staffed && TradeService.CanSendCaravan(route, _stronghold);
            item.UseItemStyleForSubItems = false;
            var sendCell = item.SubItems.Add(canSend ? "Send" : "—");
            if (canSend)
                sendCell.ForeColor = Color.RoyalBlue;
            item.Tag = route.Id;
            if (route.Status == TradeRouteStatus.Closed) item.ForeColor = Color.Gray;
            else if (TradeService.HasRouteEvent(_stronghold, route, TradeMarketEventKind.Quarantine))
                item.ForeColor = Color.DimGray;
            routesList.Items.Add(item);
        }
    }

    private void TradeRoutesList_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (!_refreshingRoutes) ShowSelectedTradeRoute();
    }

    private void TradeRoutesList_MouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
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
        var action = TradeGuidance.Dispatch(_stronghold, routeId, _gameStateService.DMMode);
        if (action.Step != TradeStep.Dispatch) return;
        ChooseTradeOffice(action, TradeGuidance.Mission, routeId);
    }

    private void FollowTradeGuidance()
    {
        var action = TradeGuidance.Office(_stronghold, TradeGuidance.Establish, _gameStateService.DMMode);
        if (action.Step == TradeStep.Build)
        {
            _tabControl.SelectedIndex = 1;
            FindControl<Button>(_tabControl.TabPages[1], "AddBuildingButton")?.Focus();
            return;
        }
        if (action.Step == TradeStep.Establish)
        {
            ChooseTradeOffice(action, TradeGuidance.Establish, null);
            return;
        }

        var office = action.Offices[0];
        ShowBuildingInTab(office.Id);
        if (_selectedBuildingId != office.Id) return;
        if (action.Step == TradeStep.Assign)
        {
            ManageWorkforce_Click(_tradeNext, EventArgs.Empty);
            FindControl<Button>(_tabControl.TabPages[1], "WorkforceManageButton")?.Focus();
        }
        if (action.Step == TradeStep.Projects)
        {
            var toggle = FindControl<Button>(_tabControl.TabPages[1], "ProjectsCollapseButton");
            var content = FindControl<Panel>(_tabControl.TabPages[1], "ProjectsContent");
            if (toggle == null || content == null) return;
            if (!content.Visible) toggle.PerformClick();
            toggle.Focus();
            FindControl<Panel>(_tabControl.TabPages[1], "BuildingSections")?.ScrollControlIntoView(content);
        }
    }

    private void ChooseTradeOffice(TradeAction action, string projectName, string? routeId)
    {
        var office = action.Preferred(_selectedBuildingId);
        if (office == null)
        {
            using var picker = new Form { Text = "Choose a Trade Office", ShowInTaskbar = false };
            DesktopLayout.Dialog(picker, new Size(720, 420), new Size(480, 320));
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(10) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var list = new ListView { Dock = DockStyle.Fill, View = View.Details, MultiSelect = false,
                HideSelection = false, FullRowSelect = true, GridLines = true };
            list.Columns.Add("Trade Office");
            list.Columns.Add("Level");
            list.Columns.Add("Workers");
            DesktopLayout.Columns(list, 68, 14, 18);
            foreach (var site in action.Offices)
                list.Items.Add(new ListViewItem(new[] { site.Name, site.Level.ToString(), site.AssignedWorkers.Count.ToString() }) { Tag = site.Id });
            var choose = new Button { Text = "Continue", DialogResult = DialogResult.OK, Enabled = false };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
            list.SelectedIndexChanged += (_, _) => choose.Enabled = list.SelectedItems.Count == 1;
            list.DoubleClick += (_, _) => choose.PerformClick();
            layout.Controls.Add(list, 0, 0);
            layout.Controls.Add(DesktopLayout.Actions(cancel, choose), 0, 1);
            picker.Controls.Add(layout);
            picker.AcceptButton = choose;
            picker.CancelButton = cancel;
            if (picker.ShowDialog(this) != DialogResult.OK || list.SelectedItems.Count == 0) return;
            office = action.Offices.First(b => Equals(b.Id, list.SelectedItems[0].Tag));
        }
        var current = routeId == null ? TradeGuidance.Office(_stronghold, projectName, _gameStateService.DMMode)
            : TradeGuidance.Dispatch(_stronghold, routeId, _gameStateService.DMMode);
        if (current.Step != action.Step || !current.Offices.Contains(office)) return;
        OpenAvailableProjectsDialog(projectName, routeId, checkFirstWorker: true, building: office);
    }

    private void ShowSelectedTradeRoute()
    {
        var tradeTab = _tabControl.TabPages[4];
        var routesList = FindControl<ListView>(tradeTab, "TradeRoutesList");
        var ratesList = FindControl<ListView>(tradeTab, "TradeRatesList");
        var routeSummary = FindControl<Label>(tradeTab, "TradeRouteSummaryLabel");
        var caravanSummary = FindControl<Label>(tradeTab, "TradeCaravanSummaryLabel");
        if (routesList == null || ratesList == null) return;
        _showTradePage?.Invoke();
        var next = TradeGuidance.Office(_stronghold, TradeGuidance.Establish, _gameStateService.DMMode);
        _tradeNext.Text = next.Step switch
        {
            TradeStep.Build => "Build a Trade Office",
            TradeStep.Assign => "Assign workers",
            TradeStep.Projects => "View project",
            TradeStep.Establish => "Establish route",
            _ => "View office"
        };
        _tradeHint.Text = next.Reason;
        _dispatchHint.Text = routesList.Items.Count == 0 ? "No established routes." : "Select a route.";
        ratesList.Items.Clear();
        if (routeSummary != null)
            routeSummary.Text = routesList.Items.Count == 0
                ? "Complete Establish Trade Route to unlock caravan dispatch. You can choose a settlement or create a custom destination."
                : "Select a route.";
        if (caravanSummary != null)
            caravanSummary.Text = "";
        var sendButton = FindControl<Button>(tradeTab, "SendCaravanButton");
        if (sendButton != null)
            sendButton.Enabled = false;
        var editButton = FindControl<Button>(tradeTab, "EditTradeRouteButton");
        if (editButton != null)
            editButton.Enabled = false;
        if (routesList.SelectedItems.Count == 0) return;
        var route = _stronghold.TradeRoutes.Find(r => Equals(r.Id, routesList.SelectedItems[0].Tag));
        if (route == null) return;
        var dispatch = TradeGuidance.Dispatch(_stronghold, route.Id, _gameStateService.DMMode);
        _dispatchHint.Text = dispatch.Reason == next.Reason ? "Resolve the office requirement before dispatch." : dispatch.Reason;
        route = route.CopyForCargo();
        TradeService.EnsureRouteStock(route);
        if (sendButton != null)
            sendButton.Enabled = dispatch.Step == TradeStep.Dispatch;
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
                    $"{TradeGuidance.Progress(project)}\n" +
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
}
