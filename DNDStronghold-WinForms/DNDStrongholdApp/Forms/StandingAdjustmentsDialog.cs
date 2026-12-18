using System;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>DM tool: weekly income or upkeep that runs for a set number of weeks or until removed.</summary>
    public class StandingAdjustmentsDialog : Form
    {
        private readonly GameStateService _game;
        private readonly ListView _list;

        public StandingAdjustmentsDialog(GameStateService game)
        {
            _game = game;
            Text = "Standing income and upkeep";
            Size = new Size(760, 480);
            MinimumSize = new Size(640, 400);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

            root.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(700, 0),
                Text = "Each entry is collected on every week you advance. " +
                       "Players see the name and the amount in the resource breakdown. " +
                       "A private note stays in this list. " +
                       "Gold upkeep here is ordinary spending and does not count as unavoidable Keep upkeep."
            }, 0, 0);

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false
            };
            _list.Columns.Add("Name", 200);
            _list.Columns.Add("Flow", 80);
            _list.Columns.Add("Amount", 110);
            _list.Columns.Add("Duration", 120);
            _list.Columns.Add("Note", 180);
            _list.DoubleClick += (_, _) => EditSelected();
            root.Controls.Add(_list, 0, 1);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft
            };
            var close = new Button { Text = "Close", Width = 90, Height = 28, DialogResult = DialogResult.Cancel };
            var remove = new Button { Text = "Remove", Width = 90, Height = 28 };
            var edit = new Button { Text = "Edit", Width = 90, Height = 28 };
            var add = new Button { Text = "Add", Width = 90, Height = 28 };
            remove.Click += (_, _) => RemoveSelected();
            edit.Click += (_, _) => EditSelected();
            add.Click += (_, _) => AddNew();
            buttons.Controls.Add(close);
            buttons.Controls.Add(remove);
            buttons.Controls.Add(edit);
            buttons.Controls.Add(add);
            root.Controls.Add(buttons, 0, 2);

            Controls.Add(root);
            CancelButton = close;
            LoadList();
        }

        private Stronghold Stronghold => _game.GetCurrentStronghold();

        private void LoadList()
        {
            string? selected = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as string : null;
            _list.Items.Clear();
            Stronghold.StandingAdjustments ??= new System.Collections.Generic.List<StandingAdjustment>();
            foreach (var adj in Stronghold.StandingAdjustments)
            {
                var item = new ListViewItem(string.IsNullOrWhiteSpace(adj.Name) ? "Adjustment" : adj.Name);
                item.SubItems.Add(adj.FlowLabel);
                item.SubItems.Add($"{adj.SignedAmount} {adj.ResourceType}");
                item.SubItems.Add(adj.DurationLabel);
                item.SubItems.Add(adj.DmNote ?? "");
                item.Tag = adj.Id;
                item.ForeColor = adj.IsIncome ? Color.DarkGreen : Color.DarkRed;
                _list.Items.Add(item);
                if (adj.Id == selected)
                    item.Selected = true;
            }
        }

        private StandingAdjustment? Selected()
        {
            if (_list.SelectedItems.Count == 0) return null;
            string? id = _list.SelectedItems[0].Tag as string;
            return Stronghold.StandingAdjustments?.Find(a => a.Id == id);
        }

        private void AddNew()
        {
            var created = new StandingAdjustment();
            using var editor = new StandingAdjustmentEditor(created);
            if (editor.ShowDialog(this) != DialogResult.OK) return;
            _game.AddStandingAdjustment(created);
            LoadList();
        }

        private void EditSelected()
        {
            var adj = Selected();
            if (adj == null) return;
            using var editor = new StandingAdjustmentEditor(adj);
            if (editor.ShowDialog(this) != DialogResult.OK) return;
            _game.UpdateStandingAdjustment(adj);
            LoadList();
        }

        private void RemoveSelected()
        {
            var adj = Selected();
            if (adj == null) return;
            var answer = MessageBox.Show(this,
                $"Remove {adj.Name}? It will not be collected on the next week. Gold or goods already collected stay collected.",
                "Remove adjustment",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);
            if (answer != DialogResult.OK) return;
            _game.RemoveStandingAdjustment(adj.Id);
            LoadList();
        }
    }

    public class StandingAdjustmentEditor : Form
    {
        private readonly StandingAdjustment _adjustment;
        private readonly TextBox _name;
        private readonly ComboBox _resource;
        private readonly RadioButton _income;
        private readonly RadioButton _upkeep;
        private readonly NumericUpDown _amount;
        private readonly CheckBox _untilRemoved;
        private readonly NumericUpDown _weeks;
        private readonly TextBox _note;

        public StandingAdjustmentEditor(StandingAdjustment adjustment)
        {
            _adjustment = adjustment;
            Text = string.IsNullOrWhiteSpace(adjustment.Name) ? "Add adjustment" : "Edit adjustment";
            Size = new Size(440, 420);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 8,
                Padding = new Padding(12)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int i = 0; i < 7; i++)
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _name = new TextBox { Dock = DockStyle.Fill, MaxLength = 80, Text = adjustment.Name };
            _resource = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Left, Width = 160 };
            foreach (ResourceType type in Enum.GetValues<ResourceType>())
                _resource.Items.Add(type);
            _resource.SelectedItem = adjustment.ResourceType;

            _income = new RadioButton { Text = "Income", AutoSize = true, Checked = adjustment.IsIncome };
            _upkeep = new RadioButton { Text = "Upkeep", AutoSize = true, Checked = !adjustment.IsIncome };
            var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            flow.Controls.Add(_income);
            flow.Controls.Add(_upkeep);

            _amount = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 100000,
                Value = Math.Clamp(adjustment.Amount <= 0 ? 1 : adjustment.Amount, 1, 100000),
                Width = 100
            };
            _untilRemoved = new CheckBox { Text = "Until I remove it", AutoSize = true, Checked = adjustment.UntilRemoved };
            _weeks = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 104,
                Value = Math.Clamp(adjustment.WeeksRemaining <= 0 ? 4 : adjustment.WeeksRemaining, 1, 104),
                Width = 80
            };
            _untilRemoved.CheckedChanged += (_, _) => _weeks.Enabled = !_untilRemoved.Checked;
            _weeks.Enabled = !_untilRemoved.Checked;
            var duration = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            duration.Controls.Add(_weeks);
            duration.Controls.Add(new Label { Text = "weeks", AutoSize = true, Margin = new Padding(6, 6, 0, 0) });
            duration.Controls.Add(_untilRemoved);

            _note = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Text = adjustment.DmNote ?? ""
            };

            int row = 0;
            AddRow(root, "Name", _name, row++);
            AddRow(root, "Resource", _resource, row++);
            AddRow(root, "Flow", flow, row++);
            AddRow(root, "Per week", _amount, row++);
            AddRow(root, "Duration", duration, row++);
            root.Controls.Add(new Label { Text = "Private note", AutoSize = true, Margin = new Padding(0, 8, 0, 0) }, 0, row);
            root.SetColumnSpan(_note, 2);
            root.Controls.Add(_note, 0, row + 1);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 44,
                Padding = new Padding(8)
            };
            var cancel = new Button { Text = "Cancel", Width = 90, Height = 28, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "Save", Width = 90, Height = 28 };
            ok.Click += Save_Click;
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);

            Controls.Add(root);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private static void AddRow(TableLayoutPanel root, string label, Control editor, int row)
        {
            root.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            root.Controls.Add(editor, 1, row);
        }

        private void Save_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_name.Text))
            {
                MessageBox.Show(this, "Give this adjustment a name. Players will see it.", "Adjustment",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_resource.SelectedItem is not ResourceType resource)
                return;

            _adjustment.Name = _name.Text.Trim();
            _adjustment.ResourceType = resource;
            _adjustment.IsIncome = _income.Checked;
            _adjustment.Amount = (int)_amount.Value;
            _adjustment.UntilRemoved = _untilRemoved.Checked;
            _adjustment.WeeksRemaining = (int)_weeks.Value;
            _adjustment.DmNote = _note.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
