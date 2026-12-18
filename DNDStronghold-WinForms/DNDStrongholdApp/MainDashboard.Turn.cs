using System;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using DNDStrongholdApp.Commands;
using System.Linq;
using DNDStrongholdApp.Forms;
using System.IO;
using System.Text.Json;

namespace DNDStrongholdApp;

public partial class MainDashboard
{
    private void NextTurnButton_Click(object sender, EventArgs e)
    {
        // Same kind of stop as the rationing warning: this press does not start the week.
        if (PresentDueDecisions())
            return;

        var confirm = MessageBox.Show(
            this,
            $"Advance to week {_stronghold.CurrentWeek + 1}?\n\nThis cannot be undone.",
            "Next Turn",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);

        if (confirm != DialogResult.Yes)
            return;

        // Finish any project already at 0 weeks (dismissed dialog, food-block last turn, etc.)
        ResolveCompletedProjects();

        // Check for food shortage or starving NPCs before advancing
        if (CheckForFoodShortage() || CheckForStarvingNPCs())
        {
            ShowPreTurnDialog();
            return;
        }

        if (UpkeepService.HasAnyUpkeepShortfall(_stronghold))
        {
            ShowPayrollPreTurnDialog();
            return;
        }

        AdvanceWeekWithEvents();
    }

    private void AdvanceWeekWithEvents()
    {
        // Set before AdvanceWeek so the GameStateChanged refresh selects the new report.
        _openWeeklyReportAfterTurn = true;
        MaybeShowBankruptcyNotice();
        _gameStateService.BeginTurnJournalCapture();
        ResolveRaids();
        _gameStateService.AdvanceWeek();
        PresentPendingEvent();
        ResolveCompletedProjects();
        if (_tabControl != null && _tabControl.TabPages.Count > TabIndexWeeklyReport)
        {
            _tabControl.SelectedIndex = TabIndexWeeklyReport;
            // SelectedIndexChanged does not fire when already on this tab.
            RefreshWeeklyReportTab();
        }
    }

    /// <summary>Shows every decision whose wait is up. True when one was shown, so this press does not advance the week.</summary>
    private bool PresentDueDecisions()
    {
        bool shown = false;
        var seen = new HashSet<string>();
        while (true)
        {
            _stronghold.SyncPendingDecisions();
            var next = _stronghold.PendingDecisions
                .Where(p => !seen.Contains(p.Id) && DecisionDueThisTurn(p))
                .OrderBy(p => p.WeeksWaiting)
                .ThenBy(p => p.Id)
                .FirstOrDefault();
            if (next == null) break;
            seen.Add(next.Id);
            shown = true;
            PresentOnePending(next.Id, forceNow: true);
        }
        return shown;
    }

    private bool DecisionDueThisTurn(PendingStrongholdDecision pending)
    {
        var ev = EventCatalogService.GetInstance().Find(pending.EventId);
        ev?.Normalize();
        return ev != null && ev.DecisionDueThisTurn(pending.WeeksWaiting);
    }

    private void PresentPendingEvent()
    {
        var seen = new HashSet<string>();
        while (true)
        {
            _stronghold.SyncPendingDecisions();
            var next = _stronghold.PendingDecisions
                .Where(p => !seen.Contains(p.Id))
                .OrderBy(p => p.WeeksWaiting)
                .ThenBy(p => p.Id)
                .FirstOrDefault();
            if (next == null) break;
            seen.Add(next.Id);
            PresentOnePending(next.Id);
        }
    }

