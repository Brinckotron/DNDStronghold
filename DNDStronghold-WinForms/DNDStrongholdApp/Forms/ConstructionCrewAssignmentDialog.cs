using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Services;
using System.Linq;

namespace DNDStrongholdApp.Forms
{
    public class ConstructionCrewAssignmentDialog : Form
    {
        private List<NPC> _availableNPCs;
        private ListView _availableNPCsListView;
        private ListView _assignedCrewListView;
        private Building _building;
        private readonly AssignmentImpact _impact;
        
        public List<string> AssignedCrewIds { get; private set; } = new List<string>();
        
        public ConstructionCrewAssignmentDialog(Stronghold hold, Building building, string operationType)
        {
            _building = building;
            _impact = new AssignmentImpact(hold);
            
            // Filter NPCs using command
            var filterCommand = new FilterNPCsCommand(hold.NPCs, n =>
                n.Assignment.Type == AssignmentType.Unassigned || 
                (n.Assignment.Type == AssignmentType.Building && 
                 n.Assignment.TargetId == building.Id && 
                 building.DedicatedConstructionCrew.Contains(n.Id)));
            _availableNPCs = filterCommand.Execute();
            
            // Sort NPCs using command
            var sortCommand = new SortNPCsCommand(_availableNPCs, (a, b) =>
            {
                // First priority: Laborers
                if (a.Type == NPCType.Laborer && b.Type != NPCType.Laborer) return -1;
                if (b.Type == NPCType.Laborer && a.Type != NPCType.Laborer) return 1;
                
                // Second priority: Construction skill level
                var aSkill = a.Skills.Find(s => s.Name == "Construction")?.Level ?? 0;
                var bSkill = b.Skills.Find(s => s.Name == "Construction")?.Level ?? 0;
                int skillComparison = bSkill.CompareTo(aSkill); // Descending
                if (skillComparison != 0) return skillComparison;
                
                // Third priority: Labor skill level
                var aLabor = a.Skills.Find(s => s.Name == "Labor")?.Level ?? 0;
                var bLabor = b.Skills.Find(s => s.Name == "Labor")?.Level ?? 0;
                return bLabor.CompareTo(aLabor); // Descending
            });
            _availableNPCs = sortCommand.Execute();
            
            InitializeComponent(operationType);
            LoadNPCs();
        }
        
