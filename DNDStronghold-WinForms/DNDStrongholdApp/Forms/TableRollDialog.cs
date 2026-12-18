using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Asks for the face the players rolled. The app adds the bonuses. It does not roll the die.</summary>
    internal static class TableRollDialog
    {
        public static AskedRoll Ask(Stronghold stronghold, TableRollSpec spec, EventClock clock = default)
        {
            var working = spec.Copy();
            working.Prepare();
            using var dialog = new TableRollPrompt(stronghold, working, clock);
            var owner = Application.OpenForms.Cast<Form>().FirstOrDefault(form => form.Visible && !form.IsDisposed);
            if (owner == null) dialog.ShowDialog();
            else dialog.ShowDialog(owner);
            return new AskedRoll(working, dialog.Answer, dialog.Lines);
        }
    }

    internal class TableRollPrompt : Form
    {
        private readonly Stronghold _stronghold;
        private readonly TableRollSpec _spec;
        private readonly ChanceCheck? _check;
        private readonly EventClock _clock;
        private readonly bool _custom;
        private readonly NumericUpDown _face;
        private readonly Label _outcome;
        private readonly ComboBox? _die;
        private readonly NumericUpDown? _dc;
        private readonly ListBox? _bonuses;
        private bool _accepted;

        public TableRollResult Answer { get; private set; } = new TableRollResult();
        public IReadOnlyList<(string Label, int Amount)> Lines { get; private set; } = new List<(string, int)>();

        public TableRollPrompt(Stronghold stronghold, TableRollSpec spec, EventClock clock = default)
        {
            _stronghold = stronghold;
            _spec = spec;
            _clock = clock;
            _check = stronghold == null ? null : TableRollMath.BonusCheck(stronghold, spec);
            _custom = spec.Custom;
            Text = string.IsNullOrWhiteSpace(spec.Name) ? "Table roll" : spec.Name;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(520, _custom ? 620 : 420);
            Font = SystemFonts.MessageBoxFont;

            var root = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                AutoScroll = true,
                WrapContents = false,
                Padding = new Padding(12)
            };

            string prompt = string.IsNullOrWhiteSpace(spec.Prompt)
                ? "Roll the die at the table and enter the number showing. The app adds the bonuses."
                : spec.Prompt;
            root.Controls.Add(EditorBits.Hint(prompt));

            if (_custom)
            {
                _die = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
                _die.Items.AddRange(new object[] { "d20", "d100" });
                _die.SelectedIndex = spec.Die == TableDie.D100 ? 1 : 0;
                _dc = EditorBits.Spin(0, 200, spec.DC);
                root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Die", _die), EditorBits.Labeled("DC", _dc)));
                _die.SelectedIndexChanged += (_, _) =>
                {
                    ReadCustom();
                    FitFace();
                    ShowOutcome();
                };
                _dc.ValueChanged += (_, _) =>
                {
                    ReadCustom();
                    ShowOutcome();
                };

                _bonuses = new ListBox { Width = 460, Height = 90, IntegralHeight = false };
                ReloadBonuses();
                root.Controls.Add(EditorBits.Hint("Bonuses"));
                root.Controls.Add(_bonuses);
                var bonusButtons = new FlowLayoutPanel { AutoSize = true };
                var add = new Button { Text = "Add bonus", AutoSize = true };
                var edit = new Button { Text = "Edit", AutoSize = true };
                var remove = new Button { Text = "Remove", AutoSize = true };
                add.Click += (_, _) =>
                {
                    var created = new RollBonus { Kind = RollBonusKind.Flat, Amount = 1, Text = "Bonus" };
                    if (!BonusDialog.Edit(this, created)) return;
                    _spec.Bonuses.Add(created);
                    ReloadBonuses();
                    ShowOutcome();
                };
                edit.Click += (_, _) =>
                {
                    if (_bonuses.SelectedItem is not RollBonus bonus) return;
                    if (!BonusDialog.Edit(this, bonus)) return;
                    ReloadBonuses();
                    ShowOutcome();
                };
                remove.Click += (_, _) =>
                {
                    if (_bonuses.SelectedItem is not RollBonus bonus) return;
                    _spec.Bonuses.Remove(bonus);
                    ReloadBonuses();
                    ShowOutcome();
                };
                bonusButtons.Controls.Add(add);
                bonusButtons.Controls.Add(edit);
                bonusButtons.Controls.Add(remove);
                root.Controls.Add(bonusButtons);

                var success = new TextBox { Width = 460, Text = spec.SuccessNote };
                var failure = new TextBox { Width = 460, Text = spec.FailureNote };
                success.TextChanged += (_, _) => _spec.SuccessNote = success.Text.Trim();
                failure.TextChanged += (_, _) => _spec.FailureNote = failure.Text.Trim();
                root.Controls.Add(EditorBits.Labeled("Note on a success", success));
                root.Controls.Add(EditorBits.Labeled("Note on a failure", failure));
                root.Controls.Add(EditorBits.Hint("Notes are for the table. The success and failure effects from the event stay as they were written."));
            }
            else
            {
                root.Controls.Add(EditorBits.Hint($"{(spec.Die == TableDie.D100 ? "d100" : "d20")}, DC {spec.DC}."));
                var breakdown = TableRollMath.Breakdown(_stronghold, spec, _check, _clock);
                string bonuses = breakdown.Count == 0
                    ? "No bonuses."
                    : string.Join(Environment.NewLine, breakdown.Select(line => line.Label + " " + Signed(line.Amount)));
                root.Controls.Add(EditorBits.Hint(bonuses));
            }

            _face = EditorBits.Spin(1, spec.Sides, 1);
            _face.ValueChanged += (_, _) => ShowOutcome();
            root.Controls.Add(EditorBits.Labeled("Number on the die", _face));
            _outcome = new Label { AutoSize = true, MaximumSize = new Size(460, 0) };
            root.Controls.Add(_outcome);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 48,
                Padding = new Padding(8)
            };
            var ok = new Button { Text = "Use this roll", AutoSize = true };
            ok.Click += (_, _) =>
            {
                if (_custom) ReadCustom();
                Lines = TableRollMath.Breakdown(_stronghold, _spec, _check, _clock);
                int bonus = Lines.Sum(line => line.Amount);
                Answer = TableRollMath.Make(_spec, (int)_face.Value, bonus);
                _accepted = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            buttons.Controls.Add(ok);
            AcceptButton = ok;
            Controls.Add(root);
            Controls.Add(buttons);
            FormClosing += (_, e) =>
            {
                if (!_accepted) e.Cancel = true;
            };
            ShowOutcome();
        }

        private void ReadCustom()
        {
            if (_die != null)
                _spec.Die = _die.SelectedIndex == 1 ? TableDie.D100 : TableDie.D20;
            if (_dc != null)
                _spec.DC = (int)_dc.Value;
        }

        private void FitFace()
        {
            _face.Maximum = _spec.Sides;
            if (_face.Value > _face.Maximum) _face.Value = _face.Maximum;
        }

        private void ReloadBonuses()
        {
            if (_bonuses == null) return;
            object? current = _bonuses.SelectedItem;
            _bonuses.Items.Clear();
            foreach (var bonus in _spec.Bonuses)
                _bonuses.Items.Add(bonus);
            if (current != null && _bonuses.Items.Contains(current))
                _bonuses.SelectedItem = current;
        }

        private void ShowOutcome()
        {
            if (_custom) ReadCustom();
            int bonus = TableRollMath.TotalBonus(_stronghold, _spec, _check);
            var result = TableRollMath.Make(_spec, (int)_face.Value, bonus);
            string note = result.Success ? _spec.SuccessNote : _spec.FailureNote;
            string effects = EffectLine(result.Success ? _spec.SuccessEffects : _spec.FailureEffects);
            string text = result.Sentence();
            if (!string.IsNullOrWhiteSpace(note)) text += Environment.NewLine + note.Trim();
            if (effects.Length > 0) text += Environment.NewLine + effects;
            _outcome.Text = text;
        }

        private static string EffectLine(List<EventEffect>? effects)
        {
            if (effects == null || effects.Count == 0) return string.Empty;
            var names = effects.Where(effect => effect != null).Select(effect => effect.Body()).ToList();
            return names.Count == 0 ? string.Empty : string.Join("; ", names);
        }

        private static string Signed(int value) => value > 0 ? "+" + value : value.ToString();
    }

    internal static class BonusDialog
    {
        public static bool Edit(IWin32Window owner, RollBonus bonus)
        {
            using var dialog = new BonusForm(bonus);
            return dialog.ShowDialog(owner) == DialogResult.OK;
        }

        private class BonusForm : Form
        {
            private readonly RollBonus _bonus;
            private readonly List<EventCondition> _conditions;
            private readonly ComboBox _kind;
            private readonly NumericUpDown _amount;
            private readonly TextBox _label;
            private readonly ComboBox _skill;
            private readonly ComboBox _building;
            private readonly ComboBox _type;
            private readonly ComboBox _project;
            private readonly ComboBox _projectSkill;
            private readonly CheckBox _half;
            private readonly ListBox _conditionList;
            private readonly Label _hint;
            private readonly Control _amountRow;
            private readonly Control _labelRow;
            private readonly Control _skillRow;
            private readonly Control _buildingRow;
            private readonly Control _typeRow;
            private readonly Control _projectRow;
            private readonly Control _projectSkillRow;

            public BonusForm(RollBonus bonus)
            {
                _bonus = bonus;
                _conditions = bonus.Conditions?.Select(condition => condition.Copy()).ToList() ?? new List<EventCondition>();
                Text = "Bonus";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                MinimizeBox = false;
                MaximizeBox = false;
                ShowInTaskbar = false;
                ClientSize = new Size(520, 620);
                Font = SystemFonts.MessageBoxFont;

                var root = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    AutoScroll = true,
                    Padding = new Padding(12)
                };
                _kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
                _kind.Items.AddRange(new object[]
                {
                    "Flat", "Best skill", "Crew skill", "Worker type", "Ongoing project", "Building level", "Morale", "Reputation"
                });
                _kind.SelectedIndex = bonus.Kind switch
                {
                    RollBonusKind.Skill => 1,
                    RollBonusKind.Crew => 2,
                    RollBonusKind.Workers => 3,
                    RollBonusKind.Project => 4,
                    RollBonusKind.Building => 5,
                    RollBonusKind.Morale => 6,
                    RollBonusKind.Reputation => 7,
                    _ => 0
                };
                _amount = EditorBits.Spin(-20, 20, bonus.Amount == 0 ? 1 : bonus.Amount);
                _label = new TextBox { Width = 180, Text = bonus.Kind == RollBonusKind.Flat ? bonus.Text : "Bonus" };
                _skill = EditorBits.SkillCombo();
                EditorBits.SelectString(_skill, bonus.Kind is RollBonusKind.Skill or RollBonusKind.Crew ? bonus.Text : string.Empty);
                _building = EditorBits.BuildingCombo();
                EditorBits.SelectBuilding(_building, bonus.Kind == RollBonusKind.Building ? bonus.Text : bonus.Post);
                _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
                foreach (string name in Enum.GetNames<NPCType>())
                    _type.Items.Add(name);
                EditorBits.SelectString(_type, bonus.Kind == RollBonusKind.Workers ? bonus.Text : NPCType.Militia.ToString());
                _project = ProjectCombo(bonus.Kind == RollBonusKind.Project ? bonus.Text : string.Empty);
                _projectSkill = EditorBits.SkillCombo();
                if (_projectSkill.Items.Count > 0) _projectSkill.Items[0] = "(number of workers)";
                EditorBits.SelectString(_projectSkill, bonus.Skill);
                _half = new CheckBox { Text = "Half the skill", AutoSize = true, Checked = bonus.Half };
                _conditionList = new ListBox { Width = 460, Height = 80, IntegralHeight = false };
                _hint = EditorBits.Hint("");
                _amountRow = EditorBits.Labeled("Amount", _amount);
                _labelRow = EditorBits.Labeled("Label", _label);
                _skillRow = EditorBits.Labeled("Skill", _skill);
                _buildingRow = EditorBits.Labeled("Building", _building);
                _typeRow = EditorBits.Labeled("Worker type", _type);
                _projectRow = EditorBits.Labeled("Project", _project);
                _projectSkillRow = EditorBits.Labeled("From the project", _projectSkill);
                _kind.SelectedIndexChanged += (_, _) => ShowKind();
                root.Controls.Add(EditorBits.Labeled("Bonus", _kind));
                root.Controls.Add(_amountRow);
                root.Controls.Add(_labelRow);
                root.Controls.Add(_skillRow);
                root.Controls.Add(_typeRow);
                root.Controls.Add(_buildingRow);
                root.Controls.Add(_projectRow);
                root.Controls.Add(_projectSkillRow);
                root.Controls.Add(_half);
                root.Controls.Add(_hint);
                root.Controls.Add(EditorBits.Hint("Tests"));
                root.Controls.Add(_conditionList);
                var conditionButtons = new FlowLayoutPanel { AutoSize = true };
                var add = new Button { Text = "Add test", AutoSize = true };
                var edit = new Button { Text = "Edit", AutoSize = true };
                var remove = new Button { Text = "Remove", AutoSize = true };
                add.Click += (_, _) => { if (EventRowDialogs.AddCondition(this, _conditions)) ReloadConditions(); };
                edit.Click += (_, _) =>
                {
                    if (_conditionList.SelectedItem is not EventCondition condition) return;
                    if (EventRowDialogs.EditCondition(this, condition)) ReloadConditions();
                };
                remove.Click += (_, _) =>
                {
                    if (_conditionList.SelectedItem is not EventCondition condition) return;
                    _conditions.Remove(condition);
                    ReloadConditions();
                };
                conditionButtons.Controls.Add(add);
                conditionButtons.Controls.Add(edit);
                conditionButtons.Controls.Add(remove);
                root.Controls.Add(conditionButtons);
                ReloadConditions();

                var buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    FlowDirection = FlowDirection.RightToLeft,
                    Height = 44,
                    Padding = new Padding(8)
                };
                var ok = new Button { Text = "OK", AutoSize = true };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
                ok.Click += (_, _) =>
                {
                    Apply();
                    DialogResult = DialogResult.OK;
                };
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                Controls.Add(root);
                Controls.Add(buttons);
                AcceptButton = ok;
                CancelButton = cancel;
                ShowKind();
            }

            private void ShowKind()
            {
                int kind = _kind.SelectedIndex;
                _amountRow.Visible = kind == 0;
                _labelRow.Visible = kind == 0;
                _skillRow.Visible = kind is 1 or 2;
                _typeRow.Visible = kind == 3;
                _buildingRow.Visible = kind is 1 or 2 or 3 or 4 or 5;
                _projectRow.Visible = kind == 4;
                _projectSkillRow.Visible = kind == 4;
                _half.Visible = kind is 1 or 2 or 4;
                _hint.Text = kind switch
                {
                    1 => "The best level of that skill. A building limits it to people working there. Half rounds down.",
                    2 => "Adds the skill of everyone assigned to the building who is not out on its current project. Half rounds the total down.",
                    3 => "One for each living person of this type. A building counts only people assigned there, including those on its project.",
                    4 => "The project must be running. With no skill, this is the number of workers on it. With a skill, it is their total, and half rounds that down.",
                    5 => "The highest level of a standing building of this type.",
                    6 => "Morale is a band: under 20 is -2, under 40 is -1, under 60 is 0, under 80 is +1, and 80 or more is +2.",
                    7 => "Reputation is a band: under 10 is -1, under 20 is 0, under 40 is +1, and 40 or more is +2.",
                    _ => "A fixed number. The label is only so the table can see where it came from."
                };
            }

            private void ReloadConditions()
            {
                object? current = _conditionList.SelectedItem;
                _conditionList.Items.Clear();
                foreach (var condition in _conditions)
                    _conditionList.Items.Add(condition);
                if (current != null && _conditionList.Items.Contains(current))
                    _conditionList.SelectedItem = current;
            }

            private static ComboBox ProjectCombo(string current)
            {
                var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 220 };
                try
                {
                    var data = BuildingTypeService.GetInstance().GetBuildingData();
                    var names = (data.buildings ?? new List<BuildingInfo>())
                        .SelectMany(building => building.availableProjects ?? new List<AvailableProjectInfo>())
                        .Select(project => project.projectName)
                        .Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(name => name);
                    foreach (string name in names)
                        box.Items.Add(name);
                }
                catch
                {
                    // The list can still be typed by hand.
                }
                box.Text = current ?? string.Empty;
                return box;
            }

            private void Apply()
            {
                _bonus.Amount = 0;
                _bonus.Text = string.Empty;
                _bonus.Post = string.Empty;
                _bonus.Skill = string.Empty;
                _bonus.Half = false;
                _bonus.Conditions = _conditions;
                switch (_kind.SelectedIndex)
                {
                    case 1:
                        _bonus.Kind = RollBonusKind.Skill;
                        _bonus.Text = Chosen(_skill);
                        _bonus.Post = EditorBits.SelectedBuilding(_building);
                        _bonus.Half = _half.Checked;
                        break;
                    case 2:
                        _bonus.Kind = RollBonusKind.Crew;
                        _bonus.Text = Chosen(_skill);
                        _bonus.Post = EditorBits.SelectedBuilding(_building);
                        _bonus.Half = _half.Checked;
                        break;
                    case 3:
                        _bonus.Kind = RollBonusKind.Workers;
                        _bonus.Text = _type.SelectedItem?.ToString() ?? string.Empty;
                        _bonus.Post = EditorBits.SelectedBuilding(_building);
                        break;
                    case 4:
                        _bonus.Kind = RollBonusKind.Project;
                        _bonus.Text = _project.Text.Trim();
                        _bonus.Post = EditorBits.SelectedBuilding(_building);
                        _bonus.Skill = Chosen(_projectSkill);
                        _bonus.Half = _half.Checked && _bonus.Skill.Length > 0;
                        break;
                    case 5:
                        _bonus.Kind = RollBonusKind.Building;
                        _bonus.Text = EditorBits.SelectedBuilding(_building);
                        break;
                    case 6:
                        _bonus.Kind = RollBonusKind.Morale;
                        break;
                    case 7:
                        _bonus.Kind = RollBonusKind.Reputation;
                        break;
                    default:
                        _bonus.Kind = RollBonusKind.Flat;
                        _bonus.Amount = (int)_amount.Value;
                        _bonus.Text = string.IsNullOrWhiteSpace(_label.Text) ? "Bonus" : _label.Text.Trim();
                        break;
                }
            }

            private static string Chosen(ComboBox box) =>
                box.SelectedIndex <= 0 ? string.Empty : box.SelectedItem?.ToString() ?? string.Empty;
        }
    }
}
