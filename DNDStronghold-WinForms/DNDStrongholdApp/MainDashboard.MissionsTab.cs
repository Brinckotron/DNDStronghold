using System;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using DNDStrongholdApp.Commands;
using System.Linq;
using DNDStrongholdApp.Forms;
using System.IO;
using System.Text.Json;

namespace DNDStrongholdApp;

public partial class MainDashboard
{
    private void InitializeMissionsTab(TabPage tab)
    {
        // To be implemented
        Label placeholder = new Label();
        placeholder.Text = "Missions tab content will be implemented here";
        placeholder.Dock = DockStyle.Fill;
        placeholder.TextAlign = ContentAlignment.MiddleCenter;
        tab.Controls.Add(placeholder);
    }

    private void RefreshMissionsTab()
    {
        if (_tabControl.TabPages.Count <= TabIndexMissions) return;
        var missionsListView = FindControl<ListView>(_tabControl.TabPages[TabIndexMissions], "MissionsListView");
        if (missionsListView == null) return;

        missionsListView.Items.Clear();
        foreach (var mission in _stronghold.ActiveMissions)
        {
            ListViewItem item = new ListViewItem(mission.Name);
            item.SubItems.Add(mission.Status.ToString());
            item.SubItems.Add($"{mission.WeeksRemaining} weeks");
            item.Tag = mission;
            missionsListView.Items.Add(item);
        }
    }
}
