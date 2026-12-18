using System;
using System.Collections.Generic;
using System.Windows.Forms;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Forms
{
    /// <summary>A short list of marks typed in by hand.</summary>
    public class TagListEditor : UserControl
    {
        private readonly ListBox _list = new ListBox { Width = 180, Height = 88, IntegralHeight = false };
        private readonly TextBox _entry = new TextBox { Width = 160 };
        private readonly List<string> _items = new List<string>();
        private bool _loading;

        public event EventHandler? Changed;

        public TagListEditor()
        {
            AutoSize = true;
            var root = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };
            var entry = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var add = new Button { Text = "Add", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            add.Click += (_, _) => AddCurrent();
            remove.Click += (_, _) => RemoveSelected();
            _entry.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                AddCurrent();
            };
            entry.Controls.Add(_entry);
            entry.Controls.Add(add);
            entry.Controls.Add(remove);
            root.Controls.Add(_list);
            root.Controls.Add(entry);
            Controls.Add(root);
        }

        public void Load(IEnumerable<string>? tags)
        {
            _loading = true;
            _items.Clear();
            _items.AddRange(StoryTag.NormalizeList(tags));
            _list.Items.Clear();
            foreach (var tag in _items)
                _list.Items.Add(tag);
            _entry.Text = string.Empty;
            _loading = false;
        }

        public List<string> Read() => StoryTag.NormalizeList(_items);

        private void AddCurrent()
        {
            if (_loading) return;
            string tag = StoryTag.Clean(_entry.Text);
            if (tag.Length == 0) return;
            if (_items.Exists(existing => StoryTag.Same(existing, tag)))
            {
                _entry.Text = string.Empty;
                return;
            }
            _items.Add(tag);
            _list.Items.Add(tag);
            _entry.Text = string.Empty;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void RemoveSelected()
        {
            if (_loading || _list.SelectedItem is not string tag) return;
            _items.RemoveAll(existing => StoryTag.Same(existing, tag));
            _list.Items.Remove(tag);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
