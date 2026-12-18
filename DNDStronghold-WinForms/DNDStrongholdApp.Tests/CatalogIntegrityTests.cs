using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// The shipped data files must be self-consistent: real skill and resource
/// names, worker slots for every level, live event/destination references.
/// Every story phrase parse is covered separately in EventTextTests.
/// </summary>
public class CatalogIntegrityTests
{
    private static readonly HashSet<string> NpcSkills = new(StringComparer.OrdinalIgnoreCase)
    {
        "Labor", "Survival", "Construction", "Farming", "Combat", "Perception",
        "Crafting", "Research", "Lore", "Trade",
        "Stoneworking", "Mining", "Medicine", "Alchemy", "Jewelcrafting",
        "Smithing", "Arcana", "Faith", "Connections", "Administration"
    };

    private static BuildingData Buildings =>
        BuildingTypeService.GetInstance().GetBuildingData();

    private static EventCatalog Events =>
        EventCatalogService.GetInstance().GetCatalog();

    private static IReadOnlyList<TradeDestination> Destinations =>
        TradeDestinationService.GetInstance().GetDestinations();

    // ---- Buildings ----

    [Fact]
    public void EveryBuilding_HasSlotsForEveryLevel()
    {
        foreach (var building in Buildings.buildings)
        {
            for (int level = 1; level <= building.maxLevel; level++)
            {
                Assert.Contains(building.workerSlotsScaling, s => s.level == level);
            }
        }
    }

    [Fact]
    public void EveryBuilding_UsesKnownSkills()
    {
        foreach (var building in Buildings.buildings)
        {
            foreach (string skill in new[] { building.primarySkill, building.secondarySkill, building.tertiarySkill })
            {
                if (!string.IsNullOrWhiteSpace(skill))
                    Assert.True(NpcSkills.Contains(skill),
                        $"{building.type} lists unknown skill '{skill}'");
            }
            foreach (var project in building.availableProjects)
            {
                foreach (string skill in project.bonusSkills ?? new List<string>())
                {
                    Assert.True(NpcSkills.Contains(skill),
                        $"{building.type}/{project.projectName} lists unknown skill '{skill}'");
                }
            }
        }
    }

    [Fact]
    public void EveryBuilding_UsesKnownResources()
    {
        void Check(string context, string? name) =>
            Assert.True(Enum.TryParse<ResourceType>(name, true, out _), $"{context} uses unknown resource '{name}'");

        foreach (var building in Buildings.buildings)
        {
            foreach (var entry in building.constructionCost) Check(building.type, entry.resourceType);
            foreach (var level in building.productionScaling)
                foreach (var entry in level.resources) Check(building.type, entry.resourceType);
            foreach (var entry in building.upkeepScaling) Check(building.type, entry.resourceType);
            foreach (var entry in building.productionUpkeepScaling) Check(building.type, entry.resourceType);
            foreach (var entry in building.workerProductionBonus)
            {
                Check(building.type, entry.resourceType);
                Assert.False(string.IsNullOrWhiteSpace(entry.skill),
                    $"{building.type} has a worker bonus with no skill");
            }
            foreach (var project in building.availableProjects)
            {
                foreach (var entry in project.initialCost) Check($"{building.type}/{project.projectName}", entry.resourceType);
                foreach (var entry in project.successYield) Check($"{building.type}/{project.projectName}", entry.resourceType);
            }
        }
    }

    [Fact]
    public void EveryProject_HasValidSettings()
    {
        foreach (var building in Buildings.buildings)
        {
            foreach (var project in building.availableProjects)
            {
                Assert.False(string.IsNullOrWhiteSpace(project.projectName));
                // Route-driven projects take their length from the destination's distance.
                bool routeDriven = project.projectName is "Trade Mission" or "Establish Trade Route";
                if (routeDriven)
                    Assert.True(project.durationWeeks >= 0, $"{project.projectName} has negative duration");
                else
                    Assert.True(project.durationWeeks > 0, $"{project.projectName} has no duration");
                Assert.True(project.minWorkers >= 0 && (project.maxWorkers <= 0 || project.maxWorkers >= project.minWorkers),
                    $"{project.projectName} worker range is impossible");
                Assert.True(Enum.TryParse<ProjectOutcomeType>(project.outcomeType, true, out _),
                    $"{project.projectName} outcome '{project.outcomeType}'");
                Assert.True(Enum.TryParse<ProjectRollMode>(project.roll, true, out _),
                    $"{project.projectName} roll '{project.roll}'");
            }
        }
    }

    [Fact]
    public void ExactlyOneCentralBuilding()
    {
        var central = Buildings.buildings.Where(b => b.isCentralBuilding).ToList();
        Assert.Single(central);
        Assert.Equal("Keep", central[0].type);
    }

    // ---- Events ----

