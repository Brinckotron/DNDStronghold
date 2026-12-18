using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class BuildingProductionTests
{
    // Farm level 1: Food 5/worker, bonuses Farming +1 and Labor +0.5 per level.

    private static int Produced(Building building, ResourceType type, params NPC[] workers) =>
        building.CalculateProduction(workers.ToList())
            .FirstOrDefault(p => p.ResourceType == type)?.Amount ?? 0;

    [Fact]
    public void PerWorkerBase_TimesWorkerCount()
    {
        var farm = Builders.CompleteBuilding("Farm");

        Assert.Equal(10, Produced(farm, ResourceType.Food,
            Builders.Peasant("A"), Builders.Peasant("B")));
        Assert.Equal(5, Produced(farm, ResourceType.Food, Builders.Peasant("A")));
        Assert.Equal(0, Produced(farm, ResourceType.Food));
    }

    [Fact]
    public void HungryWorker_HalvesBase()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hungry = Builders.Peasant("H");
        hungry.HungerState = HungerStatus.Hungry;

        // 5 + 2.5 = 7.5 -> floors to 7
        Assert.Equal(7, Produced(farm, ResourceType.Food, Builders.Peasant("F"), hungry));
    }

    [Fact]
    public void StarvingWorker_NoBase_ButHalfSkill()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var starving = Builders.Npc(NPCType.Farmer, "S", ("Farming", 3));
        starving.HungerState = HungerStatus.Starving;

        // base 0, skill 3 x 1 x 0.5 = 1.5 -> floors to 1
        Assert.Equal(1, Produced(farm, ResourceType.Food, starving));
    }

    [Fact]
    public void SkillBonus_AddsPerLevel()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var farmer = Builders.Npc(NPCType.Farmer, "F", ("Farming", 3));
        var hand = Builders.Npc(NPCType.Laborer, "L", ("Labor", 2));

        Assert.Equal(8, Produced(farm, ResourceType.Food, farmer)); // 5 + 3 x 1
        Assert.Equal(6, Produced(farm, ResourceType.Food, hand));   // 5 + 2 x 0.5
    }

    [Fact]
    public void StrongWeak_MovePhysicalSkillBonus()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var strong = Builders.WithTraits(
            Builders.Npc(NPCType.Farmer, "S", ("Farming", 2)), NPCTraitType.Strong);
        var weak = Builders.WithTraits(
            Builders.Npc(NPCType.Farmer, "K", ("Farming", 2)), NPCTraitType.Weak);

        Assert.Equal(7, Produced(farm, ResourceType.Food, strong)); // 5 + 2 x 1.25 = 7.5 -> 7
        Assert.Equal(6, Produced(farm, ResourceType.Food, weak));   // 5 + 2 x 0.75 = 6.5 -> 6
    }

    [Fact]
    public void StrongWeak_DoNotMoveNonPhysicalSkill()
    {
        // TradeOffice bonus is on Commerce (not a physical skill).
        var office = Builders.CompleteBuilding("TradeOffice");
        var strong = Builders.WithTraits(
            Builders.Npc(NPCType.Merchant, "S", ("Commerce", 2)), NPCTraitType.Strong);

        Assert.Equal(11, Produced(office, ResourceType.Gold, strong)); // 8 + 2 x 1.5, no trait effect
    }

    [Fact]
    public void ProjectWorkers_ProduceNothing()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var projectWorker = Builders.Peasant("P");
        var regular = Builders.Peasant("R");
        farm.CurrentProject = new Project
        {
            Name = "Harvest Festival",
            AssignedWorkers = new List<string> { projectWorker.Id }
        };

        farm.UpdateProduction(new List<NPC> { projectWorker, regular });

        Assert.Equal(5, farm.ActualProduction.First(p => p.ResourceType == ResourceType.Food).Amount);
    }

    [Fact]
    public void NonFunctional_ProducesNothing()
    {
        var farm = Builders.PlanningBuilding("Farm");

        farm.UpdateProduction(new List<NPC> { Builders.Peasant("P") });

        Assert.Empty(farm.ActualProduction);
    }

    [Fact]
    public void NoProductionAtLevel_NoOutput()
    {
        // Stables has no production at level 1.
        var stables = Builders.CompleteBuilding("Stables");

        stables.UpdateProduction(new List<NPC> { Builders.Peasant("P") });

        Assert.Empty(stables.ActualProduction);
    }

    [Fact]
    public void MoraleBonus_OnlyPrimaryResource_InBounds()
    {
        // Mine level 2: Iron 1/worker + Gold 5/worker. Primary = Gold.
        var mine = Builders.CompleteBuilding("Mine", level: 2);
        var worker = Builders.Peasant("M");
        mine.AssignedWorkers = new List<string> { worker.Id };

        int minGold = int.MaxValue, maxGold = int.MinValue;
        for (int i = 0; i < 300; i++)
        {
            mine.UpdateProduction(new List<NPC> { worker }, MoraleStatus.Excellent);
            int gold = mine.ActualProduction.First(p => p.ResourceType == ResourceType.Gold).Amount;
            minGold = System.Math.Min(minGold, gold);
            maxGold = System.Math.Max(maxGold, gold);
            // Iron is never the primary resource: morale never touches it.
            Assert.Equal(1, mine.ActualProduction.First(p => p.ResourceType == ResourceType.Iron).Amount);
        }

        Assert.Equal(5, minGold);
        Assert.InRange(maxGold, 6, 7); // bonus is 1..2 x 1 worker
    }

    [Fact]
    public void MoralePenalty_FloorsAtZero_InBounds()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var workers = new List<NPC>
        {
            Builders.Peasant("A"), Builders.Peasant("B"), Builders.Peasant("C")
        };
        farm.AssignedWorkers = workers.Select(w => w.Id).ToList();

        for (int i = 0; i < 300; i++)
        {
            farm.UpdateProduction(workers, MoraleStatus.Critical);
            int food = farm.ActualProduction.First(p => p.ResourceType == ResourceType.Food).Amount;
            Assert.InRange(food, 0, 15); // base 15, penalty up to 2 x 3 workers
        }
    }

    [Fact]
    public void MoraleBonus_WritesJournalMessage_WhenItApplies()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("M");
        farm.AssignedWorkers = new List<string> { worker.Id };

        bool sawMessage = false;
        for (int i = 0; i < 300 && !sawMessage; i++)
        {
            farm.LastMoraleJournalMessage = null;
            farm.UpdateProduction(new List<NPC> { worker }, MoraleStatus.Excellent);
            sawMessage = farm.LastMoraleJournalMessage != null;
        }

        Assert.True(sawMessage);
    }

    [Fact]
    public void FairMorale_NeverSwings()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("M");
        farm.AssignedWorkers = new List<string> { worker.Id };

        for (int i = 0; i < 50; i++)
        {
            farm.UpdateProduction(new List<NPC> { worker }, MoraleStatus.Fair);
            Assert.Equal(5, farm.ActualProduction.First(p => p.ResourceType == ResourceType.Food).Amount);
            Assert.Null(farm.LastMoraleJournalMessage);
        }
    }
}
