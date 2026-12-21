using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms;

internal sealed class AssignmentImpact : TableLayoutPanel
{
    private readonly AssignmentPreviewService session;
    private readonly Dictionary<string, string> sites;
    private readonly Label summary = new()
    {
        AutoSize = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false, Text = "Select a project to compare assignments."
    };
    private readonly Button details = new()
    {
        AutoSize = true, Text = "Impact details", Padding = new Padding(6, 2, 6, 2),
        Anchor = AnchorStyles.Right, Enabled = false
    };
    private AssignmentPreview? result;
    private string context = "";
    internal IReadOnlyList<string> CommitWorkerIds => result?.CommitWorkerIds ?? [];

    internal AssignmentImpact(Stronghold hold)
    {
        session = new AssignmentPreviewService(hold);
        sites = hold.Buildings.ToDictionary(b => b.Id, b => b.Name);
        Dock = DockStyle.Fill;
        AutoSize = true;
        Padding = new Padding(6, 2, 6, 2);
        BackColor = SystemColors.ControlLight;
        ColumnCount = 2;
        RowCount = 1;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(summary, 0, 0);
        Controls.Add(details, 1, 0);
        details.Click += (_, _) =>
        {
            if (result == null) return;
            using var dialog = CreateDetails(result);
            dialog.ShowDialog(FindForm());
            details.Focus();
        };
    }

    internal void Clear()
    {
        result = null;
        details.Enabled = false;
        summary.Text = "Select a project to compare assignments.";
    }

    internal AssignmentPreview ShowDraft(AssignmentDraft draft)
    {
        result = session.Compare(draft);
        context = sites[draft.BuildingId];
        if (draft.Project != null) context += $" - {draft.Project.Name}";
        summary.Text = Describe(result, draft);
        details.Enabled = true;
        return result;
    }

    private static string Cost(AssignmentPreview p) => p.OneTimeCost == null ? "Not known yet" :
        p.OneTimeCost.Count == 0 ? "None" : string.Join(", ", p.OneTimeCost.Select(c => $"{c.Value} {c.Key}"));

    private static string Signed(long value) => value.ToString("+0;-0;0");

    private static string Describe(AssignmentPreview p, AssignmentDraft draft)
    {
        if (p.After is not { } a)
            return p.Issue switch
            {
                DraftIssue.WorkerLimit when draft.Project is { } project =>
                    draft.WorkerIds.Count < Math.Max(1, project.MinWorkers)
                        ? project.MinWorkers <= 1 ? "Select a worker to compare." : $"Select at least {project.MinWorkers} workers to compare."
                        : project.MaxWorkers == 1 ? "Select only one worker." : $"Select no more than {project.MaxWorkers} workers.",
                DraftIssue.WorkerLimit => "Too many workers for the available slots.",
                DraftIssue.InsufficientResources => $"Insufficient resources. One-time cost: {Cost(p)}.",
                DraftIssue.SiteUnavailable => "This site cannot start a project.",
                _ => "This assignment is unavailable."
            };
        if (p.Effects.Count == 0) return "No change";

        var b = p.Before;
        var changes = new List<string>();
        void Add(string measure, int old, int next, string unit = "")
        {
            if (old != next) changes.Add($"{measure} {Signed((long)next - old)}{unit}");
        }
        int stopped = p.Effects.Count(e => e.Reason == AssignmentEffect.MaterialShortage);
        if (stopped > 0) changes.Add(stopped == 1 ? "Material shortage: 1 site shuttered" : $"Material shortage: {stopped} sites shuttered");
        if (draft.Project != null && a.ActiveProjectWorkers < Math.Max(1, draft.Project.MinWorkers))
            changes.Add("Too few able workers to continue");
        if (b.Rates.TryGetValue(ResourceType.Food, out var food) &&
            a.Rates.TryGetValue(ResourceType.Food, out var nextFood))
            Add("Food net", food.Net, nextFood.Net, "/wk");
        Add("Defense", b.Defense, a.Defense);
        Add("Perception", b.Perception, a.Perception);
        if (a.ConstructionPoints is int points)
            Add("Construction", b.ConstructionPoints ?? 0, points, " pts/wk");
        foreach (var type in Enum.GetValues<ResourceType>().Where(t => t != ResourceType.Gold && t != ResourceType.Food))
            if (b.Rates.TryGetValue(type, out var old) && a.Rates.TryGetValue(type, out var next))
                Add($"{type} net", old.Net, next.Net, "/wk");
        if (b.Rates.TryGetValue(ResourceType.Gold, out var gold) && a.Rates.TryGetValue(ResourceType.Gold, out var nextGold))
        {
            Add("Wages", gold.Wages, nextGold.Wages, " gold/wk");
            Add("Gold net", gold.Net, nextGold.Net, "/wk");
        }
        Add("Available project workers", b.EligibleProjectWorkers, a.EligibleProjectWorkers);
        if (changes.Count == 0) changes.Add("No rate change");
        string text = "Base impact: " + string.Join("  |  ", changes.Take(2));
        if (CombatService.IsAwayProject(draft.Project?.Name))
            text += $"  |  Workers away: {p.CommitWorkerIds.Count}";
        if (p.CargoPending) text += "  |  Cargo excluded";
        else if (p.OneTimeCost?.Count > 0) text += $"  |  One-time cost: {Cost(p)}";
        if (p.DestinationPending) text += "  |  Destination pending";
        return text;
    }

