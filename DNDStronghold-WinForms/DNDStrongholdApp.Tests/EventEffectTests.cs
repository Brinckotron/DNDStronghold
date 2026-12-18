using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// One or more tests per effect kind. Rows are authored the way the event editor
/// writes them (kind + fields), then resolved through EventResolver.Apply.
/// </summary>
public class EventEffectTests
{
    private static EventResolution Apply(Stronghold hold, EventDefinition ev, EventChoice? choice = null) =>
        EventResolver.Apply(Builders.Game, hold, ev, choice);

    // ---- Morale / Reputation ----

    [Fact]
    public void Morale_AppliedWithLine()
    {
        var hold = Builders.NewHold();
        var result = Apply(hold, Builders.Ev("Blessing", Builders.Fx(EventEffectKind.Morale, 5)));

        Assert.Equal(55, hold.CurrentMorale);
        Assert.Contains(result.Lines, l => l.Contains("Morale +5 (now 55)"));
    }

    [Fact]
    public void Morale_ClampedToZero()
    {
        var hold = Builders.NewHold();
        Apply(hold, Builders.Ev("Terror", Builders.Fx(EventEffectKind.Morale, -60)));

        Assert.Equal(0, hold.CurrentMorale);
    }

    [Fact]
    public void Reputation_AppliedAndFlooredAtZero()
    {
        var hold = Builders.NewHold();
        hold.Reputation = 3;

        var up = Apply(hold, Builders.Ev("Praise", Builders.Fx(EventEffectKind.Reputation, 5)));
        Assert.Equal(8, hold.Reputation);
        Assert.Contains(up.Lines, l => l.Contains("Reputation +5 (now 8)"));

        var down = Apply(hold, Builders.Ev("Scandal", Builders.Fx(EventEffectKind.Reputation, -20)));
        Assert.Equal(0, hold.Reputation);
        Assert.Contains(down.Lines, l => l.Contains("Reputation -20 (now 0)"));
    }

    // ---- Resources ----

    [Fact]
    public void Resource_GainAndLoss()
    {
        var hold = Builders.NewHold(); // food 200

        var gain = Apply(hold, Builders.Ev("Harvest", Builders.Fx(EventEffectKind.Resource, 10, resource: ResourceType.Food)));
        Assert.Equal(210, Builders.Amount(hold, ResourceType.Food));
        Assert.Contains(gain.Lines, l => l == "Food +10.");

        var loss = Apply(hold, Builders.Ev("Spoilage", Builders.Fx(EventEffectKind.Resource, -20, resource: ResourceType.Food)));
        Assert.Equal(190, Builders.Amount(hold, ResourceType.Food));
        Assert.Contains(loss.Lines, l => l == "Food -20.");
    }

    [Fact]
    public void Resource_LossCanEmptyStore_AndReportsWhenAlreadyGone()
    {
        var hold = Builders.NewHold(food: 0);

        var gone = Apply(hold, Builders.Ev("Fire", Builders.Fx(EventEffectKind.Resource, -20, resource: ResourceType.Food)));
        Assert.Equal(0, Builders.Amount(hold, ResourceType.Food));
        Assert.Contains(gone.Lines, l => l == "Food was already gone.");

        var partial = Apply(hold, Builders.Ev("Windfall", Builders.Fx(EventEffectKind.Resource, 30, resource: ResourceType.Food)));
        Assert.Equal(30, Builders.Amount(hold, ResourceType.Food));
    }

