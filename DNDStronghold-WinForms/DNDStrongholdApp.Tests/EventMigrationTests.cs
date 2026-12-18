using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Old flat-field tables are rewritten into condition and effect rows on load.
/// These cover the field-to-row mapping, the row cleanup, and the way
/// lasting effects fan out across the event's weeks.
/// </summary>
public class EventMigrationTests
{
    private static EventDefinition Legacy(Action<EventDefinition> fill)
    {
        var ev = new EventDefinition
        {
            Id = "legacy-test",
            Name = "Legacy",
            Kind = EventTemplateKind.Disaster,
            Listed = false
        };
        fill(ev);
        return ev;
    }

    private static EventEffect Row(EventDefinition ev, EventEffectKind kind) =>
        ev.EffectRows.First(r => r.Kind == kind);

    [Fact]
    public void Normalize_MarksUnlistedEventListed()
    {
        var ev = Legacy(_ => { });
        Assert.False(ev.Listed);

        EventRows.Normalize(ev);

        Assert.True(ev.Listed);
    }

    [Fact]
    public void LegacyConditions_BecomeItems()
    {
        var ev = Legacy(e =>
        {
            e.Conditions.MinMorale = 30;
            e.Conditions.RequiresBuildingType = "Farm";
            e.Conditions.RequiresTags = new List<string> { "bane" };
            e.Conditions.ForbidsTags = new List<string> { "blessed" };
            e.Conditions.MinTradeRoutes = 1;
            e.SettlementPick = SettlementPick.Town;
        });

        EventRows.Normalize(ev);

        var items = ev.Conditions.Items;
        Assert.Contains(items, c => c.Kind == EventConditionKind.Morale && c.Min == 30);
        Assert.Contains(items, c => c.Kind == EventConditionKind.Building && c.Text == "Farm");
        Assert.Contains(items, c => c.Kind == EventConditionKind.RequireTag && c.Text == "bane");
        Assert.Contains(items, c => c.Kind == EventConditionKind.ForbidTag && c.Text == "blessed");
        Assert.Contains(items, c => c.Kind == EventConditionKind.TradeRoutes && c.Min == 1);
        Assert.Contains(items, c => c.Kind == EventConditionKind.Place && c.Place == SettlementPick.Town);
    }

    [Fact]
    public void LegacyConditions_ProjectBackToFlatFields()
    {
        var ev = Legacy(e =>
        {
            e.Conditions.MinMorale = 30;
            e.Conditions.RequiresBuildingType = "Farm";
            e.SettlementPick = SettlementPick.City;
        });

        EventRows.Normalize(ev);

        // Items are the truth; the flat fields mirror them for older callers.
        Assert.Equal(30, ev.Conditions.MinMorale);
        Assert.Equal("Farm", ev.Conditions.RequiresBuildingType);
        Assert.Equal(SettlementPick.City, ev.SettlementPick);
    }

