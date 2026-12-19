using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace DNDStrongholdApp;

public partial class MainDashboard
{
    private sealed record Placement(int X, int Y, int Width, int Height, bool Maximized);

    private void ConfigureWindow()
    {
        var minimum = new Size(1200, 800);
        var preferred = new Size(1440, 960);
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Application.ProductName ?? "DNDStrongholdApp");
        string path = Path.Combine(folder, "window.json");
        Placement? saved = null;
        try
        {
            if (File.Exists(path))
                saved = JsonSerializer.Deserialize<Placement>(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Unavailable preferences should never block opening a campaign.
        }

        var previous = saved == null ? Rectangle.Empty : new Rectangle(saved.X, saved.Y, saved.Width, saved.Height);
        var area = Screen.FromRectangle(previous).WorkingArea;
        bool restore = area.IntersectsWith(previous);
        StartPosition = FormStartPosition.Manual;
        MinimumSize = DesktopLayout.Fit(area, minimum, minimum, area).Size;
        Bounds = DesktopLayout.Fit(area, restore ? previous.Size : preferred, minimum, restore ? previous : area);
        bool maximized = saved?.Maximized ?? false;
        if (maximized) WindowState = FormWindowState.Maximized;
        Resize += (_, _) =>
        {
            if (WindowState != FormWindowState.Minimized)
                maximized = WindowState == FormWindowState.Maximized;
        };
        LocationChanged += (_, _) =>
        {
            if (WindowState != FormWindowState.Normal) return;
            var work = Screen.FromControl(this).WorkingArea;
            var limit = DesktopLayout.Fit(work, minimum, minimum, work).Size;
            if (MinimumSize != limit) MinimumSize = limit;
        };
        FormClosed += (_, _) =>
        {
            var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            var placement = new Placement(bounds.X, bounds.Y, bounds.Width, bounds.Height, maximized);
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(path, JsonSerializer.Serialize(placement));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        };
    }
}
