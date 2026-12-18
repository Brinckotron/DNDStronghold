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
        /// Call before pre-turn raids so journal lines from the whole Next Turn
        /// (raid + AdvanceWeek) are attributed to the weekly report.
        /// </summary>
        public void BeginTurnJournalCapture()
        {
            if (_currentStronghold == null) return;
            _turnJournalStartIndex = _currentStronghold.Journal?.Count ?? 0;
            _turnTouchedJournalIds.Clear();
            _turnCompletions.Clear();
            _turnDepartures.Clear();
            _turnMoraleBefore = _currentStronghold.CurrentMorale;
            _turnPopulationBefore = _currentStronghold.NPCs.Count;
            _turnPreviousResources = new Dictionary<ResourceType, int>();
            foreach (var resource in _currentStronghold.Resources)
                _turnPreviousResources[resource.Type] = resource.Amount;
        }

        // Advance the game by one week
        public void AdvanceWeek()
        {
            var command = new AdvanceWeekCommand(this);
            _commandInvoker.ExecuteCommand(command);
        }

        // Internal method called by AdvanceWeekCommand
        internal void ExecuteAdvanceWeek()
        {
            if (_turnJournalStartIndex < 0)
            {
                _turnJournalStartIndex = _currentStronghold.Journal?.Count ?? 0;
                _turnTouchedJournalIds.Clear();
                _turnCompletions.Clear();
                _turnDepartures.Clear();
                _turnMoraleBefore = _currentStronghold.CurrentMorale;
                _turnPopulationBefore = _currentStronghold.NPCs.Count;
                _turnPreviousResources = new Dictionary<ResourceType, int>();
                foreach (var resource in _currentStronghold.Resources)
                    _turnPreviousResources[resource.Type] = resource.Amount;
            }

            Dictionary<ResourceType, int> previousResourceAmounts =
                _turnPreviousResources ?? new Dictionary<ResourceType, int>();
            if (previousResourceAmounts.Count == 0)
            {
                foreach (var resource in _currentStronghold.Resources)
                    previousResourceAmounts[resource.Type] = resource.Amount;
            }
            // Advance the week
            _currentStronghold.AdvanceWeek();

            // Refresh weekly magic pools. Raids are fought before AdvanceWeek, so a raid
            // spends the ending week's points and anything already spent is gone.
            foreach (var npc in _currentStronghold.NPCs)
            {
                npc.HealPointsUsed = 0;
                npc.SpellPointsUsed = 0;
            }

            // Award XP to building workers for skills
            foreach (var building in _currentStronghold.Buildings)
            {
                building.AwardWorkerSkillXP(_currentStronghold.NPCs);
            }

            // Process buildings
            ProcessConstructionAndRepairs();
            
            TradeService.ReconcileOccupancy(_currentStronghold);

            // Process building projects
            ProcessProjects();

            // Process missions
            ProcessMissions();

            // Background trade drift and notable market events
            ProcessTradeRoutes();

            // Weather, visitors, and disasters. Resource effects land before this week's production.
            // Morale from these events is applied after weekly drift, in ProcessWeeklyMorale.
            ProcessStrongholdEvents();
            
            // Process resources
            ProcessResources();

            // Freeze what this turn actually produced/spent before rates are refreshed for outlook
            var turnResourceFlows = _currentStronghold.Resources.ToDictionary(
                r => r.Type,
                r => (
                    Produced: r.WeeklyProduction,
                    Consumed: r.WeeklyConsumption,
                    Sources: r.Sources.Select(s => new ResourceChangeBreakdown
                    {
                        Source = s.IsProduction ? $"+ {s.SourceName}" : $"- {s.SourceName}",
                        Amount = s.IsProduction ? s.Amount : -s.Amount
                    }).ToList()
                ));
            
            // Process hunger progression after resource consumption
            ProcessHungerProgression();

            // Grave injuries may kill; any death uses the same morale penalty as raids
            ProcessHealthStates();

            // Bankruptcy: one additional abandonment per week while insolvent
            ProcessBankruptcy();

            // Deaths, injuries, and abandonments this week can empty a project after it was queued
            StopProjectsWithNoWorkers();
            
            // Process morale changes
            ProcessWeeklyMorale();

            // Refresh rates for next-week outlook without writing extra journal lines
            _suppressMoraleJournal = true;
            UpdateProductionAndConsumptionRates();
            _suppressMoraleJournal = false;
            
            // Generate weekly report
            GenerateWeeklyReport(previousResourceAmounts, turnResourceFlows);
            _turnJournalStartIndex = -1;
            _turnPreviousResources = null;
            
            // Notify listeners that the game state has changed
            OnGameStateChanged();
        }

        // Process construction and repairs
        private void ProcessConstructionAndRepairs()
        {
            foreach (var building in _currentStronghold.Buildings)
            {
                // Check if building in Planning state has workers assigned (regular workers or construction crew)
                if (building.ConstructionStatus == BuildingStatus.Planning && building.GetTotalAssignedWorkers() > 0)
                {
                    // Start construction if workers are assigned
                    if (building.StartConstruction())
                    {
                        // Calculate and apply first week's construction points
                        building.UpdateConstructionProgress(_currentStronghold.NPCs);
                        ApplyMagicAssist(building);
                        building.AdvanceConstruction();
                    }
                }
                // Update construction progress for buildings already under construction
                else if (building.ConstructionStatus == BuildingStatus.UnderConstruction)
                {
                    building.UpdateConstructionProgress(_currentStronghold.NPCs);
                    ApplyMagicAssist(building);
                    if (building.AdvanceConstruction())
                    {
                        ClearConstructionCrewFromBuilding(building.Id);
                        _turnCompletions.Add(new CompletedProject
                        {
                            Id = building.Id,
                            Name = building.Name,
                            Type = "Building Construction"
                        });
                    }
                }
                
                // Process repairs
                if (building.ConstructionStatus == BuildingStatus.Repairing)
                {
                    building.UpdateConstructionProgress(_currentStronghold.NPCs);
                    ApplyMagicAssist(building);
                    if (building.AdvanceRepair())
                    {
                        ClearConstructionCrewFromBuilding(building.Id);
                        _turnCompletions.Add(new CompletedProject
                        {
                            Id = building.Id,
                            Name = building.Name,
                            Type = "Building Repair"
                        });
                    }
                }
                
                // Process upgrades
                if (building.ConstructionStatus == BuildingStatus.Upgrading)
                {
                    building.UpdateConstructionProgress(_currentStronghold.NPCs);
                    ApplyMagicAssist(building);
                    if (building.AdvanceUpgrade())
                    {
                        ClearConstructionCrewFromBuilding(building.Id);
                        _turnCompletions.Add(new CompletedProject
                        {
                            Id = building.Id,
                            Name = building.Name,
                            Type = "Building Upgrade"
                        });
                    }
                }
            }
        }

        // Fold paid-for spellcaster boosts into this week's construction points. Called
        // after UpdateConstructionProgress (which zeroes the weekly total) and before the
        // matching Advance* call that banks it.
        private void ApplyMagicAssist(Building building)
        {
            if (building.PendingMagicAssist == null || building.PendingMagicAssist.Count == 0)
                return;

            int points = MagicService.ConsumeMagicAssist(building, _currentStronghold, out var voided);
            if (points > 0)
            {
                building.WeeklyConstructionPoints += points;
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    $"Magic assist at {building.Name}",
                    $"Spellcasters added {points} construction points to {building.Name} this week."
                ));
            }

            foreach (var name in voided)
            {
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    $"Magic assist wasted at {building.Name}",
                    $"{name} was no longer working on {building.Name}, so their magic assist was wasted."
                ));
            }
        }

        // Process missions (progress, completion, etc.)
        private void ProcessMissions()
        {
            List<Mission> completedMissions = new List<Mission>();
            
            foreach (var mission in _currentStronghold.ActiveMissions)
            {
                bool completed = mission.AdvanceProgress();
                
                if (completed)
                {
                    completedMissions.Add(mission);
                    
                    // Add journal entry for completed mission
                    _currentStronghold.Journal.Add(new JournalEntry(
                        _currentStronghold.CurrentWeek,
                        _currentStronghold.YearsSinceFoundation,
                        JournalEntryType.MissionComplete,
                        $"Mission {mission.Name} {mission.Status}",
                        $"The mission {mission.Name} has been {mission.Status.ToString().ToLower()}."
                    ));

                    _turnCompletions.Add(new CompletedProject
                    {
                        Id = mission.Id,
                        Name = mission.Name,
                        Type = $"Mission ({mission.Status})"
                    });
                    
                    // If mission was successful, add rewards
                    if (mission.Status == MissionStatus.Completed)
                    {
                        // Add resources
                        foreach (var reward in mission.Rewards.Resources)
                        {
                            var resource = _currentStronghold.Resources.Find(r => r.Type == reward.ResourceType);
                            if (resource != null)
                            {
                                resource.Amount += reward.Amount;
                            }
                        }
                        
                        // Add reputation
                        _currentStronghold.Reputation += mission.Rewards.ReputationGain;
                    }
                }
            }
            
            // Remove completed missions from active list
            foreach (var mission in completedMissions)
            {
                _currentStronghold.ActiveMissions.Remove(mission);
            }
        }

        // Process resources (production, consumption, etc.)
        private void ProcessResources()
        {
            var shuttered = UpkeepService.ListShutteredBuildings(_currentStronghold);

            // Recalculate rates with operable filter so this tick matches material affordability.
            _suppressMoraleJournal = true;
            UpdateProductionAndConsumptionRates();
            _suppressMoraleJournal = false;

            foreach (var building in shuttered)
            {
                string name = string.IsNullOrWhiteSpace(building.Name) ? building.TypeName : building.Name;
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    $"{name} idle",
                    $"{name} cannot operate: {UpkeepService.FormatMaterialGaps(building, _currentStronghold)}. " +
                    "No production or upkeep while shuttered."));
            }

            // Apply the weekly changes to all resources
            foreach (var resource in _currentStronghold.Resources)
            {
                resource.ApplyWeeklyChange();
                
                // Update treasury if it's gold
                if (resource.Type == ResourceType.Gold)
                {
                    _currentStronghold.Treasury = resource.Amount;
                }
            }

            TickStandingAdjustments();
        }

        // Generate weekly report
        private void GenerateWeeklyReport(
            Dictionary<ResourceType, int> previousResourceAmounts,
            Dictionary<ResourceType, (int Produced, int Consumed, List<ResourceChangeBreakdown> Sources)> turnResourceFlows)
        {
            _currentStronghold.WeeklyReports ??= new List<WeeklyReport>();

            WeeklyReport report = new WeeklyReport(_currentStronghold.CurrentWeek, _currentStronghold.YearsSinceFoundation)
            {
                Season = _currentStronghold.CurrentSeason,
                MoraleBefore = _turnMoraleBefore,
                MoraleAfter = _currentStronghold.CurrentMorale,
                PopulationBefore = _turnPopulationBefore,
                PopulationAfter = _currentStronghold.NPCs.Count,
                HungryAfter = _currentStronghold.NPCs.Count(n => n.HungerState == HungerStatus.Hungry),
                StarvingAfter = _currentStronghold.NPCs.Count(n => n.HungerState == HungerStatus.Starving),
                DepartedNpcNames = _turnDepartures.ToList(),
                CompletedProjects = _turnCompletions.ToList()
            };

            // Resource changes with production, consumption, and source breakdown from this turn
            foreach (var resource in _currentStronghold.Resources)
            {
                int previousAmount = previousResourceAmounts.ContainsKey(resource.Type)
                    ? previousResourceAmounts[resource.Type]
                    : 0;

                turnResourceFlows.TryGetValue(resource.Type, out var flow);

                var change = new ResourceChange
                {
                    ResourceType = resource.Type,
                    PreviousAmount = previousAmount,
                    CurrentAmount = resource.Amount,
                    Produced = flow.Produced,
                    Consumed = flow.Consumed,
                    Breakdown = flow.Sources ?? new List<ResourceChangeBreakdown>()
                };

                report.ResourceChanges.Add(change);

                // Outlook uses current (post-turn) rates
                int projected = Math.Max(0, resource.Amount + resource.WeeklyProduction - resource.WeeklyConsumption);
                report.SavedOutlook.Add(new ResourceOutlook
                {
                    ResourceType = resource.Type,
                    ProjectedAmount = projected,
                    WeeklyProduction = resource.WeeklyProduction,
                    WeeklyConsumption = resource.WeeklyConsumption
                });
            }

            // Gold income/expense summary from this turn's flows
            var goldChange = report.ResourceChanges.Find(c => c.ResourceType == ResourceType.Gold);
            if (goldChange != null)
            {
                report.IncomeExpenseSummary.TotalIncome = goldChange.Produced;
                report.IncomeExpenseSummary.TotalExpenses = goldChange.Consumed;
                foreach (var source in goldChange.Breakdown)
                {
                    report.IncomeExpenseSummary.Breakdown.Add(new IncomeExpenseBreakdown
                    {
                        Category = source.Source.TrimStart('+', '-', ' '),
                        Income = source.Amount > 0 ? source.Amount : 0,
                        Expenses = source.Amount < 0 ? -source.Amount : 0
                    });
                }
            }

            // Upcoming completions (including projects ready to resolve)
            foreach (var building in _currentStronghold.Buildings)
            {
                if (building.ConstructionStatus == BuildingStatus.UnderConstruction)
                {
                    report.UpcomingCompletions.Add(new UpcomingCompletion
                    {
                        Id = building.Id,
                        Name = building.Name,
                        Type = "Building Construction",
                        WeeksRemaining = building.ConstructionTimeRemaining
                    });
                }
                else if (building.ConstructionStatus == BuildingStatus.Repairing)
                {
                    report.UpcomingCompletions.Add(new UpcomingCompletion
                    {
                        Id = building.Id,
                        Name = building.Name,
                        Type = "Building Repair",
                        WeeksRemaining = building.ConstructionTimeRemaining
                    });
                }
                else if (building.ConstructionStatus == BuildingStatus.Upgrading)
                {
                    report.UpcomingCompletions.Add(new UpcomingCompletion
                    {
                        Id = building.Id,
                        Name = building.Name,
                        Type = "Building Upgrade",
                        WeeksRemaining = building.ConstructionTimeRemaining
                    });
                }

                if (building.CurrentProject != null)
                {
                    report.UpcomingCompletions.Add(new UpcomingCompletion
                    {
                        Id = building.CurrentProject.Id,
                        Name = $"{building.CurrentProject.Name} ({building.Name})",
                        Type = building.CurrentProject.TimeRemaining <= 0
                            ? "Project (ready to resolve)"
                            : "Project",
                        WeeksRemaining = building.CurrentProject.TimeRemaining
                    });
                }
            }

            foreach (var mission in _currentStronghold.ActiveMissions)
            {
                report.UpcomingCompletions.Add(new UpcomingCompletion
                {
                    Id = mission.Id,
                    Name = mission.Name,
                    Type = "Mission",
                    WeeksRemaining = mission.WeeksRemaining
                });
            }

            // New entries from this Next Turn, plus older entries that were updated during it.
            int start = Math.Max(0, _turnJournalStartIndex);
            for (int i = start; i < _currentStronghold.Journal.Count; i++)
            {
                string id = _currentStronghold.Journal[i].Id;
                if (!string.IsNullOrEmpty(id) && !report.TurnJournalEntryIds.Contains(id))
                    report.TurnJournalEntryIds.Add(id);
            }
            foreach (var id in _turnTouchedJournalIds)
            {
                if (!string.IsNullOrEmpty(id) && !report.TurnJournalEntryIds.Contains(id))
                    report.TurnJournalEntryIds.Add(id);
            }
            _turnTouchedJournalIds.Clear();

            _currentStronghold.WeeklyReports.Add(report);
            _currentStronghold.CurrentWeeklyReport = report;
        }

        // Update production and consumption calculations without applying changes
        private void UpdateProductionAndConsumptionRates()
        {
            var operable = UpkeepService.GetOperableBuildingIds(_currentStronghold);

            // Update building production and upkeep for all buildings
            foreach (var building in _currentStronghold.Buildings)
            {
                building.ActualUpkeep.Clear();
                building.ActualProduction.Clear();
                
                if (building.IsFunctional())
                {
                    bool staffed = building.AssignedWorkers != null && building.AssignedWorkers.Count > 0;
                    bool canOperate = staffed && operable.Contains(building.Id);

                    if (canOperate)
                    {
                        var assignedNPCs = building.AssignedWorkers
                            .Select(workerId => _currentStronghold.NPCs.Find(n => n.Id == workerId))
                            .Where(npc => npc != null)
                            .ToList();

                        var moraleStatus = GetMoraleStatus();
                        building.UpdateProduction(assignedNPCs, moraleStatus);
                        
                        if (!string.IsNullOrEmpty(building.LastMoraleJournalMessage))
                        {
                            if (!_suppressMoraleJournal)
                            {
                                _currentStronghold.Journal.Add(new JournalEntry(
                                    _currentStronghold.CurrentWeek,
                                    _currentStronghold.YearsSinceFoundation,
                                    JournalEntryType.Event,
                                    "Morale Production Effect",
                                    building.LastMoraleJournalMessage
                                ));
                            }

                            building.LastMoraleJournalMessage = null;
                        }

                        building.ActualUpkeep.AddRange(building.CalculateUpkeep(_currentStronghold.NPCs));
                    }
                    // Staffed but lacking material upkeep: leave production/upkeep empty (shuttered).
                }
                else
                {
                    // Construction / repair / upgrade salaries still apply.
                    building.ActualUpkeep.AddRange(building.CalculateUpkeep(_currentStronghold.NPCs));
                }
            }

            // Reset all resource rates
            foreach (var resource in _currentStronghold.Resources)
            {
                resource.WeeklyProduction = 0;
                resource.WeeklyConsumption = 0;
                resource.Sources.Clear();
            }

            // Aggregate building production and upkeep
            foreach (var building in _currentStronghold.Buildings)
            {
                if (building.IsFunctional())
                {
                    // Production
                    foreach (var prod in building.ActualProduction)
                    {
                        var resource = _currentStronghold.Resources.Find(r => r.Type == prod.ResourceType);
                        if (resource != null && prod.Amount > 0)
                        {
                            resource.WeeklyProduction += prod.Amount;
                            resource.Sources.Add(new ResourceSource
                            {
                                SourceType = ResourceSourceType.Building,
                                SourceId = building.Id,
                                SourceName = building.Name,
                                Amount = prod.Amount,
                                IsProduction = true
                            });
                        }
                    }
                    // Upkeep
                    foreach (var upkeep in building.ActualUpkeep)
                    {
                        var resource = _currentStronghold.Resources.Find(r => r.Type == upkeep.ResourceType);
                        if (resource != null && upkeep.Amount > 0)
                        {
                            resource.WeeklyConsumption += upkeep.Amount;
                            resource.Sources.Add(new ResourceSource
                            {
                                SourceType = ResourceSourceType.Building,
                                SourceId = building.Id,
                                SourceName = building.Name,
                                Amount = upkeep.Amount,
                                IsProduction = false
                            });
                        }
                    }
                }
                else
                {
                    foreach (var upkeep in building.ActualUpkeep)
                    {
                        var resource = _currentStronghold.Resources.Find(r => r.Type == upkeep.ResourceType);
                        if (resource != null && upkeep.Amount > 0)
                        {
                            resource.WeeklyConsumption += upkeep.Amount;
                            resource.Sources.Add(new ResourceSource
                            {
                                SourceType = ResourceSourceType.Building,
                                SourceId = building.Id,
                                SourceName = building.Name,
                                Amount = upkeep.Amount,
                                IsProduction = false
                            });
                        }
                    }
                }
            }

            // Calculate and add NPC food consumption
            CalculateNPCFoodConsumption();
            ApplyStandingAdjustments();
            ApplyActiveEventResources();
        }

        private void ProcessHealthStates()
        {
            foreach (var npc in _currentStronghold.NPCs.ToList())
            {
                if (!npc.IsAlive || npc.UpdateHealthState())
                    KillNpc(npc);
            }
        }
    }
} 