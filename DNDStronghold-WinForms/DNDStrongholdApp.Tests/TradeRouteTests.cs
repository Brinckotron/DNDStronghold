using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class TradeRouteTests
{
    private static TradeDestination Destination(SettlementType type = SettlementType.Village,
        int minReputation = 0, params ResourceType[] specialty) =>
        new TradeDestination
        {
            Name = "Testton",
            SettlementType = type,
            DistanceWeeks = 1,
            MinReputation = minReputation,
            Specialty = specialty.ToList()
        };

    private static TradeRoute OpenRoute(ProjectResultTier quality = ProjectResultTier.Success,
        params ResourceType[] specialty) =>
        TradeService.CreateRoute(Destination(specialty: specialty), quality, week: 1, year: 0);

    [Fact]
    public void CreateRoute_FromDestination()
    {
        var route = OpenRoute(ProjectResultTier.Success, ResourceType.Food);

        Assert.Equal(TradeRouteStatus.Open, route.Status);
        Assert.Equal("Testton", route.Name);
        Assert.Equal(SettlementType.Village, route.SettlementType);
        Assert.Equal(ProjectResultTier.Success, route.FoundingQuality);
        Assert.Equal(1m, route.GetRate(ResourceType.Gold).BuyRate);
        Assert.Equal(1m, route.GetRate(ResourceType.Gold).SellRate);
    }

    [Fact]
    public void CanSendCaravan_NeedsOpenUnoccupiedNoQuarantine()
    {
        var route = OpenRoute();
        var hold = Builders.NewHold();
        hold.TradeRoutes.Add(route);

        Assert.True(TradeService.CanSendCaravan(route, hold));

        route.Status = TradeRouteStatus.Closed;
        Assert.False(TradeService.CanSendCaravan(route, hold));
        route.Status = TradeRouteStatus.Open;

        route.ActiveMissionProjectId = "some-project";
        Assert.False(TradeService.CanSendCaravan(route, hold));
        route.ActiveMissionProjectId = null;

        hold.TradeMarketEvents.Add(new TradeMarketEvent
        {
            RouteId = route.Id, Kind = TradeMarketEventKind.Quarantine, WeeksRemaining = 2
        });
        Assert.False(TradeService.CanSendCaravan(route, hold));
    }

    [Fact]
    public void IsOccupied_TracksActiveMission()
    {
        var route = OpenRoute();
        Assert.False(route.IsOccupied);

        route.ActiveMissionProjectId = "p1";
        Assert.True(route.IsOccupied);
    }

    [Fact]
    public void ReconcileOccupancy_FreesRouteWhenProjectGone()
    {
        var route = OpenRoute();
        var office = Builders.CompleteBuilding("TradeOffice");
        var hold = Builders.NewHold(buildings: new[] { office });
        hold.TradeRoutes.Add(route);
        route.ActiveMissionProjectId = "ghost-project";

        TradeService.ReconcileOccupancy(hold);
        Assert.False(route.IsOccupied);

        office.CurrentProject = new Project { Name = "Trade Mission", Id = "live-project" };
        route.ActiveMissionProjectId = "live-project";
        TradeService.ReconcileOccupancy(hold);
        Assert.True(route.IsOccupied); // project still running: stays occupied
    }

    [Fact]
    public void CloseRoute_BlocksWhileOccupied_JournalsWhenClosed()
    {
        var route = OpenRoute();
        var hold = Builders.NewHold();
        hold.TradeRoutes.Add(route);
        route.ActiveMissionProjectId = "p1";

        Assert.Contains("still using this route", TradeService.CloseRoute(hold, route.Id));
        Assert.Equal(TradeRouteStatus.Open, route.Status);

        route.ActiveMissionProjectId = null;
        Assert.Equal(string.Empty, TradeService.CloseRoute(hold, route.Id));
        Assert.Equal(TradeRouteStatus.Closed, route.Status);
        Assert.Contains(hold.Journal, j => j.Description.Contains("closed"));

        Assert.Contains("already closed", TradeService.CloseRoute(hold, route.Id));
        Assert.Contains("not found", TradeService.CloseRoute(hold, "no-such-route"));
    }

    [Fact]
    public void ReputationGate_BlocksLowReputation_WaivedAfterDM()
    {
        var dest = Destination(minReputation: 10);
        var hold = Builders.NewHold();
        hold.Reputation = 5;

        Assert.True(TradeService.ReputationBlocks(hold, dest));

        TradeService.WaiveReputation(hold, dest.Id);
        Assert.False(TradeService.ReputationBlocks(hold, dest));

        hold.Reputation = 10;
        var other = Destination(minReputation: 10);
        Assert.False(TradeService.ReputationBlocks(hold, other)); // enough rep: no waiver needed
    }

    [Fact]
    public void HasOpenRouteTo_MatchesDestination()
    {
        var route = OpenRoute();
        route.DestinationId = "dest-1";
        var hold = Builders.NewHold();
        hold.TradeRoutes.Add(route);

        Assert.True(TradeService.HasOpenRouteTo(hold, "dest-1"));
        Assert.False(TradeService.HasOpenRouteTo(hold, "dest-2"));

        route.Status = TradeRouteStatus.Closed;
        Assert.False(TradeService.HasOpenRouteTo(hold, "dest-1"));
    }

    [Fact]
    public void HasPendingEstablish_FindsInFlightEstablish()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var other = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(buildings: new[] { office, other });
        office.CurrentProject = new Project
        {
            Name = "Establish Trade Route",
            TradeDestinationId = "dest-1"
        };

        Assert.True(TradeService.HasPendingEstablish(hold, "dest-1"));
        Assert.False(TradeService.HasPendingEstablish(hold, "dest-2"));
        Assert.False(TradeService.HasPendingEstablish(hold, "dest-1", exceptBuildingId: office.Id));
        Assert.True(TradeService.HasPendingEstablish(hold, "dest-1", exceptBuildingId: other.Id));
    }

    [Fact]
    public void NpcOnTradeMission_IsAway()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var traveler = Builders.Peasant("Caravaner");
        var hold = Builders.NewHold(npcs: new[] { traveler }, buildings: new[] { office });
        Builders.Assign(office, traveler);
        office.CurrentProject = new Project
        {
            Name = "Trade Mission",
            AssignedWorkers = new List<string> { traveler.Id }
        };

        Assert.True(CombatService.IsAway(traveler, hold));
    }

    [Fact]
    public void NpcOnReconnaissance_IsAway()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var scout = Builders.Peasant("Scout");
        var hold = Builders.NewHold(npcs: new[] { scout }, buildings: new[] { office });
        Builders.Assign(office, scout);
        office.CurrentProject = new Project
        {
            Name = "Reconnaissance",
            AssignedWorkers = new List<string> { scout.Id }
        };

        Assert.True(CombatService.IsAway(scout, hold));
    }

    [Fact]
    public void NpcOnOrdinaryProject_IsNotAway()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("Hand");
        var hold = Builders.NewHold(npcs: new[] { worker }, buildings: new[] { farm });
        Builders.Assign(farm, worker);
        farm.CurrentProject = new Project
        {
            Name = "Harvest Festival",
            AssignedWorkers = new List<string> { worker.Id }
        };

        Assert.False(CombatService.IsAway(worker, hold));
    }

    [Fact]
    public void ProjectOnRosterButNotAssigned_IsNotAway()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("Hand");
        var hold = Builders.NewHold(npcs: new[] { worker }, buildings: new[] { farm });
        Builders.Assign(farm, worker);
        farm.CurrentProject = new Project { Name = "Trade Mission" }; // nobody assigned

        Assert.False(CombatService.IsAway(worker, hold));
    }
}
