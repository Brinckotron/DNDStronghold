using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Story-text templating: {tags}, [n] progress blocks, [if]/[else if]/[else]
/// branches, and the fallback wording when nothing was named.
/// </summary>
public class EventTextTests
{
    private static EventMentions Mentions(
        IEnumerable<BuildingMention>? buildings = null,
        IEnumerable<NpcMention>? people = null,
        string culprit = "",
        string settlementName = "",
        string settlementKind = "")
    {
        var m = new EventMentions();
        if (buildings != null) m.Buildings.AddRange(buildings);
        if (people != null) m.People.AddRange(people);
        m.Culprit = culprit;
        m.SettlementName = settlementName;
        m.SettlementKind = settlementKind;
        return m;
    }

    private static BuildingMention Building(string name, string type = "Farm", int condition = 40, int damage = 15, string status = "damaged", int level = 1) =>
        new() { Name = name, Type = type, Condition = condition, Damage = damage, Status = status, Level = level };

    private static NpcMention Person(string name, string type = "peasant", string health = "well") =>
        new()
        {
            Name = name, Type = type, Health = health, Title = "Miller",
            Gender = "female", Age = "34", Status = "assigned to a building",
            Hunger = "hungry", Assignment = "the Farm"
        };

    // ---- Building tags ----

    [Fact]
    public void Building_EmptyReadsAsABuilding()
    {
        Assert.Equal("The fire reached a building.", EventText.Fill("The fire reached {building}.", new EventMentions()));
        Assert.Equal("a building", EventText.Read("{building}", null));
    }

    [Fact]
    public void Building_NamedAndProperties()
    {
        var m = Mentions(buildings: new[] { Building("Old Barn", "Farm", 40, 15, "damaged", 2) });

        Assert.Equal("Old Barn", EventText.Fill("{building}", m));
        Assert.Equal("Old Barn", EventText.Fill("{building.name}", m));
        Assert.Equal("Farm", EventText.Fill("{building.type}", m));
        Assert.Equal("40", EventText.Fill("{building.condition}", m));
        Assert.Equal("15", EventText.Fill("{building.damage}", m));
        Assert.Equal("damaged", EventText.Fill("{building.status}", m));
        Assert.Equal("2", EventText.Fill("{building.level}", m));
        Assert.Equal("1", EventText.Fill("{building.count}", m));
    }

    [Fact]
    public void Building_Numbered_AndOutOfRangeLeftAlone()
    {
        var m = Mentions(buildings: new[] { Building("A"), Building("B", "Smithy") });

        Assert.Equal("A", EventText.Fill("{building}", m));
        Assert.Equal("B", EventText.Fill("{building2}", m));
        Assert.Equal("Smithy", EventText.Fill("{building2.type}", m));
        Assert.Equal("{building3}", EventText.Fill("{building3}", m));
    }

    [Fact]
    public void Buildings_ListJoinedWithAnd()
    {
        Assert.Equal("no buildings", EventText.Fill("{buildings}", new EventMentions()));

        var one = Mentions(buildings: new[] { Building("A") });
        Assert.Equal("A", EventText.Fill("{buildings}", one));

        var two = Mentions(buildings: new[] { Building("A"), Building("B") });
        Assert.Equal("A and B", EventText.Fill("{buildings}", two));

        var three = Mentions(buildings: new[] { Building("A"), Building("B"), Building("C") });
        Assert.Equal("A, B, and C", EventText.Fill("{buildings}", three));
    }

    // ---- NPC tags ----

    [Fact]
    public void Npc_EmptyReadsAsSomeone_NpcsAsNoOne()
    {
        Assert.Equal("someone", EventText.Fill("{npc}", new EventMentions()));
        Assert.Equal("no one", EventText.Fill("{npcs}", new EventMentions()));
        Assert.Equal("0", EventText.Fill("{npc.count}", new EventMentions()));
    }

