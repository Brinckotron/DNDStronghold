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
        private void ProcessProjects()
        {
            if (_currentStronghold?.Buildings == null) return;

            StopProjectsWithNoWorkers();

            foreach (var building in _currentStronghold.Buildings)
            {
                if (building.CurrentProject == null) continue;
                building.CurrentProject.HasTicked = true;
                building.CurrentProject.TimeRemaining = Math.Max(0, building.CurrentProject.TimeRemaining - 1);
                if (building.CurrentProject.TimeRemaining <= 0)
                {
                    _pendingProjectCompletions.Add((building.Id, building.CurrentProject.Id));
                }
            }
        }

        /// <summary>
        /// Alive, present, and not sick or injured. Assigned project workers stay
        /// BuildingAssigned or ProjectAssigned while they work.
        /// </summary>
        internal static bool CanWorkProject(NPC? npc)
        {
            if (npc == null || !npc.IsAlive) return false;
            if (npc.States != null && npc.States.Count > 0) return false;
            return npc.Status is NPCStatus.Available or NPCStatus.BuildingAssigned or NPCStatus.ProjectAssigned;
        }

        private int CountWorkersWhoCanWork(Project project)
        {
            if (project.AssignedWorkers == null || _currentStronghold?.NPCs == null) return 0;
            int count = 0;
            foreach (var id in project.AssignedWorkers.Distinct())
            {
                if (CanWorkProject(_currentStronghold.NPCs.Find(n => n.Id == id)))
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Drops a project that no longer has enough people who can work it.
        /// The launch cost stays spent, and the project produces nothing.
        /// </summary>
        public void StopProjectsWithNoWorkers()
        {
            if (_currentStronghold?.Buildings == null) return;
            foreach (var building in _currentStronghold.Buildings.ToList())
            {
                var project = building.CurrentProject;
                if (project == null) continue;
                if (CountWorkersWhoCanWork(project) >= Math.Max(1, project.MinWorkers))
                    continue;
                StopProjectForLackOfWorkers(building, project);
            }
        }

        private string StopProjectForLackOfWorkers(Building building, Project project)
        {
            int able = CountWorkersWhoCanWork(project);
            int needed = Math.Max(1, project.MinWorkers);
            string place = $"{project.Name} at {building.Name}";
            string why = able <= 0
                ? "No one left who can work it"
                : $"Only {able} of the {needed} required workers can still work it";
            bool hasCargo = project.CargoOut != null && project.CargoOut.Any(c => c.Amount > 0);
            string cargo = hasCargo
                ? $" Sent goods ({ProjectResolutionService.FormatCosts(project.CargoOut)}) do not return."
                : "";
            string note = $"{place} stopped. {why}, so nothing was gained.{cargo}";

            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.Event,
                $"{project.Name} stopped",
                note));

            _pendingProjectCompletions.RemoveAll(p => p.BuildingId == building.Id && p.ProjectId == project.Id);
            ClearTradeOccupancy(project);
            building.CurrentProject = null;
            return note;
        }

        public List<(Building Building, Project Project)> DrainPendingProjectCompletions()
        {
            StopProjectsWithNoWorkers();

            var result = new List<(Building, Project)>();
            if (_currentStronghold?.Buildings == null)
            {
                _pendingProjectCompletions.Clear();
                return result;
            }

            foreach (var building in _currentStronghold.Buildings)
            {
                if (building.CurrentProject != null && building.CurrentProject.TimeRemaining <= 0)
                    result.Add((building, building.CurrentProject));
            }

            _pendingProjectCompletions.Clear();
            return result;
        }

        public ProjectCompletionResult FinishProject(string buildingId, int? d20Total, bool skipped, bool notify = true)
        {
            var result = new ProjectCompletionResult();
            var building = _currentStronghold?.Buildings.Find(b => b.Id == buildingId);
            if (building?.CurrentProject == null)
            {
                result.Summary = "No active project.";
                return result;
            }

            var project = building.CurrentProject;
            if (CountWorkersWhoCanWork(project) < Math.Max(1, project.MinWorkers))
            {
                result.Summary = StopProjectForLackOfWorkers(building, project);
                result.Tier = ProjectResultTier.Failure;
                result.YieldGranted = new List<ResourceCost>();
                if (notify)
                    OnGameStateChanged();
                return result;
            }

            var buildingData = BuildingTypeService.GetInstance().GetBuildingData();
            var buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);
            int bonus = ProjectResolutionService.ComputeBonus(building, buildingInfo, project, _currentStronghold.NPCs);
            result.Bonus = bonus;
            result.DC = project.DC;

            if (string.Equals(project.Name, "Trade Fair", StringComparison.OrdinalIgnoreCase))
            {
                result.Tier = ProjectResultTier.Success;
                result.YieldGranted = ProjectResolutionService.ComputeTradeFairYield(
                    building, project, _currentStronghold.NPCs, _currentStronghold.Reputation);
                string broughtIn = ProjectResolutionService.FormatCosts(result.YieldGranted);
                result.Summary = project.FairFocusResource is ResourceType focus
                    ? $"The fair focused on {focus} and brought in {broughtIn}."
                    : $"The fair brought in {broughtIn}.";
            }
            else if (string.Equals(project.Name, "Trade Mission", StringComparison.OrdinalIgnoreCase))
            {
                result = ResolveTradeMission(building, project);
            }
            else if (string.Equals(project.Name, "Establish Trade Route", StringComparison.OrdinalIgnoreCase))
            {
                result = ResolveEstablishTradeRoute(building, project, d20Total, skipped, bonus);
            }
            else
            {
                result = ResolveGenericProject(building, project, d20Total, skipped, bonus);
            }

            GrantResources(result.YieldGranted);
            ProjectResolutionService.AwardProjectSkillXp(project, buildingInfo, _currentStronghold.NPCs);

            bool hasCargoOut = project.CargoOut != null && project.CargoOut.Any(c => c.Amount > 0);
            string journalBody =
                $"{project.Name} at {building.Name} finished as {result.Tier}." +
                (string.IsNullOrEmpty(project.Commission) ? "" : $" Commission: {project.Commission}.") +
                $" Workers: {project.AssignedWorkers.Count}." +
                (project.RollMode != ProjectRollMode.None && result.D20Total.HasValue
                    ? $" Roll {result.D20Total}+{result.Bonus} vs DC {result.DC}."
                    : "") +
                (hasCargoOut
                    ? $" Sent: {ProjectResolutionService.FormatCosts(project.CargoOut)}. Returned: {ProjectResolutionService.FormatCosts(result.YieldGranted)}."
                    : $" Yield: {ProjectResolutionService.FormatCosts(result.YieldGranted)}.") +
                (string.IsNullOrEmpty(result.Mishap) ? "" : $" {result.Mishap}") +
                (string.IsNullOrEmpty(result.Summary) ? "" : $" {result.Summary}");

            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.ProjectComplete,
                $"{project.Name} complete",
                journalBody.Trim()));

            var latestReport = _currentStronghold.CurrentWeeklyReport;
            if (latestReport != null
                && latestReport.Week == _currentStronghold.CurrentWeek
                && latestReport.Year == _currentStronghold.YearsSinceFoundation)
            {
                latestReport.CompletedProjects.Add(new CompletedProject
                {
                    Id = project.Id,
                    Name = $"{project.Name} ({building.Name})",
                    Type = $"Project ({result.Tier})"
                });
                latestReport.UpcomingCompletions.RemoveAll(u => u.Id == project.Id);
                var journalEntry = _currentStronghold.Journal[_currentStronghold.Journal.Count - 1];
                if (!latestReport.TurnJournalEntryIds.Contains(journalEntry.Id))
                    latestReport.TurnJournalEntryIds.Add(journalEntry.Id);
            }

            ClearTradeOccupancy(project);

            string continueNote = "";
            bool continued = project.Repeat && TryContinueRepeatingProject(building, project, out continueNote);
            if (!continued)
                building.CurrentProject = null;

            if (!string.IsNullOrWhiteSpace(continueNote))
            {
                if (!string.IsNullOrWhiteSpace(result.Summary))
                    result.Summary = result.Summary.Trim() + " " + continueNote;
                else
                    result.Summary = continueNote;

                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.ProjectComplete,
                    continued ? $"{project.Name} continues" : $"{project.Name} stopped",
                    continueNote));
            }

            if (notify)
                OnGameStateChanged();
            return result;
        }

        /// <summary>
        /// Pays the launch cost again and resets the clock. Workers who are gone are dropped.
        /// Returns false when the run cannot start, and explains why in note.
        /// </summary>
        private bool TryContinueRepeatingProject(Building building, Project project, out string note)
        {
            note = "";
            string place = $"{project.Name} at {building.Name}";
            if (building.ConstructionStatus != BuildingStatus.Complete)
            {
                note = $"{place} stopped. The building is not operating.";
                return false;
            }

            var stillHere = project.AssignedWorkers
                .Where(id => CanWorkProject(_currentStronghold.NPCs.Find(n => n.Id == id)))
                .Distinct()
                .ToList();
            int needed = Math.Max(1, project.MinWorkers);
            if (stillHere.Count < needed)
            {
                note = $"{place} stopped. Not enough workers are still available.";
                return false;
            }

            foreach (var cost in project.InitialCost)
            {
                var resource = _currentStronghold.Resources.Find(r => r.Type == cost.ResourceType);
                if (resource == null || resource.Amount < cost.Amount)
                {
                    note = $"{place} stopped. Not enough {cost.ResourceType} for another run.";
                    return false;
                }
            }

            foreach (var cost in project.InitialCost)
            {
                var resource = _currentStronghold.Resources.Find(r => r.Type == cost.ResourceType);
                if (resource == null) continue;
                resource.Amount -= cost.Amount;
                if (cost.ResourceType == ResourceType.Gold)
                    _currentStronghold.Treasury = resource.Amount;
            }

            project.AssignedWorkers = stillHere;
            if (string.Equals(project.Name, "Trade Fair", StringComparison.OrdinalIgnoreCase)
                && project.FairFocusResource is ResourceType focus
                && focus != ResourceType.Gold)
            {
                int amount = ProjectResolutionService.RollTradeFairFocusAmount(focus);
                project.ExpectedReturn = amount > 0
                    ? new List<ResourceCost> { new ResourceCost { ResourceType = focus, Amount = amount } }
                    : new List<ResourceCost>();
            }

            int duration = project.Duration > 0 ? project.Duration : 1;
            project.Duration = duration;
            project.TimeRemaining = duration;
            project.HasTicked = false;
            project.ResultTier = null;
            project.D20Total = null;
            project.Repeat = true;
            note = $"{place} starts another run. Cost: {ProjectResolutionService.FormatCosts(project.InitialCost)}.";
            return true;
        }

        private ProjectCompletionResult ResolveGenericProject(
            Building building, Project project, int? d20Total, bool skipped, int bonus)
        {
            var result = new ProjectCompletionResult { Bonus = bonus, DC = project.DC };
            ProjectResultTier tier = ProjectResultTier.Success;

            if (project.RollMode == ProjectRollMode.Required)
            {
                int roll = d20Total ?? 1;
                result.D20Total = roll;
                tier = ProjectResolutionService.GetResultTier(roll, bonus, project.DC);
            }
            else if (project.RollMode == ProjectRollMode.Optional && !skipped && d20Total.HasValue)
            {
                result.D20Total = d20Total;
                tier = ProjectResolutionService.GetResultTier(d20Total.Value, bonus, project.DC);
            }

            result.Tier = tier;
            result.YieldGranted = ProjectResolutionService.ScaleYield(project.SuccessYield, tier);
            result.Mishap = ProjectResolutionService.DefaultMishap(project.Name, tier);
            result.Summary = project.OutcomeType == ProjectOutcomeType.Table
                ? $"Recorded as {tier} for the table."
                : $"Resolved as {tier}. Returned {ProjectResolutionService.FormatCosts(result.YieldGranted)}.";
            return result;
        }

        private ProjectCompletionResult ResolveTradeMission(Building building, Project project)
        {
            var result = new ProjectCompletionResult { Tier = ProjectResultTier.Success, DC = 0 };
            var route = _currentStronghold.TradeRoutes.Find(r => r.Id == project.TradeRouteId);
            var (fraction, mishap) = TradeService.RollCargoLoss(route, _currentStronghold);
            var expected = project.ExpectedReturn ?? new List<ResourceCost>();
            result.Mishap = mishap;
            if (fraction <= 0)
            {
                result.Tier = ProjectResultTier.Failure;
                result.YieldGranted = new List<ResourceCost>();
                result.Summary =
                    $"The caravan to {route?.Name ?? "the destination"} was lost. " +
                    $"Sent {ProjectResolutionService.FormatCosts(project.CargoOut)} is gone.";
                return result;
            }

            var packed = expected;
            var returnedCargo = new List<ResourceCost>();
            string shortfallNote = string.Empty;
            if (route != null)
            {
                (packed, returnedCargo, shortfallNote) = TradeService.PackReturn(
                    route, _currentStronghold, project, _currentStronghold.NPCs);
                TradeService.ApplyMissionStock(route, project, packed, returnedCargo);
            }

            var comingBack = packed
                .Select(c => new ResourceCost { ResourceType = c.ResourceType, Amount = c.Amount })
                .ToList();
            foreach (var item in returnedCargo)
            {
                var existing = comingBack.Find(c => c.ResourceType == item.ResourceType);
                if (existing != null)
                    existing.Amount += item.Amount;
                else
                    comingBack.Add(new ResourceCost { ResourceType = item.ResourceType, Amount = item.Amount });
            }
            result.YieldGranted = TradeService.ApplyLoss(comingBack, fraction);
            string returned = ProjectResolutionService.FormatCosts(result.YieldGranted);
            string dest = route?.Name ?? "the destination";
            if (fraction < 1m)
            {
                result.Tier = ProjectResultTier.Partial;
                result.Summary = $"The caravan to {dest} returned with {returned} (partial).";
            }
            else
            {
                result.Tier = ProjectResultTier.Success;
                result.Summary = $"The caravan to {dest} returned with {returned}.";
            }
            if (!string.IsNullOrEmpty(shortfallNote))
                result.Summary += " " + shortfallNote;
            return result;
        }

        private ProjectCompletionResult ResolveEstablishTradeRoute(
            Building building, Project project, int? d20Total, bool skipped, int bonus)
        {
            var result = new ProjectCompletionResult { Bonus = bonus, DC = project.DC };
            int roll = d20Total ?? 1;
            result.D20Total = roll;
            var tier = ProjectResolutionService.GetResultTier(roll, bonus, project.DC);
            result.Tier = tier;

            var dest = project.CustomDestination
                ?? TradeDestinationService.GetInstance().GetById(project.TradeDestinationId ?? "");
            if (dest == null)
            {
                result.YieldGranted = CopyCosts(project.InitialCost);
                result.Summary = "The destination is no longer in the catalog. The establishment cost was returned.";
                result.Tier = ProjectResultTier.Failure;
                return result;
            }

            if (TradeService.HasOpenRouteTo(_currentStronghold, dest.Id))
            {
                result.YieldGranted = CopyCosts(project.InitialCost);
                result.Summary = $"A route to {dest.Name} is already open. The establishment cost was returned.";
                return result;
            }

            var route = TradeService.CreateRoute(
                dest, tier, _currentStronghold.CurrentWeek, _currentStronghold.YearsSinceFoundation);
            _currentStronghold.TradeRoutes.Add(route);
            result.CreatedRoute = route;
            result.Mishap = tier switch
            {
                ProjectResultTier.Failure => "First contact went poorly. The route is open, but prices are bad until the relationship settles.",
                ProjectResultTier.Partial => "Terms are uneven. Rates will drift toward the local market over the coming weeks.",
                _ => string.Empty
            };
            result.Summary = tier switch
            {
                ProjectResultTier.Exceptional => $"Opened a route to {dest.Name} on excellent terms ({dest.DistanceWeeks} week trip).",
                ProjectResultTier.Success => $"Opened a route to {dest.Name} ({dest.DistanceWeeks} week trip).",
                ProjectResultTier.Partial => $"Opened a route to {dest.Name} on uneven terms ({dest.DistanceWeeks} week trip).",
                _ => $"Opened a route to {dest.Name} on poor terms ({dest.DistanceWeeks} week trip). Rates will improve as the market settles."
            };
            _currentStronghold.Journal.Add(new JournalEntry(
                _currentStronghold.CurrentWeek,
                _currentStronghold.YearsSinceFoundation,
                JournalEntryType.TradeRouteEstablished,
                $"Trade route to {dest.Name} established",
                $"Founding terms: {tier}. Distance: {route.DistanceWeeks} weeks. Demand: {string.Join(", ", route.CurrentDemand)}."));
            return result;
        }

        public void CancelBuildingProject(string buildingId)
        {
            var building = _currentStronghold?.Buildings.Find(b => b.Id == buildingId);
            if (building?.CurrentProject == null) return;
            var project = building.CurrentProject;
            bool refund = project.CanCancelSameTurn;
            if (!refund && !project.CanStopRepeat) return;

            if (refund)
                GrantResources(project.InitialCost);
            else
            {
                _currentStronghold.Journal.Add(new JournalEntry(
                    _currentStronghold.CurrentWeek,
                    _currentStronghold.YearsSinceFoundation,
                    JournalEntryType.ProjectComplete,
                    $"{project.Name} stopped",
                    $"{project.Name} at {building.Name} was stopped. It will not start again."));
            }

            ClearTradeOccupancy(project);
            building.CancelProject();
            OnGameStateChanged();
        }
    }
} 