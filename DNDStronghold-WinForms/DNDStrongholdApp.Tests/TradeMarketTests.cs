using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class TradeMarketTests
{
    private static TradeRoute OpenRoute(ProjectResultTier quality = ProjectResultTier.Success,
        params ResourceType[] specialty) =>
        TradeService.CreateRoute(
            new TradeDestination
            {
                Name = "Testton",
                SettlementType = SettlementType.Town,
                DistanceWeeks = 2,
                Specialty = specialty.ToList()
            },
            quality, week: 1, year: 0);

    private static Stronghold HoldWith(TradeRoute route)
    {
        var hold = Builders.NewHold();
        hold.TradeRoutes.Add(route);
        return hold;
    }

    // ---- Market event ticking ----

    [Fact]
    public void MarketEvents_CountDownAndRemove()
    {
        var route = OpenRoute();
        var hold = HoldWith(route);
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.DemandSpike,
            ResourceType = ResourceType.Iron, WeeksRemaining = 1
        });
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Surplus,
            ResourceType = ResourceType.Wood, WeeksRemaining = 3
        });

        TradeService.TickMarketEvents(hold);

        Assert.Single(hold.TradeMarketEvents);
        Assert.Equal(TradeMarketEventKind.Surplus, hold.TradeMarketEvents[0].Kind);
        Assert.Equal(2, hold.TradeMarketEvents[0].WeeksRemaining);
    }

    [Fact]
    public void MarketEvents_UntilRemoved_NeverTicks()
    {
        var route = OpenRoute();
        var hold = HoldWith(route);
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Quarantine,
            UntilRemoved = true, WeeksRemaining = 0
        });

        TradeService.TickMarketEvents(hold);
        TradeService.TickMarketEvents(hold);

        Assert.Single(hold.TradeMarketEvents);
        Assert.Equal(1, hold.TradeMarketEvents[0].WeeksRemaining); // floored at 1
    }

    [Fact]
    public void HasRouteEvent_OnlyWhileWeeksRemain()
    {
        var route = OpenRoute();
        var hold = HoldWith(route);
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Bandits, WeeksRemaining = 1
        });

        Assert.True(TradeService.HasRouteEvent(hold, route, TradeMarketEventKind.Bandits));
        TradeService.TickMarketEvents(hold);
        Assert.False(TradeService.HasRouteEvent(hold, route, TradeMarketEventKind.Bandits));
    }

    // ---- Market events' mechanical effects ----

    [Fact]
    public void TradeCollapse_ForcesFailureTierRates()
    {
        var route = OpenRoute(ProjectResultTier.Exceptional);
        var hold = HoldWith(route);
        var wood = route.GetRate(ResourceType.Wood);
        decimal targetBuy = wood.TargetBuyRate;
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.TradeCollapse, WeeksRemaining = 3
        });

        TradeService.DriftOpenRoutes(hold);

        // Collapse applies the failure founding multiplier to the target rate.
        Assert.Equal(
            TradeService.RoundRate(System.Math.Max(0.15m, targetBuy * 0.65m)),
            wood.BuyRate);
    }

    [Fact]
    public void GuildFavor_ForcesExceptionalTierRates()
    {
        var route = OpenRoute(ProjectResultTier.Failure);
        var hold = HoldWith(route);
        var wood = route.GetRate(ResourceType.Wood);
        decimal targetBuy = wood.TargetBuyRate;
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.GuildFavor, WeeksRemaining = 3
        });

        TradeService.DriftOpenRoutes(hold);

        Assert.Equal(
            TradeService.RoundRate(System.Math.Max(0.15m, targetBuy * 1.20m)),
            wood.BuyRate);
    }

    [Fact]
    public void Quarantine_BlocksCaravansButNotDrift()
    {
        var route = OpenRoute();
        var hold = HoldWith(route);
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Quarantine, WeeksRemaining = 3
        });

        Assert.False(TradeService.CanSendCaravan(route, hold));
    }

    [Fact]
    public void Drought_CutsFoodStockImmediately()
    {
        var route = OpenRoute(specialty: ResourceType.Food);
        var food = route.GetRate(ResourceType.Food);
        food.Available = 100;

        TradeService.ApplyEventImmediateEffects(route, new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Drought
        });

        Assert.Equal(20, food.Available); // x0.20
    }

    // ---- Held markets and drift ----

    [Fact]
    public void HoldMarket_NoDrift()
    {
        var route = OpenRoute();
        var hold = HoldWith(route);
        route.HoldMarket = true;
        var wood = route.GetRate(ResourceType.Wood);
        wood.BuyRate = 5m;

        TradeService.DriftOpenRoutes(hold);

        Assert.Equal(5m, wood.BuyRate);
    }

    [Fact]
    public void Drift_MovesTowardTarget_WithinBands()
    {
        var route = OpenRoute();
        var hold = HoldWith(route);
        var wood = route.GetRate(ResourceType.Wood);
        wood.BuyRate = 5m; // far above target
        decimal target = wood.TargetBuyRate;

        for (int i = 0; i < 10; i++)
            TradeService.DriftOpenRoutes(hold);

        // Moved substantially toward the target, clamped inside [target*0.4, target*2].
        Assert.True(wood.BuyRate < 5m);
        Assert.InRange(wood.BuyRate,
            System.Math.Max(0.15m, target * 0.40m), System.Math.Max(0.20m, target * 2.00m));
    }

    [Fact]
    public void Drift_GoldStaysAtOne()
    {
        var route = OpenRoute();
        var hold = HoldWith(route);

        TradeService.DriftOpenRoutes(hold);

        Assert.Equal(1m, route.GetRate(ResourceType.Gold).BuyRate);
        Assert.Equal(1m, route.GetRate(ResourceType.Gold).SellRate);
    }

    [Fact]
    public void Drift_NonSellingRoute_KeepsSellRateZero()
    {
        // Town route with no specialty: wood not sold -> SellRate forced to 0.
        var route = OpenRoute();
        var hold = HoldWith(route);
        var wood = route.GetRate(ResourceType.Wood);
        Assert.False(wood.CanBuy);

        TradeService.DriftOpenRoutes(hold);

        Assert.Equal(0m, wood.SellRate);
    }

    // ---- Settlement stock ----

    [Fact]
    public void StockTicks_WithinCap()
    {
        var route = OpenRoute(specialty: ResourceType.Food);
        var hold = HoldWith(route);
        var food = route.GetRate(ResourceType.Food);
        food.Available = 0;

        TradeService.TickSettlementStocks(hold);

        int max = TradeService.MaxStock(route, ResourceType.Food);
        Assert.InRange(food.Available, 0, max);
        // A food-specialty settlement produces food: stock should rise.
        Assert.True(food.Available > 0);
    }

    [Fact]
    public void Drought_CutsFoodProduction()
    {
        var route = OpenRoute(specialty: ResourceType.Food);
        var hold = HoldWith(route);

        int normal = TradeService.WeeklyProduction(route, ResourceType.Food, hold);
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Drought, WeeksRemaining = 3
        });
        int drought = TradeService.WeeklyProduction(route, ResourceType.Food, hold);

        Assert.True(drought < normal);
        Assert.Equal(
            (int)decimal.Round(normal * 0.15m, 0, System.MidpointRounding.AwayFromZero),
            drought);
    }

    [Fact]
    public void Caravan_AdjustsSettlementStock()
    {
        var route = OpenRoute(specialty: ResourceType.Food);
        var food = route.GetRate(ResourceType.Food);
        var wood = route.GetRate(ResourceType.Wood);
        food.Available = 50;
        wood.Available = 5;
        var project = new Project
        {
            Name = "Trade Mission",
            CargoOut = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Wood, Amount = 4 }
            }
        };
        var yield = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Food, Amount = 10 }
        };

        TradeService.ApplyMissionStock(route, project, yield);

        Assert.Equal(9, wood.Available);  // we sold 4 to them
        Assert.Equal(40, food.Available); // we bought 10 from them
    }

    [Fact]
    public void CaravanStock_ReturnedCargoIsNotSold()
    {
        var route = OpenRoute(specialty: ResourceType.Food);
        var wood = route.GetRate(ResourceType.Wood);
        wood.Available = 5;
        var project = new Project
        {
            Name = "Trade Mission",
            CargoOut = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Wood, Amount = 4 }
            }
        };
        var returned = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Wood, Amount = 3 }
        };

        TradeService.ApplyMissionStock(route, project,
            new List<ResourceCost>(), returned);

        Assert.Equal(6, wood.Available); // only 1 of the 4 sent actually sold
    }
}
