using System;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>
    /// DM tool: set morale, pause weekly drift, and add a timed shift.
    /// A timed shift moves morale immediately and raises or lowers the resting point until it ends.
    /// </summary>
    public class DmMoraleDialog : Form
    {
        private readonly GameStateService _game;
        private readonly NumericUpDown _morale;
        private readonly CheckBox _hold;
        private readonly CheckBox _untilRemoved;
        private readonly NumericUpDown _weeks;
        private readonly Label _baselineLabel;
        private readonly ListView _effects;

        public DmMoraleDialog(GameStateService game)
        {
            _game = game;
            var stronghold = game.GetCurrentStronghold();
            Text = "Morale";
            Size = new Size(640, 560);
            MinimumSize = new Size(560, 480);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

            root.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(600, 0),
                Margin = new Padding(0, 0, 0, 8),
                Text = "Weekly drift moves morale toward its resting point by at most 3, unless you hold it. " +
                       "Deaths, raids, and feasts still move morale while it is held. " +
                       "A timed effect changes morale immediately and shifts the resting point until it ends."
            }, 0, 0);

            var settings = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, AutoSize = true };
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            settings.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

            _morale = new NumericUpDown { Minimum = 0, Maximum = 100, Value = Math.Clamp(stronghold.CurrentMorale, 0, 100), Width = 80 };
            _baselineLabel = new Label { AutoSize = true, Margin = new Padding(8, 6, 0, 0) };
            var moraleRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            moraleRow.Controls.Add(_morale);
            moraleRow.Controls.Add(_baselineLabel);

            bool until = stronghold.MoraleHoldWeeks < 0;
            bool held = stronghold.MoraleHoldWeeks != 0;
            _hold = new CheckBox { Text = "Hold against weekly drift", AutoSize = true, Checked = held, Margin = new Padding(0, 6, 12, 0) };
            _untilRemoved = new CheckBox { Text = "Until I release it", AutoSize = true, Checked = until, Margin = new Padding(0, 6, 8, 0) };
            _weeks = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 104,
                Width = 70,
                Value = stronghold.MoraleHoldWeeks > 0 ? stronghold.MoraleHoldWeeks : 4
            };
            var holdRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            holdRow.Controls.Add(_hold);
            holdRow.Controls.Add(_weeks);
            holdRow.Controls.Add(new Label { Text = "weeks", AutoSize = true, Margin = new Padding(4, 6, 8, 0) });
            holdRow.Controls.Add(_untilRemoved);
            _hold.CheckedChanged += (_, _) => UpdateHoldFields();
            _untilRemoved.CheckedChanged += (_, _) => UpdateHoldFields();

            settings.Controls.Add(new Label { Text = "Current morale", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 0);
            settings.Controls.Add(moraleRow, 1, 0);
            settings.Controls.Add(holdRow, 0, 1);
            settings.SetColumnSpan(holdRow, 2);
            root.Controls.Add(settings, 0, 1);

            var effectsBox = new GroupBox { Text = "Timed effects", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var effectsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            effectsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            effectsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            _effects = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            _effects.Columns.Add("Name", 180);
            _effects.Columns.Add("Shift", 70);
            _effects.Columns.Add("Weeks", 70);
            _effects.Columns.Add("Description", 240);
            var effectButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            var add = new Button { Text = "Add effect", Width = 110, Height = 28 };
            var remove = new Button { Text = "Remove", Width = 90, Height = 28 };
            add.Click += (_, _) => AddEffect();
            remove.Click += (_, _) => RemoveEffect();
            effectButtons.Controls.Add(add);
            effectButtons.Controls.Add(remove);
            effectsLayout.Controls.Add(_effects, 0, 0);
            effectsLayout.Controls.Add(effectButtons, 0, 1);
            effectsBox.Controls.Add(effectsLayout);
            root.Controls.Add(effectsBox, 0, 2);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var close = new Button { Text = "Close", Width = 90, Height = 28, DialogResult = DialogResult.Cancel };
            var apply = new Button { Text = "Apply morale and hold", Width = 170, Height = 28 };
            apply.Click += (_, _) => ApplySettings();
            buttons.Controls.Add(close);
            buttons.Controls.Add(apply);
            root.Controls.Add(buttons, 0, 3);

            Controls.Add(root);
            CancelButton = close;
            AcceptButton = apply;
            UpdateHoldFields();
            RefreshEffects();
        }

        private void UpdateHoldFields()
        {
            _untilRemoved.Enabled = _hold.Checked;
            _weeks.Enabled = _hold.Checked && !_untilRemoved.Checked;
        }

        private void RefreshEffects()
        {
            var stronghold = _game.GetCurrentStronghold();
            int baseline = _game.GetMoraleBaseline();
            _baselineLabel.Text = $"Resting point {baseline}. Status: {_game.GetMoraleStatus()}.";
            _morale.Value = Math.Clamp(stronghold.CurrentMorale, 0, 100);

            string? selected = _effects.SelectedItems.Count > 0 ? _effects.SelectedItems[0].Tag as string : null;
            _effects.Items.Clear();
            stronghold.TemporaryMoraleEffects ??= new System.Collections.Generic.List<TemporaryMoraleEffect>();
            foreach (var effect in stronghold.TemporaryMoraleEffects)
            {
                string shift = effect.MoraleBonus > 0 ? $"+{effect.MoraleBonus}" : effect.MoraleBonus.ToString();
                var item = new ListViewItem(string.IsNullOrWhiteSpace(effect.Name) ? "Effect" : effect.Name);
                item.SubItems.Add(shift);
                item.SubItems.Add(effect.DurationWeeks.ToString());
                item.SubItems.Add(effect.Description ?? "");
                item.Tag = effect.Id;
                _effects.Items.Add(item);
                if (effect.Id == selected)
                    item.Selected = true;
            }
        }

        private void ApplySettings()
        {
            _game.SetCurrentMorale((int)_morale.Value);
            _game.SetMoraleHold(_hold.Checked, _untilRemoved.Checked, (int)_weeks.Value);
            RefreshEffects();
        }

        private void AddEffect()
        {
            using var editor = new MoraleEffectEditor();
            if (editor.ShowDialog(this) != DialogResult.OK) return;
            _game.AddTemporaryMoraleEffect(editor.EffectName, editor.Bonus, editor.Weeks, editor.Description);
            RefreshEffects();
        }

        private void RemoveEffect()
        {
            if (_effects.SelectedItems.Count == 0) return;
            string? id = _effects.SelectedItems[0].Tag as string;
            if (string.IsNullOrEmpty(id)) return;
            var answer = MessageBox.Show(this,
                "End this effect now? Morale moves back by the amount it changed when the effect began.",
                "Remove effect",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);
            if (answer != DialogResult.OK) return;
            _game.RemoveTemporaryMoraleEffect(id);
            RefreshEffects();
        }

        private sealed class MoraleEffectEditor : Form
        {
            private readonly TextBox _name;
            private readonly NumericUpDown _bonus;
            private readonly NumericUpDown _weeks;
            private readonly TextBox _description;

            public string EffectName => _name.Text.Trim();
            public int Bonus => (int)_bonus.Value;
            public int Weeks => (int)_weeks.Value;
            public string Description => _description.Text.Trim();

            public MoraleEffectEditor()
            {
                Text = "Timed morale effect";
                Size = new Size(420, 280);
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;

                var root = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 2,
                    Padding = new Padding(12)
                };
                root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
                root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                root.RowCount = 4;

                _name = new TextBox { Dock = DockStyle.Fill, MaxLength = 80 };
                _bonus = new NumericUpDown { Minimum = -50, Maximum = 50, Value = 10, Width = 80 };
                _weeks = new NumericUpDown { Minimum = 1, Maximum = 52, Value = 4, Width = 80 };
                _description = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };

                root.Controls.Add(new Label { Text = "Name", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 0);
                root.Controls.Add(_name, 1, 0);
                root.Controls.Add(new Label { Text = "Shift", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 1);
                root.Controls.Add(_bonus, 1, 1);
                root.Controls.Add(new Label { Text = "Weeks", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 2);
                root.Controls.Add(_weeks, 1, 2);
                root.Controls.Add(_description, 1, 3);
                root.Controls.Add(new Label { Text = "Note", AutoSize = true }, 0, 3);

                var buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    FlowDirection = FlowDirection.RightToLeft,
                    Height = 44,
                    Padding = new Padding(8)
                };
                var cancel = new Button { Text = "Cancel", Width = 90, Height = 28, DialogResult = DialogResult.Cancel };
                var ok = new Button { Text = "Add", Width = 90, Height = 28 };
                ok.Click += (_, _) =>
                {
                    if (string.IsNullOrWhiteSpace(_name.Text))
                    {
                        MessageBox.Show(this, "Name the effect. It will appear in the journal.", "Morale effect",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    if (_bonus.Value == 0)
                    {
                        MessageBox.Show(this, "The shift has to raise or lower morale.", "Morale effect",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    DialogResult = DialogResult.OK;
                    Close();
                };
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                Controls.Add(root);
                Controls.Add(buttons);
                AcceptButton = ok;
                CancelButton = cancel;
            }
        }
    }
}
