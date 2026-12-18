using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class TradeMissionTests
{
    private static TradeDestination Destination(params ResourceType[] specialty) =>
        new TradeDestination
        {
            Name = "Testton",
            SettlementType = SettlementType.Village,
            DistanceWeeks = 1,
            Specialty = specialty.ToList()
        };

    private static TradeRoute OpenRoute(params ResourceType[] specialty) =>
        TradeService.CreateRoute(Destination(specialty), ProjectResultTier.Success, week: 1, year: 0);

    private static Project Mission(params ResourceCost[] expected) =>
        new Project { Name = "Trade Mission", ExpectedReturn = expected.ToList() };

    // ---- Cargo loss ----

    [Fact]
    public void ApplyLoss_ZeroFraction_ReturnsNothing()
    {
        var expected = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Food, Amount = 30 }
        };

        Assert.Empty(TradeService.ApplyLoss(expected, 0m));
    }

    [Fact]
    public void ApplyLoss_FullFraction_CopiesExpected()
    {
        var expected = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Food, Amount = 30 },
            new ResourceCost { ResourceType = ResourceType.Wood, Amount = 3 }
        };

        var result = TradeService.ApplyLoss(expected, 1m);

        Assert.Equal(30, result.First(c => c.ResourceType == ResourceType.Food).Amount);
        Assert.Equal(3, result.First(c => c.ResourceType == ResourceType.Wood).Amount);
    }

    [Fact]
    public void ApplyLoss_HalfFraction_RoundsUp()
    {
        var expected = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Food, Amount = 30 },
            new ResourceCost { ResourceType = ResourceType.Wood, Amount = 3 }
        };

        var result = TradeService.ApplyLoss(expected, 0.5m);

        Assert.Equal(15, result.First(c => c.ResourceType == ResourceType.Food).Amount);
        Assert.Equal(2, result.First(c => c.ResourceType == ResourceType.Wood).Amount); // ceil(1.5)
    }

    [Fact]
    public void RollCargoLoss_StaysWithinKnownFractions()
    {
        var seen = new HashSet<decimal>();
        for (int i = 0; i < 400; i++)
        {
            var (fraction, _) = TradeService.RollCargoLoss();
            seen.Add(fraction);
            Assert.Contains(fraction, new decimal[] { 0m, 0.5m, 1m });
        }
        Assert.True(seen.Count > 1); // rolls actually vary
    }

    [Fact]
    public void RollCargoLoss_BanditsSameFractions()
    {
        var route = OpenRoute();
        var hold = Builders.NewHold();
        hold.TradeRoutes.Add(route);
        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Bandits, WeeksRemaining = 3
        });

        for (int i = 0; i < 400; i++)
        {
            var (fraction, _) = TradeService.RollCargoLoss(route, hold);
            Assert.Contains(fraction, new decimal[] { 0m, 0.5m, 1m });
        }
    }

    // ---- PackReturn ----

    [Fact]
    public void PackReturn_PacksExpected_WhenStockCovers()
    {
        var route = OpenRoute(ResourceType.Food); // village specialty: food in stock
        var hold = Builders.NewHold();
        route.GetRate(ResourceType.Food).Available = 50;
        var project = Mission(new ResourceCost { ResourceType = ResourceType.Food, Amount = 30 });

        var (packed, returned, note) =
            TradeService.PackReturn(route, hold, project, hold.NPCs);

        Assert.Equal(30, packed.First(c => c.ResourceType == ResourceType.Food).Amount);
        Assert.Empty(returned);
        Assert.Equal(string.Empty, note);
    }

    [Fact]
    public void PackReturn_ShortStock_PaysGoldInstead()
    {
        var route = OpenRoute(ResourceType.Food);
        var hold = Builders.NewHold();
        route.GetRate(ResourceType.Food).Available = 10;
        var project = Mission(new ResourceCost { ResourceType = ResourceType.Food, Amount = 30 });

        var (packed, returned, note) =
            TradeService.PackReturn(route, hold, project, hold.NPCs);

        Assert.Equal(10, packed.First(c => c.ResourceType == ResourceType.Food).Amount);
        int expectedGold = TradeService.RoundTotal(
            20 * TradeService.EffectiveSellRate(route, ResourceType.Food, hold));
        Assert.Equal(expectedGold, packed.First(c => c.ResourceType == ResourceType.Gold).Amount);
        Assert.Empty(returned);
        Assert.Contains("did not have 20 Food ready", note);
        Assert.Contains("Gold was paid instead", note);
    }

    [Fact]
    public void PackReturn_NoGold_ReturnsUnpaidCargo()
    {
        var route = OpenRoute(ResourceType.Food);
        var hold = Builders.NewHold();
        route.GetRate(ResourceType.Food).Available = 10;
        route.GetRate(ResourceType.Gold).Available = 0; // settlement cannot pay the shortfall
        var project = new Project
        {
            Name = "Trade Mission",
            ExpectedReturn = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Food, Amount = 30 }
            },
            CargoOut = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Wood, Amount = 10 }
            }
        };

        var (packed, returned, note) =
            TradeService.PackReturn(route, hold, project, hold.NPCs);

        Assert.Equal(10, packed.First(c => c.ResourceType == ResourceType.Food).Amount);
        var returnedWood = returned.FirstOrDefault(c => c.ResourceType == ResourceType.Wood);
        Assert.NotNull(returnedWood);
        Assert.InRange(returnedWood.Amount, 1, 10);
        Assert.Contains("returned unpaid", note);
    }

    [Fact]
    public void PackReturn_AskedGold_ComesFromStock()
    {
        var route = OpenRoute(ResourceType.Food);
        var hold = Builders.NewHold();
        route.GetRate(ResourceType.Gold).Available = 40;
        var project = Mission(new ResourceCost { ResourceType = ResourceType.Gold, Amount = 60 });

        var (packed, _, note) = TradeService.PackReturn(route, hold, project, hold.NPCs);

        Assert.Equal(40, packed.First(c => c.ResourceType == ResourceType.Gold).Amount);
        Assert.Contains("could not cover the payment", note);
    }
}
