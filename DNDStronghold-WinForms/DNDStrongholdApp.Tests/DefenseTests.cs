using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class DefenseTests
{
    private static DefenseSnapshot Snap(Stronghold hold) => CombatService.Calculate(hold);

    // ---- Building defense ----

    [Fact]
    public void KeepLevel1_Contributes10()
    {
        var hold = Builders.NewHold(); // Keep L1 only

        var snap = Snap(hold);

        Assert.Equal(10, snap.BuildingDefense);
        Assert.Equal(10, snap.TotalDefense); // steward's 0.5 floors to 0
        Assert.Equal(0, snap.RoundOneDefense); // round one is NPC combat only
    }

    [Fact]
    public void HigherKeepLevel_UsesHighestScalingAtOrBelow()
    {
        var hold = Builders.NewHold();
        Builders.Keep(hold).Level = 3;

        var snap = Snap(hold);

        Assert.Equal(20, snap.BuildingDefense); // Keep scaling L3 -> 20
    }

    [Fact]
    public void PlanningBuilding_ContributesZero()
    {
        var hold = Builders.NewHold(
            buildings: new[] { Builders.PlanningBuilding("Barracks") });

        Assert.Equal(10, Snap(hold).BuildingDefense); // catalog 5 ignored while Planning
    }

    [Fact]
    public void UnderConstruction_ContributesZero()
    {
        var barracks = Builders.PlanningBuilding("Barracks");
        barracks.ConstructionStatus = BuildingStatus.UnderConstruction;
        var hold = Builders.NewHold(buildings: new[] { barracks });

        Assert.Equal(10, Snap(hold).BuildingDefense);
    }

    [Fact]
    public void Condition_Below50_Halves()
    {
        var barracks = Builders.CompleteBuilding("Barracks");
        barracks.Condition = 40;
        var hold = Builders.NewHold(buildings: new[] { barracks });

        Assert.Equal(10 + 2, Snap(hold).BuildingDefense); // 5 halved to 2
    }

    [Fact]
    public void Condition_Below25_ContributesZero()
    {
        var barracks = Builders.CompleteBuilding("Barracks");
        barracks.Condition = 24;
        var hold = Builders.NewHold(buildings: new[] { barracks });

        Assert.Equal(10, Snap(hold).BuildingDefense);
    }

    [Fact]
    public void NonDefenseBuilding_AddsNothing()
    {
        var hold = Builders.NewHold(
            buildings: new[] { Builders.CompleteBuilding("Farm") });

        Assert.Equal(10, Snap(hold).BuildingDefense);
    }

    // ---- Fighter combat value ----

    [Fact]
    public void Fighter_ValueIsHalfPlusCombat()
    {
        var fighter = Builders.Npc(NPCType.Militia, "G", ("Combat", 3));
        var hold = Builders.NewHold(npcs: new[] { fighter });

        var snap = Snap(hold);

        // fighter 0.5 + 3 = 3.5, steward 0.5 -> floor 4
        Assert.Equal(4, snap.NpcCombat);
        Assert.Equal(2, snap.FighterCount);
    }

    [Fact]
    public void Spellcasting_AddsToCombatValue()
    {
        var caster = Builders.Npc(NPCType.Scholar, "W", ("Arcana", 4));
        caster.Spellcaster = true; // SpellcastingLevel is 0 unless flagged
        var hold = Builders.NewHold(npcs: new[] { caster });

        var snap = Snap(hold);

        // 0.5 + 0 combat + 4 spellcasting = 4.5; steward 0.5 -> floor 5
        Assert.Equal(5, snap.NpcCombat);
    }

    [Fact]
    public void LightlyInjured_HalvesSkillKeepsBase()
    {
        var fighter = Builders.Npc(NPCType.Militia, "G", ("Combat", 3));
        fighter.AddHealthState(NPCStateType.LightlyInjured);
        var hold = Builders.NewHold(npcs: new[] { fighter });

        var snap = Snap(hold);

        // fighter 0.5 + 1.5 = 2.0, steward 0.5 -> floor 2
        Assert.Equal(2, snap.NpcCombat);
    }

    [Fact]
    public void Starving_HalvesSkillKeepsBase()
    {
        var fighter = Builders.Npc(NPCType.Militia, "G", ("Combat", 3));
        fighter.HungerState = HungerStatus.Starving;
        var hold = Builders.NewHold(npcs: new[] { fighter });

        Assert.Equal(2, Snap(hold).NpcCombat);
    }

    [Fact]
    public void ZeroSkillImpaired_CannotFight()
    {
        var npc = Builders.Peasant("Hurt"); // no combat skill
        npc.AddHealthState(NPCStateType.LightlyInjured);
        var hold = Builders.NewHold(npcs: new[] { npc });

        var snap = Snap(hold);

        Assert.Equal(1, snap.FighterCount); // only the steward
    }

    [Fact]
    public void Sick_CannotFight()
    {
        var fighter = Builders.Npc(NPCType.Militia, "G", ("Combat", 5));
        fighter.AddHealthState(NPCStateType.Sick);
        var hold = Builders.NewHold(npcs: new[] { fighter });

        Assert.Equal(1, Snap(hold).FighterCount);
    }

    [Fact]
    public void GravelyInjured_CannotFight()
    {
        var fighter = Builders.Npc(NPCType.Militia, "G", ("Combat", 5));
        fighter.AddHealthState(NPCStateType.GravelyInjured);
        var hold = Builders.NewHold(npcs: new[] { fighter });

        Assert.Equal(1, Snap(hold).FighterCount);
    }

    [Fact]
    public void Dead_CannotFight()
    {
        var fighter = Builders.Npc(NPCType.Militia, "G", ("Combat", 5));
        fighter.IsAlive = false;
        var hold = Builders.NewHold(npcs: new[] { fighter });

        Assert.Equal(1, Snap(hold).FighterCount);
    }

    [Fact]
    public void AwayOnMission_CannotFight()
    {
        var fighter = Builders.Npc(NPCType.Militia, "G", ("Combat", 5));
        fighter.Assignment = new NPCAssignment { Type = AssignmentType.Mission };
        var hold = Builders.NewHold(npcs: new[] { fighter });

        Assert.Equal(1, Snap(hold).FighterCount);
    }

    [Fact]
    public void OnTradeMissionProject_CannotFight()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var trader = Builders.Npc(NPCType.Merchant, "T", ("Combat", 5));
        var hold = Builders.NewHold(npcs: new[] { trader }, buildings: new[] { office });
        Builders.Assign(office, trader);
        office.CurrentProject = new Project
        {
            Name = "Trade Mission",
            AssignedWorkers = new List<string> { trader.Id }
        };

        Assert.Equal(1, Snap(hold).FighterCount);
    }

    // ---- Watchtower perception ----

    [Fact]
    public void WatchtowerCrew_OnePlusPerception()
    {
        var tower = Builders.CompleteBuilding("Watchtower");
        var lookout = Builders.Npc(NPCType.Scout, "Eyes", ("Perception", 2));
        var hold = Builders.NewHold(npcs: new[] { lookout }, buildings: new[] { tower });
        Builders.Assign(tower, lookout);

        Assert.Equal(3, Snap(hold).Perception);
        Assert.Equal(1, Snap(hold).LookoutCount);
    }

    [Fact]
    public void Patrol_TriplesPerception()
    {
        var tower = Builders.CompleteBuilding("Watchtower");
        var lookout = Builders.Npc(NPCType.Scout, "Eyes", ("Perception", 2));
        var hold = Builders.NewHold(npcs: new[] { lookout }, buildings: new[] { tower });
        Builders.Assign(tower, lookout);
        tower.CurrentProject = new Project
        {
            Name = "Patrol",
            AssignedWorkers = new List<string> { lookout.Id }
        };

        Assert.Equal(1 + 2 * 3, Snap(hold).Perception);
    }

    [Fact]
    public void DeadLookout_NotCounted()
    {
        var tower = Builders.CompleteBuilding("Watchtower");
        var lookout = Builders.Npc(NPCType.Scout, "Eyes", ("Perception", 2));
        lookout.IsAlive = false;
        var hold = Builders.NewHold(npcs: new[] { lookout }, buildings: new[] { tower });
        Builders.Assign(tower, lookout);

        Assert.Equal(0, Snap(hold).Perception);
    }

    [Fact]
    public void TwoTowers_CrewCountedOnce()
    {
        var t1 = Builders.CompleteBuilding("Watchtower");
        var t2 = Builders.CompleteBuilding("Watchtower");
        var lookout = Builders.Npc(NPCType.Scout, "Eyes", ("Perception", 0));
        var hold = Builders.NewHold(npcs: new[] { lookout }, buildings: new[] { t1, t2 });
        Builders.Assign(t1, lookout);
        t2.AssignedWorkers.Add(lookout.Id); // same id listed on both towers

        Assert.Equal(1, Snap(hold).Perception); // counted once
    }

    [Fact]
    public void EventPerception_AddsToTotal()
    {
        var tower = Builders.CompleteBuilding("Watchtower");
        var lookout = Builders.Peasant("Eyes");
        var hold = Builders.NewHold(npcs: new[] { lookout }, buildings: new[] { tower });
        Builders.Assign(tower, lookout);
        hold.ActiveEvents.Add(new ActiveStrongholdEvent { PerceptionModifier = -2 });
        hold.ActiveEvents.Add(new ActiveStrongholdEvent { PerceptionModifier = 5 });

        Assert.Equal(1 - 2 + 5, Snap(hold).Perception);
        Assert.Equal(3, Snap(hold).EventPerception);
    }
}
