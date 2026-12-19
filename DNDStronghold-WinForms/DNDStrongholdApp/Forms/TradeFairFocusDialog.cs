using System;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    public class TradeFairFocusDialog : Form
    {
        private readonly int _officeLevel;
        private ListView _list;

        public ResourceType SelectedResource { get; private set; } = ResourceType.Food;

        public TradeFairFocusDialog(int officeLevel)
        {
            _officeLevel = Math.Max(1, officeLevel);
            InitializeComponent();
            LoadChoices();
        }

        private void InitializeComponent()
        {
            this.Text = "Trade Fair focus";
            DesktopLayout.Dialog(this, new Size(460, 400), new Size(400, 340));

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
                Text = "Pick the good this fair is known for. You'll receive a small amount of it when the week ends. Iron from office level 2, Luxury from level 3."
            };

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            _list.Columns.Add("Resource", 140);
            _list.Columns.Add("Typical take", 180);
            _list.DoubleClick += (_, _) => TryAccept();
            DesktopLayout.Columns(_list, 1, 1);

            var ok = new Button { Text = "Use this focus" };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
            ok.Click += (_, _) => TryAccept();
            var buttons = DesktopLayout.Actions(cancel, ok);

            root.Controls.Add(hint, 0, 0);
            root.Controls.Add(_list, 0, 1);
            root.Controls.Add(buttons, 0, 2);
            this.Controls.Add(root);
            this.AcceptButton = ok;
            this.CancelButton = cancel;
        }

        private void LoadChoices()
        {
            foreach (ResourceType type in Enum.GetValues<ResourceType>())
            {
                if (type == ResourceType.Gold) continue;
                if (!ProjectResolutionService.CanChooseTradeFairFocus(type, _officeLevel)) continue;
                var (min, max) = ProjectResolutionService.TradeFairFocusRange(type);
                if (max <= 0 && min <= 0) continue;
                var item = new ListViewItem(type.ToString());
                item.SubItems.Add($"{min}–{max}");
                item.Tag = type;
                _list.Items.Add(item);
            }
            if (_list.Items.Count > 0)
            {
                _list.Items[0].Selected = true;
                _list.Items[0].Focused = true;
            }
        }

        private void TryAccept()
        {
            if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not ResourceType type)
            {
                MessageBox.Show("Select a resource for the fair.", "Trade Fair",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SelectedResource = type;
            this.DialogResult = DialogResult.OK;
            Close();
        }
    }
}
