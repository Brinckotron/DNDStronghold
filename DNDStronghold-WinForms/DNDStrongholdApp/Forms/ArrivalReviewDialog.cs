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
            DesktopLayout.Dialog(this, new Size(560, 500), new Size(480, 380));

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(10)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var hint = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8),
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
            DesktopLayout.Columns(_list, 3, 2);

            var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var leftBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            var add = new Button { Text = "Add someone", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            add.Click += (_, _) => AddSomeone();
            remove.Click += (_, _) => RemoveSelected();
            leftBar.Controls.AddRange(new Control[] { add, remove });
            var accept = new Button { Text = "They join", AutoSize = true };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            accept.Click += (_, _) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            var rightBar = DesktopLayout.Actions(cancel, accept);
            rightBar.WrapContents = false;
            bar.Controls.Add(leftBar, 0, 0);
            bar.Controls.Add(rightBar, 1, 0);
            CancelButton = cancel;
            AcceptButton = accept;

            root.Controls.Add(hint, 0, 0);
            root.Controls.Add(_list, 0, 1);
            root.Controls.Add(bar, 0, 2);
            Controls.Add(root);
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
                Size = new Size(360, 190),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false,
                MaximizeBox = false
            };
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 3,
                Padding = new Padding(12)
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            var name = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
            var type = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 0, 0, 8) };
            foreach (NPCType value in Enum.GetValues<NPCType>())
                type.Items.Add(value);
            type.SelectedItem = NPCType.Peasant;
            var ok = new Button { Text = "Add", DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
            grid.Controls.Add(new Label { Text = "Name", AutoSize = true, TextAlign = ContentAlignment.MiddleRight, Margin = new Padding(0, 4, 8, 0) }, 0, 0);
            grid.Controls.Add(name, 1, 0);
            grid.Controls.Add(new Label { Text = "Type", AutoSize = true, TextAlign = ContentAlignment.MiddleRight, Margin = new Padding(0, 4, 8, 0) }, 0, 1);
            grid.Controls.Add(type, 1, 1);
            var actions = DesktopLayout.Actions(cancel, ok);
            grid.Controls.Add(actions, 0, 2);
            grid.SetColumnSpan(actions, 2);
            dialog.Controls.Add(grid);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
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
