using System.Collections.Frozen;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services;

internal enum AssignmentOperation { Regular, Crew, Project }
internal enum AssignmentEffect { Workforce, Crew, Project, MaterialShortage, MaterialsRestored }
internal enum DraftIssue { IneligibleWorker, WorkerLimit, MissingProject, SiteUnavailable, InsufficientResources }

internal record AssignmentDraft(string BuildingId, AssignmentOperation Operation,
    IReadOnlyList<string> WorkerIds, Project? Project = null);

internal record BaseRate(int Production, int Wages, int OtherUpkeep)
{
    public int Net => Production - Wages - OtherUpkeep;
}

internal record AssignmentMeasures(IReadOnlyDictionary<ResourceType, BaseRate> Rates,
    int? ConstructionPoints, int EligibleProjectWorkers, int ActiveProjectWorkers,
    int Defense, int Perception, int FightersAway, IReadOnlySet<string> Shuttered);

internal record SiteEffect(string BuildingId, AssignmentEffect Reason);
internal record AssignmentPreview(AssignmentMeasures Before, AssignmentMeasures? After,
    IReadOnlyList<SiteEffect> Effects, IReadOnlyDictionary<ResourceType, int>? OneTimeCost,
    bool CargoPending, bool DestinationPending, DraftIssue? Issue, IReadOnlyList<string> CommitWorkerIds);

// One instance per dialog. Neither the opening snapshot nor the caller's draft is a work buffer.
internal sealed class AssignmentPreviewService(Stronghold hold)
{
    private readonly Stronghold opening = CopyInputs(hold);
    private readonly Dictionary<string, AssignmentMeasures> baselines = new();

    public AssignmentPreview Compare(AssignmentDraft draft)
    {
        var site = opening.Buildings.Single(b => b.Id == draft.BuildingId);
        if (!baselines.TryGetValue(site.Id, out var before))
        {
            var baseline = CopyInputs(opening);
            before = Measure(baseline, baseline.Buildings.Single(b => b.Id == site.Id));
            baselines.Add(site.Id, before);
        }
        var work = CopyInputs(opening);
        var target = work.Buildings.Single(b => b.Id == draft.BuildingId);
        var ids = draft.WorkerIds.Distinct().ToList();
        var effects = new List<SiteEffect>();
        var project = draft.Operation == AssignmentOperation.Project ? draft.Project : null;
        bool cargoPending = project != null && (project.IsTradeMission || project.RequiresCargo)
            && project.CargoOut.Count == 0;
        bool destinationPending = project != null && (project.IsEstablishTradeRoute || project.RequiresDestination)
            && !(project.IsTradeMission && !string.IsNullOrEmpty(project.TradeRouteId))
            && string.IsNullOrEmpty(project.TradeDestinationId) && project.CustomDestination == null;
        var costs = project is { IsTradeMission: true, CargoOut.Count: > 0 }
            ? project.CargoOut : project?.InitialCost;
        var oneTime = cargoPending ? null : costs?.GroupBy(c => c.ResourceType)
            .ToDictionary(g => g.Key, g => g.Sum(c => c.Amount));

        AssignmentPreview Invalid(DraftIssue issue) =>
            new(before, null, [], oneTime, cargoPending, destinationPending, issue, []);

        bool Eligible(string id)
        {
            var npc = work.NPCs.Find(n => n.Id == id);
            if (npc == null) return false;
            // The picker lists assigned residents. Ability to keep working is a separate measure.
            if (draft.Operation == AssignmentOperation.Project)
                return target.AssignedWorkers.Contains(id);
            if (npc.Assignment.Type == AssignmentType.Unassigned) return true;
            return npc.Assignment.Type == AssignmentType.Building && npc.Assignment.TargetId == target.Id
                && target.DedicatedConstructionCrew.Contains(id) == (draft.Operation == AssignmentOperation.Crew);
        }

        if (draft.Operation == AssignmentOperation.Regular)
            ids = (target.CurrentProject?.AssignedWorkers ?? []).Union(ids).ToList();
        if (!ids.All(Eligible)) return Invalid(DraftIssue.IneligibleWorker);
        switch (draft.Operation)
        {
            case AssignmentOperation.Regular:
                // SetWorkers retains the Steward independently of the command's slot list.
                if (target.TypeName == "Keep")
                    ids.RemoveAll(id => work.NPCs.Exists(n => n.Id == id && n.Title == "Steward"
                        && n.Assignment.Type == AssignmentType.Building && n.Assignment.TargetId == target.Id));
                if (ids.Count > target.GetWorkerSlots()) return Invalid(DraftIssue.WorkerLimit);
                GameStateService.SetWorkers(target, work.NPCs, ids);
                if (!target.AssignedWorkers.ToHashSet().SetEquals(site.AssignedWorkers))
                    effects.Add(new(target.Id, AssignmentEffect.Workforce));
                break;
            case AssignmentOperation.Crew:
                if (ids.Count > 5) return Invalid(DraftIssue.WorkerLimit);
                GameStateService.SetCrew(target, work.NPCs, ids);
                if (!ids.ToHashSet().SetEquals(site.DedicatedConstructionCrew))
                    effects.Add(new(target.Id, AssignmentEffect.Crew));
                break;
            case AssignmentOperation.Project:
                if (project == null) return Invalid(DraftIssue.MissingProject);
                if (!target.IsFunctional() || target.CurrentProject != null) return Invalid(DraftIssue.SiteUnavailable);
                if (ids.Count < Math.Max(1, project.MinWorkers) || (project.MaxWorkers > 0 && ids.Count > project.MaxWorkers))
                    return Invalid(DraftIssue.WorkerLimit);
                var launch = CopyProject(project);
                launch.AssignedWorkers = ids;
                launch.InitialCost = costs!.Select(c => new ResourceCost
                    { ResourceType = c.ResourceType, Amount = c.Amount }).ToList();
                if (!target.StartProject(launch, work.Resources)) return Invalid(DraftIssue.InsufficientResources);
                effects.Add(new(target.Id, AssignmentEffect.Project));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(draft));
        }

