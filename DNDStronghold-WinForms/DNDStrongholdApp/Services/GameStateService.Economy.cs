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
        /// <summary>
        /// Lay off workers to reduce gold payroll. Skips stewards and NPCs away on missions.
        /// </summary>
        public int UnassignWorkersForPayroll(IEnumerable<string> npcIds, bool notify = true)
        {
            var ids = npcIds?.Distinct().ToList() ?? new List<string>();
            if (ids.Count == 0) return 0;

            var laidOff = new List<string>();
            foreach (var npcId in ids)
            {
                var npc = _currentStronghold.NPCs.Find(n => n.Id == npcId);
                if (npc == null || !npc.IsAlive) continue;
                if (CombatService.IsAway(npc, _currentStronghold)) continue;
                if (string.Equals(npc.Title, "Steward", StringComparison.OrdinalIgnoreCase)
                    && npc.Assignment.Type == AssignmentType.Building)
                {
                    var keep = _currentStronghold.Buildings.Find(b => b.Id == npc.Assignment.TargetId);
                    if (keep != null && keep.TypeName == "Keep")
                        continue;
                }

                foreach (var building in _currentStronghold.Buildings)
                {
                    building.AssignedWorkers ??= new List<string>();
                    building.DedicatedConstructionCrew ??= new List<string>();
                    building.AssignedWorkers.Remove(npcId);
                    building.DedicatedConstructionCrew.Remove(npcId);
                    building.CurrentProject?.AssignedWorkers?.Remove(npcId);
                }

                npc.Assignment = new NPCAssignment
                {
                    Type = AssignmentType.Unassigned,
                    TargetId = string.Empty,
                    TargetName = string.Empty
                };
                laidOff.Add(npc.Name);
            }

            if (laidOff.Count > 0)
            {
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    "Payroll cuts",
                    $"Unassigned to afford upkeep: {string.Join(", ", laidOff)}."));
            }

            if (laidOff.Count > 0)
                StopProjectsWithNoWorkers();

            if (notify && laidOff.Count > 0)
                OnGameStateChanged();
            return laidOff.Count;
        }

        // Calculate NPC food consumption and add to resource tracking
        private void CalculateNPCFoodConsumption()
        {
            var foodResource = _currentStronghold.Resources.Find(r => r.Type == ResourceType.Food);
            if (foodResource != null)
            {
                int totalFoodConsumption = 0;
                foreach (var npc in _currentStronghold.NPCs)
                {
                    var foodUpkeep = npc.UpkeepCost.Find(c => c.ResourceType == ResourceType.Food);
                    if (foodUpkeep != null)
                    {
                        // Calculate actual food consumption based on rationing level
                        int actualConsumption = GetNPCActualFoodConsumption(npc, foodUpkeep.Amount);
                        totalFoodConsumption += actualConsumption;
                    }
                }
                
                if (totalFoodConsumption > 0)
                {
                    foodResource.WeeklyConsumption += totalFoodConsumption;
                    foodResource.Sources.Add(new ResourceSource
                    {
                        SourceType = ResourceSourceType.Manual,
                        SourceId = "NPCs",
                        SourceName = "Population",
                        Amount = totalFoodConsumption,
                        IsProduction = false
                    });
                }
            }
        }

        // Calculate actual food consumption for an NPC based on their hunger/rationing state
        private int GetNPCActualFoodConsumption(NPC npc, int baseFoodNeed)
        {
            return npc.RationLevel switch
            {
                RationLevel.Full => baseFoodNeed,      // Full rations = full consumption
                RationLevel.Half => (int)Math.Ceiling(baseFoodNeed / 2.0),  // Half rations = half consumption (rounded up)
                RationLevel.None => 0,                     // No rations = no consumption
                _ => baseFoodNeed
            };
        }

        // Process hunger progression based on rationing levels
        private void ProcessHungerProgression()
        {
            // Create a copy of the NPCs list to avoid "Collection was modified" exception
            // when NPCs abandon the stronghold during iteration
            var npcsToProcess = _currentStronghold.NPCs.ToList();
            
            foreach (var npc in npcsToProcess)
            {
                ProcessNPCHungerProgression(npc);
            }
        }

        private void ProcessNPCHungerProgression(NPC npc)
        {
            // Process hunger progression based on current ration level
            switch (npc.RationLevel)
            {
                case RationLevel.Full:
                    // Full rations: NPC becomes well-fed and resets starvation progress
                    if (npc.HungerState != HungerStatus.WellFed)
                    {
                        npc.HungerState = HungerStatus.WellFed;
                        
                        _currentStronghold.Journal.Add(new JournalEntry(
                            _currentStronghold.CurrentWeek,
                            _currentStronghold.YearsSinceFoundation,
                            JournalEntryType.Event,
                            "Food Situation Improved",
                            $"{npc.Name} is no longer hungry and has recovered."
                        ));
                    }
                    
                    // Always reset starvation progress when NPC has full rations
                    npc.StarvationProgress = 0;
                    break;
                    
                case RationLevel.Half:
                    // Half rations: NPC becomes/stays hungry, starvation progress +1
                    if (npc.HungerState == HungerStatus.WellFed)
                    {
                        npc.HungerState = HungerStatus.Hungry;
                        _currentStronghold.Journal.Add(new JournalEntry(
                            _currentStronghold.CurrentWeek,
                            _currentStronghold.YearsSinceFoundation,
                            JournalEntryType.Event,
                            "Hunger Begins",
                            $"{npc.Name} is now hungry due to reduced rations."
                        ));
                    }
                    
                    if (npc.HungerState == HungerStatus.Hungry)
                    {
                        npc.StarvationProgress += 1; // Slow progression on half rations
                    }
                    break;
                    
                case RationLevel.None:
                    // No rations: NPC becomes/stays hungry, starvation progress +2
                    if (npc.HungerState == HungerStatus.WellFed)
                    {
                        npc.HungerState = HungerStatus.Hungry;
                        _currentStronghold.Journal.Add(new JournalEntry(
                            _currentStronghold.CurrentWeek,
                            _currentStronghold.YearsSinceFoundation,
                            JournalEntryType.Event,
                            "Hunger Begins",
                            $"{npc.Name} is now hungry - no rations provided."
                        ));
                    }
                    
                    if (npc.HungerState == HungerStatus.Hungry)
                    {
                        npc.StarvationProgress += 2; // Fast progression on no rations
                        
                        // Check if NPC should become starving (StarvationProgress >= 4 and no rations)
                        if (npc.StarvationProgress >= 4)
                        {
                            npc.HungerState = HungerStatus.Starving;
                            
                            _currentStronghold.Journal.Add(new JournalEntry(
                                _currentStronghold.CurrentWeek,
                                _currentStronghold.YearsSinceFoundation,
                                JournalEntryType.Event,
                                "⚠️ Starvation Crisis",
                                $"{npc.Name} is now starving after starvation progress reached {npc.StarvationProgress}. They may abandon the stronghold!"
                            ));
                        }
                    }
                    break;
            }
            
            // Handle starving NPCs (check for abandonment)
            if (npc.HungerState == HungerStatus.Starving)
            {
                Random random = new Random();
                int baseAbandonmentChance = 10; // 10% base chance per week
                
                // TODO: Factor in morale system when implemented
                // For now, use base chance
                
                if (random.Next(100) < baseAbandonmentChance)
                {
                    // NPC abandons the stronghold
                    AbandonStronghold(npc);
                }
            }
        }

        private void AbandonStronghold(NPC npc)
        {
            foreach (var building in _currentStronghold.Buildings)
            {
                building.AssignedWorkers.Remove(npc.Id);
                building.DedicatedConstructionCrew.Remove(npc.Id);
                if (building.CurrentProject?.AssignedWorkers.Contains(npc.Id) ?? false)
                    building.CurrentProject.AssignedWorkers.Remove(npc.Id);
            }

            string name = npc.Name;
            _currentStronghold.NPCs.Remove(npc);
            _turnDepartures.Add(name);
            OnNPCAbandonment(name);
        }

        /// <summary>
        /// Updates the bankrupt flag from structural insolvency and, while bankrupt,
        /// causes one eligible NPC to abandon (in addition to hunger abandonments).
        /// </summary>
        private void ProcessBankruptcy()
        {
            bool insolvent = UpkeepService.IsStructurallyBankrupt(_currentStronghold);
            bool wasBankrupt = _currentStronghold.IsBankrupt;

            if (insolvent && !wasBankrupt)
            {
                _currentStronghold.IsBankrupt = true;
                int unavoidable = UpkeepService.GetUnavoidableGoldUpkeep(_currentStronghold);
                int available = UpkeepService.GetGoldAvailable(_currentStronghold);
                var entry = new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    "⚠️ Bankruptcy",
                    $"The stronghold can no longer cover unavoidable upkeep " +
                    $"({unavoidable} gold/week) with available gold ({available}: coffers + production). " +
                    $"While bankrupt, one inhabitant abandons each week.");
                entry.Importance = ImportanceLevel.High;
                _currentStronghold.Journal.Add(entry);
            }
            else if (!insolvent && wasBankrupt)
            {
                _currentStronghold.IsBankrupt = false;
                var entry = new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    "Bankruptcy Ended",
                    "Available gold again covers unavoidable Keep upkeep. The bankruptcy is lifted.");
                entry.Importance = ImportanceLevel.High;
                _currentStronghold.Journal.Add(entry);
            }

            if (!_currentStronghold.IsBankrupt)
                return;

            var candidate = PickBankruptcyAbandonmentCandidate();
            if (candidate == null)
                return;

            AbandonStronghold(candidate);
        }

        /// <summary>
        /// Clears bankruptcy immediately if coffers/production now cover unavoidable
        /// upkeep (e.g. after a DM gold injection). Does not enter bankruptcy or abandon.
        /// </summary>
        public bool TryClearBankruptcyFromCoffers()
        {
            if (_currentStronghold == null || !_currentStronghold.IsBankrupt)
                return false;
            if (UpkeepService.IsStructurallyBankrupt(_currentStronghold))
                return false;

            _currentStronghold.IsBankrupt = false;
            var entry = new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                "Bankruptcy Ended",
                "Available gold again covers unavoidable Keep upkeep. The bankruptcy is lifted.");
            entry.Importance = ImportanceLevel.High;
            _currentStronghold.Journal.Add(entry);
            OnGameStateChanged();
            return true;
        }

        private NPC? PickBankruptcyAbandonmentCandidate()
        {
            var eligible = _currentStronghold.NPCs
                .Where(n => n != null && n.IsAlive)
                .Where(n => !n.Hero)
                .Where(n => !CombatService.IsAway(n, _currentStronghold))
                .Where(n => !IsKeepSteward(n))
                .OrderByDescending(n =>
                    n.Assignment == null || n.Assignment.Type == AssignmentType.Unassigned ? 1 : 0)
                .ThenBy(n => UpkeepService.WorkerSalary(n))
                .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return eligible.Count == 0 ? null : eligible[0];
        }

        private bool IsKeepSteward(NPC npc)
        {
            if (!string.Equals(npc.Title, "Steward", StringComparison.OrdinalIgnoreCase))
                return false;
            var keep = _currentStronghold.Buildings.Find(b => b.TypeName == "Keep");
            if (keep == null) return false;
            return keep.AssignedWorkers != null && keep.AssignedWorkers.Contains(npc.Id);
        }

        public void AddStandingAdjustment(StandingAdjustment adjustment)
        {
            if (adjustment == null || adjustment.Amount <= 0) return;
            _currentStronghold.StandingAdjustments ??= new List<StandingAdjustment>();
            adjustment.Name = string.IsNullOrWhiteSpace(adjustment.Name) ? "Adjustment" : adjustment.Name.Trim();
            adjustment.DmNote = adjustment.DmNote?.Trim() ?? string.Empty;
            if (!adjustment.UntilRemoved)
                adjustment.WeeksRemaining = Math.Max(1, adjustment.WeeksRemaining);
            _currentStronghold.StandingAdjustments.Add(adjustment);
            AddJournal(JournalEntryType.ResourceChange, adjustment.Name, DescribeAdjustment(adjustment));
            OnGameStateChanged();
        }

        public void UpdateStandingAdjustment(StandingAdjustment edited)
        {
            if (edited == null) return;
            _currentStronghold.StandingAdjustments ??= new List<StandingAdjustment>();
            var stored = _currentStronghold.StandingAdjustments.Find(a => a.Id == edited.Id);
            if (stored == null) return;
            stored.Name = string.IsNullOrWhiteSpace(edited.Name) ? "Adjustment" : edited.Name.Trim();
            stored.ResourceType = edited.ResourceType;
            stored.IsIncome = edited.IsIncome;
            stored.Amount = Math.Max(1, edited.Amount);
            stored.UntilRemoved = edited.UntilRemoved;
            stored.WeeksRemaining = edited.UntilRemoved ? stored.WeeksRemaining : Math.Max(1, edited.WeeksRemaining);
            stored.DmNote = edited.DmNote?.Trim() ?? string.Empty;
            AddJournal(JournalEntryType.ResourceChange, stored.Name, DescribeAdjustment(stored));
            OnGameStateChanged();
        }

        public void RemoveStandingAdjustment(string id)
        {
            _currentStronghold.StandingAdjustments ??= new List<StandingAdjustment>();
            var stored = _currentStronghold.StandingAdjustments.Find(a => a.Id == id);
            if (stored == null) return;
            _currentStronghold.StandingAdjustments.Remove(stored);
            AddJournal(JournalEntryType.ResourceChange, stored.Name,
                $"{stored.Name} has ended. It will not be collected on the next week.");
            OnGameStateChanged();
        }

        private void ApplyStandingAdjustments()
        {
            _currentStronghold.StandingAdjustments ??= new List<StandingAdjustment>();
            foreach (var adj in _currentStronghold.StandingAdjustments)
            {
                if (adj.Amount <= 0) continue;
                if (!adj.UntilRemoved && adj.WeeksRemaining <= 0) continue;
                var resource = _currentStronghold.Resources.Find(r => r.Type == adj.ResourceType);
                if (resource == null) continue;

                string name = string.IsNullOrWhiteSpace(adj.Name) ? "Adjustment" : adj.Name.Trim();
                if (!adj.UntilRemoved)
                    name += $" ({Math.Max(0, adj.WeeksRemaining)}w)";

                if (adj.IsIncome)
                    resource.WeeklyProduction += adj.Amount;
                else
                    resource.WeeklyConsumption += adj.Amount;

                resource.Sources.Add(new ResourceSource
                {
                    SourceType = ResourceSourceType.Standing,
                    SourceId = adj.Id,
                    SourceName = name,
                    Amount = adj.Amount,
                    IsProduction = adj.IsIncome
                });
            }
        }

        private void TickStandingAdjustments()
        {
            _currentStronghold.StandingAdjustments ??= new List<StandingAdjustment>();
            var expired = new List<StandingAdjustment>();
            foreach (var adj in _currentStronghold.StandingAdjustments)
            {
                if (adj.UntilRemoved) continue;
                adj.WeeksRemaining--;
                if (adj.WeeksRemaining <= 0)
                    expired.Add(adj);
            }

            foreach (var adj in expired)
            {
                _currentStronghold.StandingAdjustments.Remove(adj);
                string name = string.IsNullOrWhiteSpace(adj.Name) ? "Adjustment" : adj.Name.Trim();
                AddJournal(JournalEntryType.ResourceChange, name, $"{name} has ended.");
            }
        }

        private static string DescribeAdjustment(StandingAdjustment adj)
        {
            string flow = adj.IsIncome ? "income" : "upkeep";
            string duration = adj.UntilRemoved
                ? "until removed"
                : $"for {adj.WeeksRemaining} week{(adj.WeeksRemaining == 1 ? "" : "s")}";
            return $"{adj.Name}: {adj.Amount} {adj.ResourceType} {flow} per week, {duration}.";
        }
    }
} 