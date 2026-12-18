using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class BuildingUpkeepTests
{
    private static int Upkeep(Building building, ResourceType type, params NPC[] workers)
    {
        // CalculateUpkeep reads building.AssignedWorkers, so mirror the list passed in.
        building.AssignedWorkers = workers.Select(w => w.Id).ToList();
        return building.CalculateUpkeep(workers.ToList())
            .FirstOrDefault(c => c.ResourceType == type)?.Amount ?? 0;
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    public void WorkerSalary_HalfHighestSkill_RoundedUp_Min1(int skill, int expected)
    {
        var npc = Builders.Npc(NPCType.Laborer, "W", ("Construction", skill));

        Assert.Equal(expected, UpkeepService.WorkerSalary(npc));
    }

    [Fact]
    public void WorkerSalary_UsesHighestSkill()
    {
        var npc = Builders.Npc(NPCType.Laborer, "W",
            ("Construction", 1), ("Farming", 4), ("Labor", 2));

        Assert.Equal(2, UpkeepService.WorkerSalary(npc)); // ceil(4/2)
    }

    [Fact]
    public void WorkerSalary_TraitsAdjust()
    {
        var plain = Builders.Npc(NPCType.Laborer, "P", ("Construction", 4));
        var pricey = Builders.WithTraits(
            Builders.Npc(NPCType.Laborer, "E", ("Construction", 4)), NPCTraitType.Expensive);
        var kind = Builders.WithTraits(
            Builders.Npc(NPCType.Laborer, "C", ("Construction", 4)), NPCTraitType.Charitable);

        Assert.Equal(3, UpkeepService.WorkerSalary(pricey));
        Assert.Equal(1, UpkeepService.WorkerSalary(kind));
        Assert.Equal(2, UpkeepService.WorkerSalary(plain));
    }

    [Fact]
    public void IdleBuilding_CostsNothing()
    {
        var farm = Builders.CompleteBuilding("Farm");

        Assert.Empty(farm.CalculateUpkeep(new List<NPC>()));
        Assert.Equal(0, Upkeep(farm, ResourceType.Gold));
    }

    [Fact]
    public void StaffedFarm_BasePlusSalaries()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var workers = new[] { Builders.Peasant("A"), Builders.Peasant("B") }; // salary 1 each

        Assert.Equal(4, Upkeep(farm, ResourceType.Gold, workers)); // base 2 + 1 + 1
    }

    [Fact]
    public void SkilledWorkers_RaiseSalaryBill()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var workers = new[]
        {
            Builders.Npc(NPCType.Farmer, "Skilled", ("Farming", 4)), // salary 2
            Builders.Peasant("Plain")                                // salary 1
        };

        Assert.Equal(5, Upkeep(farm, ResourceType.Gold, workers)); // base 2 + 2 + 1
    }

    [Fact]
    public void ProductionUpkeep_ScalesWithWorkers()
    {
        // Smithy level 1: Iron 1/worker, Wood 1 per 2 workers, no base upkeep.
        var smithy = Builders.CompleteBuilding("Smithy");
        var workers = new[]
        {
            Builders.Peasant("A"), Builders.Peasant("B"), Builders.Peasant("C")
        };

        Assert.Equal(3, Upkeep(smithy, ResourceType.Iron, workers));
        Assert.Equal(2, Upkeep(smithy, ResourceType.Wood, workers)); // ceil(3/2)
        Assert.Equal(3, Upkeep(smithy, ResourceType.Gold, workers)); // salaries only
    }

    [Fact]
    public void ProductionUpkeep_RoundsUpOddWorkerCount()
    {
        var smithy = Builders.CompleteBuilding("Smithy");
        var one = new[] { Builders.Peasant("A") };

        Assert.Equal(1, Upkeep(smithy, ResourceType.Iron, one));
        Assert.Equal(1, Upkeep(smithy, ResourceType.Wood, one)); // ceil(1/2)
    }

    [Fact]
    public void BuildingUnderConstruction_ChargesSalariesOnly()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var hold = Builders.NewHold(buildings: new[] { farm });
        var crew = Builders.Peasant("C");
        var worker = Builders.Npc(NPCType.Laborer, "W", ("Construction", 3)); // salary 2
        hold.NPCs.Add(crew);
        hold.NPCs.Add(worker);
        farm.AssignedWorkers = new List<string> { worker.Id };
        farm.DedicatedConstructionCrew = new List<string> { crew.Id };

        var upkeep = farm.CalculateUpkeep(hold.NPCs);

        var gold = Assert.Single(upkeep);
        Assert.Equal(ResourceType.Gold, gold.ResourceType);
        Assert.Equal(2 + 1, gold.Amount);
    }

    [Fact]
    public void FunctionalUpkeep_GoldOnlyBuildingsReportBaseAndSalaries()
    {
        var keep = Builders.CompleteBuilding("Keep");
        var steward = Builders.Npc(NPCType.Administrator, "Steward");
        steward.Title = "Steward";
        var info = new BuildingInfo
        {
            type = "Keep",
            upkeepScaling = new List<LevelUpkeepValue>
            {
                new LevelUpkeepValue { level = 1, resourceType = "Gold", baseValue = 4 }
            }
        };

        var components = keep.GetFunctionalUpkeep(info, new List<NPC> { steward });

        var gold = Assert.Single(components);
        Assert.Equal(4, gold.Base);
        Assert.Equal(1, gold.Salaries);
        Assert.Equal(5, gold.Total);
    }
}
