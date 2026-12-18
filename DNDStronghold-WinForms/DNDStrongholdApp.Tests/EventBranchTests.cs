using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Which effect rows run: per-row conditions, shared groups, if/else if/else
/// chains, nesting, and rows that wait on a roll or a named building.
/// </summary>
public class EventBranchTests
{
    private static EventEffect Mark(string tag, string group = "") => new()
    {
        Kind = EventEffectKind.Journal,
        Text = tag,
        ConditionGroup = group
    };

    private static EventCondition Morale(int min) => new()
    {
        Kind = EventConditionKind.Morale,
        Min = min
    };

    private static EventEffectGroup Group(string name, GroupClause clause, string? parent = null,
        params EventCondition[] conditions) => new()
    {
        Name = name,
        Clause = clause,
        Parent = parent,
        Conditions = conditions.ToList()
    };

    private static List<string> Passing(Stronghold hold, List<EventEffect> rows,
        List<EventEffectGroup>? groups = null, EventMentions? mentions = null, int progress = 0) =>
        EventService
            .PassingEffects(hold, rows, groups, ChanceCheck.ForWeek(hold, "test", record: true), progress, mentions)
            .Select(r => r.Text)
            .ToList();

    [Fact]
    public void Unconditioned_AlwaysPass()
    {
        var hold = Builders.NewHold();
        var rows = new List<EventEffect> { Mark("a"), Mark("b") };

        Assert.Equal(new[] { "a", "b" }, Passing(hold, rows));
    }

    [Fact]
    public void RowConditions_Filter()
    {
        var hold = Builders.NewHold(); // morale 50
        var rows = new List<EventEffect>
        {
            Mark("a"),
            new EventEffect { Kind = EventEffectKind.Journal, Text = "b", Conditions = { Morale(60) } },
            new EventEffect { Kind = EventEffectKind.Journal, Text = "c", Conditions = { Morale(40) } }
        };

        Assert.Equal(new[] { "a", "c" }, Passing(hold, rows));
    }

    [Fact]
    public void CommentRows_NeverRun()
    {
        var hold = Builders.NewHold();
        var rows = new List<EventEffect>
        {
            new EventEffect { Kind = EventEffectKind.Comment, Text = "note" },
            Mark("a")
        };

        Assert.Equal(new[] { "a" }, Passing(hold, rows));
    }

    [Fact]
    public void IfGroup_GatesItsEffects()
    {
        var hold = Builders.NewHold();
        var groups = new List<EventEffectGroup> { Group("high", GroupClause.If, null, Morale(60)) };
        var rows = new List<EventEffect> { Mark("in", "high"), Mark("out") };

        Assert.Equal(new[] { "out" }, Passing(hold, rows, groups));

        groups[0].Conditions[0].Min = 40;
        Assert.Equal(new[] { "in", "out" }, Passing(hold, rows, groups));
    }

    [Fact]
    public void IfElseIfElse_FirstMatchOnly()
    {
        var hold = Builders.NewHold(); // morale 50
        var groups = new List<EventEffectGroup>
        {
            Group("a", GroupClause.If, null, Morale(80)),
            Group("b", GroupClause.ElseIf, null, Morale(40)),
            Group("c", GroupClause.Else, null)
        };
        var rows = new List<EventEffect>
        {
            Mark("in-a", "a"), Mark("in-b", "b"), Mark("in-c", "c")
        };

        Assert.Equal(new[] { "in-b" }, Passing(hold, rows, groups));
    }

    [Fact]
    public void Else_WinsWhenNothingMatched()
    {
        var hold = Builders.NewHold();
        var groups = new List<EventEffectGroup>
        {
            Group("a", GroupClause.If, null, Morale(80)),
            Group("b", GroupClause.ElseIf, null, Morale(70)),
            Group("c", GroupClause.Else, null)
        };
        var rows = new List<EventEffect>
        {
            Mark("in-a", "a"), Mark("in-b", "b"), Mark("in-c", "c")
        };

        Assert.Equal(new[] { "in-c" }, Passing(hold, rows, groups));
    }

    [Fact]
    public void IfWins_ElseIfNotEvaluated()
    {
        var hold = Builders.NewHold();
        var groups = new List<EventEffectGroup>
        {
            Group("a", GroupClause.If, null, Morale(40)),
            Group("b", GroupClause.ElseIf, null, Morale(40)),
            Group("c", GroupClause.Else, null)
        };
        var rows = new List<EventEffect>
        {
            Mark("in-a", "a"), Mark("in-b", "b"), Mark("in-c", "c")
        };

        Assert.Equal(new[] { "in-a" }, Passing(hold, rows, groups));
    }

