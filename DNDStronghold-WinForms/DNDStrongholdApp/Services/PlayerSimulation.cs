using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Services
{
    // A steward's week: keep full rations, raise enough food, buy what the
    // stronghold cannot make, and meet a raid with magic and a heroic act.
    public static class PlayerSimulation
    {
        private const int GoldReserve = 100;
        private const int FoodBuffer = 50;
        private const int WoodReserve = 20;

        public static string Run(GameStateService game, int targetWeek)
        {
            var log = new StringBuilder();
            var stronghold = game.GetCurrentStronghold();
            log.AppendLine($"Start: {stronghold.Name}, week {stronghold.CurrentWeek}, DM mode {game.DMMode}.");
            log.AppendLine(Snapshot(stronghold));

            var errors = new List<string>();
            int lowestFood = Stock(stronghold, ResourceType.Food);
            int departures = 0;
            int raids = 0;
            bool askRolls = game.AskTableRolls;
            game.AskTableRolls = false;

            try
            {
            while (stronghold.CurrentWeek < targetWeek)
            {
                int fromWeek = stronghold.CurrentWeek;
                int popBefore = stronghold.NPCs.Count;
                try
                {
                    game.OnGameStateChanged();
                    var notes = new List<string>();
                    notes.Add(RestSmithyIfIronIsLow(game, stronghold));
                    notes.Add(PlanAnotherFarm(game, stronghold));
                    notes.Add(StaffFinishedFarms(game, stronghold));
                    notes.Add(ReopenTheLaboratory(game, stronghold));
                    notes.Add(KeepConstructionCrews(game, stronghold));
                    notes.Add(PledgeMagicAssist(stronghold));
                    notes.Add(TradeForWhatIsShort(stronghold));
                    notes.Add(PatrolWhenTheLarderAllows(stronghold));
                    notes.Add(AddAClerkWhenFed(game, stronghold));
                    notes.Add(PayWhatTheStrongholdCanAfford(game, stronghold));
                    notes.Add(FightRaidIfAny(game, stronghold, ref raids));

                    game.BeginTurnJournalCapture();
                    game.AdvanceWeek();
                    game.AutoResolvePendingEvent();

                    var finished = FinishReadyProjects(game, stronghold);
                    int food = Stock(stronghold, ResourceType.Food);
                    if (food < lowestFood) lowestFood = food;
                    int left = popBefore - stronghold.NPCs.Count;
                    if (left > 0) departures += left;

                    string actions = string.Join(" ", notes.Where(n => !string.IsNullOrWhiteSpace(n)));
                    log.AppendLine($"Week {fromWeek} → {stronghold.CurrentWeek}. {actions}".Trim());
                    if (finished.Count > 0)
                        log.AppendLine("  Finished: " + string.Join(" | ", finished));
                    if (left > 0)
                        log.AppendLine($"  {left} people left the stronghold.");
                    log.AppendLine("  " + Snapshot(stronghold));
                }
                catch (Exception ex)
                {
                    string message = $"Week {fromWeek} failed: {ex.GetType().Name}: {ex.Message}";
                    errors.Add(message);
                    log.AppendLine(message);
                    log.AppendLine(ex.StackTrace);
                    break;
                }
            }
            }
            finally
            {
                game.AskTableRolls = askRolls;
            }

            log.AppendLine();
            log.AppendLine(stronghold.CurrentWeek >= targetWeek
                ? $"Reached week {stronghold.CurrentWeek}."
                : $"Stopped at week {stronghold.CurrentWeek}.");
            log.AppendLine(errors.Count == 0 ? "No exceptions." : $"{errors.Count} exception(s).");
            log.AppendLine($"Alive: {stronghold.NPCs.Count(n => n.IsAlive)}/{stronghold.NPCs.Count}. Departed: {departures}.");
            log.AppendLine($"Lowest food stock: {lowestFood}. Raids: {raids}. Bankrupt: {stronghold.IsBankrupt}.");
            int hungry = stronghold.NPCs.Count(n => n.HungerState != HungerStatus.WellFed);
            log.AppendLine(hungry == 0 ? "Everyone is well fed." : $"{hungry} people are hungry or starving.");
            return log.ToString();
        }

        private static string RestSmithyIfIronIsLow(GameStateService game, Stronghold stronghold)
        {
            var smithy = stronghold.Buildings.FirstOrDefault(b => b.TypeName == "Smithy" && b.IsFunctional());
            if (smithy == null || smithy.AssignedWorkers.Count == 0)
                return "";
            // Smithy production upkeep is 1 iron per worker. Rest it the week that cost would empty the pile.
            if (Stock(stronghold, ResourceType.Iron) >= smithy.AssignedWorkers.Count)
                return "";

            game.AssignWorkersToBuilding(smithy.Id, new List<string>());
            return "Rested the smithy before the iron ran out.";
        }

        private static string StaffFinishedFarms(GameStateService game, Stronghold stronghold)
        {
            var notes = new List<string>();
            foreach (var farm in stronghold.Buildings.Where(b => b.TypeName == "Farm" && b.IsFunctional()))
            {
                int open = farm.GetWorkerSlots() - farm.AssignedWorkers.Count;
                if (open <= 0) continue;
                bool crewStillNeeded = stronghold.Buildings.Any(b =>
                    b.ConstructionStatus == BuildingStatus.Planning
                    || b.ConstructionStatus == BuildingStatus.UnderConstruction);
                var hands = UnassignedHands(stronghold)
                    .Where(n => !crewStillNeeded || n.Type != NPCType.Laborer)
                    .Take(open).Select(n => n.Id).ToList();
                if (hands.Count == 0) continue;
                var kept = farm.AssignedWorkers.Concat(hands).ToList();
                game.AssignWorkersToBuilding(farm.Id, kept);
                notes.Add($"staffed {farm.Name} ({kept.Count})");
            }
            return notes.Count == 0 ? "" : "Farms: " + string.Join(", ", notes) + ".";
        }

        // Wood running out shutters the laboratory. Put the scholars back once the pile can pay them.
        private static string ReopenTheLaboratory(GameStateService game, Stronghold stronghold)
        {
            if (Stock(stronghold, ResourceType.Wood) < 4)
                return "";
            var lab = stronghold.Buildings.FirstOrDefault(b => b.TypeName == "Laboratory" && b.IsFunctional());
            if (lab == null) return "";
            int open = lab.GetWorkerSlots() - lab.AssignedWorkers.Count;
            if (open <= 0) return "";
            var scholars = stronghold.NPCs.Where(n =>
                n.IsAlive && !n.Hero && !n.Spellcaster
                && n.Type == NPCType.Scholar
                && n.Assignment.Type == AssignmentType.Unassigned)
                .Take(open).Select(n => n.Id).ToList();
            if (scholars.Count == 0) return "";
            var kept = lab.AssignedWorkers.Concat(scholars).ToList();
            game.AssignWorkersToBuilding(lab.Id, kept);
            return $"Laboratory staffed ({kept.Count}).";
        }

        private static string KeepConstructionCrews(GameStateService game, Stronghold stronghold)
        {
            var notes = new List<string>();
            foreach (var building in stronghold.Buildings.Where(b =>
                b.ConstructionStatus == BuildingStatus.Planning
                || b.ConstructionStatus == BuildingStatus.UnderConstruction))
            {
                if (building.DedicatedConstructionCrew.Count > 0) continue;
                var crew = ConstructionCrew(stronghold).Take(5).Select(n => n.Id).ToList();
                if (crew.Count == 0) continue;
                game.AssignConstructionCrewToBuilding(building.Id, crew);
                notes.Add($"{crew.Count} on {building.Name}");
            }
            return notes.Count == 0 ? "" : "Crew: " + string.Join(", ", notes) + ".";
        }

        // Spellcasters have to be on the crew for the pledge to count. One burst
        // is enough to finish a farm; a second week of magic would just spend gold.
        private static string PledgeMagicAssist(Stronghold stronghold)
        {
            var notes = new List<string>();
            foreach (var building in stronghold.Buildings.Where(b =>
                b.ConstructionStatus == BuildingStatus.Planning
                || b.ConstructionStatus == BuildingStatus.UnderConstruction))
            {
                if (MagicService.PledgedPoints(building) > 0) continue;
                int remaining = building.RequiredConstructionPoints - building.CurrentConstructionPoints;
                int weekly = MagicService.WorkerConstructionPoints(building, stronghold);
                if (remaining <= weekly) continue;

                int need = (int)Math.Ceiling((remaining - weekly) / (double)MagicService.PointsPerIncrement);
                int available = MagicService.MaxAssistIncrements(building, stronghold);
                int goldLeft = Stock(stronghold, ResourceType.Gold) - 180;
                int affordable = goldLeft / MagicService.MagicAssistGoldPerIncrement;
                int increments = Math.Min(need, Math.Min(available, affordable));
                if (increments <= 0) continue;

                int cost = increments * MagicService.MagicAssistGoldPerIncrement;
                if (!MagicService.SpendGold(stronghold, cost)) continue;

                building.PendingMagicAssist ??= new List<MagicAssistPledge>();
                int left = increments;
                foreach (var caster in MagicService.AssistCasters(building, stronghold))
                {
                    if (left <= 0) break;
                    int share = Math.Min(left, caster.SpellcastingLevel);
                    if (share <= 0) continue;
                    building.PendingMagicAssist.Add(new MagicAssistPledge
                    {
                        NpcId = caster.Id,
                        NpcName = caster.Name,
                        Increments = share,
                        GoldPaid = share * MagicService.MagicAssistGoldPerIncrement
                    });
                    left -= share;
                }
                notes.Add($"Magic assist on {building.Name} ({increments * MagicService.PointsPerIncrement} points)");
            }
            return notes.Count == 0 ? "" : string.Join(". ", notes) + ".";
        }

        private static string PlanAnotherFarm(GameStateService game, Stronghold stronghold)
        {
            int working = stronghold.Buildings.Count(b => b.TypeName == "Farm" && b.IsFunctional());
            bool buildingOne = stronghold.Buildings.Any(b =>
                b.TypeName == "Farm" && !b.IsFunctional()
                && b.ConstructionStatus != BuildingStatus.Damaged);
            if (working >= 3 || buildingOne)
                return "";
            if (FoodNet(stronghold) >= 2 && Stock(stronghold, ResourceType.Food) >= FoodBuffer)
                return "";

            var planned = new Building("Farm")
            {
                Name = working == 1 ? "South Fields" : "River Fields"
            };
            // Keep a timber pile for the laboratory and a gold pile for wages.
            if (!CanAfford(stronghold, planned.ConstructionCost, 150))
                return "";
            int woodCost = planned.ConstructionCost
                .Where(c => c.ResourceType == ResourceType.Wood)
                .Sum(c => c.Amount);
            // Keep enough timber for the laboratory until a wood caravan can replace what the farm spends.
            if (Stock(stronghold, ResourceType.Wood) - woodCost < 18)
                return "";
            if (!game.AddBuildingAndDeductCosts(planned))
                return "";
            return $"Planned {planned.Name}.";
        }

        private static string TradeForWhatIsShort(Stronghold stronghold)
        {
            var office = stronghold.Buildings.FirstOrDefault(b =>
                b.TypeName == "TradeOffice" && b.IsFunctional() && b.CurrentProject == null && b.AssignedWorkers.Count > 0);
            if (office == null)
                return "";

            stronghold.TradeRoutes ??= new List<TradeRoute>();
            if (!HasRoute(stronghold, "millcreek"))
                return StartEstablish(stronghold, office, "millcreek");

            int food = Stock(stronghold, ResourceType.Food);
            int wood = Stock(stronghold, ResourceType.Wood);
            int net = FoodNet(stronghold);
            int farms = stronghold.Buildings.Count(b => b.TypeName == "Farm" && b.IsFunctional());
            bool raisingAFarm = stronghold.Buildings.Any(b =>
                b.TypeName == "Farm" && !b.IsFunctional()
                && b.ConstructionStatus != BuildingStatus.Damaged);
            bool needStone = farms + (raisingAFarm ? 1 : 0) < 3
                && Stock(stronghold, ResourceType.Stone) < 22;

            // Timber talks before the laboratory shutters. A food trip can wait a week if the larder is not empty.
            if (!HasRoute(stronghold, "hearthwood")
                && stronghold.Reputation >= 5
                && Stock(stronghold, ResourceType.Gold) >= 200
                && wood < 22
                && food >= 35)
                return StartEstablish(stronghold, office, "hearthwood");

            // A stone trip can wait until the larder can spare a week. Food cannot.
            if (needStone && food >= 35)
            {
                string bought = SendFor(stronghold, office, "millcreek", ResourceType.Stone, 30, 24);
                if (!string.IsNullOrEmpty(bought)) return bought;
            }

            // A timber trip takes weeks. Send it while the larder can cover the gap, before the laboratory goes dark.
            if (HasRoute(stronghold, "hearthwood") && wood < 18 && food >= 20)
            {
                string bought = SendFor(stronghold, office, "hearthwood", ResourceType.Wood, 60, 40);
                if (!string.IsNullOrEmpty(bought)) return bought;
            }

            int foodWant = Math.Clamp(Math.Max(0, -net) + 10, 8, 36);
            if (food < FoodBuffer || net < 0)
            {
                string bought = SendFor(stronghold, office, "millcreek", ResourceType.Food, 40, foodWant);
                if (!string.IsNullOrEmpty(bought)) return bought;
            }

            if (needStone)
            {
                string bought = SendFor(stronghold, office, "millcreek", ResourceType.Stone, 30, 24);
                if (!string.IsNullOrEmpty(bought)) return bought;
            }

            if (HasRoute(stronghold, "hearthwood") && wood < 30)
            {
                string bought = SendFor(stronghold, office, "hearthwood", ResourceType.Wood, 60, 40);
                if (!string.IsNullOrEmpty(bought)) return bought;
            }

            return "";
        }

        private static string StartEstablish(Stronghold stronghold, Building office, string destinationId)
        {
            var dest = TradeDestinationService.GetInstance().GetById(destinationId);
            if (dest == null || TradeService.HasOpenRouteTo(stronghold, dest.Id))
                return "";
            if (TradeService.ReputationBlocks(stronghold, dest))
                return "";

            var project = new GetAvailableProjectsCommand(office).Execute()
                .FirstOrDefault(p => p.Name == "Establish Trade Route");
            if (project == null)
                return "";

            var merchant = office.AssignedWorkers.FirstOrDefault();
            if (merchant == null)
                return "";

            project.AssignedWorkers = new List<string> { merchant };
            project.Difficulty = DifficultyTier.Easy;
            project.DC = DifficultyTier.Easy.GetDC();
            project.TradeDestinationId = dest.Id;
            project.CustomDestination = dest;
            project.Duration = Math.Max(1, dest.DistanceWeeks);
            project.TimeRemaining = project.Duration;

            if (!office.StartProject(project, stronghold.Resources))
                return "";
            SyncTreasury(stronghold);
            return $"Opened talks with {dest.Name}.";
        }

        private static string SendFor(Stronghold stronghold, Building office, string destinationId, ResourceType want, int maxGold, int maxUnits)
        {
            int budget = GoldToSpend(stronghold, maxGold);
            if (budget <= 0)
                return "";
            var route = stronghold.TradeRoutes.FirstOrDefault(r =>
                string.Equals(r.DestinationId, destinationId, StringComparison.OrdinalIgnoreCase));
            if (route == null || !TradeService.CanSendCaravan(route, stronghold))
                return "";
            if (!route.CanBuy(want) && want != ResourceType.Gold)
                return "";

            int onShelf = TradeService.StockFor(route, want);
            if (onShelf <= 0)
                return "";
            decimal rate = TradeService.EffectiveSellRate(route, want, stronghold);
            if (rate <= 0)
                return "";
            int units = Math.Min(onShelf, Math.Min(maxUnits, (int)Math.Floor(budget / rate)));
            if (units <= 0)
                return "";
            int gold = TradeService.RoundTotal(units * rate);
            if (gold < 1) gold = 1;
            if (gold > Stock(stronghold, ResourceType.Gold))
                return "";

            var project = new GetAvailableProjectsCommand(office).Execute()
                .FirstOrDefault(p => p.Name == "Trade Mission");
            if (project == null)
                return "";

            var merchant = office.AssignedWorkers.FirstOrDefault();
            if (merchant == null)
                return "";

            project.AssignedWorkers = new List<string> { merchant };
            project.TradeRouteId = route.Id;
            project.CargoOut = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = ResourceType.Gold, Amount = gold }
            };
            project.RequestedReturns = new List<ResourceType> { want };
            project.ExpectedReturn = new List<ResourceCost>
            {
                new ResourceCost { ResourceType = want, Amount = units }
            };
            project.InitialCost = project.CargoOut
                .Select(c => new ResourceCost { ResourceType = c.ResourceType, Amount = c.Amount })
                .ToList();
            project.Duration = Math.Max(1, route.DistanceWeeks);
            project.TimeRemaining = project.Duration;

            if (!office.StartProject(project, stronghold.Resources))
                return "";
            route.ActiveMissionProjectId = project.Id;
            SyncTreasury(stronghold);
            return $"Caravan to {route.Name} with {gold} gold for {units} {want}.";
        }

        private static string PatrolWhenTheLarderAllows(Stronghold stronghold)
        {
            // A patrol eats 5 food and pays nothing back. Send one only when the larder and the coffers can spare it.
            if (Stock(stronghold, ResourceType.Food) < FoodBuffer || FoodNet(stronghold) < 6)
                return "";
            if (Stock(stronghold, ResourceType.Gold) < 80 || GoldNet(stronghold) < 0)
                return "";
            var started = new List<string>();
            TryStart(stronghold, "Watchtower", "Patrol", started);
            return started.Count == 0 ? "" : "Patrol is out.";
        }

        private static string AddAClerkWhenFed(GameStateService game, Stronghold stronghold)
        {
            if (Stock(stronghold, ResourceType.Food) < 25)
                return "";
            bool farmNeedsHands = stronghold.Buildings.Any(b =>
                b.TypeName == "Farm" && b.IsFunctional() && b.AssignedWorkers.Count < b.GetWorkerSlots());
            if (farmNeedsHands)
                return "";
            var office = stronghold.Buildings.FirstOrDefault(b => b.TypeName == "TradeOffice" && b.IsFunctional());
            if (office == null) return "";
            int open = office.GetWorkerSlots() - office.AssignedWorkers.Count;
            if (open <= 0) return "";
            var hand = UnassignedHands(stronghold).FirstOrDefault();
            if (hand == null) return "";
            var kept = office.AssignedWorkers.Concat(new[] { hand.Id }).ToList();
            game.AssignWorkersToBuilding(office.Id, kept);
            return $"{hand.Name} joined the trade office.";
        }

        private static void TryStart(Stronghold stronghold, string buildingType, string projectName, List<string> started)
        {
            var building = stronghold.Buildings.FirstOrDefault(b =>
                b.TypeName == buildingType
                && b.IsFunctional()
                && b.CurrentProject == null
                && b.AssignedWorkers.Count > 0);
            if (building == null) return;

            var project = new GetAvailableProjectsCommand(building).Execute()
                .FirstOrDefault(p => p.Name == projectName);
            if (project == null) return;

            var worker = building.AssignedWorkers.FirstOrDefault();
            if (worker == null) return;
            project.AssignedWorkers = new List<string> { worker };
            if (building.StartProject(project, stronghold.Resources))
                started.Add(projectName);
        }

        private static List<string> FinishReadyProjects(GameStateService game, Stronghold stronghold)
        {
            var finished = new List<string>();
            foreach (var building in stronghold.Buildings.ToList())
            {
                if (building.CurrentProject == null || building.CurrentProject.TimeRemaining > 0)
                    continue;
                string projectName = building.CurrentProject.Name;
                var result = game.FinishProject(building.Id, d20Total: 14, skipped: false, notify: false);
                finished.Add($"{projectName} → {result.Tier}: {result.Summary}");
            }
            return finished;
        }

        private static string PayWhatTheStrongholdCanAfford(GameStateService game, Stronghold stronghold)
        {
            var notes = new List<string>();
            for (int pass = 0; pass < 8 && UpkeepService.HasAnyUpkeepShortfall(stronghold); pass++)
            {
                var cuts = UpkeepService.PlanAutoCuts(stronghold);
                if (cuts.Count == 0) break;
                int removed = game.UnassignWorkersForPayroll(cuts.Select(c => c.NpcId), notify: false);
                notes.Add($"unassigned {removed}");
                game.OnGameStateChanged();
            }
            if (UpkeepService.HasAnyUpkeepShortfall(stronghold))
                notes.Add("shortfall remains");
            return notes.Count == 0 ? "" : "Payroll: " + string.Join(", ", notes) + ".";
        }

        private static string FightRaidIfAny(GameStateService game, Stronghold stronghold, ref int raids)
        {
            var notes = new List<string>();
            foreach (var faction in game.DrawWeeklyRaids())
            {
                var party = CombatService.CreateDetectedParty(stronghold, faction);
                notes.Add(FightRaid(game, stronghold, party));
                raids++;
            }
            return string.Join(" ", notes);
        }

        private static string FightRaid(GameStateService game, Stronghold stronghold, RaidingParty party)
        {
            game.NoteIncomingRaid(party);
            var battle = CombatService.BeginRaid(stronghold, party);
            var caster = MagicService.AvailableArcanists(stronghold)
                .FirstOrDefault(c => c.SpellPointsRemaining >= 3);
            bool massDebuffReady = false;
            if (caster != null)
            {
                var debuff = DefenderSpellCatalog.Get(DefenderSpell.MassDebuff);
                caster.SpellPointsUsed += debuff.SpellPointCost;
                massDebuffReady = true;
            }

            var hero = CombatService.AvailableHeroes(stronghold, battle).FirstOrDefault();
            bool actUsed = false;
            int safety = 0;
            while (!battle.Ended && safety++ < CombatService.MaxRaidRounds + 1)
            {
                if (massDebuffReady && battle.Round == 0 && caster != null)
                {
                    battle.PendingDefenderSpells.Add(new DefenderSpellCast
                    {
                        CasterId = caster.Id,
                        CasterName = caster.Name,
                        Spell = DefenderSpell.MassDebuff
                    });
                }

                int attacker = Random.Shared.Next(1, 101);
                if (massDebuffReady && battle.Round == 0)
                    attacker = Math.Min(attacker, Random.Shared.Next(1, 101));
                int defender = Random.Shared.Next(1, 101);

                var preview = CombatService.StartRoundResolution(battle, stronghold, attacker, defender);
                if (!actUsed && hero != null && preview.Ready)
                {
                    // A low defender roll can be rallied into a win. A loss that will not
                    // flip is braced instead. A comfortable win keeps the act in reserve.
                    bool unluckyLoss = preview.AttackerWon
                        && preview.Result.DefenderRoll <= 40
                        && preview.Result.Margin >= 8;
                    if (unluckyLoss)
                    {
                        int reroll = Random.Shared.Next(1, 101);
                        preview.ApplyRally(reroll);
                        preview.AddHeroicLine($"{hero.Name} rallies the defenders (d100 {reroll}).");
                        CombatService.SpendHeroicAct(battle, hero);
                        actUsed = true;
                    }
                    else if (preview.AttackerWon || preview.Result.Margin < 8)
                    {
                        preview.HoldTheLine(hero);
                        CombatService.SpendHeroicAct(battle, hero);
                        actUsed = true;
                    }
                }
                preview.ProjectCasualties();
                if (!actUsed && hero != null)
                    actUsed = TryInterpose(preview, battle, hero);
                preview.Commit();
                TendTheWounded(stronghold);
            }

            TendTheWounded(stronghold);
            CombatService.FinishRaid(battle, stronghold);
            game.RecordRaid(battle);
            string magic = massDebuffReady ? " Mass Debuff." : "";
            string fallen = battle.KilledNpcs.Count == 0
                ? " No defenders fell."
                : $" Defenders lost: {string.Join(", ", battle.KilledNpcs)}.";
            return $"Raid ({party.FactionName}, {party.Goal}) ended {battle.EndReason} after {battle.Round} rounds.{magic}{fallen}";
        }

        // One heroic act. Step in front of a killing blow if the act is still unspent.
        private static bool TryInterpose(CombatService.RaidRoundPreview preview, RaidBattle battle, NPC hero)
        {
            int index = preview.DefenderCasualties.FindIndex(c =>
                c.IsDeath && c.Npc != null && c.Npc.Id != hero.Id);
            if (index < 0) return false;
            if (!preview.Interpose(index, hero)) return false;
            CombatService.SpendHeroicAct(battle, hero);
            return true;
        }

        // Grave wounds kill on a second hit, and they can kill on their own once the week turns.
        // The priest spends faith on those first, then on light wounds.
        private static void TendTheWounded(Stronghold stronghold)
        {
            var wounded = stronghold.NPCs
                .Where(n => n.IsAlive && n.States != null)
                .Select(n => (Npc: n, State: MagicService.TreatableStates(n, raidMode: true).FirstOrDefault()))
                .Where(p => p.State == NPCStateType.GravelyInjured || p.State == NPCStateType.LightlyInjured)
                .OrderByDescending(p => p.State == NPCStateType.GravelyInjured)
                .ToList();

            foreach (var patient in wounded)
            {
                var healer = MagicService.AvailableHealers(stronghold)
                    .FirstOrDefault(h => MagicService.CanAffordHeal(h, stronghold, patient.State));
                if (healer == null) return;
                MagicService.TryHeal(healer, patient.Npc, stronghold, patient.State, raidMode: true, out _);
            }
        }

        private static IEnumerable<NPC> UnassignedHands(Stronghold stronghold)
        {
            return stronghold.NPCs.Where(n =>
                n.IsAlive
                && !n.Hero
                && !n.Spellcaster
                && n.Assignment.Type == AssignmentType.Unassigned
                && (n.Type == NPCType.Peasant || n.Type == NPCType.Laborer || n.Type == NPCType.Farmer || n.Type == NPCType.Artisan))
                .OrderBy(n => n.Type == NPCType.Farmer ? 0 : n.Type == NPCType.Peasant ? 1 : n.Type == NPCType.Laborer ? 2 : 3);
        }

        // Laborers raise a wall faster. Casters ride along so a magic pledge is not wasted.
        private static IEnumerable<NPC> ConstructionCrew(Stronghold stronghold)
        {
            var free = stronghold.NPCs.Where(n =>
                n.IsAlive && !n.Hero && n.Assignment.Type == AssignmentType.Unassigned);
            return free.Where(n => n.Type == NPCType.Laborer)
                .Concat(free.Where(n => n.CanMagicAssist))
                .Concat(free.Where(n => n.Type == NPCType.Peasant));
        }

        private static bool HasRoute(Stronghold stronghold, string destinationId) =>
            stronghold.TradeRoutes != null && stronghold.TradeRoutes.Any(r =>
                string.Equals(r.DestinationId, destinationId, StringComparison.OrdinalIgnoreCase));

        private static int GoldToSpend(Stronghold stronghold, int want)
        {
            int gold = Stock(stronghold, ResourceType.Gold);
            int spare = gold - GoldReserve;
            if (spare < 1) return 0;
            return Math.Min(want, spare);
        }

        private static bool CanAfford(Stronghold stronghold, List<ResourceCost> costs, int goldReserve)
        {
            foreach (var cost in costs)
            {
                int have = Stock(stronghold, cost.ResourceType);
                int need = cost.Amount + (cost.ResourceType == ResourceType.Gold ? goldReserve : 0);
                if (have < need) return false;
            }
            return true;
        }

        private static int FoodNet(Stronghold stronghold) => ResourceNet(stronghold, ResourceType.Food);

        private static int GoldNet(Stronghold stronghold) => ResourceNet(stronghold, ResourceType.Gold);

        private static int ResourceNet(Stronghold stronghold, ResourceType type)
        {
            var resource = stronghold.Resources.Find(r => r.Type == type);
            if (resource == null) return 0;
            return resource.WeeklyProduction - resource.WeeklyConsumption;
        }

        private static int Stock(Stronghold stronghold, ResourceType type) =>
            stronghold.Resources.Find(r => r.Type == type)?.Amount ?? 0;

        private static void SyncTreasury(Stronghold stronghold)
        {
            var gold = stronghold.Resources.Find(r => r.Type == ResourceType.Gold);
            if (gold != null) stronghold.Treasury = gold.Amount;
        }

        private static string Snapshot(Stronghold stronghold)
        {
            string stocks = string.Join(", ", stronghold.Resources.Select(r => $"{r.Type} {r.Amount}"));
            int alive = stronghold.NPCs.Count(n => n.IsAlive);
            int farms = stronghold.Buildings.Count(b => b.TypeName == "Farm" && b.IsFunctional());
            int routes = stronghold.TradeRoutes?.Count ?? 0;
            var food = stronghold.Resources.Find(r => r.Type == ResourceType.Food);
            var gold = stronghold.Resources.Find(r => r.Type == ResourceType.Gold);
            string foodFlow = food == null ? "" : $" Food {food.WeeklyProduction - food.WeeklyConsumption:+0;-0}/week.";
            string goldFlow = gold == null ? "" : $" Gold {gold.WeeklyProduction - gold.WeeklyConsumption:+0;-0}/week.";
            return $"Pop {alive}, morale {stronghold.CurrentMorale}, reputation {stronghold.Reputation}, farms {farms}, routes {routes}.{foodFlow}{goldFlow} {stocks}.";
        }
    }
}
