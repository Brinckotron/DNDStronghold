using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// The weekly draw: eligibility rules, the weekly chance, the three-draw cap,
/// no duplicates, and raid factions entering the pool by weight.
/// </summary>
public class EventDrawTests
{
    private static EventCatalog Catalog(int chance, params EventDefinition[] events) => new()
    {
        WeeklyChancePercent = chance,
        Events = events.ToList()
    };

    [Fact]
    public void TryRoll_ZeroChance_DrawsNothing()
    {
        var hold = Builders.NewHold();
        var catalog = Catalog(0, Builders.Ev("Rain"));

        Assert.Null(EventService.TryRoll(hold, catalog));
    }

    [Fact]
    public void TryRoll_FullChance_DrawsAnEvent()
    {
        var hold = Builders.NewHold();
        var catalog = Catalog(100, Builders.Ev("Rain"));

        var pick = EventService.TryRoll(hold, catalog);

        Assert.NotNull(pick);
        Assert.Equal("test-rain", pick.Id);
    }

    [Fact]
    public void DrawWeek_CapsAtThree()
    {
        var hold = Builders.NewHold();
        var catalog = Catalog(100,
            Builders.Ev("One"), Builders.Ev("Two"), Builders.Ev("Three"),
            Builders.Ev("Four"), Builders.Ev("Five"));

        var drawn = EventService.DrawWeek(hold, catalog, includeRaids: false);

        Assert.Equal(3, drawn.Count);
    }

    [Fact]
    public void DrawWeek_NeverDuplicates()
    {
        var hold = Builders.NewHold();
        var catalog = Catalog(100, Builders.Ev("One"), Builders.Ev("Two"));

        var drawn = EventService.DrawWeek(hold, catalog, includeRaids: false);

        Assert.Equal(2, drawn.Count);
        Assert.Equal(2, drawn.Select(p => p.Event!.Id).Distinct().Count());
    }

    [Fact]
    public void DrawWeek_ZeroWeight_IsSkipped()
    {
        var hold = Builders.NewHold();
        var light = Builders.Ev("Feather");
        light.Weight = 0;
        var catalog = Catalog(100, light, Builders.Ev("Heavy"));

        var drawn = EventService.DrawWeek(hold, catalog, includeRaids: false);

        Assert.Single(drawn);
        Assert.Equal("test-heavy", drawn[0].Event!.Id);
    }

    [Fact]
    public void DrawWeek_RaidsJoinThePool()
    {
        var hold = Builders.NewHold();
        var faction = EnemyFaction.CreateBandits();
        faction.Power = 3; // Occasional = 5% weight
        hold.EnemyFactions.Add(faction);
        var catalog = Catalog(100); // no stronghold events

        var drawn = EventService.DrawWeek(hold, catalog, includeRaids: true);

        Assert.All(drawn, pick => Assert.NotNull(pick.Faction));
        Assert.NotEmpty(drawn);

        // Without raids the same draw is empty.
        Assert.Empty(EventService.DrawWeek(hold, catalog, includeRaids: false));
    }

    [Fact]
    public void DrawWeek_PowerlessFaction_NeverRaids()
    {
        var hold = Builders.NewHold(); // builders zero every faction's power
        var catalog = Catalog(100);

        Assert.Empty(EventService.DrawWeek(hold, catalog, includeRaids: true));
    }

    [Fact]
    public void IsEligible_Disabled_IsOut()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Quiet");
        ev.Enabled = false;

        Assert.False(EventService.IsEligible(hold, ev));
        Assert.Equal("It is off the random table. You can still trigger it.",
            EventService.WhyNot(hold, ev));
    }

    [Fact]
    public void IsEligible_AlreadyRunning_IsOut()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Long Storm");
        hold.ActiveEvents.Add(new ActiveStrongholdEvent
        {
            TemplateId = ev.Id,
            Name = ev.Name,
            WeeksRemaining = 2
        });

        Assert.False(EventService.IsEligible(hold, ev));
        Assert.Equal("It is already running.", EventService.WhyNot(hold, ev));
    }

    [Fact]
    public void IsEligible_PendingDecision_IsOut()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Envoys");
        hold.PendingDecisions.Add(new PendingStrongholdDecision { EventId = ev.Id });

        Assert.False(EventService.IsEligible(hold, ev));
    }

    [Fact]
    public void IsEligible_NoMatchingSettlement_IsOut()
    {
        var hold = Builders.NewHold();
        hold.Reputation = 100; // every town and city already trades openly
        var ev = Builders.Ev("Gate Crashers");
        ev.Conditions.Items.Add(new EventCondition
        {
            Kind = EventConditionKind.Place,
            Place = SettlementPick.LockedTownOrCity
        });

        Assert.False(EventService.IsEligible(hold, ev));
        Assert.Equal("No settlement of the right kind is available. You can still trigger it.",
            EventService.WhyNot(hold, ev));
    }

    [Fact]
    public void IsEligible_UnmetConditions_IsOut()
    {
        var hold = Builders.NewHold(); // morale 50
        var ev = Builders.Ev("Angry Crowd");
        ev.Conditions.Items.Add(new EventCondition
        {
            Kind = EventConditionKind.Morale,
            Min = 80
        });

        Assert.False(EventService.IsEligible(hold, ev));
        Assert.Equal("The stronghold does not meet this event's conditions. You can still trigger it.",
            EventService.WhyNot(hold, ev));
    }

    [Fact]
    public void IsEligible_HappyPath_IsIn()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Fair Day");

        Assert.True(EventService.IsEligible(hold, ev));
        Assert.Equal(string.Empty, EventService.WhyNot(hold, ev));
    }

    [Fact]
    public void IsEligible_ConditionsMetWithRows_IsIn()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Calm Crowd");
        ev.Conditions.Items.Add(new EventCondition
        {
            Kind = EventConditionKind.Morale,
            Min = 0,
            Max = 80
        });

        Assert.True(EventService.IsEligible(hold, ev));
    }

    [Fact]
    public void DrawWeek_ChanceRollsRecorded_PerWeek()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Storm");
        ev.Conditions.Items.Add(new EventCondition
        {
            Kind = EventConditionKind.Chance,
            Amount = 30
        });
        var catalog = Catalog(100, ev);

        EventService.DrawWeek(hold, catalog, includeRaids: false);
        int rollsAfterFirst = hold.ConditionRolls.Count;
        EventService.DrawWeek(hold, catalog, includeRaids: false);

        // The same week's chance roll is remembered, not re-rolled.
        Assert.Equal(rollsAfterFirst, hold.ConditionRolls.Count);
    }
}