    [Fact]
    public void NoMatchNoElse_NothingRuns()
    {
        var hold = Builders.NewHold();
        var groups = new List<EventEffectGroup>
        {
            Group("a", GroupClause.If, null, Morale(80)),
            Group("b", GroupClause.ElseIf, null, Morale(70))
        };
        var rows = new List<EventEffect> { Mark("in-a", "a"), Mark("in-b", "b") };

        Assert.Empty(Passing(hold, rows, groups));
    }

    [Fact]
    public void SharedGroups_EvaluateIndependently()
    {
        var hold = Builders.NewHold();
        var groups = new List<EventEffectGroup>
        {
            Group("a", GroupClause.Shared, null, Morale(40)),
            Group("b", GroupClause.Shared, null, Morale(80))
        };
        var rows = new List<EventEffect> { Mark("in-a", "a"), Mark("in-b", "b") };

        Assert.Equal(new[] { "in-a" }, Passing(hold, rows, groups));
    }

    [Fact]
    public void NestedGroup_RequiresParentAndSelf()
    {
        var hold = Builders.NewHold();
        var groups = new List<EventEffectGroup>
        {
            Group("outer", GroupClause.If, null, Morale(80)),   // false
            Group("inner", GroupClause.If, "outer", Morale(0))  // true, but parent lost
        };
        var rows = new List<EventEffect>
        {
            Mark("in-outer", "outer"),
            Mark("in-inner", "inner")
        };

        Assert.Empty(Passing(hold, rows, groups));

        groups[0].Conditions[0].Min = 0;
        Assert.Equal(new[] { "in-outer", "in-inner" }, Passing(hold, rows, groups));
    }

    [Fact]
    public void RowNamingUnknownGroup_StillRuns()
    {
        var hold = Builders.NewHold();
        var rows = new List<EventEffect> { Mark("a", "missing-group") };

        Assert.Equal(new[] { "a" }, Passing(hold, rows, new List<EventEffectGroup>()));
    }

    [Fact]
    public void RowTestingARoll_WaitsUntilRollExists()
    {
        var hold = Builders.NewHold();
        var rows = new List<EventEffect>
        {
            new EventEffect
            {
                Kind = EventEffectKind.Journal,
                Text = "after-roll",
                Conditions =
                {
                    new EventCondition { Kind = EventConditionKind.Roll, Text = "Hold the fire" }
                }
            }
        };

        // No roll made yet -> the branch waits rather than fails.
        Assert.Empty(Passing(hold, rows));

        var mentions = new EventMentions
        {
            TableRolls = new List<TableRollResult>
            {
                new TableRollResult { Name = "Hold the fire", Sides = 20, Face = 15, DC = 10 }
            }
        };
        Assert.Equal(new[] { "after-roll" }, Passing(hold, rows, mentions: mentions));
    }

    [Fact]
    public void RowTestingANamedBuilding_WaitsUntilOneExists()
    {
        var hold = Builders.NewHold();
        var rows = new List<EventEffect>
        {
            new EventEffect
            {
                Kind = EventEffectKind.Journal,
                Text = "on-building",
                Conditions =
                {
                    new EventCondition
                    {
                        Kind = EventConditionKind.Tag,
                        Text = "{building.type}",
                        Value = "Farm"
                    }
                }
            }
        };

        // No building has been hit yet -> waits.
        Assert.Empty(Passing(hold, rows));

        var mentions = new EventMentions();
        mentions.Buildings.Add(new BuildingMention { Name = "Old Barn", Type = "Farm" });
        Assert.Equal(new[] { "on-building" }, Passing(hold, rows, mentions: mentions));

        mentions = new EventMentions();
        mentions.Buildings.Add(new BuildingMention { Name = "Forge", Type = "Smithy" });
        Assert.Empty(Passing(hold, rows, mentions: mentions));
    }

    [Fact]
    public void GroupChance_RolledOncePerWeek()
    {
        var hold = Builders.NewHold();
        var groups = new List<EventEffectGroup>
        {
            Group("lucky", GroupClause.Shared, null,
                new EventCondition { Kind = EventConditionKind.Chance, Amount = 50 })
        };
        var rows = new List<EventEffect> { Mark("in", "lucky") };
        var check = ChanceCheck.ForWeek(hold, "test", record: true);

        var first = EventService.PassingEffects(hold, rows, groups, check, 0).Count;
        Assert.Single(check.Rolls);
        for (int i = 0; i < 10; i++)
            Assert.Equal(first, EventService.PassingEffects(hold, rows, groups, check, 0).Count);
        Assert.Single(check.Rolls);
    }
}
