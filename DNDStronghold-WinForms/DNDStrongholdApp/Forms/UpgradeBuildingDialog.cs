using System;
using System.Windows.Forms;
using System.Drawing;
using DNDStrongholdApp.Models;
using System.Collections.Generic;
using System.Linq;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    public class UpgradeBuildingDialog : Form
    {
        private readonly Building _building;
        private Button _upgradeButton;
        private readonly GameStateService _gameStateService;

        public UpgradeBuildingDialog(Building building)
        {
            _building = building;
            _gameStateService = GameStateService.GetInstance();
            InitializeComponents();
            UpdateUpgradeButtonState();
        }

        private void InitializeComponents()
        {
            this.Text = $"Upgrade {_building.Name}";
            DesktopLayout.Dialog(this, new Size(560, 540), new Size(460, 380));

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(10)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var buildingDataForHeader = BuildingTypeService.GetInstance().GetBuildingData();
            var headerInfo = buildingDataForHeader.buildings.Find(b => b.type == _building.TypeName);
            int maxLevel = headerInfo?.maxLevel ?? _building.Level;
            Label headerLabel = new Label
            {
                Text = $"{_building.TypeName}: Level {_building.Level} → {Math.Min(_building.Level + 1, maxLevel)} (max {maxLevel})",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            // Costs section
            GroupBox costsGroup = new GroupBox
            {
                Text = "Upgrade Costs (needed · in stock)",
                Dock = DockStyle.Fill,
                AutoSize = true
            };

            FlowLayoutPanel costsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Padding = new Padding(4)
            };

            var upgradeCosts = _building.CalculateUpgradeCosts();
            foreach (var cost in upgradeCosts)
            {
                var resource = _gameStateService.GetCurrentStronghold().Resources.Find(r => r.Type == cost.ResourceType);
                bool hasEnough = resource != null && resource.Amount >= cost.Amount;

                Label costLabel = new Label
                {
                    Text = $"{cost.ResourceType}: {cost.Amount} needed · {resource?.Amount ?? 0} in stock",
                    ForeColor = hasEnough ? Color.Green : Color.Red,
                    AutoSize = true,
                    Margin = new Padding(0, 2, 0, 2)
                };
                costsPanel.Controls.Add(costLabel);
            }

            costsGroup.Controls.Add(costsPanel);

            // Effects section
            GroupBox effectsGroup = new GroupBox
            {
                Text = "Upgrade Effects",
                Dock = DockStyle.Fill
            };

            FlowLayoutPanel effectsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(4)
            };

            // Get building info from BuildingData.json
            var buildingData = BuildingTypeService.GetInstance().GetBuildingData();
            if (buildingData.buildings.Count > 0)
            {
                var buildingInfo = buildingData.buildings.Find(b => b.type == _building.TypeName);
                
                if (buildingInfo != null && _building.Level < buildingInfo.maxLevel)
                {
                    // Worker slots scaling
                    var currentLevelSlots = buildingInfo.workerSlotsScaling
                        .FirstOrDefault(w => w.level == _building.Level)?.workerSlots ?? 1;
                    var nextLevelSlots = buildingInfo.workerSlotsScaling
                        .FirstOrDefault(w => w.level == _building.Level + 1)?.workerSlots ?? 1;
                    
                    if (nextLevelSlots > currentLevelSlots)
                    {
                        Label slotLabel = new Label
                        {
                            Text = $"Worker Slots: +{nextLevelSlots - currentLevelSlots}",
                            AutoSize = true
                        };
                        effectsPanel.Controls.Add(slotLabel);
                    }

                    int currentDefense = CombatService.GetCatalogDefenseForLevel(_building.TypeName, _building.Level);
                    int nextDefense = CombatService.GetCatalogDefenseForLevel(_building.TypeName, _building.Level + 1);
                    if (nextDefense != currentDefense)
                    {
                        int boost = nextDefense - currentDefense;
                        string sign = boost > 0 ? "+" : "";
                        effectsPanel.Controls.Add(new Label
                        {
                            Text = $"Defense: {currentDefense} → {nextDefense} ({sign}{boost})",
                            AutoSize = true
                        });
                    }

                    // Production scaling
                    var currentProduction = buildingInfo.productionScaling
                        .FirstOrDefault(p => p.level == _building.Level)?.resources ?? new List<ResourceScaling>();
                    var nextProduction = buildingInfo.productionScaling
                        .FirstOrDefault(p => p.level == _building.Level + 1)?.resources ?? new List<ResourceScaling>();

                    // Show both changed and new production resources
                    foreach (var nextProd in nextProduction)
                    {
                        var currentProd = currentProduction.FirstOrDefault(c => c.resourceType == nextProd.resourceType);
                        if (currentProd == null)
                        {
                            // New resource that wasn't produced before
                            Label prodLabel = new Label
                            {
                                Text = $"{nextProd.resourceType} per worker: 0 → {nextProd.perWorkerValue} (New!)",
                                AutoSize = true
                            };
                            effectsPanel.Controls.Add(prodLabel);
                        }
                        else if (nextProd.perWorkerValue != currentProd.perWorkerValue)
                        {
                            // Changed production value
                            Label prodLabel = new Label
                            {
                                Text = $"{nextProd.resourceType} per worker: {currentProd.perWorkerValue} → {nextProd.perWorkerValue}",
                                AutoSize = true
                            };
                            effectsPanel.Controls.Add(prodLabel);
                        }
                    }

                    // Upkeep changes
                    var currentUpkeep = buildingInfo.upkeepScaling
                        .Where(u => u.level == _building.Level)
                        .ToList();
                    var nextUpkeep = buildingInfo.upkeepScaling
                        .Where(u => u.level == _building.Level + 1)
                        .ToList();

                    // Show both changed and new upkeep resources
                    foreach (var nextUp in nextUpkeep)
                    {
                        var currentUp = currentUpkeep.FirstOrDefault(c => c.resourceType == nextUp.resourceType);
                        if (currentUp == null)
                        {
                            Label upkeepLabel = new Label
                            {
                                Text = $"{nextUp.resourceType} base upkeep: 0 → {nextUp.baseValue} (New!)",
                                AutoSize = true
                            };
                            effectsPanel.Controls.Add(upkeepLabel);
                        }
                        else if (nextUp.baseValue != currentUp.baseValue)
                        {
                            Label upkeepLabel = new Label
                            {
                                Text = $"{nextUp.resourceType} base upkeep: {currentUp.baseValue} → {nextUp.baseValue}",
                                AutoSize = true
                            };
                            effectsPanel.Controls.Add(upkeepLabel);
                        }
                    }

                    var currentProductionUpkeep = buildingInfo.productionUpkeepScaling?
                        .Where(u => u.level == _building.Level)
                        .ToList() ?? new List<ProductionUpkeepValue>();
                    var nextProductionUpkeep = buildingInfo.productionUpkeepScaling?
                        .Where(u => u.level == _building.Level + 1)
                        .ToList() ?? new List<ProductionUpkeepValue>();
                    foreach (var nextProdUp in nextProductionUpkeep)
                    {
                        var currentProdUp = currentProductionUpkeep.FirstOrDefault(c => c.resourceType == nextProdUp.resourceType);
                        if (currentProdUp == null)
                        {
                            effectsPanel.Controls.Add(new Label
                            {
                                Text = $"{nextProdUp.resourceType} production upkeep: {nextProdUp.RateText} (New!)",
                                AutoSize = true
                            });
                        }
                        else if (nextProdUp.amount != currentProdUp.amount || nextProdUp.perWorkers != currentProdUp.perWorkers)
                        {
                            effectsPanel.Controls.Add(new Label
                            {
                                Text = $"{nextProdUp.resourceType} production upkeep: {currentProdUp.RateText} → {nextProdUp.RateText}",
                                AutoSize = true
                            });
                        }
                    }

                    // New available projects
                    var newProjects = buildingInfo.availableProjects
                        .Where(p => p.minLevel == _building.Level + 1)
                        .ToList();

                    if (newProjects.Any())
                    {
                        Label projectsLabel = new Label
                        {
                            Text = "New Projects Available:",
                            AutoSize = true
                        };
                        effectsPanel.Controls.Add(projectsLabel);

                        foreach (var project in newProjects)
                        {
                            Label projectLabel = new Label
                            {
                                Text = $"  • {project.projectName}",
                                AutoSize = true,
                                Margin = new Padding(10, 0, 0, 0)
                            };
                            effectsPanel.Controls.Add(projectLabel);
                        }
                    }
                }
            }

            effectsGroup.Controls.Add(effectsPanel);

            // Buttons
            Button cancelButton = new Button
            {
                Text = "Cancel",
                DialogResult = DialogResult.Cancel
            };

            _upgradeButton = new Button
            {
                Text = "Upgrade",
                DialogResult = DialogResult.OK
            };

            var buttonPanel = DesktopLayout.Actions(cancelButton, _upgradeButton);

            // Add all sections to main layout
            layout.Controls.Add(headerLabel, 0, 0);
            layout.Controls.Add(costsGroup, 0, 1);
            layout.Controls.Add(effectsGroup, 0, 2);
            layout.Controls.Add(buttonPanel, 0, 3);

            this.Controls.Add(layout);
            this.AcceptButton = _upgradeButton;
            this.CancelButton = cancelButton;
        }

        private void UpdateUpgradeButtonState()
        {
            bool canAfford = true;
            var stronghold = _gameStateService.GetCurrentStronghold();
            var upgradeCosts = _building.CalculateUpgradeCosts();
            foreach (var cost in upgradeCosts)
            {
                var resource = stronghold.Resources.Find(r => r.Type == cost.ResourceType);
                if (resource == null || resource.Amount < cost.Amount)
                {
                    canAfford = false;
                    break;
                }
            }

            // Also check if building is at max level
            var buildingData = BuildingTypeService.GetInstance().GetBuildingData();
            if (buildingData.buildings.Count > 0)
            {
                var buildingInfo = buildingData.buildings.Find(b => b.type == _building.TypeName);
                if (buildingInfo != null && _building.Level >= buildingInfo.maxLevel)
                {
                    canAfford = false;
                }
            }

            _upgradeButton.Enabled = canAfford;
        }
    }
} 