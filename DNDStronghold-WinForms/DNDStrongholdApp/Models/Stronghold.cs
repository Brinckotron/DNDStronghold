using System;
using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Models
{
    /// <summary>A choice event the players have not answered yet.</summary>
    public class PendingStrongholdDecision
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string EventId { get; set; } = string.Empty;
        public string SettlementId { get; set; } = string.Empty;
        /// <summary>How many later weeks this has already waited. The week it appears is 0.</summary>
        public int WeeksWaiting { get; set; }
        /// <summary>Story progress for this waiting decision. Starts at 0. Choices and progress rules can change it.</summary>
        public int Progress { get; set; }
        /// <summary>The journal entry that announced this decision, so its label can change once it is answered.</summary>
        public string JournalEntryId { get; set; } = string.Empty;
        /// <summary>Progress already written into <see cref="JournalEntryId"/>.</summary>
        public int JournaledProgress { get; set; }
        /// <summary>Random-chance conditions already rolled for this waiting decision.</summary>
        public List<ConditionRoll> Rolls { get; set; } = new List<ConditionRoll>();
        /// <summary>True once the event's own effects have been applied, before the story is shown.</summary>
        public bool EffectsApplied { get; set; }
        /// <summary>Buildings, people, and the place named when those effects ran.</summary>
        public EventMentions Mentions { get; set; } = new EventMentions();
    }

    /// <summary>A random-chance condition's first roll, kept so later checks do not roll again.</summary>
    public class ConditionRoll
    {
        public string Key { get; set; } = string.Empty;
        public bool Passed { get; set; }
    }

    public class Stronghold
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        // Saves made before versioning deserialize this as 0.
        public int SaveVersion { get; set; } = 0;
        public string Name { get; set; } = "New Stronghold";
        public string Location { get; set; } = "Unknown";
        public int Level { get; set; } = 1;
        public int Reputation { get; set; } = 0;
        public int CurrentWeek { get; set; } = 0;
        public int YearsSinceFoundation { get; set; } = 0;
        public Season CurrentSeason { get; set; } = Season.Spring;
        public List<string> Owners { get; set; } = new List<string>();
        public int Treasury { get; set; } = 500; // Starting gold
        public List<Building> Buildings { get; set; } = new List<Building>();
        public List<NPC> NPCs { get; set; } = new List<NPC>();
        public List<Resource> Resources { get; set; } = new List<Resource>();
        public List<JournalEntry> Journal { get; set; } = new List<JournalEntry>();
        public List<Mission> ActiveMissions { get; set; } = new List<Mission>();
        public List<Mission> AvailableMissions { get; set; } = new List<Mission>();
        public List<TradeRoute> TradeRoutes { get; set; } = new List<TradeRoute>();
        public List<TradeMarketEvent> TradeMarketEvents { get; set; } = new List<TradeMarketEvent>();
        public List<EnemyFaction> EnemyFactions { get; set; } = new List<EnemyFaction>();
        // Null means every catalog building is offered. Once the DM saves a selection, only these types can be raised.
        public List<string>? AvailableBuildingTypes { get; set; }
        public List<WeeklyReport> WeeklyReports { get; set; } = new List<WeeklyReport>();
        public WeeklyReport? CurrentWeeklyReport { get; set; } = null;

        // A type the DM has not switched off. The Keep is always offered. A null list is an older save: everything is offered.
        public bool OffersBuildingType(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName)) return false;
            if (BuildingTypeService.GetInstance().IsCentralBuilding(typeName)) return true;
            if (AvailableBuildingTypes == null) return true;
            return AvailableBuildingTypes.Any(t => string.Equals(t, typeName, StringComparison.OrdinalIgnoreCase));
        }

        // Keep level that already stands. An upgrade in progress still counts as the level it has reached.
        public int EstablishedKeepLevel()
        {
            var keep = Buildings?.FirstOrDefault(b => string.Equals(b.TypeName, "Keep", StringComparison.OrdinalIgnoreCase));
            if (keep == null) return 0;
            if (keep.ConstructionStatus == BuildingStatus.Planning
                || keep.ConstructionStatus == BuildingStatus.UnderConstruction)
                return 0;
            return Math.Max(1, keep.Level);
        }

        public bool KeepAllows(string typeName)
        {
            int required = BuildingTypeService.GetInstance().RequiredKeepLevel(typeName);
            return EstablishedKeepLevel() >= required;
        }

        public void EnsureCombatDefaults()
        {
            EnemyFactions ??= new List<EnemyFaction>();
            if (EnemyFactions.Count == 0)
                EnemyFactions.Add(EnemyFaction.CreateBandits());
            foreach (var faction in EnemyFactions)
                faction.Normalize();

            WeeklyReports ??= new List<WeeklyReport>();
            Journal ??= new List<JournalEntry>();
            StandingAdjustments ??= new List<StandingAdjustment>();
            TemporaryMoraleEffects ??= new List<TemporaryMoraleEffect>();
            TradeRoutes ??= new List<TradeRoute>();
            TradeMarketEvents ??= new List<TradeMarketEvent>();
            ActiveEvents ??= new List<ActiveStrongholdEvent>();
            foreach (var ev in ActiveEvents)
            {
                ev.WeeklyResources ??= new List<EventResourceEffect>();
                ev.OngoingEffects ??= new List<EventEffect>();
                ev.OngoingGroups ??= new List<EventEffectGroup>();
                ev.PendingWeeklyResources ??= new List<EventResourceEffect>();
            }
            WaivedDestinationIds ??= new List<string>();
            StoryTags = StoryTag.NormalizeList(StoryTags);
            ConditionRolls ??= new List<ConditionRoll>();
            ConditionRolls.RemoveAll(roll => roll == null || string.IsNullOrWhiteSpace(roll.Key));
            PendingSettlementId ??= string.Empty;
            SyncPendingDecisions(importLegacy: true);
            if (CurrentWeeklyReport == null && WeeklyReports.Count > 0)
                CurrentWeeklyReport = WeeklyReports[WeeklyReports.Count - 1];
            else if (CurrentWeeklyReport != null
                     && WeeklyReports.Count == 0)
                WeeklyReports.Add(CurrentWeeklyReport);
        }
        
        // Morale System
        public int CurrentMorale { get; set; } = 50; // Current morale level (0-100)
        public int MoraleBaseline { get; set; } = 50; // Resting point for morale (0-100)
        public List<TemporaryMoraleEffect> TemporaryMoraleEffects { get; set; } = new List<TemporaryMoraleEffect>();
        /// <summary>
        /// 0 = morale drifts each week. Positive = weeks of drift still paused. -1 = paused until the DM releases it.
        /// Deaths, raids, feasts, and the immediate morale of a stronghold event still move morale while it is held.
        /// </summary>
        public int MoraleHoldWeeks { get; set; }
        /// <summary>DM-authored weekly income and upkeep.</summary>
        public List<StandingAdjustment> StandingAdjustments { get; set; } = new List<StandingAdjustment>();
        /// <summary>When true, the weekly roll does not invent new market events.</summary>
        public bool SuppressRandomMarketEvents { get; set; }
        /// <summary>Weather, visitors, and disasters still running. One-shots are not kept here.</summary>
        public List<ActiveStrongholdEvent> ActiveEvents { get; set; } = new List<ActiveStrongholdEvent>();
        /// <summary>When true, the weekly event roll does not start a new event.</summary>
        public bool SuppressRandomStrongholdEvents { get; set; }
        /// <summary>An event waiting for a choice. Empty when nothing is waiting. Kept in step with the first item of <see cref="PendingDecisions"/>.</summary>
        public string PendingEventId { get; set; } = string.Empty;
        /// <summary>The settlement named by the first waiting event, so the story does not change its mind.</summary>
        public string PendingSettlementId { get; set; } = string.Empty;
        /// <summary>Choice events waiting on the players, oldest prompt last.</summary>
        public List<PendingStrongholdDecision> PendingDecisions { get; set; } = new List<PendingStrongholdDecision>();

        /// <summary>Mirrors the pending list onto the old single-id fields. An older save is copied in only when <paramref name="importLegacy"/> is set.</summary>
        public void SyncPendingDecisions(bool importLegacy = false)
        {
            PendingDecisions ??= new List<PendingStrongholdDecision>();
            PendingDecisions.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.EventId));
            foreach (var pending in PendingDecisions)
            {
                if (string.IsNullOrWhiteSpace(pending.Id))
                    pending.Id = Guid.NewGuid().ToString();
                pending.EventId = pending.EventId.Trim();
                pending.SettlementId ??= string.Empty;
                pending.JournalEntryId ??= string.Empty;
                pending.WeeksWaiting = Math.Max(0, pending.WeeksWaiting);
                pending.Progress = Math.Max(0, pending.Progress);
                pending.Rolls ??= new List<ConditionRoll>();
                pending.Rolls.RemoveAll(roll => roll == null || string.IsNullOrWhiteSpace(roll.Key));
                pending.Mentions ??= new EventMentions();
            }
            if (importLegacy && PendingDecisions.Count == 0 && !string.IsNullOrEmpty(PendingEventId))
            {
                PendingDecisions.Add(new PendingStrongholdDecision
                {
                    EventId = PendingEventId,
                    SettlementId = PendingSettlementId ?? string.Empty
                });
            }
            var first = PendingDecisions.FirstOrDefault();
            PendingEventId = first?.EventId ?? string.Empty;
            PendingSettlementId = first?.SettlementId ?? string.Empty;
        }
        /// <summary>Destinations the hold may trade with even though reputation is still too low.</summary>
        public List<string> WaivedDestinationIds { get; set; } = new List<string>();
        /// <summary>Marks left by events. Other events can require them or refuse to happen while one is set.</summary>
        public List<string> StoryTags { get; set; } = new List<string>();
        /// <summary>Random-chance results for events considered this week. A later week rolls again.</summary>
        public List<ConditionRoll> ConditionRolls { get; set; } = new List<ConditionRoll>();

        /// <summary>
        /// True when available gold cannot cover unavoidable upkeep (Keep + Steward)
        /// after all cuttable workers are gone. While set, one NPC abandons each week.
        /// Filling the coffers (e.g. DM resource adjust) can clear this.
        /// </summary>
        public bool IsBankrupt { get; set; } = false;

        // Constructor
        public Stronghold()
        {
            // Initialize starting resources
            Resources.Add(new Resource { Type = ResourceType.Gold, Amount = Treasury });
            Resources.Add(new Resource { Type = ResourceType.Food, Amount = 100 });
            Resources.Add(new Resource { Type = ResourceType.Wood, Amount = 50 });
            Resources.Add(new Resource { Type = ResourceType.Stone, Amount = 30 });
            Resources.Add(new Resource { Type = ResourceType.Iron, Amount = 10 });
            Resources.Add(new Resource { Type = ResourceType.Luxury, Amount = 5 });
        }

        // Methods for stronghold management will be added here
        public void AdvanceWeek()
        {
            // Logic for advancing time will be implemented here
            CurrentWeek++;
            
            // Change season every 13 weeks (approximately)
            if (CurrentWeek % 13 == 0)
            {
                CurrentSeason = (Season)(((int)CurrentSeason + 1) % 4);
                
                // If it's spring again, increment year
                if (CurrentSeason == Season.Spring)
                {
                    YearsSinceFoundation++;
                }
            }
            
            // Additional logic for resource production, building progress, etc. will be added
        }
    }

    public enum Season
    {
        Spring,
        Summer,
        Fall,
        Winter
    }
} 