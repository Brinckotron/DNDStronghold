using System;
using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services
{
    public static class TableRollMath
    {
        public static List<(string Label, int Amount)> Breakdown(Stronghold? stronghold, TableRollSpec? spec, ChanceCheck? check = null, EventClock clock = default)
        {
            var lines = new List<(string Label, int Amount)>();
            if (spec?.Bonuses == null) return lines;
            foreach (var bonus in spec.Bonuses)
            {
                if (bonus == null) continue;
                bool met = bonus.Conditions == null || bonus.Conditions.Count == 0
                    || (stronghold != null && EventService.ConditionsPass(stronghold, bonus.Conditions, check, progress: null, mentions: null, clock));
                string label = bonus.ToString() ?? "Bonus";
                if (!met) label += " (not met)";
                lines.Add((label, met ? Finish(bonus, Raw(stronghold, bonus)) : 0));
            }
            return lines;
        }

        public static int TotalBonus(Stronghold? stronghold, TableRollSpec? spec, ChanceCheck? check = null, EventClock clock = default) =>
            Breakdown(stronghold, spec, check, clock).Sum(line => line.Amount);

        /// <summary>One saved check for the bonuses on this roll, so a chance test is not rolled again while the dialog is open.</summary>
        public static ChanceCheck BonusCheck(Stronghold stronghold, TableRollSpec spec) =>
            ChanceCheck.ForWeek(stronghold, "table:" + (string.IsNullOrWhiteSpace(spec?.Name) ? "roll" : spec.Name.Trim()), record: true);

        public static TableRollResult Make(TableRollSpec spec, int face, int bonus)
        {
            spec.Prepare();
            int sides = spec.Sides;
            return new TableRollResult
            {
                Name = spec.Name,
                Sides = sides,
                Face = Math.Clamp(face, 1, sides),
                Bonus = bonus,
                DC = spec.DC
            };
        }

        /// <summary>Used when no one is at the table to type a face. The middle of the die.</summary>
        public static TableRollResult Assume(Stronghold? stronghold, TableRollSpec spec)
        {
            spec.Prepare();
            int face = spec.Sides == 100 ? 50 : 10;
            var check = stronghold == null ? null : BonusCheck(stronghold, spec);
            return Make(spec, face, TotalBonus(stronghold, spec, check));
        }

        private static int Finish(RollBonus bonus, int raw) =>
            bonus.Half && UsesSkill(bonus) ? raw / 2 : raw;

        private static bool UsesSkill(RollBonus bonus) =>
            bonus.Kind is RollBonusKind.Skill or RollBonusKind.Crew
            || (bonus.Kind == RollBonusKind.Project && !string.IsNullOrWhiteSpace(bonus.Skill));

        private static int Raw(Stronghold? stronghold, RollBonus bonus)
        {
            switch (bonus.Kind)
            {
                case RollBonusKind.Flat:
                    return bonus.Amount;
                case RollBonusKind.Skill:
                    return BestSkill(stronghold, bonus);
                case RollBonusKind.Crew:
                    return AvailableCrew(stronghold, bonus.Post).Sum(npc => SkillLevel(npc, bonus.Text));
                case RollBonusKind.Workers:
                    return WorkersOfType(stronghold, bonus).Count();
                case RollBonusKind.Project:
                    var crew = OnProject(stronghold, bonus.Post, bonus.Text);
                    if (string.IsNullOrWhiteSpace(bonus.Skill)) return crew.Count;
                    return crew.Sum(npc => SkillLevel(npc, bonus.Skill));
                case RollBonusKind.Building:
                    return BuildingLevel(stronghold, bonus.Text);
                case RollBonusKind.Morale:
                    return MoraleBand(stronghold?.CurrentMorale ?? 0);
                case RollBonusKind.Reputation:
                    return ReputationBand(stronghold?.Reputation ?? 0);
                default:
                    return 0;
            }
        }

        private static int BestSkill(Stronghold? stronghold, RollBonus bonus)
        {
            if (stronghold?.NPCs == null || string.IsNullOrWhiteSpace(bonus.Text)) return 0;
            IEnumerable<NPC> people = stronghold.NPCs.Where(npc => npc != null && npc.IsAlive);
            if (!string.IsNullOrWhiteSpace(bonus.Post))
                people = people.Where(npc => WorksAt(stronghold, npc, bonus.Post));
            int best = 0;
            foreach (var npc in people)
            {
                int level = SkillLevel(npc, bonus.Text);
                if (level > best) best = level;
            }
            return best;
        }

        /// <summary>Assigned to the building and not sent out on its current project.</summary>
        private static List<NPC> AvailableCrew(Stronghold? stronghold, string? typeName)
        {
            var people = new List<NPC>();
            if (stronghold?.Buildings == null || string.IsNullOrWhiteSpace(typeName)) return people;
            var seen = new HashSet<string>();
            foreach (var building in Matching(stronghold, typeName))
            {
                var tasked = new HashSet<string>(building.CurrentProject?.AssignedWorkers ?? new List<string>());
                foreach (var id in building.AssignedWorkers ?? new List<string>())
                {
                    if (string.IsNullOrEmpty(id) || tasked.Contains(id) || !seen.Add(id)) continue;
                    var npc = stronghold.NPCs?.Find(person => person != null && person.Id == id && person.IsAlive);
                    if (npc == null || CombatService.IsAway(npc, stronghold)) continue;
                    people.Add(npc);
                }
            }
            return people;
        }

        public static bool ProjectIsRunning(Stronghold? stronghold, string? buildingType, string? projectName) =>
            OnProject(stronghold, buildingType, projectName).Count > 0;

        private static List<NPC> OnProject(Stronghold? stronghold, string? typeName, string? projectName)
        {
            var people = new List<NPC>();
            if (stronghold?.Buildings == null || string.IsNullOrWhiteSpace(typeName) || string.IsNullOrWhiteSpace(projectName))
                return people;
            var seen = new HashSet<string>();
            foreach (var building in Matching(stronghold, typeName))
            {
                var project = building.CurrentProject;
                if (project == null || project.TimeRemaining <= 0) continue;
                if (!string.Equals(project.Name, projectName.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var id in project.AssignedWorkers ?? new List<string>())
                {
                    if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                    var npc = stronghold.NPCs?.Find(person => person != null && person.Id == id && person.IsAlive);
                    if (npc != null) people.Add(npc);
                }
            }
            return people;
        }

        private static IEnumerable<NPC> WorkersOfType(Stronghold? stronghold, RollBonus bonus)
        {
            if (stronghold?.NPCs == null || !Enum.TryParse(bonus.Text?.Trim(), true, out NPCType type))
                return Array.Empty<NPC>();
            IEnumerable<NPC> people = stronghold.NPCs.Where(npc => npc != null && npc.IsAlive && npc.Type == type);
            if (!string.IsNullOrWhiteSpace(bonus.Post))
                people = people.Where(npc => AtBuilding(stronghold, npc, bonus.Post));
            return people;
        }

        private static bool AtBuilding(Stronghold stronghold, NPC npc, string typeName)
        {
            foreach (var building in Matching(stronghold, typeName))
            {
                if (building.AssignedWorkers?.Contains(npc.Id) == true) return true;
                if (building.CurrentProject?.AssignedWorkers?.Contains(npc.Id) == true) return true;
            }
            return false;
        }

        private static IEnumerable<Building> Matching(Stronghold stronghold, string typeName) =>
            stronghold.Buildings.Where(building =>
                EventService.BuildingStands(building)
                && string.Equals(building.TypeName, typeName.Trim(), StringComparison.OrdinalIgnoreCase));

        private static int SkillLevel(NPC npc, string skill)
        {
            if (npc.Skills == null) return 0;
            return npc.Skills.FirstOrDefault(item => item != null && string.Equals(item.Name, skill, StringComparison.OrdinalIgnoreCase))?.Level ?? 0;
        }

        private static int BuildingLevel(Stronghold? stronghold, string? typeName)
        {
            if (stronghold?.Buildings == null || string.IsNullOrWhiteSpace(typeName)) return 0;
            int best = 0;
            foreach (var building in stronghold.Buildings)
            {
                if (!EventService.BuildingStands(building)) continue;
                if (!string.Equals(building.TypeName, typeName.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                if (building.Level > best) best = building.Level;
            }
            return best;
        }

        private static bool WorksAt(Stronghold stronghold, NPC npc, string typeName)
        {
            if (stronghold.Buildings == null) return false;
            foreach (var building in stronghold.Buildings)
            {
                if (building == null) continue;
                if (!string.Equals(building.TypeName, typeName.Trim(), StringComparison.OrdinalIgnoreCase))
                    continue;
                if (building.AssignedWorkers?.Contains(npc.Id) == true) return true;
                if (building.DedicatedConstructionCrew?.Contains(npc.Id) == true) return true;
                if (building.CurrentProject?.AssignedWorkers?.Contains(npc.Id) == true) return true;
                if (npc.Assignment.TargetId == building.Id
                    && npc.Assignment.Type is AssignmentType.Building or AssignmentType.Project)
                    return true;
            }
            return false;
        }

        /// <summary>Morale is 0–100, which is too large to add to a d20, so it becomes a small band.</summary>
        public static int MoraleBand(int morale)
        {
            if (morale < 20) return -2;
            if (morale < 40) return -1;
            if (morale < 60) return 0;
            if (morale < 80) return 1;
            return 2;
        }

        /// <summary>Reputation becomes a small band so it can sit on a d20.</summary>
        public static int ReputationBand(int reputation)
        {
            if (reputation < 10) return -1;
            if (reputation < 20) return 0;
            if (reputation < 40) return 1;
            return 2;
        }
    }
}