    [Fact]
    public void EveryEvent_HasUniqueId()
    {
        var ids = Events.Events.Select(e => e.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void EveryLinkedEvent_Exists()
    {
        var ids = Events.Events.Select(e => e.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        void Check(string? eventId, string context) =>
            Assert.True(string.IsNullOrWhiteSpace(eventId) || ids.Contains(eventId.Trim()),
                $"{context} points at missing event '{eventId}'");

        foreach (var ev in Events.Events)
        {
            ev.Normalize();
            foreach (var follow in ev.FollowUps) Check(follow.EventId, ev.Name);
            Check(ev.Arrival?.LeaveEventId, ev.Name);
            foreach (var row in ev.EffectRows.Concat(ev.OngoingEffectRows))
            {
                if (row.Kind == EventEffectKind.FollowUp) Check(row.Text, ev.Name);
                Check(row.Arrivals?.LeaveEventId, ev.Name);
            }
            foreach (var choice in ev.Choices)
            {
                foreach (var follow in choice.FollowUps) Check(follow.EventId, $"{ev.Name}/{choice.Label}");
                foreach (var row in choice.EffectRows)
                {
                    if (row.Kind == EventEffectKind.FollowUp) Check(row.Text, $"{ev.Name}/{choice.Label}");
                    Check(row.Arrivals?.LeaveEventId, $"{ev.Name}/{choice.Label}");
                }
            }
        }
    }

    [Fact]
    public void EveryChoice_HasAnId()
    {
        foreach (var ev in Events.Events)
        {
            ev.Normalize();
            foreach (var choice in ev.Choices)
            {
                Assert.False(string.IsNullOrWhiteSpace(choice.Id),
                    $"{ev.Name} has a choice with no id");
            }
        }
    }

    [Fact]
    public void EveryNamedType_Exists()
    {
        var buildingTypes = Buildings.buildings.Select(b => b.type).ToHashSet(StringComparer.OrdinalIgnoreCase);

        void CheckConditions(string context, IEnumerable<EventCondition> rows)
        {
            foreach (var row in rows)
            {
                switch (row.Kind)
                {
                    case EventConditionKind.Building:
                    case EventConditionKind.BuildingReady:
                        Assert.True(buildingTypes.Contains(row.Text),
                            $"{context} wants building '{row.Text}'");
                        break;
                    case EventConditionKind.People:
                        // Empty text means "any NPC" — a count-only gate.
                        if (string.IsNullOrEmpty(row.Text)) break;
                        Assert.True(Enum.TryParse<NPCType>(row.Text, true, out _),
                            $"{context} wants person type '{row.Text}'");
                        break;
                }
            }
        }

        foreach (var ev in Events.Events)
        {
            ev.Normalize();
            CheckConditions(ev.Name, ev.Conditions.Items);
            foreach (var group in ev.EffectGroups.Concat(ev.OngoingEffectGroups))
                CheckConditions($"{ev.Name}/{group.Name}", group.Conditions);
            foreach (var row in ev.EffectRows.Concat(ev.OngoingEffectRows))
                CheckConditions($"{ev.Name}/{row.Kind}", row.Conditions);
            foreach (var choice in ev.Choices)
            {
                CheckConditions($"{ev.Name}/{choice.Label}", choice.Conditions);
                foreach (var group in choice.EffectGroups)
                    CheckConditions($"{ev.Name}/{choice.Label}/{group.Name}", group.Conditions);
            }
        }
    }

    [Fact]
    public void WeeklyChance_IsInRange()
    {
        Assert.InRange(Events.WeeklyChancePercent, 0, 100);
    }

    // ---- Destinations ----

    [Fact]
    public void EveryDestination_IsUsable()
    {
        var destinations = Destinations;
        Assert.NotEmpty(destinations);
        Assert.Equal(destinations.Count, destinations.Select(d => d.Id).Distinct().Count());
        foreach (var destination in destinations)
        {
            Assert.True(destination.DistanceWeeks >= 1, $"{destination.Name} has no distance");
            foreach (var rate in destination.Resources)
            {
                Assert.True(rate.BuyRate >= 0 && rate.SellRate >= 0
                    && rate.TargetBuyRate >= 0 && rate.TargetSellRate >= 0,
                    $"{destination.Name}/{rate.ResourceType} has a negative rate");
            }
        }
    }

    // ---- Names, bios, test stronghold ----

    [Fact]
    public void NameData_IsNotEmpty()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "Names.json");
        var names = JsonSerializer.Deserialize<NameData>(File.ReadAllText(path));

        Assert.NotNull(names);
        Assert.NotEmpty(names!.MaleNames);
        Assert.NotEmpty(names.FemaleNames);
        Assert.NotEmpty(names.Surnames);
    }

    [Fact]
    public void BioData_IsNotEmpty()
    {
        var sections = new BioGeneratorService().GetFilteredSectionData(Builders.Peasant("Sam"));

        foreach (var section in new[] { "Background", "Personality", "Appearance", "Motivation" })
        {
            Assert.NotEmpty(sections[section]);
        }
    }

    [Fact]
    public void TestStrongholdFile_Loads()
    {
        Builders.NewHold();

        Builders.Game.LoadTestStrongholdData();
        var hold = Builders.Game.GetCurrentStronghold();

        Assert.NotNull(hold);
        Assert.NotEmpty(hold.Buildings);
        Assert.NotEmpty(hold.NPCs);
    }
}
