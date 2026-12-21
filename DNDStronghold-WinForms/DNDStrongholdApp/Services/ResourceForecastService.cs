using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services;

internal record ResourceTrend(int Stock, int Production, int Consumption)
{
    public long Net => (long)Production - Consumption;
    public long Raw => Stock + Net;
    public long Projected => Math.Max(0, Raw);
    public long Shortfall => Math.Max(0, -Raw);
    public long? CoveredWeeks => Net < 0 ? Math.Max(0, Stock) / -Net : null;
    public long? FirstGap => CoveredWeeks + 1;
}

internal record ForecastSite(string Id, string Name);
internal record MaterialShortage(ForecastSite Site, UpkeepService.MaterialGap Gap);
internal record ScheduledCargo(string? RouteId, string Name, int Weeks, long? Expected, bool Bandits);
internal record WeeklyCause(string Name, long Change, string? BuildingId, int? WeeksLeft);
internal record ResourceForecast(ResourceType Type, ResourceTrend? Trend, bool Archived,
    IReadOnlyList<WeeklyCause> Causes, IReadOnlyList<MaterialShortage> Shortages,
    IReadOnlyList<ScheduledCargo> Cargo, long? SinceReport = null, bool FoodShortage = false,
    int Starving = 0, UpkeepService.PayrollSnapshot? Payroll = null, bool StructuralBankruptcy = false);

internal static class ResourceForecastService
{
    // Keep the Next Turn predicate independent of scheduled deliveries and trend estimates.
    public static bool HasFoodShortage(Stronghold hold)
    {
        var food = hold.Resources.Find(r => r.Type == ResourceType.Food);
        return food != null && food.Amount + food.WeeklyProduction < food.WeeklyConsumption;
    }

    public static ResourceTrend? Trend(Stronghold hold, ResourceType type, WeeklyReport? report = null)
    {
        if (report != null && report.Id != hold.CurrentWeeklyReport?.Id)
        {
            var change = report.ResourceChanges.Find(c => c.ResourceType == type);
            var saved = report.SavedOutlook?.Find(o => o.ResourceType == type);
            return change == null || saved == null ? null :
                new(change.CurrentAmount, saved.WeeklyProduction, saved.WeeklyConsumption);
        }
        var live = hold.Resources.Find(r => r.Type == type);
        return live == null ? null : new(live.Amount, live.WeeklyProduction, live.WeeklyConsumption);
    }

    public static ResourceForecast Create(Stronghold hold, ResourceType type, WeeklyReport? report = null)
    {
        var trend = Trend(hold, type, report);
        bool archived = report != null && report.Id != hold.CurrentWeeklyReport?.Id;
        if (archived || trend == null)
            return new(type, trend, archived, [], [], []);

        var resource = hold.Resources.First(r => r.Type == type);
        var causes = resource.Sources.OrderByDescending(s => s.Amount).Select(s =>
        {
            int? weeks = s.SourceType switch
            {
                ResourceSourceType.Standing => hold.StandingAdjustments?.Find(a => a.Id == s.SourceId && !a.UntilRemoved)?.WeeksRemaining,
                ResourceSourceType.Event => hold.ActiveEvents?.Find(e => e.Id == s.SourceId && !e.UntilRemoved)?.WeeksRemaining,
                _ => null
            };
            return new WeeklyCause(s.SourceName, s.IsProduction ? s.Amount : -(long)s.Amount,
                s.SourceType == ResourceSourceType.Building ? s.SourceId : null, weeks);
        }).ToList();

        var shortages = new List<MaterialShortage>();
        if (UpkeepService.IsOperatingMaterial(type))
            UpkeepService.GetOperableBuildingIds(hold, (building, gap) =>
            {
                if (gap.Resource == type)
                    shortages.Add(new(new(building.Id, building.Name), gap));
            });

        var cargo = new List<ScheduledCargo>();
        foreach (var building in hold.Buildings)
        {
            if (building.CurrentProject is not { IsTradeMission: true } project) continue;
            var route = hold.TradeRoutes?.Find(r => r.Id == project.TradeRouteId);
            var returns = project.ExpectedReturn;
            long? expected = returns?.Count > 0
                ? returns.Where(c => c.ResourceType == type).Sum(c => (long)c.Amount) : null;
            if (expected == 0 || (expected == null && project.RequestedReturns?.Count > 0 &&
                !project.RequestedReturns.Contains(type))) continue;
            cargo.Add(new(route?.Id, route?.Name ?? building.Name, Math.Max(0, project.TimeRemaining), expected,
                route != null && TradeService.HasRouteEvent(hold, route, TradeMarketEventKind.Bandits)));
        }

        int? last = hold.CurrentWeeklyReport?.ResourceChanges.Find(c => c.ResourceType == type)?.CurrentAmount;
        return new(type, trend, false, causes, shortages, cargo.OrderBy(c => c.Weeks).ToList(),
            (long)trend.Stock - last, type == ResourceType.Food && HasFoodShortage(hold),
            type == ResourceType.Food ? hold.NPCs.Count(n => n.HungerState == HungerStatus.Starving) : 0,
            type == ResourceType.Gold ? UpkeepService.GetGoldPayroll(hold) : null,
            type == ResourceType.Gold && UpkeepService.IsStructurallyBankrupt(hold));
    }
}
