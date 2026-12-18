using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Editor helpers: how condition tests are joined, wrapped, and ordered; how the
/// effect program renders as lines; and how insert / remove / move reshape it.
/// </summary>
public class EventEditorLogicTests
{
    private static EventCondition Morale(int min) =>
        new() { Kind = EventConditionKind.Morale, Min = min };

    private static EventCondition Reputation(int min) =>
        new() { Kind = EventConditionKind.Reputation, Min = min, Link = ConditionLink.Or };

    private static EventEffect Fx(string tag) =>
        new() { Kind = EventEffectKind.Journal, Text = tag };

    private static EventEffectGroup Group(string name,
        GroupClause clause = GroupClause.Shared,
        string? parent = null,
        params EventCondition[] conditions) => new()
    {
        Name = name,
        Clause = clause,
        Parent = parent,
        Conditions = conditions.ToList()
    };

    // ---- ConditionScript ----

    [Fact]
    public void Word_MapsEveryLink()
    {
        Assert.Equal("and", ConditionScript.Word(ConditionLink.And));
        Assert.Equal("or", ConditionScript.Word(ConditionLink.Or));
        Assert.Equal("nand", ConditionScript.Word(ConditionLink.Nand));
        Assert.Equal("nor", ConditionScript.Word(ConditionLink.Nor));
        Assert.Equal("xor", ConditionScript.Word(ConditionLink.Xor));
    }

    [Fact]
    public void Symbol_MapsComparisons()
    {
        Assert.Equal("==", ConditionScript.Symbol(ConditionCompare.Equal));
        Assert.Equal("!=", ConditionScript.Symbol(ConditionCompare.NotEqual));
        Assert.Equal(">", ConditionScript.Symbol(ConditionCompare.Greater));
        Assert.Equal(">=", ConditionScript.Symbol(ConditionCompare.GreaterOrEqual));
        Assert.Equal("<", ConditionScript.Symbol(ConditionCompare.Less));
        Assert.Equal("<=", ConditionScript.Symbol(ConditionCompare.LessOrEqual));
        Assert.Equal("is", ConditionScript.Symbol(ConditionCompare.Range));
    }

    [Fact]
    public void Inline_JoinsWithLinkWords()
    {
        Assert.Equal("", ConditionScript.Inline(null));
        Assert.Equal("Morale at least 40", ConditionScript.Inline(new[] { Morale(40) }));
        Assert.Equal("Morale at least 40 or Reputation at least 10",
            ConditionScript.Inline(new[] { Morale(40), Reputation(10) }));
    }

    [Fact]
    public void Inline_ShowsNotAndParentheses()
    {
        var row = Morale(40);
        row.Invert = true;
        row.Open = 1;
        row.Close = 1;
        Assert.Equal("(not Morale at least 40)", ConditionScript.Inline(new[] { row }));
    }

    [Fact]
    public void Line_IndentsJoinedRows()
    {
        Assert.Equal("Morale at least 40", ConditionScript.Line(Morale(40), first: true));
        Assert.Equal("    or Reputation at least 10", ConditionScript.Line(Reputation(10), first: false));
    }

    [Fact]
    public void Wrap_ParenthesizesSelectedAndNext()
    {
        var rows = new List<EventCondition> { Morale(40), Reputation(10), Morale(20) };

        Assert.True(ConditionScript.Wrap(rows, rows[0]));
        Assert.Equal(1, rows[0].Open);
        Assert.Equal(1, rows[1].Close);

        // Wrapping again extends the group over the next row.
        Assert.True(ConditionScript.Wrap(rows, rows[0]));
        Assert.Equal(1, rows[0].Open);
        Assert.Equal(0, rows[1].Close);
        Assert.Equal(1, rows[2].Close);
    }

    [Fact]
    public void Wrap_OnLastRow_DoesNothing()
    {
        var rows = new List<EventCondition> { Morale(40) };
        Assert.False(ConditionScript.Wrap(rows, rows[0]));
        Assert.Equal(0, rows[0].Open);
    }

    [Fact]
    public void Unwrap_RemovesEnclosingParens()
    {
        var rows = new List<EventCondition>
        {
            new EventCondition { Kind = EventConditionKind.Morale, Min = 40, Open = 1 },
            new EventCondition { Kind = EventConditionKind.Reputation, Min = 10, Close = 1 }
        };

        Assert.True(ConditionScript.Unwrap(rows, rows[1]));
        Assert.Equal(0, rows[0].Open);
        Assert.Equal(0, rows[1].Close);
    }

