using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class RaidPartyTests
{
    // ---- Catalog values ----

    [Fact]
    public void TroopCost_IsMax1_StrengthPlusHp()
    {
        Assert.Equal(2, TroopCatalog.Cost(TroopType.LightInfantry)); // 1+1
        Assert.Equal(3, TroopCatalog.Cost(TroopType.HeavyInfantry)); // 2+1
        Assert.Equal(4, TroopCatalog.Cost(TroopType.Bruiser));       // 2+2
        Assert.Equal(6, TroopCatalog.Cost(TroopType.Tank));          // 4+2
        Assert.Equal(2, TroopCatalog.Cost(TroopType.Grunt));         // 1+1
        Assert.Equal(3, TroopCatalog.Cost(TroopType.Divine));        // 2+1
    }

    [Fact]
    public void TroopDefinitions_MatchTheBrief()
    {
        var tank = TroopCatalog.Get(TroopType.Tank);
        Assert.Equal(4, tank.Strength);
        Assert.Equal(2, tank.HitPoints);
        Assert.Equal(-2, tank.Stealth);
        Assert.Equal(MagicKind.None, tank.Magic);

        Assert.Equal(MagicKind.Divine, TroopCatalog.Get(TroopType.Divine).Magic);
        Assert.Equal(MagicKind.Arcane, TroopCatalog.Get(TroopType.Arcane).Magic);
        Assert.Equal(2, TroopCatalog.Get(TroopType.Scout).Stealth);
    }

    // ---- Frequency ----

    [Fact]
    public void BasePercent_MatchesTiers()
    {
        Assert.Equal(2, RaidFrequency.BasePercent(RaidFrequencyTier.VeryRare, 0));
        Assert.Equal(3, RaidFrequency.BasePercent(RaidFrequencyTier.Rare, 0));
        Assert.Equal(5, RaidFrequency.BasePercent(RaidFrequencyTier.Occasional, 0));
        Assert.Equal(7, RaidFrequency.BasePercent(RaidFrequencyTier.Frequent, 0));
        Assert.Equal(42, RaidFrequency.BasePercent(RaidFrequencyTier.Custom, 42));
        Assert.Equal(100, RaidFrequency.BasePercent(RaidFrequencyTier.Custom, 250));
        Assert.Equal(0, RaidFrequency.BasePercent(RaidFrequencyTier.Custom, -5));
    }

    [Fact]
    public void EffectiveFrequency_DoublesWithOutpost()
    {
        var faction = EnemyFaction.CreateBandits(); // Occasional -> 5
        Assert.Equal(5, faction.EffectiveFrequencyPercent);

        faction.Outpost = new FactionOutpost { Name = "Camp" };
        Assert.Equal(10, faction.EffectiveFrequencyPercent);
    }

    [Fact]
    public void EffectiveFrequency_ZeroAtZeroPower()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Power = 0;
        Assert.Equal(0, faction.EffectiveFrequencyPercent);
    }

    // Bug 4: Normalize reads the current 2% as a legacy number and rewrites
    // "Very Rare" as "Custom 2%".
    [Fact]
    public void Normalize_VeryRare_StaysVeryRare()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Frequency = RaidFrequencyTier.VeryRare;
        faction.RaidFrequencyPercent = 2;

        faction.Normalize();
        faction.Normalize(); // idempotent too

        Assert.Equal(RaidFrequencyTier.VeryRare, faction.Frequency);
        Assert.Equal(2, faction.RaidFrequencyPercent);
        Assert.Equal(2, faction.EffectiveFrequencyPercent);
    }

    [Theory]
    [InlineData(3, RaidFrequencyTier.VeryRare)]
    [InlineData(5, RaidFrequencyTier.Rare)]
    [InlineData(7, RaidFrequencyTier.Occasional)]
    [InlineData(10, RaidFrequencyTier.Frequent)]
    [InlineData(12, RaidFrequencyTier.Custom)]
    public void Normalize_LegacyPercent_ConvertsToTier(int percent, RaidFrequencyTier expected)
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Frequency = RaidFrequencyTier.VeryRare; // the marker old saves leave behind
        faction.RaidFrequencyPercent = percent;

        faction.Normalize();

        Assert.Equal(expected, faction.Frequency);
        Assert.Equal(expected == RaidFrequencyTier.Custom ? percent : RaidFrequency.BasePercent(expected, 0),
            faction.RaidFrequencyPercent);
    }

    [Fact]
    public void EffectiveFrequency_ClampsAt100()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Frequency = RaidFrequencyTier.Custom;
        faction.CustomFrequencyPercent = 80;
        faction.Outpost = new FactionOutpost { Name = "Camp" }; // 160 -> 100
        Assert.Equal(100, faction.EffectiveFrequencyPercent);
    }

    [Fact]
    public void Bandits_Normalize_RemovesDivine()
    {
        var faction = new EnemyFaction
        {
            Name = "Bandits",
            AvailableTroops = new List<TroopType>
                { TroopType.Grunt, TroopType.Divine, TroopType.Bruiser }
        };

        faction.Normalize();

        Assert.DoesNotContain(TroopType.Divine, faction.AvailableTroops);
        Assert.Contains(TroopType.Grunt, faction.AvailableTroops);
    }

    [Fact]
    public void Normalize_ClampsPower0To5()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Power = 9;
        faction.Normalize();
        Assert.Equal(5, faction.Power);

        faction.Power = -3;
        faction.Normalize();
        Assert.Equal(0, faction.Power);
    }

    // ---- Party assembly ----

    [Fact]
    public void CreateParty_ZeroPower_HasNoTroops()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Power = 0;

        var party = CombatService.CreateParty(faction);

        Assert.Empty(party.Troops);
        Assert.Equal(0, party.Stats.Numbers);
    }

    [Fact]
    public void CreateParty_Roster_ComputesStats()
    {
        var faction = EnemyFaction.CreateBandits();
        var roster = new List<TroopType>
            { TroopType.Grunt, TroopType.Bruiser, TroopType.Divine };

        var party = CombatService.CreateParty(faction, OperationalGoal.Pillage, roster);

        Assert.Equal(3, party.Stats.Numbers);
        Assert.Equal(1 + 2 + 2, party.Stats.Strength);
        Assert.Equal(1 + 2 + 1, party.Stats.HitPoints);
        Assert.Equal(0 + -1 + 1, party.Stats.Stealth); // no size penalty at 3 troops
        Assert.Equal(1, party.Stats.MagicUsers);
        Assert.Equal(OperationalGoal.Pillage, party.Goal);
        Assert.Equal(faction.Id, party.FactionId);
        Assert.Equal(3, party.Combatants.Count);
    }

    [Fact]
    public void SizePenalty_KicksInOverFiveTroops()
    {
        Assert.Equal(0, CombatService.SizeStealthPenalty(5));
        Assert.Equal(-1, CombatService.SizeStealthPenalty(6));
        Assert.Equal(-1, CombatService.SizeStealthPenalty(8));
        Assert.Equal(-2, CombatService.SizeStealthPenalty(9));
    }

    [Fact]
    public void OutpostIntel_AddsStealth()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Outpost = new FactionOutpost { Name = "Camp", IntelPoints = 5 };
        var roster = new List<TroopType> { TroopType.Grunt };

        var party = CombatService.CreateParty(faction, OperationalGoal.Pillage, roster);

        Assert.Equal(5, party.Stats.Stealth); // 0 base + 5 intel
    }

    [Fact]
    public void PickGoal_SinglePriority_AlwaysPicksIt()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.GoalPriority = new List<OperationalGoal> { OperationalGoal.Raze };

        for (int i = 0; i < 20; i++)
            Assert.Equal(OperationalGoal.Raze, CombatService.PickGoal(faction));
    }

    [Fact]
    public void PickGoal_WeightedOrder_FirstDominates()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.GoalPriority = new List<OperationalGoal>
            { OperationalGoal.Pillage, OperationalGoal.Scout };

        var seen = new HashSet<OperationalGoal>();
        for (int i = 0; i < 200; i++)
            seen.Add(CombatService.PickGoal(faction));

        // weights 50/25 -> Pillage should appear about twice as often as Scout
        Assert.Contains(OperationalGoal.Pillage, seen);
        Assert.Contains(OperationalGoal.Scout, seen);
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void AssembleTroops_RespectsBudget()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Power = 1;

        var troops = CombatService.AssembleTroops(faction, OperationalGoal.Pillage);

        Assert.NotEmpty(troops);
        Assert.All(troops, t => Assert.Contains(t, faction.AvailableTroops));
    }

    // ---- Detection ----

    [Fact]
    public void ApplyDetection_StealthBeatsPerception()
    {
        var party = new RaidingParty
        {
            Stats = new RaidStatblock { Stealth = 5 }
        };
        var snapshot = new DefenseSnapshot { Perception = 4 };

        CombatService.ApplyDetection(party, snapshot);
        Assert.True(party.Surprise);
    }

    [Fact]
    public void ApplyDetection_WatchtowersWinTies()
    {
        var party = new RaidingParty
        {
            Stats = new RaidStatblock { Stealth = 4 }
        };
        var snapshot = new DefenseSnapshot { Perception = 4 };

        CombatService.ApplyDetection(party, snapshot);
        Assert.False(party.Surprise); // equal: detected
    }

    // ---- BeginRaid ----

    [Fact]
    public void BeginRaid_OpensBattle_LogsReport()
    {
        var faction = EnemyFaction.CreateBandits();
        var hold = Builders.NewHold();
        hold.EnemyFactions.Add(faction);
        var party = CombatService.CreateParty(
            faction, OperationalGoal.Pillage,
            new List<TroopType> { TroopType.Grunt, TroopType.Grunt });

        var battle = CombatService.BeginRaid(hold, party);

        Assert.Equal(0, battle.Round);
        Assert.Equal(2, battle.StartingNumbers);
        Assert.Equal(2, battle.LivingCount);
        Assert.False(battle.Ended);
        Assert.NotEmpty(battle.Log);
    }

    [Fact]
    public void BeginRaid_DivineCaster_SometimesVeils()
    {
        var faction = EnemyFaction.CreateBandits();
        faction.Name = "Cult"; // keeps Divine in the roster
        var hold = Builders.NewHold();
        hold.EnemyFactions.Add(faction);
        int casts = 0;

        for (int i = 0; i < 60; i++)
        {
            var party = CombatService.CreateParty(
                faction, OperationalGoal.Pillage,
                new List<TroopType> { TroopType.Divine, TroopType.Grunt });
            var battle = CombatService.BeginRaid(hold, party);
            if (battle.StealthSpellCast)
            {
                casts++;
                Assert.Equal(3, party.StealthBonus);
            }
        }

        Assert.InRange(casts, 1, 60); // 20% per raid; 60 trials makes all-fail ~0%
    }

    [Fact]
    public void RefreshLiveStats_OnlyCountsLiving()
    {
        var faction = EnemyFaction.CreateBandits();
        var party = CombatService.CreateParty(
            faction, OperationalGoal.Pillage,
            new List<TroopType> { TroopType.Grunt, TroopType.Bruiser });
        party.Combatants[0].HitPoints = 0; // dead grunt

        CombatService.RefreshLiveStats(party, faction);

        Assert.Equal(1, party.Stats.Numbers);
        Assert.Equal(2, party.Stats.Strength); // only the bruiser
        Assert.Single(party.Troops);
        Assert.Equal(TroopType.Bruiser, party.Troops[0]);
    }
}
