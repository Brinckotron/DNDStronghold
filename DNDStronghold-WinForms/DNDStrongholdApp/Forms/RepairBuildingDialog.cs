using System;
using System.Windows.Forms;
using System.Drawing;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    public class RepairBuildingDialog : Form
    {
        private readonly Building _building;
        private Button _repairButton;
        private readonly GameStateService _gameStateService;

        public RepairBuildingDialog(Building building)
        {
            _building = building;
            _gameStateService = GameStateService.GetInstance();
            InitializeComponents();
            UpdateRepairButtonState();
        }

        private void InitializeComponents()
        {
            this.Text = $"Repair {_building.Name}";
            DesktopLayout.Dialog(this, new Size(500, 340), new Size(440, 280));

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(10)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Current condition
            Label conditionLabel = new Label
            {
                Text = $"Current Condition: {_building.Condition}%",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            // Costs section
            GroupBox costsGroup = new GroupBox
            {
                Text = "Repair Costs (needed · in stock)",
                Dock = DockStyle.Fill
            };

            FlowLayoutPanel costsPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(4)
            };

            foreach (var cost in _building.RepairCost)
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

            Button cancelButton = new Button
            {
                Text = "Cancel",
                DialogResult = DialogResult.Cancel
            };

            _repairButton = new Button
            {
                Text = "Repair",
                DialogResult = DialogResult.OK
            };

            var buttonPanel = DesktopLayout.Actions(cancelButton, _repairButton);

            // Add all sections to main layout
            layout.Controls.Add(conditionLabel, 0, 0);
            layout.Controls.Add(costsGroup, 0, 1);
            layout.Controls.Add(buttonPanel, 0, 2);

            this.Controls.Add(layout);
            this.AcceptButton = _repairButton;
            this.CancelButton = cancelButton;
        }

        private void UpdateRepairButtonState()
        {
            bool canAfford = true;
            var stronghold = _gameStateService.GetCurrentStronghold();
            foreach (var cost in _building.RepairCost)
            {
                var resource = stronghold.Resources.Find(r => r.Type == cost.ResourceType);
                if (resource == null || resource.Amount < cost.Amount)
                {
                    canAfford = false;
                    break;
                }
            }

            _repairButton.Enabled = canAfford;
        }
    }
} 