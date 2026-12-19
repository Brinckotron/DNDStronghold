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
    private void AddManagementButtons(Panel host)
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0)
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var rationingButton = new Button
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 4),
            Tag = "RationingButton",
            FlatStyle = FlatStyle.Flat
        };
        rationingButton.Click += RationingButton_Click;

        var payrollButton = new Button
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 0),
            Tag = "PayrollButton",
            FlatStyle = FlatStyle.Flat
        };
        payrollButton.Click += PayrollButton_Click;

        stack.Tag = "StrongholdManageStack";
        stack.Controls.Add(rationingButton, 0, 0);
        stack.Controls.Add(payrollButton, 0, 1);
        var moraleButton = new Button
        {
            Text = "Adjust morale",
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 0),
            Tag = "AdjustMoraleButton",
            Visible = _gameStateService.DMMode
        };
        moraleButton.Click += (_, _) => ShowDmMorale();
        stack.Controls.Add(moraleButton, 0, 2);
        host.Controls.Add(stack);

        UpdateRationingButtonState(rationingButton);
        UpdatePayrollButtonState(payrollButton);
    }

    private void UpdatePayrollButtonState(Button payrollButton)
    {
        if (payrollButton == null) return;
        bool material = UpkeepService.HasMaterialOperatingShortfall(_stronghold);
        bool gold = UpkeepService.HasGoldShortfall(_stronghold);
        var baseFont = payrollButton.Font;
        if (material || gold)
        {
            var shuttered = UpkeepService.ListShutteredBuildings(_stronghold);
            if (material && gold)
                payrollButton.Text = $"⚠️ UPKEEP SHORT - Manage ({shuttered.Count} idle)";
            else if (material)
                payrollButton.Text = $"⚠️ MATERIALS SHORT - Manage ({shuttered.Count} idle)";
            else
            {
                var snap = UpkeepService.GetGoldPayroll(_stronghold);
                payrollButton.Text = $"⚠️ GOLD SHORT - Manage Payroll (−{snap.Shortfall})";
            }
            payrollButton.BackColor = Color.FromArgb(180, 120, 20);
            payrollButton.ForeColor = Color.White;
            try { payrollButton.Font = new Font(baseFont, FontStyle.Bold); }
            catch (ArgumentException) { /* font may not support bold */ }
        }
        else
        {
            payrollButton.Text = "Manage Payroll";
            payrollButton.BackColor = SystemColors.Control;
            payrollButton.ForeColor = SystemColors.ControlText;
            try { payrollButton.Font = new Font(baseFont, FontStyle.Regular); }
            catch (ArgumentException) { }
        }
    }

    private void PayrollButton_Click(object? sender, EventArgs e)
    {
        ShowPayrollDialog();
    }

    private void ShowPayrollDialog()
    {
        using var dialog = new ManagePayrollDialog(_stronghold, _gameStateService);
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _gameStateService.OnGameStateChanged();
    }

    private void ShowPayrollPreTurnDialog()
    {
        var snap = UpkeepService.GetGoldPayroll(_stronghold);
        var shuttered = UpkeepService.ListShutteredBuildings(_stronghold);
        var lines = new List<string>();

        if (shuttered.Count > 0)
        {
            lines.Add("⚠️ BUILDINGS CANNOT OPERATE — material upkeep (Wood/Stone/Iron/Luxury):\n");
            foreach (var b in shuttered)
            {
                string name = string.IsNullOrWhiteSpace(b.Name) ? b.TypeName : b.Name;
                lines.Add($"• {name}: {UpkeepService.FormatMaterialGaps(b, _stronghold)}");
            }
            lines.Add("\nA building only runs if current stocks cover its materials for this coming week.");
            lines.Add("Unassign workers or obtain the materials. Idle buildings produce nothing and pay no upkeep.\n");
        }

        if (snap.HasShortfall)
        {
            lines.Add("⚠️ GOLD SHORTFALL:\n");
            lines.Add($"• Available Gold: {snap.Available}");
            lines.Add($"• Required Gold: {snap.Needed}");
            lines.Add($"• Shortfall: {snap.Shortfall}");
            lines.Add($"• Salaries: {snap.SalaryGoldUpkeep}  |  base: {snap.BaseGoldUpkeep}\n");
        }

        lines.Add("Use Manage Payroll to auto-unassign least-important workers first.");

        var messageFont = new Font("Microsoft Sans Serif", 9);
        int MeasureHeight(string text) => Math.Max(120,
            TextRenderer.MeasureText(text, messageFont, new Size(480, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + 24);

        string message = string.Join("\n", lines);
        int messageHeight = MeasureHeight(message);
        var dialog = new Form
        {
            Text = "Upkeep Warning",
            Size = new Size(540, messageHeight + 120),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var messageLabel = new Label
        {
            Text = message,
            Location = new Point(20, 16),
            Size = new Size(480, messageHeight),
            Font = messageFont
        };

        var manageButton = new Button
        {
            Text = "Manage Payroll",
            Location = new Point(120, messageHeight + 24),
            Size = new Size(140, 30),
            DialogResult = DialogResult.OK
        };

        // Continue if nothing left to cut (only protected workers / unavoidable gold base).
        bool canContinue = UpkeepService.ListCutCandidates(_stronghold).Count == 0;
        bool structuralBankruptcy = UpkeepService.IsStructurallyBankrupt(_stronghold);

        if (structuralBankruptcy)
        {
            int unavoidable = UpkeepService.GetUnavoidableGoldUpkeep(_stronghold);
            int available = UpkeepService.GetGoldAvailable(_stronghold);
            lines.Add(
                $"\n⚠️ BANKRUPTCY: available gold ({available}) cannot cover " +
                $"unavoidable upkeep ({unavoidable}/week). Continuing will flag bankruptcy — " +
                "one inhabitant abandons each week until coffers or income recover.");
            message = string.Join("\n", lines);
            messageHeight = MeasureHeight(message);
            dialog.Size = new Size(540, messageHeight + 120);
            messageLabel.Text = message;
            messageLabel.Size = new Size(480, messageHeight);
            manageButton.Location = new Point(120, messageHeight + 24);
        }

        dialog.Controls.Add(messageLabel);
        dialog.Controls.Add(manageButton);

        if (canContinue)
        {
            var continueButton = new Button
            {
                Text = structuralBankruptcy ? "Continue (Bankrupt)" : "Continue Anyway",
                Location = new Point(280, messageHeight + 24),
                Size = new Size(150, 30),
                DialogResult = DialogResult.Cancel
            };
            dialog.Controls.Add(continueButton);
        }
        else
        {
            manageButton.Location = new Point(190, messageHeight + 24);
        }

        dialog.AcceptButton = manageButton;
        var result = dialog.ShowDialog(this);

        if (result == DialogResult.OK)
            ShowPayrollDialog();
        else if (result == DialogResult.Cancel && canContinue)
            AdvanceWeekWithEvents();
    }

    private void UpdateRationingButtonState(Button rationingButton)
    {
        if (rationingButton == null) return;
        
        bool hasShortage = CheckForFoodShortage();
        bool hasStarvingNPCs = CheckForStarvingNPCs();
        
        if (hasShortage && hasStarvingNPCs)
        {
            // Critical crisis mode styling
            rationingButton.Text = "🚨 CRITICAL - Manage Rations";
            rationingButton.BackColor = Color.FromArgb(180, 20, 20); // Darker red
            rationingButton.ForeColor = Color.White;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Bold);
        }
        else if (hasShortage)
        {
            // Food shortage styling
            rationingButton.Text = "⚠️ FOOD CRISIS - Manage Rations";
            rationingButton.BackColor = Color.FromArgb(220, 60, 60); // Red
            rationingButton.ForeColor = Color.White;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Bold);
        }
        else if (hasStarvingNPCs)
        {
            // Starving NPCs styling
            rationingButton.Text = "⚠️ STARVING NPCs - Manage Rations";
            rationingButton.BackColor = Color.FromArgb(255, 140, 0); // Orange
            rationingButton.ForeColor = Color.White;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Bold);
        }
        else
        {
            // Normal mode styling  
            rationingButton.Text = "Manage Food Rationing";
            rationingButton.BackColor = SystemColors.Control; // Default gray
            rationingButton.ForeColor = SystemColors.ControlText;
            rationingButton.Font = new Font(rationingButton.Font, FontStyle.Regular);
        }
    }

    private bool CheckForFoodShortage()
    {
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return false;
        
        // Check if projected shortage: (stores + production) < consumption
        int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
        int neededFood = foodResource.WeeklyConsumption;
        
        return availableFood < neededFood;
    }

    private bool CheckForStarvingNPCs()
    {
        return _stronghold.NPCs.Any(npc => npc.HungerState == HungerStatus.Starving);
    }

    private List<NPC> GetStarvingNPCs()
    {
        return _stronghold.NPCs.Where(npc => npc.HungerState == HungerStatus.Starving).ToList();
    }

    private string GetShortageTooltip()
    {
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return "Food data not available";
        
        int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
        int neededFood = foodResource.WeeklyConsumption;
        int shortage = neededFood - availableFood;
        
        return $"Food shortage detected!\n" +
               $"Available: {availableFood}\n" +
               $"Needed: {neededFood}\n" +
               $"Short: {shortage}";
    }

    private void RationingButton_Click(object sender, EventArgs e)
    {
        bool hasShortage = CheckForFoodShortage();
        ShowRationingDialog(emergencyMode: hasShortage);
    }

    private void ShowRationingDialog(bool emergencyMode = false)
    {
        using (var rationingDialog = new FoodRationingDialog(_stronghold, _gameStateService, emergencyMode))
        {
            if (rationingDialog.ShowDialog() == DialogResult.OK)
            {
                // Rationing changes have been applied
                // Refresh the UI to reflect changes
                _gameStateService.OnGameStateChanged();
            }
        }
    }

    private void ShowPreTurnDialog()
    {
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return;

        bool hasFoodShortage = CheckForFoodShortage();
        bool hasStarvingNPCs = CheckForStarvingNPCs();
        var starvingNPCs = GetStarvingNPCs();

        string message = "";
        string title = "";

        if (hasFoodShortage && hasStarvingNPCs)
        {
            title = "Food Crisis & Starving NPCs";
            message = $"🚨 CRITICAL SITUATION DETECTED!\n\n" +
                     $"You have both a food shortage AND starving NPCs:\n\n" +
                     $"FOOD SHORTAGE:\n" +
                     $"• Available Food: {foodResource.Amount + foodResource.WeeklyProduction} (Stores: {foodResource.Amount} + Production: {foodResource.WeeklyProduction})\n" +
                     $"• Required Food: {foodResource.WeeklyConsumption}\n" +
                     $"• Shortage: {foodResource.WeeklyConsumption - (foodResource.Amount + foodResource.WeeklyProduction)} food\n\n" +
                     $"You have {starvingNPCs.Count} NPC(s) who are currently starving.\n\n" +
                     $"\n⚠️ Starving NPCs may abandon the stronghold!\n\n" +
                     $"Please manage your food rations immediately.";
        }
        else if (hasFoodShortage)
        {
            title = "Food Shortage Warning";
            int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
            int neededFood = foodResource.WeeklyConsumption;
            int shortage = neededFood - availableFood;

            message = $"⚠️ FOOD SHORTAGE DETECTED!\n\n" +
                     $"You are about to advance to the next turn, but a food shortage is projected:\n\n" +
                     $"• Available Food: {availableFood} (Stores: {foodResource.Amount} + Production: {foodResource.WeeklyProduction})\n" +
                     $"• Required Food: {neededFood}\n" +
                     $"• Shortage: {shortage} food\n\n" +
                     $"Some NPCs will not be fed adequately and may become hungry or starve.\n\n" +
                     $"Please manage your food rations before proceeding.";
        }
        else if (hasStarvingNPCs)
        {
            title = "Starving NPCs Warning";
            message = $"⚠️ STARVING NPCs DETECTED!\n\n" +
                     $"You have {starvingNPCs.Count} NPC(s) who are currently starving.\n\n" +
                     $"🚨 WARNING: These NPCs may abandon the stronghold if not fed!\n\n" +
                     $"Please manage your food rations immediately.";
        }

        // Calculate dialog size based on the wrapped message content
        var messageFont = new Font("Microsoft Sans Serif", 9);
        int messageHeight = Math.Max(120,
            TextRenderer.MeasureText(message, messageFont, new Size(440, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + 40);
        int dialogHeight = Math.Max(320, messageHeight + 120);

        // Create simple dialog with one button
        var dialog = new Form()
        {
            Text = title,
            Size = new Size(500, dialogHeight),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        };

        var messageLabel = new Label()
        {
            Text = message,
            Location = new Point(20, 20),
            Size = new Size(440, messageHeight),
            Font = messageFont
        };

        var manageRationsButton = new Button()
        {
            Text = "Manage Rations",
            Location = new Point(90, messageHeight + 20),
            Size = new Size(150, 30),
            DialogResult = DialogResult.OK
        };

        dialog.Controls.Add(messageLabel);
        dialog.Controls.Add(manageRationsButton);

        // Add "Continue Anyway" button only when there's no food shortage predicted
        if (!hasFoodShortage)
        {
            var continueButton = new Button()
            {
                Text = "Continue Anyway",
                Location = new Point(240, messageHeight + 20),
                Size = new Size(150, 30),
                DialogResult = DialogResult.Cancel
            };
            dialog.Controls.Add(continueButton);
        }
        else
        {
            // When there's a food shortage, make the Manage Rations button centered and wider
            manageRationsButton.Location = new Point(155, messageHeight + 20);
            manageRationsButton.Size = new Size(150, 30);
        }

        dialog.AcceptButton = manageRationsButton;

        var result = dialog.ShowDialog();

        if (result == DialogResult.OK)
        {
            // User chose to manage rations
            ShowRationingDialog(emergencyMode: hasFoodShortage);
        }
        else if (result == DialogResult.Cancel && !hasFoodShortage)
        {
            // User chose to continue anyway (only available when no food shortage)
            if (UpkeepService.HasAnyUpkeepShortfall(_stronghold))
                ShowPayrollPreTurnDialog();
            else
                AdvanceWeekWithEvents();
        }
        // If result is Cancel with food shortage, do nothing (user closed dialog without action)
    }

    private void ApplyEmergencyRationing()
    {
        // Apply the tiered emergency rationing logic
        var foodResource = _stronghold.Resources.Find(r => r.Type == ResourceType.Food);
        if (foodResource == null) return;

        int availableFood = foodResource.Amount + foodResource.WeeklyProduction;
        int neededFood = foodResource.WeeklyConsumption;
        
        if (availableFood >= neededFood) return; // No shortage, no action needed

        // Tier 1: Keep food-producing NPCs well-fed
        var foodProducingNPCs = _stronghold.NPCs.Where(npc => 
            npc.Assignment.Type == AssignmentType.Building && 
            _stronghold.Buildings.Any(b => b.Id == npc.Assignment.TargetId && 
                (b.TypeName.ToLower().Contains("farm") || 
                 b.TypeName.ToLower().Contains("garden") ||
                 b.TypeName.ToLower().Contains("orchard")))).ToList();

        foreach (var npc in foodProducingNPCs)
        {
            npc.RationLevel = RationLevel.Full;
            npc.HungerState = HungerStatus.WellFed;
        }

        // Tier 2: Cut non-assigned NPCs to half rations
        var unassignedNPCs = _stronghold.NPCs.Where(npc => 
            npc.Assignment.Type == AssignmentType.Unassigned && !foodProducingNPCs.Contains(npc)).ToList();

        foreach (var npc in unassignedNPCs)
        {
            npc.RationLevel = RationLevel.Half;
            npc.HungerState = HungerStatus.Hungry;
        }

        // Tier 3: If still short, cut unassigned NPCs to no rations
        int remainingShortage = neededFood - availableFood;
        if (remainingShortage > 0)
        {
            foreach (var npc in unassignedNPCs)
            {
                npc.RationLevel = RationLevel.None;
                npc.HungerState = HungerStatus.Hungry;
            }
        }

        // Tier 4: If still short, cut luxury workers to half rations
        var luxuryWorkers = _stronghold.NPCs.Where(npc => 
            npc.Assignment.Type == AssignmentType.Building && 
            !foodProducingNPCs.Contains(npc) &&
            _stronghold.Buildings.Any(b => b.Id == npc.Assignment.TargetId && 
                (b.TypeName.ToLower().Contains("tavern") || 
                 b.TypeName.ToLower().Contains("inn") ||
                 b.TypeName.ToLower().Contains("shop")))).ToList();

        if (remainingShortage > 0)
        {
            foreach (var npc in luxuryWorkers)
            {
                npc.RationLevel = RationLevel.Half;
                npc.HungerState = HungerStatus.Hungry;
            }
        }

        // Tier 5: If still short, cut luxury workers to no rations
        if (remainingShortage > 0)
        {
            foreach (var npc in luxuryWorkers)
            {
                npc.RationLevel = RationLevel.None;
                npc.HungerState = HungerStatus.Hungry;
            }
        }

        // Log the emergency rationing
        _stronghold.Journal.Add(new JournalEntry(
            _stronghold.CurrentWeek,
            _stronghold.YearsSinceFoundation,
            JournalEntryType.Event,
            "🚨 Emergency Rationing Applied",
            $"Due to food shortage, emergency rationing has been automatically applied. Food-producing workers kept well-fed, others rationed based on priority."
        ));
    }
}
