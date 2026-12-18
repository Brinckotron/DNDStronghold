using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class RaidOutcomeTests
{
    private static (Stronghold hold, EnemyFaction faction, RaidBattle battle) Raid(
        OperationalGoal goal = OperationalGoal.Pillage,
        List<TroopType>? roster = null)
    {
        var faction = EnemyFaction.CreateBandits();
        var hold = Builders.NewHold(
            npcs: new[] { Builders.Peasant("P1"), Builders.Peasant("P2") });
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(
            faction, goal,
            roster ?? new List<TroopType> { TroopType.Bruiser, TroopType.Bruiser });
        var battle = CombatService.BeginRaid(hold, party);
        return (hold, faction, battle);
    }

    // ---- FinishRaid bookkeeping ----

    [Fact]
    public void EscapedRaid_KeepsLoot_RemovesItFromStores()
    {
        var (hold, _, battle) = Raid();
        battle.PendingLoot[ResourceType.Gold] = 10;
        battle.LootGoldValue = 10;
        int goldBefore = Builders.Amount(hold, ResourceType.Gold);

        CombatService.FinishRaid(battle, hold, RaidEndReason.Escaped);

        Assert.Equal(goldBefore - 10, Builders.Amount(hold, ResourceType.Gold));
        Assert.True(battle.Settled);
        Assert.Equal(goldBefore - 10, hold.Treasury);
    }

    [Fact]
    public void WipedRaid_KeepsNothing()
    {
        var (hold, faction, battle) = Raid();
        battle.PendingLoot[ResourceType.Gold] = 10;
        battle.LootGoldValue = 10;
        int goldBefore = Builders.Amount(hold, ResourceType.Gold);

        CombatService.FinishRaid(battle, hold, RaidEndReason.RaidersWiped);

        Assert.Equal(goldBefore, Builders.Amount(hold, ResourceType.Gold));
        Assert.Empty(faction.CapturedNpcs);
    }

    [Fact]
    public void FinishRaid_IsIdempotent()
    {
        var (hold, _, battle) = Raid();
        battle.PendingLoot[ResourceType.Gold] = 10;
        int goldBefore = Builders.Amount(hold, ResourceType.Gold);

        CombatService.FinishRaid(battle, hold, RaidEndReason.Escaped);
        CombatService.FinishRaid(battle, hold, RaidEndReason.Escaped);

        Assert.Equal(goldBefore - 10, Builders.Amount(hold, ResourceType.Gold));
    }

    // ---- Pillage ----

    [Fact]
    public void Pillage_WinningRound_StealsOrDamages()
    {
        var (hold, _, battle) = Raid();

        // Huge attacker win -> several pillage ticks.
        var result = CombatService.ResolveRound(battle, hold, 100, 1);

        Assert.True(result.AttackerWon);
        bool stoleOrDamaged =
            battle.PendingLoot.Count > 0 ||
            hold.Buildings.Any(b => b.Condition < 100);
        Assert.True(stoleOrDamaged);
        Assert.Contains("pillage", result.Report);
    }

    [Fact]
    public void LootValue_UsesFixedRates()
    {
        Assert.Equal(1.0, CombatService.ResourceRaidValue(ResourceType.Gold, 1));
        Assert.Equal(0.5, CombatService.ResourceRaidValue(ResourceType.Food, 1));
        Assert.Equal(2.0, CombatService.ResourceRaidValue(ResourceType.Iron, 1));
        Assert.Equal(3.0, CombatService.ResourceRaidValue(ResourceType.Luxury, 1));
    }

    // ---- Capture ----

    [Fact]
    public void Capture_BigWin_SeizesNpc()
    {
        // Margin 5-14: enough to snatch (>=5) but few defender hits. A large roster
        // guarantees someone is still standing when the seize happens.
        var faction = EnemyFaction.CreateBandits();
        var hold = Builders.NewHold(npcs: new[]
        {
            Builders.Peasant("P1"), Builders.Peasant("P2"), Builders.Peasant("P3"),
            Builders.Peasant("P4"), Builders.Peasant("P5"), Builders.Peasant("P6")
        });
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(faction, OperationalGoal.Capture,
            new List<TroopType> { TroopType.Bruiser, TroopType.Bruiser });
        var battle = CombatService.BeginRaid(hold, party);
        int npcsBefore = hold.NPCs.Count;
        int defense = CombatService.Calculate(hold).TotalDefense; // 11
        // attacker 60 + 4 vs defender 46 + 11 -> win by 7.
        var result = CombatService.ResolveRound(battle, hold, 60, 60 - defense + 4 - 7);

        Assert.True(result.AttackerWon);
        Assert.True(result.Margin >= 5, result.Report);
        Assert.True(battle.PendingCaptures.Count == 1, result.Report);
        // The captive plus any round-one kills both leave the roster.
        Assert.Equal(npcsBefore - 1 - battle.KilledNpcs.Count, hold.NPCs.Count);
        Assert.DoesNotContain(hold.NPCs, n => n.Id == battle.PendingCaptures[0].Id);
        Assert.Contains("seized", result.Report);
    }

    [Fact]
    public void Capture_TooClose_SnatchesNobody()
    {
        var (hold, _, battle) = Raid(goal: OperationalGoal.Capture);
        int defense = CombatService.Calculate(hold).TotalDefense;
        int strength = battle.Party.Stats.Strength; // 4
        // Win by 3: attacker roll chosen so margin < 5 but attacker still wins.
        int defRoll = 50;
        int atkRoll = 50 + defense - strength + 3;

        var result = CombatService.ResolveRound(battle, hold, atkRoll, defRoll);

        Assert.True(result.AttackerWon);
        Assert.True(result.Margin < 5);
        Assert.Empty(battle.PendingCaptures);
        Assert.Contains("too close", result.Report);
    }

    [Fact]
    public void EscapedRaid_CaptivesGoToFaction()
    {
        var (hold, faction, battle) = Raid();
        var captive = Builders.Peasant("Taken");
        hold.NPCs.Add(captive);
        battle.PendingCaptures.Add(captive);
        hold.NPCs.Remove(captive);

        CombatService.FinishRaid(battle, hold, RaidEndReason.Escaped);

        Assert.Contains(captive, faction.CapturedNpcs);
        Assert.DoesNotContain(hold.NPCs, n => n.Id == captive.Id);
    }

    [Fact]
    public void WipedRaid_CaptivesComeHome()
    {
        var (hold, faction, battle) = Raid();
        var captive = Builders.Peasant("Taken");
        battle.PendingCaptures.Add(captive);

        CombatService.FinishRaid(battle, hold, RaidEndReason.RaidersWiped);

        Assert.Empty(faction.CapturedNpcs);
        Assert.Contains(hold.NPCs, n => n.Id == captive.Id);
    }

    // ---- Scout ----

    [Fact]
    public void ScoutRaid_EndsAfterSecondRound()
    {
        var (hold, _, battle) = Raid(
            goal: OperationalGoal.Scout,
            roster: new List<TroopType>
            {
                TroopType.Bruiser, TroopType.Bruiser, TroopType.Bruiser,
                TroopType.Bruiser, TroopType.Bruiser, TroopType.Bruiser
            });

        CombatService.ResolveRound(battle, hold, 90, 1);
        Assert.False(battle.Ended); // scouts need two rounds

        var result = CombatService.ResolveRound(battle, hold, 90, 1);

        Assert.True(result.Ended);
        Assert.Equal(RaidEndReason.ScoutFinished, result.EndReason);
        Assert.True(battle.PendingIntel > 0);
    }

    [Fact]
    public void ScoutIntel_BuildsAnOutpost()
    {
        var (hold, faction, battle) = Raid(goal: OperationalGoal.Scout);
        battle.PendingIntel = 3;

        CombatService.FinishRaid(battle, hold, RaidEndReason.ScoutFinished);

        Assert.NotNull(faction.Outpost);
        Assert.Equal("Bandits Outpost", faction.Outpost!.Name);
        Assert.Equal(2, faction.Outpost.IntelPoints); // 1 spent founding the outpost
        Assert.Equal(10, faction.EffectiveFrequencyPercent); // 5 x 2
    }

    [Fact]
    public void ScoutWiped_IntelLost()
    {
        var (hold, faction, battle) = Raid(goal: OperationalGoal.Scout);
        battle.PendingIntel = 3;
        foreach (var t in battle.Party.Combatants) t.HitPoints = 0;

        CombatService.FinishRaid(battle, hold, RaidEndReason.RaidersWiped);

        Assert.Null(faction.Outpost);
    }

    // ---- Raze ----

    [Fact]
    public void Raze_WinningRound_DamagesBuildings()
    {
        var (hold, _, battle) = Raid(goal: OperationalGoal.Raze);

        var result = CombatService.ResolveRound(battle, hold, 100, 1);

        Assert.True(result.AttackerWon);
        Assert.Contains(hold.Buildings, b => b.Condition < 100);
        Assert.Contains("buildings", result.Report);
    }

    [Fact]
    public void RazeBuildingDamage_CancelsThatBuildingsProject()
    {
        // A lone farm is the only damageable target, so the raze hit must land there.
        var farm = Builders.CompleteBuilding("Farm");
        farm.CurrentProject = new Project { Name = "Harvest", Duration = 3, TimeRemaining = 3 };
        var faction = EnemyFaction.CreateBandits();
        var hold = Builders.NewHold(buildings: new[] { farm });
        // Keep is also a target; damage the Keep to 0 so only the farm remains.
        Builders.Keep(hold).Condition = 0;
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(faction, OperationalGoal.Raze,
            new List<TroopType> { TroopType.Bruiser, TroopType.Bruiser });
        var battle = CombatService.BeginRaid(hold, party);

        CombatService.ResolveRound(battle, hold, 100, 1);

        Assert.Null(farm.CurrentProject);
        Assert.Contains(battle.CancelledProjects, p => p.Name == "Harvest");
        Assert.True(farm.Condition < 100);
    }

    // ---- End descriptions ----

    [Fact]
    public void DescribeEnd_CoversAllReasons()
    {
        var b = new RaidBattle { EndReason = RaidEndReason.RaidersWiped };
        Assert.Contains("destroyed", CombatService.DescribeEnd(b));
        b.EndReason = RaidEndReason.ScoutFinished;
        Assert.Contains("withdraw", CombatService.DescribeEnd(b));
        b.EndReason = RaidEndReason.Escaped;
        Assert.Contains("escape", CombatService.DescribeEnd(b));
    }

    // ---- Journal ----

    [Fact]
    public void RecordRaid_WritesHighImportanceEntry()
    {
        var (hold, _, battle) = Raid();

        Builders.Game.RecordRaid(battle);

        var entry = hold.Journal.Last(j => j.Type == JournalEntryType.Raid);
        Assert.Equal(ImportanceLevel.High, entry.Importance);
        Assert.Contains("Raid", entry.Title);
    }
}
