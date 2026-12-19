using System;
using System.IO;
using System.Linq;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using static DNDStrongholdApp.Tests.Builders;

var output = Directory.CreateDirectory(Path.Combine("artifacts", "phase0", Guid.NewGuid().ToString("N")));
Console.WriteLine(output.FullName);

void Checkpoint(string name, Func<Stronghold, bool> matches)
{
    string path = Path.Combine(output.FullName, name + ".stronghold");
    Game.SaveGame(path);
    Game.LoadGame(path);
    if (!File.Exists(path) || !matches(Game.GetCurrentStronghold()))
        throw new InvalidOperationException($"Unexpected fixture: {name}");
    Console.WriteLine(name);
}

NewHold();
Checkpoint("no-office", h => !h.Buildings.Any(b => b.TypeName == "TradeOffice") && !h.TradeRoutes.Any());

var smithy = CompleteBuilding("Smithy");
var smith = Npc(NPCType.Artisan, "Smith");
var shortage = NewHold(new[] { Peasant("Steward"), smith }, new[] { smithy }, food: 0);
shortage.CurrentMorale = 5;
Assign(smithy, smith);
Checkpoint("shortage", h => h.CurrentMorale == 5
    && h.Resources.Single(r => r.Type == ResourceType.Food).NetWeeklyChange < 0
    && UpkeepService.ListShutteredBuildings(h).Any(b => b.Id == smithy.Id));

Building Office(Stronghold h) => h.Buildings.Single(b => b.TypeName == "TradeOffice");
var office = CompleteBuilding("TradeOffice", 2, "East Gate ".PadRight(60, 'W'));
var merchant = Npc(NPCType.Merchant, "Merchant ".PadRight(60, 'N'), ("Trade", 2));
var staffed = NewHold(new[] { Peasant("Steward"), merchant, Peasant("Reserve") }, new[] { office });
staffed.CurrentMorale = 95;
Assign(office, merchant);
Checkpoint("free", h => h.CurrentMorale == 95 && !h.TradeRoutes.Any()
    && Office(h).CurrentProject == null && Office(h).AssignedWorkers.Contains(merchant.Id));

var hold = Game.GetCurrentStronghold();
var route = TradeService.CreateRoute(TradeDestinationService.GetInstance().GetById("millcreek")
    ?? throw new InvalidOperationException("Missing Millcreek destination"),
    ProjectResultTier.Success, hold.CurrentWeek, hold.YearsSinceFoundation);
route.Name = "Millcreek ".PadRight(60, 'M');
hold.TradeRoutes.Add(route);
Checkpoint("names", h => h.TradeRoutes.Single().Name.Length == 60 && Office(h).Name.Length == 60
    && h.NPCs.Single(n => n.Id == merchant.Id).Name.Length == 60);

// Synthetic occupancy for layout inspection only; do not dispatch or spend cargo.
hold = Game.GetCurrentStronghold();
office = Office(hold);
route = hold.TradeRoutes.Single();
var mission = new GetAvailableProjectsCommand(office).Execute().Single(p => p.Name == "Trade Mission");
mission.TradeRouteId = route.Id;
mission.AssignedWorkers = office.AssignedWorkers.ToList();
mission.TimeRemaining = mission.Duration = 2;
office.CurrentProject = mission;
route.ActiveMissionProjectId = mission.Id;
Checkpoint("busy", h => h.TradeRoutes.Single().IsOccupied
    && h.TradeRoutes.Single().ActiveMissionProjectId == Office(h).CurrentProject?.Id);
