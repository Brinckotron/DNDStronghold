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
    private void InitializeResourcesTab(TabPage tab)
    {
        // Create layout panel
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 2;
        layout.RowCount = 2;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F)); // Main list 65%
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F)); // Details 35%
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 70F));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));

        // Create resources list view
        ListView resourcesListView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = true,
            Tag = "ResourcesListView"
        };
        resourcesListView.Columns.AddRange(new[]
        {
            new ColumnHeader { Text = "Resource", Width = 150 },
            new ColumnHeader { Text = "Amount", Width = 100 },
            new ColumnHeader { Text = "Net Change", Width = 100 },
            new ColumnHeader { Text = "Production", Width = 100 },
            new ColumnHeader { Text = "Consumption", Width = 100 }
        });
        // Dynamic column widths (25%, 15%, 20%, 20%, 20%)
        void ResizeResourceColumns(object s, EventArgs e)
        {
            int totalWidth = resourcesListView.ClientSize.Width;
            resourcesListView.Columns[0].Width = (int)(totalWidth * 0.25);
            resourcesListView.Columns[1].Width = (int)(totalWidth * 0.15);
            resourcesListView.Columns[2].Width = (int)(totalWidth * 0.20);
            resourcesListView.Columns[3].Width = (int)(totalWidth * 0.20);
            resourcesListView.Columns[4].Width = (int)(totalWidth * 0.20);
        }
        resourcesListView.Resize += ResizeResourceColumns;
        ResizeResourceColumns(null, null);
        resourcesListView.SelectedIndexChanged += ResourcesListView_SelectedIndexChanged;

        // Create resource details panel
        Panel detailsPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        // Create resource details controls
        GroupBox detailsGroupBox = new GroupBox
        {
            Text = "Resource Details",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };

        // 2 columns: label (right), value (left)
        TableLayoutPanel detailsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 9,
            Padding = new Padding(0),
            Margin = new Padding(0)
        };
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Name
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Amount
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Net Change
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Weekly Production
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F)); // Production Sources
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Weekly Consumption
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F)); // Consumption Sources
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 0F)); // Spacer
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Adjust Button

        var boldFont = new Font(SystemFonts.DefaultFont, FontStyle.Bold);
        Label nameLabel = new Label { Text = "Name:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label amountLabel = new Label { Text = "Current Amount:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label netChangeLabel = new Label { Text = "Net Weekly Change:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label productionLabel = new Label { Text = "Weekly Production:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        Label consumptionLabel = new Label { Text = "Weekly Consumption:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 2, 0, 0), Font = boldFont };
        // Value labels remain unchanged
        Label nameValueLabel = new Label { Text = "", Tag = "ResourceName", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label amountValueLabel = new Label { Text = "", Tag = "ResourceAmount", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label netChangeValueLabel = new Label { Text = "", Tag = "ResourceNetChange", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label productionValueLabel = new Label { Text = "", Tag = "ResourceProduction", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };
        Label consumptionValueLabel = new Label { Text = "", Tag = "ResourceConsumption", AutoSize = true, Margin = new Padding(0, 2, 0, 0) };

        // Production sources list view
        ListView productionSourcesListView = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = true,
            Dock = DockStyle.Fill,
            Tag = "ProductionSourcesListView",
            Margin = new Padding(0, 2, 0, 2)
        };
        productionSourcesListView.Columns.AddRange(new[]
        {
            new ColumnHeader { Text = "Source", Width = 150 },
            new ColumnHeader { Text = "Type", Width = 100 },
            new ColumnHeader { Text = "Amount", Width = 100 }
        });
        void ResizeProductionSourcesColumns(object s, EventArgs e)
        {
            int totalWidth = productionSourcesListView.ClientSize.Width;
            productionSourcesListView.Columns[0].Width = (int)(totalWidth * 0.5);
            productionSourcesListView.Columns[1].Width = (int)(totalWidth * 0.25);
            productionSourcesListView.Columns[2].Width = (int)(totalWidth * 0.25);
        }
        productionSourcesListView.Resize += ResizeProductionSourcesColumns;
        ResizeProductionSourcesColumns(null, null);
        productionSourcesListView.DoubleClick += ProductionSourcesListView_DoubleClick;

        // Consumption sources list view
        ListView consumptionSourcesListView = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = true,
            Dock = DockStyle.Fill,
            Tag = "ConsumptionSourcesListView",
            Margin = new Padding(0, 2, 0, 2)
        };
        consumptionSourcesListView.Columns.AddRange(new[]
        {
            new ColumnHeader { Text = "Source", Width = 150 },
            new ColumnHeader { Text = "Type", Width = 100 },
            new ColumnHeader { Text = "Amount", Width = 100 }
        });
        void ResizeConsumptionSourcesColumns(object s, EventArgs e)
        {
            int totalWidth = consumptionSourcesListView.ClientSize.Width;
            consumptionSourcesListView.Columns[0].Width = (int)(totalWidth * 0.5);
            consumptionSourcesListView.Columns[1].Width = (int)(totalWidth * 0.25);
            consumptionSourcesListView.Columns[2].Width = (int)(totalWidth * 0.25);
        }
        consumptionSourcesListView.Resize += ResizeConsumptionSourcesColumns;
        ResizeConsumptionSourcesColumns(null, null);
        consumptionSourcesListView.DoubleClick += ConsumptionSourcesListView_DoubleClick;

        Button adjustButton = new Button
        {
            Text = "Adjust Amount",
            Width = 120,
            Height = 38,
            Tag = "AdjustResourceButton",
            Margin = new Padding(0, 8, 0, 0),
            Visible = _gameStateService.DMMode
        };
        adjustButton.Click += AdjustResourceButton_Click;

        Button standingButton = new Button
        {
            Text = "Standing income and upkeep",
            Width = 200,
            Height = 38,
            Tag = "StandingAdjustmentsButton",
            Margin = new Padding(8, 8, 0, 0),
            Visible = _gameStateService.DMMode
        };
        standingButton.Click += (_, _) => ShowStandingAdjustments();

        var buttonRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true
        };
        buttonRow.Controls.Add(adjustButton);
        buttonRow.Controls.Add(standingButton);

        // Add controls to details layout (label, value)
        detailsLayout.Controls.Add(nameLabel, 0, 0);
        detailsLayout.Controls.Add(nameValueLabel, 1, 0);
        detailsLayout.Controls.Add(amountLabel, 0, 1);
        detailsLayout.Controls.Add(amountValueLabel, 1, 1);
        detailsLayout.Controls.Add(netChangeLabel, 0, 2);
        detailsLayout.Controls.Add(netChangeValueLabel, 1, 2);
        detailsLayout.Controls.Add(productionLabel, 0, 3);
        detailsLayout.Controls.Add(productionValueLabel, 1, 3);
        detailsLayout.Controls.Add(productionSourcesListView, 0, 4);
        detailsLayout.SetColumnSpan(productionSourcesListView, 2);
        detailsLayout.Controls.Add(consumptionLabel, 0, 5);
        detailsLayout.Controls.Add(consumptionValueLabel, 1, 5);
        detailsLayout.Controls.Add(consumptionSourcesListView, 0, 6);
        detailsLayout.SetColumnSpan(consumptionSourcesListView, 2);
        detailsLayout.Controls.Add(buttonRow, 0, 8);
        detailsLayout.SetColumnSpan(buttonRow, 2);

        detailsGroupBox.Controls.Add(detailsLayout);
        detailsPanel.Controls.Add(detailsGroupBox);

        // Add controls to main layout
        layout.Controls.Add(resourcesListView, 0, 0);
        layout.Controls.Add(detailsPanel, 1, 0);

        tab.Controls.Add(layout);

        // Populate the resources list directly - use the enhanced refresh method
        RefreshResourcesTab();
    }

    private void RefreshResourcesTab()
    {
        var resourcesListView = FindControl<ListView>(_tabControl.TabPages[3], "ResourcesListView");
        if (resourcesListView == null) return;

        // Store selected resource
        Resource selectedResource = null;
        if (resourcesListView.SelectedItems.Count > 0)
        {
            selectedResource = (Resource)resourcesListView.SelectedItems[0].Tag;
        }

        // Note: Production/consumption calculations are updated automatically when game state changes

        // Refresh list with updated data
        resourcesListView.Items.Clear();
        foreach (var resource in _stronghold.Resources)
        {
            var item = new ListViewItem(resource.Type.ToString());
            item.SubItems.Add(resource.Amount.ToString());
            
            // Color-code the net change
            string netChangeText = $"{(resource.NetWeeklyChange >= 0 ? "+" : "")}{resource.NetWeeklyChange}";
            item.SubItems.Add(netChangeText);
            item.SubItems.Add($"+{resource.WeeklyProduction}");
            item.SubItems.Add($"-{resource.WeeklyConsumption}");
            
            // Set color based on net change for the entire row
            if (resource.NetWeeklyChange > 0)
                item.ForeColor = Color.DarkGreen;
            else if (resource.NetWeeklyChange < 0)
                item.ForeColor = Color.DarkRed;
            else
                item.ForeColor = Color.Black;
            
            // Add color to specific sub-items
            item.SubItems[3].ForeColor = Color.Green; // Production in green
            item.SubItems[4].ForeColor = Color.Red; // Consumption in red
            
            item.Tag = resource;
            resourcesListView.Items.Add(item);

            // Restore selection if this was the previously selected resource
            if (selectedResource != null && resource.Type == selectedResource.Type)
            {
                item.Selected = true;
                resourcesListView.EnsureVisible(item.Index);
                // Manually trigger the selection changed event to update details
                ResourcesListView_SelectedIndexChanged(resourcesListView, EventArgs.Empty);
            }
        }
    }

    private void ResourcesListView_SelectedIndexChanged(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count == 0) return;

        Resource selectedResource = (Resource)listView.SelectedItems[0].Tag;
        if (selectedResource == null) return;

        // Update resource details
        Label nameValueLabel = FindControl<Label>(listView.Parent, "ResourceName");
        Label amountValueLabel = FindControl<Label>(listView.Parent, "ResourceAmount");
        Label productionValueLabel = FindControl<Label>(listView.Parent, "ResourceProduction");
        Label consumptionValueLabel = FindControl<Label>(listView.Parent, "ResourceConsumption");
        Label netChangeValueLabel = FindControl<Label>(listView.Parent, "ResourceNetChange");
        ListView productionSourcesListView = FindControl<ListView>(listView.Parent, "ProductionSourcesListView");
        ListView consumptionSourcesListView = FindControl<ListView>(listView.Parent, "ConsumptionSourcesListView");

        if (nameValueLabel != null) 
        {
            // Add resource symbol to name
            string symbol = selectedResource.Type.GetSymbol();
            nameValueLabel.Text = $"{symbol} {selectedResource.Type}";
        }
        
        if (amountValueLabel != null) 
        {
            // Add time estimate if resource is being depleted
            string amountText = selectedResource.Amount.ToString();
            if (selectedResource.NetWeeklyChange < 0 && selectedResource.Amount > 0)
            {
                int weeksUntilEmpty = selectedResource.Amount / Math.Abs(selectedResource.NetWeeklyChange);
                if (weeksUntilEmpty <= 4)
                {
                    amountText += $" (⚠️ {weeksUntilEmpty} weeks left)";
                    amountValueLabel.ForeColor = Color.Red;
                }
                else if (weeksUntilEmpty <= 8)
                {
                    amountText += $" ({weeksUntilEmpty} weeks left)";
                    amountValueLabel.ForeColor = Color.Orange;
                }
                else
                {
                    amountValueLabel.ForeColor = Color.Black;
                }
            }
            else
            {
                amountValueLabel.ForeColor = Color.Black;
            }
            amountValueLabel.Text = amountText;
        }
        
        if (productionValueLabel != null) 
        {
            productionValueLabel.Text = $"+{selectedResource.WeeklyProduction} per week";
            productionValueLabel.ForeColor = selectedResource.WeeklyProduction > 0 ? Color.Green : Color.Gray;
        }
        
        if (consumptionValueLabel != null) 
        {
            consumptionValueLabel.Text = $"-{selectedResource.WeeklyConsumption} per week";
            consumptionValueLabel.ForeColor = selectedResource.WeeklyConsumption > 0 ? Color.Red : Color.Gray;
        }
        
        if (netChangeValueLabel != null)
        {
            int netChange = selectedResource.NetWeeklyChange;
            string changeText = $"{(netChange >= 0 ? "+" : "")}{netChange} per week";
            
            if (netChange > 0)
            {
                changeText += " 📈";
                netChangeValueLabel.ForeColor = Color.Green;
            }
            else if (netChange < 0)
            {
                changeText += " 📉";
                netChangeValueLabel.ForeColor = Color.Red;
            }
            else
            {
                changeText += " ⚖️";
                netChangeValueLabel.ForeColor = Color.Orange;
            }
            
            netChangeValueLabel.Text = changeText;
        }

        // Update production sources list
        if (productionSourcesListView != null)
        {
            productionSourcesListView.Items.Clear();
            var prodSources = (selectedResource.Sources ?? new List<ResourceSource>())
                .Where(s => s.IsProduction).OrderByDescending(s => s.Amount).ToList();
            if (prodSources.Count == 0)
            {
                var placeholder = new ListViewItem("No production sources");
                placeholder.SubItems.Add("None");
                placeholder.SubItems.Add("0");
                placeholder.ForeColor = Color.Gray;
                productionSourcesListView.Items.Add(placeholder);
            }
            else
            {
                foreach (var source in prodSources)
                {
                    var item = new ListViewItem(source.SourceName);
                    
                    // Show building level if it's a building
                    string typeText = source.SourceType.ToString();
                    if (source.SourceType == ResourceSourceType.Standing)
                        typeText = "Income";
                    else if (source.SourceType == ResourceSourceType.Building)
                    {
                        var building = _stronghold.Buildings.Find(b => b.Id == source.SourceId);
                        if (building != null)
                        {
                            int workerCount = building.AssignedWorkers?.Count ?? 0;
                            typeText = $"Building (Lvl {building.Level}, {workerCount} workers)";
                        }
                    }
                    
                    item.SubItems.Add(typeText);
                    item.SubItems.Add($"+{source.Amount}");
                    item.Tag = source; // Store source for potential navigation
                    productionSourcesListView.Items.Add(item);
                }
            }
        }
        // Update consumption sources list
        if (consumptionSourcesListView != null)
        {
            consumptionSourcesListView.Items.Clear();
            var consSources = (selectedResource.Sources ?? new List<ResourceSource>())
                .Where(s => !s.IsProduction).OrderByDescending(s => s.Amount).ToList();
            if (consSources.Count == 0)
            {
                var placeholder = new ListViewItem("No consumption sources");
                placeholder.SubItems.Add("None");
                placeholder.SubItems.Add("0");
                placeholder.ForeColor = Color.Gray;
                consumptionSourcesListView.Items.Add(placeholder);
            }
            else
            {
                foreach (var source in consSources)
                {
                    var item = new ListViewItem(source.SourceName);
                    
                    // Show building level if it's a building
                    string typeText = source.SourceType.ToString();
                    if (source.SourceType == ResourceSourceType.Standing)
                        typeText = "Upkeep";
                    else if (source.SourceType == ResourceSourceType.Building)
                    {
                        var building = _stronghold.Buildings.Find(b => b.Id == source.SourceId);
                        if (building != null)
                        {
                            int workerCount = building.AssignedWorkers?.Count ?? 0;
                            typeText = $"Building (Lvl {building.Level}, {workerCount} workers)";
                        }
                    }
                    else if (source.SourceType == ResourceSourceType.Manual && source.SourceId == "NPCs")
                    {
                        typeText = $"Population ({_stronghold.NPCs.Count} NPCs)";
                    }
                    
                    item.SubItems.Add(typeText);
                    item.SubItems.Add($"-{source.Amount}");
                    item.Tag = source; // Store source for potential navigation
                    consumptionSourcesListView.Items.Add(item);
                }
            }
        }
    }

    private void ProductionSourcesListView_DoubleClick(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count == 0) return;

        var source = (ResourceSource)listView.SelectedItems[0].Tag;
        if (source == null) return;

        if (source.SourceType == ResourceSourceType.Standing && _gameStateService.DMMode)
        {
            ShowStandingAdjustments();
            return;
        }

        // Navigate to building if it's a building source
        if (source.SourceType == ResourceSourceType.Building)
        {
            ShowBuildingInTab(source.SourceId);
        }
    }

    private void ConsumptionSourcesListView_DoubleClick(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count == 0) return;

        var source = (ResourceSource)listView.SelectedItems[0].Tag;
        if (source == null) return;

        if (source.SourceType == ResourceSourceType.Standing && _gameStateService.DMMode)
        {
            ShowStandingAdjustments();
            return;
        }

        // Navigate to building if it's a building source
        if (source.SourceType == ResourceSourceType.Building)
        {
            ShowBuildingInTab(source.SourceId);
        }
        // For NPCs, could potentially navigate to NPCs tab
        else if (source.SourceType == ResourceSourceType.Manual && source.SourceId == "NPCs")
        {
            _tabControl.SelectedIndex = 2; // NPCs tab
        }
    }

    private void AdjustResourceButton_Click(object sender, EventArgs e)
    {
        // Try to find the ListView by going up the control hierarchy to the tab page
        Control current = (Button)sender;
        TabPage resourcesTab = null;
        
        // Navigate up to find the TabPage
        while (current != null && !(current is TabPage))
        {
            current = current.Parent;
        }
        resourcesTab = current as TabPage;
        
        ListView resourcesListView = null;
        if (resourcesTab != null)
        {
            resourcesListView = FindControl<ListView>(resourcesTab, "ResourcesListView");
        }
        
        if (resourcesListView == null || resourcesListView.SelectedItems.Count == 0)
        {
            MessageBox.Show("Please select a resource first.", "No Resource Selected", 
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Resource selectedResource = (Resource)resourcesListView.SelectedItems[0].Tag;
        if (selectedResource == null) return;

        using (var dialog = new NumericInputDialog(
            $"Adjust {selectedResource.Type} Amount",
            "New Amount:",
            0,
            10000,
            selectedResource.Amount))
        {
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                // Use command to modify resource
                int difference = dialog.Value - selectedResource.Amount;
                var command = new ModifyResourceCommand(_gameStateService, selectedResource.Type, difference);
                _gameStateService.GetCommandInvoker().ExecuteCommand(command);

                // Injected gold can lift bankruptcy without waiting for Next Turn.
                if (selectedResource.Type == ResourceType.Gold)
                    _gameStateService.TryClearBankruptcyFromCoffers();

                RefreshResourcesTab();
                _gameStateService.OnGameStateChanged();
            }
        }
    }

    private void ShowResourceInTab(ResourceType resourceType)
    {
        // Find the Resources tab
        for (int i = 0; i < _tabControl.TabPages.Count; i++)
        {
            if (_tabControl.TabPages[i].Text == "Resources")
            {
                _tabControl.SelectedIndex = i;
                // Find the resources list view
                ListView resourcesListView = FindControl<ListView>(_tabControl.TabPages[i], "ResourcesListView");
                if (resourcesListView != null)
                {
                    foreach (ListViewItem item in resourcesListView.Items)
                    {
                        var resource = (Resource)item.Tag;
                        if (resource.Type == resourceType)
                        {
                            item.Selected = true;
                            item.Focused = true;
                            resourcesListView.Select();
                            resourcesListView.EnsureVisible(item.Index);
                            break;
                        }
                    }
                }
                break;
            }
        }
    }
}
