using System.Text.Json;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;
using static DNDStrongholdApp.Tests.Builders;

namespace DNDStrongholdApp.Tests;

public class AssignmentPreviewTests
{
    private static void MatchesCommit(Stronghold hold, AssignmentPreview preview)
    {
        Assert.Null(preview.Issue);
        var after = Assert.IsType<AssignmentMeasures>(preview.After);
        foreach (var resource in hold.Resources)
        {
            var rate = after.Rates[resource.Type];
            Assert.Equal(resource.WeeklyProduction, rate.Production);
            Assert.Equal(resource.WeeklyConsumption, rate.Wages + rate.OtherUpkeep);
            Assert.Equal(resource.NetWeeklyChange, rate.Net);
        }
        var combat = CombatService.Calculate(hold);
        Assert.Equal(combat.TotalDefense, after.Defense);
        Assert.Equal(combat.Perception, after.Perception);
        Assert.True(after.Shuttered.SetEquals(UpkeepService.ListShutteredBuildings(hold).Select(b => b.Id)));
    }

    [Fact]
    public void FirstAndLastWorker_CompareToOpening_NotPreviousDraftOrLaterLiveChanges()
    {
        var farm = CompleteBuilding("Farm");
        var worker = Npc(NPCType.Farmer, "A", ("Farming", 3));
        worker.RationLevel = RationLevel.Half;
        var hold = NewHold([worker], [farm]);
        hold.StandingAdjustments.Add(new StandingAdjustment { ResourceType = ResourceType.Food, Amount = 4 });
        var session = new AssignmentPreviewService(hold);
        var draft = new AssignmentDraft(farm.Id, AssignmentOperation.Regular, [worker.Id]);
        var add = session.Compare(draft);
        Assert.Equal(8, add.After!.Rates[ResourceType.Food].Net - add.Before.Rates[ResourceType.Food].Net);
        Assert.Equal(2, add.After.Rates[ResourceType.Gold].Wages - add.Before.Rates[ResourceType.Gold].Wages);
        Assert.Equal(1, add.After.EligibleProjectWorkers);
        Assert.Empty(session.Compare(draft with { WorkerIds = [] }).Effects);
        Assign(farm, worker);
        MatchesCommit(hold, add);

        var remove = new AssignmentPreviewService(hold).Compare(draft with { WorkerIds = [] });
        Assert.Equal(0, remove.After!.EligibleProjectWorkers);
        worker.Skills.Single(s => s.Name == "Farming").Level = 5;
        Assert.Equivalent(add, session.Compare(draft), strict: true);
        Assign(farm);
        MatchesCommit(hold, remove);
    }

    [Fact]
    public void LockedStaffAndSeparateCrew_ArePreserved_TransfersAndOverflowRejected()
    {
        var farm = CompleteBuilding("Farm");
        var other = CompleteBuilding("Farm");
        var workers = Enumerable.Range(0, 8).Select(_ => Peasant("Same")).ToArray();
        var hold = NewHold(workers, [farm, other]);
        Assign(farm, workers[0]);
        AssignCrew(farm, workers[1]);
        Assign(other, workers[2]);
        farm.CurrentProject = new Project { AssignedWorkers = [workers[0].Id] };
        var session = new AssignmentPreviewService(hold);
        var empty = new AssignmentDraft(farm.Id, AssignmentOperation.Regular, []);
        var locked = session.Compare(empty);
        Assert.Empty(locked.Effects);
        Assert.Equal(1, locked.After!.ActiveProjectWorkers);
        Assert.Empty(session.Compare(empty with { BuildingId = Keep(hold).Id }).Effects);
        var keep = session.Compare(empty with { BuildingId = Keep(hold).Id,
            WorkerIds = [Steward(hold).Id, Steward(hold).Id] });
        Assert.Empty(keep.Effects);
        foreach (var id in new[] { workers[1].Id, workers[2].Id, Steward(hold).Id, "missing" })
            Assert.Equal(DraftIssue.IneligibleWorker, session.Compare(empty with { WorkerIds = [id] }).Issue);
        Assert.Equal(DraftIssue.IneligibleWorker, session.Compare(new(farm.Id, AssignmentOperation.Crew, [workers[0].Id])).Issue);
        Assert.Equal(DraftIssue.WorkerLimit, session.Compare(empty with { WorkerIds = workers.Skip(3).Select(n => n.Id).ToList() }).Issue);
        Assert.Equal(DraftIssue.WorkerLimit, session.Compare(new(farm.Id, AssignmentOperation.Crew,
            workers.Skip(3).Append(workers[1]).Select(n => n.Id).ToList())).Issue);
        Assert.Equal([workers[1].Id], farm.DedicatedConstructionCrew);
        Assert.Equal([workers[0].Id], farm.AssignedWorkers);
        Game.AssignWorkersToBuilding(farm.Id, locked.CommitWorkerIds.ToList());
        Assert.Equal([workers[0].Id], farm.AssignedWorkers);
        MatchesCommit(hold, locked);
        Game.AssignWorkersToBuilding(Keep(hold).Id, keep.CommitWorkerIds.ToList());
        Assert.Equal([Steward(hold).Id], Keep(hold).AssignedWorkers);
        MatchesCommit(hold, keep);
    }

