using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Lists the story tags and can drop one into a text box.</summary>
    public class EventTagIndexDialog : Form
    {
        private readonly ListView _list;
        private readonly TextBoxBase? _target;

        public EventTagIndexDialog(TextBoxBase? target)
        {
            _target = target;
            Text = "Tag index";
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(720, 520);
            Font = SystemFonts.MessageBoxFont;

            var note = new Label
            {
                Dock = DockStyle.Top,
                Height = 52,
                Padding = new Padding(8),
                Text = "These fill in when the event is written into the journal or shown for a decision. {building} is the first building hit, {building2} the next. People are whoever was hurt, then whoever fell ill in the first wave. On an event with choices, put the tags in that choice's result text."
            };
            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                GridLines = true
            };
            _list.Columns.Add("Tag", 200);
            _list.Columns.Add("Becomes", 490);
            foreach (var tag in EventText.Index)
            {
                var item = new ListViewItem(tag.Token);
                item.SubItems.Add(tag.Meaning);
                _list.Items.Add(item);
            }
            _list.DoubleClick += (_, _) => InsertSelected();

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 40,
                Padding = new Padding(8, 6, 8, 6)
            };
            var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.OK };
            var insert = new Button { Text = "Insert", AutoSize = true };
            insert.Click += (_, _) => InsertSelected();
            buttons.Controls.Add(close);
            buttons.Controls.Add(insert);
            AcceptButton = close;

            Controls.Add(_list);
            Controls.Add(buttons);
            Controls.Add(note);
        }

        private void InsertSelected()
        {
            if (_target == null || _list.SelectedItems.Count == 0) return;
            _target.SelectedText = _list.SelectedItems[0].Text;
        }
    }
}
