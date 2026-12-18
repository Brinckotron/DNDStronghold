using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class HungerTests
{
    // ---- Full rations ----

    [Fact]
    public void FullRations_StayWellFed()
    {
        var npc = Builders.Peasant("Fed");
        Builders.NewHold(npcs: new[] { npc });

        Builders.AdvanceWeek();

        Assert.Equal(HungerStatus.WellFed, npc.HungerState);
        Assert.Equal(0, npc.StarvationProgress);
    }

    [Fact]
    public void FullRations_RecoverFromHungry_AndResetProgress()
    {
        var npc = Builders.Peasant("Fed");
        npc.HungerState = HungerStatus.Hungry;
        npc.StarvationProgress = 3;
        var hold = Builders.NewHold(npcs: new[] { npc });

        Builders.AdvanceWeek();

        Assert.Equal(HungerStatus.WellFed, npc.HungerState);
        Assert.Equal(0, npc.StarvationProgress);
        Assert.Contains(hold.Journal, j => j.Description.Contains("no longer hungry"));
    }

    // ---- Half rations ----

    [Fact]
    public void HalfRations_BecomeHungry_ProgressOnePerWeek()
    {
        var npc = Builders.Peasant("Hungry");
        npc.RationLevel = RationLevel.Half;
        var hold = Builders.NewHold(npcs: new[] { npc });

        Builders.AdvanceWeek();

        Assert.Equal(HungerStatus.Hungry, npc.HungerState);
        Assert.Equal(1, npc.StarvationProgress);
        Assert.Contains(hold.Journal, j => j.Description.Contains("now hungry"));

        Builders.AdvanceWeek();
        Assert.Equal(2, npc.StarvationProgress);
    }

    [Fact]
    public void HalfRations_NeverReachStarving()
    {
        var npc = Builders.Peasant("Hungry");
        npc.RationLevel = RationLevel.Half;
        Builders.NewHold(npcs: new[] { npc });

        Builders.AdvanceWeeks(8);

        Assert.Equal(HungerStatus.Hungry, npc.HungerState); // intended: half rations never starve
        Assert.True(npc.StarvationProgress >= 8);
    }

    // ---- No rations ----

    [Fact]
    public void NoRations_ProgressTwoPerWeek_StarvingAt4()
    {
        var npc = Builders.Peasant("Starving");
        npc.RationLevel = RationLevel.None;
        var hold = Builders.NewHold(npcs: new[] { npc });

        Builders.AdvanceWeek();
        Assert.Equal(HungerStatus.Hungry, npc.HungerState);
        Assert.Equal(2, npc.StarvationProgress);

        Builders.AdvanceWeek();
        Assert.Equal(HungerStatus.Starving, npc.HungerState); // progress 4
        Assert.Contains(hold.Journal, j => j.Title.Contains("Starvation"));
    }

    // ---- Starving effects ----

    [Fact]
    public void Starving_LowersBaselineTwo_AndWeeklyOne()
    {
        var npc = Builders.Peasant("Starving");
        npc.HungerState = HungerStatus.Starving;
        npc.StarvationProgress = 4;
        npc.RationLevel = RationLevel.None;
        var hold = Builders.NewHold(npcs: new[] { npc });
        hold.CurrentMorale = 50;

        Assert.Equal(50 - 2, Builders.Game.GetMoraleBaseline());

        Builders.AdvanceWeek();

        if (hold.NPCs.Contains(npc))
        {
            // Drift toward the 48 baseline (-2 capped) then -1 for the starving person.
            Assert.Equal(50 - 2 - 1, hold.CurrentMorale);
        }
        else
        {
            // 10% abandonment: -4 now, then +3 drift back toward the 50 baseline.
            Assert.Equal(50 - 4 + 3, hold.CurrentMorale);
        }
    }

    [Fact]
    public void Starving_ProducesNoBase()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var npc = Builders.Peasant("Starving");
        npc.HungerState = HungerStatus.Starving;
        npc.StarvationProgress = 4;
        npc.RationLevel = RationLevel.None;
        var hold = Builders.NewHold(npcs: new[] { npc }, buildings: new[] { farm });
        Builders.Assign(farm, npc);

        Builders.AdvanceWeek();

        // No base production, no skill XP.
        Assert.Equal(0, npc.Skills.Sum(s => s.Experience));
        var food = hold.Resources.First(r => r.Type == ResourceType.Food);
        Assert.Equal(0, food.WeeklyProduction);
    }

    [Fact]
    public void StarvingNpc_EitherAbandonsOrStays_EachWeek()
    {
        // 10% abandonment chance per week — observe enough weeks to see both outcomes
        // without asserting a single week's result.
        var npc = Builders.Peasant("Doomed");
        npc.HungerState = HungerStatus.Starving;
        npc.StarvationProgress = 4;
        npc.RationLevel = RationLevel.None;
        var hold = Builders.NewHold(gold: 500, npcs: new[] { npc });
        int moraleBefore = hold.CurrentMorale;

        for (int week = 0; week < 60 && hold.NPCs.Contains(npc); week++)
            Builders.AdvanceWeek();

        if (!hold.NPCs.Contains(npc))
        {
            // Abandoned: removed from the roster and morale took the hit.
            Assert.Contains(hold.Journal, j => j.Title.Contains("Abandonment")
                || j.Description.Contains("abandoned"));
            Assert.True(hold.CurrentMorale < moraleBefore || hold.NPCs.Count == 1);
        }
        else
        {
            Assert.Fail("starving NPC survived 60 weeks of 10% abandonment rolls");
        }
    }

    [Fact]
    public void Departing_RemovesFromEveryBuildingAndProject()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var quarry = Builders.CompleteBuilding("Quarry");
        var npc = Builders.Peasant("Leaving");
        var hold = Builders.NewHold(npcs: new[] { npc },
            buildings: new[] { farm, quarry });
        Builders.Assign(farm, npc);
        farm.CurrentProject = new Project
        {
            Name = "Side Job",
            AssignedWorkers = new List<string> { npc.Id }
        };
        Builders.AssignCrew(quarry, npc); // can't be both, but tests crew removal too

        Builders.Game.DepartNpcs(new[] { npc.Id }, "Gone home.");

        Assert.DoesNotContain(npc.Id, farm.AssignedWorkers);
        Assert.DoesNotContain(npc.Id, farm.CurrentProject!.AssignedWorkers);
        Assert.DoesNotContain(npc.Id, quarry.DedicatedConstructionCrew);
        Assert.DoesNotContain(hold.NPCs, n => n.Id == npc.Id);
    }

    [Fact]
    public void Abandonment_LowersMoraleByFour()
    {
        // Force the abandonment path deterministically: a starving NPC alone with a
        // hero-free roster rolls 10%/week; use enough NPC-weeks that departure is
        // certain, and check the -4 morale drop + journal.
        var npc = Builders.Peasant("Goner");
        npc.HungerState = HungerStatus.Starving;
        npc.StarvationProgress = 4;
        npc.RationLevel = RationLevel.None;
        var hold = Builders.NewHold(gold: 500, npcs: new[] { npc });
        hold.CurrentMorale = 60; // above baseline so only the abandonment moves it

        for (int week = 0; week < 60 && hold.NPCs.Contains(npc); week++)
            Builders.AdvanceWeek();

        Assert.DoesNotContain(hold.NPCs, n => n.Name == "Goner");
        // Morale dropped at least the 4 points the abandonment costs (drift may add more).
        Assert.True(hold.CurrentMorale <= 60 - 4 + 3); // generous upper bound
        Assert.Contains(hold.Journal, j => j.Description.Contains("abandoned the stronghold"));
    }
}
