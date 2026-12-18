using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class BankruptcyTests
{
    [Fact]
    public void EntersBankrupt_WhenNobodyLeftToCut_AndGoldCannotCover()
    {
        var hold = Builders.NewHold(gold: 0, npcs: new[] { Builders.Peasant("Idle") });

        Builders.AdvanceWeek();

        Assert.True(hold.IsBankrupt);
        Assert.Contains(hold.Journal, j => j.Title.Contains("Bankruptcy"));
    }

    [Fact]
    public void DoesNotEnter_WhileCuttableWorkersRemain()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("Hand");
        var hold = Builders.NewHold(gold: 0,
            npcs: new[] { worker }, buildings: new[] { farm });
        Builders.Assign(farm, worker);

        Builders.AdvanceWeek();

        Assert.False(hold.IsBankrupt);
    }

    [Fact]
    public void OneNpcLeavesPerWeek_CheapestFirst()
    {
        var zed = Builders.Npc(NPCType.Laborer, "Zed", ("Construction", 3)); // salary 2
        var ann = Builders.Peasant("Ann"); // salary 1
        var alf = Builders.Peasant("Alf"); // salary 1
        var hold = Builders.NewHold(gold: 0, npcs: new[] { zed, ann, alf });

        Builders.AdvanceWeek(); // bankrupt; cheapest-then-name leaves: "Alf"
        Assert.True(hold.IsBankrupt);
        Assert.DoesNotContain(hold.NPCs, n => n.Name == "Alf");
        Assert.Contains(hold.NPCs, n => n.Name == "Ann");
        Assert.Contains(hold.NPCs, n => n.Name == "Zed");
        Assert.True(hold.CurrentMorale < 50); // abandonment costs morale (weekly drift applies too)

        Builders.AdvanceWeek(); // next cheapest: "Ann"
        Assert.DoesNotContain(hold.NPCs, n => n.Name == "Ann");
        Assert.Contains(hold.NPCs, n => n.Name == "Zed");

        Builders.AdvanceWeek(); // last: "Zed"
        Assert.DoesNotContain(hold.NPCs, n => n.Name == "Zed");
        Assert.Single(hold.NPCs); // only the Steward remains
    }

    [Fact]
    public void Heroes_NeverAbandon()
    {
        var hero = Builders.Peasant("Heroic");
        hero.Hero = true;
        var hold = Builders.NewHold(gold: 0, npcs: new[] { hero });

        Builders.AdvanceWeeks(3);

        Assert.True(hold.IsBankrupt);
        Assert.Contains(hold.NPCs, n => n.Name == "Heroic");
    }

    [Fact]
    public void Steward_NeverAbandons()
    {
        var hold = Builders.NewHold(gold: 0);

        Builders.AdvanceWeeks(2);

        Assert.True(hold.IsBankrupt);
        Assert.Single(hold.NPCs); // the Steward alone remains
    }

    [Fact]
    public void Departure_LandsInWeeklyReport()
    {
        var hold = Builders.NewHold(gold: 0, npcs: new[] { Builders.Peasant("Gone") });

        Builders.AdvanceWeek();

        Assert.Contains("Gone", hold.CurrentWeeklyReport!.DepartedNpcNames);
    }

    [Fact]
    public void CoffersTopUp_ClearsBankruptcy()
    {
        var hold = Builders.NewHold(gold: 0, npcs: new[] { Builders.Peasant("Idle") });
        Builders.AdvanceWeek();
        Assert.True(hold.IsBankrupt);

        Builders.SetAmount(hold, ResourceType.Gold, 100);
        Assert.True(Builders.Game.TryClearBankruptcyFromCoffers());

        Assert.False(hold.IsBankrupt);
        Assert.Contains(hold.Journal, j => j.Title.Contains("Bankruptcy Ended"));
    }

    [Fact]
    public void Bankruptcy_EndsOnItsOwn_WhenIncomeCovers()
    {
        var hold = Builders.NewHold(gold: 0, npcs: new[] { Builders.Peasant("Idle") });
        Builders.AdvanceWeek();
        Assert.True(hold.IsBankrupt);

        // A DM-granted income of 6/week covers unavoidable upkeep (5).
        Builders.Game.AddStandingAdjustment(new StandingAdjustment
        {
            Name = "Relief",
            ResourceType = ResourceType.Gold,
            IsIncome = true,
            Amount = 6,
            UntilRemoved = true
        });

        Builders.AdvanceWeek();

        Assert.False(hold.IsBankrupt);
        Assert.Contains(hold.Journal, j => j.Title.Contains("Bankruptcy Ended"));
    }
}