    [Fact]
    public void Resource_GoldKeepsTreasuryInStep()
    {
        var hold = Builders.NewHold(gold: 100);

        Apply(hold, Builders.Ev("Gift", Builders.Fx(EventEffectKind.Resource, 50, resource: ResourceType.Gold)));
        Assert.Equal(150, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(150, hold.Treasury);
    }

    [Fact]
    public void UnaffordableMixedBatch_SkippedEntirely()
    {
        var hold = Builders.NewHold(gold: 100, food: 200);
        var ev = Builders.Ev("Costly feast",
            Builders.Fx(EventEffectKind.Resource, -300, resource: ResourceType.Gold),
            Builders.Fx(EventEffectKind.Resource, 10, resource: ResourceType.Food));

        var result = Apply(hold, ev);

        Assert.Contains(result.Lines, l => l == "The hold cannot pay.");
        Assert.Equal(100, Builders.Amount(hold, ResourceType.Gold));
        Assert.Equal(200, Builders.Amount(hold, ResourceType.Food)); // food gain skipped too
    }

    [Fact]
    public void LossesOnlyBatch_AppliesEvenWhenShort()
    {
        // A fire should spoil what it can instead of refusing to run at all.
        var hold = Builders.NewHold(gold: 100, food: 50);
        var ev = Builders.Ev("Fire",
            Builders.Fx(EventEffectKind.Morale, -5),
            Builders.Fx(EventEffectKind.Resource, -300, resource: ResourceType.Food));

        var result = Apply(hold, ev);

        Assert.Equal(0, Builders.Amount(hold, ResourceType.Food));
        Assert.Equal(45, hold.CurrentMorale);
        Assert.DoesNotContain(result.Lines, l => l == "The hold cannot pay.");
    }

    // ---- Damage ----

    [Fact]
    public void Damage_HitsAStandingBuilding()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(buildings: new[] { farm });

        // Typed damage is deterministic; untyped damage could pick the Keep too.
        var result = Apply(hold, Builders.Ev("Storm", Builders.Fx(EventEffectKind.Damage, 30, text: "Farm")));

        Assert.Equal(70, farm.Condition);
        Assert.Equal(BuildingStatus.Complete, farm.ConstructionStatus); // still working at 70
        Assert.Contains(result.Lines, l => l.Contains("Farm takes 30 damage (condition 70)"));
        Assert.Single(result.Mentions.Buildings);
    }

    [Fact]
    public void Damage_Untyped_PicksAnyStandingBuilding()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(buildings: new[] { farm });

        var result = Apply(hold, Builders.Ev("Storm", Builders.Fx(EventEffectKind.Damage, 30)));

