using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace DNDStrongholdApp.Models
{
    public enum EventTemplateKind
    {
        Disaster,
        Criminal,
        Weather,
        Morale,
        Arrival,
        Miscellaneous
    }

    public enum CriminalCategory
    {
        Sabotage,
        Theft,
        Contraband,
        Spying,
        Altercation
    }

    public enum MoraleEventKind
    {
        Riot,
        Celebration
    }

    public enum CasualtyPool
    {
        Anyone,
        GuardsAndMilitia,
        AssignedWorkers
    }

    /// <summary>Which settlement an event's story names. None means the story names no place.</summary>
    public enum SettlementPick
    {
        None,
        Village,
        Town,
        City,
        Fortress,
        /// <summary>A town or city this hold cannot trade with yet, because its reputation is too low.</summary>
        LockedTownOrCity
    }

    /// <summary>A signed resource change. Positive grants, negative takes away.</summary>
    public class EventResourceEffect
    {
        public ResourceType ResourceType { get; set; }
        public int Amount { get; set; }
    }

    /// <summary>When an event is allowed to come up. -1 on a limit means that limit is not used.</summary>
    public class EventConditions
    {
        public List<Season> Seasons { get; set; } = new List<Season>();
        public int MinMorale { get; set; } = -1;
        public int MaxMorale { get; set; } = -1;
        public int MinStarving { get; set; }
        public int MinReputation { get; set; } = -1;
        public int MaxReputation { get; set; } = -1;
        public int MinPopulation { get; set; }
        public int MaxPopulation { get; set; }
        public int MinWeek { get; set; }
        public string RequiresBuildingType { get; set; } = string.Empty;
        public string RequiresNpcType { get; set; } = string.Empty;
        public int MinNpcCount { get; set; }
        public int MinTradeRoutes { get; set; } = -1;
        public int MaxTradeRoutes { get; set; } = -1;
        /// <summary>0 = either, 1 = only while bankrupt, 2 = only while solvent.</summary>
        public int Bankrupt { get; set; }
        public List<ResourceGate> Resources { get; set; } = new List<ResourceGate>();
        /// <summary>The stronghold must already carry every one of these marks.</summary>
        public List<string> RequiresTags { get; set; } = new List<string>();
        /// <summary>The stronghold must not carry any of these marks.</summary>
        public List<string> ForbidsTags { get; set; } = new List<string>();
        /// <summary>The requirements, one at a time. Older tables leave this empty and are copied in on load.</summary>
        public List<EventCondition> Items { get; set; } = new List<EventCondition>();

        public void Normalize()
        {
            Seasons ??= new List<Season>();
            Seasons = Seasons.Distinct().ToList();
            RequiresBuildingType = RequiresBuildingType?.Trim() ?? string.Empty;
            RequiresNpcType = RequiresNpcType?.Trim() ?? string.Empty;
            Resources ??= new List<ResourceGate>();
            Resources = Resources.Where(r => r != null && (r.MinAmount >= 0 || r.MaxAmount >= 0)).ToList();
            RequiresTags = StoryTag.NormalizeList(RequiresTags);
            ForbidsTags = StoryTag.NormalizeList(ForbidsTags);
            Items ??= new List<EventCondition>();
        }
    }

    /// <summary>Marks a stronghold keeps between events. Matching ignores capitals and extra spaces.</summary>
    public static class StoryTag
    {
        public static string Clean(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return string.Empty;
            string cleaned = string.Join(' ', tag.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (cleaned.Length > 60)
                cleaned = cleaned[..60].Trim();
            return cleaned;
        }

        public static List<string> NormalizeList(IEnumerable<string>? tags)
        {
            var list = new List<string>();
            if (tags == null) return list;
            foreach (var raw in tags)
            {
                string tag = Clean(raw);
                if (tag.Length == 0) continue;
                if (list.Any(existing => Same(existing, tag))) continue;
                list.Add(tag);
            }
            return list;
        }

        public static bool Has(IEnumerable<string>? held, string tag) =>
            held != null && held.Any(existing => Same(existing, tag));

        public static bool Same(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    public class ResourceGate
    {
        public ResourceType ResourceType { get; set; }
        public int MinAmount { get; set; } = -1;
        public int MaxAmount { get; set; } = -1;
    }

    public class CasualtySpec
    {
        public int Count { get; set; }
        public CasualtyPool Pool { get; set; } = CasualtyPool.Anyone;
        /// <summary>Percent, checked first.</summary>
        public int DeathChance { get; set; }
        public int GraveChance { get; set; }
        public int LightChance { get; set; }
        public int SickChance { get; set; }
        /// <summary>When set, only people working in a building this effect just hit can be chosen.</summary>
        public bool OnlyFromDamagedBuildings { get; set; }
        /// <summary>When set, the number of people is rolled between <see cref="CountMin"/> and <see cref="CountMax"/>.</summary>
        public bool RandomCount { get; set; }
        public int CountMin { get; set; } = 1;
        public int CountMax { get; set; } = 3;

        public void Normalize()
        {
            Count = Math.Max(0, Count);
            CountMin = Math.Clamp(CountMin, 0, 20);
            CountMax = Math.Clamp(CountMax, 0, 20);
            if (CountMax < CountMin)
                (CountMin, CountMax) = (CountMax, CountMin);
            DeathChance = Math.Clamp(DeathChance, 0, 100);
            GraveChance = Math.Clamp(GraveChance, 0, 100);
            LightChance = Math.Clamp(LightChance, 0, 100);
            SickChance = Math.Clamp(SickChance, 0, 100);
        }
    }

    public class ArrivalSpec
    {
        public int MinCount { get; set; } = 2;
        public int MaxCount { get; set; } = 4;
        /// <summary>Chance each arrival is a laborer, farmer, militia, scout, or artisan instead of a peasant.</summary>
        public int TrainedChancePercent { get; set; } = 25;
        /// <summary>Chance their main skill is one step higher, and never above 2. Used when <see cref="FixedType"/> is empty.</summary>
        public int SkillBumpChancePercent { get; set; } = 15;
        /// <summary>Empty keeps the peasant-or-trained roll. Otherwise every person is this type.</summary>
        public string FixedType { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public int LevelMin { get; set; } = 1;
        public int LevelMax { get; set; } = 1;
        public string SkillName { get; set; } = string.Empty;
        public int SkillLevel { get; set; }
        public int HeroChancePercent { get; set; }
        public int SpellcasterChancePercent { get; set; }
        /// <summary>Arcana or Faith. Applied when the spellcaster roll succeeds.</summary>
        public string SpellSkill { get; set; } = string.Empty;
        public int SpellSkillLevel { get; set; } = 1;
        /// <summary>When the spellcaster roll succeeds, their level becomes at least this. 0 leaves the rolled level.</summary>
        public int CasterLevel { get; set; }
        /// <summary>Chance that one person in the group is lightly injured.</summary>
        public int LightInjuryChancePercent { get; set; }
        /// <summary>One guaranteed person with their own type, level, and skills. Counts toward the group size.</summary>
        public ArrivalSpec? Leader { get; set; }
        /// <summary>If this person is not a spellcaster, this chance they leave and start <see cref="LeaveEventId"/>.</summary>
        public int LeaveIfNotCasterChancePercent { get; set; }
        public string LeaveEventId { get; set; } = string.Empty;
        /// <summary>Written into the journal if that later event is discovered. Example: "the penitent who was given a place".</summary>
        public string LeaveLinkText { get; set; } = string.Empty;

        public void Normalize(bool nested = false)
        {
            MinCount = Math.Max(0, MinCount);
            MaxCount = Math.Max(MinCount, MaxCount);
            TrainedChancePercent = Math.Clamp(TrainedChancePercent, 0, 100);
            SkillBumpChancePercent = Math.Clamp(SkillBumpChancePercent, 0, 100);
            FixedType = FixedType?.Trim() ?? string.Empty;
            Title = Title?.Trim() ?? string.Empty;
            LevelMin = Math.Clamp(LevelMin, 1, 20);
            LevelMax = Math.Clamp(LevelMax, 1, 20);
            if (LevelMax < LevelMin)
                (LevelMin, LevelMax) = (LevelMax, LevelMin);
            SkillName = SkillName?.Trim() ?? string.Empty;
            SkillLevel = Math.Clamp(SkillLevel, 0, 5);
            HeroChancePercent = Math.Clamp(HeroChancePercent, 0, 100);
            SpellcasterChancePercent = Math.Clamp(SpellcasterChancePercent, 0, 100);
            SpellSkill = SpellSkill?.Trim() ?? string.Empty;
            SpellSkillLevel = Math.Clamp(SpellSkillLevel, 0, 5);
            CasterLevel = Math.Clamp(CasterLevel, 0, 20);
            LightInjuryChancePercent = Math.Clamp(LightInjuryChancePercent, 0, 100);
            LeaveIfNotCasterChancePercent = Math.Clamp(LeaveIfNotCasterChancePercent, 0, 100);
            LeaveEventId = LeaveEventId?.Trim() ?? string.Empty;
            LeaveLinkText = LeaveLinkText?.Trim() ?? string.Empty;
            if (nested)
            {
                Leader = null;
                return;
            }
            Leader?.Normalize(nested: true);
            if (Leader != null)
            {
                Leader.MinCount = 1;
                Leader.MaxCount = 1;
                Leader.Leader = null;
            }
        }
    }

    public class GoodsOffer
    {
        public ResourceType ResourceType { get; set; } = ResourceType.Food;
        public int Amount { get; set; }
        public int GoldCost { get; set; }

        public bool HasOffer => Amount > 0 && GoldCost > 0;
    }

    /// <summary>What a resolution does. A choice carries its own copy. The event's OnStart is used when nobody has to decide.</summary>
    public class EventEffectSet
    {
        public int Morale { get; set; }
        public int Reputation { get; set; }
        public List<EventResourceEffect> Resources { get; set; } = new List<EventResourceEffect>();
        public int BuildingDamage { get; set; }
        /// <summary>When set, each building rolls between <see cref="BuildingDamageMin"/> and <see cref="BuildingDamageMax"/> instead of <see cref="BuildingDamage"/>.</summary>
        public bool RandomBuildingDamage { get; set; }
        public int BuildingDamageMin { get; set; }
        public int BuildingDamageMax { get; set; } = 100;
        public string DamageBuildingType { get; set; } = string.Empty;
        public int BuildingsToDamage { get; set; } = 1;
        /// <summary>When set, the number of buildings is rolled between <see cref="BuildingCountMin"/> and <see cref="BuildingCountMax"/>.</summary>
        public bool RandomBuildingCount { get; set; }
        public int BuildingCountMin { get; set; } = 1;
        public int BuildingCountMax { get; set; } = 3;
        public CasualtySpec Casualties { get; set; } = new CasualtySpec();
        public int HealCount { get; set; }
        /// <summary>One entry per healed person. Empty means a random eligible person.</summary>
        public List<string> HealTargets { get; set; } = new List<string>();
        public GoodsOffer? Offer { get; set; }
        /// <summary>Empty = no route. "*" = a settlement this hold does not yet trade with.</summary>
        public string OpenRouteDestinationId { get; set; } = string.Empty;
        public int RouteFeeGold { get; set; }
        public ArrivalSpec? Arrivals { get; set; }
        /// <summary>The settlement named by this event becomes tradable even though reputation is too low.</summary>
        public bool WaiveSettlementReputation { get; set; }
        /// <summary>Open a trade route to the settlement named by this event.</summary>
        public bool OpenPickedSettlement { get; set; }
        public List<string> AddTags { get; set; } = new List<string>();
        public List<string> RemoveTags { get; set; } = new List<string>();

        public void Normalize()
        {
            BuildingDamage = Math.Max(0, BuildingDamage);
            BuildingDamageMin = Math.Clamp(BuildingDamageMin, 0, 100);
            BuildingDamageMax = Math.Clamp(BuildingDamageMax, 0, 100);
            if (BuildingDamageMax < BuildingDamageMin)
                (BuildingDamageMin, BuildingDamageMax) = (BuildingDamageMax, BuildingDamageMin);
            BuildingsToDamage = Math.Max(1, BuildingsToDamage);
            BuildingCountMin = Math.Clamp(BuildingCountMin, 0, 10);
            BuildingCountMax = Math.Clamp(BuildingCountMax, 0, 10);
            if (BuildingCountMax < BuildingCountMin)
                (BuildingCountMin, BuildingCountMax) = (BuildingCountMax, BuildingCountMin);
            DamageBuildingType = DamageBuildingType?.Trim() ?? string.Empty;
            HealCount = Math.Max(0, HealCount);
            HealTargets ??= new List<string>();
            HealTargets = HealTargets.Select(id => id?.Trim() ?? string.Empty).ToList();
            if (HealCount == 0)
                HealTargets.Clear();
            else
            {
                while (HealTargets.Count < HealCount)
                    HealTargets.Add(string.Empty);
                if (HealTargets.Count > HealCount)
                    HealTargets.RemoveRange(HealCount, HealTargets.Count - HealCount);
            }
            RouteFeeGold = Math.Max(0, RouteFeeGold);
            OpenRouteDestinationId = OpenRouteDestinationId?.Trim() ?? string.Empty;
            Resources ??= new List<EventResourceEffect>();
            Resources = Resources.Where(r => r != null && r.Amount != 0)
                .GroupBy(r => r.ResourceType)
                .Select(g => new EventResourceEffect { ResourceType = g.Key, Amount = g.Sum(r => r.Amount) })
                .Where(r => r.Amount != 0)
                .ToList();
            Casualties ??= new CasualtySpec();
            Casualties.Normalize();
            if (Offer != null && !Offer.HasOffer)
                Offer = null;
            Arrivals?.Normalize();
            if (Arrivals != null && Arrivals.MaxCount <= 0)
                Arrivals = null;
            AddTags = StoryTag.NormalizeList(AddTags);
            RemoveTags = StoryTag.NormalizeList(RemoveTags);
        }
    }

    /// <summary>While a decision waits, a matching rule sets its progress. Later rules in the list win.</summary>
    public class EventProgressRule
    {
        public int Progress { get; set; }
        public List<EventCondition> Conditions { get; set; } = new List<EventCondition>();

        public void Normalize()
        {
            Progress = Math.Max(0, Progress);
            Conditions ??= new List<EventCondition>();
            Conditions = Conditions.Where(row => row != null && row.Kind != EventConditionKind.Progress).ToList();
            foreach (var row in Conditions)
                row.Text = row.Text?.Trim() ?? string.Empty;
        }

        public override string ToString()
        {
            string when = ConditionScript.Inline(Conditions);
            return $"Progress becomes {Progress} when {(when.Length == 0 ? "always" : when)}";
        }
    }

    public class EventChoice
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Label { get; set; } = "Accept";
        public string ResultText { get; set; } = string.Empty;
        /// <summary>Recorded in the journal when this choice is picked. The mission itself is not created yet.</summary>
        public string MissionNote { get; set; } = string.Empty;
        /// <summary>This choice is offered only when a standing building of this type exists.</summary>
        public string RequiresBuildingType { get; set; } = string.Empty;
        public int RequiresBuildingLevel { get; set; }
        public List<EventFollowUp> FollowUps { get; set; } = new List<EventFollowUp>();
        public EventEffectSet Effects { get; set; } = new EventEffectSet();
        /// <summary>Once true, the lists below are the source. The flat fields are filled from them for the rest of the game.</summary>
        public bool Listed { get; set; }
        public List<EventCondition> Conditions { get; set; } = new List<EventCondition>();
        public List<EventEffect> EffectRows { get; set; } = new List<EventEffect>();
        /// <summary>Shared conditions for effects that name the group.</summary>
        public List<EventEffectGroup> EffectGroups { get; set; } = new List<EventEffectGroup>();
        /// <summary>When true, picking this choice changes progress and leaves the decision waiting.</summary>
        public bool KeepsPending { get; set; }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Id))
                Id = Guid.NewGuid().ToString();
            Label = string.IsNullOrWhiteSpace(Label) ? "Choice" : Label.Trim();
            ResultText = ResultText?.Trim() ?? string.Empty;
            MissionNote = MissionNote?.Trim() ?? string.Empty;
            EventRows.Normalize(this);
        }

        [JsonIgnore]
        public string ListLabel => string.IsNullOrWhiteSpace(Label) ? "Choice" : Label.Trim();

        public override string ToString() => ListLabel;
    }

    /// <summary>
    /// A later event this one may start. Rows that share a Group are one roll: their chances add, and only one of them starts.
    /// </summary>
    public class EventFollowUp
    {
        public string EventId { get; set; } = string.Empty;
        public int ChancePercent { get; set; }
        public string Group { get; set; } = string.Empty;
        /// <summary>If the later event is discovered, name someone who joined because of this one.</summary>
        public bool NameAnArrival { get; set; }
        /// <summary>Written when the later event is discovered, so the connection is plain.</summary>
        public string LinkText { get; set; } = string.Empty;

        public void Normalize()
        {
            EventId = EventId?.Trim() ?? string.Empty;
            ChancePercent = Math.Clamp(ChancePercent, 0, 100);
            Group = Group?.Trim() ?? string.Empty;
            LinkText = LinkText?.Trim() ?? string.Empty;
        }

        public static List<EventFollowUp> NormalizeList(List<EventFollowUp>? items)
        {
            var list = (items ?? new List<EventFollowUp>()).Where(u => u != null).ToList();
            foreach (var item in list)
                item.Normalize();
            return list.Where(u => !string.IsNullOrEmpty(u.EventId) && u.ChancePercent > 0).ToList();
        }

        public override string ToString()
        {
            string group = string.IsNullOrEmpty(Group) ? "" : $" [{Group}]";
            string name = string.IsNullOrEmpty(EventId) ? "(choose)" : EventId;
            return $"{ChancePercent}% {name}{group}";
        }
    }

    /// <summary>
    /// One event the DM authored from a template. The template kind decides which fields matter.
    /// Adding an event here does not require a code change, and a save only stores events that are actually running.
    /// </summary>
    public class EventDefinition
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = string.Empty;
        public EventTemplateKind Kind { get; set; } = EventTemplateKind.Disaster;
        public string Description { get; set; } = string.Empty;
        /// <summary>When false, the decision dialog has no Decide later button.</summary>
        public bool AllowLaterDecision { get; set; } = true;
        /// <summary>Added to the story's name in the journal and the weekly report while a decision is waiting.</summary>
        public string PendingLabel { get; set; } = string.Empty;
        /// <summary>After this many weeks still waiting, the next turn requires a choice and Decide later is gone. 0 waits until someone decides.</summary>
        public int PendingLimitWeeks { get; set; }
        /// <summary>Kept so older tables still load. The limit now asks for a choice instead of applying one.</summary>
        public string PendingTimeoutChoiceId { get; set; } = string.Empty;
        /// <summary>While a decision is waiting, the first matching rule sets progress. Later rules win. An empty condition list always matches.</summary>
        public List<EventProgressRule> ProgressRules { get; set; } = new List<EventProgressRule>();
        public bool Enabled { get; set; } = true;
        public int Weight { get; set; } = 5;
        public int DurationWeeks { get; set; }
        public EventConditions Conditions { get; set; } = new EventConditions();
        public EventEffectSet OnStart { get; set; } = new EventEffectSet();
        public int WeeklyMorale { get; set; }
        /// <summary>Added to watchtower perception for as long as this event runs. Negative is a penalty.</summary>
        public int PerceptionModifier { get; set; }
        public List<EventResourceEffect> WeeklyResources { get; set; } = new List<EventResourceEffect>();
        public SettlementPick SettlementPick { get; set; } = SettlementPick.None;
        /// <summary>Kept so older tables still load. Normalize copies this into <see cref="FollowUps"/>.</summary>
        public string FollowUpEventId { get; set; } = string.Empty;
        public int FollowUpChancePercent { get; set; }
        public List<EventFollowUp> FollowUps { get; set; } = new List<EventFollowUp>();
        /// <summary>Once true, <see cref="EffectRows"/> and the condition list are the source.</summary>
        public bool Listed { get; set; }
        public List<EventEffect> EffectRows { get; set; } = new List<EventEffect>();
        /// <summary>Shared conditions for effects that name the group.</summary>
        public List<EventEffectGroup> EffectGroups { get; set; } = new List<EventEffectGroup>();
        /// <summary>Runs on each week after the week the event starts. An empty list stays out of the table.</summary>
        [JsonIgnore]
        public List<EventEffect> OngoingEffectRows { get; set; } = new List<EventEffect>();
        /// <summary>Branches for <see cref="OngoingEffectRows"/>.</summary>
        [JsonIgnore]
        public List<EventEffectGroup> OngoingEffectGroups { get; set; } = new List<EventEffectGroup>();

        [JsonPropertyName("OngoingEffectRows")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<EventEffect>? OngoingEffectRowsJson
        {
            get => OngoingEffectRows is { Count: > 0 } ? OngoingEffectRows : null;
            set => OngoingEffectRows = value ?? new List<EventEffect>();
        }

        [JsonPropertyName("OngoingEffectGroups")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<EventEffectGroup>? OngoingEffectGroupsJson
        {
            get => OngoingEffectGroups is { Count: > 0 } ? OngoingEffectGroups : null;
            set => OngoingEffectGroups = value ?? new List<EventEffectGroup>();
        }

        public CriminalCategory CriminalCategory { get; set; } = CriminalCategory.Sabotage;
        public int DiscoveryChancePercent { get; set; }
        public int CaptureChancePercent { get; set; }
        public int DiscoveredMorale { get; set; }
        public int DiscoveredReputation { get; set; }

        public MoraleEventKind MoraleKind { get; set; } = MoraleEventKind.Riot;

        public bool SicknessWave { get; set; }
        public int InitialSick { get; set; }
        public int SickPerWeek { get; set; }

        public ArrivalSpec Arrival { get; set; } = new ArrivalSpec();
        public List<EventChoice> Choices { get; set; } = new List<EventChoice>();

        [JsonIgnore]
        public string ListLabel =>
            string.IsNullOrWhiteSpace(Name) ? "(unnamed)" : $"{Name} ({Kind})";

        [JsonIgnore]
        public string TriggerLabel => Enabled ? ListLabel : $"{ListLabel} (off table)";

        public bool WaitsForChoice => Choices != null && Choices.Count > 0;

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Id))
                Id = Guid.NewGuid().ToString();
            Name = string.IsNullOrWhiteSpace(Name) ? "Untitled event" : Name.Trim();
            Description = Description?.Trim() ?? string.Empty;
            PendingLabel = PendingLabel?.Trim() ?? string.Empty;
            PendingLimitWeeks = Math.Max(0, PendingLimitWeeks);
            PendingTimeoutChoiceId = PendingTimeoutChoiceId?.Trim() ?? string.Empty;
            ProgressRules ??= new List<EventProgressRule>();
            ProgressRules = ProgressRules.Where(rule => rule != null).ToList();
            foreach (var rule in ProgressRules)
                rule.Normalize();
            Weight = Math.Max(0, Weight);
            DurationWeeks = Math.Max(0, DurationWeeks);
            PerceptionModifier = Math.Clamp(PerceptionModifier, -20, 20);
            FollowUpEventId = FollowUpEventId?.Trim() ?? string.Empty;
            FollowUpChancePercent = Math.Clamp(FollowUpChancePercent, 0, 100);
            FollowUps ??= new List<EventFollowUp>();
            if (FollowUps.Count == 0 && !string.IsNullOrEmpty(FollowUpEventId) && FollowUpChancePercent > 0)
            {
                FollowUps.Add(new EventFollowUp
                {
                    EventId = FollowUpEventId,
                    ChancePercent = FollowUpChancePercent
                });
            }
            FollowUpEventId = string.Empty;
            FollowUpChancePercent = 0;
            DiscoveryChancePercent = Math.Clamp(DiscoveryChancePercent, 0, 100);
            CaptureChancePercent = Math.Clamp(CaptureChancePercent, 0, 100);
            InitialSick = Math.Max(0, InitialSick);
            SickPerWeek = Math.Max(0, SickPerWeek);
            EventRows.Normalize(this);
        }

        /// <summary>True when another week of waiting would meet <see cref="PendingLimitWeeks"/>.</summary>
        public bool DecisionDueThisTurn(int weeksWaiting) =>
            PendingLimitWeeks > 0 && weeksWaiting + 1 >= PendingLimitWeeks;

        /// <summary>True when the wait has already reached <see cref="PendingLimitWeeks"/>.</summary>
        public bool DecisionIsDue(int weeksWaiting) =>
            PendingLimitWeeks > 0 && weeksWaiting >= PendingLimitWeeks;

        /// <summary>Story name while a decision is waiting, including how many later weeks it has waited.</summary>
        public string PendingTitle(int weeksWaiting)
        {
            string note = string.IsNullOrWhiteSpace(PendingLabel) ? "pending" : PendingLabel.Trim();
            string wait = weeksWaiting <= 0 ? "" : weeksWaiting == 1 ? " (1 week)" : $" ({weeksWaiting} weeks)";
            return $"{Name} — {note}{wait}";
        }

        public static EventDefinition Create(EventTemplateKind kind)
        {
            var ev = new EventDefinition
            {
                Kind = kind,
                Enabled = true,
                Weight = 5,
                Name = kind switch
                {
                    EventTemplateKind.Disaster => "New disaster",
                    EventTemplateKind.Criminal => "New crime",
                    EventTemplateKind.Weather => "New weather",
                    EventTemplateKind.Morale => "New unrest",
                    EventTemplateKind.Arrival => "New arrival",
                    _ => "New event"
                }
            };

            switch (kind)
            {
                case EventTemplateKind.Disaster:
                    ev.OnStart.BuildingDamage = 40;
                    ev.OnStart.BuildingsToDamage = 1;
                    ev.OnStart.Morale = -4;
                    ev.Description = "Describe what the people see. The numbers below are the harm.";
                    break;
                case EventTemplateKind.Criminal:
                    ev.CriminalCategory = CriminalCategory.Sabotage;
                    ev.DiscoveryChancePercent = 40;
                    ev.CaptureChancePercent = 50;
                    ev.OnStart.BuildingDamage = 30;
                    ev.OnStart.Morale = -3;
                    ev.DiscoveredMorale = -4;
                    ev.Description = "Write this as it first appears. Sabotage stays hidden unless the discovery roll succeeds.";
                    break;
                case EventTemplateKind.Weather:
                    ev.DurationWeeks = 1;
                    ev.Conditions.Seasons = new List<Season> { Season.Winter };
                    ev.WeeklyResources.Add(new EventResourceEffect { ResourceType = ResourceType.Food, Amount = -8 });
                    ev.OnStart.Morale = -2;
                    ev.Description = "A severe turn in the weather. Gentle weather does not need an event.";
                    break;
                case EventTemplateKind.Morale:
                    ev.MoraleKind = MoraleEventKind.Riot;
                    ev.Conditions.MaxMorale = 25;
                    ev.Conditions.MinStarving = 1;
                    ev.OnStart.Morale = -6;
                    ev.OnStart.BuildingDamage = 25;
                    ev.OnStart.Casualties = new CasualtySpec
                    {
                        Count = 1,
                        Pool = CasualtyPool.GuardsAndMilitia,
                        LightChance = 70,
                        GraveChance = 20
                    };
                    ev.OnStart.Resources.Add(new EventResourceEffect { ResourceType = ResourceType.Food, Amount = -10 });
                    ev.OnStart.Resources.Add(new EventResourceEffect { ResourceType = ResourceType.Gold, Amount = -15 });
                    ev.Description = "Hunger and anger boil over. Guards and militia are the ones who get hurt.";
                    break;
                case EventTemplateKind.Arrival:
                    ev.Weight = 4;
                    ev.Arrival = new ArrivalSpec();
                    ev.Description = "People come to the gate looking for work.";
                    break;
            }

            ev.Choices.Add(new EventChoice { Label = "OK", Listed = true });
            ev.Normalize();
            return ev;
        }

        public static string KindGuide(EventTemplateKind kind) => kind switch
        {
            EventTemplateKind.Disaster =>
                "Harm to buildings, people, or stores. A sickness wave is a disaster: a hard first wave, then more people fall ill each week it runs. Fire, collapse, tornado, and plague all use this template.",
            EventTemplateKind.Criminal =>
                "Sabotage is written like a disaster and stays a disaster unless it is discovered. Theft, contraband, spying, and a fight in the yard are the other shapes. Discovery and capture are separate rolls.",
            EventTemplateKind.Weather =>
                "Use this for weather harsh enough to matter: a severe thunderstorm, a killing frost, a drought, a blight. A mild rain does not belong on the table.",
            EventTemplateKind.Morale =>
                "A riot belongs here when morale is low and people are starving. It can injure guards and militia, scar a building, and burn food and gold. A celebration is the other shape: a lift in morale, and a cost if you want one.",
            EventTemplateKind.Arrival =>
                "People join the hold. A weekly roll generates ordinary folk, mostly peasants, with a chance of someone trained and a small chance of a slightly better skill. Triggering it yourself opens the list first, so you can replace them with whoever you want. Sending people away is a separate button, not an event.",
            _ =>
                "Miscellaneous can do what the other templates can, and it can also wait for a decision. Use choices for a merchant's offer, a fee to open a trade route, a priest who will heal, or an ally with news. Put the consequences on the choice, not on the event itself, when the table has to decide."
        };
    }

    public class EventCatalog
    {
        public int WeeklyChancePercent { get; set; } = 20;
        public List<EventDefinition> Events { get; set; } = new List<EventDefinition>();
    }

    public class ActiveStrongholdEvent
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string TemplateId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public EventTemplateKind Kind { get; set; }
        public string Description { get; set; } = string.Empty;
        public int WeeksRemaining { get; set; }
        public bool UntilRemoved { get; set; }
        public int WeeklyMorale { get; set; }
        public List<EventResourceEffect> WeeklyResources { get; set; } = new List<EventResourceEffect>();
        public int SickPerWeek { get; set; }
        public int PerceptionModifier { get; set; }
        /// <summary>1 on the week the event starts. Each later week adds one before that week's ongoing effects.</summary>
        public int Turn { get; set; }
        /// <summary>Copied when the event starts, so a later edit to the table does not change an event already running.</summary>
        public List<EventEffect> OngoingEffects { get; set; } = new List<EventEffect>();
        public List<EventEffectGroup> OngoingGroups { get; set; } = new List<EventEffectGroup>();
        /// <summary>Resources the ongoing program queued for this week only. Cleared once production counts them.</summary>
        public List<EventResourceEffect> PendingWeeklyResources { get; set; } = new List<EventResourceEffect>();
        /// <summary>The week an event starts already delivered its first wave. The trickle begins the week after.</summary>
        public bool SkipNextSickTick { get; set; }

        public string DurationText => UntilRemoved ? "until removed" : $"{Math.Max(0, WeeksRemaining)}w";
    }
}
