using System;
using System.Collections.Generic;
using System.Linq;

namespace DNDStrongholdApp.Models
{
    /// <summary>Inserts, nests, and removes lines in the effect program. Names stay hidden.</summary>
    public static class EffectOutline
    {
        public static EventEffectGroup InsertIf(List<EventEffectGroup> groups, ScriptLine? at, List<EventEffect>? effects = null)
        {
            var current = at?.Group;
            bool after = at?.Role == ScriptRole.Close && current != null;
            string? parent = after || current == null ? current?.Parent : current.Name;
            var anchor = after && current != null ? ChainEnd(groups, current) : current;
            int atIndex = after && anchor != null ? IndexAfter(groups, anchor) : groups.Count;
            return Insert(groups, GroupClause.If, parent, atIndex, effects);
        }

        public static EventEffectGroup InsertAlternative(List<EventEffectGroup> groups, ScriptLine? at, bool elseIf, List<EventEffect>? effects = null)
        {
            var current = at?.Group ?? LastSibling(groups, null);
            if (current == null)
                return Insert(groups, elseIf ? GroupClause.ElseIf : GroupClause.Else, null, groups.Count, effects);
            var siblings = Siblings(groups, current.Parent);
            int index = siblings.IndexOf(current);
            int end = index < 0 ? siblings.Count - 1 : index;
            while (end + 1 < siblings.Count && siblings[end + 1].Clause is GroupClause.ElseIf or GroupClause.Else)
                end++;
            var anchor = end >= 0 && end < siblings.Count ? siblings[end] : current;
            if (anchor.Clause == GroupClause.Else)
            {
                if (!elseIf) return anchor;
                return Insert(groups, GroupClause.ElseIf, current.Parent, groups.IndexOf(anchor), effects);
            }
            var clause = elseIf ? GroupClause.ElseIf : GroupClause.Else;
            return Insert(groups, clause, current.Parent, IndexAfter(groups, anchor), effects);
        }

        public static EventEffectGroup PrepareCondition(List<EventEffectGroup> groups, List<EventEffect> effects, ScriptLine? at)
        {
            if (at?.Group != null)
                return at.Group;
            var created = InsertIf(groups, at, effects);
            if (at?.Effect != null && string.IsNullOrWhiteSpace(at.Effect.ConditionGroup))
                at.Effect.ConditionGroup = created.Name;
            return created;
        }

