using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class ProjectResolutionTests
{
    private static Project ProjectWith(params NPC[] workers) => new Project
    {
        AssignedWorkers = workers.Select(w => w.Id).ToList()
    };

    [Theory]
    [InlineData(DifficultyTier.Trivial, 8)]
    [InlineData(DifficultyTier.Easy, 11)]
    [InlineData(DifficultyTier.Medium, 14)]
    [InlineData(DifficultyTier.Hard, 18)]
    [InlineData(DifficultyTier.VeryHard, 22)]
    [InlineData(DifficultyTier.Legendary, 26)]
    public void DifficultyTiers_MapToExpectedDCs(DifficultyTier tier, int dc)
    {
        Assert.Equal(dc, tier.GetDC());
    }

    [Theory]
    [InlineData(10, 0, 0, ProjectResultTier.Exceptional)]  // margin 10
    [InlineData(20, 0, 10, ProjectResultTier.Exceptional)]
    [InlineData(9, 0, 0, ProjectResultTier.Success)]       // margin 9
    [InlineData(0, 0, 0, ProjectResultTier.Success)]       // margin 0
    [InlineData(13, 0, 14, ProjectResultTier.Partial)]     // margin -1
    [InlineData(10, 0, 14, ProjectResultTier.Partial)]     // margin -4
    [InlineData(9, 0, 14, ProjectResultTier.Failure)]      // margin -5
    [InlineData(15, 5, 10, ProjectResultTier.Exceptional)] // bonus counted in margin
    public void ResultTier_ComesFromRollPlusBonusMinusDC(int roll, int bonus, int dc, ProjectResultTier expected)
    {
        Assert.Equal(expected, ProjectResolutionService.GetResultTier(roll, bonus, dc));
    }

    [Theory]
    [InlineData(ProjectResultTier.Exceptional, 1.5)]
    [InlineData(ProjectResultTier.Success, 1.0)]
    [InlineData(ProjectResultTier.Partial, 0.6)]
    [InlineData(ProjectResultTier.Failure, 0.25)]
    public void YieldMultiplier_PerTier(ProjectResultTier tier, double expected)
    {
        Assert.Equal((decimal)expected, ProjectResolutionService.GetYieldMultiplier(tier));
    }

    [Fact]
    public void ScaleYield_RoundsUpAndDropsEmptyEntries()
    {
        var listed = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Wood, Amount = 5 },
            new ResourceCost { ResourceType = ResourceType.Luxury, Amount = 1 },
            new ResourceCost { ResourceType = ResourceType.Stone, Amount = 0 },
        };

        var partial = ProjectResolutionService.ScaleYield(listed, ProjectResultTier.Partial);
        Assert.Equal(3, partial.Find(c => c.ResourceType == ResourceType.Wood)!.Amount);  // ceil(5 * 0.6)
        Assert.Equal(1, partial.Find(c => c.ResourceType == ResourceType.Luxury)!.Amount); // ceil(1 * 0.6)
        Assert.DoesNotContain(partial, c => c.ResourceType == ResourceType.Stone);

        var failure = ProjectResolutionService.ScaleYield(listed, ProjectResultTier.Failure);
        Assert.Equal(1, failure.Find(c => c.ResourceType == ResourceType.Luxury)!.Amount); // ceil(0.25)
        Assert.Equal(2, failure.Find(c => c.ResourceType == ResourceType.Wood)!.Amount);   // ceil(1.25)

        Assert.Empty(ProjectResolutionService.ScaleYield(new List<ResourceCost>(), ProjectResultTier.Success));
    }

    [Fact]
    public void WorkerRelevantSkill_FirstSkillCountsInFull_LaterSkillsHalved()
    {
        var worker = Builders.Npc(NPCType.Merchant, "Trader", ("Trade", 3), ("Connections", 5));

        // First listed at full value: 3 beats 5/2 = 2.
        Assert.Equal(3, ProjectResolutionService.GetWorkerRelevantSkill(worker, new List<string> { "Trade", "Connections" }));
        // Reordered: 5 full beats 3/2 = 1.
        Assert.Equal(5, ProjectResolutionService.GetWorkerRelevantSkill(worker, new List<string> { "Connections", "Trade" }));
        // Half rounds down: level 3 in second slot -> 1.
        var odd = Builders.Npc(NPCType.Merchant, "Odd", ("Trade", 0), ("Connections", 3));
        Assert.Equal(1, ProjectResolutionService.GetWorkerRelevantSkill(odd, new List<string> { "Trade", "Connections" }));
        Assert.Equal(0, ProjectResolutionService.GetWorkerRelevantSkill(odd, new List<string>()));
    }

    [Fact]
    public void RelevantSkills_ProjectBonusSkillsOverrideBuildingSkills()
    {
        var info = new BuildingInfo { primarySkill = "Farming", secondarySkill = "Labor" };
        var project = new Project { BonusSkills = new List<string> { "Trade", "Connections" } };

        Assert.Equal(new[] { "Trade", "Connections" },
            ProjectResolutionService.GetRelevantSkills(info, project));

        var noBonus = new Project();
        Assert.Equal(new[] { "Farming", "Labor" },
            ProjectResolutionService.GetRelevantSkills(info, noBonus));
    }

    [Fact]
    public void TeamBonus_NoWorkers_IsBuildingLevelMinusOne()
    {
        var level3 = new Building("Farm") { Level = 3 };
        var level1 = new Building("Farm") { Level = 1 };
        var project = new Project();

        Assert.Equal(2, ProjectResolutionService.ComputeBonus(level3, null, project, new List<NPC>()));
        Assert.Equal(0, ProjectResolutionService.ComputeBonus(level1, null, project, new List<NPC>()));
    }

    [Fact]
    public void TeamBonus_BestWorkerPlusOthersWithPrimarySkillPlusLevel()
    {
        var building = new Building("Farm") { Level = 1 };
        var info = new BuildingInfo { primarySkill = "Farming", secondarySkill = "Labor" };
        var best = Builders.Npc(NPCType.Farmer, "Best", ("Farming", 3));
        var helper = Builders.Npc(NPCType.Farmer, "Help", ("Farming", 1));
        var bystander = Builders.Npc(NPCType.Laborer, "By", ("Labor", 4)); // no primary skill
        var all = new List<NPC> { best, helper, bystander };

        // 3 (best) + 1 (helper has Farming >= 1) + 0 (level 1)
        Assert.Equal(4, ProjectResolutionService.ComputeBonus(building, info, ProjectWith(best, helper, bystander), all));
        // Level 3 building adds 2.
        var level3 = new Building("Farm") { Level = 3 };
        Assert.Equal(6, ProjectResolutionService.ComputeBonus(level3, info, ProjectWith(best, helper, bystander), all));
    }

    [Fact]
    public void TeamBonus_OnlyFirstWorkerAttainingTheBestIsFree()
    {
        var building = new Building("Farm") { Level = 1 };
        var info = new BuildingInfo { primarySkill = "Farming" };
        var a = Builders.Npc(NPCType.Farmer, "A", ("Farming", 2));
        var b = Builders.Npc(NPCType.Farmer, "B", ("Farming", 2));

        // best = 2, the second equally-skilled worker counts as +1.
        Assert.Equal(3, ProjectResolutionService.ComputeBonus(building, info, ProjectWith(a, b), new List<NPC> { a, b }));
    }

    [Fact]
    public void TradeFairGold_Formula()
    {
        var building = new Building("Farm") { Level = 1 };
        var trader = Builders.Npc(NPCType.Merchant, "Trader", ("Trade", 2));
        var all = new List<NPC> { trader };

        // 5 + 4*2 + 0 extras + 5*1 + 0 reputation
        Assert.Equal(18, GoldYield(building, ProjectWith(trader), all, reputation: 0));

        // Second trader with Trade >= 1 adds +2.
        var second = Builders.Npc(NPCType.Merchant, "Second", ("Trade", 1));
        all.Add(second);
        Assert.Equal(20, GoldYield(building, ProjectWith(trader, second), all, reputation: 0));

        // Level 3 building, reputation 10: 5 + 8 + 2 + 15 + 10 = 40.
        var level3 = new Building("Farm") { Level = 3 };
        Assert.Equal(40, GoldYield(level3, ProjectWith(trader, second), all, reputation: 10));
    }

    [Fact]
    public void TradeFairGold_ReputationCappedAt30_AndNeverBelowOne()
    {
        var building = new Building("Farm") { Level = 1 };
        var trader = Builders.Npc(NPCType.Merchant, "Trader", ("Trade", 1));
        var all = new List<NPC> { trader };

        // 5 + 4 + 0 + 5 + 30 (rep 45 clamps to 30) = 44
        Assert.Equal(44, GoldYield(building, ProjectWith(trader), all, reputation: 45));
        // Negative reputation contributes 0; result is well above the floor of 1.
        Assert.Equal(14, GoldYield(building, ProjectWith(trader), all, reputation: -50));
    }

    [Fact]
    public void TradeFairGold_CharismaticTraderCountsHigher()
    {
        var building = new Building("Farm") { Level = 1 };
        var charming = Builders.WithTraits(
            Builders.Npc(NPCType.Merchant, "Charm", ("Trade", 2)),
            NPCTraitType.Charismatic);

        // Charismatic lifts effective Trade to 3: 5 + 4*3 + 0 + 5 + 0 = 22
        Assert.Equal(22, GoldYield(building, ProjectWith(charming), new List<NPC> { charming }, reputation: 0));
    }

    private static int GoldYield(Building building, Project project, List<NPC> npcs, int reputation) =>
        ProjectResolutionService.ComputeTradeFairYield(building, project, npcs, reputation)
            .Find(c => c.ResourceType == ResourceType.Gold)!.Amount;

    [Theory]
    [InlineData(ResourceType.Food, 1)]
    [InlineData(ResourceType.Stone, 1)]
    [InlineData(ResourceType.Wood, 1)]
    [InlineData(ResourceType.Iron, 2)]
    [InlineData(ResourceType.Luxury, 3)]
    public void TradeFairFocus_RequiresBuildingLevel(ResourceType type, int minLevel)
    {
        Assert.Equal(minLevel, ProjectResolutionService.TradeFairFocusMinLevel(type));
        Assert.False(ProjectResolutionService.CanChooseTradeFairFocus(type, minLevel - 1));
        Assert.True(ProjectResolutionService.CanChooseTradeFairFocus(type, minLevel));
    }

    [Theory]
    [InlineData(ResourceType.Food, 10, 15)]
    [InlineData(ResourceType.Stone, 5, 10)]
    [InlineData(ResourceType.Wood, 5, 10)]
    [InlineData(ResourceType.Iron, 1, 3)]
    [InlineData(ResourceType.Luxury, 0, 2)]
    public void TradeFairFocusAmount_StaysInRange(ResourceType type, int min, int max)
    {
        Assert.Equal((min, max), ProjectResolutionService.TradeFairFocusRange(type));
        for (int i = 0; i < 50; i++)
            Assert.InRange(ProjectResolutionService.RollTradeFairFocusAmount(type), min, max);
    }

    [Fact]
    public void TradeFairYield_AddsFocusResourceWhenAllowed()
    {
        var level2 = new Building("Farm") { Level = 2 };
        var trader = Builders.Npc(NPCType.Merchant, "Trader", ("Trade", 1));
        var project = ProjectWith(trader);
        project.FairFocusResource = ResourceType.Iron;
        project.ExpectedReturn = new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Iron, Amount = 3 }
        };

        var yield = ProjectResolutionService.ComputeTradeFairYield(level2, project, new List<NPC> { trader }, 0);
        Assert.Equal(3, yield.Find(c => c.ResourceType == ResourceType.Iron)!.Amount);

        // Level 1 cannot focus Iron: no Iron in the yield.
        var level1 = new Building("Farm") { Level = 1 };
        yield = ProjectResolutionService.ComputeTradeFairYield(level1, project, new List<NPC> { trader }, 0);
        Assert.Null(yield.Find(c => c.ResourceType == ResourceType.Iron));
    }

    [Fact]
    public void ProjectXP_Primary8To15_Secondary3To10_NoneWhileStarving()
    {
        var info = new BuildingInfo { primarySkill = "Farming", secondarySkill = "Labor" };
        var worker = Builders.Npc(NPCType.Farmer, "Worker");
        var project = new Project { AssignedWorkers = new List<string> { worker.Id } };
        var npcs = new List<NPC> { worker };

        ProjectResolutionService.AwardProjectSkillXp(project, info, npcs);
        int farming = worker.Skills.Find(s => s.Name == "Farming")!.Experience;
        int labor = worker.Skills.Find(s => s.Name == "Labor")!.Experience;
        Assert.InRange(farming, 8, 15);
        Assert.InRange(labor, 3, 10);

        var starving = Builders.Npc(NPCType.Farmer, "Starving");
        starving.HungerState = HungerStatus.Starving;
        var starvingProject = new Project { AssignedWorkers = new List<string> { starving.Id } };
        ProjectResolutionService.AwardProjectSkillXp(starvingProject, info, new List<NPC> { starving });
        Assert.All(starving.Skills, s => Assert.Equal(0, s.Experience));
    }

    [Fact]
    public void FormatCosts_JoinsAmounts_AndSaysNoneWhenEmpty()
    {
        Assert.Equal("None", ProjectResolutionService.FormatCosts(new List<ResourceCost>()));
        Assert.Equal("None", ProjectResolutionService.FormatCosts(new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Gold, Amount = 0 }
        }));
        Assert.Equal("5 Gold, 3 Wood", ProjectResolutionService.FormatCosts(new List<ResourceCost>
        {
            new ResourceCost { ResourceType = ResourceType.Gold, Amount = 5 },
            new ResourceCost { ResourceType = ResourceType.Wood, Amount = 3 },
        }));
    }

    [Fact]
    public void Mishap_PartialAndFailureWording_EmptyOtherwise()
    {
        Assert.Contains("setback", ProjectResolutionService.DefaultMishap("P", ProjectResultTier.Partial));
        Assert.Contains("badly", ProjectResolutionService.DefaultMishap("P", ProjectResultTier.Failure));
        Assert.Equal(string.Empty, ProjectResolutionService.DefaultMishap("P", ProjectResultTier.Success));
        Assert.Equal(string.Empty, ProjectResolutionService.DefaultMishap("P", ProjectResultTier.Exceptional));
    }
}
