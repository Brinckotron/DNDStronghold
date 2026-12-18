using System;
using System.Collections.Generic;
using System.Linq;

namespace DNDStrongholdApp.Models
{
    public enum ScriptRole
    {
        Effect,
        Open,
        Test,
        Brace,
        Close
    }

    /// <summary>One line of the effect program. Conditions sit on Test lines, between the opening parenthesis and the brace.</summary>
    public sealed class ScriptLine
    {
        public ScriptRole Role { get; init; }
        public EventEffect? Effect { get; init; }
        public EventEffectGroup? Group { get; init; }
        public EventCondition? Condition { get; init; }
        public string GroupName { get; init; } = string.Empty;
        public string Text { get; init; } = string.Empty;
        /// <summary>This line sits between an if and its else if or else.</summary>
        public bool Splits { get; init; }
        public override string ToString() => Text;

        public bool Is(object? select)
        {
            switch (select)
            {
                case ScriptLine line:
                    return Role == line.Role
                        && ReferenceEquals(Effect, line.Effect)
                        && ReferenceEquals(Group, line.Group)
                        && ReferenceEquals(Condition, line.Condition);
                case EventEffect effect:
                    return Role == ScriptRole.Effect && ReferenceEquals(Effect, effect);
                case EventCondition condition:
                    return Condition != null && ReferenceEquals(Condition, condition);
                case EventEffectGroup group:
                    return Role == ScriptRole.Open && ReferenceEquals(Group, group);
                default:
                    return false;
            }
        }
    }

    /// <summary>One step in a branch: a single effect, or an if with the else if and else that follow it.</summary>
    public sealed class ScriptBlock
    {
        public EventEffect? Effect { get; init; }
        public List<EventEffectGroup>? Chain { get; init; }
        public static ScriptBlock Line(EventEffect effect) => new() { Effect = effect };
        public static ScriptBlock Branch(List<EventEffectGroup> chain) => new() { Chain = chain };
    }

    /// <summary>Turns conditions and groups into the indented lines the editor shows.</summary>
    public static class ConditionScript
    {
        public static string Word(ConditionLink link) => link switch
        {
            ConditionLink.Or => "or",
            ConditionLink.Nand => "nand",
            ConditionLink.Nor => "nor",
            ConditionLink.Xor => "xor",
            _ => "and"
        };

        public static string Symbol(ConditionCompare compare) => compare switch
        {
            ConditionCompare.Equal => "==",
            ConditionCompare.NotEqual => "!=",
            ConditionCompare.Greater => ">",
            ConditionCompare.GreaterOrEqual => ">=",
            ConditionCompare.Less => "<",
            ConditionCompare.LessOrEqual => "<=",
            _ => "is"
        };

        public static string ChoiceLabel(EventEffectGroup group)
        {
            string name = group.Name?.Trim() ?? string.Empty;
            return group.Clause switch
            {
                GroupClause.If => "if " + name,
                GroupClause.ElseIf => "else if " + name,
                GroupClause.Else => "else " + name,
                _ => name
            };
        }

        public static string OneLine(EventEffectGroup group)
        {
            string name = group.Name?.Trim() ?? string.Empty;
            string tests = group.Clause == GroupClause.Else ? string.Empty : Inline(group.Conditions);
            return group.Clause switch
            {
                GroupClause.If => tests.Length == 0 ? $"if {name}" : $"if {name}: {tests}",
                GroupClause.ElseIf => tests.Length == 0 ? $"else if {name}" : $"else if {name}: {tests}",
                GroupClause.Else => $"else {name}",
                _ => tests.Length == 0 ? $"{name}: always" : $"{name}: {tests}"
            };
        }

        public static string Inline(IEnumerable<EventCondition>? rows)
        {
            var list = rows?.Where(row => row != null).ToList() ?? new List<EventCondition>();
            if (list.Count == 0) return string.Empty;
            var parts = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                string body = Shown(list[i]);
                parts.Add(i == 0 ? body : Word(list[i].Link) + " " + body);
            }
            return string.Join(" ", parts);
        }

