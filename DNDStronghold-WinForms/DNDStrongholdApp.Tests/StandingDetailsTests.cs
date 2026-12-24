using System.Text.Json;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;
using static DNDStrongholdApp.Tests.Builders;

namespace DNDStrongholdApp.Tests;

public class StandingDetailsTests
{
    [Theory]
    [InlineData(19, MoraleStatus.Critical, -2, -40)]
    [InlineData(20, MoraleStatus.Critical, -1, -40)]
    [InlineData(21, MoraleStatus.Poor, -1, -25)]
    [InlineData(39, MoraleStatus.Poor, -1, -25)]
    [InlineData(40, MoraleStatus.Poor, 0, -25)]
    [InlineData(41, MoraleStatus.Fair, 0, 0)]
    [InlineData(59, MoraleStatus.Fair, 0, 0)]
    [InlineData(60, MoraleStatus.Fair, 1, 0)]
    [InlineData(61, MoraleStatus.Good, 1, 20)]
    [InlineData(79, MoraleStatus.Good, 1, 20)]
    [InlineData(80, MoraleStatus.Good, 2, 20)]
    [InlineData(81, MoraleStatus.Excellent, 2, 30)]
    public void ProductionStatusAndRollBandAreIndependent(int value, MoraleStatus status, int band, int chance)
    {
        var hold = NewHold();
        hold.CurrentMorale = value;
        Assert.Equal(status, Game.GetMoraleStatus());
        Assert.Equal(band, TableRollMath.MoraleBand(value));
        var production = MoraleProduction.For(status);
        Assert.Equal(chance, production.Bonus ? production.Chance : -production.Chance);
        var rows = StandingDetails.Read(hold).Where(s => s.Tab == StandingTab.Morale).ToList();
        Assert.Contains(rows, s => s.Title.Contains($"({status})"));
        Assert.Contains(rows, s => s.Text.Contains($"modifier: {band:+0;-0;0}."));
        Assert.Contains(rows, s => s.Text.Contains(chance == 0 ? "No morale bonus" : $"{Math.Abs(chance)}%"));
    }

    [Theory]
    [InlineData(0, -1, 0, 0)]
    [InlineData(9, -1, 9, 9)]
    [InlineData(10, 0, 10, 10)]
    [InlineData(19, 0, 19, 19)]
    [InlineData(20, 1, 20, 20)]
    [InlineData(21, 1, 20, 21)]
    [InlineData(30, 1, 20, 30)]
    [InlineData(31, 1, 20, 30)]
    [InlineData(39, 1, 20, 30)]
    [InlineData(40, 2, 20, 30)]
    public void ReputationEffectsFollowTheirOwnCaps(int value, int band, int percent, int gold)
    {
        var hold = NewHold();
        hold.Reputation = value;
        var rows = StandingDetails.Read(hold).Where(s => s.Tab == StandingTab.Reputation).ToList();
        Assert.Contains(rows, s => s.Text.Contains($"modifier: {band:+0;-0;0}."));
        Assert.Contains(rows, s => s.Text.StartsWith($"{percent:+0;-0;0}%"));
        Assert.Contains(rows, s => s.Text.Contains($"adds {gold} gold"));
        var site = CompleteBuilding("TradeOffice");
        var actual = ProjectResolutionService.ComputeTradeFairYield(site, new Project(), [], value);
        var baseline = ProjectResolutionService.ComputeTradeFairYield(site, new Project(), [], 0);
        Assert.Equal(gold, actual.Single().Amount - baseline.Single().Amount);
    }

