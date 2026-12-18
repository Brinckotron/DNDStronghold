using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Forms
{
    /// <summary>The event editor's fields for one table roll.</summary>
    internal static class TableRollEditor
    {
        public static Action Build(IWin32Window owner, FlowLayoutPanel root, EventEffect row, IReadOnlyList<EventDefinition> events, string? skipEventId, Stronghold? stronghold)
        {
            row.Roll ??= new TableRollSpec();
            var spec = row.Roll;
            spec.Prepare();

            var name = new TextBox { Width = 220, Text = spec.Name };
            var die = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
            die.Items.AddRange(new object[] { "d20", "d100" });
            die.SelectedIndex = spec.Die == TableDie.D100 ? 1 : 0;
            var dc = EditorBits.Spin(0, 200, spec.DC);
            var custom = new CheckBox { Text = "Custom at the table", AutoSize = true, Checked = spec.Custom };
            var prompt = new TextBox { Width = 640, Text = spec.Prompt };
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Name", name), EditorBits.Labeled("Die", die), EditorBits.Labeled("DC", dc)));
            root.Controls.Add(custom);
            root.Controls.Add(EditorBits.Labeled("What to tell the table", prompt));
            root.Controls.Add(EditorBits.Hint("The players roll the die. Someone types the number showing. The app adds the bonuses. The total succeeds when it reaches the DC. Custom means the die, the bonuses, the DC, and the notes can be changed when the roll is asked."));

            var bonuses = new ListBox { Width = 640, Height = 80, IntegralHeight = false };
            void ReloadBonuses()
            {
                object? current = bonuses.SelectedItem;
                bonuses.Items.Clear();
                foreach (var bonus in spec.Bonuses)
                    bonuses.Items.Add(bonus);
                if (current != null && bonuses.Items.Contains(current))
                    bonuses.SelectedItem = current;
            }
            ReloadBonuses();
            root.Controls.Add(EditorBits.Hint("Bonuses"));
            root.Controls.Add(bonuses);
            var bonusButtons = new FlowLayoutPanel { AutoSize = true };
            var addBonus = new Button { Text = "Add bonus", AutoSize = true };
            var editBonus = new Button { Text = "Edit", AutoSize = true };
            var removeBonus = new Button { Text = "Remove", AutoSize = true };
            addBonus.Click += (_, _) =>
            {
                var created = new RollBonus { Kind = RollBonusKind.Flat, Amount = 1, Text = "Bonus" };
                if (!BonusDialog.Edit(owner, created)) return;
                spec.Bonuses.Add(created);
                ReloadBonuses();
                bonuses.SelectedItem = created;
            };
            editBonus.Click += (_, _) =>
            {
                if (bonuses.SelectedItem is not RollBonus bonus) return;
                if (!BonusDialog.Edit(owner, bonus)) return;
                ReloadBonuses();
                bonuses.SelectedItem = bonus;
            };
            removeBonus.Click += (_, _) =>
            {
                if (bonuses.SelectedItem is not RollBonus bonus) return;
                spec.Bonuses.Remove(bonus);
                ReloadBonuses();
            };
            bonusButtons.Controls.Add(addBonus);
            bonusButtons.Controls.Add(editBonus);
            bonusButtons.Controls.Add(removeBonus);
            root.Controls.Add(bonusButtons);
            root.Controls.Add(EditorBits.Hint("Best skill is the highest level. Crew skill adds everyone assigned to the building who is not out on its current project. A worker type adds one per living person of that type. An ongoing project adds its workers, or their skill. Half cuts a skill bonus in half, rounding down. A bonus with tests is added only when those tests pass."));

            var successNote = new TextBox { Width = 640, Text = spec.SuccessNote };
            var failureNote = new TextBox { Width = 640, Text = spec.FailureNote };
            root.Controls.Add(EditorBits.Labeled("Note on a success", successNote));
            root.Controls.Add(EditorBits.Labeled("Note on a failure", failureNote));
            root.Controls.Add(EditorBits.Hint("A note is read at the table. It does not change the stronghold. Put the results in the effect list: an if that tests this roll, with the effects inside it, and an else for the other result. Those lines can be indented and moved like any other effect. The story can use the same test, such as [if roll \"Hold the fire\" success]. With no name, the latest roll is used."));

            return () =>
            {
                spec.Name = name.Text.Trim();
                spec.Die = die.SelectedIndex == 1 ? TableDie.D100 : TableDie.D20;
                spec.DC = (int)dc.Value;
                spec.Custom = custom.Checked;
                spec.Prompt = prompt.Text.Trim();
                spec.SuccessNote = successNote.Text.Trim();
                spec.FailureNote = failureNote.Text.Trim();
                spec.Prepare();
                row.Roll = spec;
            };
        }
    }
}
