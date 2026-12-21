using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services;

internal enum TradeStep { Build, Inspect, Assign, Projects, Establish, Dispatch, Blocked }

internal record TradeAction(TradeStep Step, string Reason, IReadOnlyList<Building> Offices)
{
    public Building? Preferred(string? selectedId) =>
        Offices.Count == 1 ? Offices[0] : Offices.FirstOrDefault(b => b.Id == selectedId);
}

internal static class TradeGuidance
{
    public const string Establish = "Establish Trade Route";
    public const string Mission = "Trade Mission";

    public static string Progress(Project project) => project.TimeRemaining <= 0
        ? $"{project.Name}: Ready to complete"
        : $"{project.Name}: {project.TimeRemaining} wk left" + (project.Repeat ? " (repeating)" : "");

    private static int Staff(Stronghold hold, Building building) =>
        building.AssignedWorkers.Count(id => hold.NPCs.Exists(n => n.Id == id));

    public static string ProjectSummary(Stronghold hold, Building building, List<Project> options)
    {
        if (building.CurrentProject != null) return Progress(building.CurrentProject);
        if (!building.IsFunctional()) return $"{Status(building)} - projects unavailable";
        if (options.Count == 0) return "No projects at this level";
        int staff = Staff(hold, building);
        if (staff == 0) return "Assign workers to start projects";
        var staffed = options.Where(p => p.MinWorkers <= staff).ToList();
        if (staffed.Count == 0) return $"Need at least {options.Min(p => p.MinWorkers)} workers";
        var usable = staffed.Where(p => !p.IsTradeMission || hold.TradeRoutes.Any(r => TradeService.CanSendCaravan(r, hold))).ToList();
        if (usable.Count == 0) return "No route ready for a caravan";
        int count = usable.Count(p => p.InitialCost.All(c => hold.Resources.Any(r => r.Type == c.ResourceType && r.Amount >= c.Amount)));
        if (count == 0) return "Not enough resources to begin";
        return count == 1 ? "1 project available" : $"{count} projects available";
    }

    private static string Status(Building building) => building.ConstructionStatus == BuildingStatus.UnderConstruction
        ? "Under construction" : building.ConstructionStatus.ToString();

    public static TradeAction Office(Stronghold hold, string projectName, bool dmMode)
    {
        var offices = hold.Buildings.Where(b => b.TypeName == "TradeOffice").ToList();
        if (offices.Count == 0)
        {
            var catalog = BuildingTypeService.GetInstance();
            string reason = !hold.OffersBuildingType("TradeOffice") ||
                !catalog.GetAvailableBuildingTypesExcludingCentral().Contains("TradeOffice")
                ? "Trade Offices are unavailable in this campaign."
                : !dmMode && !hold.KeepAllows("TradeOffice")
                    ? $"A Trade Office requires Keep level {catalog.RequiredKeepLevel("TradeOffice")}."
                    : "Build a Trade Office in Buildings to establish routes and send caravans.";
            return new(TradeStep.Build, reason, []);
        }

        var complete = offices.Where(b => b.IsFunctional()).ToList();
        if (complete.Count == 0)
            return new(TradeStep.Inspect, $"Trade Office: {Status(offices[0])}. An intact office is required.", [offices[0]]);

        var qualified = complete.Select(b => (Site: b, Project: new GetAvailableProjectsCommand(b).Execute()
            .Find(p => string.Equals(p.Name, projectName, StringComparison.OrdinalIgnoreCase))))
            .Where(x => x.Project != null).ToList();
        if (qualified.Count == 0)
            return new(TradeStep.Inspect, $"{projectName} is not offered at the current office level in this campaign.", [complete[0]]);

        var free = qualified.Where(x => x.Site.CurrentProject == null).ToList();
        if (free.Count == 0)
        {
            var busy = qualified.MinBy(x => x.Site.CurrentProject!.TimeRemaining).Site;
            return new(TradeStep.Projects, $"Office busy. {Progress(busy.CurrentProject!)}", [busy]);
        }
        var ready = free.Where(x => Staff(hold, x.Site) >= x.Project!.MinWorkers).Select(x => x.Site).ToList();
        if (ready.Count == 0)
            return new(TradeStep.Assign, $"Assign staff to the Trade Office for {projectName}.", [free[0].Site]);
        return projectName == Mission
            ? new(TradeStep.Dispatch, "Choose workers and cargo before dispatch.", ready)
            : new(TradeStep.Establish, "Choose a destination and workers to open a route.", ready);
    }

    public static string? RouteBlock(Stronghold hold, TradeRoute? route)
    {
        if (route == null) return "Select an established route to send a caravan.";
        if (TradeService.CanSendCaravan(route, hold)) return null;
        if (route.Status == TradeRouteStatus.Closed) return "This route is closed.";
        if (route.IsOccupied)
        {
            var project = hold.Buildings.Find(b => b.CurrentProject?.Id == route.ActiveMissionProjectId)?.CurrentProject;
            return project == null ? "Caravan in transit." : $"Route occupied. {Progress(project)}";
        }
        var quarantine = hold.TradeMarketEvents.First(e => e.RouteId == route.Id &&
            e.Kind == TradeMarketEventKind.Quarantine && e.WeeksRemaining > 0);
        return $"Quarantine: {quarantine.DurationText}. Dispatch suspended.";
    }

    public static TradeAction Dispatch(Stronghold hold, string? routeId, bool dmMode)
    {
        var reason = RouteBlock(hold, hold.TradeRoutes.Find(r => r.Id == routeId));
        return reason != null ? new(TradeStep.Blocked, reason, []) : Office(hold, Mission, dmMode);
    }

    public static bool CanLaunch(Stronghold hold, Building site, Project draft)
    {
        if (!hold.Buildings.Contains(site) || !site.IsFunctional() || site.CurrentProject != null) return false;
        var option = new GetAvailableProjectsCommand(site).Execute().Find(p => p.Name == draft.Name);
        if (option == null || draft.AssignedWorkers.Count < option.MinWorkers ||
            (option.MaxWorkers > 0 && draft.AssignedWorkers.Count > option.MaxWorkers) ||
            draft.AssignedWorkers.Any(id => !site.AssignedWorkers.Contains(id) || !hold.NPCs.Exists(n => n.Id == id)))
            return false;
        if (draft.IsTradeMission)
            return RouteBlock(hold, hold.TradeRoutes.Find(r => r.Id == draft.TradeRouteId)) == null;
        var dest = draft.CustomDestination;
        return dest != null && !TradeService.ReputationBlocks(hold, dest) &&
            !TradeService.HasOpenRouteTo(hold, dest.Id) && !TradeService.HasPendingEstablish(hold, dest.Id, site.Id);
    }
}
