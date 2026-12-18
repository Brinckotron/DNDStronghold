using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// The service-level event lifecycle: triggering, pending decisions and their
/// aging, choices, duration expiry, until-removed events, follow-ups, and the
/// weekly draw switch.
/// </summary>
public class EventLifecycleTests
{
    private static GameStateService Game => Builders.Game;

    private static EventEffect Journal(string text) =>
        new() { Kind = EventEffectKind.Journal, Text = text };

    private static EventChoice Choice(string label, params EventEffect[] rows) => new()
    {
        Label = label,
        Listed = true,
        EffectRows = rows.ToList()
    };

    [Fact]
    public void Trigger_UnknownEvent_ReportsMissing()
    {
        Builders.NewHold();
        using var _ = Builders.UseCatalog();

        string result = Game.TriggerStrongholdEvent("no-such-event", untilRemoved: false);

        Assert.Equal("That event is no longer in the table.", result);
    }

    [Fact]
    public void Trigger_SimpleEvent_AppliesAndJournals()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Omen", Builders.Fx(EventEffectKind.Morale, -4), Journal("A dark sign."));
        using var _ = Builders.UseCatalog(events: ev);

        string result = Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);

        Assert.Equal(string.Empty, result);
        Assert.Equal(46, hold.CurrentMorale);
        Assert.Contains(hold.Journal, j => j.Title == "Omen"
            && j.Description.Contains("A dark sign."));
        Assert.Empty(hold.ActiveEvents); // no duration -> nothing keeps running
    }

    [Fact]
    public void Trigger_AlreadyRunning_Refuses()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Long Winter", Journal("It begins."));
        ev.DurationWeeks = 3;
        using var _ = Builders.UseCatalog(events: ev);

        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        string second = Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);

        Assert.Equal("Long Winter is already running.", second);
        Assert.Single(hold.ActiveEvents);
    }

    [Fact]
    public void Trigger_WithChoices_BecomesPending()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Envoys at the Gate", Journal("Strangers arrive."));
        ev.Choices.Add(Choice("Welcome them", Journal("They enter.")));
        ev.Choices.Add(Choice("Turn away", Journal("They leave.")));
        using var _ = Builders.UseCatalog(events: ev);

        string result = Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);

        Assert.Equal(string.Empty, result);
        var pending = Assert.Single(hold.PendingDecisions);
        Assert.Equal(ev.Id, pending.EventId);
        Assert.Equal(0, pending.WeeksWaiting);
        var entry = Assert.Single(hold.Journal, j => j.Title == "Envoys at the Gate — pending");
        Assert.Contains("A decision is waiting.", entry.Description);
        Assert.Contains("Strangers arrive.", entry.Description); // opening effects ran now
    }

    [Fact]
    public void PendingDecision_AgesEachWeek()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Standoff", Journal("Tension."));
        ev.Choices.Add(Choice("Fight"));
        ev.Choices.Add(Choice("Talk"));
        using var _ = Builders.UseCatalog(events: ev);
        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        var pending = hold.PendingDecisions[0];

        Game.AdvanceWeek();

        Assert.Equal(1, pending.WeeksWaiting);
        var entry = hold.Journal.First(j => j.Id == pending.JournalEntryId);
        Assert.Equal("Standoff — pending (1 week)", entry.Title);
        Assert.Contains("It has been waiting 1 week.", entry.Description);
        Assert.Contains("A decision is waiting.", entry.Description);
    }

    [Fact]
    public void PendingTitle_AndDueDates()
    {
        var ev = Builders.Ev("Envoys");
        Assert.Equal("Envoys — pending", ev.PendingTitle(0));
        Assert.Equal("Envoys — pending (1 week)", ev.PendingTitle(1));
        Assert.Equal("Envoys — pending (3 weeks)", ev.PendingTitle(3));

        ev.PendingLabel = "awaiting an answer";
        Assert.Equal("Envoys — awaiting an answer", ev.PendingTitle(0));

        ev.PendingLimitWeeks = 2;
        Assert.False(ev.DecisionDueThisTurn(0));
        Assert.True(ev.DecisionDueThisTurn(1));
        Assert.False(ev.DecisionIsDue(1));
        Assert.True(ev.DecisionIsDue(2));
    }

    [Fact]
    public void ResolvePendingDecision_AppliesChoiceAndCloses()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Envoys");
        ev.Choices.Add(Choice("Welcome them", Journal("The gates open."), Builders.Fx(EventEffectKind.Morale, 3)));
        ev.Choices.Add(Choice("Turn away"));
        using var _ = Builders.UseCatalog(events: ev);
        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        var pending = hold.PendingDecisions[0];
        string journalId = pending.JournalEntryId;
        string welcomeId = ev.Choices[0].Id;

        Game.ResolvePendingDecision(pending.Id, welcomeId);

        Assert.Empty(hold.PendingDecisions);
        Assert.Equal(53, hold.CurrentMorale);
        var entry = hold.Journal.First(j => j.Id == journalId);
        Assert.Equal("Envoys", entry.Title); // pending label cleared
        Assert.Contains("Choice: Welcome them", entry.Description);
        Assert.Contains("The gates open.", entry.Description);
        Assert.DoesNotContain("A decision is waiting.", entry.Description);
    }

    [Fact]
    public void ApplyPendingChoice_LeavesDecisionOpen()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Negotiations");
        ev.Choices.Add(Choice("Send gifts", Journal("Gifts are sent."), Builders.Fx(EventEffectKind.Morale, 2)));
        ev.Choices.Add(Choice("Walk away"));
        using var _ = Builders.UseCatalog(events: ev);
        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        var pending = hold.PendingDecisions[0];

        Game.ApplyPendingChoice(pending.Id, ev.Choices[0]);

        Assert.Single(hold.PendingDecisions); // still open
        Assert.Equal(52, hold.CurrentMorale);
        var entry = hold.Journal.First(j => j.Id == pending.JournalEntryId);
        Assert.Contains("Gifts are sent.", entry.Description);
    }

    [Fact]
    public void AutoResolve_PrefersADeclineLabel()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Beggars");
        ev.Choices.Add(Choice("Feed them", Journal("They eat.")));
        ev.Choices.Add(Choice("Turn away", Journal("They move on.")));
        using var _ = Builders.UseCatalog(events: ev);
        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        var pending = hold.PendingDecisions[0];

        Game.AutoResolvePendingEvent();

        Assert.Empty(hold.PendingDecisions);
        var entry = hold.Journal.First(j => j.Id == pending.JournalEntryId);
        Assert.Contains("Choice: Turn away", entry.Description);
        Assert.Contains("They move on.", entry.Description);
    }

    [Fact]
    public void DurationEvent_ExpiresAfterItsWeeks()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Haunting", Journal("Cold spots."));
        ev.DurationWeeks = 1;
        using var _ = Builders.UseCatalog(events: ev);
        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        Assert.Single(hold.ActiveEvents);

        Game.AdvanceWeek();

        Assert.Empty(hold.ActiveEvents);
        Assert.Contains(hold.Journal, j => j.Title == "Haunting ended");
    }

    [Fact]
    public void UntilRemoved_StaysUntilEnded()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Occupation", Journal("Boots on the ground."));
        using var _ = Builders.UseCatalog(events: ev);
        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: true);
        var active = Assert.Single(hold.ActiveEvents);
        Assert.True(active.UntilRemoved);

        Game.AdvanceWeek();
        Game.AdvanceWeek();
        Assert.Single(hold.ActiveEvents);

        Game.EndStrongholdEvent(active.Id);
        Assert.Empty(hold.ActiveEvents);
        Assert.Contains(hold.Journal, j => j.Title == "Occupation ended");
    }

    [Fact]
    public void EndUnknownEvent_IsQuiet()
    {
        Builders.NewHold();
        using var _ = Builders.UseCatalog();
        int journals = Builders.Game.GetCurrentStronghold().Journal.Count;

        Game.EndStrongholdEvent("nothing-there");

        Assert.Equal(journals, Builders.Game.GetCurrentStronghold().Journal.Count);
    }

    [Fact]
    public void OngoingRows_RunOnLaterWeeks()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Mourning", Journal("It starts."));
        ev.DurationWeeks = 3;
        ev.OngoingEffectRows.Add(Builders.Fx(EventEffectKind.Morale, -2));
        using var _ = Builders.UseCatalog(events: ev);
        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        Assert.Equal(50, hold.CurrentMorale); // start week: ongoing rows have not run

        Game.AdvanceWeek();

        Assert.Equal(48, hold.CurrentMorale); // turn 2 ongoing morale, deferred past drift
        Assert.Contains(hold.Journal, j => j.Title == "Mourning");
    }

    [Fact]
    public void WeeklyDraw_RunsWhenNotSuppressed()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Sudden Frost", Journal("Frost bites."));
        using var _ = Builders.UseCatalog(weeklyChance: 100, ev);

        // The DM path: raids/events are drawn before the turn, then applied inside it.
        Game.SetSuppressRandomStrongholdEvents(false);
        Game.DrawWeeklyRaids();
        Game.AdvanceWeek();

        Assert.Contains(hold.Journal, j => j.Title == "Sudden Frost"
            && j.Description.Contains("Frost bites."));
    }

    [Fact]
    public void Suppression_JournalsAndBlocksDraws()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Should Not Appear", Journal("Never."));
        using var _ = Builders.UseCatalog(weeklyChance: 100, ev);

        // Builders start suppressed; confirming the flag is a no-op with no journal.
        int journalCount = hold.Journal.Count;
        Game.SetSuppressRandomStrongholdEvents(true);
        Assert.Equal(journalCount, hold.Journal.Count);

        Game.SetSuppressRandomStrongholdEvents(false);
        Assert.Contains(hold.Journal, j => j.Title == "Events resume");

        Game.SetSuppressRandomStrongholdEvents(true);
        Assert.Contains(hold.Journal, j => j.Title == "Events paused");

        Game.DrawWeeklyRaids();
        Game.AdvanceWeek();
        Assert.DoesNotContain(hold.Journal, j => j.Title == "Should Not Appear");
    }

    [Fact]
    public void FollowUp_AtFullChance_StartsTheNextEvent()
    {
        var hold = Builders.NewHold();
        var next = Builders.Ev("Aftershock", Builders.Fx(EventEffectKind.Morale, -5));
        var first = Builders.Ev("Tremor", new EventEffect
        {
            Kind = EventEffectKind.FollowUp,
            Chance = 100,
            Text = "test-aftershock"
        });
        using var _ = Builders.UseCatalog(0, first, next);

        Game.TriggerStrongholdEvent(first.Id, untilRemoved: false);

        Assert.Equal(45, hold.CurrentMorale); // follow-up's morale hit landed
        Assert.Contains(hold.Journal, j => j.Title == "Aftershock");
    }

    [Fact]
    public void PendingDecision_KeepsPickedSettlement()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Village Plea");
        ev.Conditions.Items.Add(new EventCondition
        {
            Kind = EventConditionKind.Place,
            Place = SettlementPick.Village
        });
        ev.Choices.Add(Choice("Help"));
        ev.Choices.Add(Choice("Refuse"));
        using var _ = Builders.UseCatalog(events: ev);

        Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);

        var pending = Assert.Single(hold.PendingDecisions);
        Assert.Equal("millcreek", pending.SettlementId);
        Assert.Equal("millcreek", Game.EnsurePendingSettlement()?.Id);
    }

    [Fact]
    public void Arrivals_JoinTheHold()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Wanderers");
        using var _ = Builders.UseCatalog(events: ev);
        int before = hold.NPCs.Count;

        Game.BeginArrivals(ev.Id, new List<NPC> { Builders.Peasant("Tam"), Builders.Peasant("Wren") });

        Assert.Equal(before + 2, hold.NPCs.Count);
        Assert.Contains(hold.NPCs, n => n.Name == "Tam");
        Assert.Contains(hold.NPCs, n => n.Name == "Wren");
    }
}
