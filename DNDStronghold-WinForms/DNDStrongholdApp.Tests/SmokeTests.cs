using System.IO;
using System.Text.Json;
using DNDStrongholdApp.Services;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class SmokeTests
{
    [Fact]
    public void FixtureDataIsCopiedNextToTestAssembly()
    {
        var dataDir = Path.Combine(AppContext.BaseDirectory, "Data");

        Assert.True(File.Exists(Path.Combine(dataDir, "BuildingData.json")), "Data/BuildingData.json missing from test output");
        Assert.True(File.Exists(Path.Combine(dataDir, "EventData.json")), "Data/EventData.json missing from test output");
        Assert.True(File.Exists(Path.Combine(dataDir, "TradeDestinations.json")), "Data/TradeDestinations.json missing from test output");
    }

    [Fact]
    public void BuildingTypeServiceLoadsFixtureCatalog()
    {
        var service = BuildingTypeService.GetInstance();
        var data = service.GetBuildingData();

        Assert.NotNull(data);
        Assert.NotEmpty(data.buildings);
    }
}
