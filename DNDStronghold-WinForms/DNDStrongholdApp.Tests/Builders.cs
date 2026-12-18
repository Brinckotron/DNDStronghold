using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Shared builders so each test reads as "given this, expect that".
/// Every stronghold made here is wired for deterministic turn tests:
/// unattended table rolls, random stronghold and market draws paused,
/// every enemy faction at power 0, morale parked in the Fair band.
/// </summary>
public static class Builders
{
    public static GameStateService Game => GameStateService.GetInstance();

    /// <summary>
    /// Fresh stronghold: a Keep with a Steward plus whatever is passed in.
    /// The Keep's Steward is the first unassigned NPC supplied, or a new
    /// Administrator named "Steward" when there is none.
    /// </summary>
    public static Stronghold NewHold(
        IEnumerable<NPC>? npcs = null,
        IEnumerable<Building>? buildings = null,
        int gold = 100,
        int food = 200,
        int wood = 0,
        int stone = 0,
        int iron = 0,
        int luxury = 0,
        string name = "Test Hold")
    {
        var game = Game;
        game.AskTableRolls = false;
        var resources = new Dictionary<ResourceType, int>
        {
            { ResourceType.Gold, gold },
            { ResourceType.Food, food },
            { ResourceType.Wood, wood },
            { ResourceType.Stone, stone },
            { ResourceType.Iron, iron },
            { ResourceType.Luxury, luxury },
        };
        game.CreateNewStronghold(
            name,
            "Testland",
            buildings?.ToList(),
            npcs?.ToList(),
            resources);
        var hold = game.GetCurrentStronghold();
        // The auto-created steward rolls random traits; clear them so payroll
        // and food-upkeep expectations stay deterministic.
        var steward = hold.NPCs.FirstOrDefault(n => n.Title == "Steward");
        if (steward != null)
        {
            steward.Traits.Clear();
            steward.UpdateUpkeepCosts();
        }
        hold.SuppressRandomStrongholdEvents = true;
        hold.SuppressRandomMarketEvents = true;
        foreach (var faction in hold.EnemyFactions)
            faction.Power = 0;
        hold.CurrentMorale = 50;
        hold.MoraleBaseline = 50;
        return hold;
    }

    /// <summary>An NPC with named skills set to chosen levels. All other skills stay 0.</summary>
    public static NPC Npc(
        NPCType type,
        string name,
        params (string Skill, int Level)[] skills)
    {
        var npc = new NPC(type, name);
        foreach (var (skill, level) in skills)
        {
            var found = npc.Skills.Find(s => s.Name == skill);
            if (found == null)
            {
                npc.Skills.Add(new Skill { Name = skill, Level = level, Type = SkillType.Basic });
            }
            else
            {
                found.Level = level;
            }
        }
        npc.UpdateUpkeepCosts();
        npc.UpdateStatus();
        return npc;
    }

    public static NPC Peasant(string name) => Npc(NPCType.Peasant, name);

    /// <summary>A healthy unassigned NPC; passes through to <see cref="Npc"/>.</summary>
    public static NPC WithTraits(NPC npc, params NPCTraitType[] traits)
    {
        foreach (var trait in traits)
            npc.AddTrait(new NPCTrait { Type = trait });
        npc.UpdateUpkeepCosts();
        return npc;
    }

    /// <summary>A standing building (no construction in flight).</summary>
    public static Building CompleteBuilding(string type, int level = 1, string? name = null)
    {
        var building = new Building(type)
        {
            ConstructionStatus = BuildingStatus.Complete,
            Level = level,
        };
        if (name != null) building.Name = name;
        return building;
    }

    /// <summary>A building on the drawing board, ready for a construction crew.</summary>
    public static Building PlanningBuilding(string type, string? name = null)
    {
        var building = new Building(type);
        if (name != null) building.Name = name;
        return building;
    }

    /// <summary>The Keep that <see cref="NewHold"/> always adds.</summary>
    public static Building Keep(Stronghold hold) =>
        hold.Buildings.First(b => b.TypeName == "Keep");

    /// <summary>The NPC titled Steward working the Keep.</summary>
    public static NPC Steward(Stronghold hold) =>
        hold.NPCs.First(n => n.Title == "Steward");

    public static void Assign(Building building, params NPC[] workers) =>
        Game.AssignWorkersToBuilding(building.Id, workers.Select(w => w.Id).ToList());

    public static void AssignCrew(Building building, params NPC[] workers) =>
        Game.AssignConstructionCrewToBuilding(building.Id, workers.Select(w => w.Id).ToList());

    public static int Amount(Stronghold hold, ResourceType type) =>
        hold.Resources.Find(r => r.Type == type)?.Amount ?? 0;

    public static void SetAmount(Stronghold hold, ResourceType type, int amount)
    {
        var resource = hold.Resources.Find(r => r.Type == type);
        if (resource == null)
        {
            resource = new Resource { Type = type };
            hold.Resources.Add(resource);
        }
        resource.Amount = amount;
        if (type == ResourceType.Gold)
            hold.Treasury = amount;
    }

    public static void AdvanceWeek() => Game.AdvanceWeek();

    public static void AdvanceWeeks(int weeks)
    {
        for (int i = 0; i < weeks; i++)
            Game.AdvanceWeek();
    }

    // ---- Event helpers ----

    /// <summary>
    /// Swaps the on-disk event catalog for the duration of the returned handle.
    /// The service reloads the file on every Find, so writing it is enough.
    /// </summary>
    public static IDisposable UseCatalog(int weeklyChance = 0, params EventDefinition[] events)
    {
        var service = EventCatalogService.GetInstance();
        string path = EventCatalogService.ResolveEditableJsonPath();
        string? original = File.Exists(path) ? File.ReadAllText(path) : null;
        service.Save(new EventCatalog
        {
            WeeklyChancePercent = weeklyChance,
            Events = events.ToList()
        });
        return new CatalogRestore(path, original);
    }

    private sealed class CatalogRestore : IDisposable
    {
        private readonly string _path;
        private readonly string? _original;
        public CatalogRestore(string path, string? original)
        {
            _path = path;
            _original = original;
        }

        public void Dispose()
        {
            if (_original != null)
                File.WriteAllText(_path, _original);
            EventCatalogService.GetInstance().Reload();
        }
    }

    /// <summary>A triggerable catalog event carrying listed effect rows.</summary>
    public static EventDefinition Ev(string name, params EventEffect[] rows) => new()
    {
        Id = "test-" + name.ToLowerInvariant().Replace(' ', '-'),
        Name = name,
        Kind = EventTemplateKind.Miscellaneous,
        Enabled = true,
        Weight = 5,
        Listed = true,
        EffectRows = rows.ToList()
    };

    /// <summary>A listed effect row.</summary>
    public static EventEffect Fx(
        EventEffectKind kind,
        int amount = 0,
        string text = "",
        ResourceType resource = ResourceType.Gold) => new()
    {
        Kind = kind,
        Amount = amount,
        Text = text,
        Resource = resource
    };
}
