using System;

namespace DNDStrongholdApp.Models
{
    /// <summary>
    /// A DM-authored weekly income or upkeep. One resource per entry.
    /// Gold upkeep here is ordinary spending and does not count as unavoidable Keep upkeep.
    /// </summary>
    public class StandingAdjustment
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = string.Empty;
        public ResourceType ResourceType { get; set; } = ResourceType.Gold;
        public bool IsIncome { get; set; } = true;
        public int Amount { get; set; } = 1;
        /// <summary>When true, the entry stays until the DM removes it.</summary>
        public bool UntilRemoved { get; set; }
        /// <summary>Weeks still to collect, including the next week advanced. Ignored when UntilRemoved.</summary>
        public int WeeksRemaining { get; set; } = 4;
        /// <summary>Private note. Not shown in the resource breakdown or the journal.</summary>
        public string DmNote { get; set; } = string.Empty;

        public string FlowLabel => IsIncome ? "Income" : "Upkeep";

        public string DurationLabel =>
            UntilRemoved ? "Until removed" : $"{Math.Max(0, WeeksRemaining)} week{(WeeksRemaining == 1 ? "" : "s")}";

        public string SignedAmount => IsIncome ? $"+{Amount}" : $"-{Amount}";
    }
}
