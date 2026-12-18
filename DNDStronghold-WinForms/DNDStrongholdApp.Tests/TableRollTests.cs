using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class TableRollTests
{
    private static int Bonus(Stronghold hold, params RollBonus[] bonuses)
    {
        var spec = new TableRollSpec { Bonuses = bonuses.ToList() };
        return TableRollMath.TotalBonus(hold, spec);
    }

    [Fact]
    public void FlatBonus_AddsItsAmount()
    {
        var hold = Builders.NewHold();
        Assert.Equal(3, Bonus(hold, new RollBonus { Kind = RollBonusKind.Flat, Amount = 3, Text = "Blessing" }));
        Assert.Equal(-2, Bonus(hold, new RollBonus { Kind = RollBonusKind.Flat, Amount = -2 }));
    }

    [Fact]
    public void SkillBonus_IsBestLevelAcrossLivingNpcs()
    {
        var a = Builders.Npc(NPCType.Farmer, "A", ("Farming", 2));
        var b = Builders.Npc(NPCType.Farmer, "B", ("Farming", 4));
        var dead = Builders.Npc(NPCType.Farmer, "D", ("Farming", 5));
        dead.IsAlive = false;
        var hold = Builders.NewHold(npcs: new[] { a, b, dead });

        Assert.Equal(4, Bonus(hold, new RollBonus { Kind = RollBonusKind.Skill, Text = "Farming" }));
        Assert.Equal(0, Bonus(hold, new RollBonus { Kind = RollBonusKind.Skill, Text = "Mining" }));
    }

    [Fact]
    public void SkillBonus_WithPost_OnlyCountsWorkersThere()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var atFarm = Builders.Npc(NPCType.Farmer, "At", ("Farming", 2));
        var elsewhere = Builders.Npc(NPCType.Farmer, "Away", ("Farming", 5));
        var hold = Builders.NewHold(npcs: new[] { atFarm, elsewhere }, buildings: new[] { farm });

        Builders.Assign(farm, atFarm);

        var bonus = new RollBonus { Kind = RollBonusKind.Skill, Text = "Farming", Post = "Farm" };
        Assert.Equal(2, Bonus(hold, bonus));
    }

    [Fact]
    public void CrewBonus_SumsSkillOverAvailableCrew()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var a = Builders.Npc(NPCType.Farmer, "A", ("Farming", 2));
        var b = Builders.Npc(NPCType.Farmer, "B", ("Farming", 3));
        var hold = Builders.NewHold(npcs: new[] { a, b }, buildings: new[] { farm });
        Builders.Assign(farm, a, b);

        Assert.Equal(5, Bonus(hold,
            new RollBonus { Kind = RollBonusKind.Crew, Post = "Farm", Text = "Farming" }));

        // A worker sent out on the building's project does not count.
        farm.CurrentProject = new Project
        {
            Name = "Harvest",
            TimeRemaining = 2,
            AssignedWorkers = new List<string> { b.Id }
        };
        Assert.Equal(2, Bonus(hold,
            new RollBonus { Kind = RollBonusKind.Crew, Post = "Farm", Text = "Farming" }));
    }

    [Fact]
    public void WorkersBonus_CountsNpcsOfType()
    {
        var workers = new[]
        {
            Builders.Peasant("P1"),
            new NPC(NPCType.Laborer, "L1"),
            new NPC(NPCType.Laborer, "L2"),
        };
        var hold = Builders.NewHold(npcs: workers);

        Assert.Equal(2, Bonus(hold, new RollBonus { Kind = RollBonusKind.Workers, Text = "Laborer" }));
        Assert.Equal(0, Bonus(hold, new RollBonus { Kind = RollBonusKind.Workers, Text = "Scout" }));
    }

    [Fact]
    public void ProjectBonus_CountsOrSumsProjectWorkers()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var a = Builders.Npc(NPCType.Farmer, "A", ("Farming", 2));
        var b = Builders.Npc(NPCType.Farmer, "B", ("Farming", 3));
        var hold = Builders.NewHold(npcs: new[] { a, b }, buildings: new[] { farm });
        farm.CurrentProject = new Project
        {
            Name = "Harvest",
            TimeRemaining = 2,
            AssignedWorkers = new List<string> { a.Id, b.Id }
        };

        // No skill -> worker count.
        Assert.Equal(2, Bonus(hold,
            new RollBonus { Kind = RollBonusKind.Project, Post = "Farm", Text = "Harvest" }));
        // With a skill -> summed levels.
        Assert.Equal(5, Bonus(hold,
            new RollBonus { Kind = RollBonusKind.Project, Post = "Farm", Text = "Harvest", Skill = "Farming" }));
        // A different project name matches nobody.
        Assert.Equal(0, Bonus(hold,
            new RollBonus { Kind = RollBonusKind.Project, Post = "Farm", Text = "Reaping" }));
    }

    [Fact]
    public void BuildingBonus_IsBestStandingLevel()
    {
        var farmA = Builders.CompleteBuilding("Farm", level: 1);
        var farmB = Builders.CompleteBuilding("Farm", level: 3);
        var hold = Builders.NewHold(buildings: new[] { farmA, farmB });

        Assert.Equal(3, Bonus(hold, new RollBonus { Kind = RollBonusKind.Building, Text = "Farm" }));
        Assert.Equal(1, Bonus(hold, new RollBonus { Kind = RollBonusKind.Building, Text = "Keep" }));
        Assert.Equal(0, Bonus(hold, new RollBonus { Kind = RollBonusKind.Building, Text = "Quarry" }));
    }

    [Fact]
    public void BuildingBonus_IgnoresBuildingsNotStanding()
    {
        var planning = Builders.PlanningBuilding("Farm");
        planning.Level = 4;
        var hold = Builders.NewHold(buildings: new[] { planning });

        Assert.Equal(0, Bonus(hold, new RollBonus { Kind = RollBonusKind.Building, Text = "Farm" }));
    }

    [Theory]
    [InlineData(0, -2)]
    [InlineData(19, -2)]
    [InlineData(20, -1)]
    [InlineData(39, -1)]
    [InlineData(40, 0)]
    [InlineData(59, 0)]
    [InlineData(60, 1)]
    [InlineData(79, 1)]
    [InlineData(80, 2)]
    [InlineData(100, 2)]
    public void MoraleBand_At20_40_60_80(int morale, int expected)
    {
        Assert.Equal(expected, TableRollMath.MoraleBand(morale));
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(9, -1)]
    [InlineData(10, 0)]
    [InlineData(19, 0)]
    [InlineData(20, 1)]
    [InlineData(39, 1)]
    [InlineData(40, 2)]
    [InlineData(100, 2)]
    public void ReputationBand_At10_20_40(int reputation, int expected)
    {
        Assert.Equal(expected, TableRollMath.ReputationBand(reputation));
    }

    [Fact]
    public void MoraleAndReputationBonuses_ReadTheStronghold()
    {
        var hold = Builders.NewHold();
        hold.CurrentMorale = 10;   // band -2
        hold.Reputation = 25;      // band +1

        Assert.Equal(-2, Bonus(hold, new RollBonus { Kind = RollBonusKind.Morale }));
        Assert.Equal(1, Bonus(hold, new RollBonus { Kind = RollBonusKind.Reputation }));
    }

    [Fact]
    public void HalfOption_HalvesSkillBonuses_RoundingDown()
    {
        var a = Builders.Npc(NPCType.Farmer, "A", ("Farming", 3));
        var hold = Builders.NewHold(npcs: new[] { a });

        Assert.Equal(1, Bonus(hold,
            new RollBonus { Kind = RollBonusKind.Skill, Text = "Farming", Half = true }));
        // Flat is not a skill bonus: Half is ignored.
        Assert.Equal(3, Bonus(hold,
            new RollBonus { Kind = RollBonusKind.Flat, Amount = 3, Half = true }));
    }

    [Fact]
    public void UnmetConditions_GiveZero_AndAreLabelledNotMet()
    {
        var hold = Builders.NewHold();
        var bonus = new RollBonus
        {
            Kind = RollBonusKind.Flat,
            Amount = 5,
            Text = "Blessing",
            Conditions = new List<EventCondition>
            {
                new EventCondition
                {
                    Kind = EventConditionKind.Morale,
                    Compare = ConditionCompare.GreaterOrEqual,
                    Amount = 99
                }
            }
        };
        var spec = new TableRollSpec { Bonuses = new List<RollBonus> { bonus } };

        var lines = TableRollMath.Breakdown(hold, spec);
        var line = Assert.Single(lines);
        Assert.Equal(0, line.Amount);
        Assert.Contains("(not met)", line.Label);
    }

    [Fact]
    public void Prepare_DropsEmptyBonuses_AndClampsDC()
    {
        var spec = new TableRollSpec
        {
            DC = 500,
            Bonuses = new List<RollBonus>
            {
                new RollBonus { Kind = RollBonusKind.Flat, Amount = 0 },            // nothing to add
                new RollBonus { Kind = RollBonusKind.Skill, Text = "" },            // no skill named
                new RollBonus { Kind = RollBonusKind.Crew, Text = "Farming" },      // no post
                new RollBonus { Kind = RollBonusKind.Building, Text = "" },         // no building named
                new RollBonus { Kind = RollBonusKind.Flat, Amount = 2, Text = "Kept" },
            }
        };

        spec.Prepare();

        Assert.Equal(200, spec.DC);
        var kept = Assert.Single(spec.Bonuses);
        Assert.Equal("Kept", kept.Text);

        spec.DC = -5;
        spec.Prepare();
        Assert.Equal(0, spec.DC);
    }

    [Theory]
    [InlineData(TableDie.D20, 0, 1)]
    [InlineData(TableDie.D20, 25, 20)]
    [InlineData(TableDie.D20, 12, 12)]
    [InlineData(TableDie.D100, 0, 1)]
    [InlineData(TableDie.D100, 150, 100)]
    public void Face_IsKeptWithinTheDie(TableDie die, int face, int expected)
    {
        var result = TableRollMath.Make(new TableRollSpec { Die = die }, face, 0);
        Assert.Equal(expected, result.Face);
        Assert.Equal(die == TableDie.D100 ? 100 : 20, result.Sides);
    }

    [Fact]
    public void Success_WhenTotalMeetsDC()
    {
        var spec = new TableRollSpec { Die = TableDie.D20, DC = 12 };
        Assert.True(TableRollMath.Make(spec, 10, 2).Success);   // 12 >= 12
        Assert.False(TableRollMath.Make(spec, 10, 1).Success);  // 11 < 12
    }

    [Theory]
    [InlineData(TableDie.D20, 10)]
    [InlineData(TableDie.D100, 50)]
    public void UnattendedRolls_UseTheMiddleOfTheDie(TableDie die, int expectedFace)
    {
        var hold = Builders.NewHold();
        var spec = new TableRollSpec { Die = die, DC = 12 };

        Assert.Equal(expectedFace, TableRollMath.Assume(hold, spec).Face);
        // The same shortcut sits behind AskTableRoll when AskTableRolls is off.
        var asked = Builders.Game.AskTableRoll(hold, spec);
        Assert.Equal(expectedFace, asked.Result.Face);
    }

    [Fact]
    public void ResultSentence_Wording()
    {
        var spec = new TableRollSpec { Name = "Scout the woods", Die = TableDie.D20, DC = 12 };

        Assert.Equal("Scout the woods: d20 10 +2 = 12 vs DC 12. Success.",
            TableRollMath.Make(spec, 10, 2).Sentence());
        Assert.Equal("Scout the woods: d20 10 -1 = 9 vs DC 12. Failure.",
            TableRollMath.Make(spec, 10, -1).Sentence());
        Assert.Equal("Scout the woods: d20 10 0 = 10 vs DC 12. Failure.",
            TableRollMath.Make(spec, 10, 0).Sentence());
    }
}
