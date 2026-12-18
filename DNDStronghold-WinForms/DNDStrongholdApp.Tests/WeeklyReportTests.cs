using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// One report lands per turn with before/after snapshots, resource flows,
/// upcoming completions, and this turn's journal ids.
/// </summary>
public class WeeklyReportTests
{
    private static WeeklyReport LastReport(Stronghold hold) => hold.WeeklyReports.Last();

    [Fact]
    public void EachTurn_AddsOneReport()
    {
        var hold = Builders.NewHold();
        int week = hold.CurrentWeek;

        Builders.AdvanceWeek();

        var report = Assert.Single(hold.WeeklyReports);
        Assert.Same(report, hold.CurrentWeeklyReport);
        Assert.Equal(week + 1, report.Week);
        Assert.Equal(0, report.Year);
        Assert.Equal(hold.CurrentSeason, report.Season);

        Builders.AdvanceWeek();
        Assert.Equal(2, hold.WeeklyReports.Count);
    }

    [Fact]
    public void Report_RecordsMoraleAndPopulation()
    {
        var hold = Builders.NewHold(npcs: new[] { Builders.Peasant("Tam"), Builders.Peasant("Wren") });
        int population = hold.NPCs.Count;

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        Assert.Equal(50, report.MoraleBefore);
        Assert.Equal(50, report.MoraleAfter);
        Assert.Equal(population, report.PopulationBefore);
        Assert.Equal(population, report.PopulationAfter);
    }

    [Fact]
    public void Report_CountsHungryAndStarving()
    {
        var tam = Builders.Peasant("Tam");
        tam.RationLevel = RationLevel.Half;
        var hold = Builders.NewHold(npcs: new[] { tam });

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        // Half rations hold an NPC at hungry, never starving.
        Assert.Equal(1, report.HungryAfter);
        Assert.Equal(0, report.StarvingAfter);
    }

    [Fact]
    public void Report_ListsDeparted()
    {
        var hold = Builders.NewHold(npcs: new[] { Builders.Peasant("Tam"), Builders.Peasant("Wren") });
        // A casualty during the turn counts as a departure.
        var ev = Builders.Ev("Cull", new EventEffect
        {
            Kind = EventEffectKind.Casualties,
            Casualties = new CasualtySpec { Count = 1, DeathChance = 100 }
        });
        using var _ = Builders.UseCatalog(weeklyChance: 100, events: ev);

        Builders.Game.SetSuppressRandomStrongholdEvents(false);
        Builders.Game.DrawWeeklyRaids();
        Builders.AdvanceWeek();
        var report = LastReport(hold);

        Assert.Single(report.DepartedNpcNames);
        Assert.Equal(report.PopulationAfter, report.PopulationBefore - 1);
    }

    [Fact]
    public void Report_ListsCompletedWork()
    {
        var worker = Builders.Npc(NPCType.Peasant, "Tam", ("Labor", 5), ("Construction", 5));
        var hold = Builders.NewHold(
            npcs: new[] { worker },
            buildings: new[] { Builders.PlanningBuilding("Farm", "New Farm") });
        var farm = hold.Buildings.First(b => b.Name == "New Farm");
        farm.ConstructionStatus = BuildingStatus.UnderConstruction;
        farm.CurrentConstructionPoints = farm.RequiredConstructionPoints - 1; // one week of work left
        Builders.AssignCrew(farm, worker);

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        Assert.Equal(BuildingStatus.Complete, farm.ConstructionStatus);
        Assert.Contains(report.CompletedProjects, p => p.Type == "Building Construction" && p.Name == "New Farm");
    }

    [Fact]
    public void Report_ResourcesShowFlowsAndBreakdown()
    {
        var worker = Builders.Peasant("Tam");
        var hold = Builders.NewHold(
            npcs: new[] { worker },
            buildings: new[] { Builders.CompleteBuilding("Farm") },
            food: 200);
        var farm = hold.Buildings.First(b => b.TypeName == "Farm");
        farm.AssignedWorkers.Add(worker.Id);

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        var food = Assert.Single(report.ResourceChanges, c => c.ResourceType == ResourceType.Food);
        Assert.Equal(200, food.PreviousAmount);
        Assert.Equal(hold.Resources.First(r => r.Type == ResourceType.Food).Amount, food.CurrentAmount);
        Assert.True(food.Produced > 0);   // the farm produced
        Assert.True(food.Consumed > 0);   // the hold ate
        Assert.NotEmpty(food.Breakdown);
        Assert.Equal(food.NetChange, food.CurrentAmount - food.PreviousAmount);
    }

    [Fact]
    public void Report_GoldSummaryMatchesGoldLine()
    {
        var worker = Builders.Peasant("Tam");
        var hold = Builders.NewHold(
            npcs: new[] { worker },
            buildings: new[] { Builders.CompleteBuilding("Farm") },
            gold: 100);
        var farm = hold.Buildings.First(b => b.TypeName == "Farm");
        farm.AssignedWorkers.Add(worker.Id); // salary is a gold expense

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        var gold = report.ResourceChanges.First(c => c.ResourceType == ResourceType.Gold);
        Assert.Equal(gold.Produced, report.IncomeExpenseSummary.TotalIncome);
        Assert.Equal(gold.Consumed, report.IncomeExpenseSummary.TotalExpenses);
        Assert.Equal(report.IncomeExpenseSummary.TotalIncome - report.IncomeExpenseSummary.TotalExpenses,
            report.IncomeExpenseSummary.NetChange);
        Assert.Equal(gold.Breakdown.Count, report.IncomeExpenseSummary.Breakdown.Count);
    }

