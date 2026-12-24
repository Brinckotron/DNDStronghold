using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    public class TradeDestinationPickerDialog : Form
    {
        private readonly Stronghold _stronghold;
        private ListView _list;
        private Button _useButton;

        public TradeDestination? SelectedDestination { get; private set; }
        public bool IsCustom { get; private set; }

        public TradeDestinationPickerDialog(Stronghold stronghold)
        {
            _stronghold = stronghold;
            InitializeComponent();
            LoadDestinations();
        }

        private void InitializeComponent()
        {
            this.Text = "Choose a trade destination";
            DesktopLayout.Dialog(this, new Size(850, 550), new Size(700, 450));

            var hint = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(10, 8, 10, 0),
                Text = $"Your reputation: {_stronghold.Reputation}. Choose a settlement or create a custom route."
            };

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            _list.Columns.Add("Destination", 160);
            _list.Columns.Add("Type", 80);
            _list.Columns.Add("Weeks", 70);
            _list.Columns.Add("Reputation (yours / required)", 220);
            DesktopLayout.Columns(_list, 29, 16, 12, 43);
            _list.DoubleClick += (_, _) => TryAcceptSelected();

            _useButton = new Button { Text = "Use selected", Size = new Size(120, 32) };
            var custom = new Button { Text = "Custom route...", Size = new Size(130, 32) };
            var cancel = new Button { Text = "Cancel", Size = new Size(90, 32), DialogResult = DialogResult.Cancel };
            _useButton.Click += (_, _) => TryAcceptSelected();
            custom.Click += Custom_Click;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(hint, 0, 0);
            layout.Controls.Add(_list, 0, 1);
            layout.Controls.Add(DesktopLayout.Actions(_useButton, custom, cancel), 0, 2);
            Controls.Add(layout);
            this.AcceptButton = _useButton;
            this.CancelButton = cancel;
        }

        private void LoadDestinations()
        {
            _list.Items.Clear();
            foreach (var dest in TradeDestinationService.GetInstance().GetDestinations())
            {
                bool open = TradeService.HasOpenRouteTo(_stronghold, dest.Id);
                bool pending = TradeService.HasPendingEstablish(_stronghold, dest.Id);
                bool locked = TradeService.ReputationBlocks(_stronghold, dest);
                string reason = open ? "Already established"
                    : pending ? "Being established"
                    : locked ? $"Need {dest.MinReputation - (long)_stronghold.Reputation} more"
                    : _stronghold.WaivedDestinationIds?.Contains(dest.Id) == true ? "Requirement waived"
                    : "Available";
                var item = new ListViewItem(dest.Name);
                item.SubItems.Add(dest.SettlementType.ToString());
                item.SubItems.Add(dest.DistanceWeeks.ToString());
                item.SubItems.Add($"{_stronghold.Reputation} / {dest.MinReputation} - {reason}");
                item.Tag = dest;
                if (open || pending || locked)
                    item.ForeColor = Color.Gray;
                _list.Items.Add(item);
            }

            if (_list.Items.Count > 0)
            {
                var firstAvailable = _list.Items.Cast<ListViewItem>().FirstOrDefault(i => i.ForeColor != Color.Gray);
                (firstAvailable ?? _list.Items[0]).Selected = true;
            }
        }

        private void TryAcceptSelected()
        {
            if (_list.SelectedItems.Count == 0)
            {
                MessageBox.Show("Select a destination, or click Custom route.", "Destination",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var dest = _list.SelectedItems[0].Tag as TradeDestination;
            if (dest == null) return;

            if (TradeService.HasOpenRouteTo(_stronghold, dest.Id))
            {
                MessageBox.Show($"A route to {dest.Name} is already open.", "Destination",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (TradeService.HasPendingEstablish(_stronghold, dest.Id))
            {
                MessageBox.Show($"Another Trade Office is already establishing a route to {dest.Name}.",
                    "Destination", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (TradeService.ReputationBlocks(_stronghold, dest))
            {
                MessageBox.Show($"Reputation {dest.MinReputation} is required for {dest.Name}.", "Destination",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SelectedDestination = dest;
            IsCustom = false;
            this.DialogResult = DialogResult.OK;
            Close();
        }

        private void Custom_Click(object? sender, EventArgs e)
        {
            using var custom = new CustomTradeRouteDialog();
            if (custom.ShowDialog(this) != DialogResult.OK || custom.Destination == null)
                return;

            if (custom.SaveToCatalog)
                TradeDestinationService.GetInstance().AddOrUpdate(custom.Destination);

            SelectedDestination = custom.Destination;
            IsCustom = true;
            this.DialogResult = DialogResult.OK;
            Close();
        }
    }
}