        /// <summary>
        /// Puts parentheses around the selected test and the next one.
        /// Calling it again, while those parentheses still close on the next test, includes the test after that.
        /// </summary>
        public static bool Wrap(IList<EventCondition>? rows, EventCondition? selected)
        {
            if (rows == null || selected == null) return false;
            int index = rows.IndexOf(selected);
            if (index < 0 || index + 1 >= rows.Count) return false;
            int closeAt = MatchingClose(rows, index);
            if (closeAt == index + 1 && closeAt + 1 < rows.Count)
            {
                rows[closeAt].Close = Math.Max(0, rows[closeAt].Close - 1);
                rows[closeAt + 1].Close++;
                return true;
            }
            rows[index].Open++;
            rows[index + 1].Close++;
            return true;
        }

        /// <summary>Removes the innermost parentheses that enclose the selected test.</summary>
        public static bool Unwrap(IList<EventCondition>? rows, EventCondition? selected)
        {
            if (rows == null || selected == null) return false;
            int index = rows.IndexOf(selected);
            if (index < 0) return false;
            var stack = new Stack<int>();
            int start = -1;
            int end = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                for (int n = 0; n < Math.Max(0, row.Open); n++)
                    stack.Push(i);
                if (i == index)
                    start = stack.Count > 0 ? stack.Peek() : -1;
                for (int n = 0; n < Math.Max(0, row.Close); n++)
                {
                    if (stack.Count == 0) break;
                    int opened = stack.Pop();
                    if (start >= 0 && opened == start && end < 0 && i >= index)
                        end = i;
                }
                if (end >= 0) break;
            }
            if (start < 0 || end < 0) return false;
            rows[start].Open = Math.Max(0, rows[start].Open - 1);
            rows[end].Close = Math.Max(0, rows[end].Close - 1);
            return true;
        }

        private static int MatchingClose(IList<EventCondition> rows, int index)
        {
            if (index < 0 || index >= rows.Count || rows[index] == null || rows[index].Open <= 0) return -1;
            var stack = new Stack<int>();
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                for (int n = 0; n < Math.Max(0, row.Open); n++)
                    stack.Push(i);
                for (int n = 0; n < Math.Max(0, row.Close); n++)
                {
                    if (stack.Count == 0) break;
                    int start = stack.Pop();
                    if (start == index) return i;
                }
            }
            return -1;
        }

        /// <summary>One condition, indented when it continues the test above it.</summary>
        public static string Line(EventCondition row, bool first)
        {
            string body = Shown(row);
            if (first) return body;
            return "    " + Word(row.Link) + " " + body;
        }

        public static List<ScriptLine> Program(
            IReadOnlyList<EventEffect>? effects,
            IReadOnlyList<EventEffectGroup>? groups,
            IReadOnlyDictionary<string, string>? renamed = null)
        {
            var lines = new List<ScriptLine>();
            var list = groups?.Where(group => group != null && !string.IsNullOrWhiteSpace(group.Name)).ToList()
                ?? new List<EventEffectGroup>();
            var rows = effects?.Where(effect => effect != null).ToList() ?? new List<EventEffect>();
            Emit(string.Empty, 0);
            return lines;

            void Emit(string parent, int depth)
            {
                var blocks = Blocks(rows, list, parent, renamed);
                var splits = SplitLines(blocks);
                foreach (var block in blocks)
                {
                    if (block.Effect != null)
                    {
                        var owner = Owner(list, block.Effect, renamed);
                        lines.Add(new ScriptLine
                        {
                            Role = ScriptRole.Effect,
                            Effect = block.Effect,
                            Group = owner,
                            GroupName = owner?.Name?.Trim() ?? string.Empty,
                            Text = Pad(depth) + block.Effect.Body(),
                            Splits = splits.Contains(block.Effect)
                        });
                        continue;
                    }
                    if (block.Chain == null) continue;
                    foreach (var group in block.Chain)
                        EmitGroup(group, depth);
                }
            }

            void EmitGroup(EventEffectGroup group, int depth)
            {
                string name = group.Name.Trim();
                var tests = group.Conditions?.Where(row => row != null).ToList() ?? new List<EventCondition>();
                string pad = Pad(depth);
                if (group.Clause == GroupClause.Else)
                {
                    lines.Add(new ScriptLine
                    {
                        Role = ScriptRole.Open,
                        Group = group,
                        GroupName = name,
                        Text = pad + "else"
                    });
                }
                else if (tests.Count == 0)
                {
                    lines.Add(new ScriptLine
                    {
                        Role = ScriptRole.Open,
                        Group = group,
                        GroupName = name,
                        Text = pad + Head(group.Clause) + "()"
                    });
                }
                else
                {
                    string head = Head(group.Clause);
                    lines.Add(new ScriptLine
                    {
                        Role = ScriptRole.Open,
                        Group = group,
                        GroupName = name,
                        Condition = tests[0],
                        Text = pad + head + Shown(tests[0]) + (tests.Count == 1 ? ")" : string.Empty)
                    });
                    string hang = pad + new string(' ', head.Length);
                    for (int i = 1; i < tests.Count; i++)
                    {
                        bool last = i == tests.Count - 1;
                        lines.Add(new ScriptLine
                        {
                            Role = ScriptRole.Test,
                            Group = group,
                            GroupName = name,
                            Condition = tests[i],
                            Text = hang + Word(tests[i].Link) + " " + Shown(tests[i]) + (last ? ")" : string.Empty)
                        });
                    }
                }
                lines.Add(new ScriptLine
                {
                    Role = ScriptRole.Brace,
                    Group = group,
                    GroupName = name,
                    Text = pad + "{"
                });
                Emit(name, depth + 1);
                lines.Add(new ScriptLine
                {
                    Role = ScriptRole.Close,
                    Group = group,
                    GroupName = name,
                    Text = pad + "}"
                });
            }

        }

        /// <summary>Effects and if-chains in the order the editor shows them, inside one branch.</summary>
        public static List<ScriptBlock> Blocks(
            IReadOnlyList<EventEffect>? effects,
            IReadOnlyList<EventEffectGroup>? groups,
            string? parent,
            IReadOnlyDictionary<string, string>? renamed = null)
        {
            var list = groups?.Where(group => group != null && !string.IsNullOrWhiteSpace(group.Name)).ToList()
                ?? new List<EventEffectGroup>();
            var rows = effects?.Where(effect => effect != null).Cast<EventEffect>().ToList() ?? new List<EventEffect>();
            string key = parent?.Trim() ?? string.Empty;
            var siblings = list.Where(group => string.Equals(group.Parent?.Trim() ?? string.Empty, key, StringComparison.OrdinalIgnoreCase)).ToList();
            var directs = rows.Where(effect => Direct(list, effect, key, renamed)).ToList();
            if (siblings.Any(group => group.Order != 0) || directs.Any(effect => effect.Order != 0))
                return Ordered(siblings, directs);
            return Legacy(list, rows, key, siblings, renamed);
        }

        private static HashSet<EventEffect> SplitLines(List<ScriptBlock> blocks)
        {
            var splits = new HashSet<EventEffect>();
            EventEffectGroup? previous = null;
            var between = new List<EventEffect>();
            foreach (var block in blocks)
            {
                if (block.Effect != null)
                {
                    between.Add(block.Effect);
                    continue;
                }
                var next = block.Chain?.FirstOrDefault();
                if (next == null) continue;
                if (previous != null && Continues(previous, next))
                {
                    foreach (var effect in between)
                        splits.Add(effect);
                }
                between.Clear();
                previous = block.Chain![^1];
            }
            return splits;
        }

        /// <summary>An else if or else continues the if (or else if) just before it. A new if starts its own chain.</summary>
        public static bool Continues(EventEffectGroup previous, EventEffectGroup next)
        {
            if (next.Clause is not (GroupClause.ElseIf or GroupClause.Else)) return false;
            return previous.Clause is GroupClause.If or GroupClause.ElseIf;
        }

        public static List<List<EventEffectGroup>> Partition(IReadOnlyList<EventEffectGroup> siblings)
        {
            var chains = new List<List<EventEffectGroup>>();
            foreach (var group in siblings)
            {
                if (group == null) continue;
                if (chains.Count > 0 && Continues(chains[^1][^1], group))
                    chains[^1].Add(group);
                else
                    chains.Add(new List<EventEffectGroup> { group });
            }
            return chains;
        }

        private static List<ScriptBlock> Ordered(List<EventEffectGroup> siblings, List<EventEffect> directs)
        {
            var units = new List<(int key, int tie, ScriptBlock block)>();
            int tie = 0;
            foreach (var group in siblings)
                units.Add((group.Order > 0 ? group.Order : int.MaxValue, tie++, One(group)));
            foreach (var effect in directs)
                units.Add((effect.Order > 0 ? effect.Order : int.MaxValue, tie++, ScriptBlock.Line(effect)));
            return units.OrderBy(unit => unit.key).ThenBy(unit => unit.tie).Select(unit => unit.block).ToList();
        }

        private static ScriptBlock One(EventEffectGroup group) =>
            ScriptBlock.Branch(new List<EventEffectGroup> { group });

        private static List<ScriptBlock> Legacy(
            List<EventEffectGroup> list,
            List<EventEffect> rows,
            string parent,
            List<EventEffectGroup> siblings,
            IReadOnlyDictionary<string, string>? renamed)
        {
            var ordered = new List<ScriptBlock>();
            var placed = new HashSet<EventEffectGroup>();
            foreach (var effect in rows)
            {
                if (Direct(list, effect, parent, renamed))
                {
                    ordered.Add(ScriptBlock.Line(effect));
                    continue;
                }
                var child = TopChild(list, parent, Owner(list, effect, renamed));
                if (child == null || !placed.Add(child)) continue;
                ordered.Add(One(child));
            }
            for (int i = 0; i < siblings.Count; i++)
            {
                var sibling = siblings[i];
                if (placed.Contains(sibling)) continue;
                int at = 0;
                for (int previous = i - 1; previous >= 0; previous--)
                {
                    int found = ordered.FindIndex(block => block.Chain != null && block.Chain.Contains(siblings[previous]));
                    if (found < 0) continue;
                    at = found + 1;
                    break;
                }
                ordered.Insert(at, One(sibling));
                placed.Add(sibling);
            }
            return ordered;
        }

        private static bool Direct(List<EventEffectGroup> list, EventEffect effect, string parent, IReadOnlyDictionary<string, string>? renamed)
        {
            var owner = Owner(list, effect, renamed);
            if (owner == null) return parent.Length == 0;
            return string.Equals(owner.Name?.Trim(), parent, StringComparison.OrdinalIgnoreCase);
        }

        private static EventEffectGroup? Owner(List<EventEffectGroup> list, EventEffect effect, IReadOnlyDictionary<string, string>? renamed)
        {
            string name = effect.ConditionGroup?.Trim() ?? string.Empty;
            if (name.Length > 0 && renamed != null && renamed.TryGetValue(name, out string? now) && !string.IsNullOrWhiteSpace(now))
                name = now.Trim();
            if (name.Length == 0) return null;
            return list.FirstOrDefault(group => string.Equals(group.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));
        }

        private static EventEffectGroup? TopChild(List<EventEffectGroup> list, string parent, EventEffectGroup? owner)
        {
            var guard = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cursor = owner;
            while (cursor != null && guard.Add(cursor.Name?.Trim() ?? string.Empty))
            {
                string up = cursor.Parent?.Trim() ?? string.Empty;
                if (string.Equals(up, parent, StringComparison.OrdinalIgnoreCase))
                    return cursor;
                if (up.Length == 0) return null;
                cursor = list.FirstOrDefault(group => string.Equals(group.Name?.Trim(), up, StringComparison.OrdinalIgnoreCase));
            }
            return null;
        }

        private static string Head(GroupClause clause) => clause == GroupClause.ElseIf ? "else if (" : "if (";

        public static int Depth(IReadOnlyList<EventEffectGroup>? groups, string name)
        {
            int depth = 0;
            string cursor = name?.Trim() ?? string.Empty;
            var guard = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (cursor.Length > 0 && guard.Add(cursor) && depth < 12)
            {
                var group = Find(groups, cursor);
                string parent = group?.Parent?.Trim() ?? string.Empty;
                if (parent.Length == 0) break;
                depth++;
                cursor = parent;
            }
            return depth;
        }

        public static string Pad(int depth) => depth <= 0 ? string.Empty : new string(' ', depth * 4);

        private static EventEffectGroup? Find(IReadOnlyList<EventEffectGroup>? groups, string name) =>
            groups?.FirstOrDefault(item => item != null && string.Equals(item.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));

        private static string Shown(EventCondition row)
        {
            string body = row.Invert ? "not " + row.Summary() : row.Summary();
            return new string('(', Math.Max(0, row.Open)) + body + new string(')', Math.Max(0, row.Close));
        }
    }
}