    [Fact]
    public void Report_OutlookNeverBelowZero()
    {
        var hold = Builders.NewHold(food: 0); // the hold will starve the pantry dry
        Builders.SetAmount(hold, ResourceType.Food, 0);

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        foreach (var outlook in report.SavedOutlook)
        {
            Assert.True(outlook.ProjectedAmount >= 0, $"{outlook.ResourceType} outlook went negative");
        }
    }

    [Fact]
    public void Report_ListsUpcomingConstructionUpgradeAndProject()
    {
        var hold = Builders.NewHold(
            npcs: new[] { Builders.Peasant("Brin"), Builders.Peasant("Kell"), Builders.Peasant("Tam") },
            buildings: new[]
            {
                Builders.PlanningBuilding("Farm", "Half Built"),
                Builders.CompleteBuilding("Smithy", 1, "Old Smithy")
            });
        var planned = hold.Buildings.First(b => b.Name == "Half Built");
        var smithy = hold.Buildings.First(b => b.Name == "Old Smithy");
        var brin = hold.NPCs.First(n => n.Name == "Brin");
        var kell = hold.NPCs.First(n => n.Name == "Kell");
        var tam = hold.NPCs.First(n => n.Name == "Tam");

        // Crewed work reports a real week count; uncrewed work reports int.MaxValue.
        planned.DedicatedConstructionCrew.Add(brin.Id);
        smithy.ConstructionStatus = BuildingStatus.Upgrading;
        smithy.CurrentConstructionPoints = 0;
        smithy.RequiredConstructionPoints = 100;
        smithy.DedicatedConstructionCrew.Add(kell.Id);
        smithy.CurrentProject = new Project
        {
            Name = "Reconnaissance",
            TimeRemaining = 2,
            Duration = 3
        };
        // A project with no able workers is stopped before the report runs.
        smithy.CurrentProject.AssignedWorkers.Add(tam.Id);

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        Assert.Contains(report.UpcomingCompletions,
            u => u.Type == "Building Construction" && u.Name == "Half Built"
                && u.WeeksRemaining > 0 && u.WeeksRemaining < int.MaxValue);
        Assert.Contains(report.UpcomingCompletions,
            u => u.Type == "Building Upgrade" && u.Name == "Old Smithy"
                && u.WeeksRemaining > 0 && u.WeeksRemaining < int.MaxValue);
        Assert.Contains(report.UpcomingCompletions,
            u => u.Type == "Project" && u.Name.Contains("Reconnaissance")
                && u.WeeksRemaining == 1);
    }

    [Fact]
    public void Report_ListsUpcomingMissions()
    {
        var hold = Builders.NewHold();
        hold.ActiveMissions.Add(new Mission("Survey the vale", "Scout the valley", 3)
        {
            Status = MissionStatus.InProgress,
            WeeksRemaining = 3
        });

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        Assert.Contains(report.UpcomingCompletions,
            u => u.Type == "Mission" && u.Name == "Survey the vale" && u.WeeksRemaining >= 0);
    }

    [Fact]
    public void Report_RepairingBuilding_ShowsRealWeeksLeft()
    {
        var hold = Builders.NewHold(buildings: new[] { Builders.CompleteBuilding("Farm") });
        var farm = hold.Buildings.First(b => b.TypeName == "Farm");
        farm.ConstructionStatus = BuildingStatus.Repairing;
        farm.ConstructionTimeRemaining = 2; // the field repair progress actually uses

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        var entry = Assert.Single(report.UpcomingCompletions,
            u => u.Type == "Building Repair" && u.Name == farm.Name);
        Assert.True(entry.WeeksRemaining > 0, "Repair shows 0 weeks remaining");
    }

    [Fact]
    public void Report_ListsThisTurnsJournalEntries()
    {
        var hold = Builders.NewHold();
        // A mission finishing this week writes a journal entry during the turn.
        hold.ActiveMissions.Add(new Mission("Short scout", "Quick look", 1)
        {
            Status = MissionStatus.InProgress,
            WeeksRemaining = 1
        });

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        Assert.NotEmpty(report.TurnJournalEntryIds);
        foreach (string id in report.TurnJournalEntryIds)
        {
            Assert.Contains(hold.Journal, j => j.Id == id);
        }
        Assert.Contains(report.TurnJournalEntryIds,
            id => hold.Journal.First(j => j.Id == id).Title.Contains("Short scout"));
    }

    [Fact]
    public void Report_IncludesOlderEntriesTouchedThisTurn()
    {
        var hold = Builders.NewHold();
        var ev = Builders.Ev("Long Standoff",
            new EventEffect { Kind = EventEffectKind.Journal, Text = "Waiting." });
        ev.Choices.Add(new EventChoice { Label = "End it", Listed = true });
        using var _ = Builders.UseCatalog(events: ev);
        Builders.Game.TriggerStrongholdEvent(ev.Id, untilRemoved: false);
        var pending = hold.PendingDecisions[0];
        string journalId = pending.JournalEntryId; // written before the turn

        Builders.AdvanceWeek();
        var report = LastReport(hold);

        // The aging decision re-opened its old journal entry during this turn.
        Assert.Contains(journalId, report.TurnJournalEntryIds);
    }
}
