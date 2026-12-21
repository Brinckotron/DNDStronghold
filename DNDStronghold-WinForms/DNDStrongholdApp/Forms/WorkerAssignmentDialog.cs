using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Services;
using DNDStrongholdApp.Forms;
using System.Linq;

namespace DNDStrongholdApp
{
    public class WorkerAssignmentDialog : Form
    {
        private Building _building;
        private List<NPC> _availableNPCs;
        private ListView _availableNPCsListView;
        private ListView _assignedNPCsListView;
        private readonly BuildingInfo? _buildingInfo;
        private readonly AssignmentImpact _impact;
        
        public List<string> AssignedWorkerIds { get; private set; } = new List<string>();
        
        public WorkerAssignmentDialog(Building building, Stronghold hold)
        {
            _building = building;
            _impact = new AssignmentImpact(hold);
            
            // Load building info for skill relevance
            var buildingData = BuildingTypeService.GetInstance().GetBuildingData();
            _buildingInfo = buildingData.buildings.Find(b => b.type == building.TypeName);
            
            // Filter NPCs using command
            var filterCommand = new FilterNPCsCommand(hold.NPCs, n =>
                n.Assignment.Type == AssignmentType.Unassigned || 
                (n.Assignment.Type == AssignmentType.Building && n.Assignment.TargetId == building.Id && !building.DedicatedConstructionCrew.Contains(n.Id)));
            _availableNPCs = filterCommand.Execute();
            
            InitializeComponent();
            LoadNPCs();
        }
        
        private void InitializeComponent()
        {
            this.Text = $"Assign Workers to {_building.Name}";
            DesktopLayout.Dialog(this, new Size(1050, 650), new Size(850, 550));
            this.ShowInTaskbar = false;
            
            // Create layout
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 3;
            layout.RowCount = 3;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            
            // Available NPCs group
            GroupBox availableGroup = new GroupBox();
            availableGroup.Text = "Available Workers";
            availableGroup.Dock = DockStyle.Fill;
            
            _availableNPCsListView = new ListView();
            _availableNPCsListView.Dock = DockStyle.Fill;
            _availableNPCsListView.View = View.Details;
            _availableNPCsListView.FullRowSelect = true;
            _availableNPCsListView.MultiSelect = false;
            _availableNPCsListView.DoubleClick += AvailableNPCs_DoubleClick;
            
            // Add columns
            _availableNPCsListView.Columns.Add("Name", 120);
            _availableNPCsListView.Columns.Add("Type", 80);
            _availableNPCsListView.Columns.Add("Level", 50);
            _availableNPCsListView.Columns.Add("Skills", 300);
            DesktopLayout.Columns(_availableNPCsListView, 33, 21, 14, 32);
            
            availableGroup.Controls.Add(_availableNPCsListView);
            
            // Assigned NPCs group
            GroupBox assignedGroup = new GroupBox();
            assignedGroup.Text = $"Assigned Workers ({_building.AssignedWorkers.Count}/{_building.GetWorkerSlots()})";
            assignedGroup.Dock = DockStyle.Fill;
            
            _assignedNPCsListView = new ListView();
            _assignedNPCsListView.Dock = DockStyle.Fill;
            _assignedNPCsListView.View = View.Details;
            _assignedNPCsListView.FullRowSelect = true;
            _assignedNPCsListView.MultiSelect = false;
            _assignedNPCsListView.DoubleClick += AssignedNPCs_DoubleClick;
            
            // Add columns
            _assignedNPCsListView.Columns.Add("Name", 120);
            _assignedNPCsListView.Columns.Add("Type", 80);
            _assignedNPCsListView.Columns.Add("Level", 50);
            _assignedNPCsListView.Columns.Add("Skills", 300);
            DesktopLayout.Columns(_assignedNPCsListView, 33, 21, 14, 32);
            
            assignedGroup.Controls.Add(_assignedNPCsListView);
            
            // Button panel
            Panel buttonPanel = new Panel();
            buttonPanel.Dock = DockStyle.Fill;
            buttonPanel.Padding = new Padding(0);
            
            Button assignButton = new Button();
            assignButton.Text = ">";
            assignButton.AccessibleName = "Assign selected worker";
            assignButton.AutoSize = true;
            assignButton.Size = new Size(40, 30);
            assignButton.Anchor = AnchorStyles.None;
            assignButton.Click += AssignButton_Click;
            
            Button unassignButton = new Button();
            unassignButton.Text = "<";
            unassignButton.AccessibleName = "Unassign selected worker";
            unassignButton.AutoSize = true;
            unassignButton.Size = new Size(40, 30);
            unassignButton.Anchor = AnchorStyles.None;
            unassignButton.Click += UnassignButton_Click;
            
            // Use a TableLayoutPanel to center the buttons vertically
            TableLayoutPanel buttonLayout = new TableLayoutPanel();
            buttonLayout.Dock = DockStyle.Fill;
            buttonLayout.RowCount = 2;
            buttonLayout.ColumnCount = 1;
            buttonLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            buttonLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            buttonLayout.Controls.Add(assignButton, 0, 0);
            buttonLayout.Controls.Add(unassignButton, 0, 1);
            buttonPanel.Controls.Add(buttonLayout);
            
            // OK/Cancel buttons
            Button okButton = new Button();
            okButton.Text = "OK";
            okButton.DialogResult = DialogResult.OK;
            okButton.Size = new Size(80, 30);
            okButton.Click += (_, _) => AssignedWorkerIds = _impact.CommitWorkerIds.ToList();
            
            Button cancelButton = new Button();
            cancelButton.Text = "Cancel";
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Size = new Size(80, 30);
            var bottomPanel = DesktopLayout.Actions(cancelButton, okButton);
            okButton.TabIndex = 0;
            cancelButton.TabIndex = 1;
            
            // Add controls to layout
            layout.Controls.Add(availableGroup, 0, 0);
            layout.Controls.Add(buttonPanel, 1, 0);
            layout.Controls.Add(assignedGroup, 2, 0);
            layout.Controls.Add(_impact, 0, 1);
            layout.SetColumnSpan(_impact, 3);
            layout.Controls.Add(bottomPanel, 0, 2);
            layout.SetColumnSpan(bottomPanel, 3);
            
            this.Controls.Add(layout);
            this.AcceptButton = okButton;
            this.CancelButton = cancelButton;
        }
        
