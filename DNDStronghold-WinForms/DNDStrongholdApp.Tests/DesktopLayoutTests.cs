using System.Drawing;
using Xunit;

namespace DNDStrongholdApp.Tests;

public class DesktopLayoutTests
{
    [Fact]
    public void LaptopTaskbarTakesPrecedenceOverDashboardMinimum()
    {
        var work = new Rectangle(0, 48, 1366, 720);
        var bounds = DesktopLayout.Fit(work, new Size(1440, 960), new Size(1200, 800), work);
        Assert.Equal(work, bounds);
    }

    [Fact]
    public void EdgeDialogStaysOnOwnersLeftHandMonitor()
    {
        var work = new Rectangle(-1920, 0, 1920, 1020);
        var owner = new Rectangle(-800, 420, 1200, 800);
        var bounds = DesktopLayout.Fit(work, new Size(1150, 850), new Size(950, 700), owner);
        Assert.Equal(new Rectangle(-1150, 170, 1150, 850), bounds);
    }

    [Fact]
    public void LegacySmallWindowGrowsAroundItsCenterWithoutLeavingWorkArea()
    {
        var work = new Rectangle(0, 0, 1920, 1020);
        var saved = new Rectangle(1100, 300, 800, 600);
        var bounds = DesktopLayout.Fit(work, saved.Size, new Size(1200, 800), saved);
        Assert.Equal(new Rectangle(720, 200, 1200, 800), bounds);
    }
}