    private void PresentOnePending(string pendingId, bool forceNow = false)
    {
        _stronghold.SyncPendingDecisions();
        var pending = _stronghold.PendingDecisions.Find(p => p.Id == pendingId);
        if (pending == null) return;
        var ev = EventCatalogService.GetInstance().Find(pending.EventId);
        if (ev == null || ev.Choices.Count == 0)
        {
            _stronghold.PendingDecisions.Remove(pending);
            _stronghold.SyncPendingDecisions();
            return;
        }
        ev.Normalize();
        bool applyRules = true;
        while (true)
        {
            if (applyRules)
            {
                EventService.ApplyProgressRules(_stronghold, ev, pending);
                _gameStateService.NoteEventProgress(pending.Id);
            }
            applyRules = true;
            bool allowLater = !forceNow && ev.AllowLaterDecision && !ev.DecisionIsDue(pending.WeeksWaiting);
            var place = _gameStateService.SettlementForPending(pending.Id);
            string story = _gameStateService.StoryForPending(pending, ev, place);
            var choices = ev.Choices.Where(c => EventPlaces.ChoiceAvailable(_stronghold, c, pending.Progress, pending.Id)).ToList();
            using var dialog = new EventDecisionDialog(ev, story, choices, allowLater, pending.WeeksWaiting);
            if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Choice == null)
                return;
            if (dialog.Choice.KeepsPending)
            {
                _gameStateService.ApplyPendingChoice(pending.Id, dialog.Choice);
                EventService.ApplyChoiceProgress(_stronghold, pending, dialog.Choice);
                applyRules = true;
                continue;
            }
            _gameStateService.ResolvePendingDecision(pending.Id, dialog.Choice.Id);
            return;
        }
    }

    private void OpenPendingFromJournal(string? entryId)
    {
        if (string.IsNullOrEmpty(entryId)) return;
        var entry = _stronghold.Journal?.Find(j => j.Id == entryId);
        if (entry == null) return;
        _stronghold.SyncPendingDecisions();
        PendingStrongholdDecision? pending = null;
        var related = entry.RelatedEntities?.FirstOrDefault(r => r.Type == EntityType.PendingDecision);
        if (related != null)
            pending = _stronghold.PendingDecisions.Find(p => p.Id == related.Id);
        if (pending == null && entry.Type == JournalEntryType.Event)
        {
            pending = _stronghold.PendingDecisions.FirstOrDefault(p =>
            {
                var ev = EventCatalogService.GetInstance().Find(p.EventId);
                return ev != null && entry.Title != null
                    && entry.Title.Contains(ev.Name, StringComparison.OrdinalIgnoreCase);
            });
        }
        if (pending == null) return;
        PresentOnePending(pending.Id);
    }

    /// <summary>
    /// When Next Turn proceeds and the stronghold is structurally insolvent
    /// (no cuttable payroll left; available gold &lt; Keep + Steward upkeep),
    /// show a bankruptcy notice. The flag and weekly abandonments are applied in AdvanceWeek.
    /// </summary>
    private void MaybeShowBankruptcyNotice()
    {
        if (!UpkeepService.IsStructurallyBankrupt(_stronghold))
            return;

        int unavoidable = UpkeepService.GetUnavoidableGoldUpkeep(_stronghold);
        int available = UpkeepService.GetGoldAvailable(_stronghold);
        bool already = _stronghold.IsBankrupt;

        MessageBox.Show(
            this,
            (already
                ? "The stronghold remains BANKRUPT.\n\n"
                : "BANKRUPTCY\n\n") +
            $"Unavoidable upkeep (Keep + Steward): {unavoidable} gold/week\n" +
            $"Available gold (coffers + production): {available}\n\n" +
            "While bankrupt, one inhabitant abandons the stronghold each week " +
            "(in addition to any abandonments from hunger or other causes).\n\n" +
            "Recover by filling the coffers or raising income above unavoidable upkeep.",
            already ? "Bankruptcy Continues" : "Bankruptcy",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void ResolveRaids()
    {
        foreach (var faction in _gameStateService.DrawWeeklyRaids())
        {
            var party = CombatService.CreateDetectedParty(_stronghold, faction);
            ShowRaid(party);
        }
    }

    private void ShowRaid(RaidingParty party)
    {
        _gameStateService.NoteIncomingRaid(party);
        using var dialog = new RaidEventDialog(_stronghold, party, _gameStateService);
        dialog.ShowDialog(this);
        _gameStateService.RecordRaid(dialog.Battle);
    }

    private void ResolveCompletedProjects()
    {
        var pending = _gameStateService.DrainPendingProjectCompletions();
        foreach (var (building, project) in pending)
        {
            using var dialog = new ProjectCompletionDialog(building, project, _stronghold, _gameStateService);
            dialog.ShowDialog(this);
        }
        if (pending.Count > 0)
            _gameStateService.OnGameStateChanged();
    }
}
