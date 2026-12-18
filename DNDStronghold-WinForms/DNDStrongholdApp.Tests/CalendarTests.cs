using DNDStrongholdApp.Models;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class CalendarTests
{
    [Fact]
    public void SeasonChanges_Every13Weeks()
    {
        var hold = new Stronghold();
        Assert.Equal(Season.Spring, hold.CurrentSeason);

        Advance(hold, 12);
        Assert.Equal(Season.Spring, hold.CurrentSeason); // still spring at week 12

        Advance(hold, 1); // week 13
        Assert.Equal(Season.Summer, hold.CurrentSeason);

        Advance(hold, 13); // week 26
        Assert.Equal(Season.Fall, hold.CurrentSeason);

        Advance(hold, 13); // week 39
        Assert.Equal(Season.Winter, hold.CurrentSeason);
    }

    [Fact]
    public void YearAdvances_OnReturnToSpring()
    {
        var hold = new Stronghold();
        Assert.Equal(0, hold.YearsSinceFoundation);

        Advance(hold, 52); // four seasons
        Assert.Equal(Season.Spring, hold.CurrentSeason);
        Assert.Equal(1, hold.YearsSinceFoundation);

        Advance(hold, 52);
        Assert.Equal(2, hold.YearsSinceFoundation);
    }

    private static void Advance(Stronghold hold, int weeks)
    {
        for (int i = 0; i < weeks; i++)
            hold.AdvanceWeek();
    }
}
