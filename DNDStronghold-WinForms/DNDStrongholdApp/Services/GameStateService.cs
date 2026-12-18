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
        private Stronghold _currentStronghold;

        // Event raised when the game state changes
        public event EventHandler GameStateChanged;

        // Singleton instance
        private static readonly object _lock = new object();

        private static GameStateService _instance;

        // Command invoker for managing operations
        private readonly CommandInvoker _commandInvoker = new CommandInvoker();

        // DM Mode flag
        private bool _dmMode = false;

        private readonly List<(string BuildingId, string ProjectId)> _pendingProjectCompletions = new();

        private int _turnJournalStartIndex = -1;

        private readonly List<string> _turnTouchedJournalIds = new List<string>();

        private readonly List<CompletedProject> _turnCompletions = new();

        private readonly List<string> _turnDepartures = new();

        private int _turnMoraleBefore;

        private int _turnPopulationBefore;

        private bool _suppressMoraleJournal;

        private bool _deferEventMorale;

        private readonly List<int> _deferredEventMorale = new();

        private bool _weeklyDrawReady;

        private List<EventDefinition> _weeklyEvents = new();

        private Dictionary<ResourceType, int> _turnPreviousResources;

        public bool DMMode
        {
            get => _dmMode;
            set
            {
                if (_dmMode != value)
                {
                    _dmMode = value;
                    OnGameStateChanged();
                }
            }
        }

        /// <summary>When false, a table roll uses the middle of the die instead of asking for the face.</summary>
        public bool AskTableRolls { get; set; } = true;

        public AskedRoll AskTableRoll(Stronghold stronghold, TableRollSpec spec, EventClock clock = default)
        {
            spec ??= new TableRollSpec();
            spec.Prepare();
            if (!AskTableRolls)
            {
                var check = TableRollMath.BonusCheck(stronghold, spec);
                var lines = TableRollMath.Breakdown(stronghold, spec, check, clock);
                int face = spec.Sides == 100 ? 50 : 10;
                return new AskedRoll(spec, TableRollMath.Make(spec, face, lines.Sum(line => line.Amount)), lines);
            }
            return TableRollDialog.Ask(stronghold, spec, clock);
        }

        public static GameStateService GetInstance()
        {
            if (_instance == null)
            {
                lock (_lock)
                {
                    if (_instance == null)
                    {
                        _instance = new GameStateService();
                    }
                }
            }
            return _instance;
        }

        // Private constructor for singleton
        private GameStateService()
        {
            try
            {
                if (Program.DebugMode)
                    MessageBox.Show("Starting GameStateService initialization...", "Debug");
                
                // Initialize with test data if TestMode is enabled, otherwise create new stronghold
                if (Program.TestMode)
                {
                    LoadTestStrongholdData();
                    if (Program.PlaythroughMode)
                        ApplyPlaythroughWeek4Scenario();
                }
                else
                {
                    CreateNewStronghold();
                }
                
                if (Program.DebugMode)
                    MessageBox.Show("GameStateService initialization complete.", "Debug");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error in GameStateService initialization: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}", 
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                throw;
            }
        }

        // Get current stronghold
        public Stronghold GetCurrentStronghold()
        {
            return _currentStronghold;
        }

        // Get command invoker for undo/redo operations
        public CommandInvoker GetCommandInvoker()
        {
            return _commandInvoker;
        }

        // Create a new stronghold
        public void CreateNewStronghold(
            string name = "New Stronghold", 
            string location = "Unknown",
            List<Building>? initialBuildings = null,
            List<NPC>? initialNPCs = null,
            Dictionary<ResourceType, int>? initialResources = null)
        {
            _currentStronghold = new Stronghold
            {
                Name = name,
                Location = location
            };
            
            // Clear default resources
            _currentStronghold.Resources.Clear();
            
            // Add resources based on initialResources or defaults
            if (initialResources != null)
            {
                foreach (var resource in initialResources)
                {
                    _currentStronghold.Resources.Add(new Resource 
                    { 
                        Type = resource.Key, 
                        Amount = resource.Value 
                    });
                }
                
                // Set treasury to match gold resource if provided
                if (initialResources.ContainsKey(ResourceType.Gold))
                {
                    _currentStronghold.Treasury = initialResources[ResourceType.Gold];
                }
            }
            else
            {
                // Add default resources with 0 amounts
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Gold, Amount = 0 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Food, Amount = 0 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Wood, Amount = 0 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Stone, Amount = 0 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Iron, Amount = 0 });
                _currentStronghold.Resources.Add(new Resource { Type = ResourceType.Luxury, Amount = 0 });
                
                // Set treasury to 0 as well
                _currentStronghold.Treasury = 0;
            }
            
            // Add buildings if provided
            if (initialBuildings != null && initialBuildings.Count > 0)
            {
                _currentStronghold.Buildings.AddRange(initialBuildings);
            }
            
            // Always add a Keep as the central building for any stronghold
            var keep = new Building("Keep")
            {
                Name = "Keep",
                ConstructionStatus = BuildingStatus.Complete,
                Level = 1
            };
            _currentStronghold.Buildings.Add(keep);
            
            // Ensure the Keep has a Steward assigned
            EnsureKeepHasSteward();
            
            // Add NPCs if provided
            if (initialNPCs != null && initialNPCs.Count > 0)
            {
                _currentStronghold.NPCs.AddRange(initialNPCs);
            }
            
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

        private static List<ResourceCost> CopyCosts(List<ResourceCost>? costs)
        {
            if (costs == null) return new List<ResourceCost>();
            return costs
                .Select(c => new ResourceCost { ResourceType = c.ResourceType, Amount = c.Amount })
                .ToList();
        }

        private void GrantResources(List<ResourceCost> grants)
        {
            if (grants == null) return;
            foreach (var grant in grants)
            {
                var resource = _currentStronghold.Resources.Find(r => r.Type == grant.ResourceType);
                if (resource == null) continue;
                resource.Amount += grant.Amount;
                if (grant.ResourceType == ResourceType.Gold)
                    _currentStronghold.Treasury = resource.Amount;
            }
        }

        /// <summary>DM tool: append a freeform journal entry for the current week.</summary>
        public JournalEntry AddCustomJournalEntry(
            string title,
            string description,
            ImportanceLevel importance = ImportanceLevel.Medium)
        {
            if (_currentStronghold == null)
                throw new InvalidOperationException("No stronghold loaded.");

            var entry = new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                string.IsNullOrWhiteSpace(title) ? "Note" : title.Trim(),
                description?.Trim() ?? "");
            entry.Importance = importance;
            _currentStronghold.Journal.Add(entry);
            OnGameStateChanged();
            return entry;
        }

        private JournalEntry AppendToEventJournal(string? entryId, string title, string addition, string? pendingId)
        {
            addition = addition?.Trim() ?? string.Empty;
            var entry = string.IsNullOrEmpty(entryId) ? null : _currentStronghold.Journal?.Find(j => j.Id == entryId);
            if (entry == null)
            {
                entry = AddJournal(JournalEntryType.Event, title, addition);
                if (!string.IsNullOrEmpty(pendingId))
                    entry.AddRelatedEntity(EntityType.PendingDecision, pendingId);
                return entry;
            }
            if (!string.IsNullOrWhiteSpace(title))
                entry.Title = title;
            if (string.IsNullOrEmpty(addition))
                return entry;
            if (entry.Description != null && entry.Description.TrimEnd().EndsWith(addition))
                return entry;
            int week = _currentStronghold.CurrentWeek;
            int year = _currentStronghold.YearsSinceFoundation;
            string gap = Environment.NewLine + Environment.NewLine;
            bool sameTurn = entry.Week == week && entry.Year == year;
            if (!sameTurn)
            {
                string older = entry.Description?.Trim() ?? string.Empty;
                if (!older.StartsWith("Week "))
                    older = $"Week {entry.Week}, Year {entry.Year}{Environment.NewLine}{older}".Trim();
                string dated = $"Week {week}, Year {year}{Environment.NewLine}{addition}";
                entry.Description = string.IsNullOrEmpty(older) ? dated : older + gap + dated;
            }
            else if (string.IsNullOrWhiteSpace(entry.Description))
                entry.Description = addition;
            else
                entry.Description = entry.Description.TrimEnd() + gap + addition;
            RememberJournal(entry);
            return entry;
        }

        private JournalEntry AddJournal(JournalEntryType type, string title, string description)
        {
            _currentStronghold.Journal ??= new List<JournalEntry>();
            var entry = new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                type,
                title,
                description);
            _currentStronghold.Journal.Add(entry);
            RememberJournal(entry);
            return entry;
        }

        /// <summary>Keeps this entry on the weekly report for the week it was written or updated.</summary>
        private void RememberJournal(JournalEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Id) || _currentStronghold == null) return;
            if (_turnJournalStartIndex >= 0 && !_turnTouchedJournalIds.Contains(entry.Id))
                _turnTouchedJournalIds.Add(entry.Id);
            var report = _currentStronghold.CurrentWeeklyReport;
            if (report == null
                || report.Week != _currentStronghold.CurrentWeek
                || report.Year != _currentStronghold.YearsSinceFoundation)
                return;
            report.TurnJournalEntryIds ??= new List<string>();
            if (!report.TurnJournalEntryIds.Contains(entry.Id))
                report.TurnJournalEntryIds.Add(entry.Id);
        }

        public void OnGameStateChanged()
        {
            // Update production/consumption rates whenever game state changes
            UpdateProductionAndConsumptionRates();
            GameStateChanged?.Invoke(this, EventArgs.Empty);
        }

        // Check if we have enough resources for a list of costs
        private bool HasEnoughResources(List<ResourceCost> costs)
        {
            foreach (var cost in costs)
            {
                var resource = _currentStronghold.Resources.Find(r => r.Type == cost.ResourceType);
                if (resource == null || resource.Amount < cost.Amount)
                {
                    return false;
                }
            }
            return true;
        }
    }
} 