        var hit = Assert.Single(result.Mentions.Buildings);
        Assert.Equal(70, hold.Buildings.Single(b => b.Id == hit.Id).Condition);
    }

    [Fact]
    public void Damage_Below50_OutOfService_AndAbandonsProject()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("Worker");
        var hold = Builders.NewHold(npcs: new[] { worker }, buildings: new[] { farm });
        farm.CurrentProject = new Project
        {
            Name = "Harvest Festival",
            TimeRemaining = 2,
            AssignedWorkers = new List<string> { worker.Id }
        };

        var result = Apply(hold, Builders.Ev("Collapse", Builders.Fx(EventEffectKind.Damage, 60, text: "Farm")));

        Assert.Equal(40, farm.Condition);
        Assert.Equal(BuildingStatus.Damaged, farm.ConstructionStatus);
        Assert.Null(farm.CurrentProject);
        Assert.Contains(result.Lines, l =>
            l.Contains("out of service until repaired") && l.Contains("Harvest Festival there is abandoned"));
    }

    [Fact]
    public void Damage_NeverHitsTheSameBuildingTwice()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var smithy = Builders.CompleteBuilding("Smithy");
        var hold = Builders.NewHold(buildings: new[] { farm, smithy });

        var result = Apply(hold, Builders.Ev("Quake",
            new EventEffect { Kind = EventEffectKind.Damage, Amount = 10, Count = 2 }));

        Assert.Equal(2, result.Mentions.Buildings.Count);
        Assert.NotEqual(result.Mentions.Buildings[0].Id, result.Mentions.Buildings[1].Id);
    }

    [Fact]
    public void Damage_TypedTarget_AndNoQualifyingBuilding()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(buildings: new[] { farm });

        var result = Apply(hold, Builders.Ev("Sabotage",
            Builders.Fx(EventEffectKind.Damage, 10, text: "Watchtower")));

        Assert.Equal(100, farm.Condition); // farm untouched
        Assert.Contains(result.Lines, l => l.Contains("No standing Watchtower was there to take the damage"));
    }

    // ---- Casualties ----

    [Fact]
    public void Casualties_DeathChance100_Kills()
    {
        var victim = Builders.Peasant("Victim");
        var hold = Builders.NewHold(npcs: new[] { victim });
        hold.NPCs.RemoveAll(n => n.Id != victim.Id); // victim is the only one in the pool
        var ev = Builders.Ev("Disaster", new EventEffect
        {
            Kind = EventEffectKind.Casualties,
            Casualties = new CasualtySpec { Count = 1, DeathChance = 100 }
        });

        var result = Apply(hold, ev);

        Assert.False(victim.IsAlive);
        Assert.DoesNotContain(hold.NPCs, n => n.Id == victim.Id); // the dead leave the roster
        Assert.Contains(result.Lines, l => l == "Victim is killed.");
    }

    [Fact]
    public void Casualties_GuardsAndMilitiaPool_OnlyHitsThatGroup()
    {
        var militia = Builders.Npc(NPCType.Militia, "Guard");
        var peasant = Builders.Peasant("Peasant");
        var hold = Builders.NewHold(npcs: new[] { militia, peasant });
        var ev = Builders.Ev("Raid", new EventEffect
        {
            Kind = EventEffectKind.Casualties,
            Casualties = new CasualtySpec { Count = 1, Pool = CasualtyPool.GuardsAndMilitia, GraveChance = 100 }
        });

        var result = Apply(hold, ev);

        Assert.Contains(militia.States, s => s.Type == NPCStateType.GravelyInjured);
        Assert.Empty(peasant.States);
        Assert.Contains(result.Lines, l => l == "Guard is gravely injured.");
    }

    [Fact]
    public void Casualties_HeroesAreExcluded()
    {
        var hero = Builders.Peasant("Hero");
        hero.Hero = true;
        var hold = Builders.NewHold(npcs: new[] { hero });
        hold.NPCs.RemoveAll(n => n.Id != hero.Id); // the hero is the only living person
        var ev = Builders.Ev("Disaster", new EventEffect
        {
            Kind = EventEffectKind.Casualties,
            Casualties = new CasualtySpec { Count = 1, DeathChance = 100 }
        });

        var result = Apply(hold, ev);

        Assert.True(hero.IsAlive);
        Assert.Contains(result.Lines, l => l == "No one in that group was there to be hurt.");
    }

    [Fact]
    public void Casualties_LightChance100_LightlyInjures()
    {
        var victim = Builders.Peasant("Victim");
        var hold = Builders.NewHold(npcs: new[] { victim });
        hold.NPCs.RemoveAll(n => n.Id != victim.Id);
        var ev = Builders.Ev("Fall", new EventEffect
        {
            Kind = EventEffectKind.Casualties,
            Casualties = new CasualtySpec { Count = 1, LightChance = 100 }
        });

        Apply(hold, ev);

        Assert.Contains(victim.States, s => s.Type == NPCStateType.LightlyInjured);
    }

    [Fact]
    public void Casualties_OnlyFromDamagedBuildings()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var smithy = Builders.CompleteBuilding("Smithy");
        var onFarm = Builders.Peasant("Farmer");
        var onSmithy = Builders.Peasant("Smith");
        var hold = Builders.NewHold(npcs: new[] { onFarm, onSmithy }, buildings: new[] { farm, smithy });
        Builders.Assign(farm, onFarm);
        Builders.Assign(smithy, onSmithy);

        var ev = Builders.Ev("Collapse",
            Builders.Fx(EventEffectKind.Damage, 60, text: "Farm"),
            new EventEffect
            {
                Kind = EventEffectKind.Casualties,
                Casualties = new CasualtySpec { Count = 1, LightChance = 100, OnlyFromDamagedBuildings = true }
            });

        Apply(hold, ev);

        Assert.Contains(onFarm.States, s => s.Type == NPCStateType.LightlyInjured);
        Assert.Empty(onSmithy.States);
    }

    // ---- Heal ----

    [Fact]
    public void Heal_ClearsGraveAndLightWounds()
    {
        var hurt = Builders.Peasant("Hurt");
        hurt.AddHealthState(NPCStateType.GravelyInjured);
        hurt.AddHealthState(NPCStateType.LightlyInjured);
        var hold = Builders.NewHold(npcs: new[] { hurt });
        var ev = Builders.Ev("Healer", new EventEffect { Kind = EventEffectKind.Heal, Amount = 1 });

        var result = Apply(hold, ev);

        Assert.DoesNotContain(hurt.States, s => s.Type is NPCStateType.GravelyInjured or NPCStateType.LightlyInjured);
        Assert.Contains(result.Lines, l => l.Contains("Healed Hurt"));
    }

    [Fact]
    public void Heal_NamedTarget_AndMissingTarget()
    {
        var hurt = Builders.Peasant("Hurt");
        hurt.AddHealthState(NPCStateType.LightlyInjured);
        var hold = Builders.NewHold(npcs: new[] { hurt });
        var ev = Builders.Ev("Healer", new EventEffect
        {
            Kind = EventEffectKind.Heal,
            Amount = 2,
            Targets = new List<string> { hurt.Id, "missing-id" }
        });

        var result = Apply(hold, ev);

        // Heal joins its outcomes into a single line.
        var line = Assert.Single(result.Lines);
        Assert.Contains("Healed Hurt", line);
        Assert.Contains("The chosen person is no longer in the hold.", line);
    }

    [Fact]
    public void Heal_TargetNotHurt_AndNobodyToHeal()
    {
        var well = Builders.Peasant("Well");
        var hold = Builders.NewHold(npcs: new[] { well });

        var named = Apply(hold, Builders.Ev("Healer", new EventEffect
        {
            Kind = EventEffectKind.Heal,
            Amount = 1,
            Targets = new List<string> { well.Id }
        }));
        Assert.Contains(named.Lines, l => l == "Well did not need healing.");

        var random = Apply(hold, Builders.Ev("Healer2", new EventEffect
        {
            Kind = EventEffectKind.Heal,
            Amount = 1
        }));
        Assert.Contains(random.Lines, l => l == "There was no one to heal.");
    }

    [Fact]
    public void Heal_RestoresHeroHitPoints()
    {
        var hero = Builders.Peasant("Hero");
        hero.Hero = true;
        hero.MaxHitPoints = 30;
        hero.HitPoints = 12;
        var hold = Builders.NewHold(npcs: new[] { hero });

        var result = Apply(hold, Builders.Ev("Healer", new EventEffect { Kind = EventEffectKind.Heal, Amount = 1 }));

        Assert.Equal(30, hero.HitPoints);
        Assert.Contains(result.Lines, l => l.Contains("hit points"));
    }

    // ---- Offer ----

    [Fact]
    public void Offer_BoughtWhenAffordable()
    {
        var hold = Builders.NewHold(gold: 100, food: 200);
        var ev = Builders.Ev("Trader", new EventEffect
        {
            Kind = EventEffectKind.Offer,
            Offer = new GoodsOffer { ResourceType = ResourceType.Food, Amount = 10, GoldCost = 30 }
        });

        var result = Apply(hold, ev);

        Assert.Equal(210, Builders.Amount(hold, ResourceType.Food));
        Assert.Equal(70, hold.Treasury);
        Assert.Contains(result.Lines, l => l == "Bought 10 Food for 30 gold.");
    }

    [Fact]
    public void Offer_RefusedWhenTooDear_AndNeverForGold()
    {
        var hold = Builders.NewHold(gold: 20, food: 200);
        var dear = Builders.Ev("Trader", new EventEffect
        {
            Kind = EventEffectKind.Offer,
            Offer = new GoodsOffer { ResourceType = ResourceType.Food, Amount = 10, GoldCost = 30 }
        });
        var result = Apply(hold, dear);
        Assert.Equal(20, hold.Treasury);
        Assert.Contains(result.Lines, l => l.Contains("cannot be paid"));

        var goldOffer = Builders.Ev("Banker", new EventEffect
        {
            Kind = EventEffectKind.Offer,
            Offer = new GoodsOffer { ResourceType = ResourceType.Gold, Amount = 10, GoldCost = 5 }
        });
        var refused = Apply(hold, goldOffer);
        Assert.Contains(refused.Lines, l => l == "The goods could not be bought.");
    }

    // ---- Open route ----

    [Fact]
    public void OpenRoute_OpensAndChargesFee()
    {
        var hold = Builders.NewHold(gold: 100);
        var ev = Builders.Ev("Envoy", new EventEffect
        {
            Kind = EventEffectKind.OpenRoute,
            Text = "millcreek",
            Extra = 15
        });

        var result = Apply(hold, ev);

        Assert.True(TradeService.HasOpenRouteTo(hold, "millcreek"));
        Assert.Equal(85, hold.Treasury);
        Assert.Contains(result.Lines, l => l == "Paid 15 gold.");
        Assert.Contains(result.Lines, l => l == "A trade route to Millcreek is open.");
    }

    [Fact]
    public void OpenRoute_AlreadyOpen_RepTooLow_NoSettlement()
    {
        var hold = Builders.NewHold(gold: 100);
        var millcreek = TradeDestinationService.GetInstance().GetById("millcreek")!;
        hold.TradeRoutes.Add(TradeService.CreateRoute(millcreek, ProjectResultTier.Success,
            hold.CurrentWeek, hold.YearsSinceFoundation));

        var again = Apply(hold, Builders.Ev("Envoy", new EventEffect
            { Kind = EventEffectKind.OpenRoute, Text = "millcreek" }));
        Assert.Contains(again.Lines, l => l == "A route to Millcreek is already open.");

        var blocked = Apply(hold, Builders.Ev("Envoy2", new EventEffect
            { Kind = EventEffectKind.OpenRoute, Text = "calderis" }));
        Assert.Contains(blocked.Lines, l =>
            l == "Calderis will not deal with the hold yet (reputation 15 required).");

        var missing = Apply(hold, Builders.Ev("Envoy3", new EventEffect
            { Kind = EventEffectKind.OpenRoute, Text = "nowhere" }));
        Assert.Contains(missing.Lines, l => l == "No settlement is ready to open a route.");
    }

    [Fact]
    public void OpenRoute_Star_PicksFirstAvailable()
    {
        var hold = Builders.NewHold(gold: 100);
        var result = Apply(hold, Builders.Ev("Envoy", new EventEffect
            { Kind = EventEffectKind.OpenRoute, Text = "*" }));

        // millcreek is the only destination the hold's reputation allows.
        Assert.True(TradeService.HasOpenRouteTo(hold, "millcreek"));
        Assert.Contains(result.Lines, l => l == "A trade route to Millcreek is open.");
    }

    [Fact]
    public void OpenRoute_FeeUnaffordable()
    {
        var hold = Builders.NewHold(gold: 10);
        var result = Apply(hold, Builders.Ev("Envoy", new EventEffect
            { Kind = EventEffectKind.OpenRoute, Text = "millcreek", Extra = 50 }));

        Assert.False(TradeService.HasOpenRouteTo(hold, "millcreek"));
        Assert.Contains(result.Lines, l =>
            l == "The route to Millcreek asks 50 gold, which the hold cannot pay.");
    }

    // ---- Waive place / open picked place ----

    [Fact]
    public void WaivePlace_NamedSettlementBecomesTradable()
    {
        var hold = Builders.NewHold();
        var calderis = TradeDestinationService.GetInstance().GetById("calderis");

        var noPlace = Apply(hold, Builders.Ev("Pardon",
            new EventEffect { Kind = EventEffectKind.WaivePlace }));
        Assert.Contains(noPlace.Lines, l => l == "No settlement was named, so the offer changes nothing.");

        var result = EventResolver.Apply(Builders.Game, hold,
            Builders.Ev("Pardon", new EventEffect { Kind = EventEffectKind.WaivePlace }),
            choice: null, place: calderis);

        Assert.Contains(hold.WaivedDestinationIds, id => id == "calderis");
        Assert.Contains(result.Lines, l => l == "Calderis will deal with the hold.");
        Assert.False(TradeService.ReputationBlocks(hold, calderis));
    }

    [Fact]
    public void OpenNamedPlace_OpensRouteToPickedSettlement()
    {
        var hold = Builders.NewHold(gold: 100);
        var millcreek = TradeDestinationService.GetInstance().GetById("millcreek");

        var result = EventResolver.Apply(Builders.Game, hold,
            Builders.Ev("Envoy", new EventEffect { Kind = EventEffectKind.OpenNamedPlace }),
            choice: null, place: millcreek);

        Assert.True(TradeService.HasOpenRouteTo(hold, "millcreek"));
        Assert.Contains(result.Lines, l => l == "A trade route to Millcreek is open.");
    }

    // ---- Arrivals ----

    [Fact]
    public void Arrivals_FixedCountAndType()
    {
        var hold = Builders.NewHold();
        int before = hold.NPCs.Count;
        var ev = Builders.Ev("Refugees", new EventEffect
        {
            Kind = EventEffectKind.Arrivals,
            Arrivals = new ArrivalSpec
            {
                MinCount = 2,
                MaxCount = 2,
                FixedType = "Militia",
                TrainedChancePercent = 0,
                SkillBumpChancePercent = 0
            }
        });

        var result = Apply(hold, ev);

        Assert.Equal(before + 2, hold.NPCs.Count);
        Assert.Equal(2, hold.NPCs.Count(n => n.Type == NPCType.Militia));
        Assert.Contains(result.Lines, l => l.StartsWith("Arrived: ") && l.Contains("(Militia)"));
        Assert.Equal(2, result.JoinedNames.Count);
    }

    [Fact]
    public void Arrivals_LeaderTitleLevelAndSkillFloor()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Sage", new EventEffect
        {
            Kind = EventEffectKind.Arrivals,
            Arrivals = new ArrivalSpec
            {
                MinCount = 1,
                MaxCount = 1,
                TrainedChancePercent = 0,
                Leader = new ArrivalSpec
                {
                    FixedType = "Scholar",
                    Title = "Court Sage",
                    LevelMin = 5,
                    LevelMax = 5,
                    SkillName = "Lore",
                    SkillLevel = 9 // clamped to 5
                }
            }
        });

        Apply(hold, ev);
        var sage = hold.NPCs.Single(n => n.Title == "Court Sage");

        Assert.Equal(NPCType.Scholar, sage.Type);
        Assert.Equal(5, sage.Level);
        Assert.Equal(5, sage.Skills.Single(s => s.Name == "Lore").Level);
    }

    [Fact]
    public void Arrivals_SpellcasterOptions()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Mage", new EventEffect
        {
            Kind = EventEffectKind.Arrivals,
            Arrivals = new ArrivalSpec
            {
                MinCount = 1,
                MaxCount = 1,
                FixedType = "Scholar",
                SpellcasterChancePercent = 100,
                SpellSkill = "Arcana",
                SpellSkillLevel = 3,
                CasterLevel = 7
            }
        });

        Apply(hold, ev);
        var mage = hold.NPCs.Single(n => n.Type == NPCType.Scholar);

        Assert.True(mage.Spellcaster);
        Assert.True(mage.Level >= 7);
        Assert.Equal(3, mage.Skills.Single(s => s.Name == "Arcana").Level);
    }

    [Fact]
    public void Arrivals_LeavesAndStartsAnotherEvent()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Penitent", new EventEffect
        {
            Kind = EventEffectKind.Arrivals,
            Arrivals = new ArrivalSpec
            {
                MinCount = 1,
                MaxCount = 1,
                FixedType = "Peasant",
                SpellcasterChancePercent = 0,
                LeaveIfNotCasterChancePercent = 100,
                LeaveEventId = "investigate-penitent",
                LeaveLinkText = "the penitent who was given a place"
            }
        });
        int before = hold.NPCs.Count;

        var result = Apply(hold, ev);

        Assert.Equal(before, hold.NPCs.Count); // nobody stayed
        var linked = Assert.Single(result.LeaveEvents);
        Assert.Equal("investigate-penitent", linked.EventId);
        Assert.Equal("the penitent who was given a place", linked.LinkText);
        Assert.Contains(result.Lines, l => l == "The newcomer is gone by morning.");
    }

    // ---- Tags ----

    [Fact]
    public void AddTag_AndRemoveTag()
    {
        var hold = Builders.NewHold();

        var marked = Apply(hold, Builders.Ev("Omen", Builders.Fx(EventEffectKind.AddTag, text: "Cursed Ground")));
        Assert.Contains(hold.StoryTags, t => t == "cursed ground" || t == "Cursed Ground");
        Assert.Contains(marked.Lines, l => l.StartsWith("Marked: "));

        var again = Apply(hold, Builders.Ev("Omen2", Builders.Fx(EventEffectKind.AddTag, text: "  CURSED   GROUND ")));
        Assert.Equal(1, hold.StoryTags.Count(t => t.Equals("cursed ground", System.StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(again.Lines, l => l.StartsWith("Marked: ")); // already marked

        var removed = Apply(hold, Builders.Ev("Cleanse", Builders.Fx(EventEffectKind.RemoveTag, text: "cursed ground")));
        Assert.Empty(hold.StoryTags);
        Assert.Contains(removed.Lines, l => l.StartsWith("Mark removed: "));
    }

    // ---- Perception / weekly resources stored on the running event ----

    [Fact]
    public void Perception_StoredOnResolution()
    {
        var hold = Builders.NewHold();
        var result = Apply(hold, Builders.Ev("Fog", Builders.Fx(EventEffectKind.Perception, -3)));

        Assert.Equal(-3, result.PerceptionModifier);
    }

    [Fact]
    public void Choice_WeeklyMorale_FoldsOntoRunningEvent()
    {
        var hold = Builders.NewHold();
        hold.ActiveEvents.Add(new ActiveStrongholdEvent
        {
            TemplateId = "test-fog",
            Name = "Fog",
            UntilRemoved = true
        });

        var choice = new EventChoice
        {
            Id = "c1",
            Label = "Hold fast",
            Listed = true,
            EffectRows = new List<EventEffect>
            {
                new EventEffect { Kind = EventEffectKind.WeeklyMorale, Amount = -2 },
                new EventEffect { Kind = EventEffectKind.Perception, Amount = -4 }
            }
        };
        var ev = Builders.Ev("Fog");
        ev.Id = "test-fog";

        var result = Apply(hold, ev, choice);
        var active = hold.ActiveEvents.Single(e => e.TemplateId == "test-fog");

        Assert.Equal(-2, active.WeeklyMorale);
        Assert.Equal(-4, active.PerceptionModifier);
        Assert.Contains(result.Lines, l => l == "Morale -2 each week this runs.");
        Assert.Contains(result.Lines, l => l == "Perception -4 while this lasts.");
    }

    // ---- Sickness ----

    [Fact]
    public void Sickness_InfectsAndSkipsHeroesAndAlreadySick()
    {
        var hero = Builders.Peasant("Hero");
        hero.Hero = true;
        var alreadySick = Builders.Peasant("Sick");
        alreadySick.AddHealthState(NPCStateType.Sick);
        var a = Builders.Peasant("A");
        var b = Builders.Peasant("B");
        var hold = Builders.NewHold(npcs: new[] { hero, alreadySick, a, b });
        var ev = Builders.Ev("Fever", new EventEffect { Kind = EventEffectKind.Sickness, Extra = 5 });

        var result = Apply(hold, ev);

        Assert.DoesNotContain(hero.States, s => s.Type == NPCStateType.Sick);
        Assert.Equal(1, alreadySick.States.Count(s => s.Type == NPCStateType.Sick)); // not doubled
        Assert.Contains(a.States, s => s.Type == NPCStateType.Sick);
        Assert.Contains(b.States, s => s.Type == NPCStateType.Sick);
        Assert.Contains(result.Lines, l => l.EndsWith("fall ill in the first wave."));
    }

    [Fact]
    public void Sickness_ReportsWhenNobodyNew()
    {
        var hero = Builders.Peasant("Hero");
        hero.Hero = true;
        var hold = Builders.NewHold(npcs: new[] { hero }); // only hero + steward? steward is not hero
        // Remove everyone but the hero so the pool is empty.
        hold.NPCs.RemoveAll(n => !n.Hero);

        var result = Apply(hold, Builders.Ev("Fever", new EventEffect { Kind = EventEffectKind.Sickness, Extra = 2 }));

        Assert.Contains(result.Lines, l => l == "The sickness finds no one new.");
    }

    // ---- Discovery ----

    [Fact]
    public void Discovery_At100Percent_RevealsCrimeMoraleReputationCulprit()
    {
        var hold = Builders.NewHold();
        hold.Reputation = 2;
        var ev = Builders.Ev("Fire", new EventEffect
        {
            Kind = EventEffectKind.Discovery,
            Chance = 100,   // discovery chance
            Chance2 = 100,  // capture chance
            Extra = -4,     // discovered morale
            Extra2 = 3      // discovered reputation
        });

        var result = Apply(hold, ev);

        Assert.Equal(46, hold.CurrentMorale);
        Assert.Equal(5, hold.Reputation);
        Assert.Contains(result.Lines, l => l == "This was no accident. It was sabotage.");
        Assert.Contains(result.Lines, l => l.StartsWith("A culprit was caught: "));
        Assert.False(string.IsNullOrEmpty(result.Mentions.Culprit));
    }

    [Fact]
    public void Discovery_AtZero_NothingHappens()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Fire", new EventEffect
        {
            Kind = EventEffectKind.Discovery,
            Chance = 0,
            Chance2 = 100,
            Extra = -4,
            Extra2 = 3
        });

        var result = Apply(hold, ev);

        Assert.Empty(result.Lines);
        Assert.Equal(50, hold.CurrentMorale);
    }

    [Fact]
    public void Discovery_ForcedCulprit_AndLinkText()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Fire", new EventEffect
        {
            Kind = EventEffectKind.Discovery,
            Chance = 100
        });

        var result = EventResolver.Apply(Builders.Game, hold, ev, choice: null,
            forcedCulprit: "The Miller", linkText: "the feud with the miller");

        Assert.Contains(result.Lines, l => l == "The trail leads to The Miller.");
        Assert.Contains(result.Lines, l => l == "This is tied to the feud with the miller.");
    }

    // ---- Same kind twice ----

    [Fact]
    public void SameKindTwice_LastWins_ForSingularKinds()
    {
        var hold = Builders.NewHold();

        Apply(hold, Builders.Ev("Mixed",
            Builders.Fx(EventEffectKind.Morale, 5),
            Builders.Fx(EventEffectKind.Morale, -3)));

        Assert.Equal(47, hold.CurrentMorale); // -3 replaced +5, did not add to +2
    }

    [Fact]
    public void ResourcesAndTags_DoAddUp()
    {
        var hold = Builders.NewHold(food: 100);

        Apply(hold, Builders.Ev("Mixed",
            Builders.Fx(EventEffectKind.Resource, 10, resource: ResourceType.Food),
            Builders.Fx(EventEffectKind.Resource, 5, resource: ResourceType.Food),
            Builders.Fx(EventEffectKind.AddTag, text: "first"),
            Builders.Fx(EventEffectKind.AddTag, text: "second")));

        Assert.Equal(115, Builders.Amount(hold, ResourceType.Food));
        Assert.Equal(2, hold.StoryTags.Count);
    }

    // ---- Progress / FollowUp / Journal / Comment / TableRoll ----

    [Fact]
    public void Progress_LastRowWins()
    {
        var hold = Builders.NewHold();
        var result = Apply(hold, Builders.Ev("Choice",
            Builders.Fx(EventEffectKind.Progress, 2),
            Builders.Fx(EventEffectKind.Progress, 4)));

        Assert.True(result.HasProgress);
        Assert.Equal(4, result.Progress);
    }

    [Fact]
    public void FollowUp_QueuedOnResolution()
    {
        var hold = Builders.NewHold();
        var result = Apply(hold, Builders.Ev("Fire", new EventEffect
        {
            Kind = EventEffectKind.FollowUp,
            Text = "investigate-fire",
            Chance = 100
        }));

        var up = Assert.Single(result.FollowUps);
        Assert.Equal("investigate-fire", up.EventId);
        Assert.Equal(100, up.ChancePercent);
    }

    [Fact]
    public void Journal_AddsItsText_CommentDoesNothing()
    {
        var hold = Builders.NewHold();
        var result = Apply(hold, Builders.Ev("Note",
            new EventEffect { Kind = EventEffectKind.Comment, Text = "editor note only" },
            new EventEffect { Kind = EventEffectKind.Journal, Text = "The fire is out." }));

        Assert.DoesNotContain(result.Lines, l => l.Contains("editor note only"));
        Assert.Contains(result.Lines, l => l == "The fire is out.");
    }

    [Fact]
    public void TableRoll_StopsThenContinues_WithOutcomeEffects()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Gate",
            new EventEffect { Kind = EventEffectKind.Journal, Text = "Before the roll." },
            new EventEffect
            {
                Kind = EventEffectKind.TableRoll,
                Roll = new TableRollSpec
                {
                    Name = "Hold the gate",
                    Die = TableDie.D20,
                    DC = 5, // unattended face 10 always passes
                    SuccessEffects = new List<EventEffect>
                    {
                        new EventEffect { Kind = EventEffectKind.Journal, Text = "The gate holds." }
                    },
                    FailureEffects = new List<EventEffect>
                    {
                        new EventEffect { Kind = EventEffectKind.Journal, Text = "The gate fails." }
                    }
                }
            },
            new EventEffect { Kind = EventEffectKind.Journal, Text = "After the roll." });

        var result = Apply(hold, ev);

        Assert.Contains(result.Lines, l => l == "Before the roll.");
        Assert.Contains(result.Lines, l => l.Contains("Hold the gate"));
        Assert.Contains(result.Lines, l => l == "The gate holds.");
        Assert.DoesNotContain(result.Lines, l => l == "The gate fails.");
        Assert.Contains(result.Lines, l => l == "After the roll.");
        var roll = Assert.Single(result.Mentions.TableRolls!);
        Assert.True(roll.Success);
    }
}