    private Form CreateDetails(AssignmentPreview p)
    {
        var form = new Form { Text = "Impact details", ShowInTaskbar = false };
        DesktopLayout.Dialog(form, new Size(820, 690), new Size(620, 480));
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(10) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { AutoSize = true, Dock = DockStyle.Fill,
            Text = "Base rates, before random morale effects. Changes are relative to opening the dialog." }, 0, 0);
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
            GridLines = true, MultiSelect = false, AccessibleName = "Assignment comparison" };
        foreach (string title in new[] { "Measure", "Before", "After", "Change" }) list.Columns.Add(title);
        DesktopLayout.Columns(list, 43, 19, 19, 19);
        var b = p.Before;
        var a = p.After;
        void Row(string name, int old, int? next)
        {
            var item = new ListViewItem(new[] { name, old.ToString(), next?.ToString() ?? "-",
                next.HasValue ? Signed((long)next.Value - old) : "-" });
            if (next.HasValue && next != old) item.BackColor = SystemColors.Info;
            list.Items.Add(item);
        }
        if (b.ConstructionPoints is int points) Row("Construction pts/wk", points, a?.ConstructionPoints);
        Row("Defense", b.Defense, a?.Defense);
        Row("Perception", b.Perception, a?.Perception);
        Row("Fighters away", b.FightersAway, a?.FightersAway);
        Row("Available project workers", b.EligibleProjectWorkers, a?.EligibleProjectWorkers);
        Row("Able project staff", b.ActiveProjectWorkers, a?.ActiveProjectWorkers);
        foreach (var (type, old) in b.Rates.OrderBy(r => r.Key))
        {
            var next = a?.Rates[type];
            Row($"{type} net/wk", old.Net, next?.Net);
            Row($"{type} output/wk", old.Production, next?.Production);
            if (type == ResourceType.Gold) Row("Wages (gold/wk)", old.Wages, next?.Wages);
            Row($"{type} other upkeep/wk", old.OtherUpkeep, next?.OtherUpkeep);
        }
        layout.Controls.Add(list, 0, 1);

        var notes = new List<string> { summary.Text, context };
        if (a == null) notes.Add("After and change: Not known yet.");
        if (p.CargoPending) notes.Add("Cargo cost: Not known yet. Outgoing goods are excluded.");
        if (p.DestinationPending) notes.Add("Destination and travel time: Not known yet.");
        if (p.OneTimeCost != null || p.CargoPending) notes.Add("No project rewards or deliveries included.");
        foreach (var effect in p.Effects)
        {
            string reason = effect.Reason switch
            {
                AssignmentEffect.MaterialShortage => "Not enough materials after allocation. Output and upkeep stop.",
                AssignmentEffect.MaterialsRestored => "Materials available again. Operations resume.",
                AssignmentEffect.Crew => "Crew changed. Points include regular workers, not one-time magic.",
                AssignmentEffect.Project => "Project staff leave regular production. Wages are included while operating.",
                _ => "Regular workforce changed. Staff and skills affect output and upkeep."
            };
            notes.Add($"{sites[effect.BuildingId]}: {reason}");
        }
        layout.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical, AccessibleName = "Affected sites and reasons",
            Text = string.Join(Environment.NewLine, notes) }, 0, 2);
        var close = new Button { Text = "Close", DialogResult = DialogResult.Cancel };
        layout.Controls.Add(DesktopLayout.Actions(close), 0, 3);
        form.Controls.Add(layout);
        form.AcceptButton = form.CancelButton = close;
        return form;
    }
}