    [Fact]
    public void ProjectStaffing_DistinguishesPickerSelectionFromWhoCanWork()
    {
        var farm = CompleteBuilding("Farm");
        var sick = Peasant("Sick");
        var healthy = Peasant("Healthy");
        var hold = NewHold([sick, healthy], [farm]);
        Assign(farm, sick, healthy);
        sick.States.Add(new NPCState { Type = NPCStateType.Sick });
        var project = new Project { MaxWorkers = 1 };
        var session = new AssignmentPreviewService(hold);
        var draft = new AssignmentDraft(farm.Id, AssignmentOperation.Project, [healthy.Id, sick.Id], project);
        Assert.Equal(DraftIssue.WorkerLimit, session.Compare(draft).Issue);
        var preview = session.Compare(draft with { WorkerIds = [healthy.Id, healthy.Id] });
        Assert.Equal(1, preview.Before.EligibleProjectWorkers);
        Assert.Equal(0, preview.After!.EligibleProjectWorkers);
        Assert.Equal(1, preview.After.ActiveProjectWorkers);
        Assert.Equal([healthy.Id], preview.CommitWorkerIds);
    }

    [Theory]
    [InlineData(BuildingStatus.Planning)]
    [InlineData(BuildingStatus.UnderConstruction)]
    [InlineData(BuildingStatus.Upgrading)]
    [InlineData(BuildingStatus.Repairing)]
    public void CrewOnly_UsesActualConstructionSalaryAndPoints(BuildingStatus status)
    {
        var farm = PlanningBuilding("Farm");
        farm.ConstructionStatus = status;
        var worker = Peasant("Regular");
        var builder = WithTraits(Npc(NPCType.Laborer, "Builder", ("Construction", 4)), NPCTraitType.Expensive);
        var hold = NewHold([worker, builder], [farm]);
        Assign(farm, worker);
        var preview = new AssignmentPreviewService(hold).Compare(new(farm.Id, AssignmentOperation.Crew, [builder.Id]));
        Assert.Equal(2, preview.After!.Rates[ResourceType.Gold].Wages - preview.Before.Rates[ResourceType.Gold].Wages);
        Assert.Equal(5, preview.After.ConstructionPoints - preview.Before.ConstructionPoints);
        Assert.Empty(farm.DedicatedConstructionCrew);
        Assert.Equal(status, farm.ConstructionStatus);
        AssignCrew(farm, builder);
        MatchesCommit(hold, preview);
        if (status == BuildingStatus.Planning) Assert.True(farm.StartConstruction());
        farm.UpdateConstructionProgress(hold.NPCs);
        Assert.Equal(farm.WeeklyConstructionPoints, preview.After.ConstructionPoints);
        Assert.Equal([worker.Id], farm.AssignedWorkers);
    }

