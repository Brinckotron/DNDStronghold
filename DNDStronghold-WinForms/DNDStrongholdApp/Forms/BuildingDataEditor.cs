using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    public partial class BuildingDataEditor : Form
    {
        private BuildingData buildingData;
        private string jsonPath;
        private BuildingInfo currentBuilding;

        // Add class-level fields for controls
        private ComboBox buildingTypeCombo;
        private NumericUpDown numRequiredConstructionPoints;
        private NumericUpDown numMaxLevel;
        private DataGridView dgvWorkerSlotsScaling;
        private DataGridView dgvDefenseScaling;
        private DataGridView dgvProductionScaling;
        private DataGridView dgvUpkeepScaling;
        private DataGridView dgvProductionUpkeep;
        private ComboBox primarySkillCombo;
        private ComboBox secondarySkillCombo;
        private ComboBox tertiarySkillCombo;
        private DataGridView projectsDataGrid;
        private DataGridView dgvConstructionCost;
        private DataGridView dgvWorkerBonus;
        private CheckBox isEssentialCheckbox;
        private NumericUpDown numRequiredKeepLevel;

        public BuildingDataEditor()
        {
            InitializeComponent();
            // Always use the source Data directory relative to the project
            // From bin/Debug/net8.0-windows back to project root is 3 levels up
            string projectRoot = Directory.GetParent(AppDomain.CurrentDomain.BaseDirectory)?.Parent?.Parent?.FullName;
            if (projectRoot != null && Directory.Exists(Path.Combine(projectRoot, "Data")))
            {
                jsonPath = Path.Combine(projectRoot, "Data", "BuildingData.json");
            }
            else
            {
                // Fallback to current directory structure
                jsonPath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "BuildingData.json");
            }
            LoadBuildingData();
            InitializeUI();
            this.Resize += BuildingDataEditor_Resize;
        }

        private void BuildingDataEditor_Resize(object sender, EventArgs e)
        {
            int margin = 10;
            // Find the bottom of the top controls (basicPropertiesPanel)
            int topControlsBottom = 0;
            foreach (Control ctrl in this.Controls)
            {
                if (ctrl.Name == "basicPropertiesPanel")
                {
                    topControlsBottom = ctrl.Bottom;
                    break;
                }
            }
            if (topControlsBottom == 0 && this.Controls.Count > 1)
                topControlsBottom = this.Controls[1].Bottom; // fallback

            // Find scalingPanel and saveButton
            Panel scalingPanel = null;
            Button saveButton = null;
            foreach (Control ctrl in this.Controls)
            {
                if (ctrl is Panel && ctrl.Controls.Count > 0 && ctrl.Controls[0] is Label && ((Label)ctrl.Controls[0]).Text.StartsWith("Level-based"))
                    scalingPanel = (Panel)ctrl;
                if (ctrl is Button && ((Button)ctrl).Text.Contains("Save"))
                    saveButton = (Button)ctrl;
            }
            if (scalingPanel == null || saveButton == null) return;

            int saveButtonHeight = saveButton.Height;
            int availableHeight = this.ClientSize.Height - topControlsBottom - saveButtonHeight - 3 * margin;

            scalingPanel.Location = new Point(10, topControlsBottom + margin);
            scalingPanel.Size = new Size(this.ClientSize.Width - 20, availableHeight);

            saveButton.Location = new Point(10, scalingPanel.Bottom + margin);
        }

        private void InitializeUI()
        {
            this.Text = "Building Data Editor";
            this.Size = new Size(1000, 800);

            // Building Type Selection Panel
            var buildingTypePanel = new Panel
            {
                Location = new Point(10, 10),
                Size = new Size(960, 40)
            };

            var buildingTypeLabel = new Label { Text = "Building Type:", Location = new Point(0, 7) };
            buildingTypeCombo = new ComboBox
            {
                Location = new Point(120, 4),
                Width = 200,
                DropDownStyle = ComboBoxStyle.DropDown // Allow typing new entries
            };
            
            // Load building types from BuildingTypeService
            var buildingTypeService = BuildingTypeService.GetInstance();
            var availableTypes = buildingTypeService.GetAvailableBuildingTypes();
            buildingTypeCombo.Items.AddRange(availableTypes.ToArray());
            
            buildingTypeCombo.SelectedIndexChanged += (s, e) =>
            {
                cmbBuildingType_SelectedIndexChanged(s, e);
            };

            // Add "Add New Type" button
            var addTypeButton = new Button
            {
                Text = "Add New Type",
                Location = new Point(330, 3),
                Size = new Size(100, 25)
            };
            addTypeButton.Click += AddNewBuildingType_Click;

            buildingTypePanel.Controls.AddRange(new Control[] { buildingTypeLabel, buildingTypeCombo, addTypeButton });

            // Basic Properties Panel
            var basicPropertiesPanel = new Panel
            {
                Name = "basicPropertiesPanel",
                Location = new Point(10, 60),
                Size = new Size(960, 100)
            };

            // Required Construction Points
            var constructionPointsLabel = new Label { Text = "Points", Location = new Point(0, 7), Width = 60 };
            numRequiredConstructionPoints = new NumericUpDown
            {
                Location = new Point(60, 4),
                Width = 90,
                Minimum = 0,
                Maximum = 1000
            };
            numRequiredConstructionPoints.ValueChanged += (s, e) =>
            {
                if (currentBuilding != null)
                {
                    currentBuilding.requiredConstructionPoints = (int)numRequiredConstructionPoints.Value;
                }
            };

            // Max Level
            var maxLevelLabel = new Label { Text = "MaxLvl", Location = new Point(310, 7), Width = 60 };
            numMaxLevel = new NumericUpDown
            {
                Location = new Point(370, 4),
                Width = 70,
                Minimum = 1,
                Maximum = 10
            };
            numMaxLevel.ValueChanged += (s, e) =>
            {
                if (currentBuilding != null)
                {
                    currentBuilding.maxLevel = (int)numMaxLevel.Value;
                }
            };

            // Primary/Secondary/Tertiary Skill dropdowns (on next row)
            var primarySkillLabel = new Label { Text = "Pri Skill", Location = new Point(0, 40), Width = 65 };
            primarySkillCombo = new ComboBox { Location = new Point(70, 37), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
            var secondarySkillLabel = new Label { Text = "Sec Skill", Location = new Point(220, 40), Width = 70 };
            secondarySkillCombo = new ComboBox { Location = new Point(300, 37), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
            var tertiarySkillLabel = new Label { Text = "Ter Skill", Location = new Point(450, 40), Width = 70 };
            tertiarySkillCombo = new ComboBox { Location = new Point(530, 37), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };

            // Populate skills with separator
            var basicSkills = Enum.GetNames(typeof(DNDStrongholdApp.Models.BasicSkill));
            var advancedSkills = Enum.GetNames(typeof(DNDStrongholdApp.Models.AdvancedSkill));
            var skillList = new List<string>(basicSkills);
            skillList.Add("— Advanced Skills —");
            skillList.AddRange(advancedSkills);
            var retiredSkills = GetRetiredSkillNames();
            if (retiredSkills.Count > 0)
            {
                skillList.Add("— Retired Skills —");
                skillList.AddRange(retiredSkills);
            }
            // Add '-None-' option for secondary and tertiary
            var skillListWithNone = new List<string> { "-None-" };
            skillListWithNone.AddRange(skillList);
            primarySkillCombo.Items.AddRange(skillList.ToArray());
            secondarySkillCombo.Items.AddRange(skillListWithNone.ToArray());
            tertiarySkillCombo.Items.AddRange(skillListWithNone.ToArray());

            primarySkillCombo.SelectedIndexChanged += (s, e) => {
                if (currentBuilding != null)
                {
                    var val = NormalizeSkillSelection(primarySkillCombo);
                    if (!string.IsNullOrEmpty(val))
                    {
                        currentBuilding.primarySkill = val;
                    }
                }
            };
            secondarySkillCombo.SelectedIndexChanged += (s, e) => {
                if (currentBuilding != null)
                {
                    currentBuilding.secondarySkill = NormalizeSkillSelection(secondarySkillCombo);
                }
            };
            tertiarySkillCombo.SelectedIndexChanged += (s, e) => {
                if (currentBuilding != null)
                {
                    currentBuilding.tertiarySkill = NormalizeSkillSelection(tertiarySkillCombo);
                }
            };

            // Is Essential Checkbox
            isEssentialCheckbox = new CheckBox
            {
                Text = "Essential Building",
                Location = new Point(0, 70),
                Width = 120,
                Checked = false
            };
            isEssentialCheckbox.CheckedChanged += (s, e) =>
            {
                if (currentBuilding != null)
                {
                    currentBuilding.isEssential = isEssentialCheckbox.Checked;
                }
            };

            var keepLevelLabel = new Label { Text = "Keep Lvl", Location = new Point(200, 72), Width = 60 };
            numRequiredKeepLevel = new NumericUpDown
            {
                Location = new Point(265, 68),
                Width = 50,
                Minimum = 1,
                Maximum = 10,
                Value = 1
            };
            numRequiredKeepLevel.ValueChanged += (s, e) =>
            {
                if (currentBuilding != null)
                    currentBuilding.requiredKeepLevel = (int)numRequiredKeepLevel.Value;
            };

            basicPropertiesPanel.Controls.AddRange(new Control[] {
                constructionPointsLabel, numRequiredConstructionPoints,
                maxLevelLabel, numMaxLevel,
                primarySkillLabel, primarySkillCombo,
                secondarySkillLabel, secondarySkillCombo,
                tertiarySkillLabel, tertiarySkillCombo,
                isEssentialCheckbox,
                keepLevelLabel, numRequiredKeepLevel
            });
            basicPropertiesPanel.Height = Math.Max(basicPropertiesPanel.Height, tertiarySkillCombo.Bottom + 10);

            // Tabs Panel
            var tabsPanel = new Panel
            {
                Name = "tabsPanel",
                Location = new Point(10, 170),
                Size = new Size(950, 360),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };

            var tabsLabel = new Label { Text = "Tabs", Location = new Point(0, 7), Font = new Font(Font, FontStyle.Bold) };

            // TabControl for level-based tables
            var tabControl = new TabControl
            {
                Location = new Point(0, 30),
                Size = new Size(950, 330),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
            };

            // Construction Costs Tab
            var tabConstructionCosts = new TabPage("Construction Costs");
            dgvConstructionCost = new DataGridView
            {
                Name = "dgvConstructionCost",
                Dock = DockStyle.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            var costResourceTypeCol = new DataGridViewComboBoxColumn { Name = "ResourceType", HeaderText = "Resource Type" };
            costResourceTypeCol.Items.AddRange(Enum.GetNames(typeof(DNDStrongholdApp.Models.ResourceType)));
            dgvConstructionCost.Columns.Add(costResourceTypeCol);
            dgvConstructionCost.Columns.Add("Amount", "Amount");
            tabConstructionCosts.Controls.Add(dgvConstructionCost);

            // Worker Slots Scaling Tab
            var tabWorkerSlots = new TabPage("Worker Slots Scaling");
            dgvWorkerSlotsScaling = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true
            };
            dgvWorkerSlotsScaling.Columns.Add("Level", "Level");
            dgvWorkerSlotsScaling.Columns.Add("WorkerSlots", "Worker Slots");
            dgvWorkerSlotsScaling.CellValueChanged += (s, e) => UpdateWorkerSlotsScaling();
            tabWorkerSlots.Controls.Add(dgvWorkerSlotsScaling);

            var tabDefense = new TabPage("Defense Scaling");
            dgvDefenseScaling = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true
            };
            dgvDefenseScaling.Columns.Add("Level", "Level");
            dgvDefenseScaling.Columns.Add("Defense", "Defense");
            dgvDefenseScaling.CellValueChanged += (s, e) => UpdateDefenseScaling();
            tabDefense.Controls.Add(dgvDefenseScaling);

            // Production Scaling Tab
            var tabProduction = new TabPage("Production Scaling");
            dgvProductionScaling = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true
            };
            dgvProductionScaling.Columns.Add("Level", "Level");
            var prodResourceTypeCol = new DataGridViewComboBoxColumn { Name = "ResourceType", HeaderText = "Resource Type" };
            prodResourceTypeCol.Items.AddRange(Enum.GetNames(typeof(DNDStrongholdApp.Models.ResourceType)));
            dgvProductionScaling.Columns.Add(prodResourceTypeCol);
            dgvProductionScaling.Columns.Add("PerWorkerValue", "Per Worker Value");
            dgvProductionScaling.CellValueChanged += (s, e) => UpdateProductionScaling();
            tabProduction.Controls.Add(dgvProductionScaling);

            // Upkeep tab: a flat base cost, and a cost that scales with assigned workers.
            var tabUpkeep = new TabPage("Upkeep");
            var upkeepLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4
            };
            upkeepLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            upkeepLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            upkeepLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            upkeepLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

            var baseLabel = new Label
            {
                Text = "Base upkeep — a flat cost while the building is staffed",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            dgvUpkeepScaling = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true
            };
            dgvUpkeepScaling.Columns.Add("Level", "Level");
            var upkeepResourceTypeCol = new DataGridViewComboBoxColumn { Name = "ResourceType", HeaderText = "Resource Type" };
            upkeepResourceTypeCol.Items.AddRange(Enum.GetNames(typeof(DNDStrongholdApp.Models.ResourceType)));
            dgvUpkeepScaling.Columns.Add(upkeepResourceTypeCol);
            dgvUpkeepScaling.Columns.Add("BaseValue", "Base Value");
            dgvUpkeepScaling.CellValueChanged += (s, e) => UpdateUpkeepScaling();
            dgvUpkeepScaling.DataError += (s, e) => { e.ThrowException = false; };

            var productionLabel = new Label
            {
                Text = "Production upkeep — amount per N assigned workers, rounded up",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            dgvProductionUpkeep = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true
            };
            dgvProductionUpkeep.Columns.Add("Level", "Level");
            var productionUpkeepResourceCol = new DataGridViewComboBoxColumn { Name = "ResourceType", HeaderText = "Resource Type" };
            productionUpkeepResourceCol.Items.AddRange(Enum.GetNames(typeof(DNDStrongholdApp.Models.ResourceType)));
            dgvProductionUpkeep.Columns.Add(productionUpkeepResourceCol);
            dgvProductionUpkeep.Columns.Add("Amount", "Amount");
            dgvProductionUpkeep.Columns.Add("PerWorkers", "Per Workers");
            dgvProductionUpkeep.CellValueChanged += (s, e) => UpdateUpkeepScaling();
            dgvProductionUpkeep.DataError += (s, e) => { e.ThrowException = false; };

            upkeepLayout.Controls.Add(baseLabel, 0, 0);
            upkeepLayout.Controls.Add(dgvUpkeepScaling, 0, 1);
            upkeepLayout.Controls.Add(productionLabel, 0, 2);
            upkeepLayout.Controls.Add(dgvProductionUpkeep, 0, 3);
            tabUpkeep.Controls.Add(upkeepLayout);

            // Available Projects Tab
            var tabProjects = new TabPage("Available Projects");
            projectsDataGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true
            };
            projectsDataGrid.Columns.Add("ProjectName", "Project Name");
            projectsDataGrid.Columns.Add("MinLevel", "Min Level");
            projectsDataGrid.Columns.Add("Duration", "Duration");
            projectsDataGrid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "CanRepeat", HeaderText = "Can repeat" });
            var outcomeCol = new DataGridViewComboBoxColumn { Name = "Outcome", HeaderText = "Outcome" };
            outcomeCol.Items.AddRange("Table", "Hybrid", "InApp");
            projectsDataGrid.Columns.Add(outcomeCol);
            var rollCol = new DataGridViewComboBoxColumn { Name = "Roll", HeaderText = "Roll" };
            rollCol.Items.AddRange("None", "Optional", "Required");
            projectsDataGrid.Columns.Add(rollCol);
            projectsDataGrid.Columns.Add("MinWorkers", "Min Workers");
            projectsDataGrid.Columns.Add("MaxWorkers", "Max Workers");
            projectsDataGrid.Columns.Add("Cost", "Cost (Gold:10, Food:5)");
            projectsDataGrid.Columns.Add("Yield", "Yield");
            projectsDataGrid.Columns.Add("SetupPrompts", "Setup prompts");
            projectsDataGrid.Columns.Add("BonusSkills", "Bonus skills");
            projectsDataGrid.Columns.Add("Description", "Description");
            projectsDataGrid.CellValueChanged += (s, e) => UpdateAvailableProjects();
            projectsDataGrid.DataError += (s, e) => { e.ThrowException = false; };
            tabProjects.Controls.Add(projectsDataGrid);

            // Worker Bonus Tab
            var tabWorkerBonus = new TabPage("Worker Production Bonus");
            dgvWorkerBonus = new DataGridView
            {
                Name = "dgvWorkerBonus",
                Dock = DockStyle.Fill,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            var bonusResourceCol = new DataGridViewComboBoxColumn { Name = "Resource", HeaderText = "Resource" };
            bonusResourceCol.Items.AddRange(Enum.GetNames(typeof(DNDStrongholdApp.Models.ResourceType)));
            dgvWorkerBonus.Columns.Add(bonusResourceCol);
            var bonusSkillCol = new DataGridViewComboBoxColumn { Name = "Skill", HeaderText = "Skill" };
            var allSkills = Enum.GetNames(typeof(DNDStrongholdApp.Models.BasicSkill)).ToList();
            allSkills.AddRange(Enum.GetNames(typeof(DNDStrongholdApp.Models.AdvancedSkill)));
            allSkills.AddRange(GetRetiredSkillNames());
            bonusSkillCol.Items.AddRange(allSkills.ToArray());
            dgvWorkerBonus.Columns.Add(bonusSkillCol);
            dgvWorkerBonus.Columns.Add(new DataGridViewTextBoxColumn { Name = "BonusValue", HeaderText = "Bonus Value" });
            dgvWorkerBonus.DataError += WorkerBonusGrid_DataError;
            tabWorkerBonus.Controls.Add(dgvWorkerBonus);

            // Add all tabs
            tabControl.TabPages.Add(tabConstructionCosts);
            tabControl.TabPages.Add(tabWorkerSlots);
            tabControl.TabPages.Add(tabDefense);
            tabControl.TabPages.Add(tabProduction);
            tabControl.TabPages.Add(tabUpkeep);
            tabControl.TabPages.Add(tabProjects);
            tabControl.TabPages.Add(tabWorkerBonus);

            tabsPanel.Controls.Clear();
            tabsPanel.Controls.AddRange(new Control[] { tabsLabel, tabControl });

            var saveButton = new Button
            {
                Text = "Save Changes",
                Location = new Point(10, tabsPanel.Bottom + 10),
                Size = new Size(120, 30)
            };
            saveButton.Click += (s, e) => btnSave_Click(s, e);

            this.Controls.Clear();
            this.Controls.AddRange(new Control[]
            {
                buildingTypePanel,
                basicPropertiesPanel,
                tabsPanel,
                saveButton
            });
            // Initial layout
            BuildingDataEditor_Resize(this, EventArgs.Empty);
        }

        private void cmbBuildingType_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (buildingTypeCombo.SelectedItem == null) return;

            string selectedType = buildingTypeCombo.SelectedItem.ToString();
            currentBuilding = buildingData.buildings.Find(b => b.type == selectedType);
            // Do not create a new entry here; only create on save if needed

            // Update basic properties
            numRequiredConstructionPoints.Value = currentBuilding.requiredConstructionPoints;
            numMaxLevel.Value = currentBuilding.maxLevel;

            // Update skills dropdowns
            if (!string.IsNullOrEmpty(currentBuilding.primarySkill))
                primarySkillCombo.SelectedItem = currentBuilding.primarySkill;
            else
                primarySkillCombo.SelectedIndex = 0;
            if (!string.IsNullOrEmpty(currentBuilding.secondarySkill))
                secondarySkillCombo.SelectedItem = currentBuilding.secondarySkill;
            else
                secondarySkillCombo.SelectedItem = "-None-";
            if (!string.IsNullOrEmpty(currentBuilding.tertiarySkill))
                tertiarySkillCombo.SelectedItem = currentBuilding.tertiarySkill;
            else
                tertiarySkillCombo.SelectedItem = "-None-";

            // Update IsEssential checkbox
            isEssentialCheckbox.Checked = currentBuilding.isEssential;
            int keepLevel = currentBuilding.requiredKeepLevel < 1 ? 1 : currentBuilding.requiredKeepLevel;
            numRequiredKeepLevel.Value = Math.Min(numRequiredKeepLevel.Maximum, keepLevel);

            // Update worker slots scaling
            dgvWorkerSlotsScaling.Rows.Clear();
            foreach (var scaling in currentBuilding.workerSlotsScaling)
            {
                dgvWorkerSlotsScaling.Rows.Add(scaling.level, scaling.workerSlots);
            }

            dgvDefenseScaling.Rows.Clear();
            if (currentBuilding.defenseScaling != null)
            {
                foreach (var scaling in currentBuilding.defenseScaling)
                {
                    dgvDefenseScaling.Rows.Add(scaling.level, scaling.defense);
                }
            }

            // Update production scaling
            dgvProductionScaling.Rows.Clear();
            foreach (var scaling in currentBuilding.productionScaling)
            {
                foreach (var resource in scaling.resources)
                {
                    dgvProductionScaling.Rows.Add(scaling.level, resource.resourceType, resource.perWorkerValue);
                }
            }

            // Update upkeep scaling
            dgvUpkeepScaling.Rows.Clear();
            if (currentBuilding.upkeepScaling != null)
            {
                foreach (var scaling in currentBuilding.upkeepScaling)
                {
                    dgvUpkeepScaling.Rows.Add(scaling.level, scaling.resourceType, scaling.baseValue);
                }
            }

            dgvProductionUpkeep.Rows.Clear();
            currentBuilding.productionUpkeepScaling ??= new List<ProductionUpkeepValue>();
            foreach (var scaling in currentBuilding.productionUpkeepScaling)
            {
                dgvProductionUpkeep.Rows.Add(scaling.level, scaling.resourceType, scaling.amount, scaling.perWorkers);
            }

            // Update available projects
            projectsDataGrid.Rows.Clear();
            foreach (var proj in currentBuilding.availableProjects)
            {
                projectsDataGrid.Rows.Add(
                    proj.projectName,
                    proj.minLevel,
                    proj.durationWeeks,
                    proj.canRepeat,
                    string.IsNullOrEmpty(proj.outcomeType) ? "InApp" : proj.outcomeType,
                    string.IsNullOrEmpty(proj.roll) ? "None" : proj.roll,
                    proj.minWorkers > 0 ? proj.minWorkers : 1,
                    proj.maxWorkers,
                    FormatCostList(proj.initialCost),
                    FormatCostList(proj.successYield),
                    proj.setupPrompts == null ? "" : string.Join(", ", proj.setupPrompts),
                    proj.bonusSkills == null ? "" : string.Join(", ", proj.bonusSkills),
                    proj.description
                );
            }

            // Update construction costs
            dgvConstructionCost.Rows.Clear();
            foreach (var cost in currentBuilding.constructionCost)
            {
                dgvConstructionCost.Rows.Add(cost.resourceType, cost.amount);
            }

            // Load worker bonuses
            dgvWorkerBonus.Rows.Clear();
            foreach (var bonus in currentBuilding.workerProductionBonus)
            {
                dgvWorkerBonus.Rows.Add(bonus.resourceType, bonus.skill, bonus.bonusValue);
            }
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            string selectedType = buildingTypeCombo.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(selectedType)) return;

            // Find or create the building data block
            currentBuilding = buildingData.buildings.Find(b => b.type == selectedType);
            if (currentBuilding == null)
            {
                currentBuilding = new BuildingInfo
                {
                    type = selectedType,
                    requiredConstructionPoints = (int)numRequiredConstructionPoints.Value,
                    maxLevel = (int)numMaxLevel.Value,
                    workerSlotsScaling = new List<WorkerSlotsScaling>(),
                    productionScaling = new List<LevelResourceValue>(),
                    upkeepScaling = new List<LevelUpkeepValue>(),
                    productionUpkeepScaling = new List<ProductionUpkeepValue>(),
                    constructionCost = new List<ResourceCostInfo>(),
                    defenseScaling = new List<DefenseScaling>(),
                    availableProjects = new List<AvailableProjectInfo>(),
                    primarySkill = NormalizeSkillSelection(primarySkillCombo),
                    secondarySkill = NormalizeSkillSelection(secondarySkillCombo),
                    tertiarySkill = NormalizeSkillSelection(tertiarySkillCombo),
                    workerProductionBonus = new List<WorkerBonusInfo>()
                };
                buildingData.buildings.Add(currentBuilding);
            }

            // Update basic properties
            currentBuilding.requiredConstructionPoints = (int)numRequiredConstructionPoints.Value;
            currentBuilding.maxLevel = (int)numMaxLevel.Value;
            currentBuilding.requiredKeepLevel = (int)numRequiredKeepLevel.Value;
            currentBuilding.isEssential = isEssentialCheckbox.Checked;

            // Update skills
            string primary = NormalizeSkillSelection(primarySkillCombo);
            if (!string.IsNullOrEmpty(primary))
            {
                currentBuilding.primarySkill = primary;
            }
            currentBuilding.secondarySkill = NormalizeSkillSelection(secondarySkillCombo);
            currentBuilding.tertiarySkill = NormalizeSkillSelection(tertiarySkillCombo);

            // Update worker slots scaling
            currentBuilding.workerSlotsScaling.Clear();
            foreach (DataGridViewRow row in dgvWorkerSlotsScaling.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null)
                {
                    currentBuilding.workerSlotsScaling.Add(new WorkerSlotsScaling
                    {
                        level = Convert.ToInt32(row.Cells[0].Value),
                        workerSlots = Convert.ToInt32(row.Cells[1].Value)
                    });
                }
            }

            currentBuilding.defenseScaling ??= new List<DefenseScaling>();
            currentBuilding.defenseScaling.Clear();
            foreach (DataGridViewRow row in dgvDefenseScaling.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null)
                {
                    currentBuilding.defenseScaling.Add(new DefenseScaling
                    {
                        level = Convert.ToInt32(row.Cells[0].Value),
                        defense = Convert.ToInt32(row.Cells[1].Value)
                    });
                }
            }

            // Update production scaling
            currentBuilding.productionScaling.Clear();
            var levelGroups = dgvProductionScaling.Rows.Cast<DataGridViewRow>()
                .Where(r => !r.IsNewRow && r.Cells[0].Value != null && r.Cells[1].Value != null && r.Cells[2].Value != null)
                .GroupBy(r => Convert.ToInt32(r.Cells[0].Value));

            foreach (var levelGroup in levelGroups)
            {
                var levelScaling = new LevelResourceValue { level = levelGroup.Key };
                foreach (var row in levelGroup)
                {
                    levelScaling.resources.Add(new ResourceScaling
                    {
                        resourceType = row.Cells[1].Value.ToString(),
                        perWorkerValue = Convert.ToInt32(row.Cells[2].Value)
                    });
                }
                currentBuilding.productionScaling.Add(levelScaling);
            }

            WriteUpkeepFromGrids(currentBuilding);

            // Update construction costs
            currentBuilding.constructionCost.Clear();
            foreach (DataGridViewRow row in dgvConstructionCost.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null)
                {
                    currentBuilding.constructionCost.Add(new ResourceCostInfo
                    {
                        resourceType = row.Cells[0].Value.ToString(),
                        amount = Convert.ToInt32(row.Cells[1].Value)
                    });
                }
            }

            // Update worker bonuses
            currentBuilding.workerProductionBonus.Clear();
            foreach (DataGridViewRow row in dgvWorkerBonus.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null && row.Cells[2].Value != null)
                {
                    currentBuilding.workerProductionBonus.Add(new WorkerBonusInfo
                    {
                        resourceType = row.Cells[0].Value.ToString(),
                        skill = row.Cells[1].Value.ToString(),
                        bonusValue = Convert.ToDecimal(row.Cells[2].Value)
                    });
                }
            }

            // Update available projects
            currentBuilding.availableProjects.Clear();
            foreach (DataGridViewRow row in projectsDataGrid.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null)
                {
                    int.TryParse(Convert.ToString(row.Cells["MinLevel"].Value), out int minLevel);
                    int.TryParse(Convert.ToString(row.Cells["Duration"].Value), out int duration);
                    int.TryParse(Convert.ToString(row.Cells["MinWorkers"].Value), out int minWorkers);
                    int.TryParse(Convert.ToString(row.Cells["MaxWorkers"].Value), out int maxWorkers);
                    currentBuilding.availableProjects.Add(new AvailableProjectInfo
                    {
                        projectName = row.Cells["ProjectName"].Value.ToString(),
                        minLevel = minLevel,
                        durationWeeks = duration,
                        canRepeat = CellChecked(row, "CanRepeat"),
                        outcomeType = Convert.ToString(row.Cells["Outcome"].Value) ?? "InApp",
                        roll = Convert.ToString(row.Cells["Roll"].Value) ?? "None",
                        minWorkers = minWorkers > 0 ? minWorkers : 1,
                        maxWorkers = maxWorkers,
                        initialCost = ParseCostList(Convert.ToString(row.Cells["Cost"].Value)),
                        successYield = ParseCostList(Convert.ToString(row.Cells["Yield"].Value)),
                        setupPrompts = SplitList(Convert.ToString(row.Cells["SetupPrompts"].Value)),
                        bonusSkills = SplitList(Convert.ToString(row.Cells["BonusSkills"].Value)),
                        description = Convert.ToString(row.Cells["Description"].Value) ?? ""
                    });
                }
            }

            // Save to file
            var options = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(buildingData, options);
            File.WriteAllText(jsonPath, json);

            MessageBox.Show("Building data saved successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void LoadBuildingData()
        {
            if (File.Exists(jsonPath))
            {
                string json = File.ReadAllText(jsonPath);
                buildingData = JsonSerializer.Deserialize<BuildingData>(json);
                if (buildingData == null)
                {
                    buildingData = new BuildingData();
                }
            }
            else
            {
                buildingData = new BuildingData();
            }
        }

        // Skill names still referenced by BuildingData.json that no longer exist in the skill
        // enums. They have to stay selectable: a combo box column rejects a cell value it does
        // not contain, and the plain combo boxes silently keep their previous selection instead.
        private List<string> GetRetiredSkillNames()
        {
            var known = new HashSet<string>(Enum.GetNames(typeof(BasicSkill)));
            foreach (string skillName in Enum.GetNames(typeof(AdvancedSkill)))
            {
                known.Add(skillName);
            }

            var retired = new SortedSet<string>();
            foreach (var building in buildingData?.buildings ?? new List<BuildingInfo>())
            {
                var referenced = new List<string>
                {
                    building.primarySkill,
                    building.secondarySkill,
                    building.tertiarySkill
                };
                referenced.AddRange(building.workerProductionBonus.Select(bonus => bonus.skill));

                foreach (string skillName in referenced)
                {
                    if (!string.IsNullOrEmpty(skillName) && !known.Contains(skillName))
                    {
                        retired.Add(skillName);
                    }
                }
            }

            return retired.ToList();
        }

        // Separator rows and the '-None-' placeholder are selectable, so they must not reach the data
        private static string NormalizeSkillSelection(ComboBox combo)
        {
            string selected = combo.SelectedItem?.ToString() ?? string.Empty;
            if (selected == "-None-" || selected.StartsWith("—"))
            {
                return string.Empty;
            }

            return selected;
        }

        private void WorkerBonusGrid_DataError(object? sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
            MessageBox.Show(
                $"'{dgvWorkerBonus.Rows[e.RowIndex].Cells[e.ColumnIndex].Value}' is not a value this column accepts.",
                "Building Data Editor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private void UpdateWorkerSlotsScaling()
        {
            var building = currentBuilding;
            if (building == null) return;

            building.workerSlotsScaling.Clear();
            foreach (DataGridViewRow row in dgvWorkerSlotsScaling.Rows)
            {
                if (row.Cells[0].Value != null && row.Cells[1].Value != null)
                {
                    building.workerSlotsScaling.Add(new WorkerSlotsScaling
                    {
                        level = Convert.ToInt32(row.Cells[0].Value),
                        workerSlots = Convert.ToInt32(row.Cells[1].Value)
                    });
                }
            }
        }

        private void UpdateDefenseScaling()
        {
            var building = currentBuilding;
            if (building == null) return;

            building.defenseScaling ??= new List<DefenseScaling>();
            building.defenseScaling.Clear();
            foreach (DataGridViewRow row in dgvDefenseScaling.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null)
                {
                    building.defenseScaling.Add(new DefenseScaling
                    {
                        level = Convert.ToInt32(row.Cells[0].Value),
                        defense = Convert.ToInt32(row.Cells[1].Value)
                    });
                }
            }
        }

        private void UpdateProductionScaling()
        {
            var building = currentBuilding;
            if (building == null) return;

            building.productionScaling.Clear();
            var levelGroups = dgvProductionScaling.Rows.Cast<DataGridViewRow>()
                .Where(r => r.Cells[0].Value != null && r.Cells[1].Value != null && r.Cells[2].Value != null)
                .GroupBy(r => Convert.ToInt32(r.Cells[0].Value));

            foreach (var levelGroup in levelGroups)
            {
                var levelScaling = new LevelResourceValue { level = levelGroup.Key };
                foreach (var row in levelGroup)
                {
                    levelScaling.resources.Add(new ResourceScaling
                    {
                        resourceType = row.Cells[1].Value.ToString(),
                        perWorkerValue = Convert.ToInt32(row.Cells[2].Value)
                    });
                }
                building.productionScaling.Add(levelScaling);
            }
        }

        private void UpdateUpkeepScaling()
        {
            var building = currentBuilding;
            if (building == null) return;

            WriteUpkeepFromGrids(building);
        }

        private void WriteUpkeepFromGrids(BuildingInfo building)
        {
            building.upkeepScaling = new List<LevelUpkeepValue>();
            foreach (DataGridViewRow row in dgvUpkeepScaling.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null && row.Cells[2].Value != null)
                {
                    building.upkeepScaling.Add(new LevelUpkeepValue
                    {
                        level = Convert.ToInt32(row.Cells[0].Value),
                        resourceType = row.Cells[1].Value.ToString(),
                        baseValue = Convert.ToInt32(row.Cells[2].Value)
                    });
                }
            }

            building.productionUpkeepScaling = new List<ProductionUpkeepValue>();
            foreach (DataGridViewRow row in dgvProductionUpkeep.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value == null || row.Cells[1].Value == null || row.Cells[2].Value == null || row.Cells[3].Value == null)
                    continue;
                int perWorkers = Convert.ToInt32(row.Cells[3].Value);
                if (perWorkers < 1) continue;
                building.productionUpkeepScaling.Add(new ProductionUpkeepValue
                {
                    level = Convert.ToInt32(row.Cells[0].Value),
                    resourceType = row.Cells[1].Value.ToString(),
                    amount = Convert.ToInt32(row.Cells[2].Value),
                    perWorkers = perWorkers
                });
            }
        }

        private void UpdateAvailableProjects()
        {
            if (currentBuilding == null) return;
            currentBuilding.availableProjects.Clear();
            foreach (DataGridViewRow row in projectsDataGrid.Rows)
            {
                if (row.IsNewRow) continue;
                if (row.Cells[0].Value != null && row.Cells[1].Value != null)
                {
                    int.TryParse(Convert.ToString(row.Cells["MinLevel"].Value), out int minLevel);
                    int.TryParse(Convert.ToString(row.Cells["Duration"].Value), out int duration);
                    int.TryParse(Convert.ToString(row.Cells["MinWorkers"].Value), out int minWorkers);
                    int.TryParse(Convert.ToString(row.Cells["MaxWorkers"].Value), out int maxWorkers);
                    currentBuilding.availableProjects.Add(new AvailableProjectInfo
                    {
                        projectName = row.Cells["ProjectName"].Value.ToString(),
                        minLevel = minLevel,
                        durationWeeks = duration,
                        canRepeat = CellChecked(row, "CanRepeat"),
                        outcomeType = Convert.ToString(row.Cells["Outcome"].Value) ?? "InApp",
                        roll = Convert.ToString(row.Cells["Roll"].Value) ?? "None",
                        minWorkers = minWorkers > 0 ? minWorkers : 1,
                        maxWorkers = maxWorkers,
                        initialCost = ParseCostList(Convert.ToString(row.Cells["Cost"].Value)),
                        successYield = ParseCostList(Convert.ToString(row.Cells["Yield"].Value)),
                        setupPrompts = SplitList(Convert.ToString(row.Cells["SetupPrompts"].Value)),
                        bonusSkills = SplitList(Convert.ToString(row.Cells["BonusSkills"].Value)),
                        description = Convert.ToString(row.Cells["Description"].Value) ?? ""
                    });
                }
            }
        }

        private static bool CellChecked(DataGridViewRow row, string column)
        {
            var value = row.Cells[column].Value;
            if (value is bool flag) return flag;
            return string.Equals(Convert.ToString(value), "true", StringComparison.OrdinalIgnoreCase);
        }

        private static string FormatCostList(List<ResourceCostInfo>? costs)
        {
            if (costs == null || costs.Count == 0) return "";
            return string.Join(", ", costs.Select(c => $"{c.resourceType}:{c.amount}"));
        }

        private static List<ResourceCostInfo> ParseCostList(string? text)
        {
            var list = new List<ResourceCostInfo>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = part.Split(':', StringSplitOptions.TrimEntries);
                if (bits.Length < 2) continue;
                if (!int.TryParse(bits[1], out int amount)) continue;
                list.Add(new ResourceCostInfo { resourceType = bits[0], amount = amount });
            }
            return list;
        }

        private static List<string> SplitList(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new List<string>();
            return text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }

        private void AddNewBuildingType_Click(object sender, EventArgs e)
        {
            // Show input dialog for new building type name
            using (var dialog = new DNDStrongholdApp.Forms.TextInputDialog("Add New Building Type", "Building Type Name:", ""))
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    string newTypeName = dialog.InputText.Trim();
                    
                    if (string.IsNullOrEmpty(newTypeName))
                    {
                        MessageBox.Show("Building type name cannot be empty.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    
                    try
                    {
                        var buildingTypeService = BuildingTypeService.GetInstance();
                        
                        // Check if the type already exists
                        if (buildingTypeService.IsBuildingTypeValid(newTypeName))
                        {
                            MessageBox.Show($"Building type '{newTypeName}' already exists.", "Duplicate Type", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        
                        // Add the new building type to the service
                        bool success = buildingTypeService.AddBuildingType(newTypeName);
                        
                        if (success)
                        {
                            // Add to the combo box
                            buildingTypeCombo.Items.Add(newTypeName);
                            
                            // Select the new type
                            buildingTypeCombo.SelectedItem = newTypeName;
                            
                            MessageBox.Show($"Building type '{newTypeName}' added successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else
                        {
                            MessageBox.Show($"Failed to add building type '{newTypeName}'.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    catch (ArgumentException ex)
                    {
                        MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Failed to add building type: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }
    }
} 