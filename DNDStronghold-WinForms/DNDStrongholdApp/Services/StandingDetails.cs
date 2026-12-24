using System.Reflection;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services;

internal enum StandingTab { Morale, Reputation }
internal record StandingSection(StandingTab Tab, int Order, string Title, string Text);

// Implement beside a new gameplay rule. Providers are stateless and must not roll,
// modify the hold, or reveal private event conditions or DM notes.
internal interface IStandingEffect
{
    IEnumerable<StandingSection> Describe(Stronghold hold);
}

internal static class StandingDetails
{
    // Discover once, but recompute every value for the current campaign on each open.
    private static readonly IStandingEffect[] Effects = Discover(typeof(StandingDetails).Assembly);

    internal static IStandingEffect[] Discover(Assembly assembly) => assembly.GetTypes()
        .Where(t => !t.IsAbstract && typeof(IStandingEffect).IsAssignableFrom(t))
        .Select(t => (IStandingEffect)Activator.CreateInstance(t)!).ToArray();

    public static IReadOnlyList<StandingSection> Read(Stronghold hold, IEnumerable<IStandingEffect>? effects = null) =>
        (effects ?? Effects).SelectMany(effect => effect.Describe(hold))
            .OrderBy(s => s.Order).ThenBy(s => s.Title, StringComparer.Ordinal).ToList();
}

internal sealed class MoraleEffects : IStandingEffect
{
    public IEnumerable<StandingSection> Describe(Stronghold hold)
    {
        const StandingTab tab = StandingTab.Morale;
        var trend = MoraleTrend.From(hold);
        var status = MoraleTrend.Status(trend.Current);
        string drift = trend.Drift switch
        {
            > 0 => $"Rising by {trend.Drift}",
            < 0 => $"Falling by {-trend.Drift}",
            _ => "Steady"
        };
        string movement = trend.HoldWeeks == 0
            ? $"{drift} at the next weekly check if conditions stay the same, before events. " +
              $"Drift toward the resting point: {trend.BaseDrift:+0;-0;0}. Starvation penalty: {trend.HungerDrift:+0;-0;0}."
            : (trend.HoldWeeks < 0 ? "Held until released." : $"Held for {trend.HoldWeeks} more wk.") +
              " The hold pauses drift and the weekly starvation penalty. Events, losses and expiring effects still apply.";
        yield return new(tab, 10, $"Morale {trend.Current}/100 ({status})   |   Resting point {trend.Baseline}", movement);
        yield return new(tab, 20, "What sets the resting point",
            $"Base {MoraleTrend.Neutral}   Buildings {trend.BuildingBonus:+0;-0;0}   Temporary effects {trend.TemporaryBonus:+0;-0;0}   Starvation {trend.HungerBaseline:+0;-0;0}\n" +
            $"Starving residents: {trend.Starving}. High morale does not prevent departures from starvation.");
        if (trend.BuildingBonus != 0)
            yield return new(tab, 25, "Buildings raising the resting point",
                string.Join("\n", MoraleTrend.Buildings(hold).Select(b => $"{b.Name}: +{b.MoraleBonus}")));

        var production = MoraleProduction.For(status);
        yield return new(tab, 30, "Primary production", production.Chance == 0
            ? "No morale bonus or penalty to production at this level."
            : $"{production.Chance}% chance of {MoraleProduction.MinPerWorker} to {MoraleProduction.MaxPerWorker} " +
              $"{(production.Bonus ? "extra" : "fewer")} units per assigned worker on a building's primary resource. Output cannot fall below zero.");

        if (hold.TemporaryMoraleEffects is { Count: > 0 } effects)
            yield return new(tab, 40, "Temporary effects", string.Join("\n", effects.Select(e =>
                $"{e.Name}: {e.MoraleBonus:+0;-0;0} to resting point for {e.DurationWeeks} wk. When it ends: {-e.AppliedDelta:+0;-0;0} to morale.")));

        var events = MoraleTrend.WeeklyEvents(hold).ToList();
        yield return new(tab, 50, "Weekly events after drift", events.Count == 0
            ? "No recurring morale changes from current events."
            : string.Join("\n", events.Select(e => $"{e.Name}: {e.WeeklyMorale:+0;-0;0}/wk ({e.DurationText})")));
        if (hold.CurrentWeeklyReport is { } report)
            yield return new(tab, 70, $"Last report: week {report.Week}, year {report.Year}",
                $"Morale went from {report.MoraleBefore} to {report.MoraleAfter} during that turn.");
    }
}

internal sealed class StandingRollEffects : IStandingEffect
{
    public IEnumerable<StandingSection> Describe(Stronghold hold)
    {
        yield return Band(StandingTab.Morale, TableRollMath.MoraleBand(hold.CurrentMorale));
        yield return Band(StandingTab.Reputation, TableRollMath.ReputationBand(hold.Reputation));
    }

    private static StandingSection Band(StandingTab tab, int band) => new(tab, 60, "Table rolls and events",
        $"Base modifier: {band:+0;-0;0}. Only rolls configured to use {tab.ToString().ToLowerInvariant()} can apply it. " +
        "Individual rolls may adjust it. Events can also have their own thresholds.");
}

internal sealed class TradeStandingEffects : IStandingEffect
{
    public IEnumerable<StandingSection> Describe(Stronghold hold)
    {
        const StandingTab tab = StandingTab.Reputation;
        int reputation = hold.Reputation;
        decimal percent = (TradeService.ReputationBuyModifier(reputation) - 1m) * 100;
        yield return new(tab, 10, $"Reputation {reputation}   |   Outbound trade",
            $"{percent:+0.##;-0.##;0}% to the value of non-gold goods you send (maximum {TradeService.ReputationBuyCap:P0}). " +
            "Gold is unchanged. Demand, events and workers can also affect the price.");
        yield return new(tab, 20, "Trade Fair",
            $"Reputation adds {ProjectResolutionService.TradeFairReputationGold(reputation)} gold to a fair's yield " +
            $"(maximum {ProjectResolutionService.TradeFairReputationCap}). This is not weekly income.");
        yield return new(tab, 30, "Next reputation requirement",
            NextDestinations(hold, TradeDestinationService.GetInstance().GetDestinations()));
    }

    internal static string NextDestinations(Stronghold hold, IEnumerable<TradeDestination> destinations)
    {
        var next = destinations.Where(d => TradeService.ReputationBlocks(hold, d)
                && !TradeService.HasOpenRouteTo(hold, d.Id) && !TradeService.HasPendingEstablish(hold, d.Id))
            .GroupBy(d => d.MinReputation).OrderBy(g => g.Key).FirstOrDefault();
        if (next == null) return "No other catalog destination is blocked by reputation.";
        return $"Need {next.Key - (long)hold.Reputation} more to reach {next.Key}: {string.Join(", ", next.Select(d => d.Name))}.\n" +
            "Meeting this requirement does not open a route. You still need a staffed Trade Office, time and resources.";
    }
}
