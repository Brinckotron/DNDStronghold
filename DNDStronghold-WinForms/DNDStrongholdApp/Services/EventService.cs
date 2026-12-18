using System;
using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services
{
    /// <summary>Where a random-chance condition stores the one roll it is allowed to make.</summary>
    public sealed class ChanceCheck
    {
        public List<ConditionRoll> Rolls { get; }
        public string Prefix { get; }
        public bool Record { get; }

        private ChanceCheck(List<ConditionRoll> rolls, string prefix, bool record)
        {
            Rolls = rolls;
            Prefix = prefix;
            Record = record;
        }

        /// <summary>One roll per event for this week. The next week rolls again.</summary>
        public static ChanceCheck ForWeek(Stronghold stronghold, string eventId, bool record)
        {
            stronghold.ConditionRolls ??= new List<ConditionRoll>();
            return new ChanceCheck(
                stronghold.ConditionRolls,
                $"w:{stronghold.YearsSinceFoundation}:{stronghold.CurrentWeek}:{eventId}",
                record);
        }

        /// <summary>One roll for as long as this decision is waiting.</summary>
        public static ChanceCheck ForPending(PendingStrongholdDecision pending, string slot)
        {
            pending.Rolls ??= new List<ConditionRoll>();
            return new ChanceCheck(pending.Rolls, slot, true);
        }

        public ChanceCheck Nest(string slot) => new ChanceCheck(Rolls, Prefix + ":" + slot, Record);

        /// <summary>Same saved rolls, addressed from another slot.</summary>
        public ChanceCheck At(string prefix) => new ChanceCheck(Rolls, prefix, Record);
    }

    /// <summary>
    /// Where an event is in its own run. Turn 1 is the week it starts.
    /// Turns left includes that week. An event kept until it is ended has no finite turns left.
    /// </summary>
    public readonly struct EventClock
    {
        public bool Running { get; init; }
        public int Turn { get; init; }
        public int Left { get; init; }
        public bool Finite { get; init; }

        public const int UntilEnded = 9999;

        public static EventClock At(int turn, int turnsLeft, bool finite) => new EventClock
        {
            Running = true,
            Turn = Math.Max(1, turn),
            Left = finite ? Math.Max(0, turnsLeft) : UntilEnded,
            Finite = finite
        };
    }

    /// <summary>One result of the weekly draw. A raid carries the faction. Anything else carries the catalog event.</summary>
    public sealed class WeekPick
    {
        public EventDefinition? Event { get; init; }
        public EnemyFaction? Faction { get; init; }
        public int Weight { get; init; }
    }

    public static class EventService
    {
        public static EventDefinition? TryRoll(Stronghold stronghold, EventCatalog catalog)
        {
            var drawn = DrawWeek(stronghold, catalog, includeRaids: false, maxDraws: 1);
            return drawn.Count == 0 ? null : drawn[0].Event;
        }

        /// <summary>
        /// One week of events. Each draw is the weekly chance. A hit picks by weight and the chance is rolled again, up to <paramref name="maxDraws"/>.
        /// The same catalog event or faction is not drawn twice. A raid's weight is that faction's current frequency, outpost included.
        /// </summary>
        public static List<WeekPick> DrawWeek(Stronghold stronghold, EventCatalog catalog, bool includeRaids, int maxDraws = 3)
        {
            var drawn = new List<WeekPick>();
            if (stronghold == null || catalog?.Events == null || maxDraws <= 0) return drawn;
            ForgetOldChanceRolls(stronghold);
            int chance = Math.Clamp(catalog.WeeklyChancePercent, 0, 100);
            if (chance <= 0) return drawn;

            var pool = new List<WeekPick>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var ev in catalog.Events)
            {
                if (!IsEligible(stronghold, ev)) continue;
                string key = "event:" + (ev.Id ?? string.Empty);
                if (!seen.Add(key)) continue;
                pool.Add(new WeekPick { Event = ev, Weight = Math.Max(0, ev.Weight) });
            }
            if (includeRaids && stronghold.EnemyFactions != null)
            {
                foreach (var faction in stronghold.EnemyFactions)
                {
                    if (faction == null || string.IsNullOrWhiteSpace(faction.Id)) continue;
                    faction.Normalize();
                    int weight = faction.EffectiveFrequencyPercent;
                    if (weight <= 0) continue;
                    if (!seen.Add("raid:" + faction.Id)) continue;
                    pool.Add(new WeekPick { Faction = faction, Weight = weight });
                }
            }

            for (int draw = 0; draw < maxDraws && pool.Count > 0; draw++)
            {
                if (Random.Shared.Next(100) >= chance) break;
                int total = pool.Sum(pick => Math.Max(0, pick.Weight));
                if (total <= 0) break;
                int roll = Random.Shared.Next(total);
                int cursor = 0;
                int index = pool.Count - 1;
                for (int i = 0; i < pool.Count; i++)
                {
                    cursor += Math.Max(0, pool[i].Weight);
                    if (roll < cursor)
                    {
                        index = i;
                        break;
                    }
                }
                drawn.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return drawn;
        }

        public static bool IsEligible(Stronghold stronghold, EventDefinition ev)
        {
            ev?.Normalize();
            if (stronghold == null || ev == null || !ev.Enabled || ev.Weight <= 0)
                return false;
            if (stronghold.ActiveEvents?.Any(a => a.TemplateId == ev.Id) == true)
                return false;
            if (stronghold.PendingDecisions?.Any(p => p.EventId == ev.Id) == true)
                return false;
            if (!string.IsNullOrEmpty(stronghold.PendingEventId) && stronghold.PendingEventId == ev.Id)
                return false;
            if (!EventPlaces.HasMatch(stronghold, ev.SettlementPick))
                return false;
            return ConditionsMet(stronghold, ev.Conditions, ChanceCheck.ForWeek(stronghold, ev.Id, record: true));
        }

        public static bool ConditionsMet(Stronghold stronghold, EventConditions? conditions, ChanceCheck? check = null)
        {
            if (stronghold == null) return false;
            if (conditions == null) return true;
            conditions.Items ??= new List<EventCondition>();
            if (conditions.Items.Count > 0)
                return ConditionsPass(stronghold, conditions.Items, check, progress: null);

            if (conditions.Seasons != null && conditions.Seasons.Count > 0 && !conditions.Seasons.Contains(stronghold.CurrentSeason))
                return false;
            if (conditions.MinMorale >= 0 && stronghold.CurrentMorale < conditions.MinMorale)
                return false;
            if (conditions.MaxMorale >= 0 && stronghold.CurrentMorale > conditions.MaxMorale)
                return false;
            if (conditions.MinStarving > 0 && StarvingCount(stronghold) < conditions.MinStarving)
                return false;
            if (conditions.MinReputation >= 0 && stronghold.Reputation < conditions.MinReputation)
                return false;
            if (conditions.MaxReputation >= 0 && stronghold.Reputation > conditions.MaxReputation)
                return false;

            int population = stronghold.NPCs?.Count(n => n.IsAlive) ?? 0;
            if (conditions.MinPopulation > 0 && population < conditions.MinPopulation)
                return false;
            if (conditions.MaxPopulation > 0 && population > conditions.MaxPopulation)
                return false;
            if (conditions.MinWeek > 0 && stronghold.CurrentWeek < conditions.MinWeek)
                return false;
            if (!string.IsNullOrWhiteSpace(conditions.RequiresBuildingType)
                && !HasStandingBuilding(stronghold, conditions.RequiresBuildingType))
                return false;
            if (!string.IsNullOrWhiteSpace(conditions.RequiresNpcType))
            {
                int need = Math.Max(1, conditions.MinNpcCount);
                if (CountNpcType(stronghold, conditions.RequiresNpcType) < need)
                    return false;
            }

            int routes = stronghold.TradeRoutes?.Count(r => r.Status == TradeRouteStatus.Open) ?? 0;
            if (conditions.MinTradeRoutes >= 0 && routes < conditions.MinTradeRoutes)
                return false;
            if (conditions.MaxTradeRoutes >= 0 && routes > conditions.MaxTradeRoutes)
                return false;
            if (conditions.Bankrupt == 1 && !stronghold.IsBankrupt)
                return false;
            if (conditions.Bankrupt == 2 && stronghold.IsBankrupt)
                return false;

            if (conditions.Resources != null)
            {
                foreach (var gate in conditions.Resources)
                {
                    int amount = stronghold.Resources?.Find(r => r.Type == gate.ResourceType)?.Amount ?? 0;
                    if (gate.MinAmount >= 0 && amount < gate.MinAmount)
                        return false;
                    if (gate.MaxAmount >= 0 && amount > gate.MaxAmount)
                        return false;
                }
            }

            stronghold.StoryTags ??= new List<string>();
            if (conditions.RequiresTags != null)
            {
                foreach (var tag in conditions.RequiresTags)
                {
                    if (!StoryTag.Has(stronghold.StoryTags, tag))
                        return false;
                }
            }
            if (conditions.ForbidsTags != null)
            {
                foreach (var tag in conditions.ForbidsTags)
                {
                    if (StoryTag.Has(stronghold.StoryTags, tag))
                        return false;
                }
            }

            return true;
        }

        public static bool ConditionHolds(Stronghold stronghold, EventCondition row, ChanceCheck? check = null, int index = 0)
        {
            if (stronghold == null || row == null) return false;
            switch (row.Kind)
            {
                case EventConditionKind.Season:
                    return row.Seasons == null || row.Seasons.Count == 0 || row.Seasons.Contains(stronghold.CurrentSeason);
                case EventConditionKind.Morale:
                    if (row.Min >= 0 && stronghold.CurrentMorale < row.Min) return false;
                    if (row.Max >= 0 && stronghold.CurrentMorale > row.Max) return false;
                    return true;
                case EventConditionKind.Starving:
                    return StarvingCount(stronghold) >= row.Amount;
                case EventConditionKind.Reputation:
                    if (row.Min >= 0 && stronghold.Reputation < row.Min) return false;
                    if (row.Max >= 0 && stronghold.Reputation > row.Max) return false;
                    return true;
                case EventConditionKind.Population:
                    int population = stronghold.NPCs?.Count(n => n.IsAlive) ?? 0;
                    if (row.Min >= 0 && population < row.Min) return false;
                    if (row.Max >= 0 && population > row.Max) return false;
                    return true;
                case EventConditionKind.Week:
                    return stronghold.CurrentWeek >= row.Amount;
                case EventConditionKind.Bankrupt:
                    if (row.Amount == 1) return stronghold.IsBankrupt;
                    if (row.Amount == 2) return !stronghold.IsBankrupt;
                    return true;
                case EventConditionKind.Building:
                    if (stronghold.Buildings == null || string.IsNullOrWhiteSpace(row.Text)) return false;
                    return stronghold.Buildings.Any(b =>
                        BuildingStands(b)
                        && string.Equals(b.TypeName, row.Text, StringComparison.OrdinalIgnoreCase)
                        && (row.Amount <= 0 || b.Level >= row.Amount));
                case EventConditionKind.BuildingReady:
                    if (stronghold.Buildings == null || string.IsNullOrWhiteSpace(row.Text)) return false;
                    return stronghold.Buildings.Any(b =>
                        BuildingReady(b)
                        && string.Equals(b.TypeName, row.Text, StringComparison.OrdinalIgnoreCase)
                        && (row.Amount <= 0 || b.Level >= row.Amount));
                case EventConditionKind.People:
                    return CountMatchingPeople(stronghold, row) >= Math.Max(1, row.Amount);
                case EventConditionKind.TradeRoutes:
                    int routes = stronghold.TradeRoutes?.Count(r => r.Status == TradeRouteStatus.Open) ?? 0;
                    if (row.Min >= 0 && routes < row.Min) return false;
                    if (row.Max >= 0 && routes > row.Max) return false;
                    return true;
                case EventConditionKind.Resource:
                    int amount = stronghold.Resources?.Find(r => r.Type == row.Resource)?.Amount ?? 0;
                    if (row.Min >= 0 && amount < row.Min) return false;
                    if (row.Max >= 0 && amount > row.Max) return false;
                    return true;
                case EventConditionKind.RequireTag:
                    stronghold.StoryTags ??= new List<string>();
                    return StoryTag.Has(stronghold.StoryTags, row.Text);
                case EventConditionKind.ForbidTag:
                    stronghold.StoryTags ??= new List<string>();
                    return !StoryTag.Has(stronghold.StoryTags, row.Text);
                case EventConditionKind.Place:
                    return EventPlaces.HasMatch(stronghold, row.Place);
                case EventConditionKind.Chance:
                    return ChanceHolds(row, check, index);
                default:
                    return true;
            }
        }

        private static bool ChanceHolds(EventCondition row, ChanceCheck? check, int index)
        {
            int percent = Math.Clamp(row.Amount, 0, 100);
            if (percent <= 0) return false;
            if (percent >= 100) return true;
            string key = $"{check?.Prefix}:{index}:{percent}";
            var existing = check?.Rolls.Find(roll => roll.Key == key);
            if (existing != null) return existing.Passed;
            if (check == null || !check.Record) return true;
            bool passed = Random.Shared.Next(100) < percent;
            check.Rolls.Add(new ConditionRoll { Key = key, Passed = passed });
            return passed;
        }

        private static void ForgetOldChanceRolls(Stronghold stronghold)
        {
            stronghold.ConditionRolls ??= new List<ConditionRoll>();
            string keep = $"w:{stronghold.YearsSinceFoundation}:{stronghold.CurrentWeek}:";
            stronghold.ConditionRolls.RemoveAll(roll => roll == null || roll.Key == null || !roll.Key.StartsWith(keep));
        }

        public static int StarvingCount(Stronghold stronghold) =>
            stronghold.NPCs?.Count(n => n.IsAlive && n.IsStarving()) ?? 0;

        public static bool CanEventHeal(Stronghold stronghold, NPC npc)
        {
            if (stronghold == null || npc == null || !npc.IsAlive) return false;
            if (CombatService.IsAway(npc, stronghold)) return false;
            if (npc.States.Any(s => s.Type is NPCStateType.LightlyInjured or NPCStateType.GravelyInjured))
                return true;
            return npc.Hero && npc.MaxHitPoints > 0 && npc.HitPoints < npc.MaxHitPoints;
        }

        public static List<NPC> HealCandidates(Stronghold? stronghold)
        {
            if (stronghold?.NPCs == null) return new List<NPC>();
            return stronghold.NPCs.Where(n => CanEventHeal(stronghold, n)).OrderBy(n => n.Name).ToList();
        }

        public static string HealCandidateLabel(NPC npc)
        {
            if (npc == null) return "Missing person";
            var bits = new List<string>();
            if (npc.States.Any(s => s.Type == NPCStateType.GravelyInjured))
                bits.Add("gravely injured");
            if (npc.States.Any(s => s.Type == NPCStateType.LightlyInjured))
                bits.Add("lightly injured");
            if (npc.Hero && npc.MaxHitPoints > 0 && npc.HitPoints < npc.MaxHitPoints)
                bits.Add($"{npc.HitPoints}/{npc.MaxHitPoints} hit points");
            string detail = bits.Count == 0 ? "not eligible now" : string.Join(", ", bits);
            return $"{npc.Name} — {detail}";
        }

        public static bool HasStandingBuilding(Stronghold stronghold, string typeName)
        {
            if (stronghold?.Buildings == null || string.IsNullOrWhiteSpace(typeName)) return false;
            return stronghold.Buildings.Any(b =>
                BuildingStands(b) && string.Equals(b.TypeName, typeName, StringComparison.OrdinalIgnoreCase));
        }

        public static Building? PickDamageTarget(Stronghold stronghold, string? typeName, ISet<string>? except = null)
        {
            if (stronghold?.Buildings == null) return null;
            var matches = stronghold.Buildings.Where(BuildingStands);
            if (!string.IsNullOrWhiteSpace(typeName))
                matches = matches.Where(b => string.Equals(b.TypeName, typeName, StringComparison.OrdinalIgnoreCase));
            if (except != null && except.Count > 0)
                matches = matches.Where(b => b.Id != null && !except.Contains(b.Id));
            var list = matches.ToList();
            if (list.Count == 0) return null;
            return list[Random.Shared.Next(list.Count)];
        }

        public static bool BuildingStands(Building building)
        {
            if (building == null) return false;
            return building.ConstructionStatus is BuildingStatus.Complete
                or BuildingStatus.Damaged
                or BuildingStatus.Repairing
                or BuildingStatus.Upgrading;
        }

        /// <summary>Complete or damaged. Construction, repair, and upgrading are not ready to use.</summary>
        public static bool BuildingReady(Building building)
        {
            if (building == null) return false;
            return building.ConstructionStatus is BuildingStatus.Complete or BuildingStatus.Damaged;
        }

        /// <summary>Last matching rule wins. A rule with no conditions always matches. Progress conditions are ignored here.</summary>
        public static void ApplyProgressRules(Stronghold stronghold, EventDefinition ev, PendingStrongholdDecision pending)
        {
            if (stronghold == null || ev == null || pending == null) return;
            ev.Normalize();
            int? next = null;
            for (int ruleIndex = 0; ruleIndex < ev.ProgressRules.Count; ruleIndex++)
            {
                var rule = ev.ProgressRules[ruleIndex];
                var check = ChanceCheck.ForPending(pending, "r:" + ruleIndex);
                if (ConditionsPass(stronghold, rule.Conditions, check, progress: null))
                    next = rule.Progress;
            }
            if (next.HasValue)
                pending.Progress = Math.Max(0, next.Value);
        }

        public static void ApplyChoiceProgress(Stronghold stronghold, PendingStrongholdDecision pending, EventChoice choice)
        {
            if (stronghold == null || pending == null || choice?.EffectRows == null) return;
            var scope = ChanceCheck.ForPending(pending, "c:" + choice.Id);
            var passing = PassingEffects(stronghold, choice.EffectRows, choice.EffectGroups, scope, pending.Progress);
            var set = passing.LastOrDefault(row => row.Kind == EventEffectKind.Progress);
            if (set == null) return;
            pending.Progress = Math.Max(0, set.Amount);
        }

        /// <summary>
        /// Tests read from the top. The first starts the result. Each later test joins it with and, or, nand, nor, or xor.
        /// Parentheses group tests first. Not flips that one test. A progress test is skipped when no progress was passed in.
        /// A random chance is rolled once and kept, and a skipped side is not rolled.
        /// </summary>
        public static bool ConditionsPass(Stronghold stronghold, IList<EventCondition>? rows, ChanceCheck? check, int? progress, EventMentions? mentions = null, EventClock clock = default)
        {
            if (rows == null || rows.Count == 0) return true;
            if (stronghold == null) return false;
            var usable = Usable(rows, progress);
            if (usable.Count == 0) return true;
            return Eval(stronghold, usable, new ConditionView(usable, 0, usable.Count, 0, 0), check, progress, mentions, clock);
        }

        private readonly struct ConditionView
        {
            public ConditionView(List<EventCondition> rows, int start, int end, int hideOpen, int hideClose)
            {
                Rows = rows;
                Start = start;
                End = end;
                HideOpen = hideOpen;
                HideClose = hideClose;
            }

            public List<EventCondition> Rows { get; }
            public int Start { get; }
            public int End { get; }
            public int HideOpen { get; }
            public int HideClose { get; }

            public int OpenAt(int index)
            {
                int count = Math.Max(0, Rows[index].Open);
                if (index == Start) count = Math.Max(0, count - HideOpen);
                return count;
            }

            public int CloseAt(int index)
            {
                int count = Math.Max(0, Rows[index].Close);
                if (index == End - 1) count = Math.Max(0, count - HideClose);
                return count;
            }
        }

        private static List<EventCondition> Usable(IList<EventCondition> rows, int? progress)
        {
            var source = rows.Where(row => row != null).ToList();
            if (progress != null) return source;
            var kept = new List<EventCondition>();
            int pendingOpen = 0;
            foreach (var row in source)
            {
                if (row.Kind == EventConditionKind.Progress)
                {
                    pendingOpen += Math.Max(0, row.Open);
                    if (kept.Count > 0)
                        kept[^1].Close += Math.Max(0, row.Close);
                    else
                        pendingOpen += Math.Max(0, row.Close);
                    continue;
                }
                var copy = row.Copy();
                copy.Open = Math.Max(0, copy.Open) + pendingOpen;
                pendingOpen = 0;
                kept.Add(copy);
            }
            if (pendingOpen > 0 && kept.Count > 0)
                kept[^1].Close += pendingOpen;
            return kept;
        }

        private static bool Eval(Stronghold stronghold, List<EventCondition> rows, ConditionView view, ChanceCheck? check, int? progress, EventMentions? mentions, EventClock clock)
        {
            int index = view.Start;
            if (index >= view.End) return true;
            bool result = Term(stronghold, rows, view, ref index, check, progress, mentions, clock);
            while (index < view.End)
            {
                var link = rows[index].Link;
                if (SkipRight(result, link))
                {
                    SkipTerm(rows, view, ref index);
                    result = Skipped(result, link);
                    continue;
                }
                bool right = Term(stronghold, rows, view, ref index, check, progress, mentions, clock);
                result = Join(result, link, right);
            }
            return result;
        }

        private static bool Term(Stronghold stronghold, List<EventCondition> rows, ConditionView view, ref int index, ChanceCheck? check, int? progress, EventMentions? mentions, EventClock clock)
        {
            if (view.OpenAt(index) == 0)
            {
                bool atom = Hold(stronghold, rows[index], check, index, progress, mentions, clock);
                index++;
                return atom;
            }
            int closeAt = FindClose(rows, view, index);
            int hideOpen = (index == view.Start ? view.HideOpen : 0) + 1;
            int hideClose = (closeAt == view.End - 1 ? view.HideClose : 0) + 1;
            var inner = new ConditionView(rows, index, closeAt + 1, hideOpen, hideClose);
            bool value = Eval(stronghold, rows, inner, check, progress, mentions, clock);
            index = closeAt + 1;
            return value;
        }

        private static void SkipTerm(List<EventCondition> rows, ConditionView view, ref int index)
        {
            if (view.OpenAt(index) == 0)
            {
                index++;
                return;
            }
            index = FindClose(rows, view, index) + 1;
        }

        private static int FindClose(List<EventCondition> rows, ConditionView view, int start)
        {
            int depth = 0;
            for (int i = start; i < view.End; i++)
            {
                depth += view.OpenAt(i);
                depth -= view.CloseAt(i);
                if (depth <= 0) return i;
            }
            return view.End - 1;
        }

        /// <summary>The same nest names PassingEffects uses, so a story can read the roll an effect already made.</summary>
        public static string GroupNest(string name) => "grp:" + (name ?? string.Empty).Trim().ToLowerInvariant();

        public static string RowNest(int index) => "fx:" + index;

        /// <summary>The check that rolled these conditions when the event's effects were applied. Null when no effect used this exact list.</summary>
        public static ChanceCheck? MatchingEffectRoll(EventDefinition? ev, ChanceCheck? root, IList<EventCondition>? rows)
            => MatchingEffectRoll(ev?.EffectGroups, ev?.EffectRows, root, rows);

        /// <summary>The check that rolled these conditions on a choice. Null when that choice did not use this exact list.</summary>
        public static ChanceCheck? MatchingEffectRoll(EventChoice? choice, ChanceCheck? root, IList<EventCondition>? rows)
            => MatchingEffectRoll(choice?.EffectGroups, choice?.EffectRows, root, rows);

        public static ChanceCheck? MatchingEffectRoll(IReadOnlyList<EventEffectGroup>? groups, IReadOnlyList<EventEffect>? effects, ChanceCheck? root, IList<EventCondition>? rows)
        {
            if (root == null || rows == null || rows.Count == 0) return null;
            string header = StoryTests.Canonical(rows);
            if (header.Length == 0) return null;
            if (groups != null)
            {
                foreach (var group in groups)
                {
                    if (group == null || string.IsNullOrWhiteSpace(group.Name)) continue;
                    if (!string.Equals(StoryTests.Canonical(group.Conditions), header, StringComparison.OrdinalIgnoreCase))
                        continue;
                    return root.Nest(GroupNest(group.Name));
                }
            }
            if (effects == null) return null;
            for (int i = 0; i < effects.Count; i++)
            {
                var effect = effects[i];
                if (effect == null) continue;
                if (!string.Equals(StoryTests.Canonical(effect.Conditions), header, StringComparison.OrdinalIgnoreCase))
                    continue;
                return root.Nest(RowNest(i));
            }
            return null;
        }

        public static Func<IList<EventCondition>, ChanceCheck?> EffectShare(EventDefinition? ev, ChanceCheck? root)
            => rows => MatchingEffectRoll(ev, root, rows);

        /// <summary>Effects whose branch and own conditions hold. If, else if, and else take the first matching branch.</summary>
        public static List<EventEffect> PassingEffects(Stronghold stronghold, List<EventEffect>? rows, IReadOnlyList<EventEffectGroup>? groups, ChanceCheck? check, int progress, EventMentions? mentions = null, EventClock clock = default)
        {
            var passing = new List<EventEffect>();
            if (rows == null) return passing;
            var active = ActiveGroups(stronghold, groups, check, progress, mentions, clock);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null || row.Kind == EventEffectKind.Comment) continue;
                if (!string.IsNullOrWhiteSpace(row.ConditionGroup)
                    && groups != null
                    && groups.Any(group => group != null && string.Equals(group.Name, row.ConditionGroup, StringComparison.OrdinalIgnoreCase))
                    && !active.Contains(row.ConditionGroup))
                    continue;
                if (Waits(row.Conditions, mentions))
                    continue;
                if (ConditionsPass(stronghold, row.Conditions, check?.Nest(RowNest(i)), progress, mentions, clock))
                    passing.Add(row);
            }
            return passing;
        }

        private static HashSet<string> ActiveGroups(Stronghold stronghold, IReadOnlyList<EventEffectGroup>? groups, ChanceCheck? check, int progress, EventMentions? mentions, EventClock clock)
        {
            var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (groups == null) return active;
            Walk(string.Empty);
            return active;

            void Walk(string parent)
            {
                bool chain = false;
                bool taken = false;
                bool waiting = false;
                foreach (var group in groups)
                {
                    if (group == null || string.IsNullOrWhiteSpace(group.Name)) continue;
                    if (!string.Equals(group.Parent?.Trim() ?? string.Empty, parent, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string name = group.Name.Trim();
                    var scope = check?.Nest(GroupNest(name));
                    bool won = false;
                    switch (group.Clause)
                    {
                        case GroupClause.If:
                            chain = true;
                            if (Waits(group.Conditions, mentions))
                            {
                                waiting = true;
                                taken = false;
                                won = false;
                            }
                            else
                            {
                                waiting = false;
                                taken = ConditionsPass(stronghold, group.Conditions, scope, progress, mentions, clock);
                                won = taken;
                            }
                            break;
                        case GroupClause.ElseIf:
                            if (!chain)
                            {
                                chain = true;
                                if (Waits(group.Conditions, mentions))
                                {
                                    waiting = true;
                                    taken = false;
                                    won = false;
                                }
                                else
                                {
                                    waiting = false;
                                    taken = ConditionsPass(stronghold, group.Conditions, scope, progress, mentions, clock);
                                    won = taken;
                                }
                            }
                            else if (waiting)
                            {
                                won = false;
                            }
                            else if (!taken)
                            {
                                if (Waits(group.Conditions, mentions))
                                {
                                    waiting = true;
                                    won = false;
                                }
                                else
                                {
                                    taken = ConditionsPass(stronghold, group.Conditions, scope, progress, mentions, clock);
                                    won = taken;
                                }
                            }
                            break;
                        case GroupClause.Else:
                            won = !waiting && (!chain || !taken);
                            chain = false;
                            waiting = false;
                            taken = true;
                            break;
                        default:
                            won = !Waits(group.Conditions, mentions)
                                && ConditionsPass(stronghold, group.Conditions, scope, progress, mentions, clock);
                            break;
                    }
                    if (!won) continue;
                    // Lines written in this branch run. Nested branches run as well, when they win.
                    active.Add(name);
                    if (groups.Any(child => child != null && string.Equals(child.Parent?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                        Walk(name);
                }
            }
        }

        private static bool Hold(Stronghold stronghold, EventCondition row, ChanceCheck? check, int index, int? progress, EventMentions? mentions, EventClock clock)
        {
            bool value = RowHolds(stronghold, row, check, index, progress, mentions, clock);
            return row.Invert ? !value : value;
        }

        private static bool RowHolds(Stronghold stronghold, EventCondition row, ChanceCheck? check, int index, int? progress, EventMentions? mentions, EventClock clock)
        {
            if (row.Kind is EventConditionKind.EventTurn or EventConditionKind.TurnsLeft)
                return ClockHolds(row, clock);
            if (row.Kind == EventConditionKind.Tag)
                return TagHolds(row, mentions);
            if (row.Kind == EventConditionKind.Roll)
                return RollHolds(row, mentions);
            if (row.Kind == EventConditionKind.Project)
                return TableRollMath.ProjectIsRunning(stronghold, row.Post, row.Text);
            if (row.Kind == EventConditionKind.Progress)
            {
                if (progress == null) return true;
                if (row.Compare == ConditionCompare.Range)
                    return progress.Value == row.Amount;
                return CompareTo(row.Compare, progress.Value, row.Amount);
            }
            if (row.Compare != ConditionCompare.Range)
            {
                if (row.Kind is EventConditionKind.Building or EventConditionKind.BuildingReady)
                {
                    if (!BestLevel(stronghold, row, out int level)) return false;
                    return CompareTo(row.Compare, level, row.Amount);
                }
                if (TryMeasure(stronghold, row, out int value))
                    return CompareTo(row.Compare, value, row.Amount);
            }
            return ConditionHolds(stronghold, row, check, index);
        }

        private static bool ClockHolds(EventCondition row, EventClock clock)
        {
            if (!clock.Running) return false;
            int value = row.Kind == EventConditionKind.EventTurn
                ? clock.Turn
                : clock.Finite ? clock.Left : EventClock.UntilEnded;
            var compare = row.Compare == ConditionCompare.Range ? ConditionCompare.Equal : row.Compare;
            return CompareTo(compare, value, row.Amount);
        }

        private static bool TryMeasure(Stronghold stronghold, EventCondition row, out int value)
        {
            value = 0;
            switch (row.Kind)
            {
                case EventConditionKind.Morale:
                    value = stronghold.CurrentMorale;
                    return true;
                case EventConditionKind.Reputation:
                    value = stronghold.Reputation;
                    return true;
                case EventConditionKind.Population:
                    value = stronghold.NPCs?.Count(n => n.IsAlive) ?? 0;
                    return true;
                case EventConditionKind.TradeRoutes:
                    value = stronghold.TradeRoutes?.Count(r => r.Status == TradeRouteStatus.Open) ?? 0;
                    return true;
                case EventConditionKind.Resource:
                    value = stronghold.Resources?.Find(r => r.Type == row.Resource)?.Amount ?? 0;
                    return true;
                case EventConditionKind.Starving:
                    value = StarvingCount(stronghold);
                    return true;
                case EventConditionKind.Week:
                    value = stronghold.CurrentWeek;
                    return true;
                case EventConditionKind.People:
                    value = CountMatchingPeople(stronghold, row);
                    return true;
                default:
                    return false;
            }
        }

        private static bool BestLevel(Stronghold stronghold, EventCondition row, out int level)
        {
            level = 0;
            if (stronghold.Buildings == null || string.IsNullOrWhiteSpace(row.Text)) return false;
            bool ready = row.Kind == EventConditionKind.BuildingReady;
            int best = -1;
            foreach (var building in stronghold.Buildings)
            {
                if (building == null || !string.Equals(building.TypeName, row.Text, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (ready ? !BuildingReady(building) : !BuildingStands(building)) continue;
                if (building.Level > best) best = building.Level;
            }
            if (best < 0) return false;
            level = best;
            return true;
        }

        private static bool Waits(IList<EventCondition>? rows, EventMentions? mentions) =>
            RollPending(rows, mentions) || BuildingPending(rows, mentions);

        /// <summary>
        /// A test of a particular building waits until some building has been named.
        /// {building.count} and {buildings} already have a value when nothing was hit.
        /// </summary>
        private static bool BuildingPending(IList<EventCondition>? rows, EventMentions? mentions)
        {
            if (rows == null || mentions == null || mentions.Buildings.Count > 0) return false;
            foreach (var row in rows)
            {
                if (row?.Kind != EventConditionKind.Tag || string.IsNullOrWhiteSpace(row.Text)) continue;
                string text = row.Text;
                if (text.IndexOf("{building", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (text.IndexOf("{building.count", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (text.IndexOf("{buildings", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                return true;
            }
            return false;
        }

        private static bool RollPending(IList<EventCondition>? rows, EventMentions? mentions)
        {
            if (rows == null) return false;
            foreach (var row in rows)
            {
                if (row?.Kind != EventConditionKind.Roll) continue;
                if (FindRoll(row, mentions) == null) return true;
            }
            return false;
        }

        private static bool RollHolds(EventCondition row, EventMentions? mentions)
        {
            var match = FindRoll(row, mentions);
            if (match == null) return false;
            string mode = row.Value?.Trim() ?? string.Empty;
            if (mode.Equals("failure", StringComparison.OrdinalIgnoreCase))
                return !match.Success;
            if (mode.Equals("total", StringComparison.OrdinalIgnoreCase))
            {
                var compare = row.Compare == ConditionCompare.Range ? ConditionCompare.GreaterOrEqual : row.Compare;
                return CompareTo(compare, match.Total, row.Amount);
            }
            return match.Success;
        }

        private static TableRollResult? FindRoll(EventCondition row, EventMentions? mentions)
        {
            var rolls = mentions?.TableRolls;
            if (rolls == null || rolls.Count == 0) return null;
            if (string.IsNullOrWhiteSpace(row.Text)) return rolls[^1];
            return rolls.LastOrDefault(roll => string.Equals(roll.Name, row.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static bool TagHolds(EventCondition row, EventMentions? mentions)
        {
            string actual = EventText.Read(row.Text, mentions);
            var compare = row.Compare == ConditionCompare.Range ? ConditionCompare.Equal : row.Compare;
            if (!string.IsNullOrEmpty(row.Value))
                return CompareText(compare, actual, row.Value);
            if (int.TryParse(actual?.Trim(), out int live))
                return CompareTo(compare, live, row.Amount);
            return CompareText(compare, actual, row.Amount.ToString());
        }

        private static bool CompareText(ConditionCompare compare, string? left, string? right)
        {
            int order = string.Compare(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
            return compare switch
            {
                ConditionCompare.Equal => order == 0,
                ConditionCompare.NotEqual => order != 0,
                ConditionCompare.Greater => order > 0,
                ConditionCompare.GreaterOrEqual => order >= 0,
                ConditionCompare.Less => order < 0,
                ConditionCompare.LessOrEqual => order <= 0,
                _ => false
            };
        }

        private static bool CompareTo(ConditionCompare compare, int value, int amount) => compare switch
        {
            ConditionCompare.Equal => value == amount,
            ConditionCompare.NotEqual => value != amount,
            ConditionCompare.Greater => value > amount,
            ConditionCompare.GreaterOrEqual => value >= amount,
            ConditionCompare.Less => value < amount,
            ConditionCompare.LessOrEqual => value <= amount,
            ConditionCompare.Odd => value % 2 != 0,
            ConditionCompare.Even => value % 2 == 0,
            _ => true
        };

        private static bool SkipRight(bool left, ConditionLink link) => link switch
        {
            ConditionLink.And => !left,
            ConditionLink.Or => left,
            ConditionLink.Nand => !left,
            ConditionLink.Nor => left,
            _ => false
        };

        private static bool Skipped(bool left, ConditionLink link) => link switch
        {
            ConditionLink.Nand => true,
            ConditionLink.Nor => false,
            _ => left
        };

        private static bool Join(bool left, ConditionLink link, bool right) => link switch
        {
            ConditionLink.Or => left || right,
            ConditionLink.Nand => !(left && right),
            ConditionLink.Nor => !(left || right),
            ConditionLink.Xor => left ^ right,
            _ => left && right
        };

        public static string WhyNot(Stronghold stronghold, EventDefinition ev)
        {
            if (ev == null) return "That event is missing.";
            ev.Normalize();
            if (!ev.Enabled) return "It is off the random table. You can still trigger it.";
            if (stronghold.ActiveEvents?.Any(a => a.TemplateId == ev.Id) == true)
                return "It is already running.";
            if (!EventPlaces.HasMatch(stronghold, ev.SettlementPick))
                return "No settlement of the right kind is available. You can still trigger it.";
            if (!ConditionsMet(stronghold, ev.Conditions, ChanceCheck.ForWeek(stronghold, ev.Id, record: false)))
                return "The stronghold does not meet this event's conditions. You can still trigger it.";
            return string.Empty;
        }

        private static int CountNpcType(Stronghold stronghold, string typeName)
        {
            if (!Enum.TryParse<NPCType>(typeName, true, out var type)) return 0;
            return stronghold.NPCs?.Count(n => n.IsAlive && n.Type == type) ?? 0;
        }

        /// <summary>Living people who match every fact on the row. Dead is counted only when the row asks for the dead.</summary>
        private static int CountMatchingPeople(Stronghold stronghold, EventCondition row) =>
            stronghold.NPCs?.Count(npc => PersonMatches(stronghold, npc, row)) ?? 0;

        private static bool PersonMatches(Stronghold stronghold, NPC npc, EventCondition row)
        {
            if (npc == null) return false;
            bool wantDead = row.Health == PersonHealth.Dead;
            if (wantDead)
            {
                if (npc.IsAlive) return false;
            }
            else if (!npc.IsAlive)
                return false;

            if (!string.IsNullOrWhiteSpace(row.Text))
            {
                if (!Enum.TryParse(row.Text.Trim(), true, out NPCType wanted) || npc.Type != wanted)
                    return false;
            }

            if (!WhereMatches(stronghold, npc, row)) return false;
            if (!HealthMatches(npc, row.Health)) return false;

            if (!string.IsNullOrWhiteSpace(row.Skill))
            {
                int need = row.SkillLevel > 0 ? row.SkillLevel : 1;
                if (SkillLevel(npc, row.Skill) < need) return false;
            }
            if (row.PersonLevel > 0 && npc.Level < row.PersonLevel) return false;
            if (!string.IsNullOrWhiteSpace(row.Trait))
            {
                if (!Enum.TryParse(row.Trait.Trim(), true, out NPCTraitType trait) || !npc.HasTrait(trait))
                    return false;
            }
            return true;
        }

        private static int SkillLevel(NPC npc, string name)
        {
            if (npc.Skills == null) return 0;
            string wanted = name.Trim();
            var skill = npc.Skills.FirstOrDefault(s => s != null && string.Equals(s.Name, wanted, StringComparison.OrdinalIgnoreCase));
            return skill?.Level ?? 0;
        }

        private static bool WhereMatches(Stronghold stronghold, NPC npc, EventCondition row)
        {
            switch (row.Where)
            {
                case PersonWhere.Available:
                    return !npc.States.Any() && npc.Assignment.Type == AssignmentType.Unassigned;
                case PersonWhere.Assigned:
                    return WorksAt(stronghold, npc, null);
                case PersonWhere.Building:
                    return WorksAt(stronghold, npc, row.Post);
                case PersonWhere.Mission:
                    return npc.Assignment.Type == AssignmentType.Mission;
                default:
                    return true;
            }
        }

        private static bool WorksAt(Stronghold stronghold, NPC npc, string? typeName)
        {
            if (stronghold.Buildings == null) return false;
            foreach (var building in stronghold.Buildings)
            {
                if (building == null) continue;
                if (!string.IsNullOrWhiteSpace(typeName)
                    && !string.Equals(building.TypeName, typeName.Trim(), StringComparison.OrdinalIgnoreCase))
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

        private static bool HealthMatches(NPC npc, PersonHealth health)
        {
            if (health == PersonHealth.Any || health == PersonHealth.Dead) return true;
            bool sick = npc.States.Any(state => state.Type == NPCStateType.Sick);
            bool light = npc.States.Any(state => state.Type == NPCStateType.LightlyInjured);
            bool grave = npc.States.Any(state => state.Type == NPCStateType.GravelyInjured);
            return health switch
            {
                PersonHealth.Well => !sick && !light && !grave,
                PersonHealth.Sick => sick,
                PersonHealth.LightlyInjured => light,
                PersonHealth.GravelyInjured => grave,
                PersonHealth.Injured => light || grave,
                _ => true
            };
        }

        private static EventDefinition PickWeighted(List<EventDefinition> eligible)
        {
            int total = eligible.Sum(t => Math.Max(0, t.Weight));
            if (total <= 0) return eligible[0];
            int roll = Random.Shared.Next(total);
            int cursor = 0;
            foreach (var ev in eligible)
            {
                cursor += Math.Max(0, ev.Weight);
                if (roll < cursor) return ev;
            }
            return eligible[^1];
        }
    }
}
