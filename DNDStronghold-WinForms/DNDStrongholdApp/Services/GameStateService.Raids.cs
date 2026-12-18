using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Forms;
using System.Linq;

namespace DNDStrongholdApp.Services
{
    public partial class GameStateService
    {
        public void HandleRaidCancelledProjects(List<Project> cancelled)
        {
            if (cancelled == null || _currentStronghold == null) return;
            foreach (var project in cancelled)
                ClearTradeOccupancy(project);
            TradeService.ReconcileOccupancy(_currentStronghold);
        }

        public void RecordRaid(RaidBattle battle)
        {
            if (_currentStronghold == null || battle == null) return;
            var party = battle.Party;
            string title = party.Surprise
                ? $"Surprise raid — {party.FactionName}"
                : $"Raid — {party.FactionName}";
            var entry = new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Raid,
                title,
                battle.FullReport);
            entry.Importance = ImportanceLevel.High;
            _currentStronghold.Journal.Add(entry);
            OnRaid();
            StopProjectsWithNoWorkers();
            OnGameStateChanged();
        }

        public void RecordRaid(RaidingParty party, DefenseSnapshot snapshot)
        {
            if (party == null) return;
            var battle = new RaidBattle { Party = party };
            battle.Log.Add(CombatService.BuildRaidReport(party, snapshot ?? CombatService.Calculate(_currentStronghold)));
            RecordRaid(battle);
        }

        /// <summary>
        /// Draws this week's events before the week advances. Raid factions are returned so the battle can run first.
        /// The other events are kept and applied during the week. A paused table draws nothing.
        /// </summary>
        public List<EnemyFaction> DrawWeeklyRaids()
        {
            _weeklyEvents = new List<EventDefinition>();
            _weeklyDrawReady = true;
            if (_currentStronghold == null || _currentStronghold.SuppressRandomStrongholdEvents)
                return new List<EnemyFaction>();

            _currentStronghold.EnsureCombatDefaults();
            var drawn = EventService.DrawWeek(
                _currentStronghold,
                EventCatalogService.GetInstance().GetCatalog(),
                includeRaids: true);
            var factions = new List<EnemyFaction>();
            foreach (var pick in drawn)
            {
                if (pick?.Faction != null)
                    factions.Add(pick.Faction);
                else if (pick?.Event != null)
                    _weeklyEvents.Add(pick.Event);
            }
            return factions;
        }

        public void NoteIncomingRaid(RaidingParty party)
        {
            if (_currentStronghold == null || party == null) return;
            string name = string.IsNullOrWhiteSpace(party.FactionName) ? "Raiders" : party.FactionName.Trim();
            AddJournal(JournalEntryType.Event, name, $"{name} is at the walls.");
        }
    }
} 