using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Edits the later events an event or a choice may start.</summary>
    public class FollowUpListEditor : UserControl
    {
        private readonly ListBox _list = new ListBox { Width = 220, Height = 140, IntegralHeight = false };
        private readonly ComboBox _event = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        private readonly NumericUpDown _chance = new NumericUpDown { Minimum = 1, Maximum = 100, Width = 56 };
        private readonly TextBox _group = new TextBox { Width = 120 };
        private readonly CheckBox _nameArrival = new CheckBox { Text = "Name someone who joined", AutoSize = true };
        private readonly TextBox _link = new TextBox { Width = 280 };
        private readonly List<EventFollowUp> _items = new List<EventFollowUp>();
        private readonly List<EventDefinition> _events = new List<EventDefinition>();
        private EventFollowUp? _current;
        private bool _loading;

        public event EventHandler? Changed;

        public FollowUpListEditor()
        {
            AutoSize = true;
            var root = new FlowLayoutPanel
            {
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0)
            };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Width = 90 };
            var add = new Button { Text = "Add", Width = 80 };
            var remove = new Button { Text = "Remove", Width = 80 };
            add.Click += (_, _) => AddRow();
            remove.Click += (_, _) => RemoveRow();
            buttons.Controls.Add(add);
            buttons.Controls.Add(remove);

            var fields = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            fields.Controls.Add(Labeled("Later event", _event));
            fields.Controls.Add(Row(Labeled("Chance %", _chance), Labeled("Group", _group)));
            fields.Controls.Add(_nameArrival);
            fields.Controls.Add(Labeled("Link, if it is discovered", _link));
            fields.Controls.Add(new Label
            {
                AutoSize = true,
                MaximumSize = new Size(420, 0),
                ForeColor = Color.DimGray,
                Text = "An empty group rolls on its own. The same group is one roll: the chances add, and only one of those events starts. The link is written only if that later event is discovered."
            });

            root.Controls.Add(_list);
            root.Controls.Add(buttons);
            root.Controls.Add(fields);
            Controls.Add(root);

            _list.SelectedIndexChanged += (_, _) => OnRowChanged();
            _event.SelectedIndexChanged += (_, _) => Store();
            _chance.ValueChanged += (_, _) => Store();
            _group.TextChanged += (_, _) => Store();
            _nameArrival.CheckedChanged += (_, _) => Store();
            _link.TextChanged += (_, _) => Store();
        }

        public void Load(IEnumerable<EventFollowUp>? items, IEnumerable<EventDefinition>? events)
        {
            _loading = true;
            ReadRow();
            _items.Clear();
            if (items != null)
            {
                foreach (var item in items)
                {
                    if (item == null) continue;
                    _items.Add(new EventFollowUp
                    {
                        EventId = item.EventId,
                        ChancePercent = item.ChancePercent,
                        Group = item.Group,
                        NameAnArrival = item.NameAnArrival,
                        LinkText = item.LinkText
                    });
                }
            }
            _events.Clear();
            if (events != null)
                _events.AddRange(events.Where(e => e != null));
            FillEventCombo(_items.FirstOrDefault()?.EventId);
            ReloadList(_items.FirstOrDefault());
            _loading = false;
        }

        public List<EventFollowUp> Read()
        {
            ReadRow();
            return _items
                .Where(u => !string.IsNullOrWhiteSpace(u.EventId) && u.ChancePercent > 0)
                .Select(u => new EventFollowUp
                {
                    EventId = u.EventId,
                    ChancePercent = u.ChancePercent,
                    Group = u.Group?.Trim() ?? string.Empty,
                    NameAnArrival = u.NameAnArrival,
                    LinkText = u.LinkText?.Trim() ?? string.Empty
                })
                .ToList();
        }

        private void AddRow()
        {
            ReadRow();
            var item = new EventFollowUp { ChancePercent = 5 };
            if (_event.Items.Count > 1 && _event.Items[1] is EventPick pick)
                item.EventId = pick.Id;
            _items.Add(item);
            ReloadList(item);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void RemoveRow()
        {
            if (_current == null) return;
            int index = _items.IndexOf(_current);
            _items.Remove(_current);
            _current = null;
            var next = index >= 0 && index < _items.Count ? _items[index] : _items.LastOrDefault();
            ReloadList(next);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnRowChanged()
        {
            if (_loading) return;
            ReadRow();
            _current = _list.SelectedItem as EventFollowUp;
            ShowRow();
        }

        private void Store()
        {
            if (_loading) return;
            ReadRow();
            RefreshLabel();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void ReadRow()
        {
            if (_current == null) return;
            _current.EventId = (_event.SelectedItem as EventPick)?.Id ?? string.Empty;
            _current.ChancePercent = (int)_chance.Value;
            _current.Group = _group.Text.Trim();
            _current.NameAnArrival = _nameArrival.Checked;
            _current.LinkText = _link.Text.Trim();
        }

        private void ShowRow()
        {
            _loading = true;
            bool has = _current != null;
            _event.Enabled = _chance.Enabled = _group.Enabled = _nameArrival.Enabled = _link.Enabled = has;
            if (!has || _current == null)
            {
                _chance.Value = 5;
                _group.Text = string.Empty;
                _nameArrival.Checked = false;
                _link.Text = string.Empty;
                if (_event.Items.Count > 0) _event.SelectedIndex = 0;
                _loading = false;
                return;
            }
            FillEventCombo(_current.EventId);
            _chance.Value = Math.Clamp(_current.ChancePercent, (int)_chance.Minimum, (int)_chance.Maximum);
            _group.Text = _current.Group ?? string.Empty;
            _nameArrival.Checked = _current.NameAnArrival;
            _link.Text = _current.LinkText ?? string.Empty;
            _loading = false;
        }

        private void ReloadList(EventFollowUp? select)
        {
            _loading = true;
            _list.Items.Clear();
            foreach (var item in _items)
                _list.Items.Add(item);
            if (select != null && _items.Contains(select))
                _list.SelectedItem = select;
            else if (_list.Items.Count > 0)
                _list.SelectedIndex = 0;
            _current = _list.SelectedItem as EventFollowUp;
            _loading = false;
            ShowRow();
        }

        private void RefreshLabel()
        {
            if (_loading) return;
            _loading = true;
            int index = _list.SelectedIndex;
            _list.BeginUpdate();
            for (int i = 0; i < _items.Count && i < _list.Items.Count; i++)
                _list.Items[i] = _items[i];
            _list.EndUpdate();
            if (index >= 0 && index < _list.Items.Count)
                _list.SelectedIndex = index;
            _loading = false;
        }

        private void FillEventCombo(string? selectedId)
        {
            string keep = selectedId ?? (_event.SelectedItem as EventPick)?.Id ?? string.Empty;
            _event.Items.Clear();
            _event.Items.Add(new EventPick("", "(choose)"));
            foreach (var ev in _events)
                _event.Items.Add(new EventPick(ev.Id, string.IsNullOrWhiteSpace(ev.Name) ? ev.Id : ev.Name));
            for (int i = 0; i < _event.Items.Count; i++)
            {
                if (_event.Items[i] is EventPick pick && pick.Id == keep)
                {
                    _event.SelectedIndex = i;
                    return;
                }
            }
            _event.SelectedIndex = 0;
        }

        private static Control Labeled(string caption, Control input)
        {
            var row = new FlowLayoutPanel { AutoSize = true };
            row.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(0, 6, 6, 0) });
            row.Controls.Add(input);
            return row;
        }

        private static FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel { AutoSize = true };
            row.Controls.AddRange(controls);
            return row;
        }

        private sealed class EventPick
        {
            public string Id { get; }
            public string Name { get; }
            public EventPick(string id, string name) { Id = id; Name = name; }
            public override string ToString() => Name;
        }
    }
}
