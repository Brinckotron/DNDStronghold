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
        public void NoteBuildingDamage(string buildingName, string sentence)
        {
            AddJournal(JournalEntryType.BuildingDamaged, buildingName, sentence);
        }

        public void DamageBuilding(string buildingId, int damageAmount)
        {
            var building = _currentStronghold?.Buildings.Find(b => b.Id == buildingId);
            if (building == null) return;

            var cancelled = building.Damage(damageAmount);
            if (cancelled != null)
                ClearTradeOccupancy(cancelled);
            TradeService.ReconcileOccupancy(_currentStronghold);
            OnGameStateChanged();
        }

        // Add a new building to the stronghold
        public bool AddBuildingAndDeductCosts(Building building, bool ignoreCosts = false)
        {
            var command = new AddBuildingCommand(this, building, ignoreCosts);
            if (command.CanExecute())
            {
                _commandInvoker.ExecuteCommand(command);
                return true;
            }
            return false;
        }

        // Internal method called by AddBuildingCommand
        internal void ExecuteAddBuildingAndDeductCosts(Building building, bool ignoreCosts = false)
        {
            building.ConstructionCostsWaived = ignoreCosts;
            if (!ignoreCosts)
            {
                foreach (var cost in building.ConstructionCost)
                {
                    var resource = _currentStronghold.Resources.Find(r => r.Type == cost.ResourceType);
                    if (resource != null)
                    {
                        resource.Amount -= cost.Amount;
                    }
                }
            }

            // Add the building
            _currentStronghold.Buildings.Add(building);
            
            // Add journal entry
            string title = string.IsNullOrWhiteSpace(building.Name) || building.Name == building.TypeName ?
                $"{building.TypeName} construction planned" :
                $"{building.Name} ({building.TypeName}) construction planned";
                
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.BuildingPlanned,
                title,
                ignoreCosts
                    ? "A new building has been added. Construction costs were waived."
                    : "A new building has been planned for construction. Resources have been allocated."
            ));
            
            OnGameStateChanged();
        }

        // Add a new NPC to the stronghold
        public void AddNPC(NPC npc)
        {
            var command = new AddNPCCommand(this, npc);
            _commandInvoker.ExecuteCommand(command);
        }

        // Internal method called by AddNPCCommand
        internal void ExecuteAddNPC(NPC npc)
        {
            _currentStronghold.NPCs.Add(npc);
            
            // Add journal entry
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.NPCRecruited,
                $"{npc.Name} Joined",
                $"{npc.Name}, a {npc.Type}, has joined the stronghold."
            ));
            
            OnGameStateChanged();
        }

        // Ensure Keep always has a Steward assigned
        public void EnsureKeepHasSteward()
        {
            var keep = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == "Keep");
            if (keep == null) return;
            
            // Check if Keep already has a Steward assigned
            var hasSteward = _currentStronghold.NPCs.Any(npc => 
                npc.Assignment.Type == AssignmentType.Building && 
                npc.Assignment.TargetId == keep.Id &&
                npc.Title == "Steward");
            
            if (!hasSteward)
            {
                // Find an available NPC to assign as Steward, or create one if none available
                var availableNpc = _currentStronghold.NPCs.FirstOrDefault(npc => 
                    npc.Assignment.Type == AssignmentType.Unassigned);
                
                if (availableNpc == null)
                {
                    // Create a new NPC to serve as Steward
                    availableNpc = new NPC(NPCType.Administrator)
                    {
                        Name = "Steward",
                        Title = "Steward"
                    };
                    TraitService.AssignRandomTraits(availableNpc);
                    availableNpc.GenerateBio();
                    _currentStronghold.NPCs.Add(availableNpc);
                }
                
                // Assign as Steward to the Keep
                availableNpc.Assignment = new NPCAssignment
                {
                    Type = AssignmentType.Building,
                    TargetId = keep.Id,
                    TargetName = keep.Name
                };
                availableNpc.Title = "Steward";
                
                // Ensure the Keep has at least one worker slot assigned
                if (!keep.AssignedWorkers.Contains(availableNpc.Id))
                {
                    keep.AssignedWorkers.Add(availableNpc.Id);
                }
                
                // Add journal entry
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    "Steward Assigned",
                    $"{availableNpc.Name} has been assigned as Steward of the Keep."
                ));
            }
        }

        // Assign workers to a building
        public void AssignWorkersToBuilding(string buildingId, List<string> npcIds)
        {
            var command = new AssignWorkersCommand(this, buildingId, npcIds);
            _commandInvoker.ExecuteCommand(command);
        }

        // Internal method called by AssignWorkersCommand
        internal void ExecuteAssignWorkersToBuilding(string buildingId, List<string> npcIds)
        {
            var building = _currentStronghold.Buildings.Find(b => b.Id == buildingId);
            if (building == null)
            {
                return;
            }
            
            SetWorkers(building, _currentStronghold.NPCs, npcIds);
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                $"Workers Assigned to {building.Name}",
                $"{building.AssignedWorkers.Count} workers have been assigned to {building.Name}."
            ));

            OnGameStateChanged();
        }

        internal static void SetWorkers(Building building, List<NPC> residents, List<string> npcIds)
        {
            string buildingId = building.Id;
            // First, unassign any regular workers currently assigned to this building (but not construction crew)
            // Special case: Don't unassign Stewards from the Keep
            foreach (var npc in residents)
            {
                if (npc.Assignment.Type == AssignmentType.Building && npc.Assignment.TargetId == buildingId && !building.DedicatedConstructionCrew.Contains(npc.Id))
                {
                    // Don't unassign Stewards from the Keep
                    if (building.TypeName == "Keep" && npc.Title == "Steward")
                    {
                        continue;
                    }
                    
                    npc.Assignment = new NPCAssignment
                    {
                        Type = AssignmentType.Unassigned,
                        TargetId = string.Empty,
                        TargetName = string.Empty
                    };
                }
            }
            
            // Clear the building's assigned workers list, but preserve Stewards for the Keep
            if (building.TypeName == "Keep")
            {
                // Keep only Stewards in the assigned workers list
                var stewardIds = residents
                    .Where(npc => npc.Assignment.Type == AssignmentType.Building && 
                                 npc.Assignment.TargetId == buildingId && 
                                 npc.Title == "Steward")
                    .Select(npc => npc.Id)
                    .ToList();
                building.AssignedWorkers = stewardIds;
            }
            else
            {
                building.AssignedWorkers.Clear();
            }
            
            // Assign the new workers
            foreach (var npcId in npcIds)
            {
                var npc = residents.Find(n => n.Id == npcId);
                if (npc != null)
                {
                    // Assign NPC to building
                    npc.Assignment = new NPCAssignment
                    {
                        Type = AssignmentType.Building,
                        TargetId = buildingId,
                        TargetName = building.Name
                    };
                    
                    // Add NPC to building's worker list
                    building.AssignedWorkers.Add(npcId);
                }
            }

            // Update construction progress
            building.UpdateConstructionProgress(residents);
        }

        // Assign construction crew to a building
        public void AssignConstructionCrewToBuilding(string buildingId, List<string> npcIds)
        {
            var command = new AssignConstructionCrewCommand(this, buildingId, npcIds);
            _commandInvoker.ExecuteCommand(command);
        }

        // Internal method called by AssignConstructionCrewCommand
        internal void ExecuteAssignConstructionCrewToBuilding(string buildingId, List<string> npcIds)
        {
            var building = _currentStronghold.Buildings.Find(b => b.Id == buildingId);
            if (building == null) return;
            
            SetCrew(building, _currentStronghold.NPCs, npcIds);
            // Add journal entry if crew was assigned
            if (building.DedicatedConstructionCrew.Count > 0)
            {
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    $"Construction Crew Assigned to {building.Name}",
                    $"{building.DedicatedConstructionCrew.Count} workers have been assigned to the dedicated construction crew for {building.Name}."
                ));
            }

            OnGameStateChanged();
        }

        internal static void SetCrew(Building building, List<NPC> residents, List<string> npcIds)
        {
            // Clear existing construction crew assignments from NPCs
            foreach (var npc in residents)
            {
                if (building.DedicatedConstructionCrew.Contains(npc.Id))
                {
                    npc.Assignment = new NPCAssignment
                    {
                        Type = AssignmentType.Unassigned,
                        TargetId = string.Empty,
                        TargetName = string.Empty
                    };
                }
            }
            
            // Assign new construction crew
            building.AssignConstructionCrew(npcIds);
            
            // Update NPC assignments
            foreach (var npcId in building.DedicatedConstructionCrew)
            {
                var npc = residents.Find(n => n.Id == npcId);
                if (npc != null)
                {
                    npc.Assignment = new NPCAssignment
                    {
                        Type = AssignmentType.Building,
                        TargetId = building.Id,
                        TargetName = building.Name + " (Construction Crew)"
                    };
                }
            }
            
            // Update construction progress
            building.UpdateConstructionProgress(residents);
        }

        // Clear construction crew from a building (automatically called when construction completes)
        public void ClearConstructionCrewFromBuilding(string buildingId)
        {
            var building = _currentStronghold.Buildings.Find(b => b.Id == buildingId);
            if (building == null) return;
            
            // Capture the construction crew list BEFORE clearing it
            var constructionCrewIds = new List<string>(building.DedicatedConstructionCrew);
            
            // Unassign construction crew NPCs using the captured list
            foreach (var npcId in constructionCrewIds)
            {
                var npc = _currentStronghold.NPCs.Find(n => n.Id == npcId);
                if (npc != null)
                {
                    npc.Assignment = new NPCAssignment
                    {
                        Type = AssignmentType.Unassigned,
                        TargetId = string.Empty,
                        TargetName = string.Empty
                    };
                }
            }
            
            building.ClearConstructionCrew();
            OnGameStateChanged();
        }

        // Cancel building construction and refund costs
        public bool CancelBuildingConstruction(string buildingId)
        {
            var building = _currentStronghold.Buildings.Find(b => b.Id == buildingId);
            if (building == null || building.ConstructionStatus != BuildingStatus.Planning)
            {
                return false;
            }
            
            // Refund construction costs — only what was actually paid
            if (!building.ConstructionCostsWaived)
            {
                foreach (var cost in building.ConstructionCost)
                {
                    var resource = _currentStronghold.Resources.Find(r => r.Type == cost.ResourceType);
                    if (resource != null)
                    {
                        resource.Amount += cost.Amount;
                    }
                }
            }

            // Add journal entry
            string title = string.IsNullOrWhiteSpace(building.Name) || building.Name == building.TypeName ?
                $"{building.TypeName} construction canceled" :
                $"{building.Name} ({building.TypeName}) construction canceled";

            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                title,
                building.ConstructionCostsWaived
                    ? "The planned construction has been canceled."
                    : "The planned construction has been canceled and resources have been refunded."
            ));
            
            // Remove the building
            _currentStronghold.Buildings.Remove(building);
            
            OnGameStateChanged();
            return true;
        }

        public void KillNpc(NPC npc)
        {
            if (npc == null || _currentStronghold == null) return;
            CombatService.UnassignNpc(_currentStronghold, npc);
            npc.IsAlive = false;
            npc.States.Clear();
            string name = npc.Name;
            _currentStronghold.NPCs.Remove(npc);
            _turnDepartures.Add(name);
            OnNPCDeath(name);
        }

        public void DepartNpcs(IEnumerable<string> ids, string reason)
        {
            if (_currentStronghold == null || ids == null) return;
            var leaving = new List<string>();
            foreach (var id in ids.Distinct())
            {
                var npc = _currentStronghold.NPCs.Find(n => n.Id == id && n.IsAlive);
                if (npc == null) continue;
                CombatService.UnassignNpc(_currentStronghold, npc);
                leaving.Add(npc.Name);
                _currentStronghold.NPCs.Remove(npc);
            }
            if (leaving.Count == 0) return;
            string why = string.IsNullOrWhiteSpace(reason) ? "They leave the stronghold." : reason.Trim();
            AddJournal(JournalEntryType.Event, "Departure",
                string.Join(", ", leaving) + " left. " + why);
            OnGameStateChanged();
        }

        // Public method to check if we can afford to build a building
        public bool CanAffordBuilding(string buildingTypeName)
        {
            var building = new Building(buildingTypeName);
            return HasEnoughResources(building.ConstructionCost);
        }

        // Start building repair
        public bool StartBuildingRepair(string buildingId)
        {
            var building = _currentStronghold.Buildings.Find(b => b.Id == buildingId);
            if (building == null || building.ConstructionStatus != BuildingStatus.Damaged)
                return false;

            // Start repair process
            if (building.StartRepair(_currentStronghold.Resources))
                {
            // Add journal entry
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                $"Started repairing {building.Name}",
                    $"Repairs have begun on {building.Name}. Expected completion in {building.ConstructionTimeRemaining} weeks."
            ));

            OnGameStateChanged();
            return true;
            }

            return false;
        }
    }
} 