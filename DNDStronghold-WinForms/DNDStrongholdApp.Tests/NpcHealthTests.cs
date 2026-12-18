using System.Linq;
using DNDStrongholdApp.Models;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class NpcHealthTests
{
    [Theory]
    [InlineData(NPCStateType.Sick)]
    [InlineData(NPCStateType.LightlyInjured)]
    [InlineData(NPCStateType.GravelyInjured)]
    public void AnyHealthState_MakesNpcUnavailable(NPCStateType state)
    {
        var npc = Builders.Peasant("Hurt");
        npc.AddHealthState(state);

        Assert.Equal(NPCStatus.Unavailable, npc.Status);
        Assert.Contains(npc.States, s => s.Type == state);
    }

    [Fact]
    public void DuplicateStates_AreNotAdded()
    {
        var npc = Builders.Peasant("Hurt");
        npc.AddHealthState(NPCStateType.Sick);
        npc.AddHealthState(NPCStateType.Sick);

        Assert.Single(npc.States);
    }

    [Fact]
    public void RemovingLastState_StatusFollowsAssignment()
    {
        var npc = Builders.Peasant("Hurt");
        npc.AddHealthState(NPCStateType.LightlyInjured);
        npc.RemoveHealthState(NPCStateType.LightlyInjured);
        Assert.Equal(NPCStatus.Available, npc.Status);

        npc.Assignment = new NPCAssignment { Type = AssignmentType.Building, TargetId = "b", TargetName = "B" };
        npc.AddHealthState(NPCStateType.Sick);
        npc.RemoveHealthState(NPCStateType.Sick);
        Assert.Equal(NPCStatus.BuildingAssigned, npc.Status);

        npc.Assignment = new NPCAssignment { Type = AssignmentType.Project, TargetId = "p", TargetName = "P" };
        npc.AddHealthState(NPCStateType.GravelyInjured);
        npc.RemoveHealthState(NPCStateType.GravelyInjured);
        Assert.Equal(NPCStatus.ProjectAssigned, npc.Status);

        npc.Assignment = new NPCAssignment { Type = AssignmentType.Mission, TargetId = "m", TargetName = "M" };
        npc.AddHealthState(NPCStateType.Sick);
        npc.RemoveHealthState(NPCStateType.Sick);
        Assert.Equal(NPCStatus.OnMission, npc.Status);
    }

    [Fact]
    public void DeadNpc_GainsNoStates()
    {
        var npc = Builders.Peasant("Dead");
        npc.IsAlive = false;
        npc.AddHealthState(NPCStateType.Sick);
        Assert.Empty(npc.States);
    }

    [Fact]
    public void FaithAndArcana_CountOnlyWithSpellcasterFlag()
    {
        var layman = Builders.Npc(NPCType.Scholar, "Lay", ("Faith", 3), ("Arcana", 2));
        Assert.False(layman.Spellcaster);
        Assert.Equal(0, layman.FaithLevel);
        Assert.Equal(0, layman.ArcanaLevel);
        Assert.Equal(0, layman.SpellcastingLevel);

        var caster = Builders.Npc(NPCType.Scholar, "Cast", ("Faith", 3), ("Arcana", 2));
        caster.Spellcaster = true;
        Assert.Equal(3, caster.FaithLevel);
        Assert.Equal(2, caster.ArcanaLevel);
        Assert.Equal(3, caster.SpellcastingLevel); // max of the two
    }

    [Fact]
    public void HealAndSpellPoints_AreLevelMinusPointsUsed()
    {
        var caster = Builders.Npc(NPCType.Scholar, "Cast", ("Faith", 3), ("Arcana", 2));
        caster.Spellcaster = true;

        Assert.Equal(3, caster.HealPointsRemaining);
        Assert.Equal(2, caster.SpellPointsRemaining);

        caster.HealPointsUsed = 1;
        caster.SpellPointsUsed = 5; // overspending clamps to 0
        Assert.Equal(2, caster.HealPointsRemaining);
        Assert.Equal(0, caster.SpellPointsRemaining);
    }

    [Fact]
    public void HungerHelpers_AndXpGate()
    {
        var npc = Builders.Peasant("Fed");
        Assert.False(npc.IsHungry());
        Assert.False(npc.IsStarving());
        Assert.True(npc.CanGainXP());
        Assert.Equal(1.0m, npc.GetHungerProductionMultiplier());
        Assert.Equal(1.0m, npc.GetHungerSkillMultiplier());

        npc.HungerState = HungerStatus.Hungry;
        Assert.True(npc.IsHungry());
        Assert.False(npc.IsStarving());
        Assert.True(npc.CanGainXP());
        Assert.Equal(0.5m, npc.GetHungerProductionMultiplier());
        Assert.Equal(1.0m, npc.GetHungerSkillMultiplier());

        npc.HungerState = HungerStatus.Starving;
        Assert.True(npc.IsHungry());
        Assert.True(npc.IsStarving());
        Assert.False(npc.CanGainXP());
        Assert.Equal(0.0m, npc.GetHungerProductionMultiplier());
        Assert.Equal(0.5m, npc.GetHungerSkillMultiplier());
    }
}
