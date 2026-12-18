using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class TraitTests
{
    public static IEnumerable<object[]> OpposedPairs()
    {
        yield return new object[] { NPCTraitType.Frail, NPCTraitType.Hardy };
        yield return new object[] { NPCTraitType.QuickLearner, NPCTraitType.SlowLearner };
        yield return new object[] { NPCTraitType.Strong, NPCTraitType.Weak };
        yield return new object[] { NPCTraitType.Charismatic, NPCTraitType.Shy };
        yield return new object[] { NPCTraitType.Expensive, NPCTraitType.Charitable };
        yield return new object[] { NPCTraitType.Glutton, NPCTraitType.Nibbler };
    }

    [Theory]
    [MemberData(nameof(OpposedPairs))]
    public void OpposedPairs_AreOpposedBothWays(NPCTraitType a, NPCTraitType b)
    {
        Assert.True(TraitService.AreOpposed(a, b));
        Assert.True(TraitService.AreOpposed(b, a));
        Assert.Equal(b, TraitService.Opposite(a));
        Assert.Equal(a, TraitService.Opposite(b));
    }

    [Fact]
    public void AreOpposed_UnrelatedPairsAreNot()
    {
        Assert.False(TraitService.AreOpposed(NPCTraitType.Strong, NPCTraitType.Hardy));
        Assert.False(TraitService.AreOpposed(NPCTraitType.Strong, NPCTraitType.Strong));
    }

    [Fact]
    public void FindConflict_ReportsFirstOpposedPair()
    {
        var conflict = TraitService.FindConflict(new[]
        {
            NPCTraitType.Strong, NPCTraitType.Glutton, NPCTraitType.Weak
        });
        Assert.NotNull(conflict);
        Assert.Equal((NPCTraitType.Strong, NPCTraitType.Weak), conflict.Value);

        Assert.Null(TraitService.FindConflict(new[] { NPCTraitType.Strong, NPCTraitType.Glutton }));
        Assert.Null(TraitService.FindConflict(new NPCTraitType[0]));
    }

    [Theory]
    [InlineData(10, 15)] // QuickLearner x1.5
    [InlineData(7, 10)]  // 10.5 rounds to even -> 10
    [InlineData(1, 2)]   // 1.5 rounds to 2
    public void QuickLearner_GainsHalfAgain(int amount, int expected)
    {
        var npc = Builders.WithTraits(Builders.Peasant("Quick"), NPCTraitType.QuickLearner);
        Assert.Equal(expected, TraitService.ModifyExperienceGain(npc, amount));
    }

    [Theory]
    [InlineData(10, 5)]
    [InlineData(7, 4)]   // 3.5 rounds to 4
    [InlineData(1, 1)]   // never below 1
    public void SlowLearner_GainsHalf_NeverBelowOne(int amount, int expected)
    {
        var npc = Builders.WithTraits(Builders.Peasant("Slow"), NPCTraitType.SlowLearner);
        Assert.Equal(expected, TraitService.ModifyExperienceGain(npc, amount));
    }

    [Fact]
    public void ExperienceGain_UntraitedIsUnchanged()
    {
        var npc = Builders.Peasant("Plain");
        Assert.Equal(7, TraitService.ModifyExperienceGain(npc, 7));
    }

    [Theory]
    // Hardy -10, Frail +10, kept within 0-99
    [InlineData(NPCTraitType.Hardy, 50, 40)]
    [InlineData(NPCTraitType.Frail, 50, 60)]
    [InlineData(NPCTraitType.Hardy, 5, 0)]
    [InlineData(NPCTraitType.Frail, 95, 99)]
    public void InjuryRoll_ShiftedByToughness(NPCTraitType trait, int roll, int expected)
    {
        var npc = Builders.WithTraits(Builders.Peasant("T"), trait);
        Assert.Equal(expected, TraitService.ModifyInjuryRoll(npc, roll));
    }

    [Theory]
    [InlineData(NPCTraitType.Hardy, 30, 20)]
    [InlineData(NPCTraitType.Frail, 30, 40)]
    [InlineData(NPCTraitType.Hardy, 5, 0)]
    [InlineData(NPCTraitType.Frail, 95, 100)]
    public void SicknessChance_ShiftedByToughness(NPCTraitType trait, int percent, int expected)
    {
        var npc = Builders.WithTraits(Builders.Peasant("T"), trait);
        Assert.Equal(expected, TraitService.SicknessChance(npc, percent));
    }

    [Theory]
    // Sickness and light injury recover on 20; grave injury on 10. Hardy x1.5, Frail x0.5.
    [InlineData(null, 20, 20)]
    [InlineData(NPCTraitType.Hardy, 20, 30)]
    [InlineData(NPCTraitType.Frail, 20, 10)]
    [InlineData(null, 10, 10)]
    [InlineData(NPCTraitType.Hardy, 10, 15)]
    [InlineData(NPCTraitType.Frail, 10, 5)]
    [InlineData(NPCTraitType.Frail, 1, 3)] // never below 3 while recovery is possible
    public void RecoveryThreshold_ScaledByToughness(NPCTraitType? trait, int baseThreshold, int expected)
    {
        var npc = trait == null
            ? Builders.Peasant("T")
            : Builders.WithTraits(Builders.Peasant("T"), trait.Value);
        Assert.Equal(expected, TraitService.RecoveryThreshold(npc, baseThreshold));
    }

    [Theory]
    // Grave injury death window 5: Hardy 3, Frail 8. Threshold = recovery + window.
    [InlineData(null, 10, 15)]
    [InlineData(NPCTraitType.Hardy, 10, 13)]
    [InlineData(NPCTraitType.Frail, 10, 18)]
    public void DeathThreshold_WindowAdjustedByToughness(NPCTraitType? trait, int recovery, int expected)
    {
        var npc = trait == null
            ? Builders.Peasant("T")
            : Builders.WithTraits(Builders.Peasant("T"), trait.Value);
        Assert.Equal(expected, TraitService.DeathThreshold(npc, recovery, 5));
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(NPCTraitType.Hardy, 1)]
    [InlineData(NPCTraitType.Frail, 4)]
    public void SicknessDeathChance_PerToughness(NPCTraitType? trait, int expected)
    {
        var npc = trait == null
            ? Builders.Peasant("T")
            : Builders.WithTraits(Builders.Peasant("T"), trait.Value);
        Assert.Equal(expected, TraitService.SicknessDeathChance(npc));
    }

    [Fact]
    public void CharismaticShy_ShiftSocialSkillsByOne_NeverLiftZero()
    {
        var charming = Builders.WithTraits(
            Builders.Npc(NPCType.Merchant, "C", ("Trade", 2), ("Connections", 1)),
            NPCTraitType.Charismatic);
        Assert.Equal(3, TraitService.EffectiveSocialSkill(charming, "Trade"));
        Assert.Equal(2, TraitService.EffectiveSocialSkill(charming, "Connections"));

        var shy = Builders.WithTraits(
            Builders.Npc(NPCType.Merchant, "S", ("Trade", 2)),
            NPCTraitType.Shy);
        Assert.Equal(1, TraitService.EffectiveSocialSkill(shy, "Trade"));

        // A zero stays zero — bearing cannot create aptitude.
        Assert.Equal(0, TraitService.EffectiveSocialSkill(charming, "Lore")
            + TraitService.EffectiveSocialSkill(
                Builders.WithTraits(Builders.Peasant("Z"), NPCTraitType.Charismatic), "Trade"));
        // Labor is not a social skill.
        Assert.Equal(2, TraitService.EffectiveSocialSkill(
            Builders.WithTraits(Builders.Npc(NPCType.Laborer, "L", ("Labor", 2)), NPCTraitType.Charismatic),
            "Labor"));
    }

    [Theory]
    [InlineData("Labor")]
    [InlineData("Construction")]
    [InlineData("Farming")]
    [InlineData("Mining")]
    [InlineData("Stoneworking")]
    [InlineData("Smithing")]
    public void StrongWeak_ApplyToTheSixPhysicalSkillsOnly(string skill)
    {
        var strong = Builders.WithTraits(Builders.Peasant("S"), NPCTraitType.Strong);
        var weak = Builders.WithTraits(Builders.Peasant("W"), NPCTraitType.Weak);
        Assert.Equal(1.25m, TraitService.PhysicalOutputMultiplier(strong, skill));
        Assert.Equal(0.75m, TraitService.PhysicalOutputMultiplier(weak, skill));
    }

    [Theory]
    [InlineData("Trade")]
    [InlineData("Research")]
    [InlineData("Combat")]
    public void StrongWeak_DoNotTouchOtherSkills(string skill)
    {
        var strong = Builders.WithTraits(Builders.Peasant("S"), NPCTraitType.Strong);
        var weak = Builders.WithTraits(Builders.Peasant("W"), NPCTraitType.Weak);
        Assert.Equal(1m, TraitService.PhysicalOutputMultiplier(strong, skill));
        Assert.Equal(1m, TraitService.PhysicalOutputMultiplier(weak, skill));
    }

    [Fact]
    public void ConstructionPoints_StrongPlusOne_WeakMinusOne_NeverBelowOne()
    {
        var strong = Builders.WithTraits(Builders.Peasant("S"), NPCTraitType.Strong);
        var weak = Builders.WithTraits(Builders.Peasant("W"), NPCTraitType.Weak);
        var plain = Builders.Peasant("P");

        Assert.Equal(3, TraitService.ModifyConstructionPoints(strong, 2));
        Assert.Equal(1, TraitService.ModifyConstructionPoints(weak, 2));
        Assert.Equal(1, TraitService.ModifyConstructionPoints(weak, 1)); // floored
        Assert.Equal(2, TraitService.ModifyConstructionPoints(plain, 2));
    }

    [Fact]
    public void FoodNeed_TwoBase_GluttonPlusOne_NibblerMinusOne()
    {
        int FoodOf(NPC n) => n.UpkeepCost.Find(c => c.ResourceType == ResourceType.Food)!.Amount;

        Assert.Equal(2, FoodOf(Builders.Peasant("P")));
        Assert.Equal(3, FoodOf(Builders.WithTraits(Builders.Peasant("G"), NPCTraitType.Glutton)));
        Assert.Equal(1, FoodOf(Builders.WithTraits(Builders.Peasant("N"), NPCTraitType.Nibbler)));
    }

    [Fact]
    public void GoldUpkeep_HalfOfNothing_IsHighestSkill_MinimumOne()
    {
        int GoldOf(NPC n) => n.UpkeepCost.Find(c => c.ResourceType == ResourceType.Gold)!.Amount;

        Assert.Equal(1, GoldOf(Builders.Peasant("P")));
        Assert.Equal(3, GoldOf(Builders.Npc(NPCType.Merchant, "M", ("Trade", 3))));
        Assert.Equal(4, GoldOf(Builders.WithTraits(
            Builders.Npc(NPCType.Merchant, "E", ("Trade", 3)), NPCTraitType.Expensive)));
        Assert.Equal(2, GoldOf(Builders.WithTraits(
            Builders.Npc(NPCType.Merchant, "C", ("Trade", 3)), NPCTraitType.Charitable)));
        // Charitable can push to the floor of 1, never below.
        Assert.Equal(1, GoldOf(Builders.WithTraits(Builders.Peasant("F"), NPCTraitType.Charitable)));
    }

    [Fact]
    public void TraitAssignment_NeverGivesOpposedPair_NeverOverwrites()
    {
        for (int i = 0; i < 300; i++)
        {
            var npc = Builders.Peasant($"R{i}");
            TraitService.AssignRandomTraits(npc);
            Assert.Null(TraitService.FindConflict(npc.Traits.Select(t => t.Type)));
            Assert.True(npc.Traits.Count <= 2);
        }

        var preset = Builders.WithTraits(Builders.Peasant("Set"), NPCTraitType.Strong);
        TraitService.AssignRandomTraits(preset);
        Assert.Single(preset.Traits);
        Assert.Equal(NPCTraitType.Strong, preset.Traits[0].Type);
    }

    [Fact]
    public void CertainSickness_HardySometimesShakesItOff()
    {
        var hardy = Builders.WithTraits(Builders.Peasant("H"), NPCTraitType.Hardy);
        bool contracted = false, resisted = false;
        for (int i = 0; i < 100 && !(contracted && resisted); i++)
        {
            if (TraitService.ContractsCertainSickness(hardy)) contracted = true;
            else resisted = true;
        }
        Assert.True(contracted && resisted, "Hardy should both contract and resist over 100 tries");

        // Without Hardy it always lands.
        Assert.True(TraitService.ContractsCertainSickness(Builders.Peasant("P")));
    }
}
