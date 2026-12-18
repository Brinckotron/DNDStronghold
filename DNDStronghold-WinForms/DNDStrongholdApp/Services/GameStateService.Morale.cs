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
        public int GetMoraleBaseline()
        {
            UpdateMoraleBaseline();
            return _currentStronghold.MoraleBaseline;
        }

        public void SetCurrentMorale(int value)
        {
            int clamped = Math.Clamp(value, 0, 100);
            if (clamped == _currentStronghold.CurrentMorale) return;
            int previous = _currentStronghold.CurrentMorale;
            _currentStronghold.CurrentMorale = clamped;
            AddJournal(JournalEntryType.Event, "Morale",
                $"Stronghold morale is now {clamped} (was {previous}).");
            OnGameStateChanged();
        }

        /// <summary>weeks is used only when hold is on and untilRemoved is false.</summary>
        public void SetMoraleHold(bool hold, bool untilRemoved, int weeks)
        {
            int next = !hold ? 0 : untilRemoved ? -1 : Math.Max(1, weeks);
            if (next == _currentStronghold.MoraleHoldWeeks) return;
            _currentStronghold.MoraleHoldWeeks = next;
            string text = next == 0
                ? "Morale is free to drift again."
                : next < 0
                    ? "Morale will hold until it is released."
                    : $"Morale will hold for {next} week{(next == 1 ? "" : "s")}.";
            AddJournal(JournalEntryType.Event, "Morale", text);
            OnGameStateChanged();
        }

        // Process weekly morale changes
        private void ProcessWeeklyMorale()
        {
            _currentStronghold.TemporaryMoraleEffects ??= new List<TemporaryMoraleEffect>();

            // 1. Update baseline based on current structural conditions
            UpdateMoraleBaseline();

            bool held = _currentStronghold.MoraleHoldWeeks != 0;
            int totalDrift = 0;
            if (!held)
            {
                totalDrift = CalculateBaseDrift() + GetConditionModifiers();
                _currentStronghold.CurrentMorale = Math.Clamp(
                    _currentStronghold.CurrentMorale + totalDrift, 0, 100);
            }
            else if (_currentStronghold.MoraleHoldWeeks > 0)
            {
                _currentStronghold.MoraleHoldWeeks--;
                if (_currentStronghold.MoraleHoldWeeks == 0)
                {
                    AddJournal(JournalEntryType.Event, "Morale",
                        "Morale is no longer held and will drift again.");
                }
            }

            if (!held && Math.Abs(totalDrift) >= 5)
            {
                string changeDirection = totalDrift > 0 ? "improved" : "declined";
                AddJournal(JournalEntryType.Event, "Morale Change",
                    $"Stronghold morale has {changeDirection} to {_currentStronghold.CurrentMorale}.");
            }

            // Events that fired this turn, and weekly morale from events still running, land after drift.
            int weekly = GetEventModifiers();
            if (weekly != 0)
            {
                _currentStronghold.CurrentMorale = Math.Clamp(
                    _currentStronghold.CurrentMorale + weekly, 0, 100);
            }
            ApplyDeferredEventMorale();

            ProcessTemporaryMoraleEffects();
            TickStrongholdEvents();
        }

        private void ApplyDeferredEventMorale()
        {
            if (_deferredEventMorale.Count == 0) return;
            const string mark = "\uE000";
            int slot = 0;
            var journal = _currentStronghold.Journal;
            if (journal != null)
            {
                foreach (var entry in journal)
                {
                    if (entry?.Description == null || entry.Description.IndexOf(mark, StringComparison.Ordinal) < 0)
                        continue;
                    string text = entry.Description;
                    int at;
                    while ((at = text.IndexOf(mark, StringComparison.Ordinal)) >= 0 && slot < _deferredEventMorale.Count)
                    {
                        _currentStronghold.CurrentMorale = Math.Clamp(
                            _currentStronghold.CurrentMorale + _deferredEventMorale[slot++], 0, 100);
                        text = string.Concat(
                            text.AsSpan(0, at),
                            _currentStronghold.CurrentMorale.ToString(),
                            text.AsSpan(at + mark.Length));
                    }
                    entry.Description = text;
                }
            }

            while (slot < _deferredEventMorale.Count)
            {
                _currentStronghold.CurrentMorale = Math.Clamp(
                    _currentStronghold.CurrentMorale + _deferredEventMorale[slot++], 0, 100);
            }
            _deferredEventMorale.Clear();
        }

        // Update morale baseline based on structural conditions
        private void UpdateMoraleBaseline()
        {
            int newBaseline = 50; // Default neutral
            
            // Starving NPCs temporarily lower baseline
            int starvingCount = _currentStronghold.NPCs.Count(n => n.HungerState == HungerStatus.Starving);
            newBaseline -= starvingCount * 2;
            
            // Morale buildings permanently raise baseline
            var moraleBuildings = _currentStronghold.Buildings.Where(b => b.MoraleBonus > 0);
            newBaseline += moraleBuildings.Sum(b => b.MoraleBonus);
            
            // Apply temporary effects
            _currentStronghold.TemporaryMoraleEffects ??= new List<TemporaryMoraleEffect>();
            foreach (var effect in _currentStronghold.TemporaryMoraleEffects)
            {
                newBaseline += effect.MoraleBonus;
            }
            
            _currentStronghold.MoraleBaseline = Math.Clamp(newBaseline, 0, 100);
        }

        // Calculate base drift toward baseline
        private int CalculateBaseDrift()
        {
            if (_currentStronghold.CurrentMorale > _currentStronghold.MoraleBaseline)
                return -Math.Min(3, _currentStronghold.CurrentMorale - _currentStronghold.MoraleBaseline); // Drift down
            else if (_currentStronghold.CurrentMorale < _currentStronghold.MoraleBaseline)
                return Math.Min(3, _currentStronghold.MoraleBaseline - _currentStronghold.CurrentMorale); // Drift up
            else
                return 0; // At baseline
        }

        // Weekly morale from stronghold events still running, applied after this week's drift.
        // Immediate morale from an event that started this turn is applied with it.
        private int GetEventModifiers()
        {
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            int drift = 0;
            foreach (var ev in _currentStronghold.ActiveEvents)
            {
                if (!ev.UntilRemoved && ev.WeeksRemaining <= 0) continue;
                drift += ev.WeeklyMorale;
            }
            return drift;
        }

        // Get condition-based morale modifiers
        private int GetConditionModifiers()
        {
            int drift = 0;
            
            // Starving NPCs reduce morale
            int starvingCount = _currentStronghold.NPCs.Count(n => n.HungerState == HungerStatus.Starving);
            drift -= starvingCount * 1;
            
            // TODO: Add active morale projects, building conditions, etc.
            
            return drift;
        }

        // Process temporary morale effects (reduce duration)
        private void ProcessTemporaryMoraleEffects()
        {
            _currentStronghold.TemporaryMoraleEffects ??= new List<TemporaryMoraleEffect>();
            var effectsToRemove = new List<TemporaryMoraleEffect>();

            foreach (var effect in _currentStronghold.TemporaryMoraleEffects)
            {
                effect.DurationWeeks--;
                if (effect.DurationWeeks <= 0)
                    effectsToRemove.Add(effect);
            }

            foreach (var effect in effectsToRemove)
                EndMoraleEffect(effect, expired: true);
        }

        // Get current morale status
        public MoraleStatus GetMoraleStatus()
        {
            return _currentStronghold.CurrentMorale switch
            {
                >= 81 => MoraleStatus.Excellent,
                >= 61 => MoraleStatus.Good,
                >= 41 => MoraleStatus.Fair,
                >= 21 => MoraleStatus.Poor,
                _ => MoraleStatus.Critical
            };
        }

        // Add temporary morale effect
        public void AddTemporaryMoraleEffect(string name, int bonus, int durationWeeks, string description)
        {
            _currentStronghold.TemporaryMoraleEffects ??= new List<TemporaryMoraleEffect>();
            int before = _currentStronghold.CurrentMorale;
            ChangeMorale(bonus);
            var effect = new TemporaryMoraleEffect
            {
                Name = string.IsNullOrWhiteSpace(name) ? "Morale effect" : name.Trim(),
                MoraleBonus = bonus,
                DurationWeeks = Math.Max(1, durationWeeks),
                Description = description?.Trim() ?? string.Empty,
                AppliedDelta = _currentStronghold.CurrentMorale - before
            };

            _currentStronghold.TemporaryMoraleEffects.Add(effect);
            UpdateMoraleBaseline();
            string shift = bonus > 0 ? $"+{bonus}" : bonus.ToString();
            AddJournal(JournalEntryType.Event, effect.Name,
                $"{effect.Name} ({shift}) affects morale for {effect.DurationWeeks} week{(effect.DurationWeeks == 1 ? "" : "s")}." +
                (string.IsNullOrWhiteSpace(effect.Description) ? "" : " " + effect.Description));
            OnGameStateChanged();
        }

        public void RemoveTemporaryMoraleEffect(string id)
        {
            _currentStronghold.TemporaryMoraleEffects ??= new List<TemporaryMoraleEffect>();
            var effect = _currentStronghold.TemporaryMoraleEffects.Find(e => e.Id == id);
            if (effect == null) return;
            EndMoraleEffect(effect, expired: false);
            OnGameStateChanged();
        }

        private void EndMoraleEffect(TemporaryMoraleEffect effect, bool expired)
        {
            _currentStronghold.TemporaryMoraleEffects.Remove(effect);
            if (effect.AppliedDelta != 0)
                ChangeMorale(-effect.AppliedDelta);
            UpdateMoraleBaseline();
            AddJournal(JournalEntryType.Event, effect.Name,
                expired
                    ? $"{effect.Name} has ended. Morale is {_currentStronghold.CurrentMorale}."
                    : $"{effect.Name} was ended. Morale is {_currentStronghold.CurrentMorale}.");
        }

        // Event-based morale changes
        public void OnSuccessfulMission(string missionName)
        {
            ChangeMorale(10);
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                "Mission Success",
                $"Successful completion of {missionName} has lifted stronghold morale."
            ));
        }

        public void OnFailedMission(string missionName)
        {
            ChangeMorale(-5);
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                "Mission Failure",
                $"The failure of {missionName} has lowered stronghold morale."
            ));
        }

        public void OnRaid()
        {
            ChangeMorale(-5);
        }

        public void OnNPCDeath(string npcName)
        {
            ChangeMorale(-5);
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                "NPC Death",
                $"The death of {npcName} has lowered the stronghold's morale."
            ));
        }

        public void OnNPCAbandonment(string npcName)
        {
            ChangeMorale(-4);
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                "NPC Abandonment",
                $"{npcName} has abandoned the stronghold, lowering morale."
            ));
        }

        public void OnFeastEvent()
        {
            ChangeMorale(10);
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                "Feast Event",
                "A feast has boosted stronghold morale."
            ));
        }

        private void ChangeMorale(int delta)
        {
            _currentStronghold.CurrentMorale = Math.Clamp(_currentStronghold.CurrentMorale + delta, 0, 100);
        }
    }
} 