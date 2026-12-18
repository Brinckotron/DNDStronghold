using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class TradeRateTests
{
    private static TradeDestination Destination(SettlementType type, params ResourceType[] specialty) =>
        new TradeDestination
        {
            Name = "Testton",
            SettlementType = type,
            DistanceWeeks = 2,
            Specialty = specialty.ToList()
        };

    private static TradeRoute OpenRoute(SettlementType type = SettlementType.Town,
        ProjectResultTier quality = ProjectResultTier.Success, params ResourceType[] specialty) =>
        TradeService.CreateRoute(Destination(type, specialty), quality, week: 1, year: 0);

    [Theory]
    [InlineData(ResourceType.Gold, 1)]
    [InlineData(ResourceType.Food, 1)]
    [InlineData(ResourceType.Wood, 2)]
    [InlineData(ResourceType.Stone, 1)]
    [InlineData(ResourceType.Iron, 2)]
    [InlineData(ResourceType.Luxury, 4)]
    public void BaseValues(ResourceType type, int expected)
    {
        Assert.Equal(expected, (int)TradeService.BaseGoldValue(type));
    }

    [Theory]
    [InlineData(SettlementType.Village, 0.85, 0.80)]
    [InlineData(SettlementType.Town, 1.00, 1.00)]
    [InlineData(SettlementType.City, 1.15, 1.05)]
    [InlineData(SettlementType.Castle, 1.10, 1.20)]
    public void SettlementModifiers(SettlementType type, double buy, double sell)
    {
        var (b, s) = TradeService.SettlementModifiers(type);
        Assert.Equal((decimal)buy, b);
        Assert.Equal((decimal)sell, s);
    }

    [Theory]
    // base value x settlement buy modifier, x0.8 for a specialty, gold always 1
    [InlineData(SettlementType.Town, ResourceType.Wood, false, 2.00)]
    [InlineData(SettlementType.City, ResourceType.Wood, false, 2.30)]
    [InlineData(SettlementType.City, ResourceType.Wood, true, 1.84)]
    [InlineData(SettlementType.Village, ResourceType.Food, false, 0.85)]
    [InlineData(SettlementType.Castle, ResourceType.Iron, false, 2.20)]
    [InlineData(SettlementType.City, ResourceType.Luxury, true, 3.68)]
    [InlineData(SettlementType.Village, ResourceType.Gold, false, 1.00)]
    public void SuggestedBuyRate(SettlementType settlement, ResourceType type, bool specialty, double expected)
    {
        Assert.Equal((decimal)expected, TradeService.SuggestedBuyRate(settlement, type, specialty));
    }

    [Theory]
    // base value x settlement sell modifier, x0.7 for a specialty; 0 when the town does not sell
    [InlineData(SettlementType.Town, ResourceType.Wood, false, true, 2.00)]
    [InlineData(SettlementType.City, ResourceType.Wood, false, true, 2.10)]
    [InlineData(SettlementType.City, ResourceType.Wood, true, true, 1.47)]
    [InlineData(SettlementType.Village, ResourceType.Luxury, false, true, 3.20)]
    [InlineData(SettlementType.Village, ResourceType.Food, false, false, 0.00)]
    [InlineData(SettlementType.Village, ResourceType.Gold, false, false, 1.00)]
    public void SuggestedSellRate(SettlementType settlement, ResourceType type, bool specialty, bool canBuy, double expected)
    {
        Assert.Equal((decimal)expected, TradeService.SuggestedSellRate(settlement, type, specialty, canBuy));
    }

    [Theory]
    [InlineData(ProjectResultTier.Exceptional, 1.20, 0.85)]
    [InlineData(ProjectResultTier.Success, 1.00, 1.00)]
    [InlineData(ProjectResultTier.Partial, 0.85, 1.20)]
    [InlineData(ProjectResultTier.Failure, 0.65, 1.40)]
    public void FoundingQuality(ProjectResultTier tier, double buy, double sell)
    {
        var (b, s) = TradeService.FoundingQualityModifiers(tier);
        Assert.Equal((decimal)buy, b);
        Assert.Equal((decimal)sell, s);
    }

    [Fact]
    public void CreateRoute_AppliesFoundingQuality_WithFloor()
    {
        // Village specialty Iron: target buy 2*0.85*0.8 = 1.36, target sell 2*0.80*0.7 = 1.12.
        var route = OpenRoute(SettlementType.Village, ProjectResultTier.Partial, ResourceType.Iron);
        var iron = route.GetRate(ResourceType.Iron);

        // Partial: buy x0.85 -> 1.156 -> 1.16; sell x1.20 -> 1.344 -> 1.34.
        Assert.Equal(1.16m, iron.BuyRate);
        Assert.Equal(1.34m, iron.SellRate);
        Assert.Equal(ResourceType.Iron, Assert.Single(route.Specialty));
        Assert.True(iron.CanBuy);
        Assert.True(iron.Available > 0);
    }

    [Fact]
    public void CreateRoute_NeverDropsARateBelow015()
    {
        var dest = Destination(SettlementType.Village, ResourceType.Food);
        TradeDestinationService.EnsureDefaultRates(dest);
        dest.Resources.Find(r => r.ResourceType == ResourceType.Food)!.BuyRate = 0.1m;

        var route = TradeService.CreateRoute(dest, ProjectResultTier.Failure, week: 1, year: 0);

        // 0.1 * 0.65 = 0.065 -> floored at 0.15.
        Assert.Equal(0.15m, route.GetRate(ResourceType.Food).BuyRate);
        Assert.Equal(1m, route.GetRate(ResourceType.Gold).BuyRate);
        Assert.Equal(1m, route.GetRate(ResourceType.Gold).SellRate);
    }

    [Theory]
    [InlineData(-5, 1.00)]
    [InlineData(0, 1.00)]
    [InlineData(10, 1.10)]
    [InlineData(20, 1.20)]
    [InlineData(50, 1.20)] // capped at +20%
    public void ReputationBuyModifier(int reputation, double expected)
    {
        Assert.Equal((decimal)expected, TradeService.ReputationBuyModifier(reputation));
    }

    [Fact]
    public void WorkerTradeModifier_BestTradePlusExtras()
    {
        var best = Builders.Npc(NPCType.Merchant, "Best", ("Trade", 2));
        var extra = Builders.Npc(NPCType.Merchant, "Extra", ("Trade", 1));
        var unskilled = Builders.Peasant("Unskilled");
        var npcs = new List<NPC> { best, extra, unskilled };

        var empty = new Project();
        Assert.Equal(1m, TradeService.WorkerTradeModifier(empty, npcs));

        var one = new Project { AssignedWorkers = new List<string> { best.Id } };
        Assert.Equal(1.06m, TradeService.WorkerTradeModifier(one, npcs)); // +3% per best Trade level

        var two = new Project { AssignedWorkers = new List<string> { best.Id, extra.Id, unskilled.Id } };
        // unskilled does not count as an extra trader: +1% for the one extra.
        Assert.Equal(1.07m, TradeService.WorkerTradeModifier(two, npcs));
    }

    [Fact]
    public void EffectiveBuyRate_DemandSpikeReputationAndWorkers()
    {
        var route = OpenRoute(SettlementType.Town);
        var hold = Builders.NewHold();
        var noProject = (Project?)null;
        var npcs = hold.NPCs;

        // Town wood: base 2.
        Assert.Equal(2.00m, TradeService.EffectiveBuyRate(route, ResourceType.Wood, hold, noProject, npcs));

        // Demand: x1.4.
        route.CurrentDemand.Add(ResourceType.Wood);
        Assert.Equal(2.80m, TradeService.EffectiveBuyRate(route, ResourceType.Wood, hold, noProject, npcs));

        // Demand spike event: x1.5 more (while it has weeks left).
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id,
            ResourceType = ResourceType.Wood,
            Kind = TradeMarketEventKind.DemandSpike,
            WeeksRemaining = 2
        });
        Assert.Equal(4.20m, TradeService.EffectiveBuyRate(route, ResourceType.Wood, hold, noProject, npcs));
        hold.TradeMarketEvents.Single().WeeksRemaining = 0;
        Assert.Equal(2.80m, TradeService.EffectiveBuyRate(route, ResourceType.Wood, hold, noProject, npcs));

        // Reputation +10% and a Trade-2 worker team +6%.
        hold.Reputation = 10;
        var trader = Builders.Npc(NPCType.Merchant, "T", ("Trade", 2));
        npcs.Add(trader);
        var project = new Project { AssignedWorkers = new List<string> { trader.Id } };
        Assert.Equal(2.80m * 1.10m * 1.06m,
            TradeService.EffectiveBuyRate(route, ResourceType.Wood, hold, project, npcs));

        // Gold is always 1.
        Assert.Equal(1m, TradeService.EffectiveBuyRate(route, ResourceType.Gold, hold, project, npcs));
    }

    [Fact]
    public void EffectiveSellRate_SurplusCut_ZeroWhenNotSold_FloorAt015()
    {
        var route = OpenRoute(SettlementType.Village, ProjectResultTier.Success, ResourceType.Iron);
        var hold = Builders.NewHold();

        // Village specialty Iron sells at 1.12.
        Assert.Equal(1.12m, TradeService.EffectiveSellRate(route, ResourceType.Iron, hold));

        // The town does not sell wood at all.
        Assert.Equal(0m, TradeService.EffectiveSellRate(route, ResourceType.Wood, hold));

        // A surplus cuts the sell rate 40%; a floor of 0.15 holds.
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id,
            ResourceType = ResourceType.Iron,
            Kind = TradeMarketEventKind.Surplus,
            WeeksRemaining = 1
        });
        Assert.Equal(0.672m, TradeService.EffectiveSellRate(route, ResourceType.Iron, hold));

        route.GetRate(ResourceType.Iron).SellRate = 0.20m;
        Assert.Equal(0.15m, TradeService.EffectiveSellRate(route, ResourceType.Iron, hold)); // 0.20*0.6=0.12 -> 0.15

        Assert.Equal(1m, TradeService.EffectiveSellRate(route, ResourceType.Gold, hold));
    }

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(-3.5, 0)]
    [InlineData(0.4, 1)]   // a positive total never rounds to 0
    [InlineData(2.4, 2)]
    [InlineData(2.5, 3)]
    public void RoundTotal_WholeGold(double value, int expected)
    {
        Assert.Equal(expected, TradeService.RoundTotal((decimal)value));
    }

    [Fact]
    public void ExpectedReturn_SplitsValueEvenly_RoundsUp()
    {
        // Specialty Food so the route sells food back. Village: buy 0.68, sell 0.56.
        var route = OpenRoute(SettlementType.Village, ProjectResultTier.Success, ResourceType.Food);
        var hold = Builders.NewHold();
        var project = new Project
        {
            CargoOut = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Wood, Amount = 10 }
            }
        };

        // Outbound: 10 wood at village buy 1.7 (2 * 0.85) = 17 gold of value.
        Assert.Equal(17m, TradeService.OutboundValue(route, hold, project, hold.NPCs));

        var returned = TradeService.ComputeExpectedReturn(
            route, hold, project, hold.NPCs, new List<ResourceType> { ResourceType.Food });

        // Whole 17 share in food at 0.56: ceil(30.36) = 31.
        Assert.Equal(31, Assert.Single(returned).Amount);

        // Splitting the same value over food and gold halves each share.
        var split = TradeService.ComputeExpectedReturn(
            route, hold, project, hold.NPCs, new List<ResourceType> { ResourceType.Food, ResourceType.Gold });
        Assert.Equal(16, split.Find(c => c.ResourceType == ResourceType.Food)!.Amount); // ceil(8.5/0.56)
        Assert.Equal(9, split.Find(c => c.ResourceType == ResourceType.Gold)!.Amount);    // ceil(8.5/1)
    }

    [Fact]
    public void ExpectedReturn_SkipsGoodsTheTownDoesNotSell()
    {
        var route = OpenRoute(SettlementType.Village, ProjectResultTier.Success, ResourceType.Food);
        var hold = Builders.NewHold();
        var project = new Project
        {
            CargoOut = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Gold, Amount = 10 }
            }
        };

        var returned = TradeService.ComputeExpectedReturn(
            route, hold, project, hold.NPCs,
            new List<ResourceType> { ResourceType.Wood, ResourceType.Food, ResourceType.Gold });

        // Wood is filtered out (town does not sell it); the rest split 10 two ways.
        Assert.Equal(2, returned.Count);
        Assert.Null(returned.Find(c => c.ResourceType == ResourceType.Wood));
    }

    [Fact]
    public void BalancedTransaction_WhenTotalsRoundTheSame()
    {
        Assert.True(TradeService.TransactionIsBalanced(17m, 17.36m));   // both round to 17
        Assert.True(TradeService.TransactionIsBalanced(0.4m, 0.49m));   // both round to 1
        Assert.False(TradeService.TransactionIsBalanced(17m, 16.4m));   // 17 vs 16
    }
}