    [Fact]
    public void OnStart_BecomesRows()
    {
        var ev = Legacy(e =>
        {
            e.OnStart.Morale = -4;
            e.OnStart.Reputation = 2;
            e.OnStart.HealCount = 3;
            e.OnStart.AddTags = new List<string> { "marked" };
            e.OnStart.Offer = new GoodsOffer { ResourceType = ResourceType.Food, Amount = 10, GoldCost = 30 };
            e.OnStart.Resources = new List<EventResourceEffect>
            {
                new EventResourceEffect { ResourceType = ResourceType.Wood, Amount = -8 }
            };
        });

        EventRows.Normalize(ev);

        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Morale && r.Amount == -4);
        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Reputation && r.Amount == 2);
        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Heal && r.Amount == 3);
        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.AddTag && r.Text == "marked");
        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Offer && r.Offer != null && r.Offer.Amount == 10);
        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Resource
            && r.Resource == ResourceType.Wood && r.Amount == -8);
    }

    [Fact]
    public void EmptyOnStart_ProducesNoRows()
    {
        var ev = Legacy(_ => { });

        EventRows.Normalize(ev);

        Assert.Empty(ev.EffectRows);
    }

    [Fact]
    public void SicknessWave_BecomesRow()
    {
        var ev = Legacy(e =>
        {
            e.DurationWeeks = 3;
            e.SicknessWave = true;
            e.InitialSick = 2;
            e.SickPerWeek = 1;
        });

        EventRows.Normalize(ev);

        var sickness = Row(ev, EventEffectKind.Sickness);
        Assert.Equal(2, sickness.Extra);      // first wave
        Assert.Equal(0, sickness.Extra2);     // lifted to the ongoing rows
        Assert.Contains(ev.OngoingEffectRows, r => r.Kind == EventEffectKind.Sickness && r.Extra == 1);
    }

    [Fact]
    public void Discovery_BecomesRow()
    {
        var ev = Legacy(e =>
        {
            e.DiscoveryChancePercent = 40;
            e.CaptureChancePercent = 25;
            e.DiscoveredMorale = -5;
            e.DiscoveredReputation = -3;
        });

        EventRows.Normalize(ev);

        var discovery = Row(ev, EventEffectKind.Discovery);
        Assert.Equal(40, discovery.Chance);
        Assert.Equal(25, discovery.Chance2);
        Assert.Equal(-5, discovery.Extra);
        Assert.Equal(-3, discovery.Extra2);
    }

    [Fact]
    public void FollowUps_BecomeRows()
    {
        var ev = Legacy(e =>
        {
            e.FollowUps = new List<EventFollowUp>
            {
                new EventFollowUp { EventId = "next-thing", ChancePercent = 50, Group = "culprit" }
            };
        });

        EventRows.Normalize(ev);

        var follow = Row(ev, EventEffectKind.FollowUp);
        Assert.Equal("next-thing", follow.Text);
        Assert.Equal(50, follow.Chance);
        Assert.Equal("culprit", follow.Group);
        // ...and projected back onto the flat list for older callers.
        Assert.Contains(ev.FollowUps, f => f.EventId == "next-thing" && f.ChancePercent == 50);
    }

    [Fact]
    public void Perception_BecomesRow()
    {
        var ev = Legacy(e => e.PerceptionModifier = -3);

        EventRows.Normalize(ev);

        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Perception && r.Amount == -3);
        Assert.Equal(-3, ev.PerceptionModifier);
    }

    [Fact]
    public void WeeklyMorale_ShortEvent_BecomesMorale()
    {
        var ev = Legacy(e =>
        {
            e.DurationWeeks = 1;
            e.WeeklyMorale = -3;
        });

        EventRows.Normalize(ev);

        var row = Row(ev, EventEffectKind.Morale);
        Assert.Equal(-3, row.Amount);
        Assert.Equal(0, ev.WeeklyMorale); // flat field reset by projection
        Assert.Empty(ev.OngoingEffectRows); // a one-week event has no later weeks
    }

    [Fact]
    public void WeeklyMorale_LongEvent_SpansEveryWeek()
    {
        var ev = Legacy(e =>
        {
            e.DurationWeeks = 3;
            e.WeeklyMorale = -3;
        });

        EventRows.Normalize(ev);

        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Morale && r.Amount == -3);
        Assert.Contains(ev.OngoingEffectRows, r => r.Kind == EventEffectKind.Morale && r.Amount == -3);
    }

    [Fact]
    public void WeeklyResources_LongEvent_SpansEveryWeek()
    {
        var ev = Legacy(e =>
        {
            e.DurationWeeks = 3;
            e.WeeklyResources = new List<EventResourceEffect>
            {
                new EventResourceEffect { ResourceType = ResourceType.Food, Amount = -2 }
            };
        });

        EventRows.Normalize(ev);

        Assert.Contains(ev.EffectRows, r => r.Kind == EventEffectKind.Resource
            && r.Resource == ResourceType.Food && r.Amount == -2);
        Assert.Contains(ev.OngoingEffectRows, r => r.Kind == EventEffectKind.Resource
            && r.Resource == ResourceType.Food && r.Amount == -2);
    }

    [Fact]
    public void ArrivalKindEvent_KeepsArrivalSpec()
    {
        var ev = Legacy(e =>
        {
            e.Kind = EventTemplateKind.Arrival;
            e.Arrival = new ArrivalSpec { MinCount = 3, MaxCount = 5, FixedType = "Peasant" };
        });

        EventRows.Normalize(ev);

        var arrivals = Row(ev, EventEffectKind.Arrivals);
        Assert.Equal(3, arrivals.Arrivals!.MinCount);
        Assert.Equal(5, ev.Arrival.MaxCount);
    }

    [Fact]
    public void LegacyChoice_BecomesRows()
    {
        var ev = Legacy(e =>
        {
            e.Choices.Add(new EventChoice
            {
                Label = "Pay",
                Listed = false,
                RequiresBuildingType = "Barracks",
                RequiresBuildingLevel = 2,
                Effects = new EventEffectSet { Morale = -3 },
                FollowUps = new List<EventFollowUp>
                {
                    new EventFollowUp { EventId = "reprisal", ChancePercent = 30 }
                }
            });
        });

        EventRows.Normalize(ev);
        var choice = ev.Choices[0];

        Assert.True(choice.Listed);
        Assert.Contains(choice.Conditions, c => c.Kind == EventConditionKind.Building
            && c.Text == "Barracks" && c.Amount == 2);
        Assert.Contains(choice.EffectRows, r => r.Kind == EventEffectKind.Morale && r.Amount == -3);
        Assert.Contains(choice.EffectRows, r => r.Kind == EventEffectKind.FollowUp
            && r.Text == "reprisal" && r.Chance == 30);
    }

    [Fact]
    public void ListedChoice_IsNotMigrated()
    {
        var ev = Legacy(e =>
        {
            e.Choices.Add(new EventChoice
            {
                Label = "Pay",
                Listed = true,
                Effects = new EventEffectSet { Morale = -9 } // flat fields ignored once listed
            });
        });

        EventRows.Normalize(ev);

        Assert.DoesNotContain(ev.Choices[0].EffectRows, r => r.Kind == EventEffectKind.Morale);
    }

    [Fact]
    public void Sanitize_DropsEmptyRows()
    {
        var ev = Legacy(e =>
        {
            e.EffectRows = new List<EventEffect>
            {
                new EventEffect { Kind = EventEffectKind.Morale, Amount = 0 },   // no-op
                new EventEffect { Kind = EventEffectKind.Journal, Text = "" },   // no text
                new EventEffect { Kind = EventEffectKind.Morale, Amount = -2 }
            };
            e.Listed = true; // keep Sanitize but skip MigrateEvent
        });

        EventRows.Normalize(ev);

        Assert.Single(ev.EffectRows);
        Assert.Equal(-2, ev.EffectRows[0].Amount);
    }

    [Fact]
    public void Sanitize_DropsDuplicateSingletonConditions()
    {
        var ev = Legacy(e =>
        {
            e.Listed = true;
            e.Conditions.Items = new List<EventCondition>
            {
                new EventCondition { Kind = EventConditionKind.Morale, Min = 10 },
                new EventCondition { Kind = EventConditionKind.Morale, Min = 20 }, // second morale test dropped
                new EventCondition { Kind = EventConditionKind.Chance, Amount = 50 },
                new EventCondition { Kind = EventConditionKind.Chance, Amount = 25 } // chance is repeatable
            };
        });

        EventRows.Normalize(ev);

        Assert.Equal(3, ev.Conditions.Items.Count);
        Assert.Single(ev.Conditions.Items, c => c.Kind == EventConditionKind.Morale);
        Assert.Equal(10, ev.Conditions.Items.First(c => c.Kind == EventConditionKind.Morale).Min);
    }

    [Fact]
    public void NormalizeGroups_CleansUp()
    {
        var ev = Legacy(e =>
        {
            e.Listed = true;
            e.EffectGroups = new List<EventEffectGroup>
            {
                new EventEffectGroup { Name = "  " },                 // no name: dropped
                new EventEffectGroup { Name = "a" },
                new EventEffectGroup { Name = " a " },                // duplicate once trimmed: dropped
                new EventEffectGroup { Name = "child", Parent = "missing" },
                new EventEffectGroup { Name = "x", Parent = "y" },
                new EventEffectGroup { Name = "y", Parent = "x" }     // cycle
            };
            e.EffectRows = new List<EventEffect>
            {
                new EventEffect { Kind = EventEffectKind.Journal, Text = "ok", ConditionGroup = "gone" }
            };
        });

        EventRows.Normalize(ev);

        var names = ev.EffectGroups.Select(g => g.Name).ToList();
        Assert.Equal(new[] { "a", "child", "x", "y" }, names);
        Assert.Null(ev.EffectGroups.First(g => g.Name == "child").Parent);
        // The x->y->x cycle is broken where it was first seen; y can stay under x.
        Assert.Null(ev.EffectGroups.First(g => g.Name == "x").Parent);
        Assert.Equal("x", ev.EffectGroups.First(g => g.Name == "y").Parent);
        Assert.Equal("", ev.EffectRows[0].ConditionGroup);
    }

    [Fact]
    public void ListedEvents_NotMigratedTwice()
    {
        var ev = Legacy(e =>
        {
            e.Listed = true;
            e.Conditions.MinMorale = 40; // stale flat field, ignored once listed
            e.Conditions.Items = new List<EventCondition>
            {
                new EventCondition { Kind = EventConditionKind.Morale, Min = 10 }
            };
        });

        EventRows.Normalize(ev);

        Assert.Single(ev.Conditions.Items, c => c.Kind == EventConditionKind.Morale);
        Assert.Equal(10, ev.Conditions.Items[0].Min);
        Assert.Equal(10, ev.Conditions.MinMorale); // projected from the row, not the stale 40
    }
}
