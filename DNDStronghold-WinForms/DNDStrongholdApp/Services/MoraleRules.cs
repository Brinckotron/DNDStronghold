using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services;

internal record MoraleTrend(int Starving, int BuildingBonus, int TemporaryBonus, int Current, int HoldWeeks)
{
    public const int Neutral = 50;
    public int HungerBaseline => -2 * Starving;
    public int Baseline => Math.Clamp(Neutral + HungerBaseline + BuildingBonus + TemporaryBonus, 0, 100);
    public int BaseDrift => Math.Clamp(Baseline - Current, -3, 3);
    public int HungerDrift => -Starving;
    public int Drift => HoldWeeks == 0 ? BaseDrift + HungerDrift : 0;

    public static MoraleTrend From(Stronghold hold) => new(
        hold.NPCs.Count(n => n.HungerState == HungerStatus.Starving),
        Buildings(hold).Sum(b => b.MoraleBonus),
        hold.TemporaryMoraleEffects?.Sum(e => e.MoraleBonus) ?? 0,
        hold.CurrentMorale, hold.MoraleHoldWeeks);

    public static IEnumerable<Building> Buildings(Stronghold hold) =>
        hold.Buildings.Where(b => b.MoraleBonus > 0);

    public static IEnumerable<ActiveStrongholdEvent> WeeklyEvents(Stronghold hold) =>
        (hold.ActiveEvents ?? []).Where(e => e.WeeklyMorale != 0 && (e.UntilRemoved || e.WeeksRemaining > 0));

    public static MoraleStatus Status(int value) => value switch
    {
        >= 81 => MoraleStatus.Excellent,
        >= 61 => MoraleStatus.Good,
        >= 41 => MoraleStatus.Fair,
        >= 21 => MoraleStatus.Poor,
        _ => MoraleStatus.Critical
    };
}

internal readonly record struct MoraleProduction(int Chance, bool Bonus)
{
    public const int MinPerWorker = 1;
    public const int MaxPerWorker = 2;

    public static MoraleProduction For(MoraleStatus status) => status switch
    {
        MoraleStatus.Excellent => new(30, true),
        MoraleStatus.Good => new(20, true),
        MoraleStatus.Poor => new(25, false),
        MoraleStatus.Critical => new(40, false),
        _ => new(0, false)
    };
}
