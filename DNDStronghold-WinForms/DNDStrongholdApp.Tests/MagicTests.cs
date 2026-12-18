using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class MagicTests
{
    private static NPC Healer(string name = "Cleric", int faith = 3)
    {
        var npc = Builders.Npc(NPCType.Scholar, name, ("Faith", faith));
        npc.Spellcaster = true;
        return npc;
    }

    private static NPC Patient(string name = "Hurt", params NPCStateType[] states)
    {
        var npc = Builders.Peasant(name);
        foreach (var state in states)
            npc.AddHealthState(state);
        return npc;
    }

    // ---- Eligibility ----

    [Fact]
    public void EligibleHealer_NeedsSpellcasterAndFaith()
    {
        var hold = Builders.NewHold();
        var plain = Builders.Peasant("Plain");
        var casterNoFaith = Builders.Npc(NPCType.Scholar, "Arc", ("Arcana", 2));
        casterNoFaith.Spellcaster = true;
        var healer = Healer();

        Assert.False(MagicService.IsEligibleHealer(plain, hold));
        Assert.False(MagicService.IsEligibleHealer(casterNoFaith, hold));
        Assert.True(MagicService.IsEligibleHealer(healer, hold));
    }

    [Fact]
    public void AvailableHealers_OnlyThoseWithPointsLeft()
    {
        var spent = Healer("Spent");
        spent.HealPointsUsed = 3; // faith 3 -> 0 remaining
        var fresh = Healer("Fresh");
        var hold = Builders.NewHold(npcs: new[] { spent, fresh });

        var healers = MagicService.AvailableHealers(hold);

        Assert.Single(healers);
        Assert.Equal("Fresh", healers[0].Name);
    }

    [Fact]
    public void AwayHealer_CannotCast()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var healer = Healer();
        var hold = Builders.NewHold(npcs: new[] { healer }, buildings: new[] { office });
        Builders.Assign(office, healer);
        office.CurrentProject = new Project
        {
            Name = "Trade Mission",
            AssignedWorkers = new List<string> { healer.Id }
        };

        Assert.False(MagicService.IsEligibleHealer(healer, hold));
    }

    // ---- Costs ----

    [Theory]
    [InlineData(NPCStateType.LightlyInjured, 1, 0)]
    [InlineData(NPCStateType.GravelyInjured, 3, 10)]
    [InlineData(NPCStateType.Sick, 3, 10)]
    public void HealCosts(NPCStateType state, int points, int gold)
    {
        Assert.Equal((points, gold), MagicService.HealCost(state));
    }

    [Fact]
    public void TreatableStates_GraveFirst_SickSkippedInRaid()
    {
        var patient = Patient("P",
            NPCStateType.Sick, NPCStateType.LightlyInjured, NPCStateType.GravelyInjured);

        // Grave always sorts first; the rest keep roster order.
        Assert.Equal(
            new[] { NPCStateType.GravelyInjured, NPCStateType.Sick, NPCStateType.LightlyInjured },
            MagicService.TreatableStates(patient, raidMode: false).ToArray());

        Assert.Equal(
            new[] { NPCStateType.GravelyInjured, NPCStateType.LightlyInjured },
            MagicService.TreatableStates(patient, raidMode: true).ToArray());
    }

    // ---- TryHeal ----

    [Fact]
    public void HealLight_CostsOnePoint_NoGold()
    {
        var healer = Healer();
        var patient = Patient(states: NPCStateType.LightlyInjured);
        var hold = Builders.NewHold(gold: 0, npcs: new[] { healer, patient });

        Assert.True(MagicService.TryHeal(healer, patient, hold,
            NPCStateType.LightlyInjured, raidMode: false, out _));

        Assert.Equal(1, healer.HealPointsUsed);
        Assert.Equal(0, Builders.Amount(hold, ResourceType.Gold));
        Assert.DoesNotContain(patient.States, s => s.Type == NPCStateType.LightlyInjured);
    }

    [Fact]
    public void HealGrave_ClearsLightToo_Costs3And10()
    {
        var healer = Healer();
        var patient = Patient(states: new[] { NPCStateType.GravelyInjured, NPCStateType.LightlyInjured });
        var hold = Builders.NewHold(gold: 20, npcs: new[] { healer, patient });

        Assert.True(MagicService.TryHeal(healer, patient, hold,
            NPCStateType.GravelyInjured, raidMode: false, out _));

        Assert.Equal(3, healer.HealPointsUsed);
        Assert.Equal(10, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(10, hold.Treasury);
        Assert.DoesNotContain(patient.States,
            s => s.Type == NPCStateType.GravelyInjured || s.Type == NPCStateType.LightlyInjured);
    }

    [Fact]
    public void HealSick_Costs3And10()
    {
        var healer = Healer();
        var patient = Patient(states: NPCStateType.Sick);
        var hold = Builders.NewHold(gold: 20, npcs: new[] { healer, patient });

        Assert.True(MagicService.TryHeal(healer, patient, hold,
            NPCStateType.Sick, raidMode: false, out _));

        Assert.DoesNotContain(patient.States, s => s.Type == NPCStateType.Sick);
        Assert.Equal(10, Builders.Amount(hold, ResourceType.Gold));
    }

    [Fact]
    public void HealSick_RefusedMidRaid()
    {
        var healer = Healer();
        var patient = Patient(states: NPCStateType.Sick);
        var hold = Builders.NewHold(gold: 20, npcs: new[] { healer, patient });

        Assert.False(MagicService.TryHeal(healer, patient, hold,
            NPCStateType.Sick, raidMode: true, out var message));

        Assert.Contains("raid", message);
        Assert.Contains(patient.States, s => s.Type == NPCStateType.Sick);
    }

    [Fact]
    public void NoGold_NoGraveHeal()
    {
        var healer = Healer();
        var patient = Patient(states: NPCStateType.GravelyInjured);
        var hold = Builders.NewHold(gold: 5, npcs: new[] { healer, patient });

        Assert.False(MagicService.TryHeal(healer, patient, hold,
            NPCStateType.GravelyInjured, raidMode: false, out var message));

        Assert.Contains("gold", message);
        Assert.Equal(0, healer.HealPointsUsed);
        Assert.Contains(patient.States, s => s.Type == NPCStateType.GravelyInjured);
    }

    [Fact]
    public void NotEnoughPoints_NoHeal()
    {
        var healer = Healer(faith: 2); // 2 heal points
        var patient = Patient(states: NPCStateType.GravelyInjured);
        var hold = Builders.NewHold(gold: 20, npcs: new[] { healer, patient });

        Assert.False(MagicService.TryHeal(healer, patient, hold,
            NPCStateType.GravelyInjured, raidMode: false, out _));

        Assert.Contains(patient.States, s => s.Type == NPCStateType.GravelyInjured);
        Assert.Equal(20, Builders.Amount(hold, ResourceType.Gold)); // no gold spent
    }

    [Fact]
    public void HealPointsUsed_ResetEachWeek()
    {
        var healer = Healer();
        healer.HealPointsUsed = 2;
        Builders.NewHold(npcs: new[] { healer });

        Builders.AdvanceWeek();

        Assert.Equal(0, healer.HealPointsUsed);
        Assert.Equal(3, healer.HealPointsRemaining);
    }

    // ---- Magic assist ----

    private static NPC Arcanist(string name, int arcana, bool assist = true)
    {
        var npc = Builders.Npc(NPCType.Scholar, name, ("Arcana", arcana));
        npc.Spellcaster = true;
        npc.MagicAssist = assist;
        return npc;
    }

    [Fact]
    public void Assist_OnlyWhileBuilding()
    {
        foreach (var status in new[]
        {
            BuildingStatus.Planning, BuildingStatus.UnderConstruction,
            BuildingStatus.Repairing, BuildingStatus.Upgrading
        })
        {
            var b = new Building("Farm") { ConstructionStatus = status };
            Assert.True(MagicService.BuildingAcceptsMagicAssist(b), status.ToString());
        }

        foreach (var status in new[] { BuildingStatus.Complete, BuildingStatus.Damaged })
        {
            var b = new Building("Farm") { ConstructionStatus = status };
            Assert.False(MagicService.BuildingAcceptsMagicAssist(b), status.ToString());
        }
    }

    [Fact]
    public void AssistCapacity_IsLevelsMinusPledges()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var a1 = Arcanist("A1", 2);
        var a2 = Arcanist("A2", 3);
        var hold = Builders.NewHold(npcs: new[] { a1, a2 }, buildings: new[] { farm });
        Builders.Assign(farm, a1, a2);

        Assert.Equal(5, MagicService.MaxAssistIncrements(farm, hold));

        farm.PendingMagicAssist.Add(new MagicAssistPledge
        {
            NpcId = a1.Id, NpcName = a1.Name, Increments = 2, GoldPaid = 20
        });
        Assert.Equal(3, MagicService.MaxAssistIncrements(farm, hold));
        Assert.Equal(10, MagicService.PledgedPoints(farm)); // 2 x 5
    }

    [Fact]
    public void CanOfferAssist_NeedsEligibleCasterAssigned()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var plain = Builders.Peasant("Plain");
        var optedOut = Arcanist("Shy", 2, assist: false);
        var caster = Arcanist("Helper", 1);
        var hold = Builders.NewHold(npcs: new NPC[] { plain, optedOut, caster },
            buildings: new[] { farm });

        Assert.False(MagicService.CanOfferMagicAssist(farm, hold)); // nobody assigned

        Builders.Assign(farm, plain, optedOut);
        Assert.False(MagicService.CanOfferMagicAssist(farm, hold)); // still nobody eligible

        Builders.Assign(farm, plain, optedOut, caster);
        Assert.True(MagicService.CanOfferMagicAssist(farm, hold));
    }

    [Fact]
    public void ConsumeAssist_AddsPledgedPoints_VoidsDepartedCasters()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var staying = Arcanist("Stay", 2);
        var gone = Arcanist("Gone", 3);
        var hold = Builders.NewHold(npcs: new[] { staying, gone }, buildings: new[] { farm });
        Builders.Assign(farm, staying);
        farm.PendingMagicAssist.Add(new MagicAssistPledge
        {
            NpcId = staying.Id, NpcName = "Stay", Increments = 2, GoldPaid = 20
        });
        farm.PendingMagicAssist.Add(new MagicAssistPledge
        {
            NpcId = gone.Id, NpcName = "Gone", Increments = 3, GoldPaid = 30
        });

        int points = MagicService.ConsumeMagicAssist(farm, hold, out var voided);

        Assert.Equal(10, points); // only Stay's 2 increments
        Assert.Equal(new[] { "Gone" }, voided);
        Assert.Empty(farm.PendingMagicAssist);
    }

    [Fact]
    public void Assist_LandsOnTheWeeklyTick()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var worker = Builders.Npc(NPCType.Laborer, "W", ("Construction", 1));
        var caster = Arcanist("C", 2);
        var hold = Builders.NewHold(npcs: new NPC[] { worker, caster }, buildings: new[] { farm });
        farm.RequiredConstructionPoints = 50;
        Builders.Assign(farm, worker, caster);
        farm.PendingMagicAssist.Add(new MagicAssistPledge
        {
            NpcId = caster.Id, NpcName = "C", Increments = 2, GoldPaid = 20
        });

        Builders.AdvanceWeek();

        // Worker 2 + caster's own labor 1 + 10 magic points = 13.
        Assert.Equal(13, farm.CurrentConstructionPoints);
        Assert.Empty(farm.PendingMagicAssist);
        Assert.Contains(hold.Journal, j => j.Description.Contains("construction points"));
    }

    [Fact]
    public void EstimatedWeeksRemaining_CountsPledgeOnce()
    {
        var farm = Builders.PlanningBuilding("Farm");
        var worker = Builders.Npc(NPCType.Laborer, "W", ("Construction", 4)); // 5/week
        var caster = Arcanist("C", 2);
        var hold = Builders.NewHold(npcs: new NPC[] { worker, caster }, buildings: new[] { farm });
        farm.RequiredConstructionPoints = 20;
        Builders.Assign(farm, worker, caster);

        // Worker 5 + caster 1 = 6/week -> 20/6 rounds up to 4.
        Assert.Equal(4, MagicService.EstimatedWeeksRemaining(farm, hold));

        farm.PendingMagicAssist.Add(new MagicAssistPledge
        {
            NpcId = caster.Id, NpcName = "C", Increments = 2, GoldPaid = 20
        });

        // First week 6 + 10 = 16, then 4 left -> 2 weeks.
        Assert.Equal(2, MagicService.EstimatedWeeksRemaining(farm, hold));
    }
}