        private void InitializeComponent(string operationType)
        {
            this.Text = $"Assign Dedicated Construction Crew - {operationType}";
            DesktopLayout.Dialog(this, new Size(800, 700), new Size(650, 550));
            this.ShowInTaskbar = false;
            
            // Main layout
            TableLayoutPanel mainLayout = new TableLayoutPanel();
            mainLayout.Dock = DockStyle.Fill;
            mainLayout.ColumnCount = 1;
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainLayout.RowCount = 5;
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 80F)); // Available workers
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F)); // Assigned crew
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            
            // Info panel
            Label infoLabel = new Label();
            infoLabel.AutoSize = true;
            infoLabel.BackColor = SystemColors.Info;
            infoLabel.BorderStyle = BorderStyle.FixedSingle;
            infoLabel.Text = "Double-click or press Space to move up to 5 extra workers. No Crew removes all dedicated crew without cancelling the work.";
            infoLabel.Dock = DockStyle.Fill;
            infoLabel.TextAlign = ContentAlignment.MiddleLeft;
            infoLabel.Padding = new Padding(6);
            
            // Available workers group
            GroupBox availableGroup = new GroupBox();
            availableGroup.Text = "Available Workers";
            availableGroup.Dock = DockStyle.Fill;
            
            _availableNPCsListView = new ListView();
            _availableNPCsListView.Dock = DockStyle.Fill;
            _availableNPCsListView.View = View.Details;
            _availableNPCsListView.FullRowSelect = true;
            _availableNPCsListView.MultiSelect = false;
            _availableNPCsListView.DoubleClick += AvailableWorker_DoubleClick;
            _availableNPCsListView.KeyDown += MoveWithSpace;
            
            // Add columns
            _availableNPCsListView.Columns.Add("Name", 150);
            _availableNPCsListView.Columns.Add("Type", 100);
            _availableNPCsListView.Columns.Add("Construction Skill", 100);
            DesktopLayout.Columns(_availableNPCsListView, 42, 28, 30);
            
            availableGroup.Controls.Add(_availableNPCsListView);
            
            // Construction crew group
            GroupBox crewGroup = new GroupBox();
            crewGroup.Text = "Construction Crew (0/5)";
            crewGroup.Dock = DockStyle.Fill;
            
            _assignedCrewListView = new ListView();
            _assignedCrewListView.Dock = DockStyle.Fill;
            _assignedCrewListView.View = View.Details;
            _assignedCrewListView.FullRowSelect = true;
            _assignedCrewListView.MultiSelect = false;
            _assignedCrewListView.DoubleClick += AssignedWorker_DoubleClick;
            _assignedCrewListView.KeyDown += MoveWithSpace;
            
            // Add columns
            _assignedCrewListView.Columns.Add("Name", 180);
            _assignedCrewListView.Columns.Add("Type", 100);
            _assignedCrewListView.Columns.Add("Construction Skill", 100);
            DesktopLayout.Columns(_assignedCrewListView, 42, 28, 30);
            
            crewGroup.Controls.Add(_assignedCrewListView);
            
            // Button panel
            Button cancelButton = new Button();
            cancelButton.Text = "Cancel";
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Width = 75;
            
            Button okButton = new Button();
            okButton.Text = "OK";
            okButton.DialogResult = DialogResult.OK;
            okButton.Width = 75;
            okButton.Click += (_, _) => AssignedCrewIds = _impact.CommitWorkerIds.ToList();
            
            Button skipButton = new Button();
            skipButton.Text = "No Crew";
            skipButton.DialogResult = DialogResult.OK;
            skipButton.Width = 150;
            skipButton.Click += SkipButton_Click;
            
            var buttonPanel = DesktopLayout.Actions(cancelButton, okButton, skipButton);
            
            // Add controls to main layout
            mainLayout.Controls.Add(infoLabel, 0, 0);
            mainLayout.Controls.Add(availableGroup, 0, 1);
            mainLayout.Controls.Add(crewGroup, 0, 2);
            mainLayout.Controls.Add(_impact, 0, 3);
            mainLayout.Controls.Add(buttonPanel, 0, 4);
            
            this.Controls.Add(mainLayout);
            this.AcceptButton = okButton;
            this.CancelButton = cancelButton;
        }
        
        private void LoadNPCs()
        {
            _availableNPCsListView.Items.Clear();
            _assignedCrewListView.Items.Clear();
            
            foreach (var npc in _availableNPCs)
            {
                ListViewItem item = new ListViewItem(npc.Name);
                item.SubItems.Add(npc.Type.ToString());
                
                var constructionSkill = npc.Skills.Find(s => s.Name == "Construction");
                item.SubItems.Add((constructionSkill?.Level ?? 0).ToString());
                
                item.Tag = npc.Id;
                
                // Highlight Laborers
                if (npc.Type == NPCType.Laborer)
                {
                    item.BackColor = Color.LightBlue;
                }
                
                // Check if this NPC is currently assigned to the construction crew
                if (_building.DedicatedConstructionCrew.Contains(npc.Id))
                {
                    _assignedCrewListView.Items.Add(item);
                }
                else
                {
                    _availableNPCsListView.Items.Add(item);
                }
            }
            
            UpdateCrewGroupText();
        }
        
        private void MoveWithSpace(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Space) return;
            e.SuppressKeyPress = true;
            if (sender == _availableNPCsListView) AssignWorkerToCrew();
            else UnassignWorkerFromCrew();
        }

        private void AvailableWorker_DoubleClick(object sender, EventArgs e)
        {
            if (_availableNPCsListView.SelectedItems.Count > 0 && _assignedCrewListView.Items.Count < 5)
            {
                AssignWorkerToCrew();
            }
        }
        
        private void AssignedWorker_DoubleClick(object sender, EventArgs e)
        {
            if (_assignedCrewListView.SelectedItems.Count > 0)
            {
                UnassignWorkerFromCrew();
            }
        }
        
        private void AssignWorkerToCrew()
        {
            if (_assignedCrewListView.Items.Count >= 5)
            {
                MessageBox.Show("Maximum of 5 workers can be assigned to the construction crew.", 
                    "Maximum Crew Size Reached", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            
            if (_availableNPCsListView.SelectedItems.Count == 0) return;
            
            ListViewItem selectedItem = _availableNPCsListView.SelectedItems[0];
            string workerId = (string)selectedItem.Tag;
            var npc = _availableNPCs.Find(n => n.Id == workerId);
            
            if (npc != null)
            {
                // Create new item for crew list
                ListViewItem crewItem = new ListViewItem(npc.Name);
                crewItem.SubItems.Add(npc.Type.ToString());
                
                var constructionSkill = npc.Skills.Find(s => s.Name == "Construction");
                int constructionLevel = constructionSkill?.Level ?? 0;
                crewItem.SubItems.Add(constructionLevel.ToString());
                
                crewItem.Tag = workerId;
                
                if (npc.Type == NPCType.Laborer)
                {
                    crewItem.BackColor = Color.LightBlue;
                }
                
                _assignedCrewListView.Items.Add(crewItem);
                _availableNPCsListView.Items.Remove(selectedItem);
                crewItem.Selected = crewItem.Focused = true;
                crewItem.EnsureVisible();
                
                UpdateCrewGroupText();
            }
        }
        
        private void UnassignWorkerFromCrew()
        {
            if (_assignedCrewListView.SelectedItems.Count == 0) return;
            
            ListViewItem selectedItem = _assignedCrewListView.SelectedItems[0];
            string workerId = (string)selectedItem.Tag;
            var npc = _availableNPCs.Find(n => n.Id == workerId);
            
            if (npc != null)
            {
                // Create new item for available list (re-insert in sorted position)
                ListViewItem availableItem = new ListViewItem(npc.Name);
                availableItem.SubItems.Add(npc.Type.ToString());
                
                var constructionSkill = npc.Skills.Find(s => s.Name == "Construction");
                availableItem.SubItems.Add((constructionSkill?.Level ?? 0).ToString());
                
                availableItem.Tag = workerId;
                
                if (npc.Type == NPCType.Laborer)
                {
                    availableItem.BackColor = Color.LightBlue;
                }
                
                // Find correct insertion point to maintain sort order
                int insertIndex = 0;
                for (int i = 0; i < _availableNPCsListView.Items.Count; i++)
                {
                    string existingId = (string)_availableNPCsListView.Items[i].Tag;
                    var existingNpc = _availableNPCs.Find(n => n.Id == existingId);
                    if (existingNpc != null && ShouldInsertBefore(npc, existingNpc))
                    {
                        insertIndex = i;
                        break;
                    }
                    insertIndex = i + 1;
                }
                
                _availableNPCsListView.Items.Insert(insertIndex, availableItem);
                _assignedCrewListView.Items.Remove(selectedItem);
                availableItem.Selected = availableItem.Focused = true;
                availableItem.EnsureVisible();
                
                UpdateCrewGroupText();
            }
        }
        
        private bool ShouldInsertBefore(NPC npcToInsert, NPC existingNpc)
        {
            // Same sorting logic as in constructor
            if (npcToInsert.Type == NPCType.Laborer && existingNpc.Type != NPCType.Laborer) return true;
            if (existingNpc.Type == NPCType.Laborer && npcToInsert.Type != NPCType.Laborer) return false;
            
            var insertSkill = npcToInsert.Skills.Find(s => s.Name == "Construction")?.Level ?? 0;
            var existingSkill = existingNpc.Skills.Find(s => s.Name == "Construction")?.Level ?? 0;
            if (insertSkill > existingSkill) return true;
            if (insertSkill < existingSkill) return false;
            
            var insertLabor = npcToInsert.Skills.Find(s => s.Name == "Labor")?.Level ?? 0;
            var existingLabor = existingNpc.Skills.Find(s => s.Name == "Labor")?.Level ?? 0;
            return insertLabor > existingLabor;
        }
        
        private void UpdateCrewGroupText()
        {
            var ids = _assignedCrewListView.Items.Cast<ListViewItem>().Select(i => (string)i.Tag!).ToList();
            _assignedCrewListView.Parent!.Text = $"Construction Crew ({ids.Count}/5)";
            var preview = _impact.ShowDraft(new(_building.Id, AssignmentOperation.Crew, ids));
            ((Button)AcceptButton!).Enabled = preview.Issue == null;
        }
        
        private void SkipButton_Click(object sender, EventArgs e)
        {
            AssignedCrewIds = _impact.ShowDraft(new(_building.Id, AssignmentOperation.Crew, [])).CommitWorkerIds.ToList();
        }
    }
} 