    [Fact]
    public void Npc_NamedAndProperties()
    {
        var m = Mentions(people: new[] { Person("Ada", "militia", "lightly injured") });

        Assert.Equal("Ada", EventText.Fill("{npc}", m));
        Assert.Equal("Ada", EventText.Fill("{npc.name}", m));
        Assert.Equal("Miller", EventText.Fill("{npc.title}", m));
        Assert.Equal("militia", EventText.Fill("{npc.type}", m));
        Assert.Equal("female", EventText.Fill("{npc.gender}", m));
        Assert.Equal("34", EventText.Fill("{npc.age}", m));
        Assert.Equal("assigned to a building", EventText.Fill("{npc.currentStatus}", m));
        Assert.Equal("assigned to a building", EventText.Fill("{npc.status}", m));
        Assert.Equal("lightly injured", EventText.Fill("{npc.health}", m));
        Assert.Equal("hungry", EventText.Fill("{npc.hunger}", m));
        Assert.Equal("the Farm", EventText.Fill("{npc.assignment}", m));
        Assert.Equal("1", EventText.Fill("{npc.count}", m));
    }

    [Fact]
    public void Npcs_ListAndNumbered()
    {
        var m = Mentions(people: new[] { Person("Ada"), Person("Bram"), Person("Cora") });

        Assert.Equal("Ada, Bram, and Cora", EventText.Fill("{npcs}", m));
        Assert.Equal("Bram", EventText.Fill("{npc2}", m));
        Assert.Equal("{npc9}", EventText.Fill("{npc9}", m));
    }

    // ---- Culprit / settlement ----

    [Fact]
    public void Culprit_StaysWrittenWhenNobodyCaught()
    {
        Assert.Equal("{culprit}", EventText.Fill("{culprit}", new EventMentions()));
        var m = Mentions(culprit: "The Miller");
        Assert.Equal("The Miller", EventText.Fill("{culprit}", m));
    }

    [Theory]
    [InlineData("{village}", "a village")]
    [InlineData("{town}", "a town")]
    [InlineData("{city}", "a city")]
    [InlineData("{fortress}", "a fortress")]
    [InlineData("{castle}", "a fortress")]
    [InlineData("{settlement}", "a settlement")]
    public void Place_FallbackWordingByKind(string token, string expected)
    {
        Assert.Equal(expected, EventText.Fill(token, new EventMentions()));
    }

    [Fact]
    public void Place_KindSpecificName()
    {
        var village = Mentions(settlementName: "Millcreek", settlementKind: "Village");
        Assert.Equal("Millcreek", EventText.Fill("{village}", village));
        Assert.Equal("Millcreek", EventText.Fill("{settlement}", village));
        // A village does not fill {town}.
        Assert.Equal("a town", EventText.Fill("{town}", village));

        var castle = Mentions(settlementName: "Morkenain", settlementKind: "Castle");
        Assert.Equal("Morkenain", EventText.Fill("{fortress}", castle));
        Assert.Equal("Morkenain", EventText.Fill("{castle}", castle));
    }

    [Fact]
    public void UnknownTagsLeftAlone()
    {
        var m = new EventMentions();
        Assert.Equal("{bogus}", EventText.Fill("{bogus}", m));
        Assert.Equal("{building.bogus}", EventText.Fill("{building.bogus}", m));
    }

    // ---- Progress blocks ----

    [Fact]
    public void ProgressBlock_ShownOnlyAtMatchingProgress()
    {
        const string text = "Intro. [0]Nothing yet.[/0][1]Half way.[/1][2]Done.[/2] End.";

        Assert.Equal("Intro. Nothing yet. End.", EventText.ForProgress(text, 0));
        Assert.Equal("Intro. Half way. End.", EventText.ForProgress(text, 1));
        Assert.Equal("Intro. Done. End.", EventText.ForProgress(text, 2));
        Assert.Equal("Intro.  End.", EventText.ForProgress(text, 9));
    }

    [Fact]
    public void OnlyBlock_ReturnsMatchingBlockOnly()
    {
        const string text = "Intro. [0]Zero.[/0][1]One.[/1]";

        Assert.Equal("Zero.", EventText.OnlyBlock(text, 0));
        Assert.Equal("One.", EventText.OnlyBlock(text, 1));
        Assert.Equal(string.Empty, EventText.OnlyBlock(text, 2));
    }

    // ---- [if] branches ----

    [Fact]
    public void If_PicksPassingBranch()
    {
        var hold = Builders.NewHold(); // morale 50

        Assert.Equal("high",
            EventText.Present("[if morale >= 40]high[/if]", new EventMentions(), hold));
        Assert.Equal(string.Empty,
            EventText.Present("[if morale >= 60]high[/if]", new EventMentions(), hold));
    }

