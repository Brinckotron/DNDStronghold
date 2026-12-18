using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

/// <summary>
/// Save/load round-trips and old-save migrations: missing lists, missing skill
/// data, and the old single pending event field.
/// </summary>
public class SaveLoadTests : IDisposable
{
    private readonly List<string> _tempFiles = new();

    public void Dispose()
    {
        foreach (string path in _tempFiles)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private string TempPath()
    {
        string path = Path.Combine(Path.GetTempPath(), $"dnd-save-{Guid.NewGuid():N}.stronghold");
        _tempFiles.Add(path);
        return path;
    }

    [Fact]
    public void SaveThenLoad_KeepsTheSameStronghold()
    {
        var hold = Builders.NewHold(
            npcs: new[] { Builders.Peasant("Tam"), Builders.Npc(NPCType.Administrator, "Wren", ("Trade", 3)) },
            buildings: new[] { Builders.CompleteBuilding("Farm", 2, "North Field") },
            gold: 77, food: 150, wood: 40);
        hold.CurrentWeek = 9;
        hold.YearsSinceFoundation = 2;
        hold.Reputation = 12;
        hold.StoryTags = new List<string> { "marked", "bane" };
        hold.PendingDecisions.Add(new PendingStrongholdDecision { EventId = "waiting-one", WeeksWaiting = 2 });
        hold.SyncPendingDecisions();
        string path = TempPath();

        Builders.Game.ExecuteSaveGame(path);
        Assert.True(File.Exists(path));

        Builders.Game.ExecuteLoadGame(path);
        var loaded = Builders.Game.GetCurrentStronghold();

        Assert.Equal(hold.Name, loaded.Name);
        Assert.Equal(9, loaded.CurrentWeek);
        Assert.Equal(2, loaded.YearsSinceFoundation);
        Assert.Equal(12, loaded.Reputation);
        Assert.Equal(77, Builders.Amount(loaded, ResourceType.Gold));
        Assert.Equal(150, Builders.Amount(loaded, ResourceType.Food));
        Assert.Equal(40, Builders.Amount(loaded, ResourceType.Wood));
        Assert.Contains("marked", loaded.StoryTags);
        Assert.Contains("bane", loaded.StoryTags);
        Assert.Equal(hold.NPCs.Select(n => n.Name), loaded.NPCs.Select(n => n.Name));
        Assert.Equal(hold.Buildings.Select(b => b.TypeName), loaded.Buildings.Select(b => b.TypeName));
        Assert.Equal("waiting-one", loaded.PendingEventId);
        Assert.Single(loaded.PendingDecisions);
        Assert.Equal(GameStateService.CurrentSaveVersion, loaded.SaveVersion);
    }

    [Fact]
    public void OldSave_MissingLists_GetDefaults()
    {
        Builders.NewHold(npcs: new[] { Builders.Peasant("Tam") });
        string path = TempPath();
        Builders.Game.ExecuteSaveGame(path);

        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json.Remove("SaveVersion");
        json.Remove("TradeRoutes");
        json.Remove("TradeMarketEvents");
        json.Remove("EnemyFactions");
        File.WriteAllText(path, json.ToJsonString());

        Builders.Game.ExecuteLoadGame(path);
        var loaded = Builders.Game.GetCurrentStronghold();

        Assert.NotNull(loaded.TradeRoutes);
        Assert.NotNull(loaded.TradeMarketEvents);
        Assert.NotEmpty(loaded.EnemyFactions); // combat defaults recreate the bandits
        Assert.Equal(GameStateService.CurrentSaveVersion, loaded.SaveVersion);
    }

    [Fact]
    public void OldSave_NpcWithoutSkills_GetsFullSkillSet()
    {
        Builders.NewHold(npcs: new[] { Builders.Npc(NPCType.Peasant, "Tam", ("Farming", 3)) });
        string path = TempPath();
        Builders.Game.ExecuteSaveGame(path);

        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        foreach (var npc in json["NPCs"]!.AsArray())
            npc!.AsObject().Remove("Skills");
        File.WriteAllText(path, json.ToJsonString());

        Builders.Game.ExecuteLoadGame(path);
        var loaded = Builders.Game.GetCurrentStronghold();

        var tam = loaded.NPCs.First(n => n.Name == "Tam");
        Assert.Equal(20, tam.Skills.Count); // ten basic + ten advanced
        Assert.Equal(0, tam.Skills.First(s => s.Name == "Farming").Level);
    }

    [Fact]
    public void OldSave_SinglePendingEvent_ImportsToList()
    {
        Builders.NewHold();
        string path = TempPath();
        Builders.Game.ExecuteSaveGame(path);

        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json.Remove("SaveVersion");
        json.Remove("PendingDecisions");
        json["PendingEventId"] = "ghost-event";
        json["PendingSettlementId"] = "millcreek";
        File.WriteAllText(path, json.ToJsonString());

        Builders.Game.ExecuteLoadGame(path);
        var loaded = Builders.Game.GetCurrentStronghold();

        var pending = Assert.Single(loaded.PendingDecisions);
        Assert.Equal("ghost-event", pending.EventId);
        Assert.Equal("millcreek", pending.SettlementId);
        Assert.Equal("ghost-event", loaded.PendingEventId);
    }

    [Fact]
    public void SaveFile_IsIndentedJson()
    {
        Builders.NewHold();
        string path = TempPath();

        Builders.Game.ExecuteSaveGame(path);
        string text = File.ReadAllText(path);

        Assert.Contains("\n", text);
        Assert.Equal(1, JsonNode.Parse(text)!["SaveVersion"]!.GetValue<int>());
    }
}
