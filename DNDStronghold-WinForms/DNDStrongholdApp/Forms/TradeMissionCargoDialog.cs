using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    public class TradeMissionCargoDialog : Form
    {
        private readonly TradeRoute _route;
        private readonly Stronghold _stronghold;
        private readonly List<NPC> _allNpcs;
        private readonly List<Resource> _resources;
        private readonly List<string> _workerIds;
        private readonly string _buildingId;
        private readonly AssignmentImpact _impact;
        private readonly Project _draft;
        private DataGridView _grid;
        private Label _valueLabel;
        private Label _expectedLabel;
        private Button _sendButton;
        private bool _clamping;

        public List<ResourceCost> CargoOut { get; private set; } = new();
        public List<ResourceType> RequestedReturns { get; private set; } = new();
        public List<ResourceCost> ExpectedReturn { get; private set; } = new();

        public TradeMissionCargoDialog(
            TradeRoute route,
            Stronghold stronghold,
            List<NPC> allNpcs,
            List<Resource> resources,
            List<string> workerIds,
            Building office,
            Project mission)
        {
            // Stock normalization must not edit the campaign on Cancel.
            _route = route.CopyForCargo();
            _buildingId = office.Id;
            _impact = new AssignmentImpact(stronghold);
            _draft = new Project { Name = mission.Name, MinWorkers = mission.MinWorkers,
                MaxWorkers = mission.MaxWorkers, TradeRouteId = route.Id };
            _stronghold = stronghold;
            _allNpcs = allNpcs;
            _resources = resources;
            _workerIds = workerIds ?? new List<string>();
            TradeService.EnsureRouteStock(_route);
            InitializeComponent();
            _clamping = true;
            try { LoadRows(); }
            finally { _clamping = false; }
            Recalculate();
        }

        private void InitializeComponent()
        {
            this.Text = $"Cargo for {_route.Name}";
            DesktopLayout.Dialog(this, new Size(1100, 700), new Size(950, 600));

            string demand = TradeService.FormatDemand(_route, _stronghold);
            string specialty = _route.Specialty.Count == 0 ? "—" : string.Join(", ", _route.Specialty);
            var header = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                UseMnemonic = false,
                Padding = new Padding(12, 8, 12, 4),
                Text =
                    $"{_route.Name}  ·  {_route.SettlementType}  ·  {_route.DistanceWeeks} week trip\n" +
                    $"Demand (pays well for what you send): {demand}\n" +
                    $"Specialty (cheap to buy): {specialty}"
            };

            _sendButton = new Button { Text = "Send caravan", Size = new Size(130, 32) };
            var cancel = new Button { Text = "Cancel", Size = new Size(90, 32), DialogResult = DialogResult.Cancel };
            _sendButton.Click += Send_Click;
            var buttons = DesktopLayout.Actions(_sendButton, cancel);
            _valueLabel = new Label { AutoSize = true, Margin = new Padding(12, 4, 12, 0) };
            _expectedLabel = new Label { AutoSize = true, Margin = new Padding(12, 0, 12, 4) };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                SelectionMode = DataGridViewSelectionMode.CellSelect
            };
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Resource", HeaderText = "Resource", ReadOnly = true, FillWeight = 90 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Buy", HeaderText = "Buy rate", ReadOnly = true, FillWeight = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Stock", HeaderText = "On hand", ReadOnly = true, FillWeight = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Send", HeaderText = "Send", FillWeight = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sell", HeaderText = "Sell rate", ReadOnly = true, FillWeight = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ForSale", HeaderText = "For sale", ReadOnly = true, FillWeight = 70 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BringBack", HeaderText = "Bring back", FillWeight = 80 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Notes", HeaderText = "Notes", ReadOnly = true, FillWeight = 110 });
            _grid.Columns["Notes"]!.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _grid.DataError += (_, e) => { e.ThrowException = false; };
            _grid.CellValueChanged += Grid_CellValueChanged;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(header, 0, 0);
            layout.Controls.Add(_grid, 0, 1);
            layout.Controls.Add(_valueLabel, 0, 2);
            layout.Controls.Add(_expectedLabel, 0, 3);
            layout.Controls.Add(_impact, 0, 4);
            layout.Controls.Add(buttons, 0, 5);
            Controls.Add(layout);
            this.AcceptButton = _sendButton;
            this.CancelButton = cancel;
        }

        private void LoadRows()
        {
            var scratch = ScratchProject();
            _grid.Rows.Clear();
            foreach (ResourceType type in Enum.GetValues<ResourceType>())
            {
                int stock = _resources.Find(r => r.Type == type)?.Amount ?? 0;
                int forSale = TradeService.StockFor(_route, type);
                decimal buy = TradeService.EffectiveBuyRate(_route, type, _stronghold, scratch, _allNpcs);
                decimal sell = TradeService.EffectiveSellRate(_route, type, _stronghold);
                bool sells = type == ResourceType.Gold || _route.CanBuy(type);
                var notes = new List<string>();
                if (type != ResourceType.Gold)
                {
                    if (TradeService.HasDemand(_route, type, _stronghold)) notes.Add("Demand");
                    if (_route.Specialty.Contains(type)) notes.Add("Specialty");
                    if (!sells) notes.Add("Not sold here");
                }

                bool gold = type == ResourceType.Gold;
                int idx = _grid.Rows.Add(
                    type.ToString(),
                    gold ? "" : buy.ToString("0.00"),
                    stock.ToString(),
                    "0",
                    gold ? "" : (sells ? sell.ToString("0.00") : "—"),
                    sells ? forSale.ToString() : "—",
                    "0",
                    gold ? "" : (notes.Count == 0 ? "—" : string.Join(", ", notes)));
                _grid.Rows[idx].Tag = type;
                if (gold)
                {
                    foreach (string col in new[] { "Buy", "Sell", "Notes" })
                        _grid.Rows[idx].Cells[col].Style.BackColor = Color.Gainsboro;
                }
                if (stock <= 0)
                {
                    _grid.Rows[idx].Cells["Send"].ReadOnly = true;
                    _grid.Rows[idx].Cells["Send"].Style.BackColor = Color.Gainsboro;
                }
                if (!sells)
                {
                    _grid.Rows[idx].Cells["Sell"].Style.BackColor = Color.Gainsboro;
                    _grid.Rows[idx].Cells["ForSale"].Style.BackColor = Color.Gainsboro;
                    _grid.Rows[idx].Cells["BringBack"].ReadOnly = true;
                    _grid.Rows[idx].Cells["BringBack"].Style.BackColor = Color.Gainsboro;
                }
            }
        }

        private void Grid_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
        {
            if (_clamping || e.RowIndex < 0) return;
            var row = _grid.Rows[e.RowIndex];
            if (row.Tag is not ResourceType type) return;

            string col = _grid.Columns[e.ColumnIndex].Name;
            if (col == "Send")
            {
                int stock = _resources.Find(r => r.Type == type)?.Amount ?? 0;
                ClampCell(row, "Send", 0, stock);
            }
            else if (col == "BringBack")
            {
                int forSale = TradeService.StockFor(_route, type);
                ClampCell(row, "BringBack", 0, forSale);
            }

            Recalculate();
        }

        private void ClampCell(DataGridViewRow row, string column, int min, int max)
        {
            int.TryParse(Convert.ToString(row.Cells[column].Value), out int amount);
            int clamped = Math.Clamp(amount, min, Math.Max(min, max));
            if (amount == clamped) return;
            _clamping = true;
            row.Cells[column].Value = clamped.ToString();
            _clamping = false;
        }

        private Project ScratchProject()
        {
            var cargo = ReadAmounts("Send");
            var bringBack = ReadAmounts("BringBack");
            return new Project
            {
                AssignedWorkers = _workerIds.ToList(),
                CargoOut = cargo,
                ExpectedReturn = bringBack,
                RequestedReturns = bringBack.Select(c => c.ResourceType).ToList()
            };
        }

        private List<ResourceCost> ReadAmounts(string column)
        {
            var list = new List<ResourceCost>();
            if (_grid == null) return list;
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.Tag is not ResourceType type) continue;
                int.TryParse(Convert.ToString(row.Cells[column].Value), out int amount);
                if (amount > 0)
                    list.Add(new ResourceCost { ResourceType = type, Amount = amount });
            }
            return list;
        }

        private void Recalculate()
        {
            if (_expectedLabel == null) return;
            var project = ScratchProject();
            _draft.CargoOut = project.CargoOut;
            _impact.ShowDraft(new(_buildingId, AssignmentOperation.Project, _workerIds, _draft));
            int outbound = TradeService.RoundTotal(TradeService.OutboundValue(_route, _stronghold, project, _allNpcs));
            int returnCost = TradeService.RoundTotal(TradeService.ReturnCost(_route, _stronghold, project.ExpectedReturn));
            int difference = outbound - returnCost;

            _valueLabel.Text = $"Sent value: {outbound}    Purchase value: {returnCost}";
            if (project.CargoOut.Count == 0 || project.ExpectedReturn.Count == 0)
            {
                _expectedLabel.Text = "Send goods and enter what to buy. The two sides must be equal.";
                _sendButton.Enabled = false;
                return;
            }

            _expectedLabel.Text = $"Bring back: {ProjectResolutionService.FormatCosts(project.ExpectedReturn)}";
            bool balanced = difference == 0;
            _sendButton.Enabled = balanced;
            if (!balanced)
            {
                if (difference > 0)
                    _expectedLabel.Text += $"  —  unbalanced by {difference}. Bring back that much gold, or send less.";
                else
                    _expectedLabel.Text += $"  —  unbalanced by {Math.Abs(difference)}. Send that much gold, or buy less.";
            }
        }

        private void Send_Click(object? sender, EventArgs e)
        {
            if (!_grid.EndEdit()) return;
            var cargo = ReadAmounts("Send");
            var bringBack = ReadAmounts("BringBack");
            if (cargo.Count == 0)
            {
                MessageBox.Show("Enter how much of at least one resource to send.", "Cargo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (bringBack.Count == 0)
            {
                MessageBox.Show("Enter how much of at least one resource to bring back.", "Cargo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            foreach (var cost in cargo)
            {
                int stock = _resources.Find(r => r.Type == cost.ResourceType)?.Amount ?? 0;
                if (cost.Amount > stock)
                {
                    MessageBox.Show($"You only have {stock} {cost.ResourceType} on hand.", "Cargo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
            foreach (var cost in bringBack)
            {
                int forSale = TradeService.StockFor(_route, cost.ResourceType);
                if (cost.Amount > forSale)
                {
                    MessageBox.Show($"{_route.Name} only has {forSale} {cost.ResourceType} for sale.", "Cargo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }

            var project = ScratchProject();
            decimal outbound = TradeService.OutboundValue(_route, _stronghold, project, _allNpcs);
            decimal returnCost = TradeService.ReturnCost(_route, _stronghold, bringBack);
            if (!TradeService.TransactionIsBalanced(outbound, returnCost))
            {
                int difference = TradeService.RoundTotal(outbound) - TradeService.RoundTotal(returnCost);
                string hint = difference > 0
                    ? $"Sent goods are worth {difference} more. Bring back that much gold, or send less."
                    : $"The purchase costs {Math.Abs(difference)} more. Send that much gold, or buy less.";
                MessageBox.Show(hint, "Unbalanced transaction", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            CargoOut = cargo;
            RequestedReturns = bringBack.Select(c => c.ResourceType).ToList();
            ExpectedReturn = bringBack;
            this.DialogResult = DialogResult.OK;
            Close();
        }
    }
}
