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
    private void InitializeNPCsTab(TabPage tab)
    {
        // Create main layout
        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.ColumnCount = 2;
        layout.RowCount = 1;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F)); // List 55%
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F)); // Details 45%
        
        // Left side panel (contains ListView and Add button)
        TableLayoutPanel leftPanel = new TableLayoutPanel();
        leftPanel.Dock = DockStyle.Fill;
        leftPanel.ColumnCount = 1;
        leftPanel.RowCount = 2;
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // ListView takes all available space
        leftPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F)); // Fixed height for button
        
        // NPCs list view
        ListView npcsListView = new ListView();
        npcsListView.Dock = DockStyle.Fill;
        npcsListView.View = View.Details;
        npcsListView.FullRowSelect = true;
        npcsListView.MultiSelect = false;
        npcsListView.Tag = "NPCsListView";
        
        // Add columns
        npcsListView.Columns.Add("Name", 140);
        npcsListView.Columns.Add("Type", 70);
        npcsListView.Columns.Add("Level", 45);
        npcsListView.Columns.Add("Assignment", 110);
        npcsListView.Columns.Add("Status", 70);
        
        // Dynamic column widths
        void ResizeNPCsTabColumns(object s, EventArgs e)
        {
            int totalWidth = npcsListView.ClientSize.Width;
            npcsListView.Columns[0].Width = (int)(totalWidth * 0.34);
            npcsListView.Columns[1].Width = (int)(totalWidth * 0.16);
            npcsListView.Columns[2].Width = (int)(totalWidth * 0.10);
            npcsListView.Columns[3].Width = (int)(totalWidth * 0.26);
            npcsListView.Columns[4].Width = (int)(totalWidth * 0.14);
        }
        npcsListView.Resize += ResizeNPCsTabColumns;
        ResizeNPCsTabColumns(null, null);
        
        // Add items for each NPC
        foreach (var npc in _stronghold.NPCs)
        {
            npcsListView.Items.Add(CreateNpcListItem(npc));
        }
        
        npcsListView.SelectedIndexChanged += NPCsListView_SelectedIndexChanged;
        
        // Create button panel for Add and Delete buttons
        FlowLayoutPanel buttonPanel = new FlowLayoutPanel();
        buttonPanel.Dock = DockStyle.Fill;
        buttonPanel.FlowDirection = FlowDirection.LeftToRight;
        buttonPanel.Margin = new Padding(0, 8, 0, 0);
        buttonPanel.Height = 30;
        
        // Create Add NPC button (only visible in DM Mode)
        Button addNPCButton = new Button();
        addNPCButton.Text = "Add NPC";
        addNPCButton.Height = 30;
        addNPCButton.Width = 80;
        addNPCButton.Margin = new Padding(0, 0, 5, 0);
        addNPCButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        addNPCButton.Tag = "AddNPCButton";
        addNPCButton.Click += AddNPCButton_Click;
        
        // Create Edit NPC button (only visible in DM Mode)
        Button editNPCButton = new Button();
        editNPCButton.Text = "Edit NPC";
        editNPCButton.Height = 30;
        editNPCButton.Width = 80;
        editNPCButton.Margin = new Padding(0, 0, 5, 0);
        editNPCButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        editNPCButton.Tag = "EditNPCButton";
        editNPCButton.Click += EditNPCButton_Click;
        
        // Create Delete NPC button (only visible in DM Mode)
        Button deleteNPCButton = new Button();
        deleteNPCButton.Text = "Delete NPC";
        deleteNPCButton.Height = 30;
        deleteNPCButton.Width = 90;
        deleteNPCButton.Margin = new Padding(0, 0, 0, 0);
        deleteNPCButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        deleteNPCButton.Tag = "DeleteNPCButton";
        deleteNPCButton.Click += DeleteNPCButton_Click;
        
        // Add buttons to button panel
        buttonPanel.Controls.Add(addNPCButton);
        buttonPanel.Controls.Add(editNPCButton);
        buttonPanel.Controls.Add(deleteNPCButton);
        
        // Add controls to left panel
        leftPanel.Controls.Add(npcsListView, 0, 0);
        leftPanel.Controls.Add(buttonPanel, 0, 1);
        
        // Details panel
        GroupBox detailsGroupBox = new GroupBox();
        detailsGroupBox.Text = "NPC Details";
        detailsGroupBox.Dock = DockStyle.Fill;
        detailsGroupBox.Padding = new Padding(10);
        
        TableLayoutPanel detailsLayout = new TableLayoutPanel();
        detailsLayout.Dock = DockStyle.Fill;
        detailsLayout.ColumnCount = 2;
        detailsLayout.RowCount = 9;
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35F));
        detailsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65F));
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Name
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Type
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Level
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // State
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Assignment
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Magic
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Traits
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F)); // Skills ListView (reduced to 50%)
        detailsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F)); // Bio section (new 50%)
        
        // Labels for details
        Label nameLabel = new Label { Text = "Name:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label nameValueLabel = new Label { Text = "", Tag = "NPCName", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label typeLabel = new Label { Text = "Type:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label typeValueLabel = new Label { Text = "", Tag = "NPCType", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label levelLabel = new Label { Text = "Level:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label levelValueLabel = new Label { Text = "", Tag = "NPCLevel", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label stateLabel = new Label { Text = "State:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label stateValueLabel = new Label { Text = "", Tag = "NPCState", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label assignmentLabel = new Label { Text = "Assignment:", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        Label assignmentValueLabel = new Label { Text = "", Tag = "NPCAssignment", AutoSize = true, Margin = new Padding(0, 5, 0, 5) };
        
        Label magicLabel = new Label { Text = "Magic:", Tag = "NPCMagicLabel", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5), Visible = false };
        Label magicValueLabel = new Label { Text = "", Tag = "NPCMagic", AutoSize = true, Margin = new Padding(0, 5, 0, 5), Visible = false };
        
        Label traitsLabel = new Label { Text = "Traits:", Tag = "NPCTraitsLabel", TextAlign = ContentAlignment.MiddleRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5), Visible = false };
        Label traitsValueLabel = new Label { Text = "", Tag = "NPCTraits", AutoSize = true, Margin = new Padding(0, 5, 0, 5), Visible = false };
        
        Label skillsLabel = new Label { Text = "Skills:", TextAlign = ContentAlignment.TopRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        
        // Skills ListView
        ListView skillsListView = new ListView();
        skillsListView.Dock = DockStyle.Fill;
        skillsListView.View = View.Details;
        skillsListView.FullRowSelect = true;
        skillsListView.GridLines = true;
        skillsListView.Tag = "NPCSkillsListView";
        skillsListView.Margin = new Padding(0, 5, 0, 0);
        skillsListView.ColumnClick += SkillsListView_ColumnClick;
        
        // Add columns for skills
        skillsListView.Columns.Add("Skill", 100);
        skillsListView.Columns.Add("Level", 50);
        skillsListView.Columns.Add("XP", 80);
        
        // Dynamic column widths for skills (50%, 20%, 30%)
        void ResizeSkillsColumns(object s, EventArgs e)
        {
            int totalWidth = skillsListView.ClientSize.Width;
            skillsListView.Columns[0].Width = (int)(totalWidth * 0.50);
            skillsListView.Columns[1].Width = (int)(totalWidth * 0.20);
            skillsListView.Columns[2].Width = (int)(totalWidth * 0.30);
        }
        skillsListView.Resize += ResizeSkillsColumns;
        ResizeSkillsColumns(null, null);
        
        // Bio section
        Label bioLabel = new Label { Text = "Bio:", TextAlign = ContentAlignment.TopRight, AutoSize = true, Margin = new Padding(0, 5, 5, 5) };
        
        // Bio panel to contain the TextBox and Edit button
        TableLayoutPanel bioPanel = new TableLayoutPanel();
        bioPanel.Dock = DockStyle.Fill;
        bioPanel.ColumnCount = 1;
        bioPanel.RowCount = 2;
        bioPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F)); // TextBox
        bioPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Button
        bioPanel.Margin = new Padding(0, 5, 0, 0);
        
        // Bio TextBox (read-only display)
        TextBox bioTextBox = new TextBox();
        bioTextBox.Dock = DockStyle.Fill;
        bioTextBox.Multiline = true;
        bioTextBox.ScrollBars = ScrollBars.Vertical;
        bioTextBox.ReadOnly = true;
        bioTextBox.BackColor = SystemColors.Control;
        bioTextBox.Tag = "NPCBioTextBox";
        bioTextBox.Text = "";
        
        // Magic Healing button (shown for eligible Faith casters, see UpdateNPCDetails)
        Button magicHealingButton = new Button();
        magicHealingButton.Text = "Magic Healing";
        magicHealingButton.Width = 110;
        magicHealingButton.Height = 25;
        magicHealingButton.Tag = "MagicHealingButton";
        magicHealingButton.Margin = new Padding(0, 5, 5, 0);
        magicHealingButton.Visible = false;
        magicHealingButton.Click += MagicHealingButton_Click;

        // Edit Bio button (only visible in DM Mode)
        Button editBioButton = new Button();
        editBioButton.Text = "Edit Bio";
        editBioButton.Width = 80;
        editBioButton.Height = 25;
        editBioButton.Tag = "EditBioButton";
        editBioButton.Margin = new Padding(0, 5, 0, 0);
        editBioButton.Visible = _gameStateService.DMMode; // Only visible in DM Mode
        editBioButton.Click += EditBioButton_Click;

        FlowLayoutPanel bioButtonPanel = new FlowLayoutPanel();
        bioButtonPanel.Dock = DockStyle.Fill;
        bioButtonPanel.FlowDirection = FlowDirection.RightToLeft;
        bioButtonPanel.WrapContents = false;
        bioButtonPanel.AutoSize = true;
        bioButtonPanel.Margin = new Padding(0);
        bioButtonPanel.Controls.Add(editBioButton);
        bioButtonPanel.Controls.Add(magicHealingButton);
        
        bioPanel.Controls.Add(bioTextBox, 0, 0);
        bioPanel.Controls.Add(bioButtonPanel, 0, 1);
        
        // Add to details layout
        detailsLayout.Controls.Add(nameLabel, 0, 0);
        detailsLayout.Controls.Add(nameValueLabel, 1, 0);
        detailsLayout.Controls.Add(typeLabel, 0, 1);
        detailsLayout.Controls.Add(typeValueLabel, 1, 1);
        detailsLayout.Controls.Add(levelLabel, 0, 2);
        detailsLayout.Controls.Add(levelValueLabel, 1, 2);
        detailsLayout.Controls.Add(stateLabel, 0, 3);
        detailsLayout.Controls.Add(stateValueLabel, 1, 3);
        detailsLayout.Controls.Add(assignmentLabel, 0, 4);
        detailsLayout.Controls.Add(assignmentValueLabel, 1, 4);
        detailsLayout.Controls.Add(magicLabel, 0, 5);
        detailsLayout.Controls.Add(magicValueLabel, 1, 5);
        detailsLayout.Controls.Add(traitsLabel, 0, 6);
        detailsLayout.Controls.Add(traitsValueLabel, 1, 6);
        detailsLayout.Controls.Add(skillsLabel, 0, 7);
        detailsLayout.Controls.Add(skillsListView, 1, 7);
        detailsLayout.Controls.Add(bioLabel, 0, 8);
        detailsLayout.Controls.Add(bioPanel, 1, 8);
        
        detailsGroupBox.Controls.Add(detailsLayout);
        
        // Add controls to layout
        layout.Controls.Add(leftPanel, 0, 0);
        layout.Controls.Add(detailsGroupBox, 1, 0);
        
        tab.Controls.Add(layout);
    }

    private void RefreshNPCsTab()
    {
        // Store selected NPC ID (if any)
        string selectedNpcId = null;
        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView != null && npcsListView.SelectedItems.Count > 0)
        {
            selectedNpcId = npcsListView.SelectedItems[0].Tag as string;
        }

        // Refresh the ListView
        if (npcsListView != null)
        {
            npcsListView.Items.Clear();
            foreach (var npc in _stronghold.NPCs)
                npcsListView.Items.Add(CreateNpcListItem(npc));

            // Restore selected NPC if it still exists
            if (selectedNpcId != null)
            {
                foreach (ListViewItem item in npcsListView.Items)
                {
                    if ((string)item.Tag == selectedNpcId)
                    {
                        item.Selected = true;
                        item.Focused = true;
                        npcsListView.Select();
                        npcsListView.EnsureVisible(item.Index);
                        break;
                    }
                }
            }
            // Or select newly created NPC if applicable
            else if (_lastCreatedNpcId != null)
            {
                foreach (ListViewItem item in npcsListView.Items)
                {
                    if ((string)item.Tag == _lastCreatedNpcId)
                    {
                        item.Selected = true;
                        item.Focused = true;
                        npcsListView.Select();
                        npcsListView.EnsureVisible(item.Index);
                        break;
                    }
                }
                _lastCreatedNpcId = null;
            }
        }
    }

    private static ListViewItem CreateNpcListItem(NPC npc)
    {
        var item = new ListViewItem(FormatNpcNameWithSymbols(npc));
        item.SubItems.Add(npc.Type.ToString());
        item.SubItems.Add(npc.Level.ToString());
        item.SubItems.Add(npc.Assignment.Type == AssignmentType.Unassigned ? "Unassigned" : npc.Assignment.TargetName);
        item.SubItems.Add(FormatNpcStatusSymbols(npc));
        item.Tag = npc.Id;
        return item;
    }

    private static string FormatNpcNameWithSymbols(NPC npc)
    {
        string name = npc.Name ?? string.Empty;
        if (npc.Hero)
            name += " ★";
        if (npc.Spellcaster)
            name += " ✦";
        return name;
    }

    private static string FormatNpcStatusSymbols(NPC npc)
    {
        if (npc?.States == null || npc.States.Count == 0)
            return string.Empty;

        var parts = new List<string>();
        if (npc.States.Any(s => s.Type == NPCStateType.GravelyInjured))
            parts.Add("✝"); // gravely wounded
        if (npc.States.Any(s => s.Type == NPCStateType.LightlyInjured))
            parts.Add("✚"); // lightly wounded
        if (npc.States.Any(s => s.Type == NPCStateType.Sick))
            parts.Add("☠"); // sick
        return string.Join(" ", parts);
    }

    private void NPCsListView_SelectedIndexChanged(object sender, EventArgs e)
    {
        ListView listView = (ListView)sender;
        if (listView.SelectedItems.Count > 0)
        {
            string npcId = (string)listView.SelectedItems[0].Tag;
            NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
            if (selectedNpc != null)
            {
                UpdateNPCDetails(selectedNpc);
            }
        }
    }

    private void UpdateNPCDetails(NPC npc)
    {
        if (npc == null) return;

        // Find the existing controls and update them
        var nameValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCName");
        var typeValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCType");
        var levelValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCLevel");
        var stateValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCState");
        var assignmentValueLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCAssignment");
        var skillsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCSkillsListView");
        var bioTextBox = FindControl<TextBox>(_tabControl.TabPages[2], "NPCBioTextBox");

        // Update basic info
        if (nameValueLabel != null) nameValueLabel.Text = npc.Hero ? $"{npc.Name}  (Hero)" : npc.Name;
        if (typeValueLabel != null) typeValueLabel.Text = npc.Type.ToString();
        if (levelValueLabel != null) levelValueLabel.Text = npc.Level.ToString();

        // Update state - show health status and hunger status
        if (stateValueLabel != null)
        {
            var stateTexts = new List<string>();
            
            // Add health states
            if (npc.States != null && npc.States.Any())
            {
                stateTexts.AddRange(npc.States.Select(s => s.Type.ToString()));
            }
            
            // Add hunger status
            if (npc.HungerState != HungerStatus.WellFed)
            {
                string hungerText = npc.HungerState.ToString();
                if (npc.StarvationProgress > 0)
                {
                    hungerText += $" ({npc.StarvationProgress})";
                }
                stateTexts.Add(hungerText);
            }
            
            if (stateTexts.Any())
            {
                stateValueLabel.Text = string.Join(", ", stateTexts);
                
                // Set color based on most severe condition
                if (npc.HungerState == HungerStatus.Starving || 
                    (npc.States?.Any(s => s.Type.ToString().Contains("Gravely") || s.Type.ToString().Contains("Grave")) ?? false))
                    stateValueLabel.ForeColor = Color.Red;
                else if (npc.HungerState == HungerStatus.Hungry || 
                        (npc.States?.Any(s => s.Type.ToString().Contains("Injured") || s.Type.ToString().Contains("Sick")) ?? false))
                    stateValueLabel.ForeColor = Color.Orange;
                else
                    stateValueLabel.ForeColor = Color.Black;
            }
            else
            {
                stateValueLabel.Text = "Healthy";
                stateValueLabel.ForeColor = Color.Green;
            }
        }

        // Update assignment
        if (assignmentValueLabel != null)
        {
            assignmentValueLabel.Text = npc.Assignment.Type == AssignmentType.Unassigned 
                ? "Unassigned" 
                : $"{npc.Assignment.Type}: {npc.Assignment.TargetName}";
        }

        // Update skills ListView - only show skills with XP > 0
        if (skillsListView != null)
        {
            skillsListView.Items.Clear();
            
            var skillsWithXP = npc.Skills.Where(s => s.Experience > 0 || s.Level > 0).ToList();
            
            if (skillsWithXP.Any())
            {
                foreach (var skill in skillsWithXP)
                {
                    var item = new ListViewItem(skill.Name);
                    int requiredXP = (skill.Level + 1) * 100;
                    item.SubItems.Add(skill.Level.ToString());
                    item.SubItems.Add($"{skill.Experience}/{requiredXP}");
                    item.Tag = skill; // Store the skill object for sorting
                    skillsListView.Items.Add(item);
                }
                
                // Apply sorting (default is by Level descending)
                skillsListView.ListViewItemSorter = new SkillsListViewSorter(_skillsSortedColumn, _skillsSortOrder);
                skillsListView.Sort();
            }
            else
            {
                // Show a placeholder if no skills with XP
                var noSkillsItem = new ListViewItem("No skills learned");
                noSkillsItem.SubItems.Add("");
                noSkillsItem.SubItems.Add("");
                noSkillsItem.ForeColor = Color.Gray;
                skillsListView.Items.Add(noSkillsItem);
            }
        }

        // Update bio display
        if (bioTextBox != null)
        {
            bioTextBox.Text = npc.Bio?.Text ?? "";
        }

        UpdateNPCMagicRow(npc);
        UpdateNPCTraitsRow(npc);
    }

    // Traits are rare, so the row stays hidden entirely for the ordinary majority.
    private void UpdateNPCTraitsRow(NPC npc)
    {
        var traitsLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCTraitsLabel");
        var traitsValue = FindControl<Label>(_tabControl.TabPages[2], "NPCTraits");

        bool hasTraits = npc != null && npc.Traits != null && npc.Traits.Count > 0;

        if (traitsLabel != null) traitsLabel.Visible = hasTraits;
        if (traitsValue != null)
        {
            traitsValue.Visible = hasTraits;
            traitsValue.Text = hasTraits
                ? string.Join(", ", npc!.Traits.Select(t => t.Type.ToString()))
                : string.Empty;
            if (hasTraits)
            {
                _npcDetailsTooltip.SetToolTip(traitsValue,
                    string.Join(Environment.NewLine, npc!.Traits.Select(t => $"{t.Type}: {t.GetDescription()}")));
            }
        }
    }

    // Spellcaster row and the Magic Healing button. Rule-driven rather than DM-gated,
    // so it is refreshed here instead of in UpdateDMButtonVisibility.
    private void UpdateNPCMagicRow(NPC npc)
    {
        var magicLabel = FindControl<Label>(_tabControl.TabPages[2], "NPCMagicLabel");
        var magicValue = FindControl<Label>(_tabControl.TabPages[2], "NPCMagic");
        var healButton = FindControl<Button>(_tabControl.TabPages[2], "MagicHealingButton");

        bool isCaster = npc != null && npc.Spellcaster;

        if (magicLabel != null) magicLabel.Visible = isCaster;
        if (magicValue != null)
        {
            magicValue.Visible = isCaster;
            if (isCaster)
            {
                var parts = new List<string>();
                if (npc.FaithLevel > 0)
                    parts.Add($"Faith {npc.FaithLevel} ({npc.HealPointsRemaining}/{npc.FaithLevel} heal points)");
                if (npc.ArcanaLevel > 0)
                    parts.Add($"Arcana {npc.ArcanaLevel} ({npc.SpellPointsRemaining}/{npc.ArcanaLevel} spell points)");
                if (npc.MagicAssist)
                    parts.Add("Magic Assist");
                magicValue.Text = parts.Count > 0
                    ? string.Join(", ", parts)
                    : "Spellcaster (no Faith or Arcana yet)";
            }
        }

        if (healButton != null)
        {
            bool canHeal = npc != null && MagicService.IsEligibleHealer(npc, _stronghold);
            healButton.Visible = canHeal;
            healButton.Enabled = canHeal && npc.HealPointsRemaining > 0;
        }
    }

    private void MagicHealingButton_Click(object sender, EventArgs e)
    {
        var listView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (listView == null || listView.SelectedItems.Count == 0) return;

        string npcId = (string)listView.SelectedItems[0].Tag;
        var healer = _stronghold.NPCs.Find(n => n.Id == npcId);
        if (healer == null || !MagicService.IsEligibleHealer(healer, _stronghold)) return;

        using (var dialog = new MagicHealingDialog(_stronghold, healer, raidMode: false))
        {
            dialog.ShowDialog(this);
            if (dialog.AnyHealingDone)
            {
                _gameStateService.OnGameStateChanged();
                RefreshNPCsTab();
            }
        }

        UpdateNPCDetails(healer);
    }

    private void EditNPCButton_Click(object sender, EventArgs e)
    {
        if (!_gameStateService.DMMode) return;

        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView == null || npcsListView.SelectedItems.Count == 0)
        {
            MessageBox.Show("Select an NPC to edit.", "Edit NPC",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string npcId = (string)npcsListView.SelectedItems[0].Tag;
        NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
        if (selectedNpc == null) return;

        using (var dialog = new EditNPCDialog(selectedNpc))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
        }

        // Skills feed production and defense; skills and traits both feed upkeep.
        // A health change can leave a project with nobody who can work it.
        _gameStateService.StopProjectsWithNoWorkers();
        _gameStateService.OnGameStateChanged();
        RefreshNPCsTab();
        ShowNPCInTab(npcId);
        UpdateNPCDetails(selectedNpc);
    }

    private void EditBioButton_Click(object sender, EventArgs e)
    {
        // Find the currently selected NPC
        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView?.SelectedItems.Count > 0)
        {
            string npcId = (string)npcsListView.SelectedItems[0].Tag;
            NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
            
            if (selectedNpc != null)
            {
                using (var bioDialog = new BioEditDialog(selectedNpc.Name, selectedNpc.Bio, selectedNpc))
                {
                    if (bioDialog.ShowDialog() == DialogResult.OK)
                    {
                        // Update the NPC's bio
                        selectedNpc.Bio = bioDialog.GetUpdatedBio();
                        
                        // Update the bio display
                        UpdateNPCDetails(selectedNpc);
                    }
                }
            }
        }
    }

    // Helper to switch to NPCs tab and select an NPC
    private void ShowNPCInTab(string npcId)
    {
        // Find the NPCs tab
        for (int i = 0; i < _tabControl.TabPages.Count; i++)
        {
            if (_tabControl.TabPages[i].Text == "NPCs")
            {
                _tabControl.SelectedIndex = i;
                // Find the NPCs list view
                ListView npcsListView = FindControl<ListView>(_tabControl.TabPages[i], "NPCsListView");
                if (npcsListView != null)
                {
                    foreach (ListViewItem item in npcsListView.Items)
                    {
                        if ((string)item.Tag == npcId)
                        {
                            item.Selected = true;
                            item.Focused = true;
                            npcsListView.Select();
                            npcsListView.EnsureVisible(item.Index);
                            break;
                        }
                    }
                }
                break;
            }
        }
    }

    // For now, add to NewStrongholdItem_Click for initial NPCs, and expose a method for future use
    public void NotifyNpcCreated(string npcId)
    {
        _lastCreatedNpcId = npcId;
    }

    private void AddNPCButton_Click(object sender, EventArgs e)
    {
        using (var addNPCDialog = new AddNPCDialog())
        {
            if (addNPCDialog.ShowDialog() == DialogResult.OK)
            {
                // Get the created NPC from the dialog
                var createdNPC = addNPCDialog.CreatedNPC;
                if (createdNPC != null)
                {
                    // Add the NPC to the stronghold
                    _stronghold.NPCs.Add(createdNPC);
                    
                    // Store the created NPC ID for selection after refresh
                    _lastCreatedNpcId = createdNPC.Id;
                    
                    // Trigger game state change to refresh UI
                    _gameStateService.OnGameStateChanged();
                }
            }
        }
    }

    private void DeleteNPCButton_Click(object sender, EventArgs e)
    {
        // Find the currently selected NPC
        var npcsListView = FindControl<ListView>(_tabControl.TabPages[2], "NPCsListView");
        if (npcsListView?.SelectedItems.Count > 0)
        {
            string npcId = (string)npcsListView.SelectedItems[0].Tag;
            NPC selectedNpc = _stronghold.NPCs.Find(n => n.Id == npcId);
            
            if (selectedNpc != null)
            {
                // Confirm deletion
                var result = MessageBox.Show(
                    $"Are you sure you want to delete '{selectedNpc.Name}'?\n\nThis action cannot be undone.",
                    "Delete NPC",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                
                if (result == DialogResult.Yes)
                {
                    // Check if NPC is assigned to any buildings or missions
                    var assignedBuildings = _stronghold.Buildings.Where(b => 
                        b.AssignedWorkers.Contains(npcId) || 
                        b.DedicatedConstructionCrew.Contains(npcId)).ToList();
                    
                    if (assignedBuildings.Any())
                    {
                        var buildingNames = string.Join(", ", assignedBuildings.Select(b => b.Name));
                        var unassignResult = MessageBox.Show(
                            $"'{selectedNpc.Name}' is currently assigned to: {buildingNames}\n\n" +
                            "Do you want to unassign them from all buildings and continue with deletion?",
                            "NPC Is Assigned",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);
                        
                        if (unassignResult != DialogResult.Yes)
                        {
                            return; // Cancel deletion
                        }
                        
                        // Unassign from all buildings
                        foreach (var building in assignedBuildings)
                        {
                            building.AssignedWorkers.Remove(npcId);
                            building.DedicatedConstructionCrew.Remove(npcId);
                        }
                    }
                    
                    // Remove the NPC from the stronghold
                    _stronghold.NPCs.Remove(selectedNpc);
                    
                    // Trigger game state change to refresh UI
                    _gameStateService.OnGameStateChanged();
                }
            }
        }
        else
        {
            MessageBox.Show("Please select an NPC to delete.", "No NPC Selected", 
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void SkillsListView_ColumnClick(object sender, ColumnClickEventArgs e)
    {
        ListView listView = (ListView)sender;
        
        // Determine sort order
        if (e.Column == _skillsSortedColumn)
        {
            _skillsSortOrder = _skillsSortOrder == SortOrder.Ascending ? SortOrder.Descending : SortOrder.Ascending;
        }
        else
        {
            _skillsSortedColumn = e.Column;
            _skillsSortOrder = SortOrder.Ascending;
        }
        
        // Apply the sort
        listView.ListViewItemSorter = new SkillsListViewSorter(_skillsSortedColumn, _skillsSortOrder);
        listView.Sort();
    }

    private class SkillsListViewSorter : System.Collections.IComparer
    {
        private int _column;
        private SortOrder _sortOrder;

        public SkillsListViewSorter(int column, SortOrder sortOrder)
        {
            _column = column;
            _sortOrder = sortOrder;
        }

        public int Compare(object x, object y)
        {
            ListViewItem item1 = (ListViewItem)x;
            ListViewItem item2 = (ListViewItem)y;

            int result = 0;

            // Handle placeholder items (no skills learned)
            if (item1.ForeColor == Color.Gray || item2.ForeColor == Color.Gray)
            {
                if (item1.ForeColor == Color.Gray && item2.ForeColor == Color.Gray)
                    return 0;
                if (item1.ForeColor == Color.Gray)
                    return _sortOrder == SortOrder.Ascending ? 1 : -1;
                if (item2.ForeColor == Color.Gray)
                    return _sortOrder == SortOrder.Ascending ? -1 : 1;
            }

            // Get the skill objects from the Tag property
            var skill1 = item1.Tag as Skill;
            var skill2 = item2.Tag as Skill;

            switch (_column)
            {
                case 0: // Skill Name
                    result = string.Compare(skill1?.Name ?? item1.Text, skill2?.Name ?? item2.Text, StringComparison.OrdinalIgnoreCase);
                    break;
                case 1: // Level
                    int level1 = skill1?.Level ?? 0;
                    int level2 = skill2?.Level ?? 0;
                    result = level1.CompareTo(level2);
                    break;
                case 2: // XP
                    int xp1 = skill1?.Experience ?? 0;
                    int xp2 = skill2?.Experience ?? 0;
                    result = xp1.CompareTo(xp2);
                    break;
            }

            return _sortOrder == SortOrder.Ascending ? result : -result;
        }
    }
}
