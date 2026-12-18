using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class BuildingConstructionTests
{
    private static NPC Worker(string name, int construction = 0) =>
        Builders.Npc(NPCType.Laborer, name, ("Construction", construction));

    [Fact]
    public void WeeklyPoints_AreBasePlusConstructionSkill()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var w1 = Worker("W1", 2);
        var w2 = Worker("W2", 0);
        var hold = Builders.NewHold(npcs: new[] { w1, w2 }, buildings: new[] { farm });
        farm.ConstructionStatus = BuildingStatus.UnderConstruction;
        Builders.Assign(farm, w1, w2);

        Assert.Equal(4, farm.WeeklyConstructionPoints); // (1+2) + (1+0)
    }

    [Fact]
    public void StrongWeak_ShiftConstructionPoints()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var strong = Builders.WithTraits(Worker("S", 1), NPCTraitType.Strong);
        var weak = Builders.WithTraits(Worker("K", 1), NPCTraitType.Weak);
        var hold = Builders.NewHold(npcs: new[] { strong, weak }, buildings: new[] { farm });
        farm.ConstructionStatus = BuildingStatus.UnderConstruction;
        Builders.Assign(farm, strong, weak);

        Assert.Equal((2 + 1) + (2 - 1), farm.WeeklyConstructionPoints);
    }

    [Fact]
    public void ConstructionCrew_CappedAtFive()
    {
        var workers = Enumerable.Range(0, 7).Select(i => Worker($"Crew{i}", 1)).ToArray();
        var farm = Builders.PlanningBuilding("Farm");
        Builders.NewHold(npcs: workers, buildings: new[] { farm });

        // The service refuses more than five outright.
        Builders.AssignCrew(farm, workers);
        Assert.Empty(farm.DedicatedConstructionCrew);

        // Five fit.
        Builders.AssignCrew(farm, workers.Take(5).ToArray());
        Assert.Equal(5, farm.DedicatedConstructionCrew.Count);

        // The model itself truncates anything over five.
        farm.AssignConstructionCrew(workers.Select(w => w.Id).ToList());
        Assert.Equal(5, farm.DedicatedConstructionCrew.Count);
    }

    [Fact]
    public void CrewAndRegularWorkers_Stack()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var reg = Worker("Reg", 1);
        var crew = Worker("Crew", 2);
        var hold = Builders.NewHold(npcs: new NPC[] { reg, crew }, buildings: new[] { farm });
        farm.ConstructionStatus = BuildingStatus.UnderConstruction;
        Builders.Assign(farm, reg);
        Builders.AssignCrew(farm, crew);
        farm.UpdateConstructionProgress(hold.NPCs);

        Assert.Equal(2 + 3, farm.WeeklyConstructionPoints);
    }

    [Fact]
    public void Planning_StartsConstruction_OnFirstWeek_AndCountsIt()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var w = Worker("W", 1);
        Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        Builders.AdvanceWeek();

        Assert.Equal(BuildingStatus.UnderConstruction, farm.ConstructionStatus);
        Assert.Equal(2, farm.CurrentConstructionPoints);
    }

    [Fact]
    public void Planning_WithoutWorkers_StaysPlanning()
    {
        var farm = Builders.PlanningBuilding("Farm");
        Builders.NewHold(buildings: new[] { farm });

        Builders.AdvanceWeek();

        Assert.Equal(BuildingStatus.Planning, farm.ConstructionStatus);
        Assert.Equal(0, farm.CurrentConstructionPoints);
    }

    [Fact]
    public void Completes_WhenPointsMeetRequirement()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var w = Worker("W", 4); // 5 points/week
        var hold = Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        farm.RequiredConstructionPoints = 6;
        Builders.Assign(farm, w);

        Builders.AdvanceWeek(); // 5 of 6
        Assert.Equal(BuildingStatus.UnderConstruction, farm.ConstructionStatus);
        Assert.Equal(5, farm.CurrentConstructionPoints);

        Builders.AdvanceWeek(); // 10 >= 6
        Assert.Equal(BuildingStatus.Complete, farm.ConstructionStatus);
        Assert.Equal(100, farm.ConstructionProgress);
        Assert.Contains(hold.CurrentWeeklyReport!.CompletedProjects,
            p => p.Type == "Building Construction" && p.Name == farm.Name);
    }

    [Fact]
    public void ConstructionTimeRemaining_RoundsUp()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var w = Worker("W", 3); // 4 points/week; farm needs 50
        Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        Builders.AdvanceWeek(); // 4 of 50 -> 46 left -> ceil(46/4) = 12

        Assert.Equal(12, farm.ConstructionTimeRemaining);
    }

    [Fact]
    public void Damage_Below50_DamagedAndCancelsProject()
    {
        var farm = Builders.CompleteBuilding("Farm");
        Builders.NewHold(buildings: new[] { farm });
        var project = new Project { Name = "Harvest Festival" };
        farm.CurrentProject = project;

        var cancelled = farm.Damage(60);

        Assert.Equal(40, farm.Condition);
        Assert.Equal(BuildingStatus.Damaged, farm.ConstructionStatus);
        Assert.Same(project, cancelled);
        Assert.Null(farm.CurrentProject);
    }

    [Fact]
    public void Damage_KeepsTradeMission()
    {
        var farm = Builders.CompleteBuilding("Farm");
        Builders.NewHold(buildings: new[] { farm });
        farm.CurrentProject = new Project { Name = "Trade Mission" };

        var cancelled = farm.Damage(60);

        Assert.Null(cancelled);
        Assert.NotNull(farm.CurrentProject);
        Assert.Equal(BuildingStatus.Damaged, farm.ConstructionStatus);
    }

    [Fact]
    public void Damage_FloorsAtZero()
    {
        var farm = Builders.CompleteBuilding("Farm");
        Builders.NewHold(buildings: new[] { farm });

        farm.Damage(120);

        Assert.Equal(0, farm.Condition);
        Assert.Equal(BuildingStatus.Damaged, farm.ConstructionStatus);
    }

    [Fact]
    public void Damage_Above50_StaysComplete()
    {
        var farm = Builders.CompleteBuilding("Farm");
        Builders.NewHold(buildings: new[] { farm });

        farm.Damage(30);

        Assert.Equal(70, farm.Condition);
        Assert.Equal(BuildingStatus.Complete, farm.ConstructionStatus);
    }

    [Fact]
    public void RepairCosts_AreHalfConstruction()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(gold: 100, wood: 20, stone: 20, buildings: new[] { farm });
        farm.Damage(60); // condition 40

        Assert.True(farm.StartRepair(hold.Resources));

        Assert.Equal(75, Builders.Amount(hold, ResourceType.Gold));  // 100 - 25
        Assert.Equal(10, Builders.Amount(hold, ResourceType.Wood));  // 20 - 10
        Assert.Equal(10, Builders.Amount(hold, ResourceType.Stone)); // 20 - 10
        Assert.Equal(BuildingStatus.Repairing, farm.ConstructionStatus);
        Assert.Equal(30, farm.RequiredConstructionPoints); // 50 x 0.6 damage share
    }

    [Fact]
    public void Repair_RequiresDamagedStatus()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(gold: 100, wood: 20, stone: 20, buildings: new[] { farm });

        Assert.False(farm.StartRepair(hold.Resources));
    }

    [Fact]
    public void Repair_RequiresResources()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(gold: 10, wood: 0, stone: 0, buildings: new[] { farm });
        farm.Damage(60);

        Assert.False(farm.StartRepair(hold.Resources));
        Assert.Equal(BuildingStatus.Damaged, farm.ConstructionStatus);
    }

    [Fact]
    public void Repair_RestoresCondition_WhenDone()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w = Worker("W", 4); // 5 points/week
        var hold = Builders.NewHold(gold: 100, wood: 20, stone: 20,
            npcs: new[] { w }, buildings: new[] { farm });
        farm.Damage(60);
        Assert.True(farm.StartRepair(hold.Resources)); // needs 30 points
        Builders.Assign(farm, w);

        Builders.AdvanceWeeks(5); // 25 of 30
        Assert.Equal(BuildingStatus.Repairing, farm.ConstructionStatus);

        Builders.AdvanceWeek(); // 30 of 30
        Assert.Equal(BuildingStatus.Complete, farm.ConstructionStatus);
        Assert.Equal(100, farm.Condition);
        Assert.Contains(hold.CurrentWeeklyReport!.CompletedProjects,
            p => p.Type == "Building Repair");
    }

    [Fact]
    public void RepairRequirement_StaysBaseTimesDamageShare()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w = Worker("W", 9);
        var hold = Builders.NewHold(gold: 500, wood: 200, stone: 200,
            npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);
        farm.Damage(60);
        farm.StartRepair(hold.Resources);
        Builders.AdvanceWeeks(3); // finishes first repair (30 pts at 10/wk)

        farm.Damage(60);
        farm.StartRepair(hold.Resources);

        Assert.Equal(30, farm.RequiredConstructionPoints); // base 50 x 0.6, not 30 x 0.6 = 18
    }

    [Fact]
    public void UpgradeCosts_Are50Plus10PercentPerLevel()
    {
        var farm = Builders.CompleteBuilding("Farm"); // level 1 -> x0.6
        var costs = farm.CalculateUpgradeCosts();
        Assert.Equal(30, costs.First(c => c.ResourceType == ResourceType.Gold).Amount);
        Assert.Equal(12, costs.First(c => c.ResourceType == ResourceType.Wood).Amount);
        Assert.Equal(12, costs.First(c => c.ResourceType == ResourceType.Stone).Amount);

        farm.Level = 2; // x0.7
        costs = farm.CalculateUpgradeCosts();
        Assert.Equal(35, costs.First(c => c.ResourceType == ResourceType.Gold).Amount);
        Assert.Equal(14, costs.First(c => c.ResourceType == ResourceType.Wood).Amount);
    }

    [Fact]
    public void StartUpgrade_RequiresWorkers()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(gold: 100, wood: 20, stone: 20, buildings: new[] { farm });

        Assert.False(farm.StartUpgrade(hold.Resources));
        Assert.Equal(BuildingStatus.Complete, farm.ConstructionStatus);
    }

    [Fact]
    public void StartUpgrade_DeductsCosts_SetsRequirement()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w = Worker("W", 1);
        var hold = Builders.NewHold(gold: 100, wood: 20, stone: 20,
            npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        Assert.True(farm.StartUpgrade(hold.Resources));

        Assert.Equal(BuildingStatus.Upgrading, farm.ConstructionStatus);
        Assert.Equal(30, farm.RequiredConstructionPoints); // 50 x 0.6
        Assert.Equal(70, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(8, Builders.Amount(hold, ResourceType.Wood));
    }

    [Fact]
    public void StartUpgrade_FailsAtMaxLevel()
    {
        var farm = Builders.CompleteBuilding("Farm", level: 5); // farm max level
        var w = Worker("W", 1);
        var hold = Builders.NewHold(gold: 1000, wood: 100, stone: 100,
            npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        Assert.False(farm.StartUpgrade(hold.Resources));
    }

    [Fact]
    public void Upgrade_RaisesLevelAndWorkerSlots()
    {
        // Granary slots go 1 -> 2 from level 1 to 2, so the gain is visible.
        var granary = Builders.CompleteBuilding("Granary");
        var w = Worker("W", 9); // 10 points/week; upgrade needs 40 x 0.6 = 24
        var hold = Builders.NewHold(gold: 200, wood: 100, stone: 100,
            npcs: new[] { w }, buildings: new[] { granary });
        Builders.Assign(granary, w);
        Assert.Equal(1, granary.WorkerSlots);
        Assert.True(granary.StartUpgrade(hold.Resources));

        Builders.AdvanceWeeks(3);

        Assert.Equal(BuildingStatus.Complete, granary.ConstructionStatus);
        Assert.Equal(2, granary.Level);
        Assert.Equal(2, granary.WorkerSlots);
        Assert.Contains(hold.CurrentWeeklyReport!.CompletedProjects,
            p => p.Type == "Building Upgrade");
    }

    [Fact]
    public void UpgradeRequirement_StaysBaseTimesMultiplier()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var w = Worker("W", 9);
        var hold = Builders.NewHold(gold: 500, wood: 200, stone: 200,
            npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);
        farm.StartUpgrade(hold.Resources);
        Builders.AdvanceWeeks(3); // level 2
        Assert.Equal(BuildingStatus.Complete, farm.ConstructionStatus);

        farm.StartUpgrade(hold.Resources);

        Assert.Equal(35, farm.RequiredConstructionPoints); // base 50 x 0.7, not 30 x 0.7 = 21
    }

    [Fact]
    public void AddBuilding_DeductsCost()
    {
        var hold = Builders.NewHold(gold: 100, wood: 30, stone: 30);

        Assert.True(Builders.Game.AddBuildingAndDeductCosts(new Building("Farm")));

        Assert.Equal(50, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(10, Builders.Amount(hold, ResourceType.Wood));
        Assert.Equal(10, Builders.Amount(hold, ResourceType.Stone));
        Assert.Contains(hold.Buildings, b => b.TypeName == "Farm"
            && b.ConstructionStatus == BuildingStatus.Planning);
    }

    [Fact]
    public void AddBuilding_WaivedCosts_DeductsNothing()
    {
        var hold = Builders.NewHold(gold: 100, wood: 30, stone: 30);

        Assert.True(Builders.Game.AddBuildingAndDeductCosts(new Building("Farm"), ignoreCosts: true));

        Assert.Equal(100, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(30, Builders.Amount(hold, ResourceType.Wood));
    }

    [Fact]
    public void AddBuilding_RefusesUnaffordable()
    {
        var hold = Builders.NewHold(gold: 10, wood: 0, stone: 0);

        Assert.False(Builders.Game.AddBuildingAndDeductCosts(new Building("Farm")));
        Assert.DoesNotContain(hold.Buildings, b => b.TypeName == "Farm");
    }

    [Fact]
    public void CancelPlanning_RefundsAndRemoves()
    {
        var farm = new Building("Farm");
        var hold = Builders.NewHold(gold: 100, wood: 30, stone: 30);
        Assert.True(Builders.Game.AddBuildingAndDeductCosts(farm));

        Assert.True(Builders.Game.CancelBuildingConstruction(farm.Id));

        Assert.DoesNotContain(hold.Buildings, b => b.Id == farm.Id);
        Assert.Equal(100, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(30, Builders.Amount(hold, ResourceType.Wood));
        Assert.Equal(30, Builders.Amount(hold, ResourceType.Stone));
    }

    [Fact]
    public void Cancel_RefusesOnceUnderway()
    {
        var farm = new Building("Farm");
        var w = Worker("W", 1);
        var hold = Builders.NewHold(gold: 100, wood: 30, stone: 30, npcs: new[] { w });
        Assert.True(Builders.Game.AddBuildingAndDeductCosts(farm));
        Builders.Assign(farm, w);
        Builders.AdvanceWeek(); // -> UnderConstruction

        Assert.False(Builders.Game.CancelBuildingConstruction(farm.Id));
        Assert.Contains(hold.Buildings, b => b.Id == farm.Id);
    }

    [Fact]
    public void CancelWaived_RefundsNothing()
    {
        var farm = new Building("Farm");
        var hold = Builders.NewHold(gold: 100, wood: 30, stone: 30);
        Assert.True(Builders.Game.AddBuildingAndDeductCosts(farm, ignoreCosts: true));

        Assert.True(Builders.Game.CancelBuildingConstruction(farm.Id));

        Assert.Equal(100, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(30, Builders.Amount(hold, ResourceType.Wood));
        Assert.Equal(30, Builders.Amount(hold, ResourceType.Stone));
    }

    [Fact]
    public void KeepGate_BlocksAboveKeepLevel()
    {
        var hold = Builders.NewHold(gold: 500, wood: 100, stone: 100, iron: 50);

        Assert.False(hold.KeepAllows("Smithy")); // needs Keep level 2
        Assert.False(Builders.Game.AddBuildingAndDeductCosts(new Building("Smithy")));
        Assert.DoesNotContain(hold.Buildings, b => b.TypeName == "Smithy");
    }

    [Fact]
    public void KeepGate_Level2OpensSmithy()
    {
        var hold = Builders.NewHold(gold: 500, wood: 100, stone: 100, iron: 50);
        Builders.Keep(hold).Level = 2;

        Assert.True(hold.KeepAllows("Smithy"));
        Assert.True(Builders.Game.AddBuildingAndDeductCosts(new Building("Smithy")));
    }

    [Fact]
    public void KeepUnderConstruction_CountsAsLevelZero()
    {
        var hold = Builders.NewHold();
        Builders.Keep(hold).ConstructionStatus = BuildingStatus.UnderConstruction;

        Assert.Equal(0, hold.EstablishedKeepLevel());
        Assert.False(hold.KeepAllows("Farm"));
    }

    [Fact]
    public void OffersBuildingType_RespectsList_KeepAlwaysOffered()
    {
        var hold = Builders.NewHold();
        hold.AvailableBuildingTypes = new List<string> { "Farm" };

        Assert.True(hold.OffersBuildingType("Farm"));
        Assert.False(hold.OffersBuildingType("Quarry"));
        Assert.True(hold.OffersBuildingType("Keep")); // central building is never switched off
    }

    [Fact]
    public void OffersBuildingType_NullList_OffersEverything()
    {
        var hold = Builders.NewHold();
        hold.AvailableBuildingTypes = null;

        Assert.True(hold.OffersBuildingType("Quarry"));
        Assert.True(hold.OffersBuildingType("Farm"));
    }

    [Fact]
    public void AssignWorkers_ReplacesList_KeepStewardStays()
    {
        var a = Worker("A");
        var b = Worker("B");
        var hold = Builders.NewHold(npcs: new[] { a, b });
        var keep = Builders.Keep(hold);
        var steward = Builders.Steward(hold);

        Builders.Assign(keep, a);
        Assert.Contains(steward.Id, keep.AssignedWorkers);
        Assert.Contains(a.Id, keep.AssignedWorkers);
        Assert.Equal(AssignmentType.Building, a.Assignment.Type);

        Builders.Assign(keep, b);
        Assert.DoesNotContain(a.Id, keep.AssignedWorkers);
        Assert.Contains(steward.Id, keep.AssignedWorkers);
        Assert.Equal(AssignmentType.Unassigned, a.Assignment.Type);
    }

    [Fact]
    public void NewStronghold_HasCompleteKeep_WithSteward()
    {
        var hold = Builders.NewHold();
        var keep = Builders.Keep(hold);
        var steward = Builders.Steward(hold);

        Assert.Equal(BuildingStatus.Complete, keep.ConstructionStatus);
        Assert.Equal(1, keep.Level);
        Assert.Equal("Steward", steward.Title);
        Assert.Contains(steward.Id, keep.AssignedWorkers);
    }

    [Fact]
    public void ConstructionXP_Construction5To10_Labor3To7()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var w = Worker("W", 0);
        var hold = Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        farm.ConstructionStatus = BuildingStatus.UnderConstruction;
        Builders.Assign(farm, w);

        farm.AwardWorkerSkillXP(hold.NPCs);

        Assert.InRange(w.Skills.First(s => s.Name == "Construction").Experience, 5, 10);
        Assert.InRange(w.Skills.First(s => s.Name == "Labor").Experience, 3, 7);
    }

    [Fact]
    public void ConstructionXP_StarvingWorkersGainNothing()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var w = Worker("W", 0);
        w.HungerState = HungerStatus.Starving;
        var hold = Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        farm.ConstructionStatus = BuildingStatus.UnderConstruction;
        Builders.Assign(farm, w);

        farm.AwardWorkerSkillXP(hold.NPCs);

        Assert.Equal(0, w.Skills.First(s => s.Name == "Construction").Experience);
        Assert.Equal(0, w.Skills.First(s => s.Name == "Labor").Experience);
    }

    [Fact]
    public void PlanningBuilding_AwardsNoXP()
    {
        var farm = Builders.PlanningBuilding("Farm"); // still Planning
        var w = Worker("W", 0);
        var hold = Builders.NewHold(npcs: new[] { w }, buildings: new[] { farm });
        Builders.Assign(farm, w);

        farm.AwardWorkerSkillXP(hold.NPCs);

        Assert.Equal(0, w.Skills.First(s => s.Name == "Construction").Experience);
    }
}