    [Fact]
    public void Unwrap_WithoutParens_Fails()
    {
        var rows = new List<EventCondition> { Morale(40), Reputation(10) };
        Assert.False(ConditionScript.Unwrap(rows, rows[0]));
    }

    [Fact]
    public void Partition_GroupsChains()
    {
        var siblings = new List<EventEffectGroup>
        {
            Group("a", GroupClause.If),
            Group("b", GroupClause.ElseIf),
            Group("c", GroupClause.Else),
            Group("d", GroupClause.Shared),
            Group("e", GroupClause.If)
        };

        var chains = ConditionScript.Partition(siblings);

        Assert.Equal(3, chains.Count);
        Assert.Equal(new[] { "a", "b", "c" }, chains[0].Select(g => g.Name));
        Assert.Equal(new[] { "d" }, chains[1].Select(g => g.Name));
        Assert.Equal(new[] { "e" }, chains[2].Select(g => g.Name));
    }

    [Fact]
    public void Continues_OnlyFromIfOrElseIf()
    {
        var ifG = Group("a", GroupClause.If);
        var elif = Group("b", GroupClause.ElseIf);
        var elseG = Group("c", GroupClause.Else);
        var shared = Group("d", GroupClause.Shared);

        Assert.True(ConditionScript.Continues(ifG, elif));
        Assert.True(ConditionScript.Continues(ifG, elseG));
        Assert.True(ConditionScript.Continues(elif, elseG));
        Assert.False(ConditionScript.Continues(elseG, elif));
        Assert.False(ConditionScript.Continues(shared, elif));
        Assert.False(ConditionScript.Continues(ifG, shared));
    }

    [Fact]
    public void Program_RendersIndentedProgram()
    {
        var inner = Fx("b");
        inner.ConditionGroup = "g";
        var effects = new List<EventEffect> { Fx("a"), inner };
        var groups = new List<EventEffectGroup>
        {
            Group("g", GroupClause.Shared, null, Morale(40), Reputation(10))
        };

        var lines = ConditionScript.Program(effects, groups).Select(l => l.Text).ToList();

        Assert.Equal(new[]
        {
            "Journal: a",
            "if (Morale at least 40",
            "    or Reputation at least 10)",
            "{",
            "    Journal: b",
            "}"
        }, lines);
    }

    [Fact]
    public void Program_ElseAndEmptyIf()
    {
        var groups = new List<EventEffectGroup>
        {
            Group("a", GroupClause.If),
            Group("b", GroupClause.Else)
        };

        var lines = ConditionScript.Program(new List<EventEffect>(), groups)
            .Where(l => l.Role == ScriptRole.Open)
            .Select(l => l.Text)
            .ToList();

        Assert.Equal(new[] { "if (()", "else" }, lines);
    }

    [Fact]
    public void Program_NestedGroups_IndentDeeper()
    {
        var groups = new List<EventEffectGroup>
        {
            Group("outer", GroupClause.If, null, Morale(0)),
            Group("inner", GroupClause.If, "outer", Reputation(0))
        };

        var lines = ConditionScript.Program(new List<EventEffect>(), groups);

        var innerOpen = lines.First(l => l.Group!.Name == "inner" && l.Role == ScriptRole.Open);
        Assert.StartsWith("    if (", innerOpen.Text);
        Assert.Equal(1, ConditionScript.Depth(groups, "inner"));
        Assert.Equal(0, ConditionScript.Depth(groups, "outer"));
    }

    [Fact]
    public void Blocks_OrderFieldWins()
    {
        var later = Fx("later");
        var earlier = Fx("earlier");
        earlier.Order = 1; // any non-zero order switches the branch to explicit ordering
        var effects = new List<EventEffect> { later, earlier };

        var blocks = ConditionScript.Blocks(effects, new List<EventEffectGroup>(), null);

        Assert.Same(earlier, blocks[0].Effect);
        Assert.Same(later, blocks[1].Effect);
    }

    [Fact]
    public void Pad_IsFourSpacesEach()
    {
        Assert.Equal("", ConditionScript.Pad(0));
        Assert.Equal("        ", ConditionScript.Pad(2));
    }

    // ---- EffectOutline ----

