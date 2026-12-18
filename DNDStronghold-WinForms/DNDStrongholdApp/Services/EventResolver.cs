using System;
using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services
{
    /// <summary>Applies an authored event. The caller writes the journal from the lines returned.</summary>
    public static class EventResolver
    {
        private static readonly NPCType[] TrainedTypes =
        {
            NPCType.Laborer, NPCType.Farmer, NPCType.Militia, NPCType.Scout, NPCType.Artisan
        };

        public static EventResolution Apply(GameStateService game, Stronghold stronghold, EventDefinition ev, EventChoice? choice, List<NPC>? presetArrivals = null, TradeDestination? place = null, string? forcedCulprit = null, string? linkText = null, int progress = 0, ChanceCheck? choiceScope = null, EventMentions? prior = null, EventClock clock = default)
        {
            var result = new EventResolution();
            if (stronghold == null || ev == null) return result;
            ev.Normalize();
            EventPlaces.Apply(result.Mentions, place);
            result.Mentions.Adopt(prior);
            if (place != null)
                EventPlaces.Apply(result.Mentions, place);
            result.Mentions.ForcedCulprit = forcedCulprit?.Trim() ?? string.Empty;
            result.Mentions.LinkText = linkText?.Trim() ?? string.Empty;
            var opening = choice == null && choiceScope != null
                ? choiceScope
                : ChanceCheck.ForWeek(stronghold, ev.Id, record: true);

            if (choice == null)
            {
                result.FromRows = true;
                ApplyListed(game, stronghold, ev, ev.EffectRows, ev.EffectGroups, opening, progress, result, choice: false, clock, laterWeek: false);
                if (presetArrivals != null)
                {
                    AddArrivals(stronghold, presetArrivals, result.Lines);
                    NoteJoined(result, presetArrivals);
                }
            }
            else
            {
                var scope = choiceScope ?? opening.Nest("choice:" + choice.Id);
                if (!string.IsNullOrWhiteSpace(choice.Label))
                    result.Lines.Add("Choice: " + choice.Label.Trim());
                if (!string.IsNullOrWhiteSpace(choice.ResultText))
                    result.Lines.Add(choice.ResultText.Trim());
                ApplyListed(game, stronghold, ev, choice.EffectRows, choice.EffectGroups, scope, progress, result, choice: true, clock, laterWeek: false);
                if (!string.IsNullOrWhiteSpace(choice.MissionNote))
                    result.Lines.Add("Mission opportunity: " + choice.MissionNote.Trim());
                result.FromRows = true;
            }

            var normalized = EventFollowUp.NormalizeList(result.FollowUps.ToList());
            result.FollowUps.Clear();
            result.FollowUps.AddRange(normalized);
            return result;
        }

        private static EventDefinition ScratchOf(EventDefinition ev, List<EventEffect> rows)
        {
            var scratch = new EventDefinition
            {
                Kind = ev.Kind,
                CriminalCategory = ev.CriminalCategory,
                Conditions = new EventConditions(),
                EffectRows = rows
            };
            EventRows.ProjectEffects(scratch);
            return scratch;
        }

        /// <summary>
        /// Applies effects up to the next table roll, asks for the face, then continues.
        /// A branch that tests the roll waits until that face has been entered.
        /// </summary>
        /// <summary>Applies the ongoing program of an event that is already past its first week.</summary>
        public static EventResolution ApplyOngoing(GameStateService game, Stronghold stronghold, ActiveStrongholdEvent active, EventClock clock)
        {
            var result = new EventResolution();
            if (game == null || stronghold == null || active?.OngoingEffects == null || active.OngoingEffects.Count == 0)
                return result;
            var shell = new EventDefinition
            {
                Id = string.IsNullOrWhiteSpace(active.TemplateId) ? active.Id : active.TemplateId,
                Name = string.IsNullOrWhiteSpace(active.Name) ? "Event" : active.Name,
                Kind = active.Kind,
                Listed = true
            };
            var check = ChanceCheck.ForWeek(stronghold, shell.Id + ":on:" + clock.Turn, record: true);
            ApplyListed(game, stronghold, shell, active.OngoingEffects, active.OngoingGroups, check, 0, result, choice: false, clock, laterWeek: true);
            var normalized = EventFollowUp.NormalizeList(result.FollowUps.ToList());
            result.FollowUps.Clear();
            result.FollowUps.AddRange(normalized);
            return result;
        }

        private static void ApplyListed(GameStateService game, Stronghold stronghold, EventDefinition ev, List<EventEffect>? rows, List<EventEffectGroup>? groups, ChanceCheck check, int progress, EventResolution result, bool choice, EventClock clock, bool laterWeek)
        {
            var source = rows ?? new List<EventEffect>();
            var applied = new HashSet<EventEffect>();
            var asked = new HashSet<EventEffect>();
            for (int guard = 0; guard < 12; guard++)
            {
                var passing = EventService.PassingEffects(stronghold, source, groups, check, progress, result.Mentions, clock);
                int nextRollAt = int.MaxValue;
                EventEffect? nextRoll = null;
                for (int i = 0; i < source.Count; i++)
                {
                    var row = source[i];
                    if (row == null || row.Kind != EventEffectKind.TableRoll || asked.Contains(row)) continue;
                    if (!passing.Contains(row)) continue;
                    nextRoll = row;
                    nextRollAt = i;
                    break;
                }

                var batch = new List<EventEffect>();
                for (int i = 0; i < source.Count && i < nextRollAt; i++)
                {
                    var row = source[i];
                    if (row == null || row.Kind == EventEffectKind.TableRoll || applied.Contains(row)) continue;
                    if (!passing.Contains(row)) continue;
                    batch.Add(row);
                    applied.Add(row);
                }
                if (batch.Count > 0)
                    ApplyBatch(game, stronghold, ev, batch, result, choice, laterWeek);
                if (nextRoll == null)
                {
                    if (batch.Count == 0) break;
                    continue;
                }
                AskTableRoll(game, stronghold, ev, nextRoll, result, choice, laterWeek, clock);
                asked.Add(nextRoll);
            }
        }

        private static void AskTableRoll(GameStateService game, Stronghold stronghold, EventDefinition ev, EventEffect row, EventResolution result, bool choice, bool laterWeek, EventClock clock)
        {
            var spec = row.Roll ?? new TableRollSpec();
            spec.Prepare();
            var asked = game.AskTableRoll(stronghold, spec, clock);
            var answer = asked.Result;
            result.Mentions.TableRolls ??= new List<TableRollResult>();
            result.Mentions.TableRolls.Add(answer);
            result.Lines.Add(answer.Sentence());
            if (asked.Lines.Count > 0)
                result.Lines.Add(string.Join(", ", asked.Lines.Select(line => line.Label + " " + Signed(line.Amount))) + ".");
            string note = answer.Success ? asked.Spec.SuccessNote : asked.Spec.FailureNote;
            if (!string.IsNullOrWhiteSpace(note))
                result.Lines.Add(note.Trim());
            var effects = answer.Success ? asked.Spec.SuccessEffects : asked.Spec.FailureEffects;
            if (effects == null || effects.Count == 0) return;
            var follow = effects.Where(effect => effect != null && effect.Kind != EventEffectKind.TableRoll).ToList();
            if (follow.Count > 0)
                ApplyBatch(game, stronghold, ev, follow, result, choice, laterWeek);
        }

        private static void ApplyBatch(GameStateService game, Stronghold stronghold, EventDefinition ev, List<EventEffect> batch, EventResolution result, bool choice, bool laterWeek)
        {
            var progress = batch.LastOrDefault(row => row.Kind == EventEffectKind.Progress);
            if (progress != null)
            {
                result.HasProgress = true;
                result.Progress = Math.Max(0, progress.Amount);
            }
            var scratch = ScratchOf(new EventDefinition
            {
                Kind = choice ? EventTemplateKind.Miscellaneous : ev.Kind,
                CriminalCategory = ev.CriminalCategory
            }, batch);
            ApplyEffects(game, stronghold, scratch.OnStart, result);
            if (!choice && ev.Kind == EventTemplateKind.Arrival)
                AddGenerated(stronghold, scratch.Arrival, GenerateArrivals(scratch.Arrival), result);
            if (scratch.SicknessWave && scratch.InitialSick > 0)
            {
                string sick = Infect(stronghold, scratch.InitialSick, laterWeek ? "fall ill" : "fall ill in the first wave", result.Mentions);
                if (!string.IsNullOrEmpty(sick))
                    result.Lines.Add(sick);
            }
            if (scratch.DiscoveryChancePercent > 0)
            {
                scratch.Kind = EventTemplateKind.Criminal;
                RevealCrime(game, stronghold, scratch, result);
            }
            if (laterWeek)
            {
                if (scratch.WeeklyMorale != 0)
                    result.Lines.Add(game.RecordEventMorale(stronghold, scratch.WeeklyMorale));
                if (scratch.PerceptionModifier != 0)
                    result.PerceptionModifier = scratch.PerceptionModifier;
                if (scratch.WeeklyResources != null)
                    result.WeeklyResources.AddRange(scratch.WeeklyResources.Where(item => item != null && item.Amount != 0));
                if (scratch.FollowUps != null)
                    result.FollowUps.AddRange(scratch.FollowUps);
            }
            else
            {
                MergeOngoing(result, scratch);
                if (choice)
                    FoldRunning(stronghold, ev.Id, scratch, result);
            }
            foreach (var row in batch)
            {
                if (row == null || row.Kind != EventEffectKind.Journal) continue;
                string written = row.Text?.Trim() ?? string.Empty;
                if (written.Length > 0)
                    result.Lines.Add(written);
            }
        }

        private static void MergeOngoing(EventResolution result, EventDefinition scratch)
        {
            result.FromRows = true;
            if (scratch.WeeklyMorale != 0) result.WeeklyMorale = scratch.WeeklyMorale;
            if (scratch.PerceptionModifier != 0) result.PerceptionModifier = scratch.PerceptionModifier;
            if (scratch.SicknessWave && scratch.SickPerWeek != 0) result.SickPerWeek = scratch.SickPerWeek;
            if (scratch.WeeklyResources != null)
                result.WeeklyResources.AddRange(scratch.WeeklyResources.Where(item => item != null && item.Amount != 0));
            if (scratch.FollowUps != null)
                result.FollowUps.AddRange(scratch.FollowUps);
        }

        private static void FoldRunning(Stronghold stronghold, string eventId, EventDefinition scratch, EventResolution result)
        {
            bool weekly = scratch.WeeklyMorale != 0 || scratch.PerceptionModifier != 0
                || (scratch.SicknessWave && scratch.SickPerWeek != 0)
                || scratch.WeeklyResources?.Any(item => item != null && item.Amount != 0) == true;
            if (!weekly) return;
            var active = stronghold.ActiveEvents?.LastOrDefault(item =>
                item != null && item.TemplateId == eventId && (item.UntilRemoved || item.WeeksRemaining > 0));
            if (active == null) return;
            if (scratch.WeeklyMorale != 0)
            {
                active.WeeklyMorale = scratch.WeeklyMorale;
                result.Lines.Add($"Morale {Signed(scratch.WeeklyMorale)} each week this runs.");
            }
            if (scratch.PerceptionModifier != 0)
            {
                active.PerceptionModifier = scratch.PerceptionModifier;
                result.Lines.Add($"Perception {Signed(scratch.PerceptionModifier)} while this lasts.");
            }
            if (scratch.SicknessWave && scratch.SickPerWeek != 0)
            {
                active.SickPerWeek = scratch.SickPerWeek;
                result.Lines.Add($"{scratch.SickPerWeek} more fall ill on each following week.");
            }
            if (scratch.WeeklyResources != null)
            {
                foreach (var item in scratch.WeeklyResources.Where(row => row != null && row.Amount != 0))
                {
                    active.WeeklyResources ??= new List<EventResourceEffect>();
                    var existing = active.WeeklyResources.FirstOrDefault(row => row.ResourceType == item.ResourceType);
                    if (existing == null)
                        active.WeeklyResources.Add(new EventResourceEffect { ResourceType = item.ResourceType, Amount = item.Amount });
                    else
                        existing.Amount = item.Amount;
                }
            }
        }

        public static List<NPC> GenerateArrivals(ArrivalSpec? spec)
        {
            spec ??= new ArrivalSpec();
            spec.Normalize();
            if (spec.MaxCount <= 0 && spec.Leader == null) return new List<NPC>();
            int count = spec.MinCount == spec.MaxCount
                ? spec.MinCount
                : Random.Shared.Next(spec.MinCount, spec.MaxCount + 1);
            var people = new List<NPC>();
            if (spec.Leader != null && count > 0)
            {
                people.Add(MakePerson(spec.Leader, allowTrainedRoll: false));
                count--;
            }
            for (int i = 0; i < count; i++)
                people.Add(MakePerson(spec, allowTrainedRoll: true));
            if (people.Count > 0 && spec.LightInjuryChancePercent > 0
                && Random.Shared.Next(100) < spec.LightInjuryChancePercent)
            {
                var hurt = people.FirstOrDefault(p => !p.Hero) ?? people[0];
                hurt.AddHealthState(NPCStateType.LightlyInjured);
            }
            return people;
        }

        private static NPC MakePerson(ArrivalSpec spec, bool allowTrainedRoll)
        {
            bool trained = allowTrainedRoll
                && string.IsNullOrEmpty(spec.FixedType)
                && Random.Shared.Next(100) < spec.TrainedChancePercent;
            var type = trained
                ? TrainedTypes[Random.Shared.Next(TrainedTypes.Length)]
                : ParseType(spec.FixedType);
            var npc = new NPC(type);
            if (!string.IsNullOrWhiteSpace(spec.Title))
                npc.Title = spec.Title.Trim();
            npc.Level = spec.LevelMin == spec.LevelMax
                ? spec.LevelMin
                : Random.Shared.Next(spec.LevelMin, spec.LevelMax + 1);
            TraitService.AssignRandomTraits(npc);
            npc.GenerateBio();
            if (!string.IsNullOrWhiteSpace(spec.SkillName) && spec.SkillLevel > 0)
                SetSkillAtLeast(npc, spec.SkillName, spec.SkillLevel);
            else if (allowTrainedRoll && Random.Shared.Next(100) < spec.SkillBumpChancePercent)
                BumpMainSkill(npc);
            if (spec.HeroChancePercent > 0 && Random.Shared.Next(100) < spec.HeroChancePercent)
                npc.Hero = true;
            if (spec.SpellcasterChancePercent > 0 && Random.Shared.Next(100) < spec.SpellcasterChancePercent)
            {
                npc.Spellcaster = true;
                if (!string.IsNullOrWhiteSpace(spec.SpellSkill) && spec.SpellSkillLevel > 0)
                    SetSkillAtLeast(npc, spec.SpellSkill, spec.SpellSkillLevel);
                if (spec.CasterLevel > 0)
                    npc.Level = Math.Max(npc.Level, spec.CasterLevel);
            }
            npc.UpdateUpkeepCosts();
            return npc;
        }

        private static NPCType ParseType(string? name)
        {
            if (!string.IsNullOrWhiteSpace(name) && Enum.TryParse<NPCType>(name, true, out var type))
                return type;
            return NPCType.Peasant;
        }

        private static void SetSkillAtLeast(NPC npc, string skillName, int level)
        {
            var skill = npc.Skills.Find(s => string.Equals(s.Name, skillName, StringComparison.OrdinalIgnoreCase));
            if (skill == null) return;
            skill.Level = Math.Max(skill.Level, Math.Clamp(level, 0, 5));
            if (skill.Type == SkillType.Advanced)
                skill.IsLearned = true;
        }

        private static void AddGenerated(Stronghold stronghold, ArrivalSpec? spec, List<NPC> people, EventResolution result)
        {
            spec ??= new ArrivalSpec();
            var stay = new List<NPC>();
            foreach (var npc in people)
            {
                bool leaves = spec.LeaveIfNotCasterChancePercent > 0
                    && !string.IsNullOrWhiteSpace(spec.LeaveEventId)
                    && !npc.Spellcaster
                    && Random.Shared.Next(100) < spec.LeaveIfNotCasterChancePercent;
                if (leaves)
                {
                    result.LeaveEvents.Add(new LinkedEventStart
                    {
                        EventId = spec.LeaveEventId,
                        CulpritName = npc.Name,
                        LinkText = spec.LeaveLinkText
                    });
                    result.Lines.Add("The newcomer is gone by morning.");
                }
                else
                {
                    stay.Add(npc);
                }
            }
            AddArrivals(stronghold, stay, result.Lines);
            NoteJoined(result, stay);
        }

        public static void AddArrivals(Stronghold stronghold, IEnumerable<NPC> people, List<string> lines)
        {
            var arrived = new List<string>();
            foreach (var npc in people)
            {
                if (npc == null) continue;
                if (npc.Traits == null || npc.Traits.Count == 0)
                    TraitService.AssignRandomTraits(npc);
                stronghold.NPCs.Add(npc);
                arrived.Add($"{npc.Name} ({npc.Type})");
            }
            if (arrived.Count == 0) return;
            lines.Add("Arrived: " + string.Join(", ", arrived) + ".");
        }

        public static void NoteJoined(EventResolution? result, IEnumerable<NPC> people)
        {
            if (result == null || people == null) return;
            foreach (var npc in people)
            {
                if (npc == null || string.IsNullOrWhiteSpace(npc.Name)) continue;
                result.JoinedNames.Add(npc.Name);
            }
        }

        public static string Infect(Stronghold stronghold, int count, string verb, EventMentions? mentions = null)
        {
            if (count <= 0) return string.Empty;
            var candidates = Living(stronghold)
                .Where(n => !n.Hero && !n.States.Any(s => s.Type == NPCStateType.Sick))
                .OrderBy(_ => Random.Shared.Next())
                .Take(count)
                .ToList();
            var caught = new List<NPC>();
            foreach (var npc in candidates)
            {
                if (!TraitService.ContractsCertainSickness(npc)) continue;
                npc.AddHealthState(NPCStateType.Sick);
                mentions?.Remember(SnapshotNpc(npc));
                caught.Add(npc);
            }
            if (candidates.Count == 0)
                return "The sickness finds no one new.";
            if (caught.Count == 0)
                return "The sickness does not take hold.";
            return string.Join(", ", caught.Select(n => n.Name)) + " " + verb + ".";
        }

        private static void ApplyEffects(GameStateService game, Stronghold stronghold, EventEffectSet? effects, EventResolution result)
        {
            if (effects == null) return;
            effects.Normalize();
            var lines = result.Lines;
            if (!CanAfford(stronghold, effects.Resources) && !LossesOnly(effects))
            {
                lines.Add("The hold cannot pay.");
                return;
            }

            if (effects.Morale != 0)
                lines.Add(game.RecordEventMorale(stronghold, effects.Morale));
            if (effects.Reputation != 0)
            {
                stronghold.Reputation = Math.Max(0, stronghold.Reputation + effects.Reputation);
                lines.Add($"Reputation {Signed(effects.Reputation)} (now {stronghold.Reputation}).");
            }

            ApplyResources(stronghold, effects.Resources, lines);
            if (effects.RandomBuildingDamage || effects.BuildingDamage > 0)
            {
                int hits = effects.RandomBuildingCount
                    ? Random.Shared.Next(effects.BuildingCountMin, effects.BuildingCountMax + 1)
                    : Math.Max(1, effects.BuildingsToDamage);
                if (hits <= 0)
                    lines.Add("No building is hit.");
                else
                {
                    var already = new HashSet<string>();
                    for (int i = 0; i < hits; i++)
                        DamageOne(game, stronghold, effects, result, already);
                }
            }

            ApplyCasualties(game, stronghold, effects.Casualties, result);
            if (effects.HealCount > 0)
                lines.Add(Heal(stronghold, effects.HealCount, effects.HealTargets));
            if (effects.Offer != null)
                BuyGoods(stronghold, effects.Offer, lines);
            if (!string.IsNullOrWhiteSpace(effects.OpenRouteDestinationId))
                OpenRoute(stronghold, effects.OpenRouteDestinationId, effects.RouteFeeGold, lines);
            if (effects.WaiveSettlementReputation)
            {
                if (string.IsNullOrEmpty(result.Mentions.SettlementId))
                    lines.Add("No settlement was named, so the offer changes nothing.");
                else
                {
                    TradeService.WaiveReputation(stronghold, result.Mentions.SettlementId);
                    lines.Add($"{result.Mentions.SettlementName} will deal with the hold.");
                }
            }
            if (effects.OpenPickedSettlement && !string.IsNullOrEmpty(result.Mentions.SettlementId))
                OpenRoute(stronghold, result.Mentions.SettlementId, effects.RouteFeeGold, lines);
            if (effects.Arrivals != null)
                AddGenerated(stronghold, effects.Arrivals, GenerateArrivals(effects.Arrivals), result);
            ApplyTags(stronghold, effects, lines);
        }

        private static void ApplyTags(Stronghold stronghold, EventEffectSet effects, List<string> lines)
        {
            stronghold.StoryTags = StoryTag.NormalizeList(stronghold.StoryTags);
            foreach (var tag in effects.AddTags)
            {
                if (StoryTag.Has(stronghold.StoryTags, tag)) continue;
                stronghold.StoryTags.Add(tag);
                lines.Add($"Marked: {tag}.");
            }
            foreach (var tag in effects.RemoveTags)
            {
                int index = stronghold.StoryTags.FindIndex(existing => StoryTag.Same(existing, tag));
                if (index < 0) continue;
                string removed = stronghold.StoryTags[index];
                stronghold.StoryTags.RemoveAt(index);
                lines.Add($"Mark removed: {removed}.");
            }
        }

        /// <summary>A fire spoiling stores should empty them, not refuse the whole result. A purchase still has to be paid.</summary>
        private static bool LossesOnly(EventEffectSet effects)
        {
            if (effects.Offer != null || effects.RouteFeeGold > 0) return false;
            if (!string.IsNullOrEmpty(effects.OpenRouteDestinationId) || effects.OpenPickedSettlement) return false;
            if (effects.Resources == null) return true;
            return effects.Resources.All(item => item == null || item.Amount <= 0);
        }

        private static bool CanAfford(Stronghold stronghold, List<EventResourceEffect>? costs)
        {
            if (costs == null) return true;
            foreach (var effect in costs)
            {
                if (effect == null || effect.Amount >= 0) continue;
                var resource = stronghold.Resources?.Find(r => r.Type == effect.ResourceType);
                if (resource == null || resource.Amount < Math.Abs(effect.Amount))
                    return false;
            }
            return true;
        }

        private static void RevealCrime(GameStateService game, Stronghold stronghold, EventDefinition ev, EventResolution result)
        {
            var lines = result.Lines;
            if (ev.Kind != EventTemplateKind.Criminal || ev.DiscoveryChancePercent <= 0)
                return;
            if (Random.Shared.Next(100) >= ev.DiscoveryChancePercent)
                return;

            lines.Add(ev.CriminalCategory switch
            {
                CriminalCategory.Sabotage => "This was no accident. It was sabotage.",
                CriminalCategory.Theft => "The loss was theft.",
                CriminalCategory.Contraband => "Contraband was found.",
                CriminalCategory.Spying => "A spy was uncovered.",
                CriminalCategory.Altercation => "The fight was started on purpose.",
                _ => "A crime was uncovered."
            });

            if (ev.DiscoveredMorale != 0)
                lines.Add(game.RecordEventMorale(stronghold, ev.DiscoveredMorale));
            if (ev.DiscoveredReputation != 0)
            {
                stronghold.Reputation = Math.Max(0, stronghold.Reputation + ev.DiscoveredReputation);
                lines.Add($"Reputation {Signed(ev.DiscoveredReputation)} (now {stronghold.Reputation}).");
            }

            if (!string.IsNullOrEmpty(result.Mentions.ForcedCulprit))
            {
                result.Mentions.Culprit = result.Mentions.ForcedCulprit;
                lines.Add($"The trail leads to {result.Mentions.Culprit}.");
            }
            else if (string.IsNullOrEmpty(result.Mentions.LinkText) && ev.CaptureChancePercent > 0 && Random.Shared.Next(100) < ev.CaptureChancePercent)
            {
                string name = new NPC(NPCType.Peasant).Name;
                result.Mentions.Culprit = name;
                lines.Add($"A culprit was caught: {name}, a stranger.");
            }
            else if (string.IsNullOrEmpty(result.Mentions.LinkText) && ev.CaptureChancePercent > 0)
            {
                lines.Add("The culprit got away.");
            }

            if (!string.IsNullOrEmpty(result.Mentions.LinkText))
                lines.Add($"This is tied to {result.Mentions.LinkText}.");
        }

        private static void ApplyResources(Stronghold stronghold, List<EventResourceEffect> effects, List<string> lines)
        {
            foreach (var effect in effects)
            {
                if (effect.Amount == 0) continue;
                var resource = stronghold.Resources.Find(r => r.Type == effect.ResourceType);
                if (resource == null) continue;
                int before = resource.Amount;
                resource.Amount = Math.Max(0, before + effect.Amount);
                if (effect.ResourceType == ResourceType.Gold)
                    stronghold.Treasury = resource.Amount;
                int actual = resource.Amount - before;
                if (actual == 0 && effect.Amount < 0)
                    lines.Add($"{effect.ResourceType} was already gone.");
                else
                    lines.Add($"{effect.ResourceType} {Signed(actual)}.");
            }
        }

        private static void DamageOne(GameStateService game, Stronghold stronghold, EventEffectSet effects, EventResolution result, HashSet<string> already)
        {
            var lines = result.Lines;
            string typeName = effects.DamageBuildingType;
            var building = EventService.PickDamageTarget(stronghold, typeName, already);
            if (building == null)
            {
                string which = string.IsNullOrWhiteSpace(typeName) ? "No standing building" : $"No standing {typeName}";
                lines.Add($"{which} was there to take the damage.");
                return;
            }
            if (!string.IsNullOrEmpty(building.Id))
                already.Add(building.Id);

            int amount = effects.RandomBuildingDamage
                ? Random.Shared.Next(effects.BuildingDamageMin, effects.BuildingDamageMax + 1)
                : effects.BuildingDamage;
            string buildingName = string.IsNullOrWhiteSpace(building.Name) ? building.TypeName : building.Name;
            if (amount <= 0)
            {
                lines.Add($"{buildingName} is caught in it but takes no damage.");
                result.Mentions.Buildings.Add(SnapshotBuilding(building, 0));
                return;
            }

            var cancelled = building.Damage(amount);
            if (cancelled != null)
                game.ReleaseTradeOccupancy(cancelled);
            TradeService.ReconcileOccupancy(stronghold);

            bool outOfService = building.ConstructionStatus == BuildingStatus.Damaged;
            string sentence = outOfService
                ? $"{buildingName} takes {amount} damage and is out of service until repaired (condition {building.Condition})."
                : $"{buildingName} takes {amount} damage (condition {building.Condition}).";
            if (cancelled != null)
                sentence += $" {cancelled.Name} there is abandoned.";
            lines.Add(sentence);
            game.NoteBuildingDamage(buildingName, sentence);
            result.Mentions.Buildings.Add(SnapshotBuilding(building, amount));
        }

        private static void ApplyCasualties(GameStateService game, Stronghold stronghold, CasualtySpec spec, EventResolution result)
        {
            if (spec == null) return;
            int count = spec.RandomCount
                ? Random.Shared.Next(spec.CountMin, spec.CountMax + 1)
                : spec.Count;
            if (count <= 0) return;
            var lines = result.Lines;
            var pool = Pool(stronghold, spec.Pool);
            if (spec.OnlyFromDamagedBuildings)
            {
                var hit = new HashSet<string>(result.Mentions.Buildings.Select(b => b.Id).Where(id => !string.IsNullOrEmpty(id)));
                var buildings = stronghold.Buildings?.Where(b => b.Id != null && hit.Contains(b.Id)).ToList() ?? new List<Building>();
                pool = pool.Where(n => buildings.Any(b => WorksAt(n, b)));
            }
            var chosen = pool.OrderBy(_ => Random.Shared.Next()).Take(count).ToList();
            if (chosen.Count == 0)
            {
                lines.Add(spec.OnlyFromDamagedBuildings
                    ? "No one in the buildings that were hit was there to be hurt."
                    : "No one in that group was there to be hurt.");
                return;
            }

            foreach (var npc in chosen)
            {
                int roll = Random.Shared.Next(100);
                if (roll < spec.DeathChance)
                {
                    var mention = SnapshotNpc(npc);
                    mention.Health = "dead";
                    mention.Status = "dead";
                    string name = npc.Name;
                    game.KillNpc(npc);
                    result.Mentions.Remember(mention);
                    lines.Add($"{name} is killed.");
                }
                else if (roll < spec.DeathChance + spec.GraveChance)
                {
                    npc.AddHealthState(NPCStateType.GravelyInjured);
                    result.Mentions.Remember(SnapshotNpc(npc));
                    lines.Add($"{npc.Name} is gravely injured.");
                }
                else if (roll < spec.DeathChance + spec.GraveChance + spec.LightChance)
                {
                    npc.AddHealthState(NPCStateType.LightlyInjured);
                    result.Mentions.Remember(SnapshotNpc(npc));
                    lines.Add($"{npc.Name} is lightly injured.");
                }
                else if (roll < spec.DeathChance + spec.GraveChance + spec.LightChance + TraitService.SicknessChance(npc, spec.SickChance))
                {
                    npc.AddHealthState(NPCStateType.Sick);
                    result.Mentions.Remember(SnapshotNpc(npc));
                    lines.Add($"{npc.Name} falls ill.");
                }
            }
        }

        private static bool WorksAt(NPC npc, Building building)
        {
            if (npc == null || building == null || string.IsNullOrEmpty(building.Id)) return false;
            if (building.AssignedWorkers != null && building.AssignedWorkers.Contains(npc.Id)) return true;
            if (building.DedicatedConstructionCrew != null && building.DedicatedConstructionCrew.Contains(npc.Id)) return true;
            if (building.CurrentProject?.AssignedWorkers != null && building.CurrentProject.AssignedWorkers.Contains(npc.Id)) return true;
            return npc.Assignment != null
                && npc.Assignment.TargetId == building.Id
                && npc.Assignment.Type is AssignmentType.Building or AssignmentType.Project;
        }

        private static BuildingMention SnapshotBuilding(Building building, int damage)
        {
            return new BuildingMention
            {
                Id = building.Id ?? string.Empty,
                Name = string.IsNullOrWhiteSpace(building.Name) ? building.TypeName : building.Name,
                Type = building.TypeName ?? string.Empty,
                Condition = building.Condition,
                Damage = damage,
                Status = BuildingStatusWord(building.ConstructionStatus),
                Level = building.Level
            };
        }

        private static NpcMention SnapshotNpc(NPC npc)
        {
            string assignment = npc.Assignment == null
                || npc.Assignment.Type == AssignmentType.Unassigned
                || string.IsNullOrWhiteSpace(npc.Assignment.TargetName)
                ? "unassigned"
                : npc.Assignment.TargetName;
            return new NpcMention
            {
                Id = npc.Id ?? string.Empty,
                Name = string.IsNullOrWhiteSpace(npc.Name) ? "someone" : npc.Name,
                Title = npc.Title ?? string.Empty,
                Type = npc.Type.ToString().ToLowerInvariant(),
                Gender = npc.Gender.ToString().ToLowerInvariant(),
                Age = npc.Age.ToString(),
                Status = NpcStatusWord(npc),
                Health = HealthWord(npc),
                Hunger = HungerWord(npc.HungerState),
                Assignment = assignment
            };
        }

        private static string BuildingStatusWord(BuildingStatus status) => status switch
        {
            BuildingStatus.Complete => "standing",
            BuildingStatus.Damaged => "damaged",
            BuildingStatus.Repairing => "under repair",
            BuildingStatus.Upgrading => "being upgraded",
            BuildingStatus.UnderConstruction => "under construction",
            BuildingStatus.Planning => "planned",
            _ => status.ToString().ToLowerInvariant()
        };

        private static string NpcStatusWord(NPC npc)
        {
            if (!npc.IsAlive) return "dead";
            return npc.Status switch
            {
                NPCStatus.Available => "available",
                NPCStatus.BuildingAssigned => "assigned to a building",
                NPCStatus.ProjectAssigned => "assigned to a project",
                NPCStatus.Training => "training",
                NPCStatus.OnMission => "on a mission",
                NPCStatus.Unavailable => "unavailable",
                _ => npc.Status.ToString().ToLowerInvariant()
            };
        }

        private static string HealthWord(NPC npc)
        {
            if (!npc.IsAlive) return "dead";
            if (npc.States.Any(s => s.Type == NPCStateType.GravelyInjured)) return "gravely injured";
            if (npc.States.Any(s => s.Type == NPCStateType.LightlyInjured)) return "lightly injured";
            if (npc.States.Any(s => s.Type == NPCStateType.Sick)) return "sick";
            return "well";
        }

        private static string HungerWord(HungerStatus hunger) => hunger switch
        {
            HungerStatus.Hungry => "hungry",
            HungerStatus.Starving => "starving",
            _ => "well fed"
        };

        private static string Heal(Stronghold stronghold, int count, List<string>? targets)
        {
            var lines = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string id = targets != null && i < targets.Count ? targets[i] : string.Empty;
                if (!string.IsNullOrWhiteSpace(id))
                {
                    var named = stronghold.NPCs?.FirstOrDefault(n => n.Id == id);
                    if (named == null)
                        lines.Add("The chosen person is no longer in the hold.");
                    else if (!EventService.CanEventHeal(stronghold, named))
                        lines.Add($"{named.Name} did not need healing.");
                    else
                        lines.Add(ApplyEventHeal(named));
                    continue;
                }

                var pool = EventService.HealCandidates(stronghold);
                if (pool.Count == 0)
                    lines.Add("There was no one to heal.");
                else
                    lines.Add(ApplyEventHeal(pool[Random.Shared.Next(pool.Count)]));
            }
            return string.Join(" ", lines);
        }

        private static string ApplyEventHeal(NPC npc)
        {
            var reasons = new List<string>();
            if (npc.States.Any(s => s.Type == NPCStateType.GravelyInjured))
            {
                npc.RemoveHealthState(NPCStateType.GravelyInjured);
                reasons.Add("gravely injured");
            }
            if (npc.States.Any(s => s.Type == NPCStateType.LightlyInjured))
            {
                npc.RemoveHealthState(NPCStateType.LightlyInjured);
                reasons.Add("lightly injured");
            }
            if (npc.Hero && npc.MaxHitPoints > 0 && npc.HitPoints < npc.MaxHitPoints)
            {
                npc.HitPoints = npc.MaxHitPoints;
                reasons.Add("hit points");
            }
            return $"Healed {npc.Name} ({string.Join(", ", reasons)}).";
        }

        private static void BuyGoods(Stronghold stronghold, GoodsOffer offer, List<string> lines)
        {
            var gold = stronghold.Resources.Find(r => r.Type == ResourceType.Gold);
            var good = stronghold.Resources.Find(r => r.Type == offer.ResourceType);
            if (gold == null || good == null || offer.ResourceType == ResourceType.Gold)
            {
                lines.Add("The goods could not be bought.");
                return;
            }
            if (gold.Amount < offer.GoldCost)
            {
                lines.Add($"The offer of {offer.Amount} {offer.ResourceType} for {offer.GoldCost} gold cannot be paid.");
                return;
            }
            gold.Amount -= offer.GoldCost;
            stronghold.Treasury = gold.Amount;
            good.Amount += offer.Amount;
            lines.Add($"Bought {offer.Amount} {offer.ResourceType} for {offer.GoldCost} gold.");
        }

        private static void OpenRoute(Stronghold stronghold, string destinationId, int feeGold, List<string> lines)
        {
            var catalog = TradeDestinationService.GetInstance().GetDestinations();
            TradeDestination? dest = null;
            if (destinationId == "*")
            {
                dest = catalog.FirstOrDefault(d =>
                    !TradeService.ReputationBlocks(stronghold, d)
                    && !TradeService.HasOpenRouteTo(stronghold, d.Id));
            }
            else
            {
                dest = catalog.FirstOrDefault(d => d.Id == destinationId);
            }

            if (dest == null)
            {
                lines.Add("No settlement is ready to open a route.");
                return;
            }
            if (TradeService.HasOpenRouteTo(stronghold, dest.Id))
            {
                lines.Add($"A route to {dest.Name} is already open.");
                return;
            }
            if (TradeService.ReputationBlocks(stronghold, dest))
            {
                lines.Add($"{dest.Name} will not deal with the hold yet (reputation {dest.MinReputation} required).");
                return;
            }

            if (feeGold > 0)
            {
                var gold = stronghold.Resources.Find(r => r.Type == ResourceType.Gold);
                if (gold == null || gold.Amount < feeGold)
                {
                    lines.Add($"The route to {dest.Name} asks {feeGold} gold, which the hold cannot pay.");
                    return;
                }
                gold.Amount -= feeGold;
                stronghold.Treasury = gold.Amount;
                lines.Add($"Paid {feeGold} gold.");
            }

            var route = TradeService.CreateRoute(
                dest, ProjectResultTier.Success, stronghold.CurrentWeek, stronghold.YearsSinceFoundation);
            stronghold.TradeRoutes ??= new List<TradeRoute>();
            stronghold.TradeRoutes.Add(route);
            lines.Add($"A trade route to {dest.Name} is open.");
        }

        private static IEnumerable<NPC> Pool(Stronghold stronghold, CasualtyPool pool)
        {
            var people = Living(stronghold).Where(n => !n.Hero);
            return pool switch
            {
                CasualtyPool.GuardsAndMilitia => people.Where(n =>
                    n.Type == NPCType.Militia
                    || n.Title.Contains("guard", StringComparison.OrdinalIgnoreCase)
                    || n.Title.Contains("militia", StringComparison.OrdinalIgnoreCase)),
                CasualtyPool.AssignedWorkers => people.Where(n =>
                    n.Assignment != null && n.Assignment.Type != AssignmentType.Unassigned),
                _ => people
            };
        }

        private static IEnumerable<NPC> Living(Stronghold stronghold) =>
            stronghold.NPCs?.Where(n => n != null && n.IsAlive) ?? Enumerable.Empty<NPC>();

        private static void BumpMainSkill(NPC npc)
        {
            string skill = npc.Type switch
            {
                NPCType.Laborer => "Construction",
                NPCType.Farmer => "Farming",
                NPCType.Militia => "Combat",
                NPCType.Scout => "Survival",
                NPCType.Artisan => "Crafting",
                NPCType.Merchant => "Trade",
                NPCType.Scholar => "Lore",
                NPCType.Administrator => "Administration",
                _ => "Labor"
            };
            var found = npc.Skills.Find(s => s.Name == skill);
            if (found == null) return;
            found.Level = Math.Min(2, found.Level + 1);
        }

        public static string Signed(int value) => value > 0 ? $"+{value}" : value.ToString();
    }
}
