using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Forms
{
    /// <summary>DM tool: chosen people leave. This is not a death and does not apply the death penalty to morale.</summary>
    public class DepartureDialog : Form
    {
        private readonly CheckedListBox _people;
        private readonly TextBox _reason;

        public List<string> SelectedIds { get; } = new List<string>();
        public string Reason => _reason.Text.Trim();

        public DepartureDialog(Stronghold stronghold)
        {
            Text = "Send people away";
            Size = new Size(440, 480);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;

            var hint = new Label
            {
                Dock = DockStyle.Top,
                Height = 40,
                Text = "They leave the stronghold. This is a departure, not a death."
            };
            _people = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
            foreach (var npc in stronghold.NPCs.Where(n => n.IsAlive).OrderBy(n => n.Name))
                _people.Items.Add(new Person(npc.Id, $"{npc.Name} ({npc.Type})"));

            _reason = new TextBox { Dock = DockStyle.Bottom, Height = 48, Multiline = true };
            var reasonLabel = new Label { Dock = DockStyle.Bottom, Height = 20, Text = "Why they leave" };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40 };
            var ok = new Button { Text = "They leave", AutoSize = true };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            ok.Click += (_, _) => AcceptLeaving();
            bar.Controls.Add(ok);
            bar.Controls.Add(cancel);
            CancelButton = cancel;

            Controls.Add(_people);
            Controls.Add(reasonLabel);
            Controls.Add(_reason);
            Controls.Add(bar);
            Controls.Add(hint);
        }

        private void AcceptLeaving()
        {
            SelectedIds.Clear();
            foreach (var item in _people.CheckedItems)
            {
                if (item is Person person)
                    SelectedIds.Add(person.Id);
            }
            if (SelectedIds.Count == 0)
            {
                MessageBox.Show(this, "Choose at least one person.", "Send people away",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        private sealed class Person
        {
            public string Id { get; }
            public string Label { get; }
            public Person(string id, string label) { Id = id; Label = label; }
            public override string ToString() => Label;
        }
    }
}
