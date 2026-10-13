using System;
using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Models
{
    public class Stronghold
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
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