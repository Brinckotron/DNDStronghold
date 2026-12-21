using System.Text.Json;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using Xunit;
using static DNDStrongholdApp.Tests.Builders;

namespace DNDStrongholdApp.Tests;

public class ResourceForecastTests
{
    [Theory]
    [InlineData(26, 5, 18, 13, 0, 2L, 3L)]
    [InlineData(4, 5, 18, 0, 9, 0L, 1L)]
    [InlineData(13, 0, 13, 0, 0, 1L, 2L)]
    [InlineData(0, 0, 13, 0, 13, 0L, 1L)]
    [InlineData(0, 13, 13, 0, 0, null, null)]
    [InlineData(int.MaxValue, int.MaxValue, 0, 4294967294L, 0, null, null)]
    [InlineData(int.MaxValue, 0, 1, 2147483646, 0, 2147483647L, 2147483648L)]
    public void ConstantRates(int stock, int income, int expense, long projected, long gap, long? weeks, long? first)
    {
        var trend = new ResourceTrend(stock, income, expense);
        Assert.Equal(projected, trend.Projected);
        Assert.Equal(gap, trend.Shortfall);
        Assert.Equal(weeks, trend.CoveredWeeks);
        Assert.Equal(first, trend.FirstGap);
    }

    [Fact]
    public void ExpectedFoodNeverPaysThePreTurnCheckOrChangesDisplayedRates()
    {
        var office = CompleteBuilding("Trade Office");
        var hold = NewHold(buildings: [office], food: 4);
        office.CurrentProject = new Project { Name = "Trade Mission", TimeRemaining = 1,
            ExpectedReturn = [new() { ResourceType = ResourceType.Food, Amount = 100 }] };
        var food = hold.Resources.Single(r => r.Type == ResourceType.Food);
        food.WeeklyConsumption = 18;
        food.WeeklyProduction = 5;
        var before = JsonSerializer.Serialize(hold);
        Assert.True(ResourceForecastService.HasFoodShortage(hold));
        var forecast = ResourceForecastService.Create(hold, ResourceType.Food);
        Assert.True(forecast.FoodShortage);
        Assert.Equal(9, forecast.Trend!.Shortfall);
        Assert.Equal(100, Assert.Single(forecast.Cargo).Expected);
        Assert.Equal(1, forecast.Cargo[0].Weeks);
        Assert.True(ResourceForecastService.HasFoodShortage(hold));
        Assert.Equal(before, JsonSerializer.Serialize(hold));
        office.CurrentProject.ExpectedReturn.Clear();
        Assert.Null(Assert.Single(ResourceForecastService.Create(hold, ResourceType.Food).Cargo).Expected);
        food.Amount = 13;
        Assert.False(ResourceForecastService.Create(hold, ResourceType.Food).FoodShortage);
    }

    [Fact]
    public void CompetitionUsesRemainingPoolNotStartingStock()
    {
        var quarry = CompleteBuilding("Quarry");
        var mine = CompleteBuilding("Mine");
        var a = Peasant("A");
        var b = Peasant("B");
        var hold = NewHold([a, b], [quarry, mine], wood: 2);
        Assign(quarry, a);
        Assign(mine, b);
        Assert.DoesNotContain(UpkeepService.DescribeMaterialGaps(mine, hold), g => g.Short > 0);
        var shortage = Assert.Single(ResourceForecastService.Create(hold, ResourceType.Wood).Shortages);
        Assert.Equal(mine.Id, shortage.Site.Id);
        Assert.True(shortage.Gap.Short > 0);
        Assert.Contains(mine, UpkeepService.ListShutteredBuildings(hold));
    }

    [Fact]
    public void PayrollShortfallIsNotNecessarilyBankruptcy()
    {
        var farm = CompleteBuilding("Farm");
        var worker = Peasant("A");
        var hold = NewHold([worker], [farm], gold: 0);
        Assign(farm, worker);
        var forecast = ResourceForecastService.Create(hold, ResourceType.Gold);
        Assert.True(forecast.Payroll!.HasShortfall);
        Assert.False(forecast.StructuralBankruptcy);
        Assert.True(UpkeepService.HasAnyUpkeepShortfall(hold));
        Assign(farm);
        Assert.True(ResourceForecastService.Create(hold, ResourceType.Gold).StructuralBankruptcy);
    }

    [Fact]
    public void LatestFollowsStockAndExpiringIncomeThenBecomesAnIsolatedSnapshot()
    {
        var hold = NewHold();
        Game.AddStandingAdjustment(new StandingAdjustment { Name = "Tithe", WeeksRemaining = 2,
            ResourceType = ResourceType.Luxury, Amount = 17 });
        AdvanceWeek();
        var first = hold.CurrentWeeklyReport!;
        ResourceForecast Read() => ResourceForecastService.Create(hold, ResourceType.Luxury, first);
        var original = Read();
        Assert.Equal(1, Assert.Single(original.Causes).WeeksLeft);
        SetAmount(hold, ResourceType.Luxury, original.Trend!.Stock + 50);
        Assert.Equal(50, Read().SinceReport);
        Assert.Equal(original.Trend.Projected + 50, Read().Trend!.Projected);
        AdvanceWeek();
        var latest = ResourceForecastService.Create(hold, ResourceType.Luxury, hold.CurrentWeeklyReport);
        Assert.Empty(latest.Causes);
        Assert.Equal(0, latest.Trend!.Production);
        var archived = Read();
        Assert.True(archived.Archived);
        Assert.Equal(original.Trend, archived.Trend);
        Assert.Empty(archived.Causes);
        Assert.Empty(archived.Cargo);
        Assert.Null(archived.SinceReport);
        first.SavedOutlook.Clear();
        Assert.Null(Read().Trend);
    }
}
