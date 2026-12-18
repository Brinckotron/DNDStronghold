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
        // Load test stronghold data from JSON file
        public void LoadTestStrongholdData()
        {
            try
            {
                string[] possiblePaths = new[]
                {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "TestStrongholdData.json"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Data", "TestStrongholdData.json"),
                    Path.Combine(Directory.GetCurrentDirectory(), "..", "Data", "TestStrongholdData.json"),
                    Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "Data", "TestStrongholdData.json")
                };

                string jsonPath = possiblePaths.FirstOrDefault(File.Exists);
                
                if (string.IsNullOrEmpty(jsonPath))
                {
                    // Fallback to regular stronghold creation if test data file not found
                    CreateNewStronghold();
                    return;
                }

                string json = File.ReadAllText(jsonPath);
                
                // Configure JsonSerializer options for case-insensitive deserialization
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                
                var testData = JsonSerializer.Deserialize<TestStrongholdData>(json, options);
                
                if (testData == null)
                {
                    CreateNewStronghold();
                    return;
                }

                // Create stronghold with test data
                _currentStronghold = new Stronghold
                {
                    Name = testData.StrongholdName,
                    Location = testData.StrongholdLocation,
                    Reputation = testData.Reputation
                };

                // Clear default resources and add standard starting resources
                _currentStronghold.Resources.Clear();
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Gold, Amount = 500 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Food, Amount = 100 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Wood, Amount = 50 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Stone, Amount = 30 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Iron, Amount = 10 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Luxury, Amount = 5 });

                // Add buildings from test data
                foreach (var buildingData in testData.Buildings)
                {
                    if (Enum.TryParse<BuildingStatus>(buildingData.ConstructionStatus, out var constructionStatus))
                    {
                        var building = new Building(buildingData.Type)
                        {
                            Name = buildingData.Name,
                            ConstructionStatus = constructionStatus,
                            Level = buildingData.Level > 0 ? buildingData.Level : 1
                        };
                        _currentStronghold.Buildings.Add(building);
                    }
                }

                // Add NPCs from test data
                foreach (var npcData in testData.NPCs)
                {
                    if (Enum.TryParse<NPCType>(npcData.Type, out var npcType))
                    {
                        var npc = new NPC(npcType);
                        if (!string.IsNullOrWhiteSpace(npcData.Name))
                            npc.Name = npcData.Name.Trim();
                        if (!string.IsNullOrWhiteSpace(npcData.Title))
                            npc.Title = npcData.Title.Trim();
                        npc.Hero = npcData.Hero;
                        npc.Spellcaster = npcData.Spellcaster;
                        npc.MagicAssist = npcData.Spellcaster && npcData.MagicAssist;
                        ApplyTestNpcSkills(npc, npcData.Skills);
                        TraitService.AssignRandomTraits(npc);
                        // Generate a procedural bio for test NPCs
                        npc.GenerateBio();
                        _currentStronghold.NPCs.Add(npc);
                    }
                }

                // Apply assignments from test data
                foreach (var assignment in testData.Assignments)
                {
                    {
                        var building = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == assignment.BuildingType);
                        if (building != null)
                        {
                            var assignedCount = 0;
                            foreach (var npcTypeName in assignment.NpcTypes)
                            {
                                if (assignedCount >= assignment.MaxWorkers) break;
                                
                                if (Enum.TryParse<NPCType>(npcTypeName, out var npcType))
                                {
                                    var availableNpc = _currentStronghold.NPCs.FirstOrDefault(n => 
                                        n.Type == npcType && n.Assignment.Type == AssignmentType.Unassigned);
                                    
                                    if (availableNpc != null)
                                    {
                                        availableNpc.Assignment = new NPCAssignment
                                        {
                                            Type = AssignmentType.Building,
                                            TargetId = building.Id,
                                            TargetName = building.Name
                                        };
                                        building.AssignedWorkers.Add(availableNpc.Id);
                                        assignedCount++;
                                    }
                                }
                            }
                        }
                    }
                }

                // Always ensure a Keep exists (central building requirement)
                if (!_currentStronghold.Buildings.Any(b => b.TypeName == "Keep"))
                {
                    var keep = new Building("Keep")
                    {
                        Name = "Keep",
                        ConstructionStatus = BuildingStatus.Complete,
                        Level = 1
                    };
                    _currentStronghold.Buildings.Add(keep);
                }
                
                // Ensure the Keep has a Steward assigned
                EnsureKeepHasSteward();

                // Add initial journal entry
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.Event,
                    "Stronghold Founded",
                    $"The stronghold {_currentStronghold.Name} has been founded in {_currentStronghold.Location}."
                ));

                _currentStronghold.EnsureCombatDefaults();

                // Notify listeners that the game state has changed
                OnGameStateChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading test stronghold data: {ex.Message}\n\nFalling back to default stronghold creation.", 
                    "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                CreateNewStronghold();
            }
        }

        private static void ApplyTestNpcSkills(NPC npc, Dictionary<string, int> skills)
        {
            if (npc == null || skills == null || skills.Count == 0) return;
            npc.EnsureSkillsInitialized();
            foreach (var pair in skills)
            {
                var skill = npc.Skills.Find(s => s.Name == pair.Key);
                if (skill == null) continue;
                skill.Level = Math.Clamp(pair.Value, 0, 5);
                if (skill.Type == SkillType.Advanced && skill.Level > 0)
                    skill.IsLearned = true;
            }
            npc.UpdateUpkeepCosts();
        }

        /// <summary>
        /// Builds on the standard test stronghold: runs four silent turns so journal and
        /// weekly reports have history, then leaves construction, upgrade, trade, and
        /// project work in progress at week 4.
        /// </summary>
        private void ApplyPlaythroughWeek4Scenario()
        {
            if (_currentStronghold == null) return;

            BoostResource(ResourceType.Gold, 800);
            BoostResource(ResourceType.Food, 250);
            BoostResource(ResourceType.Wood, 120);
            BoostResource(ResourceType.Stone, 80);
            BoostResource(ResourceType.Iron, 40);
            BoostResource(ResourceType.Luxury, 15);
            _currentStronghold.CurrentMorale = 62;
            _currentStronghold.MoraleBaseline = 55;
            _currentStronghold.Reputation = Math.Max(_currentStronghold.Reputation, 15);

            AddPlaythroughJournal(
                JournalEntryType.Event,
                "Council convenes",
                "The steward calls a council. Expansion of the quarry and stronger watchtowers are approved for the coming weeks.");

            // Week 0 actions before the first turn
            StartWatchtowerUpgradeForPlaythrough();
            StartQuarryConstructionForPlaythrough(progressFraction: 0.15);
            StartSmithyCraftProjectForPlaythrough(timeRemaining: 3);
            HostTradeFairForPlaythrough();

            SimulateSilentTurn(); // → week 1
            AddPlaythroughJournal(
                JournalEntryType.Event,
                "Rationing review",
                "With the farm producing well, the steward keeps the garrison on full rations.");
            AddPlaythroughJournal(
                JournalEntryType.NPCAssigned,
                "Laborers to the quarry",
                "Two more laborers join the quarry crew to speed stone cutting.");

            SimulateSilentTurn(); // → week 2
            EstablishMillcreekRouteForPlaythrough();
            AddPlaythroughJournal(
                JournalEntryType.BuildingPlanned,
                "Stables planned",
                "Plans for a new stables are drawn up. Timber and coin are set aside for next season.");

            SimulateSilentTurn(); // → week 3
            var millcreek = _currentStronghold.TradeRoutes?.Find(r =>
                r.Name.Contains("Millcreek", StringComparison.OrdinalIgnoreCase));
            if (millcreek != null)
            {
                var demand = new TradeMarketEvent
                {
                    RouteId = millcreek.Id,
                    RouteName = millcreek.Name,
                    Kind = TradeMarketEventKind.DemandSpike,
                    ResourceType = ResourceType.Luxury,
                    WeeksRemaining = 4,
                    Notes = "Millcreek's market day is buzzing — luxury goods fetch a premium."
                };
                RecordTradeMarketEvent(demand, notify: false);
            }

            AddPlaythroughJournal(
                JournalEntryType.Event,
                "Morale lifts",
                "Word of the new trade opening and steady food stores lifts spirits across the stronghold.");
            _currentStronghold.CurrentMorale = Math.Clamp(_currentStronghold.CurrentMorale + 4, 0, 100);

            SimulateSilentTurn(); // → week 4

            // Leave a busy mid-game board regardless of how fast construction ticked
            SeedOngoingWorkAtWeek4();

            _suppressMoraleJournal = true;
            UpdateProductionAndConsumptionRates();
            _suppressMoraleJournal = false;
            // Avoid notifying during init — constructor already notifies after this returns via Load path.
            // LoadTestStrongholdData already called OnGameStateChanged before we ran; refresh once here.
            OnGameStateChanged();
        }

        private void SimulateSilentTurn()
        {
            BeginTurnJournalCapture();
            // No raids during silent playthrough — keep the board deterministic
            AdvanceWeek();
            AutoResolvePendingProjectsForPlaythrough();
        }

        private void AutoResolvePendingProjectsForPlaythrough()
        {
            foreach (var building in _currentStronghold.Buildings.ToList())
            {
                if (building.CurrentProject != null && building.CurrentProject.TimeRemaining <= 0)
                    FinishProject(building.Id, d20Total: 16, skipped: false, notify: false);
            }
        }

        private void SeedOngoingWorkAtWeek4()
        {
            // Quarry still under construction
            StartQuarryConstructionForPlaythrough(progressFraction: 0.45);

            // Watchtower mid-upgrade
            StartWatchtowerUpgradeForPlaythrough(progressFraction: 0.55);

            // Smithy craft job with time left
            StartSmithyCraftProjectForPlaythrough(timeRemaining: 2);

            // Merchant opening a second route
            StartEstablishTradeRouteForPlaythrough();

            // Stables planned / under construction with a peasant crew
            StartStablesConstructionForPlaythrough(progressFraction: 0.25);

            AddPlaythroughJournal(
                JournalEntryType.Event,
                "Busy week ahead",
                "The quarry, stables, watchtower upgrade, smithy commission, and a new trade embassy are all underway.");
        }

        private void StartWatchtowerUpgradeForPlaythrough(double progressFraction = 0.0)
        {
            var watchtower = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == "Watchtower");
            if (watchtower == null) return;

            if (watchtower.ConstructionStatus == BuildingStatus.Upgrading)
            {
                SetConstructionProgress(watchtower, progressFraction);
                return;
            }

            if (watchtower.ConstructionStatus != BuildingStatus.Complete || watchtower.Level >= watchtower.GetMaxLevel())
                return;

            if (watchtower.GetTotalAssignedWorkers() == 0)
            {
                var militia = FindUnassignedNpc(NPCType.Militia) ?? FindAssignedNpc(NPCType.Militia);
                if (militia != null)
                    AssignNpcToBuildingWorkers(watchtower, militia);
            }

            if (watchtower.StartUpgrade(_currentStronghold.Resources))
            {
                SetConstructionProgress(watchtower, progressFraction);
                AddPlaythroughJournal(
                    JournalEntryType.Event,
                    $"Upgrading {watchtower.Name}",
                    $"Work begins to raise {watchtower.Name} to level {watchtower.Level + 1}.");
            }
        }

        private void StartQuarryConstructionForPlaythrough(double progressFraction)
        {
            var quarry = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == "Quarry");
            if (quarry == null)
            {
                quarry = new Building("Quarry")
                {
                    Name = "Stone Quarry",
                    ConstructionStatus = BuildingStatus.UnderConstruction,
                    Level = 1
                };
                _currentStronghold.Buildings.Add(quarry);
                AddPlaythroughJournal(
                    JournalEntryType.BuildingPlanned,
                    "Stone Quarry construction planned",
                    "A quarry site is cleared on the eastern ridge. Laborers begin cutting the first blocks.");
            }

            EnsureBuildingUnderConstruction(quarry, progressFraction, NPCType.Laborer, 2);
        }

        private void StartStablesConstructionForPlaythrough(double progressFraction)
        {
            var stables = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == "Stables");
            if (stables == null)
            {
                stables = new Building("Stables")
                {
                    Name = "South Stables",
                    ConstructionStatus = BuildingStatus.UnderConstruction,
                    Level = 1
                };
                _currentStronghold.Buildings.Add(stables);
                AddPlaythroughJournal(
                    JournalEntryType.BuildingStart,
                    "South Stables under construction",
                    "Frames go up for a new stables south of the keep.");
            }

            EnsureBuildingUnderConstruction(stables, progressFraction, NPCType.Peasant, 2);
        }

        private void EnsureBuildingUnderConstruction(Building building, double progressFraction, NPCType preferredCrew, int crewCount)
        {
            building.ConstructionStatus = BuildingStatus.UnderConstruction;
            if (building.RequiredConstructionPoints <= 0)
                building.RequiredConstructionPoints = 80;

            // Clear old crew assignments on this building, then assign fresh workers
            foreach (var id in building.DedicatedConstructionCrew.ToList())
            {
                var npc = _currentStronghold.NPCs.Find(n => n.Id == id);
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
            building.DedicatedConstructionCrew.Clear();
            building.AssignedWorkers.Clear();

            var crew = new List<string>();
            for (int i = 0; i < crewCount; i++)
            {
                var worker = FindUnassignedNpc(preferredCrew)
                    ?? FindUnassignedNpc(NPCType.Laborer)
                    ?? FindUnassignedNpc(NPCType.Peasant);
                if (worker == null) break;
                worker.Assignment = new NPCAssignment
                {
                    Type = AssignmentType.Building,
                    TargetId = building.Id,
                    TargetName = building.Name + " (Construction Crew)"
                };
                crew.Add(worker.Id);
            }
            building.AssignConstructionCrew(crew);
            SetConstructionProgress(building, progressFraction);
            building.UpdateConstructionProgress(_currentStronghold.NPCs);
        }

        private void SetConstructionProgress(Building building, double progressFraction)
        {
            progressFraction = Math.Clamp(progressFraction, 0, 0.95);
            if (building.RequiredConstructionPoints <= 0)
                building.RequiredConstructionPoints = 50;
            building.CurrentConstructionPoints = (int)(building.RequiredConstructionPoints * progressFraction);
            building.ConstructionProgress = (int)(progressFraction * 100);
            building.UpdateConstructionProgress(_currentStronghold.NPCs);
        }

        private void StartSmithyCraftProjectForPlaythrough(int timeRemaining)
        {
            var smithy = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == "Smithy");
            if (smithy == null || smithy.ConstructionStatus != BuildingStatus.Complete)
                return;

            if (smithy.CurrentProject != null)
                smithy.CurrentProject = null;

            var artisan = _currentStronghold.NPCs.FirstOrDefault(n =>
                n.Type == NPCType.Artisan && smithy.AssignedWorkers.Contains(n.Id))
                ?? FindUnassignedNpc(NPCType.Artisan);
            if (artisan == null) return;

            if (!smithy.AssignedWorkers.Contains(artisan.Id))
                AssignNpcToBuildingWorkers(smithy, artisan);

            var project = new Project
            {
                Name = "Craft Equipment",
                Description = "Produce specialized equipment for the stronghold.",
                Duration = 3,
                TimeRemaining = Math.Max(1, timeRemaining),
                MinWorkers = 1,
                OutcomeType = ProjectOutcomeType.Table,
                RollMode = ProjectRollMode.None,
                SetupPrompts = new List<string> { "Workers", "Commission" },
                BonusSkills = new List<string> { "Smithing", "Crafting" },
                Commission = "Militia spears and shields",
                InitialCost = new List<ResourceCost>
                {
                    new ResourceCost { ResourceType = ResourceType.Iron, Amount = 5 },
                    new ResourceCost { ResourceType = ResourceType.Wood, Amount = 3 }
                },
                HasTicked = timeRemaining < 3
            };
            project.AssignedWorkers.Add(artisan.Id);
            project.DC = DifficultyTier.Medium.GetDC();

            // Deduct costs only when freshly starting
            if (timeRemaining >= 3)
            {
                if (!smithy.StartProject(project, _currentStronghold.Resources))
                    return;
                AddPlaythroughJournal(
                    JournalEntryType.Event,
                    "Craft Equipment commissioned",
                    "The Town Smithy takes a commission for militia spears and shields.");
            }
            else
            {
                smithy.CurrentProject = project;
            }
        }

        private void HostTradeFairForPlaythrough()
        {
            var office = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == "TradeOffice");
            if (office == null || office.ConstructionStatus != BuildingStatus.Complete)
                return;
            if (office.CurrentProject != null) return;

            var merchant = _currentStronghold.NPCs.FirstOrDefault(n =>
                n.Type == NPCType.Merchant && office.AssignedWorkers.Contains(n.Id))
                ?? FindUnassignedNpc(NPCType.Merchant);
            if (merchant == null) return;

            var project = new Project
            {
                Name = "Trade Fair",
                Description = "Host a week-long fair.",
                Duration = 1,
                TimeRemaining = 1,
                MinWorkers = 1,
                OutcomeType = ProjectOutcomeType.InApp,
                RollMode = ProjectRollMode.None,
                FairFocusResource = ResourceType.Food,
                SetupPrompts = new List<string> { "Workers", "Focus" },
                BonusSkills = new List<string> { "Trade", "Connections" },
                InitialCost = new List<ResourceCost>
                {
                    new ResourceCost { ResourceType = ResourceType.Gold, Amount = 10 },
                    new ResourceCost { ResourceType = ResourceType.Food, Amount = 5 }
                }
            };
            project.AssignedWorkers.Add(merchant.Id);

            if (office.StartProject(project, _currentStronghold.Resources))
            {
                AddPlaythroughJournal(
                    JournalEntryType.Event,
                    "Trade Fair begins",
                    "Banners go up outside the Trade Office. The fair focuses on food stalls this week.");
            }
        }

        private void EstablishMillcreekRouteForPlaythrough()
        {
            _currentStronghold.TradeRoutes ??= new List<TradeRoute>();
            if (_currentStronghold.TradeRoutes.Any(r =>
                r.Name.Contains("Millcreek", StringComparison.OrdinalIgnoreCase)))
                return;

            var dest = TradeDestinationService.GetInstance().GetById("millcreek")
                ?? TradeDestinationService.GetInstance().GetDestinations().FirstOrDefault();
            if (dest == null) return;

            var route = TradeService.CreateRoute(
                dest, ProjectResultTier.Success,
                _currentStronghold.CurrentWeek, _currentStronghold.YearsSinceFoundation);
            _currentStronghold.TradeRoutes.Add(route);

            AddPlaythroughJournal(
                JournalEntryType.TradeRouteEstablished,
                $"Trade route to {route.Name} established",
                $"Merchants return with signed terms. Distance: {route.DistanceWeeks} week(s). Demand: {string.Join(", ", route.CurrentDemand)}.");
        }

        private void StartEstablishTradeRouteForPlaythrough()
        {
            var office = _currentStronghold.Buildings.FirstOrDefault(b => b.TypeName == "TradeOffice");
            if (office == null || office.ConstructionStatus != BuildingStatus.Complete)
                return;

            office.CurrentProject = null;

            var merchant = _currentStronghold.NPCs.FirstOrDefault(n =>
                n.Type == NPCType.Merchant && office.AssignedWorkers.Contains(n.Id))
                ?? FindUnassignedNpc(NPCType.Merchant);
            if (merchant == null) return;

            var destinations = TradeDestinationService.GetInstance().GetDestinations();
            var dest = destinations.FirstOrDefault(d =>
                !string.Equals(d.Id, "millcreek", StringComparison.OrdinalIgnoreCase)
                && !TradeService.HasOpenRouteTo(_currentStronghold, d.Id))
                ?? destinations.FirstOrDefault(d => !TradeService.HasOpenRouteTo(_currentStronghold, d.Id));
            if (dest == null) return;

            var project = new Project
            {
                Name = "Establish Trade Route",
                Description = "Open a new destination for trade missions.",
                Duration = 2,
                TimeRemaining = 2,
                MinWorkers = 1,
                OutcomeType = ProjectOutcomeType.InApp,
                RollMode = ProjectRollMode.Required,
                Difficulty = DifficultyTier.Medium,
                DC = DifficultyTier.Medium.GetDC(),
                TradeDestinationId = dest.Id,
                SetupPrompts = new List<string> { "Workers", "Destination", "Difficulty" },
                BonusSkills = new List<string> { "Trade", "Connections" },
                InitialCost = new List<ResourceCost>
                {
                    new ResourceCost { ResourceType = ResourceType.Gold, Amount = 100 }
                },
                HasTicked = false
            };
            project.AssignedWorkers.Add(merchant.Id);

            if (office.StartProject(project, _currentStronghold.Resources))
            {
                AddPlaythroughJournal(
                    JournalEntryType.Event,
                    $"Embassy to {dest.Name}",
                    $"A merchant sets out to open trade with {dest.Name}. Terms will be settled when they return.");
            }
        }

        private void BoostResource(ResourceType type, int amount)
        {
            var resource = _currentStronghold.Resources.Find(r => r.Type == type);
            if (resource == null) return;
            resource.Amount += amount;
            if (type == ResourceType.Gold)
                _currentStronghold.Treasury = resource.Amount;
        }

        private void AddPlaythroughJournal(JournalEntryType type, string title, string description)
        {
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                type,
                title,
                description));
        }

        private NPC? FindUnassignedNpc(NPCType type)
        {
            return _currentStronghold.NPCs.FirstOrDefault(n =>
                n.Type == type && n.Assignment.Type == AssignmentType.Unassigned && n.IsAlive);
        }

        private NPC? FindAssignedNpc(NPCType type)
        {
            return _currentStronghold.NPCs.FirstOrDefault(n =>
                n.Type == type && n.Assignment.Type == AssignmentType.Building && n.IsAlive);
        }

        private void AssignNpcToBuildingWorkers(Building building, NPC npc)
        {
            // Unassign from previous building if needed
            foreach (var b in _currentStronghold.Buildings)
            {
                b.AssignedWorkers.Remove(npc.Id);
                b.DedicatedConstructionCrew.Remove(npc.Id);
            }

            npc.Assignment = new NPCAssignment
            {
                Type = AssignmentType.Building,
                TargetId = building.Id,
                TargetName = building.Name
            };
            if (!building.AssignedWorkers.Contains(npc.Id))
                building.AssignedWorkers.Add(npc.Id);
        }

        // Data classes for test stronghold JSON structure
        public class TestStrongholdData
        {
            public string StrongholdName { get; set; } = "New Stronghold";
            public string StrongholdLocation { get; set; } = "Unknown";
            public int Reputation { get; set; } = 0;
            public List<TestBuildingData> Buildings { get; set; } = new List<TestBuildingData>();
            public List<TestNPCData> NPCs { get; set; } = new List<TestNPCData>();
            public List<TestAssignmentData> Assignments { get; set; } = new List<TestAssignmentData>();
        }

        public class TestBuildingData
        {
            public string Type { get; set; } = "";
            public string Name { get; set; } = "";
            public string ConstructionStatus { get; set; } = "Complete";
            public int Level { get; set; } = 1;
        }

        public class TestNPCData
        {
            public string Type { get; set; } = "";
            public string Name { get; set; } = "";
            public string Title { get; set; } = "";
            public bool Hero { get; set; }
            public bool Spellcaster { get; set; }
            public bool MagicAssist { get; set; }
            public Dictionary<string, int> Skills { get; set; } = new Dictionary<string, int>();
        }

        public class TestAssignmentData
        {
            public string BuildingType { get; set; } = "";
            public List<string> NpcTypes { get; set; } = new List<string>();
            public int MaxWorkers { get; set; } = 0;
        }
    }
} 