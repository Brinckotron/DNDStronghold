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
        public void SetSuppressRandomStrongholdEvents(bool suppress)
        {
            if (_currentStronghold == null || _currentStronghold.SuppressRandomStrongholdEvents == suppress) return;
            _currentStronghold.SuppressRandomStrongholdEvents = suppress;
            AddJournal(JournalEntryType.Event,
                suppress ? "Events paused" : "Events resume",
                suppress
                    ? "The weekly event roll is paused. Events already running still finish."
                    : "The weekly event roll can happen again.");
            OnGameStateChanged();
        }

        public string TriggerStrongholdEvent(string eventId, bool untilRemoved)
        {
            if (_currentStronghold == null) return "No stronghold is loaded.";
            var ev = EventCatalogService.GetInstance().Find(eventId);
            if (ev == null) return "That event is no longer in the table.";
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            if (_currentStronghold.ActiveEvents.Any(e => e.TemplateId == ev.Id))
                return $"{ev.Name} is already running.";
            if (ev.WaitsForChoice)
            {
                PreparePending(ev);
                OnGameStateChanged();
                return string.Empty;
            }
            BeginEvent(ev, untilRemoved, choice: null, arrivals: null);
            OnGameStateChanged();
            return string.Empty;
        }

        public string BeginArrivals(string eventId, List<NPC> people)
        {
            if (_currentStronghold == null) return "No stronghold is loaded.";
            var ev = EventCatalogService.GetInstance().Find(eventId);
            if (ev == null) return "That event is no longer in the table.";
            BeginEvent(ev, untilRemoved: false, choice: null, arrivals: people);
            OnGameStateChanged();
            return string.Empty;
        }

        public void ResolvePendingEvent(string choiceId)
        {
            if (_currentStronghold == null) return;
            _currentStronghold.SyncPendingDecisions();
            var first = _currentStronghold.PendingDecisions.FirstOrDefault();
            if (first == null) return;
            ResolvePendingDecision(first.Id, choiceId);
        }

        public void ResolvePendingDecision(string pendingId, string choiceId, bool notify = true)
        {
            if (_currentStronghold == null || string.IsNullOrWhiteSpace(pendingId)) return;
            _currentStronghold.SyncPendingDecisions();
            var pending = _currentStronghold.PendingDecisions.Find(p => p.Id == pendingId);
            if (pending == null) return;
            var ev = EventCatalogService.GetInstance().Find(pending.EventId);
            string settlementId = pending.SettlementId ?? string.Empty;
            string journalId = pending.JournalEntryId;
            if (ev != null)
                ClearPendingLabel(pending, ev);
            _currentStronghold.PendingDecisions.Remove(pending);
            _currentStronghold.SyncPendingDecisions();
            if (ev == null)
            {
                if (notify) OnGameStateChanged();
                return;
            }
            var choice = ev.Choices.Find(c => c.Id == choiceId) ?? ev.Choices.FirstOrDefault();
            if (choice == null)
            {
                if (notify) OnGameStateChanged();
                return;
            }
            var scope = ChanceCheck.ForPending(pending, "c:" + choice.Id);
            BeginEvent(ev, untilRemoved: false, choice, arrivals: null, settlementId: settlementId, amendJournalId: journalId, progress: pending.Progress, choiceScope: scope, prior: pending.Mentions);
            if (notify) OnGameStateChanged();
        }

        /// <summary>Applies a choice that leaves the decision open, and adds its text to the existing journal entry.</summary>
        public void ApplyPendingChoice(string pendingId, EventChoice choice)
        {
            if (_currentStronghold == null || choice == null || string.IsNullOrWhiteSpace(pendingId)) return;
            _currentStronghold.SyncPendingDecisions();
            var pending = _currentStronghold.PendingDecisions.Find(p => p.Id == pendingId);
            if (pending == null) return;
            var ev = EventCatalogService.GetInstance().Find(pending.EventId);
            if (ev == null) return;
            ev.Normalize();
            var place = SettlementForPending(pending.Id);
            var scope = ChanceCheck.ForPending(pending, "c:" + choice.Id);
            var resolved = EventResolver.Apply(this, _currentStronghold, ev, choice, null, place, progress: pending.Progress, choiceScope: scope, prior: pending.Mentions);
            if (resolved.HasProgress)
                pending.Progress = resolved.Progress;
            var share = (Func<IList<EventCondition>, ChanceCheck?>)(rows =>
                EventService.MatchingEffectRoll(choice, scope, rows)
                ?? EventService.MatchingEffectRoll(ev, scope.At("event"), rows));
            var lines = resolved.Lines
                .Select(line => EventText.Present(line, resolved.Mentions, _currentStronghold, pending.Progress, scope.Nest("story"), share))
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();
            StripWaitingSentence(pending.JournalEntryId);
            if (lines.Count > 0)
            {
                var entry = AppendToEventJournal(pending.JournalEntryId, ev.PendingTitle(pending.WeeksWaiting), string.Join(Environment.NewLine, lines), pending.Id);
                pending.JournalEntryId = entry.Id;
            }
            foreach (var leave in resolved.LeaveEvents)
                StartLinked(leave.EventId, leave.CulpritName, leave.LinkText);
            StartFollowUps(resolved.FollowUps, resolved.JoinedNames);
            OnGameStateChanged();
        }

        public void AutoResolvePendingEvent()
        {
            if (_currentStronghold == null) return;
            _currentStronghold.SyncPendingDecisions();
            foreach (var pending in _currentStronghold.PendingDecisions.ToList())
            {
                var ev = EventCatalogService.GetInstance().Find(pending.EventId);
                if (ev == null || ev.Choices.Count == 0)
                {
                    _currentStronghold.PendingDecisions.Remove(pending);
                    continue;
                }
                var available = ev.Choices.Where(c => EventPlaces.ChoiceAvailable(_currentStronghold, c, pending.Progress, pending.Id)).ToList();
                if (available.Count == 0) available = ev.Choices;
                var decline = available.FirstOrDefault(c =>
                    c.Label.Contains("decline", StringComparison.OrdinalIgnoreCase)
                    || c.Label.Contains("refuse", StringComparison.OrdinalIgnoreCase)
                    || c.Label.Contains("turn away", StringComparison.OrdinalIgnoreCase)
                    || c.Label.Contains("away", StringComparison.OrdinalIgnoreCase));
                ResolvePendingDecision(pending.Id, (decline ?? available[0]).Id);
            }
            _currentStronghold.SyncPendingDecisions();
        }

        public void EndStrongholdEvent(string id)
        {
            if (_currentStronghold == null || string.IsNullOrWhiteSpace(id)) return;
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            var ev = _currentStronghold.ActiveEvents.Find(e => e.Id == id);
            if (ev == null) return;
            _currentStronghold.ActiveEvents.Remove(ev);
            AddJournal(JournalEntryType.Event, $"{ev.Name} ended", $"{ev.Name} has ended.");
            OnGameStateChanged();
        }

        private List<EventDefinition> TakeWeeklyEvents()
        {
            if (_weeklyDrawReady)
            {
                _weeklyDrawReady = false;
                var ready = _weeklyEvents ?? new List<EventDefinition>();
                _weeklyEvents = new List<EventDefinition>();
                return ready;
            }
            if (_currentStronghold.SuppressRandomStrongholdEvents)
                return new List<EventDefinition>();
            return EventService.DrawWeek(
                    _currentStronghold,
                    EventCatalogService.GetInstance().GetCatalog(),
                    includeRaids: false)
                .Select(pick => pick.Event)
                .Where(ev => ev != null)
                .Cast<EventDefinition>()
                .ToList();
        }

        private void ProcessStrongholdEvents()
        {
            if (_currentStronghold == null) return;
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            _deferEventMorale = true;
            try
            {
                RunOngoingEffects();
                AgePendingDecisions();
                foreach (var ev in TakeWeeklyEvents())
                {
                    if (ev == null) continue;
                    if (ev.WaitsForChoice)
                        PreparePending(ev);
                    else
                        BeginEvent(ev, untilRemoved: false, choice: null, arrivals: null);
                }
            }
            finally
            {
                _deferEventMorale = false;
            }
        }

        /// <summary>
        /// Writes the morale line for an event. During Next Turn the change waits until weekly drift has run,
        /// so drift cannot pull the event's change back in the same week. The journal keeps a placeholder until then.
        /// </summary>
        internal string RecordEventMorale(Stronghold stronghold, int delta)
        {
            if (_deferEventMorale)
            {
                _deferredEventMorale.Add(delta);
                return $"Morale {EventResolver.Signed(delta)} (now \uE000).";
            }

            stronghold.CurrentMorale = Math.Clamp(stronghold.CurrentMorale + delta, 0, 100);
            return $"Morale {EventResolver.Signed(delta)} (now {stronghold.CurrentMorale}).";
        }

        private void AgePendingDecisions()
        {
            _currentStronghold.SyncPendingDecisions();
            foreach (var pending in _currentStronghold.PendingDecisions.ToList())
            {
                pending.WeeksWaiting++;
                var ev = EventCatalogService.GetInstance().Find(pending.EventId);
                if (ev == null || !ev.WaitsForChoice)
                {
                    _currentStronghold.PendingDecisions.Remove(pending);
                    continue;
                }
                ev.Normalize();
                var waiting = AppendToEventJournal(pending.JournalEntryId, ev.PendingTitle(pending.WeeksWaiting),
                    $"This decision is still pending. It has been waiting {WeekPhrase(pending.WeeksWaiting)}.", pending.Id);
                pending.JournalEntryId = waiting.Id;
            }
            _currentStronghold.SyncPendingDecisions();
        }

        private static string WeekPhrase(int weeks) => weeks == 1 ? "1 week" : $"{weeks} weeks";

        private void PreparePending(EventDefinition ev)
        {
            _currentStronghold.SyncPendingDecisions();
            if (_currentStronghold.PendingDecisions.Any(p => p.EventId == ev.Id)) return;
            ev.Normalize();
            var place = EventPlaces.Pick(_currentStronghold, ev.SettlementPick);
            var pending = new PendingStrongholdDecision
            {
                EventId = ev.Id,
                SettlementId = place?.Id ?? string.Empty
            };
            _currentStronghold.PendingDecisions.Add(pending);
            EventService.ApplyProgressRules(_currentStronghold, ev, pending);
            var effectRoot = ChanceCheck.ForPending(pending, "event");
            var resolved = EventResolver.Apply(this, _currentStronghold, ev, choice: null, presetArrivals: null, place, progress: pending.Progress, choiceScope: effectRoot);
            if (resolved.HasProgress)
                pending.Progress = resolved.Progress;
            pending.EffectsApplied = true;
            pending.Mentions = resolved.Mentions;
            var share = EventService.EffectShare(ev, effectRoot);
            var storyCheck = ChanceCheck.ForPending(pending, "story");
            var lines = resolved.Lines
                .Select(line => EventText.Present(line, pending.Mentions, _currentStronghold, pending.Progress, storyCheck, share))
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();
            bool ongoing = AppendOngoing(ev, resolved, untilRemoved: false, lines);
            string story = EventText.Present(ev.Description, pending.Mentions, _currentStronghold, pending.Progress, storyCheck, share);
            string body = ComposeOpening(story, lines, waiting: true);
            var entry = AddJournal(JournalEntryType.Event, ev.PendingTitle(0),
                string.IsNullOrWhiteSpace(body) ? "A decision is waiting." : body);
            entry.AddRelatedEntity(EntityType.PendingDecision, pending.Id);
            pending.JournalEntryId = entry.Id;
            pending.JournaledProgress = pending.Progress;
            if (ongoing)
                RememberRunning(ev, resolved, untilRemoved: false, pending.Mentions, pending.Progress, storyCheck, share);
            StartFollowUps(resolved.FollowUps, resolved.JoinedNames);
        }

        /// <summary>Writes a newly reached progress block into the decision's existing journal entry.</summary>
        public void NoteEventProgress(string pendingId)
        {
            if (_currentStronghold == null || string.IsNullOrWhiteSpace(pendingId)) return;
            _currentStronghold.SyncPendingDecisions();
            var pending = _currentStronghold.PendingDecisions.Find(p => p.Id == pendingId);
            if (pending == null || pending.Progress == pending.JournaledProgress) return;
            var ev = EventCatalogService.GetInstance().Find(pending.EventId);
            if (ev == null)
            {
                pending.JournaledProgress = pending.Progress;
                return;
            }
            var place = SettlementForPending(pending.Id);
            string block = EventText.PresentBlock(ev.Description, MentionsFor(pending, place), _currentStronghold, pending.Progress, ChanceCheck.ForPending(pending, "story"), EventService.EffectShare(ev, ChanceCheck.ForPending(pending, "event")));
            if (!string.IsNullOrWhiteSpace(block))
            {
                var entry = AppendToEventJournal(pending.JournalEntryId, ev.PendingTitle(pending.WeeksWaiting), block, pending.Id);
                pending.JournalEntryId = entry.Id;
            }
            pending.JournaledProgress = pending.Progress;
        }

        private void ClearPendingLabel(PendingStrongholdDecision pending, EventDefinition ev)
        {
            if (string.IsNullOrEmpty(pending.JournalEntryId)) return;
            var entry = _currentStronghold.Journal?.Find(j => j.Id == pending.JournalEntryId);
            if (entry == null) return;
            entry.Title = ev.Name;
            StripWaitingSentence(entry);
            if (string.IsNullOrEmpty(entry.Description))
                entry.Description = ev.Name;
        }

        private void StripWaitingSentence(string? entryId)
        {
            if (string.IsNullOrEmpty(entryId)) return;
            var entry = _currentStronghold.Journal?.Find(j => j.Id == entryId);
            if (entry != null)
                StripWaitingSentence(entry);
        }

        private static void StripWaitingSentence(JournalEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Description)) return;
            entry.Description = entry.Description.Replace("\n\nA decision is waiting.", "").Trim();
            if (entry.Description == "A decision is waiting.")
                entry.Description = string.Empty;
        }

        public TradeDestination? SettlementForPending(string pendingId)
        {
            if (_currentStronghold == null || string.IsNullOrWhiteSpace(pendingId)) return null;
            _currentStronghold.SyncPendingDecisions();
            var pending = _currentStronghold.PendingDecisions.Find(p => p.Id == pendingId);
            if (pending == null) return null;
            if (!string.IsNullOrEmpty(pending.SettlementId))
                return EventPlaces.Find(pending.SettlementId);
            var ev = EventCatalogService.GetInstance().Find(pending.EventId);
            if (ev == null) return null;
            var place = EventPlaces.Pick(_currentStronghold, ev.SettlementPick);
            pending.SettlementId = place?.Id ?? string.Empty;
            _currentStronghold.SyncPendingDecisions();
            return place;
        }

        public TradeDestination? EnsurePendingSettlement()
        {
            if (_currentStronghold == null) return null;
            _currentStronghold.SyncPendingDecisions();
            var first = _currentStronghold.PendingDecisions.FirstOrDefault();
            return first == null ? null : SettlementForPending(first.Id);
        }

        private void BeginEvent(EventDefinition ev, bool untilRemoved, EventChoice? choice, List<NPC>? arrivals, string? settlementId = null, string? forcedCulprit = null, string? linkText = null, bool allowFollowUp = true, string? amendJournalId = null, int progress = 0, ChanceCheck? choiceScope = null, EventMentions? prior = null)
        {
            ev.Normalize();
            TradeDestination? place = EventPlaces.Find(settlementId);
            if (place == null && choice == null)
                place = EventPlaces.Pick(_currentStronghold, ev.SettlementPick);
            var clock = ClockFor(ev, untilRemoved);
            var resolved = EventResolver.Apply(this, _currentStronghold, ev, choice, arrivals, place, forcedCulprit, linkText, progress, choiceScope, prior, clock);
            if (resolved.HasProgress)
                progress = resolved.Progress;
            var effectRoot = choice == null
                ? ChanceCheck.ForWeek(_currentStronghold, ev.Id, record: true)
                : choiceScope?.At("event");
            var share = choice == null
                ? EventService.EffectShare(ev, effectRoot)
                : (Func<IList<EventCondition>, ChanceCheck?>)(rows =>
                    EventService.MatchingEffectRoll(choice, choiceScope, rows)
                    ?? EventService.MatchingEffectRoll(ev, effectRoot, rows));
            var storyCheck = (choiceScope ?? ChanceCheck.ForWeek(_currentStronghold, ev.Id, record: true)).Nest("story");
            var lines = resolved.Lines
                .Select(line => EventText.Present(line, resolved.Mentions, _currentStronghold, progress, storyCheck, share, clock))
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .ToList();
            bool ongoing = choice == null && AppendOngoing(ev, resolved, untilRemoved, lines);

            string story = choice == null
                ? EventText.Present(ev.Description, resolved.Mentions, _currentStronghold, progress, storyCheck, share, clock)
                : string.Empty;
            string body = choice == null
                ? ComposeOpening(story, lines, waiting: false)
                : (lines.Count == 0 ? ev.Name : string.Join(Environment.NewLine, lines));
            if (choice == null && string.IsNullOrWhiteSpace(body))
                body = ev.Name;
            if (!string.IsNullOrEmpty(amendJournalId))
                AppendToEventJournal(amendJournalId, ev.Name, body, null);
            else
                AddJournal(JournalEntryType.Event, ev.Name, body);

            if (ongoing)
                RememberRunning(ev, resolved, untilRemoved, resolved.Mentions, progress, storyCheck, share);

            foreach (var leave in resolved.LeaveEvents)
                StartLinked(leave.EventId, leave.CulpritName, leave.LinkText);
            if (allowFollowUp)
                StartFollowUps(resolved.FromRows ? resolved.FollowUps : ev.FollowUps, resolved.JoinedNames);
        }

        /// <summary>The story the players see for a waiting decision. Effect rolls made at the start are reused.</summary>
        public string StoryForPending(PendingStrongholdDecision pending, EventDefinition ev, TradeDestination? place)
        {
            if (_currentStronghold == null || pending == null || ev == null) return string.Empty;
            return EventText.Present(
                ev.Description,
                MentionsFor(pending, place),
                _currentStronghold,
                pending.Progress,
                ChanceCheck.ForPending(pending, "story"),
                EventService.EffectShare(ev, ChanceCheck.ForPending(pending, "event")));
        }

        private static EventMentions MentionsFor(PendingStrongholdDecision pending, TradeDestination? place)
        {
            if (pending.EffectsApplied && pending.Mentions != null)
                return pending.Mentions;
            return EventPlaces.MentionsFor(place);
        }

        private static string ComposeOpening(string story, List<string> lines, bool waiting)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(story)) parts.Add(story.Trim());
            if (lines.Count > 0) parts.Add(string.Join(Environment.NewLine, lines));
            if (waiting) parts.Add("A decision is waiting.");
            return string.Join(Environment.NewLine + Environment.NewLine, parts);
        }

        private static bool AppendOngoing(EventDefinition ev, EventResolution resolved, bool untilRemoved, List<string> lines)
        {
            int weeklyMorale = resolved.FromRows ? resolved.WeeklyMorale : ev.WeeklyMorale;
            int perception = resolved.FromRows ? resolved.PerceptionModifier : ev.PerceptionModifier;
            int sickPerWeek = resolved.FromRows ? resolved.SickPerWeek : ev.SickPerWeek;
            var weeklyResources = resolved.FromRows ? resolved.WeeklyResources : ev.WeeklyResources;
            bool ongoing = untilRemoved || ev.DurationWeeks > 0 || sickPerWeek > 0;
            if (ongoing && untilRemoved)
                lines.Add("This continues until it is ended.");
            else if (ongoing && ev.DurationWeeks > 0)
                lines.Add($"This lasts {ev.DurationWeeks} week{(ev.DurationWeeks == 1 ? "" : "s")}.");
            if (ongoing && weeklyMorale != 0)
                lines.Add($"Morale {EventResolver.Signed(weeklyMorale)} each week this runs, including this one.");
            string weekly = string.Join(", ", (weeklyResources ?? new List<EventResourceEffect>()).Where(r => r.Amount != 0).Select(r => $"{r.ResourceType} {EventResolver.Signed(r.Amount)}"));
            if (ongoing && weekly.Length > 0)
                lines.Add("Each week, including this one: " + weekly + ".");
            if (ongoing && sickPerWeek > 0)
                lines.Add($"{sickPerWeek} more fall ill on each following week.");
            if (ongoing && perception != 0)
                lines.Add($"Perception {EventResolver.Signed(perception)} while this lasts.");
            return ongoing;
        }

        private void RememberRunning(EventDefinition ev, EventResolution resolved, bool untilRemoved, EventMentions mentions, int progress, ChanceCheck storyCheck, Func<IList<EventCondition>, ChanceCheck?>? share)
        {
            int weeklyMorale = resolved.FromRows ? resolved.WeeklyMorale : ev.WeeklyMorale;
            int perception = resolved.FromRows ? resolved.PerceptionModifier : ev.PerceptionModifier;
            int sickPerWeek = resolved.FromRows ? resolved.SickPerWeek : ev.SickPerWeek;
            var weeklyResources = resolved.FromRows ? resolved.WeeklyResources : ev.WeeklyResources;
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            _currentStronghold.ActiveEvents.Add(new ActiveStrongholdEvent
            {
                TemplateId = ev.Id,
                Name = ev.Name,
                Kind = ev.Kind,
                Description = EventText.Present(ev.Description, mentions, _currentStronghold, progress, storyCheck, share),
                WeeksRemaining = untilRemoved ? 0 : Math.Max(ev.DurationWeeks, sickPerWeek > 0 ? 1 : 0),
                UntilRemoved = untilRemoved,
                WeeklyMorale = weeklyMorale,
                PerceptionModifier = perception,
                SickPerWeek = sickPerWeek,
                Turn = 1,
                OngoingEffects = CopyRows(ev.OngoingEffectRows),
                OngoingGroups = CopyRows(ev.OngoingEffectGroups),
                SkipNextSickTick = true,
                WeeklyResources = (weeklyResources ?? new List<EventResourceEffect>()).Select(r => new EventResourceEffect
                {
                    ResourceType = r.ResourceType,
                    Amount = r.Amount
                }).ToList()
            });
        }

        private void StartFollowUps(List<EventFollowUp>? ups, List<string> joined)
        {
            if (ups == null || ups.Count == 0) return;
            var ready = ups.Where(u => u != null && !string.IsNullOrWhiteSpace(u.EventId) && u.ChancePercent > 0).ToList();
            foreach (var one in ready.Where(u => string.IsNullOrWhiteSpace(u.Group)))
            {
                if (Random.Shared.Next(100) < one.ChancePercent)
                    LaunchFollowUp(one, joined);
            }
            foreach (var group in ready.Where(u => !string.IsNullOrWhiteSpace(u.Group)).GroupBy(u => u.Group))
            {
                var options = group.ToList();
                int hit = Math.Min(100, options.Sum(u => u.ChancePercent));
                if (hit <= 0 || Random.Shared.Next(100) >= hit) continue;
                int roll = Random.Shared.Next(options.Sum(u => Math.Max(1, u.ChancePercent)));
                int cursor = 0;
                EventFollowUp picked = options[^1];
                foreach (var option in options)
                {
                    cursor += Math.Max(1, option.ChancePercent);
                    if (roll < cursor)
                    {
                        picked = option;
                        break;
                    }
                }
                LaunchFollowUp(picked, joined);
            }
        }

        private void LaunchFollowUp(EventFollowUp up, List<string> joined)
        {
            string culprit = string.Empty;
            if (up.NameAnArrival && joined != null && joined.Count > 0)
                culprit = joined[Random.Shared.Next(joined.Count)];
            StartLinked(up.EventId, culprit, up.LinkText);
        }

        private void StartLinked(string eventId, string? culpritName, string? linkText = null)
        {
            if (string.IsNullOrWhiteSpace(eventId)) return;
            var next = EventCatalogService.GetInstance().Find(eventId);
            if (next == null) return;
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            if (_currentStronghold.ActiveEvents.Any(a => a.TemplateId == next.Id)) return;
            if (next.WaitsForChoice)
            {
                PreparePending(next);
                return;
            }
            BeginEvent(next, untilRemoved: false, choice: null, arrivals: null, settlementId: null, forcedCulprit: culpritName, linkText: linkText, allowFollowUp: false);
        }

        private void ApplyActiveEventResources()
        {
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            foreach (var ev in _currentStronghold.ActiveEvents)
            {
                if (!ev.UntilRemoved && ev.WeeksRemaining <= 0) continue;
                ev.WeeklyResources ??= new List<EventResourceEffect>();
                ev.PendingWeeklyResources ??= new List<EventResourceEffect>();
                foreach (var effect in ev.WeeklyResources.Concat(ev.PendingWeeklyResources))
                {
                    if (effect.Amount == 0) continue;
                    var resource = _currentStronghold.Resources.Find(r => r.Type == effect.ResourceType);
                    if (resource == null) continue;
                    bool income = effect.Amount > 0;
                    int amount = Math.Abs(effect.Amount);
                    if (income)
                        resource.WeeklyProduction += amount;
                    else
                        resource.WeeklyConsumption += amount;

                    string name = string.IsNullOrWhiteSpace(ev.Name) ? "Event" : ev.Name.Trim();
                    if (!ev.UntilRemoved)
                        name += $" ({Math.Max(0, ev.WeeksRemaining)}w)";
                    resource.Sources.Add(new ResourceSource
                    {
                        SourceType = ResourceSourceType.Event,
                        SourceId = ev.Id,
                        SourceName = name,
                        Amount = amount,
                        IsProduction = income
                    });
                }
                ev.PendingWeeklyResources.Clear();
            }
        }

        private void RunOngoingEffects()
        {
            if (_currentStronghold?.ActiveEvents == null || _currentStronghold.ActiveEvents.Count == 0) return;
            foreach (var active in _currentStronghold.ActiveEvents.ToList())
            {
                if (active == null) continue;
                if (!active.UntilRemoved && active.WeeksRemaining <= 0) continue;
                if (active.Turn < 1)
                {
                    active.Turn = 1;
                    continue;
                }
                active.Turn++;
                active.OngoingEffects ??= new List<EventEffect>();
                if (active.OngoingEffects.Count == 0) continue;
                var clock = EventClock.At(active.Turn, active.UntilRemoved ? EventClock.UntilEnded : active.WeeksRemaining, finite: true);
                var resolved = EventResolver.ApplyOngoing(this, _currentStronghold, active, clock);
                if (resolved.PerceptionModifier != 0)
                {
                    active.PerceptionModifier = resolved.PerceptionModifier;
                    resolved.Lines.Add($"Perception {EventResolver.Signed(resolved.PerceptionModifier)} while this lasts.");
                }
                if (resolved.WeeklyResources.Count > 0)
                {
                    active.PendingWeeklyResources ??= new List<EventResourceEffect>();
                    foreach (var item in resolved.WeeklyResources)
                    {
                        active.PendingWeeklyResources.Add(new EventResourceEffect
                        {
                            ResourceType = item.ResourceType,
                            Amount = item.Amount
                        });
                        resolved.Lines.Add($"{item.ResourceType} {EventResolver.Signed(item.Amount)} this week.");
                    }
                }
                var lines = resolved.Lines
                    .Select(line => EventText.Present(line, resolved.Mentions, _currentStronghold, 0, null, null, clock))
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .ToList();
                if (lines.Count > 0)
                {
                    string name = string.IsNullOrWhiteSpace(active.Name) ? "Event" : active.Name;
                    AddJournal(JournalEntryType.Event, name, string.Join(Environment.NewLine, lines));
                }
                StartFollowUps(resolved.FollowUps, resolved.JoinedNames);
            }
        }

        private EventClock ClockFor(EventDefinition ev, bool untilRemoved)
        {
            var running = _currentStronghold.ActiveEvents?.LastOrDefault(item =>
                item != null && item.TemplateId == ev.Id && (item.UntilRemoved || item.WeeksRemaining > 0));
            if (running != null)
                return EventClock.At(
                    Math.Max(1, running.Turn),
                    running.UntilRemoved ? EventClock.UntilEnded : running.WeeksRemaining,
                    finite: true);
            return EventClock.At(1, untilRemoved ? EventClock.UntilEnded : ev.DurationWeeks, finite: true);
        }

        private static List<T> CopyRows<T>(List<T>? rows)
        {
            if (rows == null || rows.Count == 0) return new List<T>();
            string json = JsonSerializer.Serialize(rows, EventCatalogService.JsonOptions);
            return JsonSerializer.Deserialize<List<T>>(json, EventCatalogService.JsonOptions) ?? new List<T>();
        }

        private void TickStrongholdEvents()
        {
            _currentStronghold.ActiveEvents ??= new List<ActiveStrongholdEvent>();
            var expired = new List<ActiveStrongholdEvent>();
            foreach (var ev in _currentStronghold.ActiveEvents)
            {
                if (ev.SkipNextSickTick)
                    ev.SkipNextSickTick = false;
                else if (ev.SickPerWeek > 0)
                {
                    string sick = EventResolver.Infect(_currentStronghold, ev.SickPerWeek, "fall ill");
                    if (!string.IsNullOrEmpty(sick))
                        AddJournal(JournalEntryType.Event, ev.Name, sick);
                }
                if (ev.UntilRemoved) continue;
                ev.WeeksRemaining--;
                if (ev.WeeksRemaining <= 0)
                    expired.Add(ev);
            }

            foreach (var ev in expired)
            {
                _currentStronghold.ActiveEvents.Remove(ev);
                AddJournal(JournalEntryType.Event, $"{ev.Name} ended", $"{ev.Name} has ended.");
            }
        }
    }
} 