using System.Text.Json;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;
using static DNDStrongholdApp.Tests.Builders;

namespace DNDStrongholdApp.Tests;

public class TradeGuidanceTests
{
    private static TradeAction Establish(Stronghold hold) => TradeGuidance.Office(hold, TradeGuidance.Establish, false);

    [Fact]
    public void MissingOfficeExplainsRestrictionsWithoutChangingCampaign()
    {
        var hold = NewHold();
        hold.AvailableBuildingTypes = [];
        Assert.Equal(TradeStep.Build, Establish(hold).Step);
        Assert.Contains("campaign", Establish(hold).Reason);
        hold.AvailableBuildingTypes.Add("TradeOffice");
        Keep(hold).ConstructionStatus = BuildingStatus.Planning;
        Assert.Contains("Keep level", Establish(hold).Reason);
        Assert.DoesNotContain(hold.Buildings, b => b.TypeName == "TradeOffice");
    }

    [Theory]
    [InlineData(BuildingStatus.Damaged)]
    [InlineData(BuildingStatus.Planning)]
    [InlineData(BuildingStatus.UnderConstruction)]
    public void ExistingSiteIsInspectedRatherThanReplaced(BuildingStatus status)
    {
        var office = CompleteBuilding("TradeOffice", 2);
        office.ConstructionStatus = status;
        var action = Establish(NewHold(buildings: [office]));
        Assert.Equal(TradeStep.Inspect, action.Step);
        Assert.Same(office, Assert.Single(action.Offices));
    }

    [Fact]
    public void StaffAndLevelAreRequiredEvenForPreferredOffice()
    {
        var a = CompleteBuilding("TradeOffice", 2, "East");
        var b = CompleteBuilding("TradeOffice", 2, "West");
        var one = Peasant("A");
        var two = Peasant("B");
        var hold = NewHold([one, two], [a, b]);
        Assert.Equal(TradeStep.Assign, Establish(hold).Step);
        Assign(b, two);
        Assert.Same(b, Establish(hold).Preferred(a.Id));
        Assign(a, one);
        Assert.Equal(TradeStep.Establish, Establish(hold).Step);
        Assert.Null(Establish(hold).Preferred(null));
        Assert.Same(a, Establish(hold).Preferred(a.Id));
        Assert.Same(b, Establish(hold).Preferred(b.Id));
        Assert.Equal(TradeStep.Inspect, TradeGuidance.Office(hold, "Missing catalog project", false).Step);
        a.Level = b.Level = 0;
        Assert.Equal(TradeStep.Inspect, Establish(hold).Step);
    }

    [Fact]
    public void BusyOfficeExplainsProgressAndReadiness()
    {
        var site = CompleteBuilding("TradeOffice", 2);
        var hold = NewHold(buildings: [site]);
        site.CurrentProject = new Project { Name = "Trade Fair", TimeRemaining = 2 };
        Assert.Equal(TradeStep.Projects, Establish(hold).Step);
        Assert.Contains("Trade Fair: 2 wk", Establish(hold).Reason);
        site.CurrentProject.TimeRemaining = 0;
        Assert.Contains("Ready to complete", Establish(hold).Reason);
    }

    [Fact]
    public void DispatchUsesSelectedIdAndRechecksBeforeCommit()
    {
        var site = CompleteBuilding("TradeOffice", 2);
        var worker = Peasant("A");
        var hold = NewHold([worker], [site]);
        Assign(site, worker);
        var route = new TradeRoute();
        var other = new TradeRoute();
        var draft = new Project { Name = TradeGuidance.Mission, TradeRouteId = route.Id, AssignedWorkers = [worker.Id] };
        TradeAction Send() => TradeGuidance.Dispatch(hold, route.Id, false);
        Assert.Equal(TradeStep.Blocked, Send().Step);
        hold.TradeRoutes.Add(route);
        route.Status = TradeRouteStatus.Closed;
        Assert.Contains("closed", Send().Reason);
        hold.TradeRoutes.Add(other);
        route.Status = TradeRouteStatus.Open;
        route.ActiveMissionProjectId = "busy";
        Assert.Contains("transit", Send().Reason);
        route.ActiveMissionProjectId = null;
        var before = JsonSerializer.Serialize(hold);
        Assert.Equal(TradeStep.Dispatch, Send().Step);
        Assert.True(TradeGuidance.CanLaunch(hold, site, draft));
        Assert.Equal(before, JsonSerializer.Serialize(hold));
        hold.TradeMarketEvents.Add(new TradeMarketEvent { RouteId = route.Id, Kind = TradeMarketEventKind.Quarantine, WeeksRemaining = 3 });
        Assert.Contains("3w", Send().Reason);
        Assert.False(TradeGuidance.CanLaunch(hold, site, draft));
        Assert.Equal(TradeStep.Dispatch, TradeGuidance.Dispatch(hold, other.Id, false).Step);
        hold.TradeMarketEvents.Clear();
        Assign(site);
        Assert.False(TradeGuidance.CanLaunch(hold, site, draft));
    }

    [Fact]
    public void CollapsedSummaryCountsOnlyStaffedAffordableProjectsWithAnAvailableRoute()
    {
        var site = CompleteBuilding("TradeOffice", 2);
        var worker = Peasant("A");
        var hold = NewHold([worker], [site], gold: 5);
        var options = new List<Project>
        {
            new() { Name = TradeGuidance.Mission },
            new() { Name = "Trade Fair", InitialCost = [new() { ResourceType = ResourceType.Gold, Amount = 10 }] }
        };
        string Summary() => TradeGuidance.ProjectSummary(hold, site, options);
        Assert.Contains("Assign workers", Summary());
        Assign(site, worker);
        Assert.Contains("Not enough resources", Summary());
        hold.TradeRoutes.Add(new TradeRoute());
        Assert.Equal("1 project available", Summary());
        SetAmount(hold, ResourceType.Gold, 10);
        Assert.Equal("2 projects available", Summary());
        hold.TradeRoutes[0].Status = TradeRouteStatus.Closed;
        Assert.Equal("1 project available", Summary());
        options.Clear();
        Assert.Contains("No projects", Summary());
    }

    [Fact]
    public void CustomDestinationCannotBypassReputationDuplicatesOrPendingWork()
    {
        var a = CompleteBuilding("TradeOffice", 2);
        var b = CompleteBuilding("TradeOffice", 2);
        var worker = Peasant("A");
        var hold = NewHold([worker], [a, b]);
        Assign(a, worker);
        var dest = new TradeDestination { Id = "custom", MinReputation = hold.Reputation + 1 };
        var draft = new Project { Name = TradeGuidance.Establish, CustomDestination = dest,
            TradeDestinationId = dest.Id, AssignedWorkers = [worker.Id] };
        bool Valid() => TradeGuidance.CanLaunch(hold, a, draft);
        Assert.False(Valid());
        hold.Reputation++;
        Assert.True(Valid());
        hold.TradeRoutes.Add(new TradeRoute { DestinationId = dest.Id });
        Assert.False(Valid());
        hold.TradeRoutes.Clear();
        b.CurrentProject = draft;
        Assert.False(Valid());
    }
}
