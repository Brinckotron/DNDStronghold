using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>What is running, plus pause, trigger, and departures.</summary>
    public class StrongholdEventsDialog : Form
    {
        private readonly GameStateService _game;
        private readonly CheckBox _pause;
        private readonly ListView _list;
        private readonly ComboBox _events;
        private readonly CheckBox _untilRemoved;
        private readonly Label _chance;
        private readonly Label _marks;
        private bool _loading;

        public StrongholdEventsDialog(GameStateService game)
        {
            _game = game;
            Text = "Stronghold Events";
            Size = new Size(760, 560);
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(640, 440);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));

            var stronghold = game.GetCurrentStronghold();
            var catalog = EventCatalogService.GetInstance().GetCatalog();
            _pause = new CheckBox
            {
                AutoSize = true,
                Text = "Pause the weekly roll. Events already running still finish.",
                Checked = stronghold.SuppressRandomStrongholdEvents
            };
            _pause.CheckedChanged += (_, _) =>
            {
                if (_loading) return;
                _game.SetSuppressRandomStrongholdEvents(_pause.Checked);
            };
            _chance = new Label { AutoSize = true, MaximumSize = new Size(700, 0), Text = ChanceText(catalog) };
            _marks = new Label { AutoSize = true, MaximumSize = new Size(700, 0), ForeColor = Color.DimGray };
            var header = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            header.Controls.Add(_pause);
            header.Controls.Add(_chance);
            header.Controls.Add(_marks);
            root.Controls.Add(header, 0, 0);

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
            _list.Columns.Add("Template", 140);
            _list.Columns.Add("Left", 120);
            _list.DoubleClick += (_, _) => OpenSelectedPending();
            root.Controls.Add(_list, 0, 1);

            var end = new Button { Text = "End selected", AutoSize = true };
            var depart = new Button { Text = "Send people away", AutoSize = true };
            end.Click += (_, _) => EndSelected();
            depart.Click += (_, _) => Depart();
            var endRow = new FlowLayoutPanel { Dock = DockStyle.Fill };
            endRow.Controls.Add(end);
            endRow.Controls.Add(depart);
            root.Controls.Add(endRow, 0, 2);

            _events = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 360,
                DisplayMember = nameof(EventDefinition.TriggerLabel)
            };
            FillEvents(catalog, null);
            _untilRemoved = new CheckBox { AutoSize = true, Text = "Keep the weekly effects going until I end it" };
            var trigger = new Button { Text = "Trigger now", AutoSize = true };
            var edit = new Button { Text = "Edit table", AutoSize = true };
            trigger.Click += (_, _) => TriggerSelected();
            edit.Click += (_, _) => EditTable();
            var block = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            block.Controls.Add(new Label { Text = "Start one from the table. An arrival opens the list of people before anyone joins.", AutoSize = true });
            var line = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            line.Controls.Add(_events);
            line.Controls.Add(trigger);
            line.Controls.Add(edit);
            block.Controls.Add(line);
            block.Controls.Add(_untilRemoved);
            root.Controls.Add(block, 0, 3);
            Controls.Add(root);
            ReloadList();
        }

        private void FillEvents(EventCatalog catalog, string? selectedId)
        {
            _loading = true;
            _events.Items.Clear();
            foreach (var ev in catalog.Events)
                _events.Items.Add(ev);
            var match = catalog.Events.Find(e => e.Id == selectedId);
            if (match != null) _events.SelectedItem = match;
            else if (_events.Items.Count > 0) _events.SelectedIndex = 0;
            _loading = false;
        }

        private void ReloadList()
        {
            var stronghold = _game.GetCurrentStronghold();
            stronghold.StoryTags = StoryTag.NormalizeList(stronghold.StoryTags);
            _marks.Text = stronghold.StoryTags.Count == 0
                ? "Marks: none."
                : "Marks: " + string.Join(", ", stronghold.StoryTags) + ".";
            stronghold.ActiveEvents ??= new System.Collections.Generic.List<ActiveStrongholdEvent>();
            _list.Items.Clear();
            foreach (var ev in stronghold.ActiveEvents)
            {
                var item = new ListViewItem(ev.Name);
                item.SubItems.Add(ev.Kind.ToString());
                item.SubItems.Add(ev.DurationText);
                item.Tag = ev.Id;
                item.ForeColor = ColorFor(ev.Kind);
                _list.Items.Add(item);
            }
            stronghold.SyncPendingDecisions();
            foreach (var waiting in stronghold.PendingDecisions)
            {
                var pending = EventCatalogService.GetInstance().Find(waiting.EventId);
                pending?.Normalize();
                var item = new ListViewItem(pending?.PendingTitle(waiting.WeeksWaiting) ?? "A decision is waiting");
                item.SubItems.Add("Pending");
                item.SubItems.Add(waiting.WeeksWaiting <= 0 ? "this week" : $"{waiting.WeeksWaiting} week(s)");
                item.Tag = "pending:" + waiting.Id;
                _list.Items.Add(item);
            }
            if (_list.Items.Count == 0)
            {
                var empty = new ListViewItem("Nothing is running");
                empty.ForeColor = Color.DimGray;
                _list.Items.Add(empty);
            }
        }

        private void EndSelected()
        {
            if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not string id || id.StartsWith("pending:"))
                return;
            if (MessageBox.Show(this, $"End {_list.SelectedItems[0].Text} now?", "Stronghold Events",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            _game.EndStrongholdEvent(id);
            ReloadList();
        }

        private void Depart()
        {
            using var dialog = new DepartureDialog(_game.GetCurrentStronghold());
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            _game.DepartNpcs(dialog.SelectedIds, dialog.Reason);
        }

        private void TriggerSelected()
        {
            if (_events.SelectedItem is not EventDefinition ev)
            {
                MessageBox.Show(this, "The event table is empty. Add one in the Event Data Editor.",
                    "Stronghold Events", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string note = EventService.WhyNot(_game.GetCurrentStronghold(), ev);
            string extra = string.IsNullOrEmpty(note) ? string.Empty : Environment.NewLine + Environment.NewLine + note;
            if (MessageBox.Show(this, ev.Description + extra + Environment.NewLine + Environment.NewLine + "Trigger it now?",
                    ev.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            if (ev.Kind == EventTemplateKind.Arrival && !ev.WaitsForChoice)
            {
                var drafted = EventResolver.GenerateArrivals(ev.Arrival);
                using var review = new ArrivalReviewDialog(drafted);
                if (review.ShowDialog(this) != DialogResult.OK) return;
                string error = _game.BeginArrivals(ev.Id, review.People.ToList());
                if (!string.IsNullOrEmpty(error))
                    MessageBox.Show(this, error, "Stronghold Events", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ReloadList();
                return;
            }

            string triggered = _game.TriggerStrongholdEvent(ev.Id, _untilRemoved.Checked && !ev.WaitsForChoice);
            if (!string.IsNullOrEmpty(triggered))
            {
                MessageBox.Show(this, triggered, "Stronghold Events", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var hold = _game.GetCurrentStronghold();
            hold.SyncPendingDecisions();
            var waiting = hold.PendingDecisions.Find(p => p.EventId == ev.Id);
            if (waiting != null)
                OpenPending(waiting);
            ReloadList();
        }

        private void OpenSelectedPending()
        {
            if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not string tag || !tag.StartsWith("pending:"))
                return;
            var hold = _game.GetCurrentStronghold();
            hold.SyncPendingDecisions();
            var waiting = hold.PendingDecisions.Find(p => p.Id == tag.Substring("pending:".Length));
            if (waiting != null)
                OpenPending(waiting);
            ReloadList();
        }

        private void OpenPending(PendingStrongholdDecision waiting)
        {
            var ev = EventCatalogService.GetInstance().Find(waiting.EventId);
            if (ev == null || ev.Choices.Count == 0) return;
            ev.Normalize();
            var hold = _game.GetCurrentStronghold();
            bool applyRules = true;
            while (true)
            {
                if (applyRules)
                {
                    EventService.ApplyProgressRules(hold, ev, waiting);
                    _game.NoteEventProgress(waiting.Id);
                }
                applyRules = true;
                bool allowLater = ev.AllowLaterDecision && !ev.DecisionIsDue(waiting.WeeksWaiting);
                var place = _game.SettlementForPending(waiting.Id);
                string story = _game.StoryForPending(waiting, ev, place);
                var choices = ev.Choices.Where(c => EventPlaces.ChoiceAvailable(hold, c, waiting.Progress, waiting.Id)).ToList();
                using var decision = new EventDecisionDialog(ev, story, choices, allowLater, waiting.WeeksWaiting);
                if (decision.ShowDialog(this) != DialogResult.OK || decision.Choice == null)
                    return;
                if (decision.Choice.KeepsPending)
                {
                    _game.ApplyPendingChoice(waiting.Id, decision.Choice);
                    EventService.ApplyChoiceProgress(hold, waiting, decision.Choice);
                    applyRules = true;
                    continue;
                }
                _game.ResolvePendingDecision(waiting.Id, decision.Choice.Id);
                return;
            }
        }

        private void EditTable()
        {
            string? selected = (_events.SelectedItem as EventDefinition)?.Id;
            using var editor = new EventDataEditor(_game.GetCurrentStronghold());
            editor.ShowDialog(this);
            var catalog = EventCatalogService.GetInstance().GetCatalog();
            _chance.Text = ChanceText(catalog);
            FillEvents(catalog, selected);
        }

        private static string ChanceText(EventCatalog catalog)
        {
            int chance = Math.Clamp(catalog.WeeklyChancePercent, 0, 100);
            int rows = catalog.Events?.Count(e => e.Enabled && e.Weight > 0) ?? 0;
            return $"Each week has a {chance}% chance of an event, chosen by weight from {rows} row{(rows == 1 ? "" : "s")} whose conditions match. A hit rolls that chance again, up to three events, and the same one is not drawn twice. Enemy factions are in the draw at their raid frequency. Events with choices wait for a decision.";
        }

        private static Color ColorFor(EventTemplateKind kind) => kind switch
        {
            EventTemplateKind.Disaster => Color.Firebrick,
            EventTemplateKind.Criminal => Color.DarkRed,
            EventTemplateKind.Weather => Color.SteelBlue,
            EventTemplateKind.Morale => Color.DarkOrange,
            EventTemplateKind.Arrival => Color.DarkGreen,
            _ => Color.DimGray
        };
    }
}