    [Fact]
    public void ReadingStaleBaselineAndHeldEffectsIsPureAndMatchesTurnOrder()
    {
        var hold = NewHold();
        Game.SetCurrentMorale(98);
        Game.AddTemporaryMoraleEffect("Festival", 10, 1, "Private note");
        Game.SetMoraleHold(true, false, 1);
        hold.ActiveEvents.Add(new() { Name = "Winter", Description = "Private note", WeeklyMorale = -4, WeeksRemaining = 2 });
        hold.ActiveEvents.Add(new() { Name = "Expired", WeeklyMorale = 7, WeeksRemaining = 0 });
        hold.MoraleBaseline = 3;
        hold.WaivedDestinationIds = null!;
        string before = JsonSerializer.Serialize(hold);
        var rows = StandingDetails.Read(hold);
        Assert.Equal(before, JsonSerializer.Serialize(hold));
        Assert.Null(hold.WaivedDestinationIds);
        Assert.Contains(rows, s => s.Title.Contains("Resting point 60") && s.Text.Contains("Held"));
        Assert.Contains(rows, s => s.Text.Contains("Winter: -4/wk"));
        Assert.Contains(rows, s => s.Text.Contains("Festival") && s.Text.Contains("-2 to morale"));
        Assert.DoesNotContain(rows, s => s.Text.Contains("Private note") || s.Text.Contains("Expired"));
        AdvanceWeek();
        Assert.Equal(94, hold.CurrentMorale);
        Assert.Empty(hold.TemporaryMoraleEffects);
        Assert.Equal(-3, MoraleTrend.From(hold).Drift);
        Game.SetCurrentMorale(80);
        Assert.Contains(StandingDetails.Read(hold), row => row.Text.Contains("from 100 to 94"));
    }

    [Fact]
    public void StarvationLowersRestingPointEvenDuringIndefiniteHold()
    {
        var resident = Peasant("A");
        var hold = NewHold([resident]);
        resident.HungerState = HungerStatus.Starving;
        Keep(hold).MoraleBonus = 6;
        Assert.Contains(StandingDetails.Read(hold), row => row.Text.Contains($"{Keep(hold).Name}: +6"));
        hold.CurrentMorale = 70;
        Assert.Equal(54, MoraleTrend.From(hold).Baseline);
        Assert.Equal(-4, MoraleTrend.From(hold).Drift);
        hold.MoraleHoldWeeks = -1;
        Assert.Equal(54, MoraleTrend.From(hold).Baseline);
        Assert.Equal(0, MoraleTrend.From(hold).Drift);
    }

    [Fact]
    public void NextRequirementIncludesTiesAndExcludesWaivedOpenAndPending()
    {
        var hold = NewHold();
        hold.Reputation = 10;
        var destinations = new[] { "Open", "Pending", "Waived", "North", "East", "South" }
            .Select((name, i) => new TradeDestination { Id = name, Name = name, MinReputation = i < 3 ? 11 : i == 5 ? 20 : 14 }).ToArray();
        hold.TradeRoutes.Add(new() { DestinationId = "Open" });
        Keep(hold).CurrentProject = new() { Name = "Establish Trade Route", TradeDestinationId = "Pending" };
        TradeService.WaiveReputation(hold, "Waived");
        string Read() => TradeStandingEffects.NextDestinations(hold, destinations);
        Assert.Contains("4 more to reach 14: North, East", Read());
        Assert.DoesNotContain("South", Read());
        hold.Reputation = 20;
        Assert.Contains("No other", Read());
        Assert.Contains("No other", TradeStandingEffects.NextDestinations(hold, []));
    }

    private sealed class FutureKeepEffect : IStandingEffect
    {
        public IEnumerable<StandingSection> Describe(Stronghold hold)
        {
            yield return new(StandingTab.Morale, 90, "Keep defense", $"{hold.CurrentMorale / 10} guards");
            yield return new(StandingTab.Reputation, 90, "Visitors", $"{hold.Reputation} guests");
        }
    }

    [Fact]
    public void NewProviderIsDiscoveredAndReevaluatedOnBothPagesWithoutRegistration()
    {
        var effects = StandingDetails.Discover(typeof(FutureKeepEffect).Assembly);
        var hold = NewHold();
        hold.Reputation = 7;
        var rows = StandingDetails.Read(hold, effects);
        Assert.Contains(new StandingSection(StandingTab.Morale, 90, "Keep defense", "5 guards"), rows);
        Assert.Contains(new StandingSection(StandingTab.Reputation, 90, "Visitors", "7 guests"), rows);
        hold.CurrentMorale = 83;
        Assert.Contains(StandingDetails.Read(hold, effects), s => s.Text == "8 guards");
        Assert.DoesNotContain(StandingDetails.Read(hold), s => s.Title == "Keep defense");
    }
}