    [Fact]
    public void IfElseIfElse_FirstMatchWins()
    {
        var hold = Builders.NewHold(); // morale 50

        const string text = "[if morale >= 80]top[else if morale >= 40]mid[else]low[/if]";
        Assert.Equal("mid", EventText.Present(text, new EventMentions(), hold));

        hold.CurrentMorale = 90;
        Assert.Equal("top", EventText.Present(text, new EventMentions(), hold));

        hold.CurrentMorale = 10;
        Assert.Equal("low", EventText.Present(text, new EventMentions(), hold));
    }

    [Fact]
    public void If_Nested()
    {
        var hold = Builders.NewHold();
        const string text = "[if morale >= 40]outer [if week >= 1]inner[/if] tail[/if]";

        hold.CurrentWeek = 3;
        Assert.Equal("outer inner tail", EventText.Present(text, new EventMentions(), hold));

        hold.CurrentWeek = 0;
        Assert.Equal("outer  tail", EventText.Present(text, new EventMentions(), hold));
    }

    [Fact]
    public void If_UnreadableCondition_LeftAsWritten()
    {
        var hold = Builders.NewHold();
        const string text = "[if this is not a condition]hidden[/if]";

        string result = EventText.Present(text, new EventMentions(), hold);
        Assert.Equal(text, result);
    }

    [Fact]
    public void Present_TidiesBlankLinesAndFillsTags()
    {
        var hold = Builders.NewHold();
        var m = Mentions(buildings: new[] { Building("Old Barn") });

        // Tidy only runs once a bracket opens the full pipeline.
        string result = EventText.Present(
            "[if morale >= 0]First.[/if]\n\n\n\nThe {building} burned.\n\n", m, hold);
        Assert.Equal($"First.{System.Environment.NewLine}{System.Environment.NewLine}The Old Barn burned.", result);
    }

    [Fact]
    public void Present_ProgressThenBranchesThenTags()
    {
        var hold = Builders.NewHold();
        var m = Mentions(people: new[] { Person("Ada") });

        const string text = "[0]Waiting.[/0][1]{npc} agreed.[/1] [if morale >= 40]It went well.[/if]";
        Assert.Equal("Waiting. It went well.", EventText.Present(text, m, hold, progress: 0));
        Assert.Equal("Ada agreed. It went well.", EventText.Present(text, m, hold, progress: 1));
    }

    // ---- The real data parses ----

    public static IEnumerable<object[]> FixtureConditionHeaders()
    {
        var json = System.IO.File.ReadAllText(System.IO.Path.Combine("Data", "EventData.json"));
        var doc = System.Text.Json.JsonDocument.Parse(json);
        var headers = new SortedSet<string>(System.StringComparer.OrdinalIgnoreCase);
        CollectHeaders(doc.RootElement, headers);
        return headers.Select(h => new object[] { h });
    }

    private static void CollectHeaders(System.Text.Json.JsonElement node, SortedSet<string> headers)
    {
        switch (node.ValueKind)
        {
            case System.Text.Json.JsonValueKind.Object:
                foreach (var prop in node.EnumerateObject())
                    CollectHeaders(prop.Value, headers);
                break;
            case System.Text.Json.JsonValueKind.Array:
                foreach (var item in node.EnumerateArray())
                    CollectHeaders(item, headers);
                break;
            case System.Text.Json.JsonValueKind.String:
                var text = node.GetString() ?? string.Empty;
                foreach (System.Text.RegularExpressions.Match match in
                         System.Text.RegularExpressions.Regex.Matches(text, @"\[(else ?if|if)([^\]]*)\]"))
                {
                    string header = match.Groups[2].Value.Trim();
                    if (header.Length > 0)
                        headers.Add(header);
                }
                break;
        }
    }

    [Theory]
    [MemberData(nameof(FixtureConditionHeaders))]
    public void FixtureConditionPhrase_Parses(string header)
    {
        Assert.True(StoryTests.TryParse(header, out var rows),
            $"header did not parse: {header}");
        Assert.NotEmpty(rows);
    }
}