    [Fact]
    public void InsertIf_AtNothing_AddsTopLevel()
    {
        var groups = new List<EventEffectGroup>();

        var created = EffectOutline.InsertIf(groups, null);

        Assert.Equal(GroupClause.If, created.Clause);
        Assert.Null(created.Parent);
        Assert.Equal("Branch 1", created.Name);
    }

    [Fact]
    public void InsertIf_OnGroupLine_NestsInside()
    {
        var groups = new List<EventEffectGroup> { Group("outer", GroupClause.If) };
        var lines = ConditionScript.Program(new List<EventEffect>(), groups);
        var open = lines.First(l => l.Role == ScriptRole.Open);

        var created = EffectOutline.InsertIf(groups, open);

        Assert.Equal("outer", created.Parent);
    }

    [Fact]
    public void InsertIf_OnCloseLine_BecomesNextSibling()
    {
        var groups = new List<EventEffectGroup> { Group("outer", GroupClause.If) };
        var lines = ConditionScript.Program(new List<EventEffect>(), groups);
        var close = lines.First(l => l.Role == ScriptRole.Close);

        var created = EffectOutline.InsertIf(groups, close);

        Assert.Null(created.Parent); // a new top-level if, not an else if
        Assert.Equal(2, groups.Count);
    }

    [Fact]
    public void InsertAlternative_ExtendsChain()
    {
        var groups = new List<EventEffectGroup> { Group("a", GroupClause.If) };
        var open = ConditionScript.Program(new List<EventEffect>(), groups)
            .First(l => l.Role == ScriptRole.Open);

        var elif = EffectOutline.InsertAlternative(groups, open, elseIf: true);
        var els = EffectOutline.InsertAlternative(groups, open, elseIf: false);

        Assert.Equal(GroupClause.ElseIf, elif.Clause);
        Assert.Equal(GroupClause.Else, els.Clause);
        Assert.True(groups.IndexOf(elif) < groups.IndexOf(els));
    }

    [Fact]
    public void InsertAlternative_ElseAfterElse_ReturnsExisting()
    {
        var groups = new List<EventEffectGroup>
        {
            Group("a", GroupClause.If),
            Group("b", GroupClause.Else)
        };
        var open = ConditionScript.Program(new List<EventEffect>(), groups)
            .First(l => l.Role == ScriptRole.Open);

        var result = EffectOutline.InsertAlternative(groups, open, elseIf: false);

        Assert.Same(groups[1], result);
        Assert.Equal(2, groups.Count);
    }

    [Fact]
    public void PrepareCondition_MakesIfAndAdoptsEffect()
    {
        var groups = new List<EventEffectGroup>();
        var effect = Fx("a");
        var effects = new List<EventEffect> { effect };

        var created = EffectOutline.PrepareCondition(groups, effects, null);
        effect.ConditionGroup = created.Name; // what the caller does after PrepareCondition

        Assert.Equal(GroupClause.If, created.Clause);
        Assert.Equal(created.Name, effect.ConditionGroup);
    }

    [Fact]
    public void PrepareCondition_OnGroupLine_ReusesIt()
    {
        var groups = new List<EventEffectGroup> { Group("g", GroupClause.If) };
        var open = ConditionScript.Program(new List<EventEffect>(), groups)
            .First(l => l.Role == ScriptRole.Open);

        var found = EffectOutline.PrepareCondition(groups, new List<EventEffect>(), open);

        Assert.Same(groups[0], found);
        Assert.Single(groups);
    }

    [Fact]
    public void UndoCondition_ReleasesEffects()
    {
        var groups = new List<EventEffectGroup>();
        var effect = Fx("a");
        var effects = new List<EventEffect> { effect };
        var created = EffectOutline.PrepareCondition(groups, effects, null);
        effect.ConditionGroup = created.Name;

        EffectOutline.UndoCondition(groups, effects, created);

        Assert.Empty(groups);
        Assert.Equal("", effect.ConditionGroup);
    }

    [Fact]
    public void PlaceEffect_OnGroupLine_AppendsToBranch()
    {
        var groups = new List<EventEffectGroup> { Group("g", GroupClause.If) };
        var effects = new List<EventEffect>();
        var open = ConditionScript.Program(effects, groups).First(l => l.Role == ScriptRole.Open);
        var effect = Fx("a");

        EffectOutline.PlaceEffect(effects, groups, open, effect);

        Assert.Equal("g", effect.ConditionGroup);
        Assert.Contains(effect, effects);
    }

