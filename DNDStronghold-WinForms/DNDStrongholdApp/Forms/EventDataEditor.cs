using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>
    /// Authors events from the six templates. Conditions, effects, and choices are lists.
    /// Adding one opens a window for that kind only.
    /// </summary>
    public class EventDataEditor : Form
    {
        private readonly EventCatalogService _service = EventCatalogService.GetInstance();
        private readonly Stronghold? _stronghold;
        private readonly List<EventDefinition> _events;
        private readonly ComboBox _eventsCombo;
        private readonly ComboBox _newKind;
        private readonly NumericUpDown _chance;
        private readonly Label _status;
        private Label _guide = null!;
        private EventDefinition? _current;
        private EventChoice? _choice;
        private bool _loading;
        private bool _dirty;

        private TextBox _name = null!;
        private CheckBox _enabled = null!;
        private NumericUpDown _weight = null!;
        private NumericUpDown _weeks = null!;
        private RichTextBox _description = null!;
        private ComboBox _crime = null!;
        private ComboBox _moraleKind = null!;
        private Label _crimeLabel = null!;
        private Label _moraleLabel = null!;

        private enum EffectPage { Start, Ongoing, Choice }

        private ListBox _conditions = null!;
        private ListBox _effects = null!;
        private ListBox _ongoing = null!;
        private ListBox _choices = null!;
        private ListBox _choiceConditions = null!;
        private ListBox _choiceEffects = null!;
        private TextBox _choiceLabel = null!;
        private RichTextBox _choiceResult = null!;
        private TextBox _choiceMission = null!;
        private CheckBox _allowLater = null!;
        private Button _pendingToggle = null!;
        private FlowLayoutPanel _pendingBody = null!;
        private bool _pendingOpen;
        private TextBox _pendingLabel = null!;
        private NumericUpDown _pendingWeeks = null!;
        private ListBox _progressRules = null!;
        private CheckBox _keepsPending = null!;

        public EventDataEditor(Stronghold? stronghold = null)
        {
            _stronghold = stronghold;
            var catalog = _service.GetCatalog();
            _events = catalog.Events.Select(Clone).ToList();
            Text = "Event Data Editor";
            Size = new Size(980, 760);
            MinimumSize = new Size(860, 640);
            StartPosition = FormStartPosition.CenterParent;

            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(8, 6, 8, 4)
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var eventRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, Margin = new Padding(0, 0, 0, 4) };
            eventRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            eventRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            eventRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            eventRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            eventRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            eventRow.Controls.Add(new Label { Text = "Weekly chance", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 0) }, 0, 0);
            _chance = new NumericUpDown { Width = 56, Minimum = 0, Maximum = 100, Value = Math.Clamp(catalog.WeeklyChancePercent, 0, 100), Anchor = AnchorStyles.Left, Margin = new Padding(0, 2, 4, 2) };
            _chance.ValueChanged += (_, _) => MarkDirty();
            eventRow.Controls.Add(_chance, 1, 0);
            eventRow.Controls.Add(new Label { Text = "%", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 12, 0) }, 2, 0);
            _eventsCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 2), DisplayMember = nameof(EventDefinition.ListLabel) };
            _eventsCombo.SelectedIndexChanged += (_, _) => OnEventChanged();
            eventRow.Controls.Add(_eventsCombo, 3, 0);
            var delete = new Button { Text = "Delete", AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 2, 0, 2) };
            delete.Click += (_, _) => DeleteEvent();
            eventRow.Controls.Add(delete, 4, 0);
            var newRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            newRow.Controls.Add(new Label { Text = "New from", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
            _newKind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Margin = new Padding(0, 2, 8, 2) };
            foreach (EventTemplateKind kind in Enum.GetValues<EventTemplateKind>())
                _newKind.Items.Add(kind);
            _newKind.SelectedIndex = 0;
            var add = new Button { Text = "Add", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
            add.Click += (_, _) => AddEvent();
            newRow.Controls.Add(_newKind);
            newRow.Controls.Add(add);
            top.Controls.Add(eventRow, 0, 0);
            top.Controls.Add(newRow, 0, 1);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 40 };
            var save = new Button { Text = "Save table", Location = new Point(8, 6), Size = new Size(110, 28) };
            save.Click += (_, _) => SaveCatalog();
            _status = new Label { Location = new Point(130, 12), AutoSize = true, Text = "The table starts empty. Add an event from a template, then save." };
            bottom.Controls.Add(save);
            bottom.Controls.Add(_status);

            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildStory());
            tabs.TabPages.Add(BuildListPage("When it can happen", "Add a condition, then fill in only that kind. Join the tests with and, or, nand, nor, or xor. Not flips one test. Wrap puts the selected test and the next one in parentheses, so one and (two or three) stays grouped. Wrap again includes the test after that. Up and Down change the order. A second morale gate opens the one already there. A building, a store, a mark, a person, and a random chance can be added more than once. A person test counts people who match every fact on that row.", out _conditions, AddCondition, EditCondition, RemoveCondition, () => MoveCondition(_conditions, _current?.Conditions.Items, -1), () => MoveCondition(_conditions, _current?.Conditions.Items, 1), wrap: WrapGate, unwrap: UnwrapGate));
            tabs.TabPages.Add(BuildListPage("Effects", "This is the program. A branch reads if (tests) and then { on the next line. Effect, If, Else if, Else, Condition, and Comment insert a line where you are. A comment is a note for you, shown in gray, and it changes nothing. Wrap groups the selected test with the next one: one and (two or three). Wrap again includes the one after that. Up, Down, Indent, and Out move an if together with its else if and else, so the else stays on that if. Indent moves that chain into the branch above, and Out brings it back. Up and Down on an effect step one branch at a time. A line left between if and else is yellow: else is meant to follow the if directly, so indent that line into a branch. Remove on a test deletes that test. Remove on { or } deletes the branch. Lines in a branch run, and so do the branches nested inside it. These run when the event starts, before its story is shown. Weeks after that are the Ongoing tab.", out _effects, edit: () => EditScript(EffectPage.Start), custom: row => FillScript(row, EffectPage.Start), buttonHeight: 112));
            tabs.TabPages.Add(BuildListPage("Ongoing", "These run each week after the week the event starts, while it is still going. A one-week event never reaches them. This turn is 1 on the first week and 2 on the next. Turns left includes the current week, so a 3-week event has 3 left at the start and 1 on its last week. An event kept until you end it counts as 9999 turns left. Turn is odd or even uses that count, so the second week is even. A line here happens only on the weeks that pass. Perception replaces the watch penalty from that week until the event ends.", out _ongoing, edit: () => EditScript(EffectPage.Ongoing), custom: row => FillScript(row, EffectPage.Ongoing), buttonHeight: 112));
            EditorBits.ShowAsScript(_conditions);
            _effects.Font = new Font("Consolas", 9f);
            _effects.HorizontalScrollbar = true;
            EditorBits.PaintProgram(_effects);
            _ongoing.Font = new Font("Consolas", 9f);
            _ongoing.HorizontalScrollbar = true;
            EditorBits.PaintProgram(_ongoing);
            tabs.TabPages.Add(BuildChoices());

            Controls.Add(tabs);
            Controls.Add(bottom);
            Controls.Add(top);
            FormClosing += OnClosing;
            ReloadCombo(_events.FirstOrDefault()?.Id);
        }

        private TabPage BuildStory()
        {
            var page = new TabPage("Story");
            _guide = new Label { Dock = DockStyle.Top, Height = 72 };
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, Height = 150, ColumnCount = 4, Padding = new Padding(8) };
            _name = new TextBox { Width = 220 };
            _enabled = new CheckBox { Text = "On the random table", AutoSize = true, Checked = true };
            _weight = EditorBits.Spin(0, 100, 5);
            _weeks = EditorBits.Spin(0, 52, 0);
            _crime = EditorBits.EnumCombo<CriminalCategory>();
            _moraleKind = EditorBits.EnumCombo<MoraleEventKind>();
            _crimeLabel = new Label { Text = "Crime", AutoSize = true, Margin = new Padding(0, 8, 6, 0) };
            _moraleLabel = new Label { Text = "Shape", AutoSize = true, Margin = new Padding(0, 8, 6, 0) };
            grid.Controls.Add(EditorBits.Labeled("Name", _name), 0, 0);
            grid.Controls.Add(_enabled, 1, 0);
            grid.Controls.Add(EditorBits.Labeled("Weight", _weight), 2, 0);
            grid.Controls.Add(EditorBits.Labeled("Weeks", _weeks), 3, 0);
            var crimeRow = new FlowLayoutPanel { AutoSize = true };
            crimeRow.Controls.Add(_crimeLabel);
            crimeRow.Controls.Add(_crime);
            var moraleRow = new FlowLayoutPanel { AutoSize = true };
            moraleRow.Controls.Add(_moraleLabel);
            moraleRow.Controls.Add(_moraleKind);
            grid.Controls.Add(crimeRow, 0, 1);
            grid.Controls.Add(moraleRow, 1, 1);
            grid.SetColumnSpan(crimeRow, 2);
            _description = StoryBox();
            var tags = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 8, 4) };
            var index = new Button { Text = "Index", AutoSize = true };
            index.Click += (_, _) => new EventTagIndexDialog(_description).ShowDialog(this);
            var conditions = new Button { Text = "Conditions", AutoSize = true };
            conditions.Click += (_, _) => InsertConditions(_description);
            tags.Controls.Add(index);
            tags.Controls.Add(conditions);
            tags.Controls.Add(new Label
            {
                AutoSize = true,
                Margin = new Padding(8, 6, 0, 0),
                ForeColor = Color.DimGray,
                Text = "Index inserts a tag or a progress block. Conditions builds an [if] from the same tests an effect uses. Tags are blue, conditions green, values bold grey."
            });
            page.Controls.Add(_description);
            page.Controls.Add(tags);
            page.Controls.Add(grid);
            page.Controls.Add(_guide);
            Wire(_name, _enabled, _weight, _weeks, _crime, _moraleKind, _description);
            return page;
        }

        private TabPage BuildListPage(string title, string hint, out ListBox list, Action? add = null, Action? edit = null, Action? remove = null, Action? up = null, Action? down = null, Action? groups = null, Action? wrap = null, Action? unwrap = null, Action<FlowLayoutPanel>? custom = null, int buttonHeight = 48)
        {
            var page = new TabPage(title);
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, buttonHeight));
            root.Controls.Add(new Label { Text = hint, AutoSize = true, MaximumSize = new Size(900, 0), ForeColor = Color.DimGray }, 0, 0);
            list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            var box = list;
            box.DoubleClick += (_, _) => edit?.Invoke();
            root.Controls.Add(box, 0, 1);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill };
            if (custom != null)
                custom(buttons);
            else
            {
                var addButton = new Button { Text = "Add", AutoSize = true };
                var editButton = new Button { Text = "Edit", AutoSize = true };
                var removeButton = new Button { Text = "Remove", AutoSize = true };
                addButton.Click += (_, _) => add?.Invoke();
                editButton.Click += (_, _) => edit?.Invoke();
                removeButton.Click += (_, _) => remove?.Invoke();
                buttons.Controls.Add(addButton);
                buttons.Controls.Add(editButton);
                buttons.Controls.Add(removeButton);
                if (up != null)
                {
                    var upButton = new Button { Text = "Up", AutoSize = true };
                    upButton.Click += (_, _) => up();
                    buttons.Controls.Add(upButton);
                }
                if (down != null)
                {
                    var downButton = new Button { Text = "Down", AutoSize = true };
                    downButton.Click += (_, _) => down();
                    buttons.Controls.Add(downButton);
                }
                if (wrap != null)
                {
                    var wrapButton = new Button { Text = "Wrap", AutoSize = true };
                    wrapButton.Click += (_, _) => wrap();
                    buttons.Controls.Add(wrapButton);
                }
                if (unwrap != null)
                {
                    var unwrapButton = new Button { Text = "Unwrap", AutoSize = true };
                    unwrapButton.Click += (_, _) => unwrap();
                    buttons.Controls.Add(unwrapButton);
                }
                if (groups != null)
                {
                    var groupsButton = new Button { Text = "Groups", AutoSize = true };
                    groupsButton.Click += (_, _) => groups();
                    buttons.Controls.Add(groupsButton);
                }
            }
            root.Controls.Add(buttons, 0, 2);
            page.Controls.Add(root);
            return page;
        }

        private void FillScript(FlowLayoutPanel buttons, EffectPage page)
        {
            void Add(string text, Action action)
            {
                var button = new Button { Text = text, AutoSize = true };
                button.Click += (_, _) => action();
                buttons.Controls.Add(button);
            }
            Add("Effect", () => InsertEffect(page));
            Add("Comment", () => InsertComment(page));
            Add("If", () => InsertIf(page));
            Add("Else if", () => InsertAlternative(page, elseIf: true));
            Add("Else", () => InsertAlternative(page, elseIf: false));
            Add("Condition", () => InsertCondition(page));
            Add("Wrap", () => WrapScript(page));
            Add("Unwrap", () => UnwrapScript(page));
            Add("Edit", () => EditScript(page));
            Add("Remove", () => RemoveScript(page));
            Add("Up", () => MoveScript(page, -1));
            Add("Down", () => MoveScript(page, 1));
            Add("Indent", () => IndentScript(page));
            Add("Out", () => OutdentScript(page));
        }

        private TabPage BuildChoices()
        {
            var page = new TabPage("Choices");
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var waiting = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                WrapContents = false,
                Padding = new Padding(8, 8, 8, 0)
            };
            _allowLater = new CheckBox { Text = "Players may decide later", AutoSize = true };
            _pendingToggle = new Button
            {
                Text = "▶  While it is waiting",
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Enabled = false
            };
            _pendingToggle.FlatAppearance.BorderSize = 0;
            _pendingToggle.Click += (_, _) =>
            {
                if (!_allowLater.Checked) return;
                _pendingOpen = !_pendingOpen;
                ApplyPendingEnabled();
            };
            _pendingLabel = new TextBox { Width = 420 };
            _pendingWeeks = new NumericUpDown { Minimum = 0, Maximum = 52, Width = 60 };
            _allowLater.CheckedChanged += (_, _) =>
            {
                if (!_allowLater.Checked)
                    _pendingOpen = false;
                else if (!_loading)
                    _pendingOpen = true;
                ReadPending();
                ApplyPendingEnabled();
            };
            _pendingLabel.TextChanged += (_, _) => ReadPending();
            _pendingWeeks.ValueChanged += (_, _) => ReadPending();
            _pendingBody = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                WrapContents = false,
                Visible = false,
                Margin = new Padding(16, 0, 0, 0)
            };
            _pendingBody.Controls.Add(EditorBits.Labeled("Label while it is waiting", _pendingLabel));
            _pendingBody.Controls.Add(EditorBits.Hint("Added to the story's name in the journal and the weekly report for as long as the decision is waiting."));
            _pendingBody.Controls.Add(EditorBits.Labeled("Weeks it may stay pending (0 waits forever)", _pendingWeeks));
            _pendingBody.Controls.Add(EditorBits.Hint("The week it first appears does not count. The next Next Turn stops for this decision, the way a rationing warning does, and the week does not advance on that press."));
            _progressRules = new ListBox { Width = 460, Height = 72, IntegralHeight = false };
            _progressRules.DoubleClick += (_, _) => EditProgressRule();
            _pendingBody.Controls.Add(new Label { Text = "Progress while it is waiting", AutoSize = true });
            _pendingBody.Controls.Add(_progressRules);
            _pendingBody.Controls.Add(ButtonRow("Add rule", AddProgressRule, "Edit rule", EditProgressRule, "Remove rule", RemoveProgressRule));
            _pendingBody.Controls.Add(EditorBits.Hint("Progress starts at 0. The last matching rule wins, and a rule with no conditions always matches. Checked when the decision opens, and when Next Turn must settle it."));
            waiting.Controls.Add(_allowLater);
            waiting.Controls.Add(_pendingToggle);
            waiting.Controls.Add(_pendingBody);
            root.Controls.Add(waiting, 0, 0);

            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _choices = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            _choices.SelectedIndexChanged += (_, _) => OnChoiceChanged();
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var leftButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var addChoice = new Button { Text = "Add", AutoSize = true };
            var removeChoice = new Button { Text = "Remove", AutoSize = true };
            addChoice.Click += (_, _) => AddChoice("Accept");
            removeChoice.Click += (_, _) => RemoveChoice();
            leftButtons.Controls.Add(addChoice);
            leftButtons.Controls.Add(removeChoice);
            left.Controls.Add(_choices, 0, 0);
            left.Controls.Add(leftButtons, 0, 1);

            var right = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var fields = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Padding = new Padding(8) };
            _choiceLabel = new TextBox { Width = 280 };
            _choiceResult = StoryBox();
            _choiceResult.Dock = DockStyle.None;
            _choiceResult.Width = 460;
            _choiceResult.Height = 60;
            _choiceMission = new TextBox { Width = 460, Height = 48, Multiline = true };
            fields.Controls.Add(EditorBits.Labeled("Choice", _choiceLabel));
            var resultLabel = new FlowLayoutPanel { AutoSize = true };
            resultLabel.Controls.Add(new Label { Text = "What the journal says if this is picked", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
            var choiceIndex = new Button { Text = "Index", AutoSize = true };
            choiceIndex.Click += (_, _) => new EventTagIndexDialog(_choiceResult).ShowDialog(this);
            var choiceConditions = new Button { Text = "Conditions", AutoSize = true };
            choiceConditions.Click += (_, _) => InsertConditions(_choiceResult);
            resultLabel.Controls.Add(choiceIndex);
            resultLabel.Controls.Add(choiceConditions);
            fields.Controls.Add(resultLabel);
            fields.Controls.Add(_choiceResult);
            fields.Controls.Add(new Label { Text = "Mission note (written in the journal; the mission itself comes later)", AutoSize = true });
            fields.Controls.Add(_choiceMission);
            _keepsPending = new CheckBox { Text = "Leave the decision waiting", AutoSize = true };
            _keepsPending.CheckedChanged += (_, _) => ReadChoiceText();
            fields.Controls.Add(_keepsPending);
            fields.Controls.Add(EditorBits.Hint("The journal text and the effects happen now. The decision stays open, and the next window shows the choices for the new progress."));
            fields.Controls.Add(new Label { Text = "Offered when", AutoSize = true });
            _choiceConditions = new ListBox { Width = 460, Height = 90, IntegralHeight = false };
            EditorBits.ShowAsScript(_choiceConditions);
            _choiceConditions.DoubleClick += (_, _) => EditChoiceCondition();
            fields.Controls.Add(_choiceConditions);
            var choiceTests = ButtonRow("Add", AddChoiceCondition, "Edit", EditChoiceCondition, "Remove", RemoveChoiceCondition);
            var testUp = new Button { Text = "Up", AutoSize = true };
            var testDown = new Button { Text = "Down", AutoSize = true };
            testUp.Click += (_, _) => MoveChoiceCondition(-1);
            testDown.Click += (_, _) => MoveChoiceCondition(1);
            var testWrap = new Button { Text = "Wrap", AutoSize = true };
            var testUnwrap = new Button { Text = "Unwrap", AutoSize = true };
            testWrap.Click += (_, _) => WrapChoiceCondition();
            testUnwrap.Click += (_, _) => UnwrapChoiceCondition();
            choiceTests.Controls.Add(testUp);
            choiceTests.Controls.Add(testDown);
            choiceTests.Controls.Add(testWrap);
            choiceTests.Controls.Add(testUnwrap);
            fields.Controls.Add(choiceTests);
            fields.Controls.Add(EditorBits.Hint("Joined from the top with and, or, nand, nor, or xor. Wrap groups the selected test with the next one."));
            fields.Controls.Add(new Label { Text = "If this is picked", AutoSize = true });
            _choiceEffects = new ListBox { Width = 460, Height = 160, IntegralHeight = false, Font = new Font("Consolas", 9f), HorizontalScrollbar = true };
            EditorBits.PaintProgram(_choiceEffects);
            _choiceEffects.DoubleClick += (_, _) => EditScript(EffectPage.Choice);
            fields.Controls.Add(_choiceEffects);
            var choiceScript = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(640, 0) };
            FillScript(choiceScript, EffectPage.Choice);
            fields.Controls.Add(choiceScript);
            fields.Controls.Add(EditorBits.Hint("Same program as the Effects tab. These run when this choice is picked. If an event has any choices, it waits instead of happening on its own."));
            right.Controls.Add(fields);
            split.Controls.Add(left, 0, 0);
            split.Controls.Add(right, 1, 0);
            root.Controls.Add(split, 0, 1);
            page.Controls.Add(root);
            Wire(_choiceLabel, _choiceResult, _choiceMission);
            return page;
        }

        private static FlowLayoutPanel ButtonRow(string addText, Action add, string editText, Action edit, string removeText, Action remove)
        {
            var row = new FlowLayoutPanel { AutoSize = true };
            var addButton = new Button { Text = addText, AutoSize = true };
            var editButton = new Button { Text = editText, AutoSize = true };
            var removeButton = new Button { Text = removeText, AutoSize = true };
            addButton.Click += (_, _) => add();
            editButton.Click += (_, _) => edit();
            removeButton.Click += (_, _) => remove();
            row.Controls.Add(addButton);
            row.Controls.Add(editButton);
            row.Controls.Add(removeButton);
            return row;
        }

        private void OnEventChanged()
        {
            if (_loading) return;
            ReadStory();
            ReadChoiceText();
            _current = _eventsCombo.SelectedItem as EventDefinition;
            _choice = null;
            ShowUi();
        }

        private void OnChoiceChanged()
        {
            if (_loading) return;
            ReadChoiceText();
            _choice = _choices.SelectedItem as EventChoice;
            ShowChoice();
        }

        private void AddEvent()
        {
            ReadStory();
            if (_newKind.SelectedItem is not EventTemplateKind kind) return;
            var ev = EventDefinition.Create(kind);
            _events.Add(ev);
            _dirty = true;
            ReloadCombo(ev.Id);
        }

        private void DeleteEvent()
        {
            if (_current == null) return;
            if (MessageBox.Show(this, $"Delete {_current.Name}?", "Event Data Editor", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            int index = _events.IndexOf(_current);
            _events.Remove(_current);
            _current = null;
            _dirty = true;
            string? next = _events.Count == 0 ? null : _events[Math.Clamp(index, 0, _events.Count - 1)].Id;
            ReloadCombo(next);
        }

        private void AddChoice(string label)
        {
            if (_current == null) return;
            ReadChoiceText();
            var choice = new EventChoice { Label = label, Listed = true };
            _current.Choices.Add(choice);
            _dirty = true;
            ReloadChoices(choice.Id);
        }

        private void RemoveChoice()
        {
            if (_current == null || _choice == null) return;
            _current.Choices.Remove(_choice);
            _choice = null;
            _dirty = true;
            ReloadChoices(_current.Choices.FirstOrDefault()?.Id);
        }

        private void AddCondition()
        {
            if (_current == null) return;
            if (!EventRowDialogs.AddCondition(this, _current.Conditions.Items, includeClock: false)) return;
            FinishRows(_current.Conditions.Items.LastOrDefault());
        }

        private void EditCondition()
        {
            if (_conditions.SelectedItem is not EventCondition row) return;
            if (EventRowDialogs.EditCondition(this, row))
                FinishRows(row);
        }

        private void RemoveCondition() => RemoveRow(_conditions, _current?.Conditions.Items);

        private void WrapGate()
        {
            if (_current?.Conditions.Items == null || _conditions.SelectedItem is not EventCondition row) return;
            if (!ConditionScript.Wrap(_current.Conditions.Items, row)) return;
            FinishRows(row);
        }

        private void UnwrapGate()
        {
            if (_current?.Conditions.Items == null || _conditions.SelectedItem is not EventCondition row) return;
            if (!ConditionScript.Unwrap(_current.Conditions.Items, row)) return;
            FinishRows(row);
        }

        private void WrapChoiceCondition()
        {
            if (_choice?.Conditions == null || _choiceConditions.SelectedItem is not EventCondition row) return;
            if (!ConditionScript.Wrap(_choice.Conditions, row)) return;
            FinishChoice(row);
        }

        private void UnwrapChoiceCondition()
        {
            if (_choice?.Conditions == null || _choiceConditions.SelectedItem is not EventCondition row) return;
            if (!ConditionScript.Unwrap(_choice.Conditions, row)) return;
            FinishChoice(row);
        }

        private void WrapScript(EffectPage page)
        {
            if (!TryScript(page, out _, out _, out var box)) return;
            if (box.SelectedItem is not ScriptLine line || line.Condition == null || line.Group?.Conditions == null) return;
            if (!ConditionScript.Wrap(line.Group.Conditions, line.Condition)) return;
            RefreshScript(page, line.Condition);
        }

        private void UnwrapScript(EffectPage page)
        {
            if (!TryScript(page, out _, out _, out var box)) return;
            if (box.SelectedItem is not ScriptLine line || line.Condition == null || line.Group?.Conditions == null) return;
            if (!ConditionScript.Unwrap(line.Group.Conditions, line.Condition)) return;
            RefreshScript(page, line.Condition);
        }

        private void MoveCondition(ListBox box, List<EventCondition>? rows, int delta)
        {
            if (rows == null || box.SelectedItem is not EventCondition row) return;
            EditorBits.Move(rows, row, delta);
            FinishRows(row);
        }

        private void MoveChoiceCondition(int delta)
        {
            if (_choice?.Conditions == null || _choiceConditions.SelectedItem is not EventCondition row) return;
            EditorBits.Move(_choice.Conditions, row, delta);
            FinishChoice(row);
        }

        private bool TryScript(EffectPage page, out List<EventEffectGroup> groups, out List<EventEffect> effects, out ListBox box)
        {
            groups = null!;
            effects = null!;
            box = null!;
            if (page == EffectPage.Choice)
            {
                if (_choice == null) return false;
                _choice.EffectGroups ??= new List<EventEffectGroup>();
                _choice.EffectRows ??= new List<EventEffect>();
                groups = _choice.EffectGroups;
                effects = _choice.EffectRows;
                box = _choiceEffects;
                return true;
            }
            if (_current == null) return false;
            if (page == EffectPage.Ongoing)
            {
                _current.OngoingEffectGroups ??= new List<EventEffectGroup>();
                _current.OngoingEffectRows ??= new List<EventEffect>();
                groups = _current.OngoingEffectGroups;
                effects = _current.OngoingEffectRows;
                box = _ongoing;
                return true;
            }
            _current.EffectGroups ??= new List<EventEffectGroup>();
            _current.EffectRows ??= new List<EventEffect>();
            groups = _current.EffectGroups;
            effects = _current.EffectRows;
            box = _effects;
            return true;
        }

        private void RefreshScript(EffectPage page, object? select)
        {
            if (page == EffectPage.Choice) FinishChoice(select);
            else FinishRows(select);
        }

        private void InsertComment(EffectPage page)
        {
            if (_current == null || !TryScript(page, out var groups, out var effects, out var box)) return;
            var created = EventEffect.Create(EventEffectKind.Comment);
            if (!EventRowDialogs.EditEffect(this, created, _events, _current.Id, _stronghold, outline: true)) return;
            EffectOutline.PlaceEffect(effects, groups, box.SelectedItem as ScriptLine, created);
            RefreshScript(page, created);
        }

        private void InsertEffect(EffectPage page)
        {
            if (_current == null || !TryScript(page, out var groups, out var effects, out var box)) return;
            var created = EventRowDialogs.CreateEffect(this, _current.Kind, page == EffectPage.Choice, _events, _current.Id, _stronghold, outline: true);
            if (created == null) return;
            EffectOutline.PlaceEffect(effects, groups, box.SelectedItem as ScriptLine, created);
            RefreshScript(page, created);
        }

        private void InsertIf(EffectPage page)
        {
            if (!TryScript(page, out var groups, out var effects, out var box)) return;
            var created = EffectOutline.InsertIf(groups, box.SelectedItem as ScriptLine, effects);
            RefreshScript(page, created);
        }

        private void InsertAlternative(EffectPage page, bool elseIf)
        {
            if (!TryScript(page, out var groups, out var effects, out var box)) return;
            var created = EffectOutline.InsertAlternative(groups, box.SelectedItem as ScriptLine, elseIf, effects);
            RefreshScript(page, created);
        }

        private void InsertCondition(EffectPage page)
        {
            if (!TryScript(page, out var groups, out var effects, out var box)) return;
            var line = box.SelectedItem as ScriptLine;
            bool created = line?.Group == null;
            var clause = line?.Group?.Clause ?? GroupClause.If;
            var group = EffectOutline.PrepareCondition(groups, effects, line);
            int before = group.Conditions?.Count ?? 0;
            if (!EventRowDialogs.AddCondition(this, group.Conditions ??= new List<EventCondition>()))
            {
                if (created) EffectOutline.UndoCondition(groups, effects, group);
                return;
            }
            if (clause == GroupClause.Else) group.Clause = GroupClause.ElseIf;
            object added = group.Conditions.Count > before ? group.Conditions[^1] : group;
            if (line?.Condition != null && ReferenceEquals(line.Group, group) && group.Conditions.Count > before)
            {
                int after = group.Conditions.IndexOf(line.Condition);
                var condition = group.Conditions[^1];
                if (after >= 0 && !ReferenceEquals(condition, line.Condition))
                {
                    group.Conditions.Remove(condition);
                    group.Conditions.Insert(after + 1, condition);
                }
                added = condition;
            }
            RefreshScript(page, added);
        }

        private void EditScript(EffectPage page)
        {
            if (_current == null || !TryScript(page, out _, out _, out var box)) return;
            if (box.SelectedItem is not ScriptLine line) return;
            if (line.Condition != null)
            {
                if (EventRowDialogs.EditCondition(this, line.Condition))
                    RefreshScript(page, line.Condition);
                return;
            }
            if (line.Role == ScriptRole.Effect && line.Effect != null
                && EventRowDialogs.EditEffect(this, line.Effect, _events, _current.Id, _stronghold, outline: true))
                RefreshScript(page, line.Effect);
        }

        private void RemoveScript(EffectPage page)
        {
            if (!TryScript(page, out var groups, out var effects, out var box)) return;
            if (box.SelectedItem is not ScriptLine line) return;
            RefreshScript(page, EffectOutline.Remove(groups, effects, line));
        }

        private void MoveScript(EffectPage page, int delta)
        {
            if (!TryScript(page, out var groups, out var effects, out var box)) return;
            if (box.SelectedItem is not ScriptLine line) return;
            EffectOutline.Move(groups, effects, line, delta);
            RefreshScript(page, line.Effect ?? (object?)line.Condition ?? line.Group);
        }

        private void IndentScript(EffectPage page)
        {
            if (!TryScript(page, out var groups, out var effects, out var box)) return;
            if (box.SelectedItem is not ScriptLine line) return;
            var lines = box.Items.Cast<ScriptLine>().ToList();
            EffectOutline.Indent(groups, effects, lines, line);
            RefreshScript(page, line.Effect ?? (object?)line.Condition ?? line.Group);
        }

        private void OutdentScript(EffectPage page)
        {
            if (!TryScript(page, out var groups, out var effects, out var box)) return;
            if (box.SelectedItem is not ScriptLine line) return;
            EffectOutline.Outdent(groups, effects, line);
            RefreshScript(page, line.Effect ?? (object?)line.Condition ?? line.Group);
        }

        private void AddChoiceCondition()
        {
            if (_choice == null) return;
            if (!EventRowDialogs.AddCondition(this, _choice.Conditions)) return;
            FinishChoice(_choice.Conditions.LastOrDefault());
        }

        private void EditChoiceCondition()
        {
            if (_choiceConditions.SelectedItem is not EventCondition row) return;
            if (EventRowDialogs.EditCondition(this, row))
                FinishChoice(row);
        }

        private void RemoveChoiceCondition() => RemoveChoiceRow(_choiceConditions, _choice?.Conditions);

        private void FinishRows(object? select)
        {
            _current?.Normalize();
            _dirty = true;
            Bind(_conditions, _current?.Conditions.Items, select);
            BindProgram(_effects, _current?.EffectRows, _current?.EffectGroups, select);
            BindProgram(_ongoing, _current?.OngoingEffectRows, _current?.OngoingEffectGroups, select);
        }

        private void FinishChoice(object? select)
        {
            _choice?.Normalize();
            _dirty = true;
            Bind(_choiceConditions, _choice?.Conditions, select);
            BindProgram(_choiceEffects, _choice?.EffectRows, _choice?.EffectGroups, select);
        }

        private void RemoveRow<T>(ListBox box, List<T>? rows) where T : class
        {
            if (rows == null || box.SelectedItem is not T row) return;
            int index = rows.IndexOf(row);
            rows.Remove(row);
            var next = index >= 0 && index < rows.Count ? rows[index] : rows.LastOrDefault();
            FinishRows(next);
        }

        private void RemoveChoiceRow<T>(ListBox box, List<T>? rows) where T : class
        {
            if (rows == null || box.SelectedItem is not T row) return;
            int index = rows.IndexOf(row);
            rows.Remove(row);
            var next = index >= 0 && index < rows.Count ? rows[index] : rows.LastOrDefault();
            FinishChoice(next);
        }

        private void ReloadCombo(string? id)
        {
            _loading = true;
            _eventsCombo.Items.Clear();
            foreach (var ev in _events)
                _eventsCombo.Items.Add(ev);
            var select = id == null ? null : _events.Find(e => e.Id == id);
            if (select != null) _eventsCombo.SelectedItem = select;
            else if (_eventsCombo.Items.Count > 0) _eventsCombo.SelectedIndex = 0;
            _current = _eventsCombo.SelectedItem as EventDefinition;
            _choice = null;
            _loading = false;
            ShowUi();
        }

        private void ReloadChoices(string? id)
        {
            if (_current == null) return;
            _loading = true;
            _choices.Items.Clear();
            foreach (var choice in _current.Choices)
                _choices.Items.Add(choice);
            var select = id == null ? null : _current.Choices.Find(c => c.Id == id);
            if (select != null) _choices.SelectedItem = select;
            else if (_choices.Items.Count > 0) _choices.SelectedIndex = 0;
            _choice = _choices.SelectedItem as EventChoice;
            _loading = false;
            ShowChoice();
        }

        private void ShowUi()
        {
            _loading = true;
            if (_current == null)
            {
                _guide.Text = "Add an event from a template. The table is saved with the app, not inside a stronghold, so new events do not break old saves.";
                Bind(_conditions, null, null);
                BindProgram(_effects, null, null, null);
                BindProgram(_ongoing, null, null, null);
                _choices.Items.Clear();
                _allowLater.Checked = false;
                _pendingLabel.Text = string.Empty;
                _pendingWeeks.Value = 0;
                _progressRules.Items.Clear();
                ApplyPendingEnabled();
                _loading = false;
                return;
            }
            _current.Normalize();
            _guide.Text = EventDefinition.KindGuide(_current.Kind);
            _name.Text = _current.Name;
            _enabled.Checked = _current.Enabled;
            _weight.Value = Math.Clamp(_current.Weight, (int)_weight.Minimum, (int)_weight.Maximum);
            _weeks.Value = Math.Clamp(_current.DurationWeeks, (int)_weeks.Minimum, (int)_weeks.Maximum);
            _description.Text = _current.Description;
            _allowLater.Checked = _current.AllowLaterDecision;
            _pendingLabel.Text = _current.PendingLabel;
            _pendingWeeks.Value = Math.Clamp(_current.PendingLimitWeeks, (int)_pendingWeeks.Minimum, (int)_pendingWeeks.Maximum);
            BindProgressRules();
            ApplyPendingEnabled();
            _crime.SelectedItem = _current.CriminalCategory;
            _moraleKind.SelectedItem = _current.MoraleKind;
            bool crime = _current.Kind == EventTemplateKind.Criminal;
            bool morale = _current.Kind == EventTemplateKind.Morale;
            _crime.Visible = _crimeLabel.Visible = crime;
            _moraleKind.Visible = _moraleLabel.Visible = morale;
            Bind(_conditions, _current.Conditions.Items, _current.Conditions.Items.FirstOrDefault());
            BindProgram(_effects, _current.EffectRows, _current.EffectGroups, _current.EffectRows.FirstOrDefault());
            BindProgram(_ongoing, _current.OngoingEffectRows, _current.OngoingEffectGroups, _current.OngoingEffectRows.FirstOrDefault());
            _loading = false;
            ReloadChoices(_current.Choices.FirstOrDefault()?.Id);
        }

        private void ShowChoice()
        {
            _loading = true;
            bool has = _choice != null;
            _choiceLabel.Enabled = _choiceResult.Enabled = _choiceMission.Enabled = _keepsPending.Enabled = has;
            if (!has || _choice == null)
            {
                _choiceLabel.Text = string.Empty;
                _choiceResult.Text = string.Empty;
                _choiceMission.Text = string.Empty;
                _keepsPending.Checked = false;
                Bind(_choiceConditions, null, null);
                BindProgram(_choiceEffects, null, null, null);
                _loading = false;
                return;
            }
            _choice.Normalize();
            _choiceLabel.Text = _choice.Label;
            _choiceResult.Text = _choice.ResultText;
            _choiceMission.Text = _choice.MissionNote;
            _keepsPending.Checked = _choice.KeepsPending;
            Bind(_choiceConditions, _choice.Conditions, _choice.Conditions.FirstOrDefault());
            BindProgram(_choiceEffects, _choice.EffectRows, _choice.EffectGroups, _choice.EffectRows.FirstOrDefault());
            _loading = false;
        }

        private static RichTextBox StoryBox() => new RichTextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            DetectUrls = false,
            WordWrap = true,
            HideSelection = false
        };

        private void InsertConditions(TextBoxBase box)
        {
            using var dialog = new StoryConditionDialog();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            int at = box.SelectionStart;
            string markup = dialog.Markup ?? string.Empty;
            box.SelectedText = markup;
            int caret = dialog.Caret;
            int returns = 0;
            for (int i = 0; i < caret && i < markup.Length; i++)
            {
                if (markup[i] == '\r') returns++;
            }
            box.SelectionStart = Math.Min(box.TextLength, at + Math.Max(0, caret - returns));
            box.SelectionLength = 0;
            box.Focus();
        }

        private void ReadStory()
        {
            if (_loading || _current == null) return;
            _current.Name = _name.Text;
            _current.Enabled = _enabled.Checked;
            _current.Weight = (int)_weight.Value;
            _current.DurationWeeks = (int)_weeks.Value;
            _current.Description = _description.Text;
            ReadPending();
            if (_crime.SelectedItem is CriminalCategory crime)
                _current.CriminalCategory = crime;
            if (_moraleKind.SelectedItem is MoraleEventKind moraleKind)
                _current.MoraleKind = moraleKind;
        }

        private void ReadPending()
        {
            if (_loading || _current == null) return;
            _current.AllowLaterDecision = _allowLater.Checked;
            _current.PendingLabel = _pendingLabel.Text;
            _current.PendingLimitWeeks = (int)_pendingWeeks.Value;
        }

        private void ApplyPendingEnabled()
        {
            bool later = _allowLater.Checked;
            if (!later)
                _pendingOpen = false;
            _pendingLabel.Enabled = later;
            _pendingWeeks.Enabled = later;
            _pendingToggle.Enabled = later;
            _pendingToggle.Text = (_pendingOpen ? "▼  " : "▶  ") + "While it is waiting";
            _pendingBody.Visible = later && _pendingOpen;
        }

        private void ReadChoiceText()
        {
            if (_loading || _choice == null) return;
            _choice.Label = _choiceLabel.Text;
            int index = _choices.Items.IndexOf(_choice);
            int selected = _choices.SelectedIndex;
            if (index >= 0)
            {
                _loading = true;
                _choices.Items[index] = _choice;
                if (selected >= 0 && selected < _choices.Items.Count)
                    _choices.SelectedIndex = selected;
                _loading = false;
            }
            _choice.ResultText = _choiceResult.Text;
            _choice.MissionNote = _choiceMission.Text;
            _choice.KeepsPending = _keepsPending.Checked;
        }

        private void BindProgressRules()
        {
            _progressRules.Items.Clear();
            if (_current?.ProgressRules == null) return;
            foreach (var rule in _current.ProgressRules)
                _progressRules.Items.Add(rule);
        }

        private void AddProgressRule()
        {
            if (_current == null) return;
            _current.ProgressRules ??= new System.Collections.Generic.List<EventProgressRule>();
            var rule = new EventProgressRule { Progress = 1 };
            if (!EventRowDialogs.EditProgressRule(this, rule)) return;
            _current.ProgressRules.Add(rule);
            BindProgressRules();
        }

        private void EditProgressRule()
        {
            if (_progressRules.SelectedItem is not EventProgressRule rule) return;
            if (EventRowDialogs.EditProgressRule(this, rule))
                BindProgressRules();
        }

        private void RemoveProgressRule()
        {
            if (_current == null || _progressRules.SelectedItem is not EventProgressRule rule) return;
            _current.ProgressRules.Remove(rule);
            BindProgressRules();
        }

        private bool SaveCatalog()
        {
            ReadStory();
            ReadChoiceText();
            foreach (var ev in _events)
                ev.Normalize();
            try
            {
                _service.Save(new EventCatalog
                {
                    WeeklyChancePercent = (int)_chance.Value,
                    Events = _events.Select(Clone).ToList()
                });
                _dirty = false;
                _status.Text = "Saved. " + _service.GetJsonPath();
                ReloadCombo(_current?.Id);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Event Data Editor", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void OnClosing(object? sender, FormClosingEventArgs e)
        {
            if (!_dirty) return;
            var answer = MessageBox.Show(this, "Save changes to the event table?", "Event Data Editor",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) e.Cancel = true;
            else if (answer == DialogResult.Yes && !SaveCatalog()) e.Cancel = true;
        }

        private void MarkDirty()
        {
            if (!_loading) _dirty = true;
        }

        private void Wire(params Control[] controls)
        {
            foreach (var control in controls)
            {
                switch (control)
                {
                    case RichTextBox box: box.TextChanged += (_, _) => { StoryColor.Apply(box); MarkDirty(); }; break;
                    case TextBox box: box.TextChanged += (_, _) => MarkDirty(); break;
                    case CheckBox box: box.CheckedChanged += (_, _) => MarkDirty(); break;
                    case ComboBox box: box.SelectedIndexChanged += (_, _) => MarkDirty(); break;
                    case NumericUpDown box: box.ValueChanged += (_, _) => MarkDirty(); break;
                }
            }
        }

        private static void BindProgram(ListBox box, List<EventEffect>? effects, List<EventEffectGroup>? groups, object? select)
        {
            box.Items.Clear();
            if (effects == null) return;
            int width = 0;
            foreach (var item in ConditionScript.Program(effects, groups))
            {
                box.Items.Add(item);
                width = Math.Max(width, TextRenderer.MeasureText(item.Text + "  ", box.Font).Width);
            }
            box.HorizontalExtent = width;
            foreach (ScriptLine item in box.Items)
            {
                if (!item.Is(select)) continue;
                box.SelectedItem = item;
                return;
            }
            if (box.Items.Count > 0)
                box.SelectedIndex = 0;
        }

        private static void Bind(ListBox box, System.Collections.IEnumerable? rows, object? select)
        {
            box.Items.Clear();
            if (rows == null) return;
            foreach (var row in rows)
                box.Items.Add(row);
            if (select != null && box.Items.Contains(select))
                box.SelectedItem = select;
            else if (box.Items.Count > 0)
                box.SelectedIndex = 0;
        }

        private static EventDefinition Clone(EventDefinition ev)
        {
            ev.Normalize();
            string json = JsonSerializer.Serialize(ev, EventCatalogService.JsonOptions);
            return JsonSerializer.Deserialize<EventDefinition>(json, EventCatalogService.JsonOptions) ?? ev;
        }
    }
}