        var after = Measure(work, target);
        foreach (var id in after.Shuttered.Except(before.Shuttered))
            effects.Add(new(id, AssignmentEffect.MaterialShortage));
        foreach (var id in before.Shuttered.Except(after.Shuttered))
            if (UpkeepService.IsStaffed(work.Buildings.Single(b => b.Id == id)))
                effects.Add(new(id, AssignmentEffect.MaterialsRestored));
        return new(before, after, effects, oneTime, cargoPending, destinationPending, null, ids.AsReadOnly());
    }

    private static AssignmentMeasures Measure(Stronghold work, Building target)
    {
        var (operable, wages) = GameStateService.UpdateRates(work, (b, workers) => b.UpdateBaseProduction(workers));
        var rates = work.Resources.ToFrozenDictionary(r => r.Type, r =>
        {
            int salary = r.Type == ResourceType.Gold ? wages : 0;
            return new BaseRate(r.WeeklyProduction, salary, r.WeeklyConsumption - salary);
        });
        var shuttered = work.Buildings.Where(b => UpkeepService.IsStaffed(b) && !operable.Contains(b.Id))
            .Select(b => b.Id).ToFrozenSet();
        var defense = CombatService.Calculate(work);
        int away = work.NPCs.Count(n => CombatService.CanFightAtHome(n) && CombatService.IsAway(n, work));
        var eligible = work.NPCs.Where(n => target.AssignedWorkers.Contains(n.Id)
            && GameStateService.CanWorkProject(n)).ToList();
        int assigned = eligible.Count(n => target.CurrentProject?.AssignedWorkers.Contains(n.Id) == true);
        int? points = null;
        if (target.ConstructionStatus is BuildingStatus.Planning or BuildingStatus.UnderConstruction
            or BuildingStatus.Repairing or BuildingStatus.Upgrading)
        {
            // Planning uses the first working week's crew rate, without advancing or spending magic.
            if (target.ConstructionStatus == BuildingStatus.Planning)
                target.ConstructionStatus = BuildingStatus.UnderConstruction;
            target.UpdateConstructionProgress(work.NPCs);
            points = target.WeeklyConstructionPoints;
        }
        return new(rates, points, eligible.Count - assigned, assigned, defense.TotalDefense,
            defense.Perception, away, shuttered);
    }

    private static Project CopyProject(Project p) =>
        new() { Id = p.Id, Name = p.Name, AssignedWorkers = [.. p.AssignedWorkers] };

    private static List<EventResourceEffect> CopyEffects(List<EventResourceEffect>? effects) =>
        (effects ?? []).Select(e => new EventResourceEffect { ResourceType = e.ResourceType, Amount = e.Amount }).ToList();

    // Project only the data read by rates, construction and defense. In particular, event
    // accounting consumes pending effects, so even those lists must be private to a calculation.
    private static Stronghold CopyInputs(Stronghold source) => new()
    {
        NPCs = source.NPCs.Select(n => n.CopyForAssignment()).ToList(),
        Buildings = source.Buildings.Select(b => new Building(b.TypeName)
        {
            Id = b.Id, Name = b.Name, Level = b.Level, WorkerSlots = b.WorkerSlots,
            Condition = b.Condition, ConstructionStatus = b.ConstructionStatus,
            RequiredConstructionPoints = b.RequiredConstructionPoints,
            CurrentConstructionPoints = b.CurrentConstructionPoints,
            AssignedWorkers = [.. b.AssignedWorkers], DedicatedConstructionCrew = [.. b.DedicatedConstructionCrew],
            CurrentProject = b.CurrentProject == null ? null : CopyProject(b.CurrentProject)
        }).ToList(),
        Resources = source.Resources.Select(r => new Resource { Id = r.Id, Type = r.Type, Amount = r.Amount }).ToList(),
        StandingAdjustments = (source.StandingAdjustments ?? []).Select(a => new StandingAdjustment
        {
            Id = a.Id, Name = a.Name, UntilRemoved = a.UntilRemoved, WeeksRemaining = a.WeeksRemaining,
            IsIncome = a.IsIncome, ResourceType = a.ResourceType, Amount = a.Amount
        }).ToList(),
        ActiveEvents = (source.ActiveEvents ?? []).Select(e => new ActiveStrongholdEvent
        {
            Id = e.Id, Name = e.Name, UntilRemoved = e.UntilRemoved, WeeksRemaining = e.WeeksRemaining,
            PerceptionModifier = e.PerceptionModifier, WeeklyResources = CopyEffects(e.WeeklyResources),
            PendingWeeklyResources = CopyEffects(e.PendingWeeklyResources)
        }).ToList()
    };
}