    [Fact]
    public void PlaceEffect_OnEffect_InsertsAfterIt()
    {
        var groups = new List<EventEffectGroup> { Group("g", GroupClause.If) };
        var first = Fx("first"); first.ConditionGroup = "g";
        var effects = new List<EventEffect> { first };
        var effectLine = ConditionScript.Program(effects, groups)
            .First(l => l.Role == ScriptRole.Effect);
        var second = Fx("second");

        EffectOutline.PlaceEffect(effects, groups, effectLine, second);

        Assert.Equal("g", second.ConditionGroup);
        Assert.Equal(new[] { first, second }, effects);
    }

    [Fact]
    public void Remove_Condition_LeavesGroup()
    {
        var groups = new List<EventEffectGroup> { Group("g", GroupClause.If, null, Morale(40), Reputation(10)) };

        EffectOutline.Remove(groups, new List<EventEffect>(), new ScriptLine
        {
            Role = ScriptRole.Test,
            Group = groups[0],
            Condition = groups[0].Conditions[1]
        });

        Assert.Single(groups);
        Assert.Single(groups[0].Conditions);
    }

    [Fact]
    public void Remove_Group_MovesChildrenUp()
    {
        var groups = new List<EventEffectGroup>
        {
            Group("outer", GroupClause.If),
            Group("inner", GroupClause.If, "outer")
        };
        var orphan = Fx("orphan");
        orphan.ConditionGroup = "inner";
        var effects = new List<EventEffect> { orphan };

        EffectOutline.Remove(groups, effects, new ScriptLine
        {
            Role = ScriptRole.Open,
            Group = groups[1]
        });

        Assert.Single(groups);
        Assert.Equal("outer", orphan.ConditionGroup); // rehomed to the removed group's parent
    }

    [Fact]
    public void Remove_Effect_ReturnsNeighbour()
    {
        var a = Fx("a");
        var b = Fx("b");
        var effects = new List<EventEffect> { a, b };

        var next = EffectOutline.Remove(new List<EventEffectGroup>(), effects, new ScriptLine
        {
            Role = ScriptRole.Effect,
            Effect = a
        });

        Assert.Same(b, next);
        Assert.Single(effects);
    }

    [Fact]
    public void Move_Effect_ReordersWithinBranch()
    {
        var a = Fx("a");
        var b = Fx("b");
        var effects = new List<EventEffect> { a, b };
        var groups = new List<EventEffectGroup>();
        var line = ConditionScript.Program(effects, groups).First(l => l.Effect == a);

        EffectOutline.Move(groups, effects, line, +1);

        var order = ConditionScript.Blocks(effects, groups, null)
            .Select(block => block.Effect!.Text)
            .ToList();
        Assert.Equal(new[] { "b", "a" }, order);
    }

    [Fact]
    public void Move_Condition_ReordersWithinGroup()
    {
        var group = Group("g", GroupClause.If, null, Morale(40), Reputation(10), Morale(20));
        var groups = new List<EventEffectGroup> { group };
        var line = ConditionScript.Program(new List<EventEffect>(), groups)
            .First(l => l.Role == ScriptRole.Test && l.Condition == group.Conditions[1]);

        EffectOutline.Move(groups, new List<EventEffect>(), line, +1);

        Assert.Equal(new[] { 40, 20, 10 }, group.Conditions.Select(c => c.Min));
    }

    [Fact]
    public void Outdent_Effect_LeavesGroup()
    {
        var groups = new List<EventEffectGroup> { Group("g", GroupClause.If) };
        var effect = Fx("a");
        effect.ConditionGroup = "g";
        var effects = new List<EventEffect> { effect };
        var line = ConditionScript.Program(effects, groups).First(l => l.Role == ScriptRole.Effect);

        EffectOutline.Outdent(groups, effects, line);

        Assert.Equal("", effect.ConditionGroup);
    }

    [Fact]
    public void Indent_Effect_EntersGroupAbove()
    {
        var groups = new List<EventEffectGroup> { Group("g", GroupClause.Shared, null, Morale(0)) };
        var effect = Fx("a");
        var effects = new List<EventEffect> { effect };
        var lines = ConditionScript.Program(effects, groups);
        var effectLine = lines.First(l => l.Role == ScriptRole.Effect);

        EffectOutline.Indent(groups, effects, lines, effectLine);

        Assert.Equal("g", effect.ConditionGroup);
    }
}