    [Fact]
    public void ScarceMaterials_ShutterAndReopenAnotherSite()
    {
        var quarry = CompleteBuilding("Quarry");
        var mine = CompleteBuilding("Mine");
        var first = Peasant("A");
        var second = Peasant("B");
        var hold = NewHold([first, second], [quarry, mine], wood: 2);
        Assign(mine, first);
        var assign = new AssignmentPreviewService(hold).Compare(new(quarry.Id, AssignmentOperation.Regular, [second.Id]));
        Assert.Contains(new SiteEffect(mine.Id, AssignmentEffect.MaterialShortage), assign.Effects);
        Assign(quarry, second);
        MatchesCommit(hold, assign);
        var remove = new AssignmentPreviewService(hold).Compare(new(quarry.Id, AssignmentOperation.Regular, []));
        Assert.Contains(new SiteEffect(mine.Id, AssignmentEffect.MaterialsRestored), remove.Effects);
        Assign(quarry);
        MatchesCommit(hold, remove);
    }

    [Theory]
    [InlineData("Watchtower", "Patrol", 4, 0)]
    [InlineData("Watchtower", "Reconnaissance", -3, 1)]
    [InlineData("Trade Office", "Trade Mission", 0, 1)]
    [InlineData("Farm", "Harvest", 0, 0)]
    public void Project_CostAndAbsenceMatchStart_WithoutPredictingRewards(
        string type, string name, int perceptionDelta, int away)
    {
        var building = CompleteBuilding(type);
        var worker = Npc(NPCType.Peasant, "Scout", ("Perception", 2), ("Combat", 3));
        var hold = NewHold([worker], [building], wood: 20);
        Assign(building, worker);
        var project = new Project
        {
            Name = name, InitialCost = [new() { ResourceType = ResourceType.Gold, Amount = 7 }],
            SuccessYield = [new() { ResourceType = ResourceType.Food, Amount = 500 }]
        };
        if (project.IsTradeMission) project.CargoOut = project.InitialCost;
        var preview = new AssignmentPreviewService(hold).Compare(new(building.Id, AssignmentOperation.Project, [worker.Id], project));
        Assert.Equal(7, preview.OneTimeCost![ResourceType.Gold]);
        Assert.Equal(100, Amount(hold, ResourceType.Gold));
        Assert.Empty(project.AssignedWorkers);
        Assert.Null(building.CurrentProject);
        Assert.Equal(away, preview.After!.FightersAway);
        Assert.Equal(perceptionDelta, preview.After.Perception - preview.Before.Perception);
        Assert.Equal(away > 0, preview.After.Defense < preview.Before.Defense);
        if (type == "Farm") Assert.Equal(-5, preview.After.Rates[ResourceType.Food].Net - preview.Before.Rates[ResourceType.Food].Net);
        project.AssignedWorkers = [worker.Id];
        Assert.True(building.StartProject(project, hold.Resources));
        Game.OnGameStateChanged();
        Assert.Equal(93, Amount(hold, ResourceType.Gold));
        MatchesCommit(hold, preview);
    }

