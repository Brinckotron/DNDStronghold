using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class ProjectLifecycleTests
{
    private static Project Generic(string name = "Harvest Festival", int duration = 2,
        int yield = 10, int minWorkers = 1)
    {
        return new Project
        {
            Name = name,
            Duration = duration,
            TimeRemaining = duration,
            MinWorkers = minWorkers,
            SuccessYield = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Food, Amount = yield }
            }
        };
    }

    private static (Stronghold hold, Building farm, NPC w1, NPC w2) Scenario(Project project)
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w1 = Builders.Peasant("A");
        var w2 = Builders.Peasant("B");
        var hold = Builders.NewHold(npcs: new[] { w1, w2 }, buildings: new[] { farm });
        Builders.Assign(farm, w1, w2);
        project.AssignedWorkers = new List<string> { w1.Id };
        farm.CurrentProject = project;
        return (hold, farm, w1, w2);
    }

    // ---- Weekly ticking ----

    [Fact]
    public void TimeRemaining_TicksDown_CompletesAtZero()
    {
        var project = Generic(duration: 2);
        var (_, farm, _, _) = Scenario(project);

        Builders.AdvanceWeek();
        Assert.Equal(1, project.TimeRemaining);
        Assert.True(project.HasTicked);
        Assert.Empty(Builders.Game.DrainPendingProjectCompletions());

        Builders.AdvanceWeek();
        Assert.Equal(0, project.TimeRemaining);
        var pending = Builders.Game.DrainPendingProjectCompletions();
        Assert.Single(pending);
        Assert.Same(project, pending[0].Project);
        Assert.Same(farm, pending[0].Building);
    }

    [Fact]
    public void Tick_OnlyCountsOncePerWeek()
    {
        var project = Generic(duration: 2);
        Scenario(project);

        Builders.AdvanceWeek();
        Builders.Game.OnGameStateChanged(); // must not double-tick

        Assert.Equal(1, project.TimeRemaining);
    }

    // ---- Completion ----

    [Fact]
    public void Finish_GrantsYield_WritesJournal_Report_ClearsProject()
    {
        var project = Generic(duration: 1);
        var (hold, farm, _, _) = Scenario(project);

        Builders.AdvanceWeek();
        Builders.Game.DrainPendingProjectCompletions();
        var result = Builders.Game.FinishProject(farm.Id, null, skipped: false);

        Assert.Equal(ProjectResultTier.Success, result.Tier);
        Assert.Equal(10, result.YieldGranted
            .First(c => c.ResourceType == ResourceType.Food).Amount);
        Assert.Null(farm.CurrentProject);
        Assert.Contains(hold.Journal, j =>
            j.Type == JournalEntryType.ProjectComplete && j.Title.Contains("complete"));
        Assert.Contains(hold.CurrentWeeklyReport!.CompletedProjects,
            p => p.Name.Contains("Harvest Festival"));
    }

    [Fact]
    public void Finish_NothingActive_SaysSo()
    {
        var farm = Builders.CompleteBuilding("Farm");
        Builders.NewHold(buildings: new[] { farm });

        var result = Builders.Game.FinishProject(farm.Id, null, skipped: false);

        Assert.Equal("No active project.", result.Summary);
    }

    // ---- Roll modes ----

    [Fact]
    public void RequiredRoll_TierFollowsD20PlusBonus()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w = Builders.Peasant("A");
        var hold = Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        // DC 100: even a 20 + bonus loses badly -> Failure.
        var losing = Generic(duration: 1);
        losing.RollMode = ProjectRollMode.Required;
        losing.DC = 100;
        losing.AssignedWorkers = new List<string> { w.Id };
        farm.CurrentProject = losing;
        var lost = Builders.Game.FinishProject(farm.Id, 20, skipped: false);
        Assert.Equal(ProjectResultTier.Failure, lost.Tier);
        Assert.Equal(20, lost.D20Total);

        // DC 1: 20 + bonus wins by plenty -> Exceptional.
        var winning = Generic(duration: 1);
        winning.RollMode = ProjectRollMode.Required;
        winning.DC = 1;
        winning.AssignedWorkers = new List<string> { w.Id };
        farm.CurrentProject = winning;
        var won = Builders.Game.FinishProject(farm.Id, 20, skipped: false);
        Assert.Equal(ProjectResultTier.Exceptional, won.Tier);
        Assert.Equal(15, won.YieldGranted
            .First(c => c.ResourceType == ResourceType.Food).Amount); // 10 x 1.5
    }

    [Fact]
    public void OptionalRoll_Skipped_IsStraightSuccess()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w = Builders.Peasant("A");
        Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        var project = Generic(duration: 1);
        project.RollMode = ProjectRollMode.Optional;
        project.DC = 100;
        project.AssignedWorkers = new List<string> { w.Id };
        farm.CurrentProject = project;

        var result = Builders.Game.FinishProject(farm.Id, 1, skipped: true);

        Assert.Equal(ProjectResultTier.Success, result.Tier);
        Assert.Null(result.D20Total);
    }

    [Fact]
    public void OptionalRoll_Taken_UsesTheRoll()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w = Builders.Peasant("A");
        Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        var project = Generic(duration: 1);
        project.RollMode = ProjectRollMode.Optional;
        project.DC = 100;
        project.AssignedWorkers = new List<string> { w.Id };
        farm.CurrentProject = project;

        var result = Builders.Game.FinishProject(farm.Id, 5, skipped: false);

        Assert.Equal(ProjectResultTier.Failure, result.Tier);
        Assert.Equal(5, result.D20Total);
    }

    // ---- Workers who cannot work ----

    [Fact]
    public void SickWorker_StopsProject_NextWeek()
    {
        var project = Generic(duration: 3);
        var (hold, farm, w1, _) = Scenario(project);
        w1.AddHealthState(NPCStateType.Sick); // can no longer work

        Builders.AdvanceWeek();

        Assert.Null(farm.CurrentProject);
        Assert.Contains(hold.Journal, j => j.Title.Contains("stopped")
            && j.Description.Contains("nothing was gained"));
    }

    [Fact]
    public void Finish_WithNoAbleWorkers_FailsAndKeepsCost()
    {
        var project = Generic(duration: 1);
        project.InitialCost = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Gold, Amount = 10 }
        };
        var (hold, farm, w1, _) = Scenario(project);
        w1.AddHealthState(NPCStateType.GravelyInjured);

        var result = Builders.Game.FinishProject(farm.Id, null, skipped: false);

        Assert.Equal(ProjectResultTier.Failure, result.Tier);
        Assert.Null(farm.CurrentProject);
        Assert.Contains(hold.Journal, j => j.Title.Contains("stopped"));
    }

    [Fact]
    public void MinWorkers_OneShort_StopsTheProject()
    {
        var project = Generic(duration: 3, minWorkers: 2);
        var (hold, farm, w1, w2) = Scenario(project);
        project.AssignedWorkers = new List<string> { w1.Id, w2.Id };
        w2.AddHealthState(NPCStateType.LightlyInjured);

        Builders.AdvanceWeek();

        Assert.Null(farm.CurrentProject);
        Assert.Contains(hold.Journal, j => j.Description.Contains("required workers"));
    }

    [Fact]
    public void Departing_RemovesWorkerFromProject()
    {
        var project = Generic(duration: 3);
        var (hold, farm, w1, _) = Scenario(project);
        project.AssignedWorkers.Add(Builders.Steward(hold).Id);

        Builders.Game.DepartNpcs(new[] { w1.Id }, "Gone home.");

        Assert.DoesNotContain(w1.Id, project.AssignedWorkers);
        Assert.DoesNotContain(hold.NPCs, n => n.Id == w1.Id);
        Assert.Contains(hold.Journal, j => j.Title.Contains("Departure"));
    }

    // ---- Repeating ----

    [Fact]
    public void Repeating_RePaysCost_AndResetsClock()
    {
        var project = Generic(duration: 1);
        project.Repeat = true;
        project.InitialCost = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Food, Amount = 5 }
        };
        var (hold, farm, _, _) = Scenario(project);
        int foodBefore = Builders.Amount(hold, ResourceType.Food);

        Builders.AdvanceWeek();
        Builders.Game.DrainPendingProjectCompletions();
        Builders.Game.FinishProject(farm.Id, null, skipped: false);

        Assert.Same(project, farm.CurrentProject); // continued
        Assert.Equal(project.Duration, project.TimeRemaining);
        Assert.False(project.HasTicked);
        // Food: -6 meals +5-6 production (w2 alone; w1 is on the project), then
        // +10 yield and -5 re-paid cost.
        Assert.InRange(Builders.Amount(hold, ResourceType.Food), foodBefore + 4, foodBefore + 5);
        Assert.Contains(hold.Journal, j => j.Title.Contains("continues"));
    }

    [Fact]
    public void Repeating_Stops_WhenCostUnaffordable()
    {
        var project = Generic(duration: 1);
        project.Repeat = true;
        project.InitialCost = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Gold, Amount = 10 }
        };
        var (hold, farm, _, _) = Scenario(project);
        Builders.SetAmount(hold, ResourceType.Gold, 5); // can't re-pay

        Builders.AdvanceWeek();
        Builders.Game.DrainPendingProjectCompletions();
        Builders.Game.FinishProject(farm.Id, null, skipped: false);

        Assert.Null(farm.CurrentProject);
        Assert.Contains(hold.Journal, j =>
            j.Description.Contains("Not enough Gold for another run"));
    }

    [Fact]
    public void Repeating_Stops_WhenBuildingNotOperating()
    {
        var project = Generic(duration: 1);
        project.Repeat = true;
        var (hold, farm, _, _) = Scenario(project);
        farm.ConstructionStatus = BuildingStatus.Damaged;

        Builders.AdvanceWeek();
        Builders.Game.DrainPendingProjectCompletions();
        Builders.Game.FinishProject(farm.Id, null, skipped: false);

        Assert.Null(farm.CurrentProject);
        Assert.Contains(hold.Journal, j =>
            j.Description.Contains("building is not operating"));
    }

    // ---- Establish Trade Route ----

    private static Building OfficeWithEstablish(out NPC worker, string destinationId = "millcreek",
        int dc = 0)
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        worker = Builders.Npc(NPCType.Merchant, "Trader");
        var hold = Builders.NewHold(npcs: new[] { worker }, buildings: new[] { office });
        Builders.Assign(office, worker);
        office.CurrentProject = new Project
        {
            Name = "Establish Trade Route",
            Duration = 1,
            TimeRemaining = 1,
            DC = dc,
            TradeDestinationId = destinationId,
            AssignedWorkers = new List<string> { worker.Id },
            InitialCost = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Gold, Amount = 10 }
            }
        };
        return office;
    }

    [Fact]
    public void EstablishRoute_OpensRoute_AtRolledQuality()
    {
        var office = OfficeWithEstablish(out _, dc: 1);
        var hold = Builders.Game.GetCurrentStronghold();

        var result = Builders.Game.FinishProject(office.Id, 20, skipped: false);

        Assert.Equal(ProjectResultTier.Exceptional, result.Tier);
        var route = Assert.Single(hold.TradeRoutes);
        Assert.Equal("millcreek", route.DestinationId);
        Assert.Equal(TradeRouteStatus.Open, route.Status);
        Assert.Equal(ProjectResultTier.Exceptional, route.FoundingQuality);
        Assert.Same(route, result.CreatedRoute);
        Assert.Null(office.CurrentProject);
    }

    [Fact]
    public void EstablishRoute_FailureTier_StillOpensRoute_OnBadTerms()
    {
        var office = OfficeWithEstablish(out _, dc: 100);
        var hold = Builders.Game.GetCurrentStronghold();

        var result = Builders.Game.FinishProject(office.Id, 1, skipped: false);

        Assert.Equal(ProjectResultTier.Failure, result.Tier);
        var route = Assert.Single(hold.TradeRoutes);
        Assert.Equal(ProjectResultTier.Failure, route.FoundingQuality);
        Assert.Contains("poorly", result.Mishap);
    }

    [Fact]
    public void EstablishRoute_AlreadyOpen_RefundsCost()
    {
        var office = OfficeWithEstablish(out _, dc: 1);
        var hold = Builders.Game.GetCurrentStronghold();
        var existing = TradeService.CreateRoute(
            TradeDestinationService.GetInstance().GetById("millcreek")!,
            ProjectResultTier.Success, hold.CurrentWeek, hold.YearsSinceFoundation);
        hold.TradeRoutes.Add(existing);
        int goldBefore = Builders.Amount(hold, ResourceType.Gold);

        var result = Builders.Game.FinishProject(office.Id, 20, skipped: false);

        Assert.Single(hold.TradeRoutes); // no second route
        Assert.Equal(10, result.YieldGranted
            .First(c => c.ResourceType == ResourceType.Gold).Amount);
        Assert.Equal(goldBefore + 10, Builders.Amount(hold, ResourceType.Gold));
        Assert.Contains("already open", result.Summary);
    }

    [Fact]
    public void EstablishRoute_DestinationGone_RefundsCost()
    {
        var office = OfficeWithEstablish(out _, destinationId: "no-such-place", dc: 1);
        var hold = Builders.Game.GetCurrentStronghold();

        var result = Builders.Game.FinishProject(office.Id, 20, skipped: false);

        Assert.Equal(ProjectResultTier.Failure, result.Tier);
        Assert.Empty(hold.TradeRoutes);
        Assert.Equal(10, result.YieldGranted
            .First(c => c.ResourceType == ResourceType.Gold).Amount);
        Assert.Contains("no longer in the catalog", result.Summary);
    }

    // ---- Trade Mission ----

    [Fact]
    public void TradeMission_Outcomes_StayWithinTiers()
    {
        var tiers = new HashSet<ProjectResultTier>();
        for (int i = 0; i < 200 && tiers.Count < 3; i++)
        {
            var office = Builders.CompleteBuilding("TradeOffice");
            var trader = Builders.Npc(NPCType.Merchant, "Trader");
            var hold = Builders.NewHold(npcs: new[] { trader }, buildings: new[] { office });
            var route = TradeService.CreateRoute(
                TradeDestinationService.GetInstance().GetById("millcreek")!,
                ProjectResultTier.Success, 1, 0);
            hold.TradeRoutes.Add(route);
            Builders.Assign(office, trader);
            office.CurrentProject = new Project
            {
                Name = "Trade Mission",
                Duration = 1,
                TimeRemaining = 1,
                TradeRouteId = route.Id,
                TradeDestinationId = "millcreek",
                ExpectedReturn = new List<ResourceCost>
                {
                    new ResourceCost { ResourceType = ResourceType.Food, Amount = 10 }
                },
                AssignedWorkers = new List<string> { trader.Id }
            };

            var result = Builders.Game.FinishProject(office.Id, null, skipped: false);
            tiers.Add(result.Tier);

            if (result.Tier == ProjectResultTier.Failure)
                Assert.Contains("lost", result.Summary);
            else if (result.Tier == ProjectResultTier.Partial)
                Assert.Contains("partial", result.Summary);
            else
                Assert.Contains("returned", result.Summary);
        }

        Assert.True(tiers.Count >= 2, "cargo loss never rolled in 200 missions");
    }

    [Fact]
    public void TradeMission_FullReturn_DeliversExpected()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var trader = Builders.Npc(NPCType.Merchant, "Trader");
        var hold = Builders.NewHold(npcs: new[] { trader }, buildings: new[] { office });
        var route = TradeService.CreateRoute(
            TradeDestinationService.GetInstance().GetById("millcreek")!,
            ProjectResultTier.Success, 1, 0);
        hold.TradeRoutes.Add(route);
        route.GetRate(ResourceType.Food).Available = 100;
        Builders.Assign(office, trader);
        office.CurrentProject = new Project
        {
            Name = "Trade Mission",
            Duration = 1,
            TimeRemaining = 1,
            TradeRouteId = route.Id,
            ExpectedReturn = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Food, Amount = 5 }
            },
            AssignedWorkers = new List<string> { trader.Id }
        };
        int foodBefore = Builders.Amount(hold, ResourceType.Food);

        for (int i = 0; i < 200; i++)
        {
            var result = Builders.Game.FinishProject(office.Id, null, skipped: false);
            if (result.Tier == ProjectResultTier.Success)
            {
                // Full cargo: at least the expected food lands (route stock covered it).
                Assert.True(Builders.Amount(hold, ResourceType.Food) > foodBefore);
                Assert.Null(office.CurrentProject);
                return;
            }
            // Loss happened; set the project up again for another try.
            office.CurrentProject = new Project
            {
                Name = "Trade Mission",
                Duration = 1,
                TimeRemaining = 1,
                TradeRouteId = route.Id,
                ExpectedReturn = new List<ResourceCost>
                {
                    new ResourceCost { ResourceType = ResourceType.Food, Amount = 5 }
                },
                AssignedWorkers = new List<string> { trader.Id }
            };
            route.GetRate(ResourceType.Food).Available = 100;
        }
        Assert.Fail("no full-return mission in 200 tries");
    }
}
