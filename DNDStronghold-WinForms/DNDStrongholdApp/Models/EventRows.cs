using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace DNDStrongholdApp.Models
{
    public enum EventConditionKind
    {
        Season,
        Morale,
        Starving,
        Reputation,
        Population,
        Week,
        Bankrupt,
        Building,
        People,
        TradeRoutes,
        Resource,
        RequireTag,
        ForbidTag,
        Place,
        BuildingReady,
        Progress,
        Chance,
        Tag,
        Roll,
        Project,
        EventTurn,
        TurnsLeft
    }

    /// <summary>Where a counted person is. Any ignores assignment.</summary>
    public enum PersonWhere
    {
        Any,
        Available,
        Assigned,
        Building,
        Mission
    }

    /// <summary>Health of a counted person. Any counts the living and ignores health.</summary>
    public enum PersonHealth
    {
        Any,
        Well,
        Sick,
        LightlyInjured,
        GravelyInjured,
        Injured,
        Dead
    }

    /// <summary>How a test joins the result of the tests above it. The first test in a list ignores this.</summary>
    public enum ConditionLink
    {
        And,
        Or,
        Nand,
        Nor,
        Xor
    }

    /// <summary>Range keeps the older at-least and at-most fields. The other signs compare against Amount.</summary>
    public enum ConditionCompare
    {
        Range,
        Equal,
        NotEqual,
        Greater,
        GreaterOrEqual,
        Less,
        LessOrEqual,
        Odd,
        Even
    }

    /// <summary>Shared checks the group on its own. If, else if, and else are one chain: the first match runs.</summary>
    public enum GroupClause
    {
        Shared,
        If,
        ElseIf,
        Else
    }

    public enum EventEffectKind
    {
        Morale,
        Reputation,
        Resource,
        Damage,
        Casualties,
        Heal,
        Offer,
        OpenRoute,
        WaivePlace,
        OpenNamedPlace,
        Arrivals,
        AddTag,
        RemoveTag,
        Perception,
        WeeklyMorale,
        WeeklyResource,
        Sickness,
        Discovery,
        FollowUp,
        Progress,
        TableRoll,
        Comment,
        Journal
    }

    /// <summary>One requirement. The event editor adds these one at a time.</summary>
    public class EventCondition
    {
        public EventConditionKind Kind { get; set; }
        public List<Season> Seasons { get; set; } = new List<Season>();
        public int Min { get; set; } = -1;
        public int Max { get; set; } = -1;
        /// <summary>A count, a building level, or 1 for bankrupt and 2 for solvent.</summary>
        public int Amount { get; set; }
        public string Text { get; set; } = string.Empty;
        public ResourceType Resource { get; set; }
        public SettlementPick Place { get; set; } = SettlementPick.None;
        /// <summary>How this test joins the ones above it. Ignored on the first test in the list.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public ConditionLink Link { get; set; } = ConditionLink.And;
        /// <summary>Parentheses drawn before this test. They group it with the tests that follow.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Open { get; set; }
        /// <summary>Parentheses drawn after this test.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Close { get; set; }
        /// <summary>Flips this test before it joins the others.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Invert { get; set; }
        /// <summary>Range keeps the older bounds. Any other sign compares the live number with Amount.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public ConditionCompare Compare { get; set; } = ConditionCompare.Range;
        /// <summary>People. Skill name. Empty means skill is not part of the test.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Skill { get; set; } = string.Empty;
        /// <summary>People. Minimum skill level when Skill is set. 0 means at least 1.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int SkillLevel { get; set; }
        /// <summary>People. Building type when Where is Building.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Post { get; set; } = string.Empty;
        /// <summary>People. Available, assigned, a chosen building, or on a mission.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public PersonWhere Where { get; set; } = PersonWhere.Any;
        /// <summary>People. Well, sick, injured, or dead.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public PersonHealth Health { get; set; } = PersonHealth.Any;
        /// <summary>People. Minimum character level. 0 means any level.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int PersonLevel { get; set; }
        /// <summary>People. Trait they must have. Empty means any trait.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Trait { get; set; } = string.Empty;
        /// <summary>Tag. Text to compare with the tag. Empty means Amount is the number.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Value { get; set; } = string.Empty;

        public EventCondition Copy() => new EventCondition
        {
            Kind = Kind,
            Seasons = Seasons == null ? new List<Season>() : Seasons.ToList(),
            Min = Min,
            Max = Max,
            Amount = Amount,
            Text = Text,
            Resource = Resource,
            Place = Place,
            Link = Link,
            Open = Open,
            Close = Close,
            Invert = Invert,
            Compare = Compare,
            Skill = Skill,
            SkillLevel = SkillLevel,
            Post = Post,
            Where = Where,
            Health = Health,
            PersonLevel = PersonLevel,
            Trait = Trait,
            Value = Value
        };

        public static bool IsRepeatable(EventConditionKind kind) =>
            kind is EventConditionKind.Building
                or EventConditionKind.BuildingReady
                or EventConditionKind.Resource
                or EventConditionKind.RequireTag
                or EventConditionKind.ForbidTag
                or EventConditionKind.Chance
                or EventConditionKind.People
                or EventConditionKind.Tag
                or EventConditionKind.Roll
                or EventConditionKind.Project
                or EventConditionKind.EventTurn
                or EventConditionKind.TurnsLeft;

        public static string KindTitle(EventConditionKind kind) => kind switch
        {
            EventConditionKind.Season => "Season",
            EventConditionKind.Morale => "Morale",
            EventConditionKind.Starving => "People starving",
            EventConditionKind.Reputation => "Reputation",
            EventConditionKind.Population => "Population",
            EventConditionKind.Week => "Week",
            EventConditionKind.Bankrupt => "Solvency",
            EventConditionKind.Building => "Needs a building",
            EventConditionKind.BuildingReady => "Building is ready",
            EventConditionKind.Progress => "Progress is",
            EventConditionKind.People => "Needs people",
            EventConditionKind.TradeRoutes => "Open trade routes",
            EventConditionKind.Resource => "Stores",
            EventConditionKind.RequireTag => "Must have a mark",
            EventConditionKind.ForbidTag => "Must not have a mark",
            EventConditionKind.Place => "Place in the story",
            EventConditionKind.Chance => "Random chance",
            EventConditionKind.Tag => "Tag",
            EventConditionKind.Roll => "Table roll",
            EventConditionKind.Project => "Ongoing project",
            EventConditionKind.EventTurn => "This turn",
            EventConditionKind.TurnsLeft => "Turns left",
            _ => kind.ToString()
        };

        public override string ToString() => Summary();

        public string Summary()
        {
            if (Kind == EventConditionKind.Tag)
                return TagSummary();
            if (Kind == EventConditionKind.Roll)
                return RollSummary();
            if (Kind == EventConditionKind.Project)
                return ProjectSummary();
            if (Kind is EventConditionKind.EventTurn or EventConditionKind.TurnsLeft)
                return ClockSummary();
            if (Kind == EventConditionKind.People)
                return PeopleSummary();
            if (Compare != ConditionCompare.Range && ComparedSubject(out string subject))
                return $"{subject} {ConditionScript.Symbol(Compare)} {Amount}";
            switch (Kind)
            {
                case EventConditionKind.Season:
                    return Seasons == null || Seasons.Count == 0 ? "Season" : string.Join(" or ", Seasons);
                case EventConditionKind.Morale:
                    return Range("Morale", Min, Max);
                case EventConditionKind.Starving:
                    return $"At least {Amount} starving";
                case EventConditionKind.Reputation:
                    return Range("Reputation", Min, Max);
                case EventConditionKind.Population:
                    return Range("People", Min, Max);
                case EventConditionKind.Week:
                    return $"Week {Amount} or later";
                case EventConditionKind.Bankrupt:
                    return Amount == 2 ? "Only while solvent" : "Only while bankrupt";
                case EventConditionKind.Building:
                    return Amount > 0 ? $"Needs a {Text} of at least level {Amount}" : $"Needs a {Text}";
                case EventConditionKind.BuildingReady:
                    return Amount > 0 ? $"{Text} is ready, at least level {Amount}" : $"{Text} is ready to use";
                case EventConditionKind.Progress:
                    return $"Progress is {Amount}";
                case EventConditionKind.People:
                    return $"Needs {Math.Max(1, Amount)} {Text}";
                case EventConditionKind.TradeRoutes:
                    return Range("Open trade routes", Min, Max);
                case EventConditionKind.Resource:
                    return Range(Resource.ToString(), Min, Max);
                case EventConditionKind.RequireTag:
                    return $"Mark: {Text}";
                case EventConditionKind.ForbidTag:
                    return $"No mark: {Text}";
                case EventConditionKind.Chance:
                    return $"{Math.Clamp(Amount, 0, 100)}% chance";
                case EventConditionKind.Place:
                    return Place switch
                    {
                        SettlementPick.Village => "A village",
                        SettlementPick.Town => "A town",
                        SettlementPick.City => "A city",
                        SettlementPick.Fortress => "A fortress",
                        SettlementPick.LockedTownOrCity => "A town or city the hold cannot trade with yet",
                        _ => "A place"
                    };
                default:
                    return KindTitle(Kind);
            }
        }

        private string PeopleSummary()
        {
            var who = new List<string>();
            if (Where == PersonWhere.Available) who.Add("available");
            who.Add(string.IsNullOrWhiteSpace(Text) ? "people" : Text.Trim());
            if (!string.IsNullOrWhiteSpace(Skill))
                who.Add($"{Skill.Trim()} >= {(SkillLevel > 0 ? SkillLevel : 1)}");
            if (Where == PersonWhere.Assigned) who.Add("assigned to a building");
            else if (Where == PersonWhere.Building)
                who.Add("assigned to " + (string.IsNullOrWhiteSpace(Post) ? "a building" : Post.Trim()));
            else if (Where == PersonWhere.Mission) who.Add("on a mission");
            switch (Health)
            {
                case PersonHealth.Well: who.Add("well"); break;
                case PersonHealth.Sick: who.Add("sick"); break;
                case PersonHealth.LightlyInjured: who.Add("lightly injured"); break;
                case PersonHealth.GravelyInjured: who.Add("gravely injured"); break;
                case PersonHealth.Injured: who.Add("injured"); break;
                case PersonHealth.Dead: who.Add("dead"); break;
            }
            if (PersonLevel > 0) who.Add($"level >= {PersonLevel}");
            if (!string.IsNullOrWhiteSpace(Trait)) who.Add("trait " + Trait.Trim());
            string body = string.Join(", ", who);
            if (Compare == ConditionCompare.Range)
                return $"At least {Math.Max(1, Amount)} {body}";
            return $"{body} {ConditionScript.Symbol(Compare)} {Amount}";
        }

        private bool ComparedSubject(out string subject)
        {
            subject = Kind switch
            {
                EventConditionKind.Morale => "Morale",
                EventConditionKind.Reputation => "Reputation",
                EventConditionKind.Population => "People",
                EventConditionKind.TradeRoutes => "Open trade routes",
                EventConditionKind.Resource => Resource.ToString(),
                EventConditionKind.Starving => "Starving",
                EventConditionKind.Week => "Week",
                EventConditionKind.People => string.IsNullOrWhiteSpace(Text) ? "People" : Text.Trim(),
                EventConditionKind.Building => string.IsNullOrWhiteSpace(Text) ? "Building level" : Text.Trim() + " level",
                EventConditionKind.BuildingReady => string.IsNullOrWhiteSpace(Text) ? "Ready building level" : Text.Trim() + " level",
                EventConditionKind.Progress => "Progress",
                _ => string.Empty
            };
            return subject.Length > 0;
        }

        private string TagSummary()
        {
            string tag = string.IsNullOrWhiteSpace(Text) ? "{tag}" : Text.Trim();
            string sign = ConditionScript.Symbol(Compare == ConditionCompare.Range ? ConditionCompare.Equal : Compare);
            string right = string.IsNullOrEmpty(Value) ? Amount.ToString() : "\"" + Value.Trim() + "\"";
            return $"{tag} {sign} {right}";
        }

        private string RollSummary()
        {
            string name = string.IsNullOrWhiteSpace(Text) ? "the roll" : "\"" + Text.Trim() + "\"";
            if (string.Equals(Value, "failure", StringComparison.OrdinalIgnoreCase))
                return "roll " + name + " is a failure";
            if (string.Equals(Value, "total", StringComparison.OrdinalIgnoreCase))
            {
                var compare = Compare == ConditionCompare.Range ? ConditionCompare.GreaterOrEqual : Compare;
                return "roll " + name + " total " + ConditionScript.Symbol(compare) + " " + Amount;
            }
            return "roll " + name + " is a success";
        }

        private string ClockSummary()
        {
            string name = Kind == EventConditionKind.EventTurn ? "Turn" : "Turns left";
            if (Compare == ConditionCompare.Odd) return name + " is odd";
            if (Compare == ConditionCompare.Even) return name + " is even";
            var compare = Compare == ConditionCompare.Range ? ConditionCompare.Equal : Compare;
            return name + " " + ConditionScript.Symbol(compare) + " " + Amount;
        }

        private string ProjectSummary()
        {
            string project = string.IsNullOrWhiteSpace(Text) ? "Project" : Text.Trim();
            string where = string.IsNullOrWhiteSpace(Post) ? "" : " at " + Post.Trim();
            return project + where + " is running";
        }

        private static string Range(string name, int min, int max)
        {
            bool hasMin = min >= 0;
            bool hasMax = max >= 0;
            if (hasMin && hasMax) return $"{name} at least {min} and at most {max}";
            if (hasMin) return $"{name} at least {min}";
            if (hasMax) return $"{name} at most {max}";
            return name;
        }
    }

    /// <summary>One consequence. Ongoing kinds apply while the event runs. The rest apply when it resolves.</summary>
    public class EventEffect
    {
        public EventEffectKind Kind { get; set; }
        public int Amount { get; set; }
        public ResourceType Resource { get; set; }
        public string Text { get; set; } = string.Empty;
        public int Min { get; set; }
        public int Max { get; set; } = 100;
        public bool RandomAmount { get; set; }
        public bool RandomCount { get; set; }
        public int Count { get; set; } = 1;
        public int CountMin { get; set; } = 1;
        public int CountMax { get; set; } = 3;
        public CasualtySpec? Casualties { get; set; }
        public ArrivalSpec? Arrivals { get; set; }
        public GoodsOffer? Offer { get; set; }
        /// <summary>Heal only. One entry per person. An empty entry is a random eligible person.</summary>
        public List<string> Targets { get; set; } = new List<string>();
        public int Chance { get; set; }
        public int Chance2 { get; set; }
        public int Extra { get; set; }
        public int Extra2 { get; set; }
        public bool Flag { get; set; }
        public string Group { get; set; } = string.Empty;
        public string LinkText { get; set; } = string.Empty;
        /// <summary>Checked when this effect is about to happen. Empty means it always happens.</summary>
        public List<EventCondition> Conditions { get; set; } = new List<EventCondition>();
        /// <summary>Name of a shared condition group. Empty means this effect is not in one.</summary>
        public string ConditionGroup { get; set; } = string.Empty;
        /// <summary>Order of this line among the effects and branches in the same branch. Zero keeps the original order.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Order { get; set; }
        /// <summary>Table roll. The players roll the die. The app adds the bonuses.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TableRollSpec? Roll { get; set; }

        public static bool IsRepeatable(EventEffectKind kind) => true;

        public static bool IsOngoing(EventEffectKind kind) =>
            kind is EventEffectKind.Perception
                or EventEffectKind.WeeklyMorale
                or EventEffectKind.WeeklyResource
                or EventEffectKind.Sickness;

        public static string KindTitle(EventEffectKind kind) => kind switch
        {
            EventEffectKind.Morale => "Morale",
            EventEffectKind.Reputation => "Reputation",
            EventEffectKind.Resource => "Resources",
            EventEffectKind.Damage => "Damage buildings",
            EventEffectKind.Casualties => "Hurt people",
            EventEffectKind.Heal => "Heal",
            EventEffectKind.Offer => "Buy goods",
            EventEffectKind.OpenRoute => "Open a route",
            EventEffectKind.WaivePlace => "Let the named place trade",
            EventEffectKind.OpenNamedPlace => "Open a route to the named place",
            EventEffectKind.Arrivals => "People arrive",
            EventEffectKind.AddTag => "Add a mark",
            EventEffectKind.RemoveTag => "Remove a mark",
            EventEffectKind.Perception => "Perception while it runs",
            EventEffectKind.WeeklyMorale => "Morale each week",
            EventEffectKind.WeeklyResource => "Resources each week",
            EventEffectKind.Sickness => "People fall ill",
            EventEffectKind.Discovery => "If the crime is discovered",
            EventEffectKind.FollowUp => "May start another event",
            EventEffectKind.Progress => "Set progress",
            EventEffectKind.TableRoll => "Table roll",
            EventEffectKind.Comment => "Comment",
            EventEffectKind.Journal => "Journal text",
            _ => kind.ToString()
        };

        public static bool Allowed(EventEffectKind kind, EventTemplateKind template, bool forChoice)
        {
            if (kind is EventEffectKind.TableRoll or EventEffectKind.Comment or EventEffectKind.Journal)
                return true;
            if (kind == EventEffectKind.Progress)
                return forChoice;
            if (forChoice)
            {
                return kind is not EventEffectKind.Perception
                    and not EventEffectKind.WeeklyMorale
                    and not EventEffectKind.WeeklyResource
                    and not EventEffectKind.Sickness
                    and not EventEffectKind.Discovery;
            }

            return template switch
            {
                EventTemplateKind.Disaster => kind is EventEffectKind.Morale or EventEffectKind.Reputation
                    or EventEffectKind.Resource or EventEffectKind.Damage or EventEffectKind.Casualties
                    or EventEffectKind.Heal or EventEffectKind.AddTag or EventEffectKind.RemoveTag
                    or EventEffectKind.Perception or EventEffectKind.Sickness or EventEffectKind.FollowUp,
                EventTemplateKind.Criminal => Allowed(kind, EventTemplateKind.Disaster, false) || kind == EventEffectKind.Discovery,
                EventTemplateKind.Weather => kind is EventEffectKind.Morale or EventEffectKind.Reputation
                    or EventEffectKind.Resource or EventEffectKind.Perception
                    or EventEffectKind.AddTag or EventEffectKind.RemoveTag
                    or EventEffectKind.FollowUp,
                EventTemplateKind.Morale => kind is EventEffectKind.Morale or EventEffectKind.Reputation
                    or EventEffectKind.Resource or EventEffectKind.Damage or EventEffectKind.Casualties
                    or EventEffectKind.Heal or EventEffectKind.AddTag or EventEffectKind.RemoveTag
                    or EventEffectKind.FollowUp,
                EventTemplateKind.Arrival => kind is EventEffectKind.Arrivals or EventEffectKind.Morale
                    or EventEffectKind.Reputation or EventEffectKind.Resource or EventEffectKind.Heal
                    or EventEffectKind.AddTag or EventEffectKind.RemoveTag or EventEffectKind.FollowUp,
                _ => true
            };
        }

        public static EventEffect Create(EventEffectKind kind) => kind switch
        {
            EventEffectKind.Morale => new EventEffect { Kind = kind, Amount = -2 },
            EventEffectKind.Reputation => new EventEffect { Kind = kind, Amount = 1 },
            EventEffectKind.Resource => new EventEffect { Kind = kind, Resource = ResourceType.Food, Amount = -5 },
            EventEffectKind.Damage => new EventEffect
            {
                Kind = kind,
                RandomAmount = true,
                Min = 15,
                Max = 60,
                Count = 1,
                CountMin = 1,
                CountMax = 2
            },
            EventEffectKind.Casualties => new EventEffect
            {
                Kind = kind,
                Casualties = new CasualtySpec { Count = 1, LightChance = 60, DeathChance = 10 }
            },
            EventEffectKind.Heal => new EventEffect { Kind = kind, Amount = 1 },
            EventEffectKind.Progress => new EventEffect { Kind = kind, Amount = 1 },
            EventEffectKind.Offer => new EventEffect
            {
                Kind = kind,
                Offer = new GoodsOffer { ResourceType = ResourceType.Food, Amount = 20, GoldCost = 30 }
            },
            EventEffectKind.OpenRoute => new EventEffect { Kind = kind, Text = "*", Extra = 50 },
            EventEffectKind.Arrivals => new EventEffect { Kind = kind, Arrivals = new ArrivalSpec() },
            EventEffectKind.Perception => new EventEffect { Kind = kind, Amount = -2 },
            EventEffectKind.WeeklyMorale => new EventEffect { Kind = kind, Amount = -1 },
            EventEffectKind.WeeklyResource => new EventEffect { Kind = kind, Resource = ResourceType.Food, Amount = -2 },
            EventEffectKind.Sickness => new EventEffect { Kind = kind, Extra = 2 },
            EventEffectKind.Discovery => new EventEffect { Kind = kind, Chance = 40, Chance2 = 50, Extra = -4 },
            EventEffectKind.FollowUp => new EventEffect { Kind = kind, Chance = 8 },
            EventEffectKind.TableRoll => new EventEffect
            {
                Kind = kind,
                Roll = new TableRollSpec { Name = "Roll", Die = TableDie.D20, DC = 12 }
            },
            EventEffectKind.Comment => new EventEffect { Kind = kind, Text = "" },
            EventEffectKind.Journal => new EventEffect { Kind = kind, Text = "" },
            _ => new EventEffect { Kind = kind }
        };

        public override string ToString() => Summary();

        /// <summary>The effect itself, without the group name. Own conditions stay on the line.</summary>
        public string Body()
        {
            string text = Describe();
            string when = ConditionScript.Inline(Conditions);
            if (when.Length > 0)
                text += " when " + when;
            return text;
        }

        public string Summary()
        {
            string text = Body();
            if (!string.IsNullOrWhiteSpace(ConditionGroup))
                text = $"[{ConditionGroup.Trim()}] " + text;
            return text;
        }

        private string Describe()
        {
            switch (Kind)
            {
                case EventEffectKind.Morale:
                    return $"Morale {Signed(Amount)}";
                case EventEffectKind.Reputation:
                    return $"Reputation {Signed(Amount)}";
                case EventEffectKind.Resource:
                    if (RandomAmount)
                        return $"{Resource} {Min} to {Max}";
                    return $"{Resource} {Signed(Amount)}";
                case EventEffectKind.Damage:
                    string harm = RandomAmount ? $"{Min}–{Max}" : Amount.ToString();
                    string hits = RandomCount ? $"{CountMin}–{CountMax} buildings" : $"{Count} building{(Count == 1 ? "" : "s")}";
                    string target = string.IsNullOrWhiteSpace(Text) ? "" : $" ({Text})";
                    return $"Damage {hits}, {harm}{target}";
                case EventEffectKind.Casualties:
                    var people = Casualties ?? new CasualtySpec();
                    string who = people.RandomCount ? $"{people.CountMin}–{people.CountMax} people" : $"{people.Count} people";
                    return people.OnlyFromDamagedBuildings ? $"Hurt {who} in the buildings hit" : $"Hurt {who}";
                case EventEffectKind.Heal:
                    int named = Targets?.Count(id => !string.IsNullOrWhiteSpace(id)) ?? 0;
                    return named == 0 ? $"Heal {Amount}" : $"Heal {Amount}, {named} named";
                case EventEffectKind.Offer:
                    return Offer == null ? "Buy goods" : $"Buy {Offer.Amount} {Offer.ResourceType} for {Offer.GoldCost} gold";
                case EventEffectKind.OpenRoute:
                    return Extra > 0 ? $"Open a route for {Extra} gold" : "Open a route";
                case EventEffectKind.WaivePlace:
                    return "Let the named place trade";
                case EventEffectKind.OpenNamedPlace:
                    return Extra > 0 ? $"Open a route to the named place for {Extra} gold" : "Open a route to the named place";
                case EventEffectKind.Arrivals:
                    var visit = Arrivals ?? new ArrivalSpec();
                    string type = string.IsNullOrWhiteSpace(visit.FixedType) ? "people" : visit.FixedType;
                    return $"{visit.MinCount}–{visit.MaxCount} {type} arrive";
                case EventEffectKind.AddTag:
                    return $"Add mark {Text}";
                case EventEffectKind.RemoveTag:
                    return $"Remove mark {Text}";
                case EventEffectKind.Perception:
                    return $"Perception {Signed(Amount)} while it runs";
                case EventEffectKind.WeeklyMorale:
                    return $"Morale {Signed(Amount)} each week";
                case EventEffectKind.WeeklyResource:
                    return $"{Resource} {Signed(Amount)} each week";
                case EventEffectKind.Sickness:
                    return $"{Math.Max(0, Extra)} fall ill";
                case EventEffectKind.Discovery:
                    return $"Discovered {Chance}%, culprit {Chance2}%";
                case EventEffectKind.FollowUp:
                    string group = string.IsNullOrEmpty(Group) ? "" : $" [{Group}]";
                    string name = string.IsNullOrWhiteSpace(Text) ? "(choose)" : Text;
                    return $"{Chance}% may start {name}{group}";
                case EventEffectKind.Progress:
                    return $"Set progress to {Amount}";
                case EventEffectKind.Comment:
                    string note = (Text ?? string.Empty).Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
                    return note.Length == 0 ? "//" : "// " + note;
                case EventEffectKind.Journal:
                    string update = (Text ?? string.Empty).Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
                    return update.Length == 0 ? "Journal" : "Journal: " + update;
                case EventEffectKind.TableRoll:
                    var spec = Roll ?? new TableRollSpec();
                    string die = spec.Die == TableDie.D100 ? "d100" : "d20";
                    string called = string.IsNullOrWhiteSpace(spec.Name) || spec.Name.Trim() == "Roll" ? "" : spec.Name.Trim() + ": ";
                    string custom = spec.Custom ? "custom " : "";
                    return $"{called}{custom}table roll {die} DC {spec.DC}";
                default:
                    return KindTitle(Kind);
            }
        }

        public EventFollowUp ToFollowUp() => new EventFollowUp
        {
            EventId = Text ?? string.Empty,
            ChancePercent = Chance,
            Group = Group ?? string.Empty,
            NameAnArrival = Flag,
            LinkText = LinkText ?? string.Empty
        };

        private static string Signed(int value) => value > 0 ? "+" + value : value.ToString();
    }

    /// <summary>Conditions shared by every effect that names this group. If, else if, and else form one chain. A parent holds a chain inside one branch.</summary>
    public class EventEffectGroup
    {
        public string Name { get; set; } = string.Empty;
        public List<EventCondition> Conditions { get; set; } = new List<EventCondition>();
        /// <summary>Shared is checked on its own. If starts a chain, else if continues it, and else ends it.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public GroupClause Clause { get; set; } = GroupClause.Shared;
        /// <summary>When set, this branch is inside that group. Empty means the top chain.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Parent { get; set; }
        /// <summary>Order of this branch among the effects and branches in the same branch. Zero keeps the original order.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int Order { get; set; }

        public override string ToString() => ConditionScript.OneLine(this);
    }

    /// <summary>Turns the flat fields older tables still use into rows, and writes the rows back so the week still reads them.</summary>
    public static class EventRows
    {
        public static void Normalize(EventDefinition ev)
        {
            ev.Conditions ??= new EventConditions();
            ev.Conditions.Items ??= new List<EventCondition>();
            ev.EffectRows ??= new List<EventEffect>();
            ev.EffectGroups ??= new List<EventEffectGroup>();
            ev.OngoingEffectRows ??= new List<EventEffect>();
            ev.OngoingEffectGroups ??= new List<EventEffectGroup>();
            ev.OnStart ??= new EventEffectSet();
            ev.WeeklyResources ??= new List<EventResourceEffect>();
            ev.FollowUps ??= new List<EventFollowUp>();
            ev.Arrival ??= new ArrivalSpec();
            ev.Choices ??= new List<EventChoice>();

            if (!ev.Listed)
            {
                MigrateEvent(ev);
                ev.Listed = true;
            }

            LiftDuration(ev);
            Sanitize(ev.Conditions.Items, ev.EffectRows);
            NormalizeGroups(ev.EffectGroups, ev.EffectRows);
            Sanitize(new List<EventCondition>(), ev.OngoingEffectRows);
            NormalizeGroups(ev.OngoingEffectGroups, ev.OngoingEffectRows);
            ProjectEvent(ev);
            foreach (var choice in ev.Choices)
                Normalize(choice);
        }

        public static void Normalize(EventChoice choice)
        {
            choice.Conditions ??= new List<EventCondition>();
            choice.EffectRows ??= new List<EventEffect>();
            choice.EffectGroups ??= new List<EventEffectGroup>();
            choice.FollowUps ??= new List<EventFollowUp>();
            choice.Effects ??= new EventEffectSet();
            if (!choice.Listed)
            {
                choice.Effects.Normalize();
                choice.FollowUps = EventFollowUp.NormalizeList(choice.FollowUps);
                MigrateChoice(choice);
                choice.Listed = true;
            }
            Sanitize(choice.Conditions, choice.EffectRows);
            NormalizeGroups(choice.EffectGroups, choice.EffectRows);
            ProjectChoice(choice);
        }

        private static void MigrateEvent(EventDefinition ev)
        {
            var conditions = ev.Conditions;
            var items = conditions.Items;
            if (conditions.Seasons is { Count: > 0 })
                items.Add(new EventCondition { Kind = EventConditionKind.Season, Seasons = conditions.Seasons.Distinct().ToList() });
            if (conditions.MinMorale >= 0 || conditions.MaxMorale >= 0)
                items.Add(new EventCondition { Kind = EventConditionKind.Morale, Min = conditions.MinMorale, Max = conditions.MaxMorale });
            if (conditions.MinStarving > 0)
                items.Add(new EventCondition { Kind = EventConditionKind.Starving, Amount = conditions.MinStarving });
            if (conditions.MinReputation >= 0 || conditions.MaxReputation >= 0)
                items.Add(new EventCondition { Kind = EventConditionKind.Reputation, Min = conditions.MinReputation, Max = conditions.MaxReputation });
            if (conditions.MinPopulation > 0 || conditions.MaxPopulation > 0)
                items.Add(new EventCondition
                {
                    Kind = EventConditionKind.Population,
                    Min = conditions.MinPopulation > 0 ? conditions.MinPopulation : -1,
                    Max = conditions.MaxPopulation > 0 ? conditions.MaxPopulation : -1
                });
            if (conditions.MinWeek > 0)
                items.Add(new EventCondition { Kind = EventConditionKind.Week, Amount = conditions.MinWeek });
            if (conditions.Bankrupt == 1 || conditions.Bankrupt == 2)
                items.Add(new EventCondition { Kind = EventConditionKind.Bankrupt, Amount = conditions.Bankrupt });
            if (!string.IsNullOrWhiteSpace(conditions.RequiresBuildingType))
                items.Add(new EventCondition { Kind = EventConditionKind.Building, Text = conditions.RequiresBuildingType.Trim() });
            if (!string.IsNullOrWhiteSpace(conditions.RequiresNpcType))
                items.Add(new EventCondition
                {
                    Kind = EventConditionKind.People,
                    Text = conditions.RequiresNpcType.Trim(),
                    Amount = Math.Max(1, conditions.MinNpcCount)
                });
            if (conditions.MinTradeRoutes >= 0 || conditions.MaxTradeRoutes >= 0)
                items.Add(new EventCondition { Kind = EventConditionKind.TradeRoutes, Min = conditions.MinTradeRoutes, Max = conditions.MaxTradeRoutes });
            if (conditions.Resources != null)
            {
                foreach (var gate in conditions.Resources)
                {
                    if (gate == null || (gate.MinAmount < 0 && gate.MaxAmount < 0)) continue;
                    items.Add(new EventCondition
                    {
                        Kind = EventConditionKind.Resource,
                        Resource = gate.ResourceType,
                        Min = gate.MinAmount,
                        Max = gate.MaxAmount
                    });
                }
            }
            foreach (var tag in conditions.RequiresTags ?? new List<string>())
            {
                string clean = StoryTag.Clean(tag);
                if (clean.Length > 0)
                    items.Add(new EventCondition { Kind = EventConditionKind.RequireTag, Text = clean });
            }
            foreach (var tag in conditions.ForbidsTags ?? new List<string>())
            {
                string clean = StoryTag.Clean(tag);
                if (clean.Length > 0)
                    items.Add(new EventCondition { Kind = EventConditionKind.ForbidTag, Text = clean });
            }
            if (ev.SettlementPick != SettlementPick.None)
                items.Add(new EventCondition { Kind = EventConditionKind.Place, Place = ev.SettlementPick });

            var effects = ev.EffectRows;
            ev.OnStart.Normalize();
            TakeImmediate(ev.OnStart, effects, includeArrivals: ev.Kind != EventTemplateKind.Arrival);
            if (ev.Kind == EventTemplateKind.Arrival && ArrivalMatters(ev.Arrival, force: true))
                effects.Add(new EventEffect { Kind = EventEffectKind.Arrivals, Arrivals = ev.Arrival });
            if (ev.WeeklyMorale != 0)
                effects.Add(new EventEffect { Kind = EventEffectKind.WeeklyMorale, Amount = ev.WeeklyMorale });
            if (ev.PerceptionModifier != 0)
                effects.Add(new EventEffect { Kind = EventEffectKind.Perception, Amount = ev.PerceptionModifier });
            if (ev.WeeklyResources != null)
            {
                foreach (var resource in ev.WeeklyResources.Where(r => r != null && r.Amount != 0))
                    effects.Add(new EventEffect { Kind = EventEffectKind.WeeklyResource, Resource = resource.ResourceType, Amount = resource.Amount });
            }
            if (ev.SicknessWave || ev.InitialSick > 0 || ev.SickPerWeek > 0)
                effects.Add(new EventEffect { Kind = EventEffectKind.Sickness, Extra = Math.Max(0, ev.InitialSick), Extra2 = Math.Max(0, ev.SickPerWeek) });
            if (ev.DiscoveryChancePercent > 0 || ev.CaptureChancePercent > 0 || ev.DiscoveredMorale != 0 || ev.DiscoveredReputation != 0)
            {
                effects.Add(new EventEffect
                {
                    Kind = EventEffectKind.Discovery,
                    Chance = ev.DiscoveryChancePercent,
                    Chance2 = ev.CaptureChancePercent,
                    Extra = ev.DiscoveredMorale,
                    Extra2 = ev.DiscoveredReputation
                });
            }
            foreach (var follow in ev.FollowUps ?? new List<EventFollowUp>())
            {
                if (follow == null || string.IsNullOrWhiteSpace(follow.EventId) || follow.ChancePercent <= 0) continue;
                effects.Add(new EventEffect
                {
                    Kind = EventEffectKind.FollowUp,
                    Text = follow.EventId,
                    Chance = follow.ChancePercent,
                    Group = follow.Group,
                    Flag = follow.NameAnArrival,
                    LinkText = follow.LinkText
                });
            }
        }

        private static void MigrateChoice(EventChoice choice)
        {
            if (!string.IsNullOrWhiteSpace(choice.RequiresBuildingType))
            {
                choice.Conditions.Add(new EventCondition
                {
                    Kind = EventConditionKind.Building,
                    Text = choice.RequiresBuildingType.Trim(),
                    Amount = Math.Max(0, choice.RequiresBuildingLevel)
                });
            }
            TakeImmediate(choice.Effects, choice.EffectRows, includeArrivals: true);
            foreach (var follow in choice.FollowUps)
            {
                if (follow == null || string.IsNullOrWhiteSpace(follow.EventId) || follow.ChancePercent <= 0) continue;
                choice.EffectRows.Add(new EventEffect
                {
                    Kind = EventEffectKind.FollowUp,
                    Text = follow.EventId,
                    Chance = follow.ChancePercent,
                    Group = follow.Group,
                    Flag = follow.NameAnArrival,
                    LinkText = follow.LinkText
                });
            }
        }

        private static void TakeImmediate(EventEffectSet source, List<EventEffect> effects, bool includeArrivals)
        {
            if (source.Morale != 0)
                effects.Add(new EventEffect { Kind = EventEffectKind.Morale, Amount = source.Morale });
            if (source.Reputation != 0)
                effects.Add(new EventEffect { Kind = EventEffectKind.Reputation, Amount = source.Reputation });
            if (source.Resources != null)
            {
                foreach (var resource in source.Resources.Where(r => r != null && r.Amount != 0))
                    effects.Add(new EventEffect { Kind = EventEffectKind.Resource, Resource = resource.ResourceType, Amount = resource.Amount });
            }
            if (source.RandomBuildingDamage || source.BuildingDamage > 0)
            {
                effects.Add(new EventEffect
                {
                    Kind = EventEffectKind.Damage,
                    RandomAmount = source.RandomBuildingDamage,
                    Amount = source.BuildingDamage,
                    Min = source.BuildingDamageMin,
                    Max = source.BuildingDamageMax,
                    Text = source.DamageBuildingType,
                    Count = source.BuildingsToDamage,
                    RandomCount = source.RandomBuildingCount,
                    CountMin = source.BuildingCountMin,
                    CountMax = source.BuildingCountMax
                });
            }
            if (source.Casualties != null && CasualtyMatters(source.Casualties))
                effects.Add(new EventEffect { Kind = EventEffectKind.Casualties, Casualties = source.Casualties });
            if (source.HealCount > 0)
                effects.Add(new EventEffect { Kind = EventEffectKind.Heal, Amount = source.HealCount });
            if (source.Offer != null && source.Offer.HasOffer)
                effects.Add(new EventEffect { Kind = EventEffectKind.Offer, Offer = source.Offer });
            if (!string.IsNullOrWhiteSpace(source.OpenRouteDestinationId))
                effects.Add(new EventEffect { Kind = EventEffectKind.OpenRoute, Text = source.OpenRouteDestinationId, Extra = source.RouteFeeGold });
            if (source.WaiveSettlementReputation)
                effects.Add(new EventEffect { Kind = EventEffectKind.WaivePlace });
            if (source.OpenPickedSettlement)
                effects.Add(new EventEffect { Kind = EventEffectKind.OpenNamedPlace, Extra = source.RouteFeeGold });
            if (includeArrivals && source.Arrivals != null && ArrivalMatters(source.Arrivals, force: false))
                effects.Add(new EventEffect { Kind = EventEffectKind.Arrivals, Arrivals = source.Arrivals });
            foreach (var tag in source.AddTags ?? new List<string>())
            {
                string clean = StoryTag.Clean(tag);
                if (clean.Length > 0)
                    effects.Add(new EventEffect { Kind = EventEffectKind.AddTag, Text = clean });
            }
            foreach (var tag in source.RemoveTags ?? new List<string>())
            {
                string clean = StoryTag.Clean(tag);
                if (clean.Length > 0)
                    effects.Add(new EventEffect { Kind = EventEffectKind.RemoveTag, Text = clean });
            }
        }

        private static bool CasualtyMatters(CasualtySpec spec) =>
            spec.Count > 0 || spec.RandomCount || spec.DeathChance > 0 || spec.GraveChance > 0 || spec.LightChance > 0 || spec.SickChance > 0;

        private static bool ArrivalMatters(ArrivalSpec? spec, bool force)
        {
            if (spec == null) return false;
            if (force) return true;
            return !string.IsNullOrWhiteSpace(spec.FixedType)
                || !string.IsNullOrWhiteSpace(spec.Title)
                || spec.Leader != null
                || !string.IsNullOrWhiteSpace(spec.LeaveEventId)
                || spec.HeroChancePercent > 0
                || spec.SpellcasterChancePercent > 0
                || spec.LightInjuryChancePercent > 0
                || spec.MinCount != 2
                || spec.MaxCount != 4;
        }

        /// <summary>
        /// Morale each week, a resource each week, and the later half of a sickness wave
        /// become ordinary lines. The first week stays on Effects. Later weeks are copied to Ongoing.
        /// </summary>
        private static void LiftDuration(EventDefinition ev)
        {
            ev.EffectRows ??= new List<EventEffect>();
            ev.OngoingEffectRows ??= new List<EventEffect>();
            bool later = ev.DurationWeeks > 1;
            foreach (var row in ev.EffectRows)
            {
                if (row == null) continue;
                if (row.Kind == EventEffectKind.WeeklyMorale)
                {
                    row.Kind = EventEffectKind.Morale;
                    if (later)
                        CopyLater(ev, new EventEffect { Kind = EventEffectKind.Morale, Amount = row.Amount });
                }
                else if (row.Kind == EventEffectKind.WeeklyResource)
                {
                    row.Kind = EventEffectKind.Resource;
                    if (later)
                        CopyLater(ev, new EventEffect { Kind = EventEffectKind.Resource, Resource = row.Resource, Amount = row.Amount });
                }
                else if (row.Kind == EventEffectKind.Sickness && row.Extra2 > 0)
                {
                    if (later && !ev.OngoingEffectRows.Any(item => item != null && item.Kind == EventEffectKind.Sickness))
                        ev.OngoingEffectRows.Add(new EventEffect { Kind = EventEffectKind.Sickness, Extra = row.Extra2 });
                    row.Extra2 = 0;
                }
            }
        }

        private static void CopyLater(EventDefinition ev, EventEffect row)
        {
            bool same = ev.OngoingEffectRows.Any(item =>
                item != null && item.Kind == row.Kind && item.Amount == row.Amount && item.Resource == row.Resource);
            if (!same)
                ev.OngoingEffectRows.Add(row);
        }

        private static void Sanitize(List<EventCondition> conditions, List<EventEffect> effects)
        {
            conditions.RemoveAll(row => row == null || !Keep(row));
            effects.RemoveAll(row => row == null || !Keep(row));
            KeepFirstSingular(conditions, row => row.Kind, EventCondition.IsRepeatable);
            KeepFirstSingular(effects, row => row.Kind, EventEffect.IsRepeatable);
            foreach (var row in conditions)
                Clean(row);
            foreach (var row in effects)
                Clean(row);
        }

        private static void NormalizeGroups(List<EventEffectGroup> groups, List<EventEffect> effects)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            groups.RemoveAll(group =>
            {
                if (group == null || string.IsNullOrWhiteSpace(group.Name)) return true;
                group.Name = group.Name.Trim();
                if (!seen.Add(group.Name)) return true;
                group.Parent = string.IsNullOrWhiteSpace(group.Parent) ? null : group.Parent.Trim();
                group.Conditions ??= new List<EventCondition>();
                group.Conditions.RemoveAll(condition => condition == null || !Keep(condition));
                KeepFirstSingular(group.Conditions, condition => condition.Kind, EventCondition.IsRepeatable);
                foreach (var condition in group.Conditions)
                    Clean(condition);
                return false;
            });
            foreach (var group in groups)
            {
                if (string.IsNullOrWhiteSpace(group.Parent))
                {
                    group.Parent = null;
                    continue;
                }
                if (!seen.Contains(group.Parent) || ParentCycle(groups, group))
                    group.Parent = null;
            }
            foreach (var effect in effects)
            {
                effect.ConditionGroup = effect.ConditionGroup?.Trim() ?? string.Empty;
                if (effect.ConditionGroup.Length > 0 && !seen.Contains(effect.ConditionGroup))
                    effect.ConditionGroup = string.Empty;
            }
        }

        private static bool ParentCycle(List<EventEffectGroup> groups, EventEffectGroup start)
        {
            string cursor = start.Parent?.Trim() ?? string.Empty;
            var guard = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (cursor.Length > 0 && guard.Add(cursor))
            {
                if (string.Equals(cursor, start.Name, StringComparison.OrdinalIgnoreCase)) return true;
                var next = groups.FirstOrDefault(group => string.Equals(group.Name, cursor, StringComparison.OrdinalIgnoreCase));
                if (next == null) return true;
                cursor = next.Parent?.Trim() ?? string.Empty;
            }
            return cursor.Length > 0;
        }

        private static void KeepFirstSingular<T, TKind>(List<T> rows, Func<T, TKind> kindOf, Func<TKind, bool> repeatable)
        {
            var seen = new HashSet<TKind>();
            rows.RemoveAll(row =>
            {
                var kind = kindOf(row);
                if (repeatable(kind)) return false;
                if (!seen.Add(kind)) return true;
                return false;
            });
        }

        private static bool Keep(EventCondition row)
        {
            switch (row.Kind)
            {
                case EventConditionKind.Season:
                    return row.Seasons != null && row.Seasons.Count > 0;
                case EventConditionKind.Morale:
                case EventConditionKind.Reputation:
                case EventConditionKind.Population:
                case EventConditionKind.TradeRoutes:
                case EventConditionKind.Resource:
                    return row.Compare != ConditionCompare.Range || row.Min >= 0 || row.Max >= 0;
                case EventConditionKind.Starving:
                case EventConditionKind.Week:
                    return row.Compare != ConditionCompare.Range || row.Amount > 0;
                case EventConditionKind.Bankrupt:
                    return row.Amount is 1 or 2;
                case EventConditionKind.Building:
                case EventConditionKind.BuildingReady:
                case EventConditionKind.RequireTag:
                case EventConditionKind.ForbidTag:
                    return !string.IsNullOrWhiteSpace(row.Text);
                case EventConditionKind.People:
                    return true;
                case EventConditionKind.Progress:
                case EventConditionKind.Chance:
                    return true;
                case EventConditionKind.Place:
                    return row.Place != SettlementPick.None;
                case EventConditionKind.Tag:
                    return !string.IsNullOrWhiteSpace(row.Text);
                case EventConditionKind.Roll:
                    return true;
                case EventConditionKind.Project:
                    return !string.IsNullOrWhiteSpace(row.Text) && !string.IsNullOrWhiteSpace(row.Post);
                case EventConditionKind.EventTurn:
                case EventConditionKind.TurnsLeft:
                    return true;
                default:
                    return false;
            }
        }

        private static bool Keep(EventEffect row)
        {
            switch (row.Kind)
            {
                case EventEffectKind.Morale:
                case EventEffectKind.Reputation:
                case EventEffectKind.Perception:
                case EventEffectKind.WeeklyMorale:
                case EventEffectKind.WeeklyResource:
                    return row.Amount != 0;
                case EventEffectKind.Resource:
                    return row.Amount != 0 || row.RandomAmount;
                case EventEffectKind.Damage:
                    return row.RandomAmount || row.Amount > 0;
                case EventEffectKind.Casualties:
                    return row.Casualties != null && CasualtyMatters(row.Casualties);
                case EventEffectKind.Heal:
                    return row.Amount > 0;
                case EventEffectKind.Sickness:
                    return row.Extra > 0 || row.Extra2 > 0;
                case EventEffectKind.Offer:
                    return row.Offer != null && row.Offer.HasOffer;
                case EventEffectKind.OpenRoute:
                    return !string.IsNullOrWhiteSpace(row.Text);
                case EventEffectKind.WaivePlace:
                case EventEffectKind.OpenNamedPlace:
                    return true;
                case EventEffectKind.Arrivals:
                    return row.Arrivals != null;
                case EventEffectKind.AddTag:
                case EventEffectKind.RemoveTag:
                    return !string.IsNullOrWhiteSpace(row.Text);
                case EventEffectKind.Discovery:
                    return row.Chance > 0 || row.Chance2 > 0 || row.Extra != 0 || row.Extra2 != 0;
                case EventEffectKind.FollowUp:
                    return !string.IsNullOrWhiteSpace(row.Text) && row.Chance > 0;
                case EventEffectKind.Progress:
                case EventEffectKind.TableRoll:
                case EventEffectKind.Comment:
                    return true;
                case EventEffectKind.Journal:
                    return !string.IsNullOrWhiteSpace(row.Text);
                default:
                    return false;
            }
        }

        private static string NormalizeTag(string? token)
        {
            string text = token?.Trim() ?? string.Empty;
            if (text.Length == 0) return string.Empty;
            if (!text.StartsWith("{")) text = "{" + text;
            if (!text.EndsWith("}")) text += "}";
            return text;
        }

        private static void Clean(EventCondition row)
        {
            row.Seasons = (row.Seasons ?? new List<Season>()).Distinct().ToList();
            if (row.Kind is EventConditionKind.EventTurn or EventConditionKind.TurnsLeft)
            {
                if (row.Compare == ConditionCompare.Range)
                    row.Compare = ConditionCompare.Equal;
                if (row.Compare is not (ConditionCompare.Odd or ConditionCompare.Even))
                    row.Amount = Math.Max(0, row.Amount);
                return;
            }
            if (row.Kind == EventConditionKind.Tag)
            {
                row.Text = NormalizeTag(row.Text);
                row.Value = row.Value?.Trim() ?? string.Empty;
                if (row.Compare == ConditionCompare.Range)
                    row.Compare = ConditionCompare.Equal;
                return;
            }
            if (row.Kind == EventConditionKind.Roll)
            {
                row.Text = row.Text?.Trim() ?? string.Empty;
                string mode = row.Value?.Trim().ToLowerInvariant() ?? string.Empty;
                if (mode is not ("success" or "failure" or "total"))
                    mode = "success";
                row.Value = mode;
                if (mode != "total")
                    row.Compare = ConditionCompare.Range;
                else if (row.Compare == ConditionCompare.Range)
                    row.Compare = ConditionCompare.GreaterOrEqual;
                return;
            }
            if (row.Kind == EventConditionKind.Project)
            {
                row.Text = row.Text?.Trim() ?? string.Empty;
                row.Post = row.Post?.Trim() ?? string.Empty;
                return;
            }
            row.Text = StoryTag.Clean(row.Text);
            if (row.Kind is EventConditionKind.Building or EventConditionKind.BuildingReady or EventConditionKind.People)
                row.Text = row.Text.Trim();
            if (row.Kind == EventConditionKind.People)
            {
                row.Amount = Math.Max(1, row.Amount);
                row.Skill = row.Skill?.Trim() ?? string.Empty;
                row.Post = row.Post?.Trim() ?? string.Empty;
                row.Trait = row.Trait?.Trim() ?? string.Empty;
                if (row.Where == PersonWhere.Building && row.Post.Length == 0)
                    row.Where = PersonWhere.Assigned;
            }
            if (row.Kind is EventConditionKind.Building or EventConditionKind.BuildingReady)
                row.Amount = Math.Max(0, row.Amount);
            if (row.Kind == EventConditionKind.Progress)
                row.Amount = Math.Max(0, row.Amount);
            if (row.Kind == EventConditionKind.Chance)
                row.Amount = Math.Clamp(row.Amount, 0, 100);
        }

        private static void Clean(EventEffect row)
        {
            row.Text = row.Text?.Trim() ?? string.Empty;
            if (row.Kind is EventEffectKind.AddTag or EventEffectKind.RemoveTag)
                row.Text = StoryTag.Clean(row.Text);
            row.Chance = Math.Clamp(row.Chance, 0, 100);
            row.Chance2 = Math.Clamp(row.Chance2, 0, 100);
            if (row.Kind == EventEffectKind.Resource && row.RandomAmount)
            {
                row.Min = Math.Clamp(row.Min, -999, 999);
                row.Max = Math.Clamp(row.Max, -999, 999);
            }
            else
            {
                row.Min = Math.Clamp(row.Min, 0, 100);
                row.Max = Math.Clamp(row.Max, 0, 100);
            }
            if (row.Max < row.Min)
                (row.Min, row.Max) = (row.Max, row.Min);
            row.Count = Math.Max(0, row.Count);
            row.CountMin = Math.Clamp(row.CountMin, 0, 20);
            row.CountMax = Math.Clamp(row.CountMax, 0, 20);
            if (row.Kind == EventEffectKind.Damage)
            {
                row.Count = Math.Clamp(row.Count, 1, 10);
                row.CountMin = Math.Clamp(row.CountMin, 0, 10);
                row.CountMax = Math.Clamp(row.CountMax, 0, 10);
            }
            if (row.CountMax < row.CountMin)
                (row.CountMin, row.CountMax) = (row.CountMax, row.CountMin);
            row.Group = row.Group?.Trim() ?? string.Empty;
            row.LinkText = row.LinkText?.Trim() ?? string.Empty;
            row.ConditionGroup = row.ConditionGroup?.Trim() ?? string.Empty;
            if (row.Kind == EventEffectKind.Progress)
                row.Amount = Math.Max(0, row.Amount);
            row.Casualties?.Normalize();
            row.Arrivals?.Normalize();
            if (row.Offer != null && !row.Offer.HasOffer)
                row.Offer = null;
            if (row.Kind == EventEffectKind.Perception)
                row.Amount = Math.Clamp(row.Amount, -20, 20);
            if (row.Kind == EventEffectKind.Sickness)
            {
                row.Extra = Math.Max(0, row.Extra);
                row.Extra2 = 0;
            }
            row.Conditions ??= new List<EventCondition>();
            row.Conditions.RemoveAll(condition => condition == null || !Keep(condition));
            foreach (var condition in row.Conditions)
                Clean(condition);
            if (row.Kind == EventEffectKind.TableRoll)
            {
                row.Roll ??= new TableRollSpec();
                row.Roll.Prepare();
                foreach (var bonus in row.Roll.Bonuses)
                {
                    bonus.Conditions ??= new List<EventCondition>();
                    bonus.Conditions.RemoveAll(condition => condition == null || !Keep(condition));
                    foreach (var condition in bonus.Conditions)
                        Clean(condition);
                }
                CleanSide(row.Roll.SuccessEffects);
                CleanSide(row.Roll.FailureEffects);
            }
            if (row.Kind == EventEffectKind.Heal)
            {
                row.Amount = Math.Max(0, row.Amount);
                row.Targets ??= new List<string>();
                row.Targets = row.Targets.Select(id => id?.Trim() ?? string.Empty).ToList();
                while (row.Targets.Count < row.Amount)
                    row.Targets.Add(string.Empty);
                if (row.Targets.Count > row.Amount)
                    row.Targets.RemoveRange(row.Amount, row.Targets.Count - row.Amount);
            }
        }

        private static void CleanSide(List<EventEffect>? effects)
        {
            if (effects == null) return;
            effects.RemoveAll(effect => effect == null || effect.Kind == EventEffectKind.TableRoll || !Keep(effect));
            foreach (var effect in effects)
                Clean(effect);
        }

        private static void ProjectEvent(EventDefinition ev)
        {
            var conditions = ev.Conditions;
            conditions.Seasons = new List<Season>();
            conditions.MinMorale = conditions.MaxMorale = -1;
            conditions.MinStarving = 0;
            conditions.MinReputation = conditions.MaxReputation = -1;
            conditions.MinPopulation = conditions.MaxPopulation = 0;
            conditions.MinWeek = 0;
            conditions.Bankrupt = 0;
            conditions.RequiresBuildingType = string.Empty;
            conditions.RequiresNpcType = string.Empty;
            conditions.MinNpcCount = 0;
            conditions.MinTradeRoutes = conditions.MaxTradeRoutes = -1;
            conditions.Resources = new List<ResourceGate>();
            conditions.RequiresTags = new List<string>();
            conditions.ForbidsTags = new List<string>();
            ev.SettlementPick = SettlementPick.None;

            foreach (var row in conditions.Items)
            {
                switch (row.Kind)
                {
                    case EventConditionKind.Season:
                        conditions.Seasons = row.Seasons.Distinct().ToList();
                        break;
                    case EventConditionKind.Morale:
                        conditions.MinMorale = row.Min;
                        conditions.MaxMorale = row.Max;
                        break;
                    case EventConditionKind.Starving:
                        conditions.MinStarving = row.Amount;
                        break;
                    case EventConditionKind.Reputation:
                        conditions.MinReputation = row.Min;
                        conditions.MaxReputation = row.Max;
                        break;
                    case EventConditionKind.Population:
                        conditions.MinPopulation = Math.Max(0, row.Min);
                        conditions.MaxPopulation = Math.Max(0, row.Max);
                        break;
                    case EventConditionKind.Week:
                        conditions.MinWeek = row.Amount;
                        break;
                    case EventConditionKind.Bankrupt:
                        conditions.Bankrupt = row.Amount;
                        break;
                    case EventConditionKind.Building:
                        if (string.IsNullOrEmpty(conditions.RequiresBuildingType))
                            conditions.RequiresBuildingType = row.Text;
                        break;
                    case EventConditionKind.People:
                        conditions.RequiresNpcType = row.Text;
                        conditions.MinNpcCount = row.Amount;
                        break;
                    case EventConditionKind.TradeRoutes:
                        conditions.MinTradeRoutes = row.Min;
                        conditions.MaxTradeRoutes = row.Max;
                        break;
                    case EventConditionKind.Resource:
                        conditions.Resources.Add(new ResourceGate { ResourceType = row.Resource, MinAmount = row.Min, MaxAmount = row.Max });
                        break;
                    case EventConditionKind.RequireTag:
                        conditions.RequiresTags.Add(row.Text);
                        break;
                    case EventConditionKind.ForbidTag:
                        conditions.ForbidsTags.Add(row.Text);
                        break;
                    case EventConditionKind.Place:
                        ev.SettlementPick = row.Place;
                        break;
                }
            }

            ProjectEffects(ev);
        }

        public static void ProjectEffects(EventDefinition ev)
        {
            ev.EffectRows ??= new List<EventEffect>();
            var set = new EventEffectSet();
            ev.WeeklyMorale = 0;
            ev.PerceptionModifier = 0;
            ev.WeeklyResources = new List<EventResourceEffect>();
            ev.SicknessWave = false;
            ev.InitialSick = 0;
            ev.SickPerWeek = 0;
            ev.DiscoveryChancePercent = 0;
            ev.CaptureChancePercent = 0;
            ev.DiscoveredMorale = 0;
            ev.DiscoveredReputation = 0;
            ev.FollowUps = new List<EventFollowUp>();
            ev.Arrival = new ArrivalSpec { MinCount = 0, MaxCount = 0 };
            foreach (var row in ev.EffectRows)
                ProjectOne(row, set, ev);
            set.Normalize();
            ev.OnStart = set;
            ev.Arrival.Normalize();
            ev.FollowUps = EventFollowUp.NormalizeList(ev.FollowUps);
        }

        private static void ProjectChoice(EventChoice choice)
        {
            var building = choice.Conditions.FirstOrDefault(row => row.Kind == EventConditionKind.Building && !string.IsNullOrWhiteSpace(row.Text));
            choice.RequiresBuildingType = building?.Text ?? string.Empty;
            choice.RequiresBuildingLevel = building?.Amount ?? 0;
            var set = new EventEffectSet();
            choice.FollowUps = new List<EventFollowUp>();
            foreach (var row in choice.EffectRows)
            {
                if (row.Kind == EventEffectKind.FollowUp)
                {
                    choice.FollowUps.Add(row.ToFollowUp());
                    continue;
                }
                if (EventEffect.IsOngoing(row.Kind) || row.Kind == EventEffectKind.Discovery || row.Kind == EventEffectKind.Progress)
                    continue;
                ProjectOne(row, set, null);
            }
            set.Normalize();
            choice.Effects = set;
            choice.FollowUps = EventFollowUp.NormalizeList(choice.FollowUps);
        }

        private static void ProjectOne(EventEffect row, EventEffectSet set, EventDefinition? ev)
        {
            switch (row.Kind)
            {
                case EventEffectKind.Morale:
                    set.Morale = row.Amount;
                    break;
                case EventEffectKind.Reputation:
                    set.Reputation = row.Amount;
                    break;
                case EventEffectKind.Resource:
                    int resourceAmount = row.Amount;
                    if (row.RandomAmount)
                    {
                        int low = Math.Min(row.Min, row.Max);
                        int high = Math.Max(row.Min, row.Max);
                        resourceAmount = Random.Shared.Next(low, high + 1);
                    }
                    if (resourceAmount != 0)
                        set.Resources.Add(new EventResourceEffect { ResourceType = row.Resource, Amount = resourceAmount });
                    break;
                case EventEffectKind.Damage:
                    set.RandomBuildingDamage = row.RandomAmount;
                    set.BuildingDamage = row.Amount;
                    set.BuildingDamageMin = row.Min;
                    set.BuildingDamageMax = row.Max;
                    set.DamageBuildingType = row.Text;
                    set.BuildingsToDamage = Math.Max(1, row.Count);
                    set.RandomBuildingCount = row.RandomCount;
                    set.BuildingCountMin = row.CountMin;
                    set.BuildingCountMax = row.CountMax;
                    break;
                case EventEffectKind.Casualties:
                    set.Casualties = row.Casualties ?? new CasualtySpec();
                    break;
                case EventEffectKind.Heal:
                    set.HealCount = row.Amount;
                    set.HealTargets = (row.Targets ?? new List<string>()).ToList();
                    break;
                case EventEffectKind.Offer:
                    set.Offer = row.Offer;
                    break;
                case EventEffectKind.OpenRoute:
                    set.OpenRouteDestinationId = row.Text;
                    set.RouteFeeGold = row.Extra;
                    break;
                case EventEffectKind.WaivePlace:
                    set.WaiveSettlementReputation = true;
                    break;
                case EventEffectKind.OpenNamedPlace:
                    set.OpenPickedSettlement = true;
                    set.RouteFeeGold = row.Extra;
                    break;
                case EventEffectKind.Arrivals:
                    if (ev != null && ev.Kind == EventTemplateKind.Arrival)
                        ev.Arrival = row.Arrivals ?? new ArrivalSpec();
                    else
                        set.Arrivals = row.Arrivals;
                    break;
                case EventEffectKind.AddTag:
                    set.AddTags.Add(row.Text);
                    break;
                case EventEffectKind.RemoveTag:
                    set.RemoveTags.Add(row.Text);
                    break;
                case EventEffectKind.Perception when ev != null:
                    ev.PerceptionModifier = row.Amount;
                    break;
                case EventEffectKind.WeeklyMorale when ev != null:
                    ev.WeeklyMorale = row.Amount;
                    break;
                case EventEffectKind.WeeklyResource when ev != null:
                    ev.WeeklyResources.Add(new EventResourceEffect { ResourceType = row.Resource, Amount = row.Amount });
                    break;
                case EventEffectKind.Sickness when ev != null:
                    ev.SicknessWave = row.Extra > 0;
                    ev.InitialSick = Math.Max(0, row.Extra);
                    ev.SickPerWeek = 0;
                    break;
                case EventEffectKind.Discovery when ev != null:
                    ev.DiscoveryChancePercent = row.Chance;
                    ev.CaptureChancePercent = row.Chance2;
                    ev.DiscoveredMorale = row.Extra;
                    ev.DiscoveredReputation = row.Extra2;
                    break;
                case EventEffectKind.FollowUp when ev != null:
                    ev.FollowUps.Add(row.ToFollowUp());
                    break;
                case EventEffectKind.Comment:
                case EventEffectKind.Journal:
                    break;
            }
        }
    }
}
