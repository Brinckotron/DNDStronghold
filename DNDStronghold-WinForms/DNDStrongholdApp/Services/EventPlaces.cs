using System;
using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services
{
    /// <summary>Picks the settlement an event's story names, and decides which choices are on offer.</summary>
    public static class EventPlaces
    {
        public static bool HasMatch(Stronghold stronghold, SettlementPick pick) =>
            pick == SettlementPick.None || Pick(stronghold, pick) != null;

        public static TradeDestination? Pick(Stronghold stronghold, SettlementPick pick)
        {
            if (stronghold == null || pick == SettlementPick.None) return null;
            var all = TradeDestinationService.GetInstance().GetDestinations();
            IEnumerable<TradeDestination> matches = pick switch
            {
                SettlementPick.Village => all.Where(d => d.SettlementType == SettlementType.Village),
                SettlementPick.Town => all.Where(d => d.SettlementType == SettlementType.Town),
                SettlementPick.City => all.Where(d => d.SettlementType == SettlementType.City),
                SettlementPick.Fortress => all.Where(d => d.SettlementType == SettlementType.Castle),
                SettlementPick.LockedTownOrCity => all.Where(d =>
                    d.SettlementType is SettlementType.Town or SettlementType.City
                    && TradeService.ReputationBlocks(stronghold, d)
                    && !TradeService.HasOpenRouteTo(stronghold, d.Id)),
                _ => Enumerable.Empty<TradeDestination>()
            };
            var list = matches.ToList();
            if (list.Count == 0) return null;
            return list[Random.Shared.Next(list.Count)];
        }

        public static TradeDestination? Find(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return TradeDestinationService.GetInstance().GetById(id);
        }

        public static void Apply(EventMentions mentions, TradeDestination? place)
        {
            if (mentions == null) return;
            mentions.SettlementId = place?.Id ?? string.Empty;
            mentions.SettlementName = place?.Name ?? string.Empty;
            mentions.SettlementKind = place == null ? string.Empty : place.SettlementType.ToString();
        }

        public static EventMentions MentionsFor(TradeDestination? place)
        {
            var mentions = new EventMentions();
            Apply(mentions, place);
            return mentions;
        }

        public static bool ChoiceAvailable(Stronghold stronghold, EventChoice choice, int progress = 0, string? pendingId = null)
        {
            if (choice == null) return false;
            choice.Normalize();
            if (choice.Conditions != null && choice.Conditions.Count > 0)
            {
                if (stronghold == null) return false;
                ChanceCheck? check = null;
                EventMentions? mentions = null;
                if (!string.IsNullOrEmpty(pendingId))
                {
                    var pending = stronghold.PendingDecisions?.Find(p => p.Id == pendingId);
                    if (pending != null)
                    {
                        check = ChanceCheck.ForPending(pending, "c:" + choice.Id);
                        mentions = pending.Mentions;
                    }
                }
                return EventService.ConditionsPass(stronghold, choice.Conditions, check, progress, mentions);
            }
            if (string.IsNullOrWhiteSpace(choice.RequiresBuildingType)) return true;
            if (stronghold?.Buildings == null) return false;
            int level = Math.Max(1, choice.RequiresBuildingLevel);
            return stronghold.Buildings.Any(b =>
                EventService.BuildingStands(b)
                && string.Equals(b.TypeName, choice.RequiresBuildingType, StringComparison.OrdinalIgnoreCase)
                && b.Level >= level);
        }
    }
}
