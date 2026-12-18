using DNDStrongholdApp.Models;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class NpcSkillTests
{
    [Theory]
    [InlineData(NPCType.Peasant, null, 0)]
    [InlineData(NPCType.Laborer, "Construction", 1)]
    [InlineData(NPCType.Farmer, "Farming", 1)]
    [InlineData(NPCType.Militia, "Combat", 1)]
    [InlineData(NPCType.Scout, "Survival", 1)]
    [InlineData(NPCType.Artisan, "Crafting", 1)]
    [InlineData(NPCType.Scholar, "Lore", 1)]
    [InlineData(NPCType.Merchant, "Trade", 1)]
    [InlineData(NPCType.Administrator, "Administration", 1)]
    public void StartingSkill_PerNpcType(NPCType type, string? expectedSkill, int expectedLevel)
    {
        var npc = new NPC(type, "Test");

        if (expectedSkill == null)
        {
            Assert.All(npc.Skills, s => Assert.Equal(0, s.Level));
            return;
        }

        Assert.Equal(expectedLevel, npc.GetSkillLevel(expectedSkill));
        Assert.Equal(expectedLevel, npc.GetTotalSkillLevels());
    }

    [Theory]
    [InlineData(NPCType.Laborer, "Construction", 0.2)]
    [InlineData(NPCType.Laborer, "Labor", 0.2)]
    [InlineData(NPCType.Farmer, "Farming", 0.2)]
    [InlineData(NPCType.Farmer, "Labor", 0.2)]
    [InlineData(NPCType.Militia, "Combat", 0.2)]
    [InlineData(NPCType.Militia, "Perception", 0.2)]
    [InlineData(NPCType.Scout, "Survival", 0.2)]
    [InlineData(NPCType.Scout, "Perception", 0.2)]
    [InlineData(NPCType.Artisan, "Crafting", 0.2)]
    [InlineData(NPCType.Artisan, "Labor", 0.2)]
    [InlineData(NPCType.Scholar, "Lore", 0.2)]
    [InlineData(NPCType.Scholar, "Research", 0.2)]
    [InlineData(NPCType.Merchant, "Trade", 0.2)]
    [InlineData(NPCType.Merchant, "Connections", 0.2)]
    [InlineData(NPCType.Administrator, "Administration", 0.3)]
    [InlineData(NPCType.Administrator, "Connections", 0.3)]
    public void StartingSpecialisation_PerNpcType(NPCType type, string skill, float expected)
    {
        var npc = new NPC(type, "Test");
        Assert.Equal(expected, npc.Skills.Find(s => s.Name == skill)!.Specialization, 3);
    }

    [Fact]
    public void LevelUp_AtNextLevelTimes100XP_KeepsSpecialisationShare()
    {
        var farmer = new NPC(NPCType.Farmer, "Farmer"); // Farming 1, spec 0.2

        // (level 1 + 1) * 100 = 200 XP needed; 250 arrives; keeps 0.2 * 250 = 50.
        Assert.True(farmer.AddSkillExperience("Farming", 250));
        Assert.Equal(2, farmer.GetSkillLevel("Farming"));
        Assert.Equal(50, farmer.Skills.Find(s => s.Name == "Farming")!.Experience);
    }

    [Fact]
    public void LevelUp_NotReachedBelowThreshold()
    {
        var peasant = new NPC(NPCType.Peasant, "Peasant"); // Labor 0, spec 0

        Assert.False(peasant.AddSkillExperience("Labor", 99));
        Assert.Equal(0, peasant.GetSkillLevel("Labor"));
        Assert.Equal(99, peasant.Skills.Find(s => s.Name == "Labor")!.Experience);

        // (0 + 1) * 100 = 100 XP levels up; spec 0 keeps nothing.
        Assert.True(peasant.AddSkillExperience("Labor", 1));
        Assert.Equal(1, peasant.GetSkillLevel("Labor"));
        Assert.Equal(0, peasant.Skills.Find(s => s.Name == "Labor")!.Experience);
    }

    [Fact]
    public void NoXP_OnceTotalSkillLevelsReach10()
    {
        var npc = new NPC(NPCType.Peasant, "Capped");
        npc.Skills.Find(s => s.Name == "Labor")!.Level = 5;
        npc.Skills.Find(s => s.Name == "Farming")!.Level = 5;

        Assert.False(npc.AddSkillExperience("Survival", 500));
        Assert.Equal(0, npc.Skills.Find(s => s.Name == "Survival")!.Experience);
    }

    [Fact]
    public void SkillStopsGaining_AtLevel5()
    {
        var npc = new NPC(NPCType.Peasant, "Maxed");
        npc.Skills.Find(s => s.Name == "Labor")!.Level = 5;

        Assert.False(npc.AddSkillExperience("Labor", 500));
        Assert.Equal(5, npc.GetSkillLevel("Labor"));
    }
}
