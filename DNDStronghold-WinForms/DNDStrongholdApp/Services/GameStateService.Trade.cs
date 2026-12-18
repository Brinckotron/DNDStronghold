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
        public void ReleaseTradeOccupancy(Project project) => ClearTradeOccupancy(project);

        private void ClearTradeOccupancy(Project project)
        {
            if (string.IsNullOrEmpty(project.TradeRouteId) || _currentStronghold.TradeRoutes == null) return;
            var route = _currentStronghold.TradeRoutes.Find(r => r.Id == project.TradeRouteId);
            if (route != null && route.ActiveMissionProjectId == project.Id)
                route.ActiveMissionProjectId = null;
        }

        private void ProcessTradeRoutes()
        {
            if (_currentStronghold == null) return;
            _currentStronghold.TradeRoutes ??= new List<TradeRoute>();
            _currentStronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();

            TradeService.ReconcileOccupancy(_currentStronghold);
            TradeService.DriftOpenRoutes(_currentStronghold);
            TradeService.TickSettlementStocks(_currentStronghold);
            TradeService.TickMarketEvents(_currentStronghold);
            if (!_currentStronghold.SuppressRandomMarketEvents)
            {
                var ev = TradeService.TryCreateMarketEvent(_currentStronghold);
                if (ev != null)
                    RecordTradeMarketEvent(ev, notify: false);
            }
        }

        public void RecordTradeMarketEvent(TradeMarketEvent ev, bool notify = true)
        {
            if (ev == null || _currentStronghold == null) return;
            _currentStronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
            if (!_currentStronghold.TradeMarketEvents.Contains(ev))
                _currentStronghold.TradeMarketEvents.Add(ev);

            var route = _currentStronghold.TradeRoutes?.Find(r => r.Id == ev.RouteId);
            if (route != null)
                TradeService.ApplyEventImmediateEffects(route, ev);

            string span = ev.UntilRemoved ? "until it ends" : $"for {ev.WeeksRemaining} weeks";
            string description = !string.IsNullOrWhiteSpace(ev.Notes)
                ? ev.Notes.Trim()
                : ev.Kind switch
                {
                    TradeMarketEventKind.DemandSpike =>
                        $"{ev.RouteName} will pay well for {ev.ResourceType} {span}.",
                    TradeMarketEventKind.Surplus =>
                        $"{ev.RouteName} has a surplus of {ev.ResourceType} {span}.",
                    TradeMarketEventKind.TradeCollapse =>
                        $"{ev.RouteName}'s rates have collapsed to failure-tier terms {span}.",
                    TradeMarketEventKind.Drought =>
                        $"{ev.RouteName} is in drought. Food stores and harvests are failing, and they will pay well for food {span}.",
                    TradeMarketEventKind.Bandits =>
                        $"Bandits plague the road to {ev.RouteName} {span}. Caravans are more likely to lose cargo.",
                    TradeMarketEventKind.GuildFavor =>
                        $"{ev.RouteName}'s merchant guild favors you. Rates are exceptional {span}.",
                    TradeMarketEventKind.Quarantine =>
                        $"{ev.RouteName} is under quarantine {span}. No new caravans can be sent.",
                    _ => ev.DefaultSummary
                };

            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.TradeMarketEvent,
                ev.Summary,
                description));

            if (notify)
                OnGameStateChanged();
        }

        public string CloseTradeRoute(string routeId)
        {
            var error = TradeService.CloseRoute(_currentStronghold, routeId);
            if (string.IsNullOrEmpty(error))
                OnGameStateChanged();
            return error;
        }

        public void SetSuppressRandomMarketEvents(bool suppress)
        {
            if (_currentStronghold.SuppressRandomMarketEvents == suppress) return;
            _currentStronghold.SuppressRandomMarketEvents = suppress;
            AddJournal(JournalEntryType.TradeMarketEvent,
                suppress ? "Market notices paused" : "Market notices resume",
                suppress
                    ? "Random market events will not occur. Events already posted still run."
                    : "Random market events can occur again.");
            OnGameStateChanged();
        }

        public void PostMarketEvent(TradeMarketEvent ev)
        {
            if (ev == null || _currentStronghold == null) return;
            _currentStronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
            if (ev.UntilRemoved)
                ev.WeeksRemaining = Math.Max(1, ev.WeeksRemaining);

            if (ev.Kind != TradeMarketEventKind.Notice)
            {
                if (TradeService.IsRouteWideEvent(ev.Kind))
                {
                    _currentStronghold.TradeMarketEvents.RemoveAll(e =>
                        e.RouteId == ev.RouteId && e.Kind == ev.Kind);
                }
                else if (ev.Kind == TradeMarketEventKind.DemandSpike || ev.Kind == TradeMarketEventKind.Surplus)
                {
                    _currentStronghold.TradeMarketEvents.RemoveAll(e =>
                        e.RouteId == ev.RouteId && e.Kind == ev.Kind && e.ResourceType == ev.ResourceType);
                }
            }

            RecordTradeMarketEvent(ev, notify: true);
        }

        public void UpdateMarketEvent(string id, int weeks, bool untilRemoved, string notes)
        {
            _currentStronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
            var ev = _currentStronghold.TradeMarketEvents.Find(e => e.Id == id);
            if (ev == null) return;
            ev.Notes = notes?.Trim() ?? string.Empty;
            if (untilRemoved)
            {
                ev.UntilRemoved = true;
                ev.WeeksRemaining = Math.Max(1, ev.WeeksRemaining);
            }
            else if (weeks <= 0)
            {
                EndMarketEvent(id);
                return;
            }
            else
            {
                ev.UntilRemoved = false;
                ev.WeeksRemaining = weeks;
            }

            OnGameStateChanged();
        }

        public void EndMarketEvent(string id)
        {
            _currentStronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
            var ev = _currentStronghold.TradeMarketEvents.Find(e => e.Id == id);
            if (ev == null) return;
            _currentStronghold.TradeMarketEvents.Remove(ev);
            AddJournal(JournalEntryType.TradeMarketEvent, "Market event ended",
                $"{ev.Summary} has ended.");
            OnGameStateChanged();
        }
    }
} 