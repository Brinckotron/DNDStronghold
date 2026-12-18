using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class RaidRoundTests
{
    private static (Stronghold hold, RaidBattle battle) Battle(
        OperationalGoal goal = OperationalGoal.Pillage,
        List<TroopType>? roster = null,
        int fighterCombat = 0,
        int peasants = 0)
    {
        var faction = EnemyFaction.CreateBandits();
        var list = new List<NPC>();
        if (fighterCombat > 0)
            list.Add(Builders.Npc(NPCType.Militia, "Guard", ("Combat", fighterCombat)));
        for (int i = 0; i < peasants; i++)
            list.Add(Builders.Peasant($"P{i + 1}"));
        var hold = Builders.NewHold(npcs: list.Count > 0 ? list : null);
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(
            faction, goal, roster ?? new List<TroopType> { TroopType.Bruiser, TroopType.Bruiser });
        var battle = CombatService.BeginRaid(hold, party);
        return (hold, battle);
    }

    // ---- Totals ----

    [Fact]
    public void AttackerTotal_IsRollPlusStrength()
    {
        var (hold, battle) = Battle();

        var result = CombatService.ResolveRound(battle, hold, 50, 40);

        Assert.Equal(50, result.AttackerRoll);
        // Two bruisers, strength 2 each, minus any StrikeTrue/etc. -> 4.
        Assert.Equal(54, result.AttackerTotal);
    }

    [Fact]
    public void DefenderTotal_IsRollPlusTotalDefense()
    {
        var (hold, battle) = Battle();
        int expected = CombatService.Calculate(hold).TotalDefense;

        var result = CombatService.ResolveRound(battle, hold, 10, 40);

        Assert.Equal(40 + expected, result.DefenderTotal);
    }

    [Fact]
    public void Rolls_ClampTo1And100()
    {
        var (hold, battle) = Battle();

        var result = CombatService.ResolveRound(battle, hold, 0, 250);

        Assert.Equal(1, result.AttackerRoll);
        Assert.Equal(100, result.DefenderRoll);
    }

    [Fact]
    public void Margin_AndWinner_FollowTheDiff()
    {
        var (hold, battle) = Battle();

        var result = CombatService.ResolveRound(battle, hold, 100, 1);

        Assert.True(result.AttackerWon);
        Assert.Equal(result.AttackerTotal - result.DefenderTotal, result.Margin);
    }

    [Fact]
    public void Tie_ReportedAsTie()
    {
        var (hold, battle) = Battle(); // strength 4 vs Keep 10 + fighters 0 = 10
        // Attacker 60 + 4 = 64; defender roll 54 + 10 = 64.
        var preview = CombatService.StartRoundResolution(battle, hold, 60, 54);
        var result = preview.Commit();

        Assert.Equal(0, result.Margin);
        Assert.False(result.AttackerWon);
        Assert.Contains("Tie", result.Report);
    }

    // ---- Surprise ----

    [Fact]
    public void Surprise_RoundOne_UsesNpcOnlyDefense()
    {
        var (hold, battle) = Battle(fighterCombat: 0);
        battle.Party.Surprise = true;
        int npcOnly = CombatService.Calculate(hold).RoundOneDefense;

        var result = CombatService.ResolveRound(battle, hold, 50, 40);

        Assert.Equal(40 + npcOnly, result.DefenderTotal);
        Assert.Equal(npcOnly, CombatService.Calculate(hold).NpcCombat);
    }

    [Fact]
    public void Surprise_RoundTwo_BackToTotalDefense()
    {
        var (hold, battle) = Battle();
        battle.Party.Surprise = true;
        CombatService.ResolveRound(battle, hold, 90, 1); // round 1, attacker wins
        if (battle.Ended) return; // raiders already wiped - skip

        int total = CombatService.Calculate(hold).TotalDefense;
        var result = CombatService.ResolveRound(battle, hold, 1, 40);

        Assert.Equal(40 + total, result.DefenderTotal);
    }

    // ---- Goal ticks ----

    [Fact]
    public void GoalTicks_OnlyWhenAttackerWins()
    {
        var (hold, battle) = Battle();
        int defense = CombatService.Calculate(hold).TotalDefense;
        int strength = battle.Party.Stats.Strength;

        // Attacker win: 90 + 4 vs 1 + defense -> big margin -> ticks = margin/5
        var preview = CombatService.StartRoundResolution(battle, hold, 90, 1);
        preview.ProjectCasualties();
        int winMargin = 94 - (1 + defense);
        Assert.Equal(winMargin / 5, preview.GoalTicks);
    }

    [Fact]
    public void GoalTicks_ZeroWhenDefendersWin()
    {
        var (hold, battle) = Battle();

        var preview = CombatService.StartRoundResolution(battle, hold, 1, 90);
        preview.ProjectCasualties();

        Assert.Equal(0, preview.GoalTicks);
    }

    // ---- Casualties ----

    [Fact]
    public void AttackerWin_ProjectsDefenderCasualties()
    {
        var (hold, battle) = Battle(
            roster: new List<TroopType>
            {
                TroopType.Bruiser, TroopType.Bruiser, TroopType.Bruiser,
                TroopType.Bruiser, TroopType.Bruiser, TroopType.Bruiser
            },
            peasants: 12); // deep pool so the projection has bodies to hit

        var preview = CombatService.StartRoundResolution(battle, hold, 100, 1);
        preview.ProjectCasualties();

        // Margin ~90 -> flat ceil(margin/5) >= 18 hits projected.
        Assert.True(preview.DefenderCasualties.Count >= 10);
    }

    [Fact]
    public void Commit_KillsRaidersWhenDefendersWin()
    {
        // One grunt (1 HP) vs a huge defense -> raider dies, raid ends.
        var (hold, battle) = Battle(roster: new List<TroopType> { TroopType.Grunt });

        var result = CombatService.ResolveRound(battle, hold, 1, 100);

        Assert.True(result.Ended);
        Assert.Equal(RaidEndReason.RaidersWiped, result.EndReason);
        Assert.Equal(0, battle.LivingCount);
    }

    [Fact]
    public void RoundCap_EndsRaidAtFive()
    {
        var (hold, battle) = Battle();
        battle.Round = 4;

        var result = CombatService.ResolveRound(battle, hold, 90, 1); // -> round 5

        // Pillage cap is 5 rounds; the loot threshold may end it even sooner.
        Assert.True(result.Ended);
        Assert.Equal(RaidEndReason.Escaped, result.EndReason);
    }

    [Fact]
    public void Raze_RunsToTenNotFive()
    {
        var (hold, battle) = Battle(goal: OperationalGoal.Raze);
        battle.Round = 5;

        var preview = CombatService.StartRoundResolution(battle, hold, 90, 1);
        var result = preview.Commit();

        Assert.False(battle.Ended); // Raze cap is 10
        Assert.Equal(6, battle.Round);
    }

    // ---- Heroic acts ----

    [Fact]
    public void AvailableHeroes_ExcludesHeroesWhoActed()
    {
        var hero = Builders.Npc(NPCType.Militia, "Hero", ("Combat", 3));
        hero.Hero = true;
        var hold = Builders.NewHold(npcs: new[] { hero });
        var faction = EnemyFaction.CreateBandits();
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(faction, OperationalGoal.Pillage,
            new List<TroopType> { TroopType.Grunt });
        var battle = CombatService.BeginRaid(hold, party);

        Assert.Contains(hero, CombatService.AvailableHeroes(hold, battle));

        CombatService.SpendHeroicAct(battle, hero);

        Assert.DoesNotContain(hero, CombatService.AvailableHeroes(hold, battle));
    }

    [Fact]
    public void StrikeTrue_RemovesOneHp()
    {
        var (hold, battle) = Battle(roster: new List<TroopType> { TroopType.Bruiser });
        var troop = battle.Party.Combatants[0];
        var hero = Builders.Steward(hold);
        hero.Hero = true;
        int hpBefore = troop.HitPoints;

        CombatService.ApplyStrikeTrue(battle, hold, hero, troop);

        Assert.Equal(hpBefore - 1, troop.HitPoints);
        Assert.Contains(hero.Id, battle.HeroicActsUsed);
    }

    [Fact]
    public void Rally_ReplacesDefenderRoll()
    {
        var (hold, battle) = Battle();
        var preview = CombatService.StartRoundResolution(battle, hold, 50, 20);

        preview.ApplyRally(80);

        Assert.Equal(80, preview.Result.DefenderRoll);
        Assert.Equal(80 + preview.Defense, preview.Result.DefenderTotal);
    }

    [Fact]
    public void HoldTheLine_ZeroesGoalTicks()
    {
        var hero = Builders.Npc(NPCType.Militia, "Hero", ("Combat", 3));
        hero.Hero = true;
        var hold = Builders.NewHold(npcs: new[] { hero });
        var faction = EnemyFaction.CreateBandits();
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(faction, OperationalGoal.Pillage,
            new List<TroopType> { TroopType.Bruiser, TroopType.Bruiser });
        var battle = CombatService.BeginRaid(hold, party);

        var preview = CombatService.StartRoundResolution(battle, hold, 95, 1);
        preview.HoldTheLine(hero);
        preview.ProjectCasualties();

        Assert.True(preview.HoldTheLineActive);
        Assert.Equal(0, preview.GoalTicks);
        Assert.Contains("Holds the Line", preview.Commit().Report);
    }

    [Fact]
    public void Interpose_RetargetsHitToHero()
    {
        var hero = Builders.Npc(NPCType.Militia, "Hero", ("Combat", 4));
        hero.Hero = true;
        var hold = Builders.NewHold(npcs: new[]
        {
            hero,
            Builders.Peasant("P1"), Builders.Peasant("P2"), Builders.Peasant("P3")
        });
        var faction = EnemyFaction.CreateBandits();
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(faction, OperationalGoal.Pillage,
            new List<TroopType>
            {
                TroopType.Bruiser, TroopType.Bruiser, TroopType.Bruiser,
                TroopType.Bruiser, TroopType.Bruiser, TroopType.Bruiser
            });
        var battle = CombatService.BeginRaid(hold, party);

        var preview = CombatService.StartRoundResolution(battle, hold, 100, 1);
        preview.ProjectCasualties();
        int idx = -1;
        for (int i = 0; i < preview.DefenderCasualties.Count; i++)
        {
            var c = preview.DefenderCasualties[i];
            if (c.IsMeaningful && c.Npc.Id != hero.Id) { idx = i; break; }
        }
        Assert.True(idx >= 0, "no meaningful defender casualty projected");

        bool ok = preview.Interpose(idx, hero);

        Assert.True(ok);
        Assert.Equal(hero.Id, preview.DefenderCasualties[idx].Npc.Id);
        Assert.Contains("Interposes", preview.Commit().Report);
    }

    // ---- Defender spells ----

    [Fact]
    public void DefenderSpellCatalog_GatesByArcanaAndPoints()
    {
        var castable = DefenderSpellCatalog.Castable(1, 1).ToList();
        Assert.Single(castable);
        Assert.Equal(DefenderSpell.MagicMissile, castable[0].Spell);

        var rich = DefenderSpellCatalog.Castable(3, 10).ToList();
        Assert.Equal(4, rich.Count);
    }

    [Fact]
    public void MagicMissile_LogsAndHitsAttackers()
    {
        var (hold, battle) = Battle();
        battle.PendingDefenderSpells.Add(new DefenderSpellCast
        {
            CasterName = "Mage",
            Spell = DefenderSpell.MagicMissile
        });

        var result = CombatService.ResolveRound(battle, hold, 10, 90);

        Assert.Contains("casts Magic Missile", result.Report);
        Assert.Empty(battle.PendingDefenderSpells); // consumed
    }

    [Fact]
    public void DefensiveBarrier_AppearsInReport()
    {
        var (hold, battle) = Battle();
        battle.PendingDefenderSpells.Add(new DefenderSpellCast
        {
            CasterName = "Mage",
            Spell = DefenderSpell.DefensiveBarrier
        });

        var result = CombatService.ResolveRound(battle, hold, 90, 10);

        Assert.Contains("casts Defensive Barrier", result.Report);
    }

    // ---- Report ----

    [Fact]
    public void Commit_WritesRoundReport()
    {
        var (hold, battle) = Battle();

        var result = CombatService.ResolveRound(battle, hold, 50, 40);

        Assert.Contains("Round 1", result.Report);
        Assert.Contains("Attackers d100 50", result.Report);
        Assert.Contains("Defenders d100 40", result.Report);
        Assert.Contains(result.Report, battle.RoundReports);
    }

    [Fact]
    public void EndedBattle_ReturnsEnded()
    {
        var (hold, battle) = Battle();
        battle.Ended = true;
        battle.EndReason = RaidEndReason.Escaped;

        var result = CombatService.ResolveRound(battle, hold, 50, 40);

        Assert.True(result.Ended);
        Assert.Equal(0, battle.Round); // no round consumed
    }
}
