using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services
{
    /// <summary>Names and facts captured while an event resolves, so the story can refer to them.</summary>
    public sealed class EventMentions
    {
        public List<BuildingMention> Buildings { get; set; } = new List<BuildingMention>();
        public List<NpcMention> People { get; set; } = new List<NpcMention>();
        public string Culprit { get; set; } = string.Empty;
        public string ForcedCulprit { get; set; } = string.Empty;
        public string LinkText { get; set; } = string.Empty;
        public string SettlementId { get; set; } = string.Empty;
        public string SettlementName { get; set; } = string.Empty;
        public string SettlementKind { get; set; } = string.Empty;
        /// <summary>Table rolls entered while this event resolved. Empty stays out of the save.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public List<TableRollResult>? TableRolls { get; set; }

        public void Remember(NpcMention mention)
        {
            if (mention == null || string.IsNullOrEmpty(mention.Id)) return;
            int at = People.FindIndex(p => p.Id == mention.Id);
            if (at >= 0) People[at] = mention;
            else People.Add(mention);
        }

        /// <summary>Keeps people and buildings already recorded, without dropping a place this resolution just named.</summary>
        public void Adopt(EventMentions? prior)
        {
            if (prior == null) return;
            if (Buildings.Count == 0 && prior.Buildings != null)
                Buildings = prior.Buildings.Where(item => item != null).Select(CloneBuilding).ToList();
            if (People.Count == 0 && prior.People != null)
                People = prior.People.Where(item => item != null).Select(ClonePerson).ToList();
            if (string.IsNullOrEmpty(Culprit))
                Culprit = prior.Culprit ?? string.Empty;
            if (string.IsNullOrEmpty(SettlementId))
            {
                SettlementId = prior.SettlementId ?? string.Empty;
                SettlementName = prior.SettlementName ?? string.Empty;
                SettlementKind = prior.SettlementKind ?? string.Empty;
            }
            if ((TableRolls == null || TableRolls.Count == 0) && prior.TableRolls is { Count: > 0 })
                TableRolls = prior.TableRolls.Where(roll => roll != null).Select(roll => roll.Copy()).ToList();
        }

        private static BuildingMention CloneBuilding(BuildingMention item) => new BuildingMention
        {
            Id = item.Id,
            Name = item.Name,
            Type = item.Type,
            Condition = item.Condition,
            Damage = item.Damage,
            Status = item.Status,
            Level = item.Level
        };

        private static NpcMention ClonePerson(NpcMention item) => new NpcMention
        {
            Id = item.Id,
            Name = item.Name,
            Title = item.Title,
            Type = item.Type,
            Gender = item.Gender,
            Age = item.Age,
            Status = item.Status,
            Health = item.Health,
            Hunger = item.Hunger,
            Assignment = item.Assignment
        };
    }

    public sealed class BuildingMention
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public int Condition { get; set; }
        public int Damage { get; set; }
        public string Status { get; set; } = string.Empty;
        public int Level { get; set; }
    }

    public sealed class NpcMention
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Gender { get; set; } = string.Empty;
        public string Age { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Health { get; set; } = string.Empty;
        public string Hunger { get; set; } = string.Empty;
        public string Assignment { get; set; } = string.Empty;
    }

    public sealed class EventResolution
    {
        public List<string> Lines { get; } = new List<string>();
        public EventMentions Mentions { get; } = new EventMentions();
        public List<LinkedEventStart> LeaveEvents { get; } = new List<LinkedEventStart>();
        public List<string> JoinedNames { get; } = new List<string>();
        public bool FromRows { get; set; }
        public bool HasProgress { get; set; }
        public int Progress { get; set; }
        public int WeeklyMorale { get; set; }
        public int PerceptionModifier { get; set; }
        public int SickPerWeek { get; set; }
        public List<EventResourceEffect> WeeklyResources { get; } = new List<EventResourceEffect>();
        public List<EventFollowUp> FollowUps { get; } = new List<EventFollowUp>();
    }

    public sealed class LinkedEventStart
    {
        public string EventId { get; set; } = string.Empty;
        public string CulpritName { get; set; } = string.Empty;
        public string LinkText { get; set; } = string.Empty;
    }

    public readonly struct EventTag
    {
        public EventTag(string token, string meaning)
        {
            Token = token;
            Meaning = meaning;
        }

        public string Token { get; }
        public string Meaning { get; }
    }

    /// <summary>
    /// Fills {building} and {npc.currentStatus} once the event has chosen who was hit.
    /// {building} is the first, {building2} the second. The same pattern works for people.
    /// [0]...[/0] follows a waiting decision's progress. [if ...]...[/if] follows the same tests as condition rows.
    /// </summary>
    public static class EventText
    {
        private static readonly Regex Token = new Regex(
            @"\{([A-Za-z]+)(\d+)?(?:\.([A-Za-z]+))?\}",
            RegexOptions.Compiled);

        public static IReadOnlyList<EventTag> Index { get; } = new EventTag[]
        {
            new EventTag("{building}", "Name of the first building that was hit. Reads as \"a building\" if none were."),
            new EventTag("{building2}", "The second building, and so on. A number past the end is left as written."),
            new EventTag("{building.name}", "Same as {building}."),
            new EventTag("{building.type}", "The kind of building, such as Farm or Mine."),
            new EventTag("{building.condition}", "Condition after this hit, from 0 to 100."),
            new EventTag("{building.damage}", "How many points of condition this hit took off."),
            new EventTag("{building.status}", "Standing, damaged, under repair, or being upgraded."),
            new EventTag("{building.level}", "The building's level."),
            new EventTag("{buildings}", "Every building that was hit, written as a list."),
            new EventTag("{building.count}", "How many buildings were hit."),
            new EventTag("{npc}", "Name of the first person who was hurt or fell ill. Reads as \"someone\" if nobody was."),
            new EventTag("{npc2}", "The second person, and so on."),
            new EventTag("{npc.name}", "Same as {npc}."),
            new EventTag("{npc.title}", "Their title, if they have one."),
            new EventTag("{npc.type}", "Their role, such as peasant or militia."),
            new EventTag("{npc.gender}", "Male or female."),
            new EventTag("{npc.age}", "Their age."),
            new EventTag("{npc.currentStatus}", "Available, assigned to a building, on a mission, unavailable, or dead."),
            new EventTag("{npc.status}", "Same as {npc.currentStatus}."),
            new EventTag("{npc.health}", "Well, sick, lightly injured, gravely injured, or dead."),
            new EventTag("{npc.hunger}", "Well fed, hungry, or starving."),
            new EventTag("{npc.assignment}", "The place they work, or unassigned."),
            new EventTag("{npcs}", "Everyone who was hurt or fell ill, written as a list."),
            new EventTag("{npc.count}", "How many people were hurt or fell ill."),
            new EventTag("{culprit}", "Whoever was caught. Stays as {culprit} if nobody was caught."),
            new EventTag("{village}", "The village this event named."),
            new EventTag("{town}", "The town this event named."),
            new EventTag("{city}", "The city this event named."),
            new EventTag("{fortress}", "The fortress this event named. {castle} is the same."),
            new EventTag("{settlement}", "The place this event named, whatever its kind."),
            new EventTag("[0]...[/0]", "Shown only while this decision's progress is 0. Any number works. Text outside these marks is always shown.")
        };

        public static string Fill(string? text, EventMentions? mentions)
        {
            if (string.IsNullOrEmpty(text) || mentions == null) return text ?? string.Empty;
            return Token.Replace(text, match => Replace(match, mentions));
        }

        /// <summary>The text one tag would write. An unknown tag is left as written. No mentions reads as the empty case, such as 0 or "someone".</summary>
        public static string Read(string? token, EventMentions? mentions)
        {
            string text = token?.Trim() ?? string.Empty;
            if (text.Length == 0) return string.Empty;
            if (!text.StartsWith("{")) text = "{" + text;
            if (!text.EndsWith("}")) text += "}";
            mentions ??= new EventMentions();
            return Fill(text, mentions);
        }

        /// <summary>Keeps text outside [n]...[/n], and the blocks whose number matches progress.</summary>
        public static string ForProgress(string? text, int progress)
        {
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            return ProgressBlock.Replace(text, match =>
                int.TryParse(match.Groups[1].Value, out int value) && value == Math.Max(0, progress)
                    ? match.Groups[2].Value
                    : string.Empty);
        }

        /// <summary>The text inside [progress]...[/progress] only.</summary>
        public static string OnlyBlock(string? text, int progress)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var parts = new List<string>();
            foreach (Match match in ProgressBlock.Matches(text))
            {
                if (!int.TryParse(match.Groups[1].Value, out int value) || value != Math.Max(0, progress))
                    continue;
                string inner = match.Groups[2].Value.Trim();
                if (inner.Length > 0)
                    parts.Add(inner);
            }
            return string.Join("\n\n", parts);
        }

        /// <summary>Fills tags, keeps the progress block that matches, then keeps the [if] branches that pass.</summary>
        public static string Present(string? text, EventMentions? mentions, Stronghold? stronghold, int progress = 0, ChanceCheck? check = null, Func<IList<EventCondition>, ChanceCheck?>? share = null, EventClock clock = default)
        {
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            if (text.IndexOf('[') < 0) return Fill(text, mentions);
            string shaped = ForProgress(text, progress);
            string chosen = ApplyConditions(shaped, stronghold, progress, check, share, mentions, clock);
            return Tidy(Fill(chosen, mentions));
        }

        /// <summary>The matching progress block only, with tags filled and [if] branches resolved.</summary>
        public static string PresentBlock(string? text, EventMentions? mentions, Stronghold? stronghold, int progress, ChanceCheck? check = null, Func<IList<EventCondition>, ChanceCheck?>? share = null)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('[') < 0) return string.Empty;
            string block = ForProgress(OnlyBlock(text, progress), progress);
            return Tidy(Fill(ApplyConditions(block, stronghold, progress, check, share, mentions, default), mentions));
        }

        private static string Tidy(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string collapsed = Regex.Replace(text.Replace("\r\n", "\n").Replace('\r', '\n'), @"\n{3,}", "\n\n");
            return collapsed.Trim().Replace("\n", Environment.NewLine);
        }

        private static string ApplyConditions(string text, Stronghold? stronghold, int progress, ChanceCheck? check, Func<IList<EventCondition>, ChanceCheck?>? share, EventMentions? mentions, EventClock clock)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("[if", StringComparison.OrdinalIgnoreCase) < 0)
                return text;
            var written = new System.Text.StringBuilder();
            int i = 0;
            while (i < text.Length)
            {
                if (TryIfChain(text, i, stronghold, progress, check, share, mentions, clock, out int end, out string chosen))
                {
                    written.Append(chosen);
                    i = end;
                    continue;
                }
                written.Append(text[i]);
                i++;
            }
            return written.ToString();
        }

        private static bool TryIfChain(string text, int start, Stronghold? stronghold, int progress, ChanceCheck? check, Func<IList<EventCondition>, ChanceCheck?>? share, EventMentions? mentions, EventClock clock, out int end, out string chosen)
        {
            end = start;
            chosen = string.Empty;
            if (!TryHeader(text, start, "if", out int bodyAt, out string header)) return false;

            var branches = new List<(string Header, string Body, bool Else)>();
            int cursor = bodyAt;
            int depth = 1;
            int bodyStart = bodyAt;
            bool sawElse = false;
            while (cursor < text.Length)
            {
                if (TryHeader(text, cursor, "if", out int nestedAt, out _))
                {
                    depth++;
                    cursor = nestedAt;
                    continue;
                }
                if (depth == 1 && !sawElse && TryHeader(text, cursor, "else if", out int elseIfAt, out string elseIfHeader))
                {
                    branches.Add((header, text.Substring(bodyStart, cursor - bodyStart), false));
                    header = elseIfHeader;
                    bodyStart = elseIfAt;
                    cursor = elseIfAt;
                    continue;
                }
                if (depth == 1 && !sawElse && TryHeader(text, cursor, "elseif", out int elseIfAt2, out string elseIfHeader2))
                {
                    branches.Add((header, text.Substring(bodyStart, cursor - bodyStart), false));
                    header = elseIfHeader2;
                    bodyStart = elseIfAt2;
                    cursor = elseIfAt2;
                    continue;
                }
                if (depth == 1 && !sawElse && TryElse(text, cursor, out int elseAt))
                {
                    branches.Add((header, text.Substring(bodyStart, cursor - bodyStart), false));
                    header = string.Empty;
                    sawElse = true;
                    bodyStart = elseAt;
                    cursor = elseAt;
                    continue;
                }
                if (TryEndIf(text, cursor, out int afterEnd))
                {
                    depth--;
                    if (depth == 0)
                    {
                        branches.Add((header, text.Substring(bodyStart, cursor - bodyStart), sawElse));
                        end = afterEnd;
                        chosen = PickBranch(text.Substring(start, end - start), branches, stronghold, progress, check?.Nest("txt:" + start), share, mentions, clock);
                        return true;
                    }
                    cursor = afterEnd;
                    continue;
                }
                cursor++;
            }
            return false;
        }

        private static string PickBranch(string raw, List<(string Header, string Body, bool Else)> branches, Stronghold? stronghold, int progress, ChanceCheck? check, Func<IList<EventCondition>, ChanceCheck?>? share, EventMentions? mentions, EventClock clock)
        {
            if (stronghold == null) return raw;
            var parsed = new List<(List<EventCondition>? Rows, string Body, bool Else)>();
            for (int i = 0; i < branches.Count; i++)
            {
                var branch = branches[i];
                if (branch.Else)
                {
                    parsed.Add((null, branch.Body, true));
                    continue;
                }
                if (!StoryTests.TryParse(branch.Header, out var rows)) return raw;
                parsed.Add((rows, branch.Body, false));
            }

            string? chosen = null;
            bool taken = false;
            for (int i = 0; i < parsed.Count; i++)
            {
                var branch = parsed[i];
                if (branch.Else)
                {
                    if (!taken) chosen = branch.Body;
                    break;
                }
                if (taken) continue;
                var scope = share?.Invoke(branch.Rows) ?? check?.Nest("b:" + i);
                if (EventService.ConditionsPass(stronghold, branch.Rows, scope, progress, mentions, clock))
                {
                    taken = true;
                    chosen = branch.Body;
                }
            }
            if (chosen == null) return string.Empty;
            string body = chosen.Trim('\r', '\n');
            return ApplyConditions(body, stronghold, progress, check, share, mentions, clock);
        }

        private static bool TryHeader(string text, int index, string keyword, out int bodyAt, out string header)
        {
            bodyAt = index;
            header = string.Empty;
            if (index >= text.Length || text[index] != '[') return false;
            int cursor = index + 1;
            if (!MatchWord(text, ref cursor, keyword)) return false;
            if (keyword == "if" && cursor < text.Length && char.IsLetterOrDigit(text[cursor])) return false;
            int close = text.IndexOf(']', cursor);
            if (close < 0) return false;
            header = text.Substring(cursor, close - cursor);
            bodyAt = close + 1;
            return true;
        }

        private static bool TryElse(string text, int index, out int bodyAt)
        {
            bodyAt = index;
            if (index >= text.Length || text[index] != '[') return false;
            int cursor = index + 1;
            if (!MatchWord(text, ref cursor, "else")) return false;
            if (cursor < text.Length && char.IsLetterOrDigit(text[cursor])) return false;
            int look = cursor;
            while (look < text.Length && char.IsWhiteSpace(text[look])) look++;
            int ifAt = look;
            if (MatchWord(text, ref ifAt, "if")) return false;
            while (cursor < text.Length && char.IsWhiteSpace(text[cursor])) cursor++;
            if (cursor >= text.Length || text[cursor] != ']') return false;
            bodyAt = cursor + 1;
            return true;
        }

        private static bool TryEndIf(string text, int index, out int after)
        {
            after = index;
            if (index >= text.Length || text[index] != '[') return false;
            int cursor = index + 1;
            while (cursor < text.Length && char.IsWhiteSpace(text[cursor])) cursor++;
            if (cursor >= text.Length || text[cursor] != '/') return false;
            cursor++;
            while (cursor < text.Length && char.IsWhiteSpace(text[cursor])) cursor++;
            if (!MatchWord(text, ref cursor, "if")) return false;
            while (cursor < text.Length && char.IsWhiteSpace(text[cursor])) cursor++;
            if (cursor >= text.Length || text[cursor] != ']') return false;
            after = cursor + 1;
            return true;
        }

        private static bool MatchWord(string text, ref int cursor, string word)
        {
            if (cursor + word.Length > text.Length) return false;
            if (!text.AsSpan(cursor, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase)) return false;
            cursor += word.Length;
            return true;
        }

        private static readonly Regex ProgressBlock = new Regex(@"\[(\d+)\](.*?)\[/\1\]", RegexOptions.Singleline | RegexOptions.Compiled);

        private static string Replace(Match match, EventMentions mentions)
        {
            string word = match.Groups[1].Value.ToLowerInvariant();
            bool numbered = match.Groups[2].Success;
            int number = numbered ? int.Parse(match.Groups[2].Value) : 0;
            string property = match.Groups[3].Success ? match.Groups[3].Value.ToLowerInvariant() : string.Empty;

            if (word == "culprit")
                return string.IsNullOrEmpty(mentions.Culprit) ? match.Value : mentions.Culprit;
            if (word is "village" or "town" or "city" or "fortress" or "castle" or "settlement")
                return PlaceToken(word, mentions);

            if (word is "building" or "buildings")
                return BuildingToken(match.Value, word, numbered, number, property, mentions);
            if (word is "npc" or "npcs")
                return NpcToken(match.Value, word, numbered, number, property, mentions);
            return match.Value;
        }

        private static string PlaceToken(string word, EventMentions mentions)
        {
            if (word == "settlement")
                return string.IsNullOrEmpty(mentions.SettlementName) ? "a settlement" : mentions.SettlementName;

            bool match = word switch
            {
                "village" => mentions.SettlementKind == "Village",
                "town" => mentions.SettlementKind == "Town",
                "city" => mentions.SettlementKind == "City",
                "fortress" or "castle" => mentions.SettlementKind == "Castle",
                _ => false
            };
            if (match && !string.IsNullOrEmpty(mentions.SettlementName))
                return mentions.SettlementName;
            return word switch
            {
                "village" => "a village",
                "town" => "a town",
                "city" => "a city",
                "fortress" or "castle" => "a fortress",
                _ => "a settlement"
            };
        }

        private static string BuildingToken(string raw, string word, bool numbered, int number, string property, EventMentions mentions)
        {
            if (property == "count" && !numbered)
                return mentions.Buildings.Count.ToString();
            if (word == "buildings" && !numbered && string.IsNullOrEmpty(property))
                return Join(mentions.Buildings.Select(b => b.Name), "no buildings");
            if (word == "buildings")
                return raw;

            int index = numbered ? number : 1;
            if (string.IsNullOrEmpty(property))
                property = "name";
            if (index == 1 && !numbered && mentions.Buildings.Count == 0 && property == "name")
                return "a building";
            if (index < 1 || index > mentions.Buildings.Count)
                return raw;
            return BuildingProperty(mentions.Buildings[index - 1], property, raw);
        }

        private static string NpcToken(string raw, string word, bool numbered, int number, string property, EventMentions mentions)
        {
            if (property == "count" && !numbered)
                return mentions.People.Count.ToString();
            if (word == "npcs" && !numbered && string.IsNullOrEmpty(property))
                return Join(mentions.People.Select(p => p.Name), "no one");
            if (word == "npcs")
                return raw;

            int index = numbered ? number : 1;
            if (string.IsNullOrEmpty(property))
                property = "name";
            if (index == 1 && !numbered && mentions.People.Count == 0 && property == "name")
                return "someone";
            if (index < 1 || index > mentions.People.Count)
                return raw;
            return NpcProperty(mentions.People[index - 1], property, raw);
        }

        private static string BuildingProperty(BuildingMention building, string property, string raw) => property switch
        {
            "name" => string.IsNullOrWhiteSpace(building.Name) ? "a building" : building.Name,
            "type" => building.Type,
            "condition" => building.Condition.ToString(),
            "damage" => building.Damage.ToString(),
            "status" => building.Status,
            "level" => building.Level.ToString(),
            _ => raw
        };

        private static string NpcProperty(NpcMention npc, string property, string raw) => property switch
        {
            "name" => string.IsNullOrWhiteSpace(npc.Name) ? "someone" : npc.Name,
            "title" => npc.Title,
            "type" => npc.Type,
            "gender" => npc.Gender,
            "age" => npc.Age,
            "status" or "currentstatus" => npc.Status,
            "health" => npc.Health,
            "hunger" => npc.Hunger,
            "assignment" => npc.Assignment,
            _ => raw
        };

        private static string Join(IEnumerable<string> names, string empty)
        {
            var list = names.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
            if (list.Count == 0) return empty;
            if (list.Count == 1) return list[0];
            if (list.Count == 2) return list[0] + " and " + list[1];
            return string.Join(", ", list.Take(list.Count - 1)) + ", and " + list[^1];
        }
    }

    /// <summary>Reads the tests written in an [if] header. The same tests the condition rows use.</summary>
    internal static class StoryTests
    {
        public static bool TryParse(string? header, out List<EventCondition> rows)
        {
            rows = new List<EventCondition>();
            var tokens = Lex(header ?? string.Empty);
            if (tokens.Count == 0) return true;
            int at = 0;
            bool first = true;
            while (at < tokens.Count)
            {
                var link = ConditionLink.And;
                if (!first && !TryLink(tokens, ref at, out link)) return false;
                bool invert = false;
                int open = 0;
                while (at < tokens.Count && tokens[at] == "(")
                {
                    open++;
                    at++;
                }
                if (at < tokens.Count && Is(tokens[at], "not"))
                {
                    invert = true;
                    at++;
                    while (at < tokens.Count && tokens[at] == "(")
                    {
                        open++;
                        at++;
                    }
                }
                if (!TryAtom(tokens, ref at, out var row)) return false;
                int close = 0;
                while (at < tokens.Count && tokens[at] == ")")
                {
                    close++;
                    at++;
                }
                row.Link = link;
                row.Invert = invert;
                row.Open = open;
                row.Close = close;
                rows.Add(row);
                first = false;
            }
            return true;
        }

        private static List<string> Lex(string text)
        {
            var tokens = new List<string>();
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    int start = ++i;
                    while (i < text.Length && text[i] != quote) i++;
                    tokens.Add(text.Substring(start, i - start));
                    if (i < text.Length) i++;
                    continue;
                }
                if (i + 1 < text.Length)
                {
                    string two = text.Substring(i, 2);
                    if (two is ">=" or "<=" or "==" or "!=" or "<>")
                    {
                        tokens.Add(two == "<>" ? "!=" : two);
                        i += 2;
                        continue;
                    }
                }
                if (c is '>' or '<' or '=')
                {
                    tokens.Add(c.ToString());
                    i++;
                    continue;
                }
                if (c is '(' or ')')
                {
                    tokens.Add(c.ToString());
                    i++;
                    continue;
                }
                int word = i;
                while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not '"' and not '\'' and not '>' and not '<' and not '=' and not '!' and not '(' and not ')')
                    i++;
                if (i > word)
                {
                    string token = text.Substring(word, i - word).Trim(',');
                    if (token.Length > 0) tokens.Add(token);
                }
            }
            return tokens;
        }

        private static bool TryAtom(List<string> tokens, ref int at, out EventCondition row)
        {
            row = new EventCondition();
            if (at >= tokens.Count) return false;
            string word = tokens[at];

            if (Is(word, "roll"))
            {
                at++;
                string name = string.Empty;
                if (at < tokens.Count && !IsRollMode(tokens[at]) && !TryCompare(tokens[at], out _))
                {
                    name = tokens[at];
                    at++;
                }
                string mode = "success";
                if (at < tokens.Count && IsRollMode(tokens[at]))
                {
                    mode = tokens[at].ToLowerInvariant();
                    at++;
                }
                row.Kind = EventConditionKind.Roll;
                row.Text = name;
                row.Value = mode;
                if (mode == "total")
                {
                    if (at >= tokens.Count || !TryCompare(tokens[at], out var totalCompare) || totalCompare == ConditionCompare.Range)
                        return false;
                    at++;
                    if (!TakeNumber(tokens, ref at, out int total)) return false;
                    row.Compare = totalCompare;
                    row.Amount = total;
                }
                return true;
            }
            if (word.StartsWith("{") && word.EndsWith("}") && word.Length > 2)
            {
                at++;
                if (at >= tokens.Count || !TryCompare(tokens[at], out var compare) || compare == ConditionCompare.Range)
                    return false;
                at++;
                if (at >= tokens.Count) return false;
                row.Kind = EventConditionKind.Tag;
                row.Text = word;
                row.Compare = compare;
                if (int.TryParse(tokens[at], out int number))
                {
                    row.Amount = number;
                    at++;
                }
                else
                {
                    row.Value = tokens[at];
                    at++;
                }
                return true;
            }
            if (Is(word, "season"))
            {
                at++;
                var seasons = new List<Season>();
                if (!TakeSeason(tokens, ref at, seasons)) return false;
                while (at + 1 < tokens.Count && Is(tokens[at], "or") && IsSeason(tokens[at + 1]))
                {
                    at++;
                    if (!TakeSeason(tokens, ref at, seasons)) return false;
                }
                row.Kind = EventConditionKind.Season;
                row.Seasons = seasons;
                return true;
            }
            if (Is(word, "bankrupt") || Is(word, "solvent"))
            {
                row.Kind = EventConditionKind.Bankrupt;
                row.Amount = Is(word, "solvent") ? 2 : 1;
                at++;
                return true;
            }
            if (Is(word, "no") && at + 1 < tokens.Count && Is(tokens[at + 1], "mark"))
            {
                at += 2;
                if (!TakeName(tokens, ref at, out string tag)) return false;
                row.Kind = EventConditionKind.ForbidTag;
                row.Text = tag;
                return true;
            }
            if (Is(word, "mark"))
            {
                at++;
                if (!TakeName(tokens, ref at, out string tag)) return false;
                row.Kind = EventConditionKind.RequireTag;
                row.Text = tag;
                return true;
            }
            if (Is(word, "project"))
            {
                at++;
                if (!TakeName(tokens, ref at, out string projectName)) return false;
                SkipWord(tokens, ref at, "at");
                if (!TakeName(tokens, ref at, out string buildingName)) return false;
                row.Kind = EventConditionKind.Project;
                row.Text = projectName;
                row.Post = buildingName;
                return true;
            }
            if (Is(word, "place"))
            {
                at++;
                if (!TakePlace(tokens, ref at, out var place)) return false;
                row.Kind = EventConditionKind.Place;
                row.Place = place;
                return true;
            }
            if (Is(word, "chance"))
            {
                at++;
                if (!TakeNumber(tokens, ref at, out int percent)) return false;
                if (at < tokens.Count && Is(tokens[at], "chance")) at++;
                row.Kind = EventConditionKind.Chance;
                row.Amount = percent;
                return true;
            }
            if (LooksLikePercent(word) && at + 1 < tokens.Count && Is(tokens[at + 1], "chance"))
            {
                if (!TakeNumber(tokens, ref at, out int percent)) return false;
                at++;
                row.Kind = EventConditionKind.Chance;
                row.Amount = percent;
                return true;
            }
            if (Is(word, "building") || Is(word, "ready"))
            {
                bool ready = Is(word, "ready");
                at++;
                if (!TakeName(tokens, ref at, out string name)) return false;
                row.Kind = ready ? EventConditionKind.BuildingReady : EventConditionKind.Building;
                row.Text = name;
                SkipWord(tokens, ref at, "of");
                if (HasValue(tokens, at))
                    return TakeBound(tokens, ref at, row, counted: true);
                return true;
            }
            if (Is(word, "resource"))
            {
                at++;
                if (at >= tokens.Count || !Enum.TryParse(tokens[at], true, out ResourceType resource)) return false;
                at++;
                row.Kind = EventConditionKind.Resource;
                row.Resource = resource;
                SkipWord(tokens, ref at, "of");
                return TakeBound(tokens, ref at, row, counted: false);
            }
            if (Enum.TryParse(word, true, out ResourceType resourceWord) && HasValue(tokens, at + 1))
            {
                at++;
                row.Kind = EventConditionKind.Resource;
                row.Resource = resourceWord;
                return TakeBound(tokens, ref at, row, counted: false);
            }
            if (Is(word, "people") && at + 1 < tokens.Count && Enum.TryParse(tokens[at + 1], true, out NPCType peopleType))
            {
                at += 2;
                row.Kind = EventConditionKind.People;
                row.Text = peopleType.ToString();
                SkipWord(tokens, ref at, "of");
                if (HasValue(tokens, at) && !TakeBound(tokens, ref at, row, counted: true)) return false;
                if (row.Amount <= 0) row.Amount = 1;
                return ReadPersonFilters(tokens, ref at, row);
            }
            if (TryCountOfPeople(tokens, ref at, out row)) return true;
            if (Enum.TryParse(word, true, out NPCType npcType))
            {
                at++;
                row.Kind = EventConditionKind.People;
                row.Text = npcType.ToString();
                SkipWord(tokens, ref at, "of");
                if (HasValue(tokens, at) && !TakeBound(tokens, ref at, row, counted: true)) return false;
                if (row.Amount <= 0) row.Amount = 1;
                return ReadPersonFilters(tokens, ref at, row);
            }
            if (TryLoosePerson(tokens, ref at, out row)) return true;
            if (Is(word, "turn") || (Is(word, "turns") && at + 1 < tokens.Count && Is(tokens[at + 1], "left")))
            {
                bool left = Is(word, "turns");
                at++;
                if (left) at++;
                row.Kind = left ? EventConditionKind.TurnsLeft : EventConditionKind.EventTurn;
                if (at < tokens.Count && Is(tokens[at], "is") && at + 1 < tokens.Count
                    && (Is(tokens[at + 1], "odd") || Is(tokens[at + 1], "even")))
                {
                    row.Compare = Is(tokens[at + 1], "odd") ? ConditionCompare.Odd : ConditionCompare.Even;
                    at += 2;
                    return true;
                }
                return TakeBound(tokens, ref at, row, counted: true);
            }
            if (!TrySubject(tokens, ref at, out var kind)) return false;
            row.Kind = kind;
            SkipWord(tokens, ref at, "of");
            if (kind == EventConditionKind.Starving && !HasValue(tokens, at))
            {
                row.Amount = 1;
                return true;
            }
            return TakeBound(tokens, ref at, row, counted: kind is EventConditionKind.Starving or EventConditionKind.Week or EventConditionKind.Progress);
        }

        private static bool TrySubject(List<string> tokens, ref int at, out EventConditionKind kind)
        {
            kind = EventConditionKind.Morale;
            if (at >= tokens.Count) return false;
            string word = tokens[at];
            if (Is(word, "morale")) kind = EventConditionKind.Morale;
            else if (Is(word, "reputation")) kind = EventConditionKind.Reputation;
            else if (Is(word, "population") || Is(word, "people")) kind = EventConditionKind.Population;
            else if (Is(word, "week")) kind = EventConditionKind.Week;
            else if (Is(word, "starving")) kind = EventConditionKind.Starving;
            else if (Is(word, "progress")) kind = EventConditionKind.Progress;
            else if (Is(word, "routes") || Is(word, "route")) kind = EventConditionKind.TradeRoutes;
            else if (Is(word, "trade"))
            {
                kind = EventConditionKind.TradeRoutes;
                at++;
                if (at < tokens.Count && (Is(tokens[at], "routes") || Is(tokens[at], "route"))) at++;
                return true;
            }
            else return false;
            at++;
            return true;
        }

        private static bool TryCountOfPeople(List<string> tokens, ref int at, out EventCondition row)
        {
            row = new EventCondition();
            if (at + 1 >= tokens.Count) return false;
            if (!int.TryParse(tokens[at].TrimEnd('%'), out int count)) return false;
            int cursor = at + 1;
            var made = new EventCondition { Kind = EventConditionKind.People, Amount = Math.Max(1, count) };
            if (!ReadPersonSubject(tokens, ref cursor, made)) return false;
            if (!ReadPersonFilters(tokens, ref cursor, made)) return false;
            at = cursor;
            row = made;
            return true;
        }

        private static bool TryLoosePerson(List<string> tokens, ref int at, out EventCondition row)
        {
            row = new EventCondition();
            if (at >= tokens.Count || !IsPersonLead(tokens[at])) return false;
            int cursor = at;
            var made = new EventCondition { Kind = EventConditionKind.People, Amount = 1 };
            if ((Is(tokens[cursor], "people") || Is(tokens[cursor], "someone"))
                && (cursor + 1 >= tokens.Count || !IsPersonFilter(tokens[cursor + 1])))
                return false;
            if (!ReadPersonSubject(tokens, ref cursor, made)) return false;
            if (!ReadPersonFilters(tokens, ref cursor, made)) return false;
            if (string.IsNullOrWhiteSpace(made.Text) && made.Where == PersonWhere.Any && made.Health == PersonHealth.Any
                && string.IsNullOrWhiteSpace(made.Skill) && made.PersonLevel <= 0 && string.IsNullOrWhiteSpace(made.Trait))
                return false;
            at = cursor;
            row = made;
            return true;
        }

        private static bool ReadPersonSubject(List<string> tokens, ref int at, EventCondition row)
        {
            bool sawWho = false;
            bool sawFilter = false;
            int guard = 0;
            while (at < tokens.Count && guard++ < 12)
            {
                string word = tokens[at];
                if (TryLinkWord(word, out _)) break;
                if (Is(word, "people") || Is(word, "someone"))
                {
                    at++;
                    sawWho = true;
                    break;
                }
                if (Enum.TryParse(word, true, out NPCType type))
                {
                    row.Text = type.ToString();
                    at++;
                    sawWho = true;
                    break;
                }
                int before = at;
                if (!ReadOnePersonFilter(tokens, ref at, row))
                {
                    if (at != before) return false;
                    break;
                }
                sawFilter = true;
            }
            return sawWho || sawFilter;
        }

        private static bool ReadPersonFilters(List<string> tokens, ref int at, EventCondition row)
        {
            while (at < tokens.Count && !TryLinkWord(tokens[at], out _))
            {
                int before = at;
                if (!ReadOnePersonFilter(tokens, ref at, row))
                    return at == before;
            }
            return true;
        }

        private static bool ReadOnePersonFilter(List<string> tokens, ref int at, EventCondition row)
        {
            if (at >= tokens.Count) return false;
            string word = tokens[at];
            if (Is(word, "available"))
            {
                row.Where = PersonWhere.Available;
                at++;
                return true;
            }
            if (Is(word, "assigned"))
            {
                at++;
                if (at < tokens.Count && Is(tokens[at], "to"))
                {
                    at++;
                    if (!TakePost(tokens, ref at, out string building)) return false;
                    row.Where = PersonWhere.Building;
                    row.Post = building;
                    return true;
                }
                row.Where = PersonWhere.Assigned;
                return true;
            }
            if (Is(word, "on") && at + 1 < tokens.Count && Is(tokens[at + 1], "mission"))
            {
                row.Where = PersonWhere.Mission;
                at += 2;
                return true;
            }
            if (Is(word, "with") || Is(word, "skill"))
            {
                at++;
                if (at >= tokens.Count) return false;
                row.Skill = SkillName(tokens[at]);
                at++;
                if (!TakeMinLevel(tokens, ref at, out int level)) return false;
                row.SkillLevel = level;
                return true;
            }
            if (Is(word, "sick"))
            {
                row.Health = PersonHealth.Sick;
                at++;
                return true;
            }
            if (Is(word, "well"))
            {
                row.Health = PersonHealth.Well;
                at++;
                return true;
            }
            if (Is(word, "dead"))
            {
                row.Health = PersonHealth.Dead;
                at++;
                return true;
            }
            if (Is(word, "injured"))
            {
                row.Health = PersonHealth.Injured;
                at++;
                return true;
            }
            if (Is(word, "health"))
            {
                at++;
                if (!TakeHealth(tokens, ref at, out var health)) return false;
                row.Health = health;
                return true;
            }
            if (Is(word, "level"))
            {
                at++;
                if (!TakeMinLevel(tokens, ref at, out int level)) return false;
                row.PersonLevel = level;
                return true;
            }
            if (Is(word, "trait"))
            {
                at++;
                if (at >= tokens.Count) return false;
                row.Trait = TraitName(tokens[at]);
                at++;
                return true;
            }
            return false;
        }

        private static bool TakeMinLevel(List<string> tokens, ref int at, out int level)
        {
            level = 1;
            if (at < tokens.Count && (tokens[at] == ">=" || Is(tokens[at], "at")))
            {
                if (tokens[at] == ">=") at++;
                else
                {
                    at++;
                    SkipWord(tokens, ref at, "least");
                }
            }
            return TakeNumber(tokens, ref at, out level);
        }

        private static bool TakeHealth(List<string> tokens, ref int at, out PersonHealth health)
        {
            health = PersonHealth.Any;
            if (at >= tokens.Count) return false;
            string word = tokens[at];
            at++;
            if (Is(word, "well")) health = PersonHealth.Well;
            else if (Is(word, "sick")) health = PersonHealth.Sick;
            else if (Is(word, "dead")) health = PersonHealth.Dead;
            else if (Is(word, "injured")) health = PersonHealth.Injured;
            else if (Is(word, "lightly") || Is(word, "light"))
            {
                health = PersonHealth.LightlyInjured;
                if (at < tokens.Count && Is(tokens[at], "injured")) at++;
            }
            else if (Is(word, "gravely") || Is(word, "grave"))
            {
                health = PersonHealth.GravelyInjured;
                if (at < tokens.Count && Is(tokens[at], "injured")) at++;
            }
            else return false;
            return true;
        }

        private static bool IsPersonLead(string word) =>
            Is(word, "available") || Is(word, "assigned") || Is(word, "sick") || Is(word, "well")
            || Is(word, "dead") || Is(word, "injured") || Is(word, "health") || Is(word, "trait")
            || Is(word, "with") || Is(word, "skill") || Is(word, "on") || Is(word, "level")
            || Is(word, "people") || Is(word, "someone");

        private static bool IsPersonFilter(string word) =>
            Is(word, "available") || Is(word, "assigned") || Is(word, "with") || Is(word, "skill")
            || Is(word, "sick") || Is(word, "health") || Is(word, "level") || Is(word, "trait")
            || Is(word, "on") || Is(word, "well") || Is(word, "dead") || Is(word, "injured");

        private static string SkillName(string word)
        {
            if (Enum.TryParse(word, true, out BasicSkill basic)) return basic.ToString();
            if (Enum.TryParse(word, true, out AdvancedSkill advanced)) return advanced.ToString();
            return word;
        }

        private static string TraitName(string word) =>
            Enum.TryParse(word, true, out NPCTraitType trait) ? trait.ToString() : word;

        private static bool TakeBound(List<string> tokens, ref int at, EventCondition row, bool counted)
        {
            SkipWord(tokens, ref at, "level");
            if (at >= tokens.Count) return false;
            string word = tokens[at];
            if (Is(word, "at"))
            {
                at++;
                SkipWord(tokens, ref at, "level");
                bool least = at < tokens.Count && Is(tokens[at], "least");
                bool most = at < tokens.Count && Is(tokens[at], "most");
                if (!least && !most) return false;
                at++;
                SkipWord(tokens, ref at, "level");
                if (!TakeNumber(tokens, ref at, out int bound)) return false;
                if (least && at + 2 < tokens.Count && Is(tokens[at], "and") && Is(tokens[at + 1], "at") && Is(tokens[at + 2], "most"))
                {
                    if (counted) return false;
                    at += 3;
                    SkipWord(tokens, ref at, "level");
                    if (!TakeNumber(tokens, ref at, out int max)) return false;
                    row.Min = bound;
                    row.Max = max;
                    return true;
                }
                if (counted)
                {
                    row.Amount = bound;
                    if (most || (least && row.Kind == EventConditionKind.Progress))
                        row.Compare = most ? ConditionCompare.LessOrEqual : ConditionCompare.GreaterOrEqual;
                    return true;
                }
                if (least) row.Min = bound;
                else row.Max = bound;
                return true;
            }
            if (Is(word, "is"))
            {
                at++;
                var compare = ConditionCompare.Equal;
                if (at < tokens.Count && Is(tokens[at], "not"))
                {
                    compare = ConditionCompare.NotEqual;
                    at++;
                }
                SkipWord(tokens, ref at, "level");
                if (!TakeNumber(tokens, ref at, out int amount)) return false;
                row.Compare = compare;
                row.Amount = amount;
                return true;
            }
            if (TryCompare(word, out var compareTo))
            {
                at++;
                SkipWord(tokens, ref at, "level");
                if (!TakeNumber(tokens, ref at, out int amount)) return false;
                row.Compare = compareTo;
                row.Amount = amount;
                return true;
            }
            if (!TakeNumber(tokens, ref at, out int bare)) return false;
            row.Amount = bare;
            if (!counted) row.Min = bare;
            return true;
        }

        private static bool TakeSeason(List<string> tokens, ref int at, List<Season> seasons)
        {
            if (at >= tokens.Count) return false;
            string word = Is(tokens[at], "autumn") ? "Fall" : tokens[at];
            if (!Enum.TryParse(word, true, out Season season)) return false;
            if (!seasons.Contains(season)) seasons.Add(season);
            at++;
            return true;
        }

        private static bool TakePlace(List<string> tokens, ref int at, out SettlementPick place)
        {
            place = SettlementPick.None;
            if (at >= tokens.Count) return false;
            string word = tokens[at];
            at++;
            if (Is(word, "village")) place = SettlementPick.Village;
            else if (Is(word, "town")) place = SettlementPick.Town;
            else if (Is(word, "city")) place = SettlementPick.City;
            else if (Is(word, "fortress") || Is(word, "castle")) place = SettlementPick.Fortress;
            else if (Is(word, "locked") || Is(word, "closed"))
            {
                place = SettlementPick.LockedTownOrCity;
                if (at < tokens.Count && (Is(tokens[at], "town") || Is(tokens[at], "city"))) at++;
            }
            return place != SettlementPick.None;
        }

        private static bool TakeName(List<string> tokens, ref int at, out string name) =>
            TakeWords(tokens, ref at, out name, filterStop: false);

        /// <summary>Building type after "assigned to". Stops before the next fact about the same person.</summary>
        private static bool TakePost(List<string> tokens, ref int at, out string name) =>
            TakeWords(tokens, ref at, out name, filterStop: true);

        private static bool TakeWords(List<string> tokens, ref int at, out string name, bool filterStop)
        {
            var parts = new List<string>();
            while (at < tokens.Count && !IsNameStop(tokens[at]) && !(filterStop && IsPersonFilter(tokens[at])))
            {
                parts.Add(tokens[at]);
                at++;
            }
            name = string.Join(" ", parts).Trim();
            return name.Length > 0;
        }

        private static bool TakeNumber(List<string> tokens, ref int at, out int number)
        {
            number = 0;
            SkipWord(tokens, ref at, "level");
            if (at >= tokens.Count) return false;
            if (!int.TryParse(tokens[at].TrimEnd('%'), out number)) return false;
            at++;
            return true;
        }

        private static bool HasValue(List<string> tokens, int at)
        {
            if (at >= tokens.Count) return false;
            string word = tokens[at];
            if (Is(word, "of") || Is(word, "level")) return HasValue(tokens, at + 1);
            if (Is(word, "at") || Is(word, "is")) return true;
            if (TryCompare(word, out _)) return true;
            return int.TryParse(word.TrimEnd('%'), out _);
        }

        private static void SkipWord(List<string> tokens, ref int at, string word)
        {
            if (at < tokens.Count && Is(tokens[at], word)) at++;
        }

        private static bool TryLink(List<string> tokens, ref int at, out ConditionLink link)
        {
            link = ConditionLink.And;
            if (at >= tokens.Count) return false;
            if (!TryLinkWord(tokens[at], out link)) return false;
            at++;
            return true;
        }

        private static bool TryLinkWord(string word, out ConditionLink link)
        {
            if (Is(word, "or")) { link = ConditionLink.Or; return true; }
            if (Is(word, "nand")) { link = ConditionLink.Nand; return true; }
            if (Is(word, "nor")) { link = ConditionLink.Nor; return true; }
            if (Is(word, "xor")) { link = ConditionLink.Xor; return true; }
            if (Is(word, "and")) { link = ConditionLink.And; return true; }
            link = ConditionLink.And;
            return false;
        }

        private static bool TryCompare(string word, out ConditionCompare compare)
        {
            if (word == ">=") { compare = ConditionCompare.GreaterOrEqual; return true; }
            if (word == "<=") { compare = ConditionCompare.LessOrEqual; return true; }
            if (word == "==" || word == "=") { compare = ConditionCompare.Equal; return true; }
            if (word == "!=") { compare = ConditionCompare.NotEqual; return true; }
            if (word == ">") { compare = ConditionCompare.Greater; return true; }
            if (word == "<") { compare = ConditionCompare.Less; return true; }
            compare = ConditionCompare.Range;
            return false;
        }

        private static bool IsNameStop(string token)
        {
            if (TryLinkWord(token, out _)) return true;
            if (Is(token, "not") || Is(token, "at") || Is(token, "is") || Is(token, "of") || Is(token, "level")) return true;
            if (TryCompare(token, out _)) return true;
            if (IsSubjectWord(token)) return true;
            return int.TryParse(token.TrimEnd('%'), out _);
        }

        private static bool IsSubjectWord(string word)
        {
            if (Is(word, "morale") || Is(word, "reputation") || Is(word, "population") || Is(word, "people")
                || Is(word, "week") || Is(word, "starving") || Is(word, "progress")
                || Is(word, "routes") || Is(word, "route") || Is(word, "trade")
                || Is(word, "season") || Is(word, "bankrupt") || Is(word, "solvent")
                || Is(word, "mark") || Is(word, "place") || Is(word, "chance")
                || Is(word, "building") || Is(word, "ready") || Is(word, "resource") || Is(word, "no")
                || Is(word, "roll") || Is(word, "project")
                || Is(word, "turn") || Is(word, "turns"))
                return true;
            if (Enum.TryParse<ResourceType>(word, true, out _)) return true;
            return Enum.TryParse<NPCType>(word, true, out _);
        }

        private static bool IsSeason(string word) =>
            Is(word, "autumn") || Enum.TryParse<Season>(word, true, out _);

        private static bool LooksLikePercent(string word) =>
            word.EndsWith("%") && int.TryParse(word.TrimEnd('%'), out _);

        private static bool Is(string token, string word) =>
            token.Equals(word, StringComparison.OrdinalIgnoreCase);

        private static bool IsRollMode(string token) =>
            Is(token, "success") || Is(token, "failure") || Is(token, "total");

        /// <summary>The condition phrase the story parser writes and reads back.</summary>
        public static string Canonical(IList<EventCondition>? rows) => Header(rows);

        /// <summary>Writes the [if] block the story parser reads. Caret is the start of the first passage.</summary>
        public static string Block(IEnumerable<(GroupClause Clause, IList<EventCondition>? Tests, string? Text)> branches, out int caret)
        {
            var lines = new List<string>();
            bool started = false;
            bool sawElse = false;
            caret = 0;
            foreach (var branch in branches)
            {
                if (branch.Clause == GroupClause.Shared) continue;
                if (sawElse) break;
                bool isElse = branch.Clause == GroupClause.Else;
                string header = isElse ? string.Empty : Header(branch.Tests);
                string keyword = isElse ? "else" : started ? "else if" : "if";
                if (isElse) sawElse = true;
                started = true;
                string open = keyword == "else" || header.Length == 0 ? $"[{keyword}]" : $"[{keyword} {header}]";
                lines.Add(open);
                if (caret == 0)
                    caret = open.Length + Environment.NewLine.Length;
                string body = branch.Text?.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n') ?? string.Empty;
                lines.Add(body.Replace("\n", Environment.NewLine));
            }
            if (!started)
            {
                caret = "[if]".Length + Environment.NewLine.Length;
                return "[if]" + Environment.NewLine + Environment.NewLine + "[/if]";
            }
            lines.Add("[/if]");
            return string.Join(Environment.NewLine, lines);
        }

        private static string Header(IList<EventCondition>? rows)
        {
            var parts = new List<string>();
            if (rows == null) return string.Empty;
            foreach (var row in rows)
            {
                if (row == null || !TryPhrase(row, out string phrase)) continue;
                if (row.Invert) phrase = "not " + phrase;
                phrase = new string('(', Math.Max(0, row.Open)) + phrase + new string(')', Math.Max(0, row.Close));
                parts.Add(parts.Count == 0 ? phrase : ConditionScript.Word(row.Link) + " " + phrase);
            }
            return string.Join(" ", parts);
        }

        private static bool TryPhrase(EventCondition row, out string phrase)
        {
            phrase = string.Empty;
            switch (row.Kind)
            {
                case EventConditionKind.Season:
                    var seasons = row.Seasons?.Select(SeasonWord).Where(word => word.Length > 0).ToList();
                    if (seasons == null || seasons.Count == 0) return false;
                    phrase = "season " + string.Join(" or ", seasons);
                    return true;
                case EventConditionKind.Bankrupt:
                    phrase = row.Amount == 2 ? "solvent" : "bankrupt";
                    return true;
                case EventConditionKind.RequireTag:
                    if (string.IsNullOrWhiteSpace(row.Text)) return false;
                    phrase = "mark " + Quote(row.Text.Trim());
                    return true;
                case EventConditionKind.ForbidTag:
                    if (string.IsNullOrWhiteSpace(row.Text)) return false;
                    phrase = "no mark " + Quote(row.Text.Trim());
                    return true;
                case EventConditionKind.Place:
                    phrase = row.Place switch
                    {
                        SettlementPick.Village => "place village",
                        SettlementPick.Town => "place town",
                        SettlementPick.City => "place city",
                        SettlementPick.Fortress => "place fortress",
                        SettlementPick.LockedTownOrCity => "place locked",
                        _ => string.Empty
                    };
                    return phrase.Length > 0;
                case EventConditionKind.Chance:
                    phrase = "chance " + Math.Clamp(row.Amount, 0, 100);
                    return true;
                case EventConditionKind.Project:
                    if (string.IsNullOrWhiteSpace(row.Text) || string.IsNullOrWhiteSpace(row.Post)) return false;
                    phrase = "project " + Quote(row.Text.Trim()) + " at " + Quote(row.Post.Trim());
                    return true;
                case EventConditionKind.EventTurn:
                case EventConditionKind.TurnsLeft:
                    string clockName = row.Kind == EventConditionKind.EventTurn ? "turn" : "turns left";
                    if (row.Compare == ConditionCompare.Odd)
                    {
                        phrase = clockName + " is odd";
                        return true;
                    }
                    if (row.Compare == ConditionCompare.Even)
                    {
                        phrase = clockName + " is even";
                        return true;
                    }
                    var clockCompare = row.Compare == ConditionCompare.Range ? ConditionCompare.Equal : row.Compare;
                    phrase = clockName + " " + ConditionScript.Symbol(clockCompare) + " " + row.Amount;
                    return true;
                case EventConditionKind.Roll:
                    string who = string.IsNullOrWhiteSpace(row.Text) ? string.Empty : Quote(row.Text.Trim()) + " ";
                    string modeWord = row.Value?.Trim().ToLowerInvariant() ?? "success";
                    if (modeWord == "failure")
                        phrase = "roll " + who + "failure";
                    else if (modeWord == "total")
                    {
                        var compare = row.Compare == ConditionCompare.Range ? ConditionCompare.GreaterOrEqual : row.Compare;
                        phrase = "roll " + who + "total " + ConditionScript.Symbol(compare) + " " + row.Amount;
                    }
                    else
                        phrase = "roll " + who + "success";
                    return true;
                case EventConditionKind.Tag:
                    if (string.IsNullOrWhiteSpace(row.Text)) return false;
                    string sign = ConditionScript.Symbol(row.Compare == ConditionCompare.Range ? ConditionCompare.Equal : row.Compare);
                    string right = string.IsNullOrEmpty(row.Value) ? row.Amount.ToString() : "\"" + row.Value.Trim().Replace("\"", "") + "\"";
                    phrase = row.Text.Trim() + " " + sign + " " + right;
                    return true;
                case EventConditionKind.Building:
                case EventConditionKind.BuildingReady:
                    if (string.IsNullOrWhiteSpace(row.Text)) return false;
                    string building = row.Kind == EventConditionKind.BuildingReady ? "ready" : "building";
                    string name = Quote(row.Text.Trim());
                    phrase = row.Compare == ConditionCompare.Range
                        ? (row.Amount > 0 ? $"{building} {name} at least {row.Amount}" : $"{building} {name}")
                        : $"{building} {name} {ConditionScript.Symbol(row.Compare)} {row.Amount}";
                    return true;
                case EventConditionKind.People:
                    phrase = PersonPhrase(row);
                    return phrase.Length > 0;
                case EventConditionKind.Progress:
                    phrase = row.Compare == ConditionCompare.Range
                        ? $"progress == {row.Amount}"
                        : $"progress {ConditionScript.Symbol(row.Compare)} {row.Amount}";
                    return true;
                case EventConditionKind.Starving:
                    phrase = row.Compare == ConditionCompare.Range
                        ? $"starving at least {Math.Max(0, row.Amount)}"
                        : $"starving {ConditionScript.Symbol(row.Compare)} {row.Amount}";
                    return true;
                case EventConditionKind.Week:
                    phrase = row.Compare == ConditionCompare.Range
                        ? $"week {Math.Max(0, row.Amount)}"
                        : $"week {ConditionScript.Symbol(row.Compare)} {row.Amount}";
                    return true;
                case EventConditionKind.Morale:
                case EventConditionKind.Reputation:
                case EventConditionKind.Population:
                case EventConditionKind.TradeRoutes:
                case EventConditionKind.Resource:
                    string subject = row.Kind switch
                    {
                        EventConditionKind.Reputation => "reputation",
                        EventConditionKind.Population => "population",
                        EventConditionKind.TradeRoutes => "routes",
                        EventConditionKind.Resource => row.Resource.ToString().ToLowerInvariant(),
                        _ => "morale"
                    };
                    if (row.Compare != ConditionCompare.Range)
                    {
                        phrase = $"{subject} {ConditionScript.Symbol(row.Compare)} {row.Amount}";
                        return true;
                    }
                    bool hasMin = row.Min >= 0;
                    bool hasMax = row.Max >= 0;
                    if (!hasMin && !hasMax) return false;
                    if (hasMin && hasMax) phrase = $"{subject} at least {row.Min} and at most {row.Max}";
                    else if (hasMin) phrase = $"{subject} at least {row.Min}";
                    else phrase = $"{subject} at most {row.Max}";
                    return true;
                default:
                    return false;
            }
        }

        private static string SeasonWord(Season season) => season switch
        {
            Season.Summer => "summer",
            Season.Fall => "fall",
            Season.Winter => "winter",
            _ => "spring"
        };

        private static string PersonPhrase(EventCondition row)
        {
            string who = string.IsNullOrWhiteSpace(row.Text) ? "people" : Quote(row.Text.Trim());
            string tail = PersonTail(row);
            if (row.Compare == ConditionCompare.Range)
                return $"{Math.Max(1, row.Amount)} {who}{tail}";
            return $"{who} {ConditionScript.Symbol(row.Compare)} {row.Amount}{tail}";
        }

        private static string PersonTail(EventCondition row)
        {
            var parts = new List<string>();
            if (row.Where == PersonWhere.Available) parts.Add("available");
            else if (row.Where == PersonWhere.Assigned) parts.Add("assigned");
            else if (row.Where == PersonWhere.Building && !string.IsNullOrWhiteSpace(row.Post))
                parts.Add("assigned to " + Quote(row.Post.Trim()));
            else if (row.Where == PersonWhere.Mission) parts.Add("on mission");
            if (!string.IsNullOrWhiteSpace(row.Skill))
            {
                int level = row.SkillLevel > 0 ? row.SkillLevel : 1;
                parts.Add($"with {row.Skill.Trim()} >= {level}");
            }
            if (row.Health == PersonHealth.Sick) parts.Add("sick");
            else if (row.Health == PersonHealth.Well) parts.Add("well");
            else if (row.Health == PersonHealth.Dead) parts.Add("dead");
            else if (row.Health == PersonHealth.Injured) parts.Add("injured");
            else if (row.Health == PersonHealth.LightlyInjured) parts.Add("health lightly injured");
            else if (row.Health == PersonHealth.GravelyInjured) parts.Add("health gravely injured");
            if (row.PersonLevel > 0) parts.Add($"level >= {row.PersonLevel}");
            if (!string.IsNullOrWhiteSpace(row.Trait)) parts.Add("trait " + row.Trait.Trim());
            return parts.Count == 0 ? string.Empty : " " + string.Join(" ", parts);
        }

        private static string Quote(string name)
        {
            bool plain = name.All(char.IsLetterOrDigit);
            return plain ? name : "\"" + name.Replace("\"", "") + "\"";
        }
    }
}
