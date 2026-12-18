using System;
using DNDStrongholdApp.Models;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Journal presentation: mark lines hidden outside DM mode, kind labels, and
/// the group each entry falls into — including the title-based "People" catch.
/// </summary>
public class JournalTests
{
    private static JournalEntry Entry(JournalEntryType type, string title = "T", string description = "d") =>
        new(1, 0, type, title, description);

    [Fact]
    public void MarkLines_HideOutsideDmMode()
    {
        string body = "The crowd cheers.\nMarked: wolf-touched.\nMark removed: blessed.\nIt is done.";

        string shown = JournalDisplay.VisibleText(body, dmMode: false);

        Assert.Contains("The crowd cheers.", shown);
        Assert.Contains("It is done.", shown);
        Assert.DoesNotContain("Marked:", shown);
        Assert.DoesNotContain("Mark removed:", shown);
    }

    [Fact]
    public void MarkLines_ShowInDmMode()
    {
        string body = "Marked: wolf-touched.\nThe crowd cheers.";

        string shown = JournalDisplay.VisibleText(body, dmMode: true);

        Assert.Equal(body, shown);
    }

    [Fact]
    public void IsMarkLine_RecognizesBothPrefixes()
    {
        Assert.True(JournalDisplay.IsMarkLine("Marked: one"));
        Assert.True(JournalDisplay.IsMarkLine("  mark removed: two  "));
        Assert.False(JournalDisplay.IsMarkLine("Marks of battle"));
        Assert.False(JournalDisplay.IsMarkLine(null));
        Assert.False(JournalDisplay.IsMarkLine(""));
    }

    [Fact]
    public void VisibleText_EmptyStaysEmpty()
    {
        Assert.Equal("", JournalDisplay.VisibleText(null, dmMode: false));
        Assert.Equal("", JournalDisplay.VisibleText("", dmMode: false));
    }

    [Fact]
    public void KindLabel_CoversEveryType()
    {
        foreach (JournalEntryType type in Enum.GetValues<JournalEntryType>())
        {
            Assert.False(string.IsNullOrWhiteSpace(JournalDisplay.KindLabel(type)), $"{type} has no label");
        }

        Assert.Equal("Building complete", JournalDisplay.KindLabel(JournalEntryType.BuildingComplete));
        Assert.Equal("Raid", JournalDisplay.KindLabel(JournalEntryType.Raid));
        Assert.Equal("Trade route opened", JournalDisplay.KindLabel(JournalEntryType.TradeRouteEstablished));
    }

    [Fact]
    public void KindGroupLabel_CoversEveryGroup()
    {
        foreach (JournalKindGroup group in Enum.GetValues<JournalKindGroup>())
        {
            Assert.False(string.IsNullOrWhiteSpace(JournalDisplay.KindGroupLabel(group)), $"{group} has no label");
        }

        Assert.Equal("Projects & missions", JournalDisplay.KindGroupLabel(JournalKindGroup.ProjectsAndMissions));
    }

    [Theory]
    [InlineData(JournalEntryType.BuildingPlanned, JournalKindGroup.Buildings)]
    [InlineData(JournalEntryType.BuildingUpgradeComplete, JournalKindGroup.Buildings)]
    [InlineData(JournalEntryType.NPCRecruited, JournalKindGroup.People)]
    [InlineData(JournalEntryType.NPCAssigned, JournalKindGroup.People)]
    [InlineData(JournalEntryType.ResourceChange, JournalKindGroup.Resources)]
    [InlineData(JournalEntryType.TradeRouteEstablished, JournalKindGroup.Trade)]
    [InlineData(JournalEntryType.TradeMarketEvent, JournalKindGroup.Trade)]
    [InlineData(JournalEntryType.ProjectComplete, JournalKindGroup.ProjectsAndMissions)]
    [InlineData(JournalEntryType.MissionComplete, JournalKindGroup.ProjectsAndMissions)]
    [InlineData(JournalEntryType.Raid, JournalKindGroup.Raids)]
    [InlineData(JournalEntryType.WeeklyReport, JournalKindGroup.Other)]
    public void KindGroup_MapsTypes(JournalEntryType type, JournalKindGroup expected)
    {
        Assert.Equal(expected, JournalDisplay.GetKindGroup(Entry(type)));
    }

    [Theory]
    [InlineData("Hunger Strikes")]
    [InlineData("Starvation")]
    [InlineData("NPC Death")]
    [InlineData("NPC Abandonment")]
    [InlineData("Food Situation")]
    [InlineData("Steward Lost")]
    [InlineData("Emergency Rationing")]
    public void EventEntry_PeopleTitle_GroupsAsPeople(string title)
    {
        Assert.Equal(JournalKindGroup.People,
            JournalDisplay.GetKindGroup(Entry(JournalEntryType.Event, title)));
    }

    [Fact]
    public void EventEntry_OtherTitle_GroupsAsOther()
    {
        Assert.Equal(JournalKindGroup.Other,
            JournalDisplay.GetKindGroup(Entry(JournalEntryType.Event, "Raiders Sighted")));
    }
}
