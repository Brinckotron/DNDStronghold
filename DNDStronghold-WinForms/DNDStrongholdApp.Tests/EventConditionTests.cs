using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class EventConditionTests
{
    private static EventCondition Cond(
        EventConditionKind kind,
        int amount = 0,
        string text = "",
        int min = -1,
        int max = -1,
        ConditionCompare compare = ConditionCompare.Range,
        ConditionLink link = ConditionLink.And) => new()
    {
        Kind = kind,
        Amount = amount,
        Text = text,
        Min = min,
        Max = max,
        Compare = compare,
        Link = link
    };

    private static bool Pass(Stronghold hold, params EventCondition[] rows) =>
        EventService.ConditionsPass(hold, rows.ToList(), check: null, progress: null);

    // ---- Individual kinds ----

    [Fact]
    public void Season_MatchesCurrentSeason()
    {
        var hold = Builders.NewHold();
        hold.CurrentSeason = Season.Summer;

        Assert.True(Pass(hold, new EventCondition
        {
            Kind = EventConditionKind.Season,
            Seasons = new List<Season> { Season.Summer }
        }));
        Assert.False(Pass(hold, new EventCondition
        {
            Kind = EventConditionKind.Season,
            Seasons = new List<Season> { Season.Winter }
        }));
    }

    [Fact]
    public void Morale_RangeMinMax()
    {
        var hold = Builders.NewHold(); // morale 50

        Assert.True(Pass(hold, Cond(EventConditionKind.Morale, min: 40, max: 60)));
        Assert.False(Pass(hold, Cond(EventConditionKind.Morale, min: 51)));
        Assert.False(Pass(hold, Cond(EventConditionKind.Morale, max: 49)));
    }

    [Fact]
    public void Starving_AtLeastCount()
    {
        var starving = Builders.Peasant("Starving");
        starving.HungerState = HungerStatus.Starving;
        var hold = Builders.NewHold(npcs: new[] { starving });

        Assert.True(Pass(hold, Cond(EventConditionKind.Starving, amount: 1)));
        Assert.False(Pass(hold, Cond(EventConditionKind.Starving, amount: 2)));
    }

    [Fact]
    public void Reputation_Range()
    {
        var hold = Builders.NewHold();
        hold.Reputation = 10;

        Assert.True(Pass(hold, Cond(EventConditionKind.Reputation, min: 5, max: 15)));
        Assert.False(Pass(hold, Cond(EventConditionKind.Reputation, min: 11)));
    }

    [Fact]
    public void Population_CountsLiving()
    {
        var dead = Builders.Peasant("Dead");
        dead.IsAlive = false;
        var hold = Builders.NewHold(npcs: new[] { Builders.Peasant("Alive"), dead });

        Assert.True(Pass(hold, Cond(EventConditionKind.Population, min: 2, max: 2))); // steward + alive
        Assert.False(Pass(hold, Cond(EventConditionKind.Population, min: 3)));
    }

    [Fact]
    public void Week_AtLeast()
    {
        var hold = Builders.NewHold();
        hold.CurrentWeek = 5;

        Assert.True(Pass(hold, Cond(EventConditionKind.Week, amount: 5)));
        Assert.False(Pass(hold, Cond(EventConditionKind.Week, amount: 6)));
    }

    [Fact]
    public void Bankrupt_OneMeansBankrupt_TwoMeansSolvent()
    {
        var hold = Builders.NewHold();
        hold.IsBankrupt = true;

        Assert.True(Pass(hold, Cond(EventConditionKind.Bankrupt, amount: 1)));
        Assert.False(Pass(hold, Cond(EventConditionKind.Bankrupt, amount: 2)));
    }

    [Fact]
    public void Building_StandingIncludesDamagedRepairingUpgrading()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(buildings: new[] { farm });

        Assert.True(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Building, text: "Farm")));

        farm.ConstructionStatus = BuildingStatus.Damaged;
        Assert.True(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Building, text: "Farm")));

        farm.ConstructionStatus = BuildingStatus.Repairing;
        Assert.True(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Building, text: "Farm")));

        farm.ConstructionStatus = BuildingStatus.UnderConstruction;
        Assert.False(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Building, text: "Farm")));
    }

    [Fact]
    public void BuildingReady_OnlyCompleteOrDamaged()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(buildings: new[] { farm });

        Assert.True(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.BuildingReady, text: "Farm")));

        farm.ConstructionStatus = BuildingStatus.Repairing;
        Assert.False(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.BuildingReady, text: "Farm")));
    }

    [Fact]
    public void Building_LevelGate()
    {
        var keep = Builders.CompleteBuilding("Barracks", level: 2);
        var hold = Builders.NewHold(buildings: new[] { keep });

        Assert.True(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Building, text: "Barracks", amount: 2)));
        Assert.False(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Building, text: "Barracks", amount: 3)));
    }

    [Fact]
    public void People_ByType()
    {
        var militia = Builders.Npc(NPCType.Militia, "G");
        var hold = Builders.NewHold(npcs: new[] { militia, Builders.Peasant("P") });

        Assert.True(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.People, text: "Militia", amount: 1)));
        Assert.False(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.People, text: "Militia", amount: 2)));
    }

    [Fact]
    public void People_BySkillLevelAndTrait()
    {
        var guard = Builders.Npc(NPCType.Militia, "G", ("Combat", 3));
        Builders.WithTraits(guard, NPCTraitType.Hardy);
        var hold = Builders.NewHold(npcs: new[] { guard });

        Assert.True(EventService.ConditionHolds(hold, new EventCondition
        {
            Kind = EventConditionKind.People,
            Text = "Militia",
            Skill = "Combat",
            SkillLevel = 2
        }));
        Assert.False(EventService.ConditionHolds(hold, new EventCondition
        {
            Kind = EventConditionKind.People,
            Text = "Militia",
            Skill = "Combat",
            SkillLevel = 5
        }));
        Assert.True(EventService.ConditionHolds(hold, new EventCondition
        {
            Kind = EventConditionKind.People,
            Trait = "Hardy"
        }));
        Assert.False(EventService.ConditionHolds(hold, new EventCondition
        {
            Kind = EventConditionKind.People,
            Trait = "Charismatic"
        }));
    }

    [Fact]
    public void People_ByHealth_IncludingDead()
    {
        var hurt = Builders.Peasant("Hurt");
        hurt.AddHealthState(NPCStateType.Sick);
        var dead = Builders.Peasant("Dead");
        dead.IsAlive = false;
        var hold = Builders.NewHold(npcs: new[] { hurt, dead, Builders.Peasant("Well") });

        Assert.Equal(1, CountPeople(hold, new EventCondition { Kind = EventConditionKind.People, Health = PersonHealth.Sick }));
        Assert.Equal(1, CountPeople(hold, new EventCondition { Kind = EventConditionKind.People, Health = PersonHealth.Dead }));
        // The dead are not counted when the row does not ask for them.
        Assert.Equal(3, CountPeople(hold, new EventCondition { Kind = EventConditionKind.People })); // steward + 2 living
    }

    private static int CountPeople(Stronghold hold, EventCondition row)
    {
        row.Kind = EventConditionKind.People;
        // Count via a compare-everything probe: People >= N binary probe is clumsy; use the
        // row directly through ConditionsPass with a LessOrEqual/GreaterOrEqual pair.
        int count = 0;
        for (int n = 0; n <= 20; n++)
        {
            var probe = row.Copy();
            probe.Compare = ConditionCompare.Equal;
            probe.Amount = n;
            if (EventService.ConditionsPass(hold, new List<EventCondition> { probe }, null, null))
            {
                count = n;
                break;
            }
        }
        return count;
    }

    [Fact]
    public void People_ByWhere()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("Worker");
        var away = Builders.Peasant("Away");
        away.Assignment = new NPCAssignment { Type = AssignmentType.Mission };
        var hold = Builders.NewHold(npcs: new[] { worker, away }, buildings: new[] { farm });
        Builders.Assign(farm, worker);

        Assert.Equal(1, CountPeople(hold, new EventCondition { Where = PersonWhere.Building, Post = "Farm" }));
        Assert.Equal(1, CountPeople(hold, new EventCondition { Where = PersonWhere.Mission }));
        // Worker on Farm + auto-steward on Keep.
        Assert.Equal(2, CountPeople(hold, new EventCondition { Where = PersonWhere.Assigned }));
        // Available: unassigned and healthy -> the peasants' pool, minus away and worker.
        Assert.True(EventService.ConditionsPass(hold, new List<EventCondition>
        {
            new EventCondition
            {
                Kind = EventConditionKind.People,
                Where = PersonWhere.Available,
                Compare = ConditionCompare.Equal,
                Amount = 0
            }
        }, null, null));
    }

    [Fact]
    public void TradeRoutes_OpenOnly()
    {
        var hold = Builders.NewHold();
        hold.TradeRoutes.Add(new TradeRoute { Status = TradeRouteStatus.Open });
        hold.TradeRoutes.Add(new TradeRoute { Status = TradeRouteStatus.Closed });

        Assert.True(Pass(hold, Cond(EventConditionKind.TradeRoutes, min: 1, max: 1)));
    }

    [Fact]
    public void Resource_Range()
    {
        var hold = Builders.NewHold(); // gold 100

        Assert.True(Pass(hold, new EventCondition
        {
            Kind = EventConditionKind.Resource,
            Resource = ResourceType.Gold,
            Min = 50,
            Max = 100
        }));
        Assert.False(Pass(hold, new EventCondition
        {
            Kind = EventConditionKind.Resource,
            Resource = ResourceType.Gold,
            Min = 101
        }));
    }

    [Fact]
    public void RequireTag_AndForbidTag()
    {
        var hold = Builders.NewHold();
        hold.StoryTags = new List<string> { "cursed" };

        Assert.True(Pass(hold, Cond(EventConditionKind.RequireTag, text: "Cursed"))); // case-insensitive
        Assert.False(Pass(hold, Cond(EventConditionKind.RequireTag, text: "blessed")));
        Assert.True(Pass(hold, Cond(EventConditionKind.ForbidTag, text: "blessed")));
        Assert.False(Pass(hold, Cond(EventConditionKind.ForbidTag, text: "cursed")));
    }

    [Fact]
    public void Place_NeedsMatchingSettlement()
    {
        // The fixture catalog has one destination of each kind:
        // millcreek (village, rep 0), hearthwood (town, rep 5),
        // calderis (city, rep 15), morkenain (castle, rep 8).
        var hold = Builders.NewHold(); // reputation 0, no routes

        Assert.True(EventPlaces.HasMatch(hold, SettlementPick.Village));
        Assert.True(EventPlaces.HasMatch(hold, SettlementPick.Town));
        Assert.True(EventPlaces.HasMatch(hold, SettlementPick.City));
        Assert.True(EventPlaces.HasMatch(hold, SettlementPick.Fortress)); // castle counts
        // Towns and cities both want more reputation than we have and no route is open.
        Assert.True(EventPlaces.HasMatch(hold, SettlementPick.LockedTownOrCity));

        Assert.Equal("millcreek", EventPlaces.Pick(hold, SettlementPick.Village)?.Id);
        Assert.Equal("morkenain", EventPlaces.Pick(hold, SettlementPick.Fortress)?.Id);
        Assert.True(Pass(hold, new EventCondition
            { Kind = EventConditionKind.Place, Place = SettlementPick.Village }));
    }

    // ---- Comparisons ----

    [Theory]
    [InlineData(ConditionCompare.Equal, 50, true)]
    [InlineData(ConditionCompare.Equal, 51, false)]
    [InlineData(ConditionCompare.NotEqual, 51, true)]
    [InlineData(ConditionCompare.Greater, 49, true)]
    [InlineData(ConditionCompare.Greater, 50, false)]
    [InlineData(ConditionCompare.GreaterOrEqual, 50, true)]
    [InlineData(ConditionCompare.Less, 51, true)]
    [InlineData(ConditionCompare.LessOrEqual, 50, true)]
    [InlineData(ConditionCompare.Odd, 0, false)]
    [InlineData(ConditionCompare.Even, 0, true)]
    public void Morale_ComparesAgainstAmount(ConditionCompare compare, int amount, bool expected)
    {
        var hold = Builders.NewHold(); // morale 50

        Assert.Equal(expected, Pass(hold,
            Cond(EventConditionKind.Morale, amount: amount, compare: compare)));
    }

    [Fact]
    public void Not_Inverts()
    {
        var hold = Builders.NewHold();
        var row = Cond(EventConditionKind.Morale, min: 0, max: 100);
        row.Invert = true;

        Assert.False(Pass(hold, row));
    }

    // ---- Joins ----

    [Fact]
    public void And_BothMustHold()
    {
        var hold = Builders.NewHold();

        Assert.True(Pass(hold,
            Cond(EventConditionKind.Morale, min: 0, link: ConditionLink.And),
            Cond(EventConditionKind.Population, min: 0, link: ConditionLink.And)));
        Assert.False(Pass(hold,
            Cond(EventConditionKind.Morale, min: 0),
            Cond(EventConditionKind.Morale, min: 60, link: ConditionLink.And)));
    }

    [Fact]
    public void Or_EitherSide()
    {
        var hold = Builders.NewHold();

        Assert.True(Pass(hold,
            Cond(EventConditionKind.Morale, min: 60),
            Cond(EventConditionKind.Morale, min: 0, link: ConditionLink.Or)));
        Assert.False(Pass(hold,
            Cond(EventConditionKind.Morale, min: 60),
            Cond(EventConditionKind.Morale, min: 80, link: ConditionLink.Or)));
    }

    [Fact]
    public void Nand_Nor_Xor()
    {
        var hold = Builders.NewHold();
        var yes = () => Cond(EventConditionKind.Morale, min: 0);
        var no = () => Cond(EventConditionKind.Morale, min: 60);

        Assert.False(Pass(hold, yes(), Cond(EventConditionKind.Morale, min: 0, link: ConditionLink.Nand)));
        Assert.True(Pass(hold, yes(), Cond(EventConditionKind.Morale, min: 60, link: ConditionLink.Nand)));
        Assert.False(Pass(hold, yes(), Cond(EventConditionKind.Morale, min: 0, link: ConditionLink.Nor)));
        Assert.True(Pass(hold, no(), Cond(EventConditionKind.Morale, min: 60, link: ConditionLink.Nor)));
        Assert.True(Pass(hold, yes(), Cond(EventConditionKind.Morale, min: 60, link: ConditionLink.Xor)));
        Assert.False(Pass(hold, yes(), Cond(EventConditionKind.Morale, min: 0, link: ConditionLink.Xor)));
    }

    [Fact]
    public void Parentheses_GroupTheMiddle()
    {
        var hold = Builders.NewHold();
        var rows = new List<EventCondition>
        {
            Cond(EventConditionKind.Morale, min: 60),                          // false
            Cond(EventConditionKind.Morale, min: 0, link: ConditionLink.Nor),  // nor true
            Cond(EventConditionKind.Morale, min: 60, link: ConditionLink.And)  // and false
        };
        // Flat: (false nor true) and false = false and false = false.
        Assert.False(Pass(hold, rows.ToArray()));

        // Grouped: false nor (true and false) = false nor false = true.
        rows[1].Open = 1;
        rows[2].Close = 1;
        Assert.True(Pass(hold, rows.ToArray()));
    }

    // ---- Chance ----

    [Fact]
    public void Chance_ZeroFails_HundredPasses()
    {
        var hold = Builders.NewHold();

        Assert.False(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Chance, amount: 0)));
        Assert.True(EventService.ConditionHolds(hold,
            Cond(EventConditionKind.Chance, amount: 100)));
    }

    [Fact]
    public void Chance_RolledOnce_AndRemembered()
    {
        var hold = Builders.NewHold();
        var check = ChanceCheck.ForWeek(hold, "ev", record: true);
        var rows = new List<EventCondition>
        {
            Cond(EventConditionKind.Chance, amount: 50)
        };

        bool first = EventService.ConditionsPass(hold, rows, check, null);
        Assert.Single(check.Rolls);

        for (int i = 0; i < 20; i++)
            Assert.Equal(first, EventService.ConditionsPass(hold, rows, check, null));
        Assert.Single(check.Rolls); // never rolled again
    }

    [Fact]
    public void Chance_SkippedSide_NeverRolled()
    {
        var hold = Builders.NewHold();
        var check = ChanceCheck.ForWeek(hold, "ev", record: true);
        var rows = new List<EventCondition>
        {
            Cond(EventConditionKind.Morale, min: 0), // true
            Cond(EventConditionKind.Chance, amount: 50, link: ConditionLink.Or)
        };

        Assert.True(EventService.ConditionsPass(hold, rows, check, null));
        Assert.Empty(check.Rolls); // right side skipped, no roll recorded
    }

    // ---- Progress ----

    [Fact]
    public void Progress_SkippedWhenNoProgressSupplied()
    {
        var hold = Builders.NewHold();
        var rows = new List<EventCondition>
        {
            Cond(EventConditionKind.Morale, min: 0),             // true
            Cond(EventConditionKind.Progress, amount: 99, link: ConditionLink.And)
        };

        // progress null -> the Progress row is stripped, so the rest still passes.
        Assert.True(EventService.ConditionsPass(hold, rows, null, progress: null));
        // progress 99 -> the row matches.
        Assert.True(EventService.ConditionsPass(hold, rows, null, progress: 99));
        // progress 3 -> fails.
        Assert.False(EventService.ConditionsPass(hold, rows, null, progress: 3));
    }

    // ---- Clock kinds ----

    [Fact]
    public void EventTurn_AndTurnsLeft_ReadTheClock()
    {
        var hold = Builders.NewHold();
        var turn3 = EventClock.At(turn: 3, turnsLeft: 2, finite: true);

        Assert.True(EventService.ConditionsPass(hold,
            new List<EventCondition>
            {
                Cond(EventConditionKind.EventTurn, amount: 3, compare: ConditionCompare.Equal)
            }, null, null, clock: turn3));
        Assert.True(EventService.ConditionsPass(hold,
            new List<EventCondition>
            {
                Cond(EventConditionKind.TurnsLeft, amount: 2, compare: ConditionCompare.LessOrEqual)
            }, null, null, clock: turn3));
        // No clock -> both fail.
        Assert.False(EventService.ConditionsPass(hold,
            new List<EventCondition>
            {
                Cond(EventConditionKind.EventTurn, amount: 3, compare: ConditionCompare.Equal)
            }, null, null));
    }

    // ---- Tag and Roll ----

    [Fact]
    public void Tag_ReadsAMention()
    {
        var hold = Builders.NewHold();
        var mentions = new EventMentions();
        mentions.Buildings.Add(new BuildingMention { Name = "Farm", Type = "Farm", Condition = 40, Damage = 10 });
        mentions.Buildings.Add(new BuildingMention { Name = "Keep", Type = "Keep", Condition = 90, Damage = 0 });

        Assert.True(EventService.ConditionsPass(hold, new List<EventCondition>
        {
            new EventCondition
            {
                Kind = EventConditionKind.Tag,
                Text = "{building.count}",
                Compare = ConditionCompare.Equal,
                Amount = 2
            }
        }, null, null, mentions));
        Assert.True(EventService.ConditionsPass(hold, new List<EventCondition>
        {
            new EventCondition
            {
                Kind = EventConditionKind.Tag,
                Text = "{building.type}",
                Compare = ConditionCompare.Equal,
                Value = "Farm"
            }
        }, null, null, mentions));
    }

    [Fact]
    public void Roll_Success_Failure_Total()
    {
        var hold = Builders.NewHold();
        var mentions = new EventMentions
        {
            TableRolls = new List<TableRollResult>
            {
                new TableRollResult { Name = "Guard duty", Sides = 20, Face = 15, Bonus = 0, DC = 10 }
            }
        };

        Assert.True(EventService.ConditionsPass(hold, new List<EventCondition>
        {
            new EventCondition { Kind = EventConditionKind.Roll, Text = "Guard duty", Value = "success" }
        }, null, null, mentions));
        Assert.False(EventService.ConditionsPass(hold, new List<EventCondition>
        {
            new EventCondition { Kind = EventConditionKind.Roll, Text = "Guard duty", Value = "failure" }
        }, null, null, mentions));
        Assert.True(EventService.ConditionsPass(hold, new List<EventCondition>
        {
            new EventCondition
            {
                Kind = EventConditionKind.Roll, Text = "Guard duty", Value = "total",
                Compare = ConditionCompare.GreaterOrEqual, Amount = 15
            }
        }, null, null, mentions));
        // A roll that never happened fails.
        Assert.False(EventService.ConditionsPass(hold, new List<EventCondition>
        {
            new EventCondition { Kind = EventConditionKind.Roll, Text = "Never rolled" }
        }, null, null, mentions));
    }

    [Fact]
    public void Project_RunningAtBuilding()
    {
        // ProjectIsRunning counts living workers assigned to a named, in-flight project.
        var worker = Builders.Peasant("Worker");
        var farm = Builders.CompleteBuilding("Farm");
        var hold = Builders.NewHold(npcs: new[] { worker }, buildings: new[] { farm });
        farm.CurrentProject = new Project
        {
            Name = "Harvest Festival",
            TimeRemaining = 2,
            AssignedWorkers = new List<string> { worker.Id }
        };

        Assert.True(Pass(hold, new EventCondition
        {
            Kind = EventConditionKind.Project,
            Text = "Harvest Festival",
            Post = "Farm"
        }));
        Assert.False(Pass(hold, new EventCondition
        {
            Kind = EventConditionKind.Project,
            Text = "Harvest Festival",
            Post = "Keep"
        }));
    }

    // ---- Empty / missing ----

    [Fact]
    public void EmptyRows_AlwaysPass()
    {
        var hold = Builders.NewHold();
        Assert.True(EventService.ConditionsPass(hold, new List<EventCondition>(), null, null));
        Assert.True(EventService.ConditionsPass(hold, null, null, null));
    }
}
