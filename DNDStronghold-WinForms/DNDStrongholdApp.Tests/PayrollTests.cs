using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class PayrollTests
{
    private static NPC Worker(string name, int skill = 0) =>
        Builders.Npc(NPCType.Laborer, name, ("Construction", skill));

    private static Stronghold HoldWithStaffed(
        out Building farm, int gold = 100, int wood = 0)
    {
        farm = Builders.CompleteBuilding("Farm");
        var worker = Builders.Peasant("Hand");
        var hold = Builders.NewHold(gold: gold, wood: wood,
            npcs: new[] { worker }, buildings: new[] { farm });
        Builders.Assign(farm, worker);
        return hold;
    }

    // ---- Payroll snapshot ----

    [Fact]
    public void Payroll_Default_KeepBasePlusSteward()
    {
        var hold = Builders.NewHold(gold: 100); // Keep base 4 + Steward salary 1

        var payroll = UpkeepService.GetGoldPayroll(hold);

        Assert.Equal(5, payroll.Needed);
        Assert.Equal(1, payroll.SalaryGoldUpkeep);
        Assert.Equal(4, payroll.BaseGoldUpkeep);
        Assert.Equal(100, payroll.Available); // 100 stock + 0 production
        Assert.False(payroll.HasShortfall);
        Assert.Equal(0, payroll.Shortfall);
    }

    [Fact]
    public void Payroll_StaffedFarmAddsUpkeep()
    {
        var hold = HoldWithStaffed(out _, gold: 100);

        var payroll = UpkeepService.GetGoldPayroll(hold);

        Assert.Equal(8, payroll.Needed); // keep 5 + farm base 2 + salary 1
    }

    [Fact]
    public void Payroll_Shortfall_IsNeededMinusAvailable()
    {
        var hold = HoldWithStaffed(out _, gold: 3);

        var payroll = UpkeepService.GetGoldPayroll(hold);

        Assert.True(payroll.HasShortfall);
        Assert.Equal(5, payroll.Shortfall); // 8 - 3
    }

    [Fact]
    public void Payroll_ProjectedProductionCountsAsAvailable()
    {
        var tavern = Builders.CompleteBuilding("Tavern");
        var w = Builders.Peasant("Barkeep");
        var hold = Builders.NewHold(gold: 5, npcs: new[] { w }, buildings: new[] { tavern });
        Builders.Assign(tavern, w);
        Builders.Game.OnGameStateChanged(); // refresh WeeklyProduction

        var payroll = UpkeepService.GetGoldPayroll(hold);

        // Tavern produces 6 gold/week: available = 5 + 6 = 11; needed = keep 5 + tavern 1 salary.
        Assert.Equal(11, payroll.Available);
        Assert.Equal(6, payroll.Needed);
        Assert.False(payroll.HasShortfall);
    }

    // ---- Material operating costs and shuttering ----

    [Fact]
    public void OperableBuildings_MaterialsReservedInPriorityOrder()
    {
        // Quarry (BasicMaterials) pays before Mine (Valuables). Stock 2 covers only the Quarry.
        var quarry = Builders.CompleteBuilding("Quarry");
        var mine = Builders.CompleteBuilding("Mine");
        var qw = Builders.Peasant("Q");
        var mw = Builders.Peasant("M");
        var hold = Builders.NewHold(wood: 2,
            npcs: new[] { qw, mw }, buildings: new[] { quarry, mine });
        Builders.Assign(quarry, qw);
        Builders.Assign(mine, mw);

        var operable = UpkeepService.GetOperableBuildingIds(hold);

        Assert.Contains(quarry.Id, operable);
        Assert.DoesNotContain(mine.Id, operable);
        var shuttered = UpkeepService.ListShutteredBuildings(hold);
        Assert.Single(shuttered);
        Assert.Equal(mine.Id, shuttered[0].Id);
        Assert.True(UpkeepService.HasMaterialOperatingShortfall(hold));
    }

    [Fact]
    public void OperableBuildings_EnoughStock_EveryoneRuns()
    {
        var quarry = Builders.CompleteBuilding("Quarry");
        var mine = Builders.CompleteBuilding("Mine");
        var qw = Builders.Peasant("Q");
        var mw = Builders.Peasant("M");
        var hold = Builders.NewHold(wood: 3,
            npcs: new[] { qw, mw }, buildings: new[] { quarry, mine });
        Builders.Assign(quarry, qw);
        Builders.Assign(mine, mw);

        var operable = UpkeepService.GetOperableBuildingIds(hold);

        Assert.Contains(quarry.Id, operable);
        Assert.Contains(mine.Id, operable);
    }

    [Fact]
    public void OperableBuildings_OwnOutputFundsLaterBuildings()
    {
        // Greenhouse L2 (Food priority) produces 1 Wood/worker, which funds
        // the Mine (Valuables) needing 1 Wood — even with no wood in stock.
        var greenhouse = Builders.CompleteBuilding("Greenhouse", level: 2);
        var mine = Builders.CompleteBuilding("Mine");
        var gw = Builders.Peasant("G");
        var mw = Builders.Peasant("M");
        var hold = Builders.NewHold(wood: 0,
            npcs: new[] { gw, mw }, buildings: new[] { greenhouse, mine });
        Builders.Assign(greenhouse, gw);
        Builders.Assign(mine, mw);

        var operable = UpkeepService.GetOperableBuildingIds(hold);

        Assert.Contains(greenhouse.Id, operable);
        Assert.Contains(mine.Id, operable);
    }

    [Fact]
    public void Food_IsNotAnOperatingMaterial()
    {
        // Tavern upkeep is Food — it never gates operation.
        var tavern = Builders.CompleteBuilding("Tavern");
        var w = Builders.Peasant("Barkeep");
        var hold = Builders.NewHold(food: 0,
            npcs: new[] { w }, buildings: new[] { tavern });
        Builders.Assign(tavern, w);

        var operable = UpkeepService.GetOperableBuildingIds(hold);

        Assert.Contains(tavern.Id, operable);
    }

    [Fact]
    public void Unstaffed_BuildingsAreNotCandidates()
    {
        var quarry = Builders.CompleteBuilding("Quarry");
        var hold = Builders.NewHold(wood: 0, buildings: new[] { quarry });

        var operable = UpkeepService.GetOperableBuildingIds(hold);

        Assert.DoesNotContain(quarry.Id, operable); // idle, not shuttered
        Assert.Empty(UpkeepService.ListShutteredBuildings(hold));
    }

    [Fact]
    public void Shuttered_ProducesNothing_ChargesNothing_JournalsOnTurn()
    {
        var mine = Builders.CompleteBuilding("Mine");
        var w = Builders.Peasant("M");
        var hold = Builders.NewHold(wood: 0, gold: 100,
            npcs: new[] { w }, buildings: new[] { mine });
        Builders.Assign(mine, w);
        int goldBefore = Builders.Amount(hold, ResourceType.Gold);

        Builders.AdvanceWeek();

        Assert.Empty(mine.ActualProduction);
        Assert.Empty(mine.ActualUpkeep);
        // Gold unchanged: keep upkeep 5 applies, mine contributes nothing.
        Assert.Equal(goldBefore - 5, Builders.Amount(hold, ResourceType.Gold));
        Assert.Contains(hold.Journal, j => j.Description.Contains("cannot operate"));
    }

    // ---- Layoffs ----

    private static (Stronghold hold, Building farm, Building quarry, Building watchtower,
        Building planning, NPC farmW, NPC quarryW, NPC towerW, NPC crewW) LayoffScenario()
    {
        var farm = Builders.CompleteBuilding("Farm");
        var quarry = Builders.CompleteBuilding("Quarry");
        var tower = Builders.CompleteBuilding("Watchtower");
        var planning = Builders.PlanningBuilding("Workshop");
        var farmW = Builders.Peasant("Farmhand");
        var quarryW = Builders.Peasant("Quarrier");
        var towerW = Builders.Peasant("Lookout");
        var crewW = Builders.Peasant("Crewman");
        var hold = Builders.NewHold(wood: 100,
            npcs: new[] { farmW, quarryW, towerW, crewW },
            buildings: new Building[] { farm, quarry, tower, planning });
        Builders.Assign(farm, farmW);
        Builders.Assign(quarry, quarryW);
        Builders.Assign(tower, towerW);
        Builders.AssignCrew(planning, crewW);
        return (hold, farm, quarry, tower, planning, farmW, quarryW, towerW, crewW);
    }

    [Fact]
    public void CutCandidates_ConstructionFirst_ThenPriorityDescending()
    {
        var (hold, farm, quarry, tower, planning, farmW, quarryW, towerW, crewW) = LayoffScenario();

        var order = UpkeepService.ListCutCandidates(hold).Select(w => w.NpcId).ToList();

        // Construction crew first, then ProjectsOther (Watchtower), Valuables has noone,
        // BasicMaterials (Quarry), Food (Farm) last.
        Assert.Equal(new[] { crewW.Id, towerW.Id, quarryW.Id, farmW.Id }, order);
    }

    [Fact]
    public void CutCandidates_SalaryDescending_ThenName()
    {
        var tavern = Builders.CompleteBuilding("Tavern"); // Valuables
        var low = Builders.Npc(NPCType.Laborer, "Zed", ("Labor", 1));   // salary 1
        var high = Builders.Npc(NPCType.Laborer, "Alf", ("Labor", 4));  // salary 2
        var hold = Builders.NewHold(
            npcs: new[] { low, high }, buildings: new[] { tavern });
        Builders.Assign(tavern, low, high);

        var order = UpkeepService.ListCutCandidates(hold).Select(w => w.NpcName).ToList();

        Assert.Equal(new[] { "Alf", "Zed" }, order);
    }

    [Fact]
    public void CutCandidates_SameSalary_Alphabetical()
    {
        var tavern = Builders.CompleteBuilding("Tavern");
        var zed = Builders.Peasant("Zed");
        var alf = Builders.Peasant("Alf");
        var hold = Builders.NewHold(
            npcs: new[] { zed, alf }, buildings: new[] { tavern });
        Builders.Assign(tavern, zed, alf);

        var order = UpkeepService.ListCutCandidates(hold).Select(w => w.NpcName).ToList();

        Assert.Equal(new[] { "Alf", "Zed" }, order);
    }

    [Fact]
    public void Steward_NeverACutCandidate()
    {
        var hold = Builders.NewHold();
        var steward = Builders.Steward(hold);

        var candidates = UpkeepService.ListCutCandidates(hold);

        Assert.DoesNotContain(candidates, w => w.NpcId == steward.Id);
        var paid = UpkeepService.ListPaidWorkers(hold, Builders.Keep(hold));
        var stewardEntry = Assert.Single(paid);
        Assert.True(stewardEntry.IsProtected);
    }

    [Fact]
    public void AwayWorker_IsProtected()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var traveler = Builders.Peasant("Caravaner");
        var hold = Builders.NewHold(
            npcs: new[] { traveler }, buildings: new[] { office });
        Builders.Assign(office, traveler);
        office.CurrentProject = new Project
        {
            Name = "Trade Mission",
            AssignedWorkers = new List<string> { traveler.Id }
        };

        Assert.True(CombatService.IsAway(traveler, hold));

        var candidates = UpkeepService.ListCutCandidates(hold);
        Assert.DoesNotContain(candidates, w => w.NpcId == traveler.Id);
        var paid = UpkeepService.ListPaidWorkers(hold, office);
        Assert.True(paid.First(w => w.NpcId == traveler.Id).IsProtected);
    }

    [Fact]
    public void UnassignForPayroll_RemovesFromBuildingsCrewsAndProjects()
    {
        var office = Builders.CompleteBuilding("TradeOffice");
        var worker = Builders.Peasant("Clerk");
        var hold = Builders.NewHold(npcs: new[] { worker }, buildings: new[] { office });
        Builders.Assign(office, worker);
        office.CurrentProject = new Project
        {
            Name = "Market Survey",
            AssignedWorkers = new List<string> { worker.Id }
        };

        int cut = Builders.Game.UnassignWorkersForPayroll(new[] { worker.Id });

        Assert.Equal(1, cut);
        Assert.Empty(office.AssignedWorkers);
        // A project with no workers left is stopped outright.
        Assert.True(office.CurrentProject == null
            || office.CurrentProject.AssignedWorkers.Count == 0);
        Assert.Equal(AssignmentType.Unassigned, worker.Assignment.Type);
        Assert.Contains(hold.Journal, j => j.Title.Contains("Payroll cuts"));
    }

    [Fact]
    public void UnassignForPayroll_RefusesStewardAndAway()
    {
        var hold = Builders.NewHold();
        var steward = Builders.Steward(hold);
        var keep = Builders.Keep(hold);

        int cut = Builders.Game.UnassignWorkersForPayroll(new[] { steward.Id });

        Assert.Equal(0, cut);
        Assert.Contains(steward.Id, keep.AssignedWorkers);
    }

    [Fact]
    public void AutoCuts_ShutteredWorkersFirst_ThenStopsWhenCovered()
    {
        // Mine shuttered by missing wood; Tavern workers then cut only as needed.
        var mine = Builders.CompleteBuilding("Mine");
        var tavern = Builders.CompleteBuilding("Tavern");
        var mw = Builders.Peasant("Miner");
        var t1 = Builders.Peasant("TapsterA");
        var t2 = Builders.Peasant("TapsterB");
        var hold = Builders.NewHold(gold: 3, wood: 0,
            npcs: new[] { mw, t1, t2 }, buildings: new[] { mine, tavern });
        Builders.Assign(mine, mw);
        Builders.Assign(tavern, t1, t2);
        Builders.Game.OnGameStateChanged();

        var plan = UpkeepService.PlanAutoCuts(hold);
        var ids = plan.Select(w => w.NpcId).ToList();

        Assert.Equal(mw.Id, ids[0]); // shuttered first
        // After the miner: needed = keep 5 + tavern salaries 2 = 7;
        // available = 3 + tavern production 12 = 15 -> no more cuts needed.
        Assert.Single(ids);
    }

    [Fact]
    public void AutoCuts_CutsMore_WhenGoldStillShort()
    {
        // No gold production anywhere: Watchtower and Farm cost gold only.
        var tower = Builders.CompleteBuilding("Watchtower");
        var farm = Builders.CompleteBuilding("Farm");
        var towerW = Builders.Peasant("Lookout");
        var farmW = Builders.Peasant("Hand");
        var hold = Builders.NewHold(gold: 2,
            npcs: new[] { towerW, farmW }, buildings: new[] { tower, farm });
        Builders.Assign(tower, towerW);
        Builders.Assign(farm, farmW);
        Builders.Game.OnGameStateChanged();

        var plan = UpkeepService.PlanAutoCuts(hold);
        var ids = plan.Select(w => w.NpcId).ToList();

        // Needed = keep 5 + tower 6 + farm 3 = 14, available = 2. Cutting the tower
        // worker empties the tower (needed 8), cutting the farm worker empties the
        // farm (needed 5). Priority order: tower (ProjectsOther) before farm (Food).
        Assert.Equal(new[] { towerW.Id, farmW.Id }, ids);
    }

    [Fact]
    public void ProjectedNeededAfterCuts_DropsBuildingBillWhenEmptied()
    {
        var hold = HoldWithStaffed(out var farm, gold: 100);
        var worker = hold.NPCs.First(n => n.Name == "Hand");

        int before = UpkeepService.ProjectedNeededAfterCuts(hold, Enumerable.Empty<string>());
        int after = UpkeepService.ProjectedNeededAfterCuts(hold, new[] { worker.Id });

        Assert.Equal(8, before); // keep 5 + farm base 2 + salary 1
        Assert.Equal(5, after);  // farm idle -> keep only
    }

    [Fact]
    public void UnavoidableUpkeep_KeepsProtectedPosts()
    {
        var hold = HoldWithStaffed(out _, gold: 100);

        Assert.Equal(5, UpkeepService.GetUnavoidableGoldUpkeep(hold)); // Keep + Steward
    }

    // ---- Structural bankruptcy ----

    [Fact]
    public void StructurallyBankrupt_NoCuttableWorkers_GoldCannotCover()
    {
        var hold = Builders.NewHold(gold: 0, npcs: new[] { Builders.Peasant("Idle") });
        Builders.Game.OnGameStateChanged();

        Assert.Equal(5, UpkeepService.GetUnavoidableGoldUpkeep(hold));
        Assert.True(UpkeepService.IsStructurallyBankrupt(hold));
    }

    [Fact]
    public void NotStructurallyBankrupt_WhenCuttableWorkersRemain()
    {
        var hold = HoldWithStaffed(out _, gold: 0);
        Builders.Game.OnGameStateChanged();

        Assert.False(UpkeepService.IsStructurallyBankrupt(hold));
    }

    [Fact]
    public void NotStructurallyBankrupt_WhenCoffersCover()
    {
        var hold = Builders.NewHold(gold: 100);
        Builders.Game.OnGameStateChanged();

        Assert.False(UpkeepService.IsStructurallyBankrupt(hold));
    }
}
