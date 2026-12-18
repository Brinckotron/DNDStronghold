using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class MoraleTests
{
    private static NPC StarvingNpc(string name) => new NPC(NPCType.Peasant, name)
    {
        HungerState = HungerStatus.Starving,
        StarvationProgress = 4,
        RationLevel = RationLevel.None,
    };

    [Theory]
    [InlineData(100, MoraleStatus.Excellent)]
    [InlineData(81, MoraleStatus.Excellent)]
    [InlineData(80, MoraleStatus.Good)]
    [InlineData(61, MoraleStatus.Good)]
    [InlineData(60, MoraleStatus.Fair)]
    [InlineData(41, MoraleStatus.Fair)]
    [InlineData(40, MoraleStatus.Poor)]
    [InlineData(21, MoraleStatus.Poor)]
    [InlineData(20, MoraleStatus.Critical)]
    [InlineData(0, MoraleStatus.Critical)]
    public void StatusBands_At81_61_41_21(int morale, MoraleStatus expected)
    {
        var hold = Builders.NewHold();
        hold.CurrentMorale = morale;
        Assert.Equal(expected, Builders.Game.GetMoraleStatus());
    }

    [Fact]
    public void Baseline_Is50MinusTwoPerStarvingNpc()
    {
        var npc = StarvingNpc("Starving");
        var hold = Builders.NewHold(npcs: new[] { npc });
        var game = Builders.Game;

        Assert.Equal(50 - 2, game.GetMoraleBaseline());

        // A second starving mouth costs another two.
        var second = StarvingNpc("Also Starving");
        hold.NPCs.Add(second);
        Assert.Equal(50 - 4, game.GetMoraleBaseline());
    }

    [Fact]
    public void Baseline_AddsBuildingMoraleBonuses_AndClamps()
    {
        var hall = Builders.CompleteBuilding("Farm");
        hall.MoraleBonus = 5;
        var hold = Builders.NewHold(buildings: new[] { hall });
        var game = Builders.Game;

        Assert.Equal(55, game.GetMoraleBaseline());

        hall.MoraleBonus = 200;
        Assert.Equal(100, game.GetMoraleBaseline());
    }

    [Fact]
    public void Drift_MovesTowardBaseline_ByAtMostThree()
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;

        hold.CurrentMorale = 60; // baseline 50 -> down 3
        Builders.AdvanceWeek();
        Assert.Equal(57, hold.CurrentMorale);

        hold.CurrentMorale = 40; // baseline 50 -> up 3
        Builders.AdvanceWeek();
        Assert.Equal(43, hold.CurrentMorale);

        hold.CurrentMorale = 49; // closer than 3 -> lands on the baseline exactly
        Builders.AdvanceWeek();
        Assert.Equal(50, hold.CurrentMorale);
    }

    [Fact]
    public void Drift_StarvingNpcCostsOneMoraleAWeek()
    {
        var npc = StarvingNpc("Starving");
        var hold = Builders.NewHold(npcs: new[] { npc });

        Builders.AdvanceWeek();

        if (hold.NPCs.Contains(npc))
        {
            // Still here: baseline 48 pulls 50 down by 2, plus -1 for the starving NPC.
            Assert.Equal(47, hold.CurrentMorale);
        }
        else
        {
            // The 10% abandonment roll fired: -4 for leaving, then the same week's
            // drift pulls morale 3 back toward the now-starving-free baseline of 50.
            Assert.Equal(49, hold.CurrentMorale);
        }
    }

    [Fact]
    public void MoraleHold_StopsDrift_CountsDown_AnnouncesEnd()
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;
        hold.CurrentMorale = 60;

        game.SetMoraleHold(hold: true, untilRemoved: false, weeks: 2);

        Builders.AdvanceWeek();
        Assert.Equal(60, hold.CurrentMorale);
        Assert.Equal(1, hold.MoraleHoldWeeks);

        Builders.AdvanceWeek();
        Assert.Equal(60, hold.CurrentMorale);
        Assert.Equal(0, hold.MoraleHoldWeeks);
        Assert.Contains(hold.Journal, j => j.Description.Contains("no longer held"));

        Builders.AdvanceWeek();
        Assert.Equal(57, hold.CurrentMorale); // drifting again
    }

    [Fact]
    public void MoraleHold_UntilRemoved_NeverCountsDown()
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;
        hold.CurrentMorale = 60;

        game.SetMoraleHold(hold: true, untilRemoved: true, weeks: 0);
        Builders.AdvanceWeeks(3);
        Assert.Equal(60, hold.CurrentMorale);
        Assert.Equal(-1, hold.MoraleHoldWeeks);

        game.SetMoraleHold(hold: false, untilRemoved: false, weeks: 0);
        Builders.AdvanceWeek();
        Assert.Equal(57, hold.CurrentMorale);
    }

    [Fact]
    public void MoraleHold_DoesNotBlockFixedChanges()
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;
        game.SetMoraleHold(hold: true, untilRemoved: true, weeks: 0);
        hold.CurrentMorale = 60;

        game.OnNPCDeath("Someone");
        Assert.Equal(55, hold.CurrentMorale);
    }

    [Theory]
    [InlineData("death", -5)]
    [InlineData("abandonment", -4)]
    [InlineData("raid", -5)]
    [InlineData("mission success", 10)]
    [InlineData("mission failure", -5)]
    [InlineData("feast", 10)]
    public void FixedChanges_MoveMorale(string change, int delta)
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;

        switch (change)
        {
            case "death": game.OnNPCDeath("X"); break;
            case "abandonment": game.OnNPCAbandonment("X"); break;
            case "raid": game.OnRaid(); break;
            case "mission success": game.OnSuccessfulMission("X"); break;
            case "mission failure": game.OnFailedMission("X"); break;
            case "feast": game.OnFeastEvent(); break;
        }

        Assert.Equal(50 + delta, hold.CurrentMorale);
    }

    [Fact]
    public void FixedChanges_ClampToZeroAndHundred()
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;

        hold.CurrentMorale = 3;
        game.OnNPCDeath("X");
        Assert.Equal(0, hold.CurrentMorale);

        hold.CurrentMorale = 96;
        game.OnFeastEvent();
        Assert.Equal(100, hold.CurrentMorale);
    }

    [Fact]
    public void TemporaryEffect_AppliesAtOnce_AndReversesWhatItApplied()
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;

        game.AddTemporaryMoraleEffect("Festival", 10, 2, "A good week.");
        Assert.Equal(60, hold.CurrentMorale);
        var effect = hold.TemporaryMoraleEffects.Single();
        Assert.Equal(10, effect.AppliedDelta);
        Assert.Equal(60, game.GetMoraleBaseline()); // effect counts toward the baseline

        Builders.AdvanceWeek(); // duration 2 -> 1, still active; baseline 60, no drift
        Assert.Equal(60, hold.CurrentMorale);

        Builders.AdvanceWeek(); // duration 0: ends and reverses the +10 it applied
        Assert.Equal(50, hold.CurrentMorale);
        Assert.Empty(hold.TemporaryMoraleEffects);
        Assert.Equal(50, game.GetMoraleBaseline());
    }

    [Fact]
    public void TemporaryEffect_RecordsOnlyTheClampedDelta()
    {
        var hold = Builders.NewHold();
        var game = Builders.Game;

        hold.CurrentMorale = 95;
        game.AddTemporaryMoraleEffect("Short joy", 10, 1, "");
        Assert.Equal(100, hold.CurrentMorale);
        Assert.Equal(5, hold.TemporaryMoraleEffects.Single().AppliedDelta);

        // Week's drift: baseline 60 pulls 100 down 3 -> 97; then the +5 is reversed -> 92.
        Builders.AdvanceWeek();
        Assert.Equal(92, hold.CurrentMorale);
    }

    [Fact]
    public void EventWeeklyMorale_LandsAfterDrift()
    {
        var hold = Builders.NewHold();
        hold.CurrentMorale = 60;
        hold.ActiveEvents.Add(new ActiveStrongholdEvent
        {
            TemplateId = "festival",
            Name = "Festival",
            WeeklyMorale = 5,
            WeeksRemaining = 3,
        });

        Builders.AdvanceWeek();

        // Drift -3 toward baseline first (60 -> 57), then the event's +5 -> 62.
        Assert.Equal(62, hold.CurrentMorale);
    }
}