        public static void UndoCondition(List<EventEffectGroup> groups, List<EventEffect> effects, EventEffectGroup created)
        {
            foreach (var effect in effects)
            {
                if (string.Equals(effect.ConditionGroup?.Trim(), created.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
                    effect.ConditionGroup = string.Empty;
            }
            groups.Remove(created);
        }

        public static void PlaceEffect(List<EventEffect> effects, List<EventEffectGroup> groups, ScriptLine? at, EventEffect effect)
        {
            string name = at?.Group?.Name?.Trim() ?? string.Empty;
            effect.ConditionGroup = name;
            int index = effects.Count;
            if (at?.Effect != null)
            {
                int atIndex = effects.IndexOf(at.Effect);
                if (atIndex >= 0) index = atIndex + 1;
            }
            else if (name.Length > 0)
            {
                int last = LastInBranch(effects, groups, name);
                if (last >= 0) index = last + 1;
            }
            effects.Insert(index, effect);
            AnchorEffect(groups, effects, effect, at?.Effect);
        }

        public static object? Remove(List<EventEffectGroup> groups, List<EventEffect> effects, ScriptLine line)
        {
            if (line.Condition != null && line.Group != null)
            {
                line.Group.Conditions?.Remove(line.Condition);
                return line.Group;
            }
            if (line.Role == ScriptRole.Effect && line.Effect != null)
            {
                int index = effects.IndexOf(line.Effect);
                effects.Remove(line.Effect);
                if (index >= 0 && index < effects.Count) return effects[index];
                return effects.LastOrDefault() ?? (object?)line.Group;
            }
            if (line.Group == null) return null;
            string fallback = line.Group.Parent?.Trim() ?? string.Empty;
            foreach (var child in groups)
            {
                if (child == null || ReferenceEquals(child, line.Group)) continue;
                if (string.Equals(child.Parent?.Trim(), line.Group.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
                    child.Parent = fallback.Length == 0 ? null : fallback;
            }
            foreach (var effect in effects)
            {
                if (string.Equals(effect.ConditionGroup?.Trim(), line.Group.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
                    effect.ConditionGroup = fallback;
            }
            var parent = groups.FirstOrDefault(group => string.Equals(group.Name?.Trim(), fallback, StringComparison.OrdinalIgnoreCase));
            groups.Remove(line.Group);
            return parent ?? (object?)effects.FirstOrDefault();
        }

        public static void Indent(List<EventEffectGroup> groups, List<EventEffect> effects, IReadOnlyList<ScriptLine> lines, ScriptLine line)
        {
            if (line.Role is ScriptRole.Open or ScriptRole.Brace or ScriptRole.Close && line.Group != null)
            {
                IndentChain(groups, effects, line.Group);
                return;
            }
            if (line.Role != ScriptRole.Effect || line.Effect == null) return;
            int at = IndexOf(lines, line);
            if (at < 0) return;
            string parentName = line.Group?.Name?.Trim() ?? string.Empty;
            for (int i = at - 1; i >= 0; i--)
            {
                var above = lines[i];
                if (above.Group == null) break;
                if (above.Role == ScriptRole.Close
                    && above.Group != line.Group
                    && string.Equals(above.Group.Parent?.Trim() ?? string.Empty, parentName, StringComparison.OrdinalIgnoreCase))
                {
                    string target = above.Group.Name?.Trim() ?? string.Empty;
                    if (target.Length == 0) return;
                    RehomeEffect(groups, effects, line.Effect, target, afterGroup: null);
                    return;
                }
                if (!Inside(groups, above.Group, line.Group)) break;
            }
        }

        public static void Outdent(List<EventEffectGroup> groups, List<EventEffect> effects, ScriptLine line)
        {
            if (line.Role == ScriptRole.Effect && line.Effect != null)
            {
                if (line.Group == null) return;
                RehomeEffect(groups, effects, line.Effect, line.Group.Parent?.Trim() ?? string.Empty, line.Group);
                return;
            }
            if (line.Group == null) return;
            if (line.Role is not (ScriptRole.Open or ScriptRole.Brace or ScriptRole.Close)) return;
            OutdentChain(groups, effects, line.Group);
        }

        public static void Move(List<EventEffectGroup> groups, List<EventEffect> effects, ScriptLine line, int delta)
        {
            if (line.Role == ScriptRole.Test && line.Condition != null && line.Group?.Conditions != null)
            {
                MoveItem(line.Group.Conditions, line.Condition, delta);
                return;
            }
            if (line.Role == ScriptRole.Effect && line.Effect != null)
            {
                MoveBlock(groups, effects, line.Effect.ConditionGroup ?? string.Empty, block => ReferenceEquals(block.Effect, line.Effect), delta);
                return;
            }
            if (line.Group == null) return;
            if (line.Role is not (ScriptRole.Open or ScriptRole.Brace or ScriptRole.Close)) return;
            MoveChain(groups, effects, line.Group, delta);
        }

        private static EventEffectGroup Insert(List<EventEffectGroup> groups, GroupClause clause, string? parent, int index, List<EventEffect>? effects)
        {
            var group = new EventEffectGroup
            {
                Name = NextName(groups),
                Clause = clause,
                Parent = string.IsNullOrWhiteSpace(parent) ? null : parent.Trim()
            };
            if (index < 0 || index > groups.Count) index = groups.Count;
            groups.Insert(index, group);
            AnchorGroup(groups, effects, group);
            return group;
        }

        private static EventEffectGroup ChainEnd(List<EventEffectGroup> groups, EventEffectGroup group)
        {
            var siblings = Siblings(groups, group.Parent);
            int index = siblings.IndexOf(group);
            if (index < 0) return group;
            int end = index;
            while (end + 1 < siblings.Count && ConditionScript.Continues(siblings[end], siblings[end + 1]))
                end++;
            return siblings[end];
        }

        private static void IndentChain(List<EventEffectGroup> groups, List<EventEffect> effects, EventEffectGroup group)
        {
            string parent = group.Parent?.Trim() ?? string.Empty;
            var blocks = Snapshot(groups, effects, parent);
            var indexes = ChainIndexes(blocks, groups, group);
            if (indexes.Count == 0) return;
            int previous = indexes[0] - 1;
            while (previous >= 0 && blocks[previous].Effect != null)
                previous--;
            if (previous < 0 || blocks[previous].Chain == null || indexes.Contains(previous)) return;
            var target = blocks[previous].Chain![^1];
            string targetName = target.Name?.Trim() ?? string.Empty;
            if (targetName.Length == 0) return;
            var inner = Snapshot(groups, effects, targetName);
            var moving = Pull(blocks, indexes);
            foreach (var member in Members(moving))
                member.Parent = targetName;
            inner.AddRange(moving);
            Commit(groups, effects, (parent, blocks), (targetName, inner));
        }

        private static void OutdentChain(List<EventEffectGroup> groups, List<EventEffect> effects, EventEffectGroup group)
        {
            string parentName = group.Parent?.Trim() ?? string.Empty;
            if (parentName.Length == 0) return;
            var parentGroup = groups.FirstOrDefault(item => item != null && string.Equals(item.Name?.Trim(), parentName, StringComparison.OrdinalIgnoreCase));
            if (parentGroup == null) return;
            string grand = parentGroup.Parent?.Trim() ?? string.Empty;
            var blocks = Snapshot(groups, effects, parentName);
            var indexes = ChainIndexes(blocks, groups, group);
            if (indexes.Count == 0) return;
            var outer = Snapshot(groups, effects, grand);
            int at = LastClause(outer, groups, parentGroup);
            var moving = Pull(blocks, indexes);
            foreach (var member in Members(moving))
                member.Parent = grand.Length == 0 ? null : grand;
            if (at < 0) outer.AddRange(moving);
            else outer.InsertRange(at + 1, moving);
            Commit(groups, effects, (parentName, blocks), (grand, outer));
        }

        private static void MoveChain(List<EventEffectGroup> groups, List<EventEffect> effects, EventEffectGroup group, int delta)
        {
            string parent = group.Parent?.Trim() ?? string.Empty;
            var blocks = Snapshot(groups, effects, parent);
            var indexes = ChainIndexes(blocks, groups, group);
            if (indexes.Count == 0) return;
            if (delta > 0)
            {
                int after = indexes[^1] + 1;
                if (after >= blocks.Count) return;
                var neighbor = blocks[after];
                var moving = Pull(blocks, indexes);
                int at = blocks.IndexOf(neighbor);
                if (at < 0) at = blocks.Count - 1;
                blocks.InsertRange(at + 1, moving);
            }
            else
            {
                int before = indexes[0] - 1;
                if (before < 0) return;
                var neighbor = blocks[before];
                var moving = Pull(blocks, indexes);
                int at = blocks.IndexOf(neighbor);
                if (at < 0) at = 0;
                blocks.InsertRange(at, moving);
            }
            Commit(groups, effects, (parent, blocks));
        }

        private static List<int> ChainIndexes(List<ScriptBlock> blocks, List<EventEffectGroup> groups, EventEffectGroup group)
        {
            var chain = ConditionScript.Partition(Siblings(groups, group.Parent)).FirstOrDefault(item => item.Contains(group));
            if (chain == null) return new List<int>();
            var members = new HashSet<EventEffectGroup>(chain);
            var indexes = new List<int>();
            for (int i = 0; i < blocks.Count; i++)
            {
                if (blocks[i].Chain != null && blocks[i].Chain.Any(members.Contains))
                    indexes.Add(i);
            }
            return indexes;
        }

        private static int LastClause(List<ScriptBlock> blocks, List<EventEffectGroup> groups, EventEffectGroup group)
        {
            var indexes = ChainIndexes(blocks, groups, group);
            return indexes.Count == 0 ? -1 : indexes[^1];
        }

        private static List<ScriptBlock> Pull(List<ScriptBlock> blocks, List<int> indexes)
        {
            var moving = indexes.Select(index => blocks[index]).ToList();
            for (int i = indexes.Count - 1; i >= 0; i--)
                blocks.RemoveAt(indexes[i]);
            return moving;
        }

        private static IEnumerable<EventEffectGroup> Members(List<ScriptBlock> blocks)
        {
            foreach (var block in blocks)
            {
                if (block.Chain == null) continue;
                foreach (var member in block.Chain)
                    yield return member;
            }
        }

        private static void MoveBlock(List<EventEffectGroup> groups, List<EventEffect> effects, string parent, Func<ScriptBlock, bool> match, int delta)
        {
            var blocks = Snapshot(groups, effects, parent);
            int index = blocks.FindIndex(block => match(block));
            int target = index + delta;
            if (index < 0 || target < 0 || target >= blocks.Count) return;
            var item = blocks[index];
            blocks.RemoveAt(index);
            blocks.Insert(target, item);
            Commit(groups, effects, (parent, blocks));
        }

        private static void RehomeEffect(List<EventEffectGroup> groups, List<EventEffect> effects, EventEffect effect, string target, EventEffectGroup? afterGroup)
        {
            string oldParent = effect.ConditionGroup?.Trim() ?? string.Empty;
            if (string.Equals(oldParent, target, StringComparison.OrdinalIgnoreCase)) return;
            var oldBlocks = Snapshot(groups, effects, oldParent);
            oldBlocks.RemoveAll(block => ReferenceEquals(block.Effect, effect));
            effect.ConditionGroup = target;
            var next = Snapshot(groups, effects, target);
            next.RemoveAll(block => ReferenceEquals(block.Effect, effect));
            int at = next.Count;
            if (afterGroup != null)
            {
                int chain = next.FindIndex(block => block.Chain != null && block.Chain.Contains(afterGroup));
                if (chain >= 0) at = chain + 1;
            }
            next.Insert(at, ScriptBlock.Line(effect));
            Commit(groups, effects, (oldParent, oldBlocks), (target, next));
        }

        private static void AnchorEffect(List<EventEffectGroup> groups, List<EventEffect> effects, EventEffect effect, EventEffect? after)
        {
            string parent = effect.ConditionGroup?.Trim() ?? string.Empty;
            if (!IsStamped(groups, effects, parent)) return;
            var blocks = Snapshot(groups, effects, parent);
            int mine = blocks.FindIndex(block => ReferenceEquals(block.Effect, effect));
            var block = mine >= 0 ? blocks[mine] : ScriptBlock.Line(effect);
            if (mine >= 0) blocks.RemoveAt(mine);
            int at = blocks.Count;
            if (after != null)
            {
                int found = blocks.FindIndex(item => ReferenceEquals(item.Effect, after));
                if (found >= 0) at = found + 1;
            }
            blocks.Insert(at, block);
            Commit(groups, effects, (parent, blocks));
        }

        private static void AnchorGroup(List<EventEffectGroup> groups, List<EventEffect>? effects, EventEffectGroup group)
        {
            if (effects == null) return;
            string parent = group.Parent?.Trim() ?? string.Empty;
            if (!IsStamped(groups, effects, parent)) return;
            var blocks = Snapshot(groups, effects, parent);
            var siblings = Siblings(groups, parent);
            var loose = new List<ScriptBlock>();
            for (int i = blocks.Count - 1; i >= 0; i--)
            {
                var chain = blocks[i].Chain;
                if (chain == null || chain.Any(item => item.Order != 0)) continue;
                loose.Add(blocks[i]);
                blocks.RemoveAt(i);
            }
            foreach (var block in loose.OrderBy(item => siblings.IndexOf(item.Chain![0])))
            {
                var first = block.Chain![0];
                int slot = siblings.IndexOf(first);
                int at = blocks.Count;
                bool foundPrevious = false;
                for (int previous = slot - 1; previous >= 0; previous--)
                {
                    int found = blocks.FindIndex(item => item.Chain != null && item.Chain.Contains(siblings[previous]));
                    if (found < 0) continue;
                    at = found + 1;
                    foundPrevious = true;
                    break;
                }
                if (!foundPrevious)
                {
                    for (int next = slot + 1; next < siblings.Count; next++)
                    {
                        int found = blocks.FindIndex(item => item.Chain != null && item.Chain.Contains(siblings[next]));
                        if (found < 0) continue;
                        at = found;
                        break;
                    }
                }
                blocks.Insert(at, block);
            }
            Commit(groups, effects, (parent, blocks));
        }

        private static List<ScriptBlock> Snapshot(List<EventEffectGroup> groups, List<EventEffect> effects, string parent) =>
            new List<ScriptBlock>(ConditionScript.Blocks(effects, groups, parent));

        private static void Commit(List<EventEffectGroup> groups, List<EventEffect> effects, params (string Parent, List<ScriptBlock> Blocks)[] levels)
        {
            foreach (var level in levels)
                Stamp(level.Blocks);
            ReplaceGroups(groups, effects);
            foreach (var level in levels)
                ReplaceEffects(groups, effects, level.Blocks);
        }

        private static void Stamp(List<ScriptBlock> blocks)
        {
            int order = 1;
            foreach (var block in blocks)
            {
                if (block.Effect != null)
                {
                    block.Effect.Order = order++;
                    continue;
                }
                if (block.Chain == null) continue;
                foreach (var group in block.Chain)
                    group.Order = order++;
            }
        }

        private static bool IsStamped(List<EventEffectGroup> groups, List<EventEffect> effects, string parent)
        {
            if (Siblings(groups, parent).Any(group => group.Order != 0)) return true;
            string key = parent?.Trim() ?? string.Empty;
            return effects.Any(effect => effect != null && effect.Order != 0 && DirectlyIn(groups, effect, key));
        }

        private static bool DirectlyIn(List<EventEffectGroup> groups, EventEffect effect, string parent)
        {
            string name = effect.ConditionGroup?.Trim() ?? string.Empty;
            if (name.Length == 0) return parent.Length == 0;
            if (!string.Equals(name, parent, StringComparison.OrdinalIgnoreCase)) return false;
            return groups.Any(group => group != null && string.Equals(group.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));
        }

        private static void ReplaceGroups(List<EventEffectGroup> groups, List<EventEffect> effects)
        {
            var rebuilt = new List<EventEffectGroup>();
            var seen = new HashSet<EventEffectGroup>();
            var walked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Walk(string.Empty);
            foreach (var group in groups)
            {
                if (group != null && seen.Add(group))
                    rebuilt.Add(group);
            }
            groups.Clear();
            groups.AddRange(rebuilt);

            void Walk(string parent)
            {
                if (!walked.Add(parent)) return;
                if (IsStamped(groups, effects, parent))
                {
                    foreach (var block in ConditionScript.Blocks(effects, groups, parent))
                    {
                        if (block.Chain == null) continue;
                        foreach (var member in block.Chain)
                            Take(member);
                    }
                    return;
                }
                foreach (var member in Siblings(groups, parent))
                    Take(member);
            }

            void Take(EventEffectGroup member)
            {
                if (!seen.Add(member)) return;
                rebuilt.Add(member);
                string name = member.Name?.Trim() ?? string.Empty;
                if (name.Length > 0) Walk(name);
            }
        }

        private static void ReplaceEffects(List<EventEffectGroup> groups, List<EventEffect> effects, List<ScriptBlock> blocks)
        {
            var wanted = new List<EventEffect>();
            var seen = new HashSet<EventEffect>();
            foreach (var block in blocks)
            {
                if (block.Effect != null)
                {
                    if (seen.Add(block.Effect)) wanted.Add(block.Effect);
                    continue;
                }
                if (block.Chain == null) continue;
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var member in block.Chain)
                {
                    foreach (var name in SubtreeNames(groups, member))
                        names.Add(name);
                }
                foreach (var effect in effects)
                {
                    if (effect == null || seen.Contains(effect)) continue;
                    string groupName = effect.ConditionGroup?.Trim() ?? string.Empty;
                    if (groupName.Length == 0 || !names.Contains(groupName)) continue;
                    seen.Add(effect);
                    wanted.Add(effect);
                }
            }
            if (wanted.Count == 0) return;
            var mine = new HashSet<EventEffect>(wanted);
            var slots = new List<int>();
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null && mine.Contains(effects[i]))
                    slots.Add(i);
            }
            if (slots.Count == wanted.Count)
            {
                for (int i = 0; i < wanted.Count; i++)
                    effects[slots[i]] = wanted[i];
                return;
            }
            int at = slots.Count == 0 ? effects.Count : slots[0];
            effects.RemoveAll(effect => effect != null && mine.Contains(effect));
            if (at > effects.Count) at = effects.Count;
            effects.InsertRange(at, wanted);
        }

        private static string NextName(List<EventEffectGroup> groups)
        {
            int n = groups.Count + 1;
            string name = "Branch " + n;
            while (groups.Any(group => group != null && string.Equals(group.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            {
                n++;
                name = "Branch " + n;
            }
            return name;
        }

        private static EventEffectGroup? LastSibling(List<EventEffectGroup> groups, string? parent)
        {
            var siblings = Siblings(groups, parent);
            return siblings.Count == 0 ? null : siblings[^1];
        }

        private static List<EventEffectGroup> Siblings(List<EventEffectGroup> groups, string? parent)
        {
            string key = parent?.Trim() ?? string.Empty;
            return groups.Where(group => group != null && !string.IsNullOrWhiteSpace(group.Name)
                && string.Equals(group.Parent?.Trim() ?? string.Empty, key, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private static int IndexAfter(List<EventEffectGroup> groups, EventEffectGroup group)
        {
            var names = SubtreeNames(groups, group);
            int last = groups.IndexOf(group);
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i] != null && names.Contains(groups[i].Name?.Trim() ?? string.Empty))
                    last = i;
            }
            return last + 1;
        }

        private static List<EventEffectGroup> Subtree(List<EventEffectGroup> groups, EventEffectGroup group)
        {
            var names = SubtreeNames(groups, group);
            return groups.Where(item => item != null && names.Contains(item.Name?.Trim() ?? string.Empty)).ToList();
        }

        private static HashSet<string> SubtreeNames(List<EventEffectGroup> groups, EventEffectGroup group)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(group.Name)) return names;
            var pending = new Queue<string>();
            pending.Enqueue(group.Name.Trim());
            while (pending.Count > 0)
            {
                string name = pending.Dequeue();
                if (!names.Add(name)) continue;
                foreach (var other in groups)
                {
                    if (other == null) continue;
                    if (string.Equals(other.Parent?.Trim(), name, StringComparison.OrdinalIgnoreCase))
                        pending.Enqueue(other.Name?.Trim() ?? string.Empty);
                }
            }
            return names;
        }

        private static int LastInBranch(List<EventEffect> effects, List<EventEffectGroup> groups, string name)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { name };
            var pending = new Queue<string>();
            pending.Enqueue(name);
            while (pending.Count > 0)
            {
                string current = pending.Dequeue();
                foreach (var group in groups)
                {
                    if (group == null || string.IsNullOrWhiteSpace(group.Name)) continue;
                    if (!string.Equals(group.Parent?.Trim(), current, StringComparison.OrdinalIgnoreCase)) continue;
                    if (names.Add(group.Name.Trim()))
                        pending.Enqueue(group.Name.Trim());
                }
            }
            int last = -1;
            for (int i = 0; i < effects.Count; i++)
            {
                if (names.Contains(effects[i].ConditionGroup?.Trim() ?? string.Empty))
                    last = i;
            }
            return last;
        }

        private static bool Inside(List<EventEffectGroup> groups, EventEffectGroup group, EventEffectGroup? container)
        {
            if (container == null) return true;
            var guard = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string cursor = group.Name?.Trim() ?? string.Empty;
            while (cursor.Length > 0 && guard.Add(cursor))
            {
                if (string.Equals(cursor, container.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
                    return true;
                var found = groups.FirstOrDefault(item => item != null && string.Equals(item.Name?.Trim(), cursor, StringComparison.OrdinalIgnoreCase));
                cursor = found?.Parent?.Trim() ?? string.Empty;
            }
            return false;
        }

        private static int IndexOf(IReadOnlyList<ScriptLine> lines, ScriptLine line)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (ReferenceEquals(lines[i], line)) return i;
            }
            return -1;
        }

        private static void MoveItem<T>(List<T> rows, T row, int delta)
        {
            int index = rows.IndexOf(row);
            int next = index + delta;
            if (index < 0 || next < 0 || next >= rows.Count) return;
            rows.RemoveAt(index);
            rows.Insert(next, row);
        }
    }
}
