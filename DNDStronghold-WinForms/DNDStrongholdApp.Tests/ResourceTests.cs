using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class ResourceTests
{
    private static Resource Res(Stronghold hold, ResourceType type) =>
        hold.Resources.First(r => r.Type == type);

    [Fact]
    public void ApplyWeeklyChange_AddsNet_FloorsAtZero()
    {
        var resource = new Resource { Type = ResourceType.Gold, Amount = 3 };
        resource.WeeklyProduction = 0;
        resource.WeeklyConsumption = 9;

        resource.ApplyWeeklyChange();

        Assert.Equal(0, resource.Amount);
    }

    [Fact]
    public void WeeklyChange_ProductionMinusConsumption()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var workers = new[] { Builders.Peasant("A"), Builders.Peasant("B") };
        var hold = Builders.NewHold(gold: 100, npcs: workers, buildings: new[] { farm });
        Builders.Assign(farm, workers);

        Builders.AdvanceWeek();

        // Food: production 10 - consumption (3 NPCs x 2) = +4 on 200.
        Assert.Equal(204, Builders.Amount(hold, ResourceType.Food));
        // Gold: -keep(4 + steward 1) -farm(2 + salaries 2) = -9 on 100.
        Assert.Equal(91, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(91, hold.Treasury); // treasury mirrors the gold resource
    }

    [Fact]
    public void GoldCannotDropBelowZero()
    {
        var hold = Builders.NewHold(gold: 3, npcs: new[] { Builders.Peasant("Idle") });

        Builders.AdvanceWeek();

        Assert.Equal(0, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(0, hold.Treasury);
    }

    [Theory]
    [InlineData(RationLevel.Full, 4)]   // 2 NPCs x 2
    [InlineData(RationLevel.Half, 3)]  // steward 2 + worker ceil(2/2)=1
    [InlineData(RationLevel.None, 2)]  // only the steward eats
    public void RationLevel_ScalesFoodConsumption(RationLevel ration, int expected)
    {
        var worker = Builders.Peasant("Hand");
        worker.RationLevel = ration;
        var hold = Builders.NewHold(npcs: new[] { worker });

        Builders.Game.OnGameStateChanged();

        Assert.Equal(expected, Res(hold, ResourceType.Food).WeeklyConsumption);
    }

    [Fact]
    public void StandingAdjustment_IncomeAppliesUntilExpiry()
    {
        var hold = Builders.NewHold(gold: 100);
        Builders.Game.AddStandingAdjustment(new StandingAdjustment
        {
            Name = "Grant",
            ResourceType = ResourceType.Gold,
            IsIncome = true,
            Amount = 5,
            WeeksRemaining = 2
        });

        Builders.AdvanceWeek(); // +5 income, -5 keep upkeep
        Assert.Equal(100, Builders.Amount(hold, ResourceType.Gold));
        Assert.Single(hold.StandingAdjustments);

        Builders.AdvanceWeek(); // second week of the grant
        Assert.Equal(100, Builders.Amount(hold, ResourceType.Gold));
        Assert.Empty(hold.StandingAdjustments); // expired
        Assert.Contains(hold.Journal, j => j.Description.Contains("has ended"));
    }

    [Fact]
    public void StandingAdjustment_UntilRemoved_Stays()
    {
        var hold = Builders.NewHold(gold: 100);
        Builders.Game.AddStandingAdjustment(new StandingAdjustment
        {
            Name = "Tithe",
            ResourceType = ResourceType.Gold,
            IsIncome = false,
            Amount = 3,
            UntilRemoved = true
        });

        Builders.AdvanceWeeks(2);

        Assert.Single(hold.StandingAdjustments); // still running
        Assert.Equal(100 - (5 + 3) * 2, Builders.Amount(hold, ResourceType.Gold));
    }

    [Fact]
    public void StandingAdjustment_ExpiresAfterCountedWeeks()
    {
        var hold = Builders.NewHold(gold: 100);
        Builders.Game.AddStandingAdjustment(new StandingAdjustment
        {
            Name = "Short",
            ResourceType = ResourceType.Wood,
            IsIncome = true,
            Amount = 2,
            WeeksRemaining = 1
        });

        Builders.AdvanceWeek();

        Assert.Equal(2, Builders.Amount(hold, ResourceType.Wood));
        Assert.Empty(hold.StandingAdjustments);
    }

    [Fact]
    public void RemoveStandingAdjustment_StopsItApplying()
    {
        var hold = Builders.NewHold(gold: 100);
        var adj = new StandingAdjustment
        {
            Name = "Tax",
            ResourceType = ResourceType.Gold,
            IsIncome = false,
            Amount = 3,
            UntilRemoved = true
        };
        Builders.Game.AddStandingAdjustment(adj);
        Builders.Game.RemoveStandingAdjustment(adj.Id);

        Builders.AdvanceWeek();

        Assert.Equal(100 - 5, Builders.Amount(hold, ResourceType.Gold));
    }
}
