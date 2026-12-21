using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms;

internal enum ForecastDestination { None, Building, Rations, Payroll, Trade }

internal sealed class ResourceForecastDialog : Form
{
    private readonly Panel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true, TabStop = true };
    private readonly TableLayoutPanel body = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
    private readonly Font heading;
    public ForecastDestination Destination { get; private set; }
    public string? TargetId { get; private set; }

    private static string Weeks(long count) => count == 1 ? "week" : "weeks";

    public static string Summary(ResourceTrend trend, bool archived = false)
    {
        string rates = archived ? "saved rates" : "current rates";
        if (trend.Shortfall > 0) return $"Short by {trend.Shortfall} next week";
        return trend.CoveredWeeks is long weeks
            ? $"{weeks} full {Weeks(weeks)} covered at {rates}"
            : $"Not declining at {rates}";
    }

    public ResourceForecastDialog(ResourceForecast forecast, WeeklyReport? report)
    {
        Text = $"{forecast.Type} forecast - " + (forecast.Archived
            ? $"Week {report!.Week}, Year {report.Year} (archived)" : "Live");
        ShowInTaskbar = false;
        DesktopLayout.Dialog(this, new Size(800, 670), new Size(560, 440));
        heading = new Font(Font, FontStyle.Bold);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 3 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var trend = forecast.Trend;
        var title = new Label { AutoSize = true, Dock = DockStyle.Fill, Font = heading, Padding = new Padding(6),
            BackColor = SystemColors.Info, ForeColor = SystemColors.InfoText,
            Text = trend == null ? "Outlook unavailable for this week" : $"{forecast.Type}: {Summary(trend, forecast.Archived)}" };
        layout.Controls.Add(title, 0, 0);
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        scroll.Controls.Add(body);
        layout.Controls.Add(scroll, 0, 1);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        var close = new Button { Text = "Close", AutoSize = true, Padding = new Padding(6, 2, 6, 2), DialogResult = DialogResult.Cancel };
        actions.Controls.Add(close);
        CancelButton = close;
        layout.Controls.Add(actions, 0, 2);
        Controls.Add(layout);
        ActiveControl = close;

        if (trend == null) return;
        Row($"Stock: {trend.Stock}     In: {trend.Production}/wk     Out: {trend.Consumption}/wk     Net: {trend.Net:+0;-0;0}/wk");
        Row($"After one week: {trend.Projected} in stock. " + (trend.Shortfall > 0
            ? $"Unmet demand: {trend.Shortfall} {forecast.Type}." : "The listed weekly costs are covered."));
        if (trend.FirstGap is long first)
            Row($"At unchanged rates: {first - 1} full {Weeks(first - 1)} covered. First gap in week {first} of the forecast.");
        if (forecast.Archived)
        {
            Row("Based only on the stock and rates saved for this week.", section: true);
            return;
        }

        if (forecast.Type == ResourceType.Food)
            actions.Controls.Add(Link("Manage rations", ForecastDestination.Rations));
        if (forecast.Payroll != null || forecast.Shortages.Count > 0)
            actions.Controls.Add(Link("Manage payroll", ForecastDestination.Payroll));
        actions.Controls.Add(Link("Trade", ForecastDestination.Trade, forecast.Cargo.FirstOrDefault()?.RouteId));
        AddChecks(forecast);
        Row("Scheduled cargo - not included in weekly rates", section: true);
        if (forecast.Cargo.Count == 0) Row($"No incoming {forecast.Type} scheduled.");
        foreach (var cargo in forecast.Cargo)
        {
            string amount = cargo.Expected is long expected ? $"{expected} {forecast.Type} expected" : "Amount not known yet";
            string risk = cargo.Bandits ? "Bandits increase the risk of loss." : "Stock limits or losses can reduce delivery.";
            Row($"{cargo.Name}: {amount}, {cargo.Weeks} {Weeks(cargo.Weeks)} remaining. {risk}",
                cargo.RouteId == null ? null : Link("View route", ForecastDestination.Trade, cargo.RouteId));
        }
        Row("Weekly sources and costs - largest first", section: true);
        if (forecast.Causes.Count == 0) Row("No source breakdown available.");
        foreach (var cause in forecast.Causes)
        {
            string expiry = cause.WeeksLeft is int weeks ? $" - ends after {weeks} {Weeks(weeks)}" : "";
            Row($"{cause.Change:+0;-0;0}/wk   {cause.Name}{expiry}",
                cause.BuildingId == null ? null : Link("View building", ForecastDestination.Building, cause.BuildingId));
        }
        Row("One-time changes", section: true);
        if (forecast.SinceReport is long delta) Row($"Stock change since the last report: {delta:+0;-0;0} (already included).");
        Row("Purchases and adjustments change stock once. This estimate holds rates constant, even when a source expires. It assumes no future events or project rewards.");
    }

    private void AddChecks(ResourceForecast forecast)
    {
        if (forecast.Type == ResourceType.Food)
        {
            Row("Current food check", section: true);
            Row((forecast.FoodShortage ? "Food shortage. Incoming cargo cannot clear this check." : "Stores and production cover consumption.")
                + $" Starving now: {forecast.Starving}.");
        }
        if (forecast.Payroll is { } pay)
        {
            Row("Current payroll check", section: true);
            Row($"{pay.Available} gold available, {pay.Needed} needed. " +
                (pay.HasShortfall ? $"Payroll shortfall: {pay.Shortfall}." : "Payroll covered."));
            Row(forecast.StructuralBankruptcy ? "Structural bankruptcy: protected costs exceed available gold and no cuts remain."
                : "Structural bankruptcy check: not triggered.");
        }
        if (!UpkeepService.IsOperatingMaterial(forecast.Type)) return;
        Row("Current material allocation", section: true);
        if (forecast.Shortages.Count > 0) Row("Shut sites are excluded from the weekly rates above.");
        if (forecast.Shortages.Count == 0) Row($"No site is shut down for lack of {forecast.Type}.");
        foreach (var shortage in forecast.Shortages)
            Row($"{shortage.Site.Name} is shut down: {shortage.Gap.Have} available after earlier sites, " +
                $"{shortage.Gap.Need} needed. Short by {shortage.Gap.Short}.",
                Link("View building", ForecastDestination.Building, shortage.Site.Id));
    }

    private Button Link(string text, ForecastDestination destination, string? id = null)
    {
        var button = new Button { AutoSize = true, Text = text, Padding = new Padding(6, 2, 6, 2) };
        button.Click += (_, _) =>
        {
            Destination = destination;
            TargetId = id;
            DialogResult = DialogResult.OK;
        };
        return button;
    }

    private void Row(string text, Button? link = null, bool section = false)
    {
        int row = body.RowCount++;
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var label = new Label { AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(4), Text = text,
            Font = section ? heading : Font, BackColor = section ? SystemColors.ControlLight : SystemColors.Control };
        body.Controls.Add(label, 0, row);
        if (link == null) body.SetColumnSpan(label, 2);
        else body.Controls.Add(link, 1, row);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is not (Keys.PageDown or Keys.PageUp)) return base.ProcessCmdKey(ref msg, keyData);
        int step = Math.Max(Font.Height, scroll.ClientSize.Height - Font.Height);
        scroll.AutoScrollPosition = new Point(0, Math.Max(0, -scroll.AutoScrollPosition.Y + (keyData == Keys.PageDown ? step : -step)));
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) heading?.Dispose();
        base.Dispose(disposing);
    }
}