        private void LoadNPCs()
        {
            // Clear lists
            _availableNPCsListView.Items.Clear();
            _assignedNPCsListView.Items.Clear();
            
            foreach (var npc in _availableNPCs)
            {
                ListViewItem item = new ListViewItem(npc.Name);
                item.SubItems.Add(npc.Type.ToString());
                item.SubItems.Add(npc.Level.ToString());
                
                // Get relevant skills
                var relevantSkills = new List<string>();
                if (_buildingInfo != null)
                {
                    // Check primary skill first
                                var primarySkill = npc.Skills.FirstOrDefault(s => s.Name == _buildingInfo.primarySkill);
                                if (primarySkill != null)
                                    relevantSkills.Add($"{primarySkill.Name} ({primarySkill.Level})");
                                
                                // Then secondary skill
                                var secondarySkill = npc.Skills.FirstOrDefault(s => s.Name == _buildingInfo.secondarySkill);
                                if (secondarySkill != null)
                                    relevantSkills.Add($"{secondarySkill.Name} ({secondarySkill.Level})");
                                
                                // Finally tertiary skill
                                var tertiarySkill = npc.Skills.FirstOrDefault(s => s.Name == _buildingInfo.tertiarySkill);
                                if (tertiarySkill != null)
                                    relevantSkills.Add($"{tertiarySkill.Name} ({tertiarySkill.Level})");
                }
                item.SubItems.Add(string.Join(", ", relevantSkills));
                item.Tag = npc.Id;
                
                // Add to appropriate list
                if (_building.AssignedWorkers.Contains(npc.Id))
                {
                    // If worker is assigned to a project, make them unselectable
                    if (_building.CurrentProject?.AssignedWorkers.Contains(npc.Id) ?? false)
                    {
                        item.ForeColor = Color.Gray;
                        item.SubItems[0].Text += " (Project)";
                    }
                    else if (_building.TypeName == "Keep" && npc.Title == "Steward")
                        item.Text += " (Steward)";
                    _assignedNPCsListView.Items.Add(item);
                }
                else
                {
                    _availableNPCsListView.Items.Add(item);
                }
            }
            
            RefreshImpact();
        }

        private void RefreshImpact()
        {
            var ids = _assignedNPCsListView.Items.Cast<ListViewItem>().Select(i => (string)i.Tag!).ToList();
            _assignedNPCsListView.Parent!.Text = $"Assigned Workers ({ids.Count}/{_building.GetWorkerSlots()})";
            var preview = _impact.ShowDraft(new(_building.Id, AssignmentOperation.Regular, ids));
            ((Button)AcceptButton!).Enabled = preview.Issue == null;
        }
        
        private void AssignButton_Click(object sender, EventArgs e)
        {
            if (_availableNPCsListView.SelectedItems.Count > 0)
            {
                // Check if we're at max capacity
                if (_assignedNPCsListView.Items.Count >= _building.GetWorkerSlots())
                {
                    MessageBox.Show($"This building can only have {_building.GetWorkerSlots()} workers assigned.", 
                        "Maximum Workers Reached", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                
                // Move selected NPC from available to assigned
                ListViewItem selectedItem = _availableNPCsListView.SelectedItems[0];
                _availableNPCsListView.Items.Remove(selectedItem);
                _assignedNPCsListView.Items.Add(selectedItem);
                
                selectedItem.EnsureVisible();
                RefreshImpact();
            }
        }
        
        private void UnassignButton_Click(object sender, EventArgs e)
        {
            if (_assignedNPCsListView.SelectedItems.Count > 0)
            {
                ListViewItem selectedItem = _assignedNPCsListView.SelectedItems[0];
                if (_building.TypeName == "Keep" && _availableNPCs.Any(n => n.Id == (string)selectedItem.Tag! && n.Title == "Steward"))
                {
                    MessageBox.Show(this, "The Steward must remain at the Keep.", "Steward");
                    return;
                }
                
                // Check if worker is assigned to a project
                if (_building.CurrentProject?.AssignedWorkers.Contains((string)selectedItem.Tag) ?? false)
                {
                    MessageBox.Show("Cannot unassign workers that are assigned to a project.",
                        "Worker Assigned to Project",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }
                
                // Move selected NPC from assigned to available
                _assignedNPCsListView.Items.Remove(selectedItem);
                _availableNPCsListView.Items.Add(selectedItem);
                
                selectedItem.EnsureVisible();
                RefreshImpact();
            }
        }
        
        private void AvailableNPCs_DoubleClick(object sender, EventArgs e)
        {
            if (_availableNPCsListView.SelectedItems.Count > 0)
            {
                AssignButton_Click(sender, e);
            }
        }
        
        private void AssignedNPCs_DoubleClick(object sender, EventArgs e)
        {
            if (_assignedNPCsListView.SelectedItems.Count > 0)
            {
                UnassignButton_Click(sender, e);
            }
        }
        
    }
} 