    [Fact]
    public void Draft_UnknownCargoAndDestination_DistinguishBlockedAndKnownExpenses()
    {
        var office = CompleteBuilding("Trade Office");
        var mine = CompleteBuilding("Mine");
        var trader = Peasant("Trader");
        var miner = Peasant("Miner");
        var hold = NewHold([trader, miner], [office, mine], wood: 2);
        Assign(office, trader);
        Assign(mine, miner);
        var session = new AssignmentPreviewService(hold);
        var project = new Project { Name = "Trade Mission", SetupPrompts = ["Destination", "Cargo"] };
        var draft = new AssignmentDraft(office.Id, AssignmentOperation.Project, [trader.Id], project);
        Assert.True(session.Compare(draft).DestinationPending);
        project.TradeRouteId = "selected";
        var pending = session.Compare(draft);
        Assert.False(pending.DestinationPending);
        Assert.True(pending.CargoPending);
        Assert.Null(pending.OneTimeCost);
        Assert.Equal(1, pending.After!.FightersAway);
        project.CargoOut.Add(new ResourceCost { ResourceType = ResourceType.Wood, Amount = 2 });
        var known = session.Compare(draft);
        Assert.False(known.CargoPending);
        Assert.Equal(2, known.OneTimeCost![ResourceType.Wood]);
        Assert.Contains(new SiteEffect(mine.Id, AssignmentEffect.MaterialShortage), known.Effects);
        project.CargoOut[0].Amount++;
        var blocked = session.Compare(draft);
        Assert.Equal(DraftIssue.InsufficientResources, blocked.Issue);
        Assert.Null(blocked.After);
        Assert.Equal(2, Amount(hold, ResourceType.Wood));
        Assert.True(session.Compare(draft with { Project = new Project { Name = "Establish Trade Route" } }).DestinationPending);
        Assert.Equal(DraftIssue.WorkerLimit, session.Compare(draft with { WorkerIds = [] }).Issue);
        Assert.Equal(DraftIssue.IneligibleWorker, session.Compare(draft with { WorkerIds = [miner.Id] }).Issue);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void RepeatedPreviews_DoNotRollNotifyOrMutateCampaign(int morale)
    {
        var farm = CompleteBuilding("Farm");
        var office = CompleteBuilding("Trade Office");
        var caster = Npc(NPCType.Peasant, "Mage", ("Arcana", 4));
        var farmer = Peasant("Farmer");
        var hold = NewHold([caster, farmer], [farm, office]);
        Assign(office, caster);
        caster.Spellcaster = true;
        caster.SpellPointsUsed = 2;
        caster.Skills[0].Experience = 12;
        farm.LastMoraleJournalMessage = "pending";
        farm.PendingMagicAssist.Add(new MagicAssistPledge { NpcId = caster.Id, Increments = 1 });
        hold.CurrentMorale = morale;
        hold.CurrentWeek = 8;
        hold.CurrentWeeklyReport = new WeeklyReport(8, 1);
        hold.TradeRoutes.Add(new TradeRoute());
        hold.ActiveEvents.Add(new ActiveStrongholdEvent
        {
            UntilRemoved = true, PerceptionModifier = 2,
            PendingWeeklyResources = [new() { ResourceType = ResourceType.Food, Amount = 2 }]
        });
        var project = new Project { Name = "Trade Mission", TradeRouteId = hold.TradeRoutes[0].Id };
        var original = JsonSerializer.Serialize(hold);
        int notifications = 0;
        void Changed(object? sender, EventArgs args) => notifications++;
        Game.GameStateChanged += Changed;
        try
        {
            var session = new AssignmentPreviewService(hold);
            var draft = new AssignmentDraft(farm.Id, AssignmentOperation.Regular, [farmer.Id]);
            var first = session.Compare(draft);
            Assert.Equal(7, first.After!.Rates[ResourceType.Food].Production);
            for (int i = 0; i < 10; i++)
            {
                session.Compare(new(office.Id, AssignmentOperation.Project, [caster.Id], project));
                Assert.Equivalent(first, session.Compare(draft), strict: true);
            }
            Assert.Same(hold, Game.GetCurrentStronghold());
            Assert.Equal(original, JsonSerializer.Serialize(hold));
            Assert.Equal(0, notifications);
        }
        finally { Game.GameStateChanged -= Changed; }
    }

    [Fact]
    public void CargoSetup_NormalizesMissingRatesOnlyOnTheDraft()
    {
        var route = new TradeRoute
        {
            Rates = [new TradeResourceRate { ResourceType = ResourceType.Gold, BuyRate = 3, TargetSellRate = 0 }],
            Specialty = [ResourceType.Food]
        };
        var draft = route.CopyForCargo();
        TradeService.EnsureRouteStock(draft);
        Assert.Equal(1m, draft.GetRate(ResourceType.Gold).BuyRate);
        Assert.True(draft.CanBuy(ResourceType.Food));
        var original = Assert.Single(route.Rates);
        Assert.Equal(3m, original.BuyRate);
        Assert.Equal(0m, original.TargetSellRate);
    }
}
