using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Review generated arrivals, or build the list by hand, before anyone joins.</summary>
    public class ArrivalReviewDialog : Form
    {
        private readonly List<NPC> _people;
        private readonly ListView _list;

        public IReadOnlyList<NPC> People => _people;

        public ArrivalReviewDialog(IEnumerable<NPC> drafted)
        {
            _people = drafted?.Where(n => n != null).ToList() ?? new List<NPC>();
            Text = "Arrivals";
            Size = new Size(520, 460);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;

            var hint = new Label
            {
                Dock = DockStyle.Top,
                Height = 48,
                Text = "These people are not in the stronghold yet. Remove any you do not want, or add someone of your own. Nothing fancy is generated: peasants, and sometimes a trained worker whose best skill is at most 2."
            };
            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            _list.Columns.Add("Name", 240);
            _list.Columns.Add("Type", 160);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(8) };
            var add = new Button { Text = "Add someone", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            var accept = new Button { Text = "They join", AutoSize = true };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            add.Click += (_, _) => AddSomeone();
            remove.Click += (_, _) => RemoveSelected();
            accept.Click += (_, _) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            bar.Controls.AddRange(new Control[] { add, remove, accept, cancel });
            CancelButton = cancel;
            AcceptButton = accept;

            Controls.Add(_list);
            Controls.Add(bar);
            Controls.Add(hint);
            Reload();
        }

        private void Reload()
        {
            _list.Items.Clear();
            foreach (var npc in _people)
            {
                var item = new ListViewItem(npc.Name);
                item.SubItems.Add(npc.Type.ToString());
                item.Tag = npc.Id;
                _list.Items.Add(item);
            }
        }

        private void RemoveSelected()
        {
            if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not string id) return;
            _people.RemoveAll(n => n.Id == id);
            Reload();
        }

        private void AddSomeone()
        {
            using var dialog = new Form
            {
                Text = "Add someone",
                Size = new Size(360, 180),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false,
                MaximizeBox = false
            };
            var name = new TextBox { Location = new Point(110, 16), Width = 200 };
            var type = new ComboBox { Location = new Point(110, 48), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (NPCType value in Enum.GetValues<NPCType>())
                type.Items.Add(value);
            type.SelectedItem = NPCType.Peasant;
            var ok = new Button { Text = "Add", DialogResult = DialogResult.OK, Location = new Point(110, 90), Size = new Size(80, 28) };
            dialog.Controls.Add(new Label { Text = "Name", Location = new Point(16, 20), AutoSize = true });
            dialog.Controls.Add(name);
            dialog.Controls.Add(new Label { Text = "Type", Location = new Point(16, 52), AutoSize = true });
            dialog.Controls.Add(type);
            dialog.Controls.Add(ok);
            dialog.AcceptButton = ok;
            if (dialog.ShowDialog(this) != DialogResult.OK || type.SelectedItem is not NPCType picked)
                return;
            var npc = new NPC(picked, name.Text.Trim());
            TraitService.AssignRandomTraits(npc);
            npc.GenerateBio();
            _people.Add(npc);
            Reload();
        }
    }
}
