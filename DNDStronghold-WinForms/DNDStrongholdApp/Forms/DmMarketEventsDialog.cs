using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>DM tool: post, extend, or end market events, and pause the random weekly roll.</summary>
    public class DmMarketEventsDialog : Form
    {
        private readonly GameStateService _game;
        private readonly CheckBox _pauseRandom;
        private readonly ListView _list;
        private readonly NumericUpDown _weeks;
        private readonly CheckBox _untilRemoved;
        private readonly TextBox _notes;
        private bool _loading;

        public DmMarketEventsDialog(GameStateService game)
        {
            _game = game;
            Text = "Market events";
            Size = new Size(860, 620);
            MinimumSize = new Size(720, 520);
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
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

            _pauseRandom = new CheckBox
            {
                AutoSize = true,
                Text = "Pause random market events. Events you post still run.",
                Checked = game.GetCurrentStronghold().SuppressRandomMarketEvents,
                Margin = new Padding(0, 0, 0, 8)
            };
            _pauseRandom.CheckedChanged += (_, _) =>
            {
                if (_loading) return;
                _game.SetSuppressRandomMarketEvents(_pauseRandom.Checked);
            };
            root.Controls.Add(_pauseRandom, 0, 0);

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false
            };
            _list.Columns.Add("Event", 340);
            _list.Columns.Add("Route", 140);
            _list.Columns.Add("Kind", 120);
            _list.Columns.Add("Duration", 110);
            DesktopLayout.Columns(_list, 5, 2, 2, 1);
            _list.SelectedIndexChanged += (_, _) => LoadSelected();
            root.Controls.Add(_list, 0, 1);

            var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _weeks = new NumericUpDown { Minimum = 1, Maximum = 104, Width = 70, Value = 3 };
            _untilRemoved = new CheckBox { Text = "Until I remove it", AutoSize = true, Margin = new Padding(12, 4, 0, 0) };
            _untilRemoved.CheckedChanged += (_, _) => _weeks.Enabled = !_untilRemoved.Checked;
            var duration = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            duration.Controls.Add(_weeks);
            duration.Controls.Add(new Label { Text = "weeks", AutoSize = true, Margin = new Padding(6, 6, 0, 0) });
            duration.Controls.Add(_untilRemoved);
            _notes = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };
            editor.Controls.Add(new Label { Text = "Duration", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 0);
            editor.Controls.Add(duration, 1, 0);
            editor.Controls.Add(new Label
            {
                Text = "The first line of the note is what players see.",
                AutoSize = true
            }, 1, 1);
            editor.Controls.Add(new Label { Text = "Notes", AutoSize = true }, 0, 2);
            editor.Controls.Add(_notes, 1, 2);
            root.Controls.Add(editor, 0, 2);

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var close = new Button { Text = "Close", Width = 90, Height = 28, DialogResult = DialogResult.Cancel };
            var end = new Button { Text = "End now", Width = 90, Height = 28 };
            var save = new Button { Text = "Save duration", Width = 120, Height = 28 };
            var add = new Button { Text = "Add event", Width = 100, Height = 28 };
            end.Click += (_, _) => EndSelected();
            save.Click += (_, _) => SaveSelected();
            add.Click += (_, _) => AddEvent();
            buttons.Controls.Add(close);
            buttons.Controls.Add(end);
            buttons.Controls.Add(save);
            buttons.Controls.Add(add);
            root.Controls.Add(buttons, 0, 3);

            Controls.Add(root);
            CancelButton = close;
            LoadList();
        }

        private Stronghold Stronghold => _game.GetCurrentStronghold();

        private void LoadList()
        {
            string? selected = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as string : null;
            _list.Items.Clear();
            Stronghold.TradeMarketEvents ??= new System.Collections.Generic.List<TradeMarketEvent>();
            foreach (var ev in Stronghold.TradeMarketEvents)
            {
                var item = new ListViewItem(ev.Summary);
                item.SubItems.Add(ev.RouteName);
                item.SubItems.Add(ev.Kind.ToString());
                item.SubItems.Add(ev.DurationText);
                item.Tag = ev.Id;
                _list.Items.Add(item);
                if (ev.Id == selected)
                    item.Selected = true;
            }

            if (_list.SelectedItems.Count == 0 && _list.Items.Count > 0)
                _list.Items[0].Selected = true;
            else if (_list.Items.Count == 0)
                LoadSelected();
        }

        private TradeMarketEvent? Selected()
        {
            if (_list.SelectedItems.Count == 0) return null;
            string? id = _list.SelectedItems[0].Tag as string;
            return Stronghold.TradeMarketEvents?.Find(e => e.Id == id);
        }

        private void LoadSelected()
        {
            var ev = Selected();
            _loading = true;
            bool has = ev != null;
            _weeks.Enabled = has && !(ev?.UntilRemoved ?? false);
            _untilRemoved.Enabled = has;
            _notes.Enabled = has;
            if (ev == null)
            {
                _notes.Text = "";
                _untilRemoved.Checked = false;
            }
            else
            {
                _untilRemoved.Checked = ev.UntilRemoved;
                _weeks.Value = Math.Clamp(ev.WeeksRemaining <= 0 ? 1 : ev.WeeksRemaining, 1, 104);
                _notes.Text = ev.Notes ?? "";
                _weeks.Enabled = !ev.UntilRemoved;
            }
            _loading = false;
        }

        private void SaveSelected()
        {
            var ev = Selected();
            if (ev == null) return;
            _game.UpdateMarketEvent(ev.Id, (int)_weeks.Value, _untilRemoved.Checked, _notes.Text);
            LoadList();
        }

        private void EndSelected()
        {
            var ev = Selected();
            if (ev == null) return;
            var answer = MessageBox.Show(this,
                $"End \"{ev.Summary}\" now?",
                "End market event",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);
            if (answer != DialogResult.OK) return;
            _game.EndMarketEvent(ev.Id);
            LoadList();
        }

        private void AddEvent()
        {
            var routes = Stronghold.TradeRoutes?.Where(r => r.Status == TradeRouteStatus.Open).ToList();
            if (routes == null || routes.Count == 0)
            {
                MessageBox.Show(this, "Open a trade route before posting a market event.", "Market events",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var editor = new MarketEventEditor(routes);
            if (editor.ShowDialog(this) != DialogResult.OK || editor.Created == null) return;
            _game.PostMarketEvent(editor.Created);
            LoadList();
        }

        private sealed class MarketEventEditor : Form
        {
            private readonly ComboBox _route;
            private readonly ComboBox _kind;
            private readonly ComboBox _resource;
            private readonly NumericUpDown _weeks;
            private readonly CheckBox _until;
            private readonly TextBox _notes;
            private readonly System.Collections.Generic.List<TradeRoute> _routes;

            public TradeMarketEvent? Created { get; private set; }

            public MarketEventEditor(System.Collections.Generic.List<TradeRoute> routes)
            {
                _routes = routes;
                Text = "Add market event";
                Size = new Size(520, 360);
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;

                var root = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 2,
                    RowCount = 6,
                    Padding = new Padding(12)
                };
                root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
                root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

                _route = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                foreach (var route in routes)
                    _route.Items.Add(route.Name);
                _route.SelectedIndex = 0;

                _kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                _kind.Items.Add(new KindItem(TradeMarketEventKind.Notice, "Notice (notes only)"));
                _kind.Items.Add(new KindItem(TradeMarketEventKind.DemandSpike, "Demand spike (pays more)"));
                _kind.Items.Add(new KindItem(TradeMarketEventKind.Surplus, "Surplus (cheaper to buy)"));
                _kind.Items.Add(new KindItem(TradeMarketEventKind.TradeCollapse, "Trade collapse"));
                _kind.Items.Add(new KindItem(TradeMarketEventKind.Drought, "Drought"));
                _kind.Items.Add(new KindItem(TradeMarketEventKind.Bandits, "Bandits"));
                _kind.Items.Add(new KindItem(TradeMarketEventKind.GuildFavor, "Guild favor"));
                _kind.Items.Add(new KindItem(TradeMarketEventKind.Quarantine, "Quarantine"));
                _kind.SelectedIndex = 0;
                _kind.SelectedIndexChanged += (_, _) => UpdateFields();

                _resource = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
                foreach (ResourceType type in Enum.GetValues<ResourceType>())
                {
                    if (type != ResourceType.Gold)
                        _resource.Items.Add(type);
                }
                _resource.SelectedIndex = 0;

                _weeks = new NumericUpDown { Minimum = 1, Maximum = 104, Value = 3, Width = 70 };
                _until = new CheckBox { Text = "Until I remove it", AutoSize = true, Margin = new Padding(8, 4, 0, 0) };
                _until.CheckedChanged += (_, _) => _weeks.Enabled = !_until.Checked;
                var duration = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
                duration.Controls.Add(_weeks);
                duration.Controls.Add(_until);

                _notes = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };

                root.Controls.Add(new Label { Text = "Route", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 0);
                root.Controls.Add(_route, 1, 0);
                root.Controls.Add(new Label { Text = "Kind", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 1);
                root.Controls.Add(_kind, 1, 1);
                root.Controls.Add(new Label { Text = "Resource", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 2);
                root.Controls.Add(_resource, 1, 2);
                root.Controls.Add(new Label { Text = "Duration", AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, 3);
                root.Controls.Add(duration, 1, 3);
                root.Controls.Add(new Label { Text = "Notes", AutoSize = true }, 0, 4);
                root.Controls.Add(_notes, 1, 4);

                var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
                var cancel = new Button { Text = "Cancel", Width = 90, Height = 28, DialogResult = DialogResult.Cancel };
                var ok = new Button { Text = "Post", Width = 90, Height = 28 };
                ok.Click += Post_Click;
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                root.Controls.Add(buttons, 0, 5);
                root.SetColumnSpan(buttons, 2);

                Controls.Add(root);
                AcceptButton = ok;
                CancelButton = cancel;
                UpdateFields();
            }

            private TradeMarketEventKind SelectedKind() =>
                _kind.SelectedItem is KindItem item ? item.Kind : TradeMarketEventKind.Notice;

            private void UpdateFields()
            {
                var kind = SelectedKind();
                bool needsResource = kind == TradeMarketEventKind.DemandSpike || kind == TradeMarketEventKind.Surplus;
                _resource.Enabled = needsResource;
                if (kind == TradeMarketEventKind.Drought)
                {
                    _resource.SelectedItem = ResourceType.Food;
                    _resource.Enabled = false;
                }
            }

            private void Post_Click(object? sender, EventArgs e)
            {
                var kind = SelectedKind();
                string notes = _notes.Text.Trim();
                if (kind == TradeMarketEventKind.Notice && string.IsNullOrWhiteSpace(notes))
                {
                    MessageBox.Show(this, "Write a note for the notice.", "Market event",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (_route.SelectedIndex < 0 || _route.SelectedIndex >= _routes.Count) return;
                var route = _routes[_route.SelectedIndex];
                ResourceType resource = ResourceType.Gold;
                if (kind == TradeMarketEventKind.Drought)
                    resource = ResourceType.Food;
                else if (kind == TradeMarketEventKind.DemandSpike || kind == TradeMarketEventKind.Surplus)
                {
                    if (_resource.SelectedItem is not ResourceType picked)
                        return;
                    resource = picked;
                }

                Created = new TradeMarketEvent
                {
                    RouteId = route.Id,
                    RouteName = route.Name,
                    Kind = kind,
                    ResourceType = resource,
                    WeeksRemaining = (int)_weeks.Value,
                    UntilRemoved = _until.Checked,
                    Notes = notes
                };
                DialogResult = DialogResult.OK;
                Close();
            }

            private sealed class KindItem
            {
                public KindItem(TradeMarketEventKind kind, string label)
                {
                    Kind = kind;
                    Label = label;
                }

                public TradeMarketEventKind Kind { get; }
                public string Label { get; }
                public override string ToString() => Label;
            }
        }
    }
}
