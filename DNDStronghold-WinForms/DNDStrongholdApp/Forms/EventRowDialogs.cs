using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Picks a condition or effect kind, then edits only that kind.</summary>
    public static class EventRowDialogs
    {
        public static bool AddCondition(IWin32Window owner, List<EventCondition> rows, bool includeClock = true)
        {
            var kinds = Enum.GetValues<EventConditionKind>()
                .Where(kind => includeClock || kind is not (EventConditionKind.EventTurn or EventConditionKind.TurnsLeft))
                .ToArray();
            var kind = Pick(owner, "Add a condition", kinds, EventCondition.KindTitle);
            if (kind == null) return false;
            var existing = rows.FirstOrDefault(row => row.Kind == kind && !EventCondition.IsRepeatable(kind.Value));
            if (existing != null)
                return EditCondition(owner, existing, alreadyThere: true);
            var created = NewCondition(kind.Value);
            if (!EditCondition(owner, created, alreadyThere: false)) return false;
            rows.Add(created);
            return true;
        }

        public static bool EditCondition(IWin32Window owner, EventCondition row, bool alreadyThere = false)
        {
            using var dialog = new ConditionDialog(row, alreadyThere);
            return dialog.ShowDialog(owner) == DialogResult.OK;
        }

        public static bool EditProgressRule(IWin32Window owner, EventProgressRule rule)
        {
            using var dialog = new ProgressRuleDialog(rule);
            return dialog.ShowDialog(owner) == DialogResult.OK;
        }

        public static bool AddEffect(IWin32Window owner, List<EventEffect> rows, EventTemplateKind template, bool forChoice, IReadOnlyList<EventDefinition> events, string? skipEventId, Stronghold? stronghold, List<EventEffectGroup>? groups = null)
        {
            var created = CreateEffect(owner, template, forChoice, events, skipEventId, stronghold, groups);
            if (created == null) return false;
            rows.Add(created);
            return true;
        }

        public static EventEffect? CreateEffect(IWin32Window owner, EventTemplateKind template, bool forChoice, IReadOnlyList<EventDefinition> events, string? skipEventId, Stronghold? stronghold, List<EventEffectGroup>? groups = null, bool outline = false, bool insideRoll = false)
        {
            var kinds = Enum.GetValues<EventEffectKind>()
                .Where(kind => EventEffect.Allowed(kind, template, forChoice))
                .Where(kind => !insideRoll || kind != EventEffectKind.TableRoll)
                .ToArray();
            var kind = Pick(owner, forChoice ? "Add an effect to this choice" : "Add an effect", kinds, EventEffect.KindTitle);
            if (kind == null) return null;
            var created = EventEffect.Create(kind.Value);
            if (!EditEffect(owner, created, events, skipEventId, stronghold, groups, alreadyThere: false, outline: outline)) return null;
            return created;
        }

        public static bool EditEffect(IWin32Window owner, EventEffect row, IReadOnlyList<EventDefinition> events, string? skipEventId, Stronghold? stronghold, List<EventEffectGroup>? groups = null, bool alreadyThere = false, bool outline = false)
        {
            using var dialog = new EffectDialog(row, events, skipEventId, stronghold, groups, alreadyThere, outline);
            return dialog.ShowDialog(owner) == DialogResult.OK;
        }

        public static bool EditEffectGroups(IWin32Window owner, List<EventEffectGroup> groups, List<EventEffect> effects)
        {
            var draft = groups.Where(group => group != null).Select(CopyGroup).ToList();
            var started = draft.ToDictionary(group => group, group => group.Name);
            using var dialog = new EffectGroupsDialog(draft, effects);
            if (dialog.ShowDialog(owner) != DialogResult.OK) return false;
            groups.Clear();
            groups.AddRange(draft);
            foreach (var group in draft)
            {
                if (!started.TryGetValue(group, out string? previous) || string.Equals(previous, group.Name, StringComparison.Ordinal))
                    continue;
                foreach (var effect in effects)
                {
                    if (string.Equals(effect.ConditionGroup, previous, StringComparison.OrdinalIgnoreCase))
                        effect.ConditionGroup = group.Name;
                }
            }
            var names = new HashSet<string>(draft.Select(group => group.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var effect in effects)
            {
                if (!string.IsNullOrWhiteSpace(effect.ConditionGroup) && !names.Contains(effect.ConditionGroup))
                    effect.ConditionGroup = string.Empty;
            }
            return true;
        }

        public static bool EditGroup(IWin32Window owner, EventEffectGroup group, List<EventEffectGroup> groups, List<EventEffect>? effects)
        {
            string previous = group.Name;
            var clause = group.Clause;
            string? parent = group.Parent;
            var conditions = (group.Conditions ?? new List<EventCondition>()).Select(condition => condition.Copy()).ToList();
            using var dialog = new EffectGroupDialog(group, groups);
            if (dialog.ShowDialog(owner) != DialogResult.OK)
            {
                group.Name = previous;
                group.Clause = clause;
                group.Parent = parent;
                group.Conditions = conditions;
                return false;
            }
            if (effects != null && !string.Equals(previous, group.Name, StringComparison.Ordinal))
            {
                foreach (var effect in effects)
                {
                    if (string.Equals(effect.ConditionGroup, previous, StringComparison.OrdinalIgnoreCase))
                        effect.ConditionGroup = group.Name;
                }
            }
            return true;
        }

        private static EventEffectGroup CopyGroup(EventEffectGroup group) => new EventEffectGroup
        {
            Name = group.Name?.Trim() ?? string.Empty,
            Clause = group.Clause,
            Parent = string.IsNullOrWhiteSpace(group.Parent) ? null : group.Parent.Trim(),
            Order = group.Order,
            Conditions = (group.Conditions ?? new List<EventCondition>()).Select(condition => condition.Copy()).ToList()
        };

        private static T? Pick<T>(IWin32Window owner, string title, IReadOnlyList<T> kinds, Func<T, string> label) where T : struct
        {
            using var dialog = new Form
            {
                Text = title,
                Size = new Size(420, 520),
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                FormBorderStyle = FormBorderStyle.FixedDialog
            };
            var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            foreach (var kind in kinds)
                list.Items.Add(new PickItem<T>(kind, label(kind)));
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 40, Padding = new Padding(8) };
            var ok = new Button { Text = "Choose", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            dialog.Controls.Add(list);
            dialog.Controls.Add(buttons);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;
            list.DoubleClick += (_, _) =>
            {
                if (list.SelectedItem != null) dialog.DialogResult = DialogResult.OK;
            };
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            if (dialog.ShowDialog(owner) != DialogResult.OK || list.SelectedItem is not PickItem<T> picked)
                return null;
            return picked.Value;
        }

        private static EventCondition NewCondition(EventConditionKind kind) => kind switch
        {
            EventConditionKind.Season => new EventCondition { Kind = kind, Seasons = new List<Season> { Season.Winter } },
            EventConditionKind.Morale => new EventCondition { Kind = kind, Max = 25 },
            EventConditionKind.Starving => new EventCondition { Kind = kind, Amount = 1 },
            EventConditionKind.Reputation => new EventCondition { Kind = kind, Min = 5 },
            EventConditionKind.Population => new EventCondition { Kind = kind, Min = 6 },
            EventConditionKind.Week => new EventCondition { Kind = kind, Amount = 2 },
            EventConditionKind.Bankrupt => new EventCondition { Kind = kind, Amount = 1 },
            EventConditionKind.People => new EventCondition { Kind = kind, Text = NPCType.Militia.ToString(), Amount = 1 },
            EventConditionKind.BuildingReady => new EventCondition { Kind = kind, Text = "Library" },
            EventConditionKind.Progress => new EventCondition { Kind = kind, Amount = 1 },
            EventConditionKind.Chance => new EventCondition { Kind = kind, Amount = 50 },
            EventConditionKind.Roll => new EventCondition { Kind = kind, Value = "success" },
            EventConditionKind.Project => new EventCondition { Kind = kind, Text = "Guard Duty", Post = "Barracks" },
            EventConditionKind.EventTurn => new EventCondition { Kind = kind, Compare = ConditionCompare.Equal, Amount = 2 },
            EventConditionKind.TurnsLeft => new EventCondition { Kind = kind, Compare = ConditionCompare.Equal, Amount = 1 },
            EventConditionKind.TradeRoutes => new EventCondition { Kind = kind, Max = 0 },
            EventConditionKind.Resource => new EventCondition { Kind = kind, Resource = ResourceType.Food, Min = 1 },
            _ => new EventCondition { Kind = kind }
        };

        private sealed class PickItem<T>
        {
            public T Value { get; }
            public PickItem(T value, string label) { Value = value; Label = label; }
            private string Label { get; }
            public override string ToString() => Label;
        }
    }

    internal class ConditionDialog : Form
    {
        private readonly EventCondition _row;
        private readonly Action _apply;

        public ConditionDialog(EventCondition row, bool alreadyThere)
        {
            _row = row;
            Text = alreadyThere
                ? EventCondition.KindTitle(row.Kind) + " — already on this event"
                : EventCondition.KindTitle(row.Kind);
            Size = row.Kind == EventConditionKind.People ? new Size(640, 700) : new Size(560, 480);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            var root = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                AutoScroll = true,
                WrapContents = false,
                Padding = new Padding(12)
            };
            Action logic = AddLogic(root);
            Action fields = Build(root);
            _apply = () =>
            {
                logic();
                fields();
            };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 44, Padding = new Padding(8) };
            var ok = new Button { Text = "OK", AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            ok.Click += (_, _) =>
            {
                _apply();
                DialogResult = DialogResult.OK;
            };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            Controls.Add(root);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private Action Build(FlowLayoutPanel root)
        {
            switch (_row.Kind)
            {
                case EventConditionKind.Season:
                    var seasons = new CheckBox[4];
                    string[] names = { "Spring", "Summer", "Fall", "Winter" };
                    var line = new FlowLayoutPanel { AutoSize = true };
                    for (int i = 0; i < 4; i++)
                    {
                        seasons[i] = new CheckBox { Text = names[i], AutoSize = true, Checked = _row.Seasons?.Contains((Season)i) == true };
                        line.Controls.Add(seasons[i]);
                    }
                    root.Controls.Add(line);
                    root.Controls.Add(Hint("The event can happen in any checked season."));
                    return () =>
                    {
                        _row.Seasons = new List<Season>();
                        for (int i = 0; i < 4; i++)
                            if (seasons[i].Checked) _row.Seasons.Add((Season)i);
                    };
                case EventConditionKind.Morale:
                case EventConditionKind.Reputation:
                case EventConditionKind.Population:
                case EventConditionKind.TradeRoutes:
                    return Range(root, _row.Kind == EventConditionKind.Population || _row.Kind == EventConditionKind.TradeRoutes ? 500 : 100);
                case EventConditionKind.Starving:
                case EventConditionKind.Week:
                    return CompareAmount(root, "at least", 0, 500, Math.Max(0, _row.Amount));
                case EventConditionKind.Bankrupt:
                    var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
                    mode.Items.AddRange(new object[] { "Only while bankrupt", "Only while solvent" });
                    mode.SelectedIndex = _row.Amount == 2 ? 1 : 0;
                    root.Controls.Add(mode);
                    return () => _row.Amount = mode.SelectedIndex == 1 ? 2 : 1;
                case EventConditionKind.Building:
                case EventConditionKind.BuildingReady:
                    var building = EditorBits.BuildingCombo();
                    EditorBits.SelectBuilding(building, _row.Text);
                    root.Controls.Add(EditorBits.Labeled(_row.Kind == EventConditionKind.BuildingReady ? "Ready building" : "Building", building));
                    var level = CompareAmount(root, "at least", 0, 10, _row.Amount);
                    root.Controls.Add(Hint("At least 0 means any level. The other signs compare the building's level with the number. Ready means finished, or damaged but not under repair."));
                    return () =>
                    {
                        _row.Text = EditorBits.SelectedBuilding(building);
                        level();
                    };
                case EventConditionKind.People:
                    return PeopleFields(root);
                case EventConditionKind.Resource:
                    var resource = EditorBits.EnumCombo<ResourceType>();
                    resource.SelectedItem = _row.Resource;
                    root.Controls.Add(EditorBits.Labeled("Resource", resource));
                    var gate = Range(root, 9999);
                    return () =>
                    {
                        if (resource.SelectedItem is ResourceType type) _row.Resource = type;
                        gate();
                    };
                case EventConditionKind.RequireTag:
                case EventConditionKind.ForbidTag:
                    var tag = new TextBox { Width = 240, Text = _row.Text };
                    root.Controls.Add(EditorBits.Labeled("Mark", tag));
                    root.Controls.Add(Hint("Capitals do not matter. Add the condition again for another mark."));
                    return () => _row.Text = tag.Text;
                case EventConditionKind.Progress:
                    var progress = CompareAmount(root, "is", 0, 20, _row.Amount);
                    root.Controls.Add(Hint("is means exactly this progress. The other signs compare against the number."));
                    return progress;
                case EventConditionKind.Chance:
                    var percent = Spin(0, 100, Math.Clamp(_row.Amount, 0, 100));
                    root.Controls.Add(EditorBits.Labeled("Chance (%)", percent));
                    root.Controls.Add(Hint("Rolled the first time this condition is checked. Opening the decision again does not roll it again. On the event itself, the result lasts for that week."));
                    return () => _row.Amount = (int)percent.Value;
                case EventConditionKind.Tag:
                    return TagFields(root);
                case EventConditionKind.Roll:
                    return RollFields(root);
                case EventConditionKind.Project:
                    return ProjectFields(root);
                case EventConditionKind.EventTurn:
                case EventConditionKind.TurnsLeft:
                    return TurnFields(root);
                case EventConditionKind.Place:
                    var place = EditorBits.EnumCombo<SettlementPick>();
                    place.SelectedItem = _row.Place == SettlementPick.None ? SettlementPick.Village : _row.Place;
                    root.Controls.Add(place);
                    root.Controls.Add(Hint("The story can use {village}, {town}, {city}, {fortress}, or {settlement}. The same place is kept while a choice is waiting."));
                    return () =>
                    {
                        if (place.SelectedItem is SettlementPick pick) _row.Place = pick;
                    };
                default:
                    return () => { };
            }
        }

        private Action TagFields(FlowLayoutPanel root)
        {
            var tag = new ComboBox { Width = 280, DropDownStyle = ComboBoxStyle.DropDown };
            foreach (var known in EventText.Index)
            {
                if (known.Token.StartsWith("{") && known.Token.EndsWith("}"))
                    tag.Items.Add(known.Token);
            }
            tag.Text = string.IsNullOrWhiteSpace(_row.Text) ? "{building.count}" : _row.Text.Trim();
            var compare = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
            compare.Items.AddRange(new object[] { "==", "!=", ">", ">=", "<", "<=" });
            int selected = _row.Compare switch
            {
                ConditionCompare.NotEqual => 1,
                ConditionCompare.Greater => 2,
                ConditionCompare.GreaterOrEqual => 3,
                ConditionCompare.Less => 4,
                ConditionCompare.LessOrEqual => 5,
                _ => 0
            };
            compare.SelectedIndex = selected;
            var value = new TextBox
            {
                Width = 180,
                Text = string.IsNullOrEmpty(_row.Value) ? _row.Amount.ToString() : _row.Value
            };
            root.Controls.Add(EditorBits.Labeled("Tag", tag));
            root.Controls.Add(EditorBits.Row(compare, value));
            root.Controls.Add(Hint("The tag is the same one the story writes. {building.count} > 1 counts buildings this event has already hit. {npc.name} == Julien matches the first person. A whole number is compared as a number. Anything else is compared as text, ignoring capitals. {building2.name} works too."));
            return () =>
            {
                _row.Text = tag.Text.Trim();
                _row.Compare = compare.SelectedIndex switch
                {
                    1 => ConditionCompare.NotEqual,
                    2 => ConditionCompare.Greater,
                    3 => ConditionCompare.GreaterOrEqual,
                    4 => ConditionCompare.Less,
                    5 => ConditionCompare.LessOrEqual,
                    _ => ConditionCompare.Equal
                };
                string written = value.Text.Trim().Trim('"');
                if (int.TryParse(written, out int number))
                {
                    _row.Amount = number;
                    _row.Value = string.Empty;
                }
                else
                {
                    _row.Value = written;
                    _row.Amount = 0;
                }
            };
        }

        private Action TurnFields(FlowLayoutPanel root)
        {
            var compare = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
            compare.Items.AddRange(new object[] { "==", "!=", ">", ">=", "<", "<=", "is odd", "is even" });
            compare.SelectedIndex = _row.Compare switch
            {
                ConditionCompare.NotEqual => 1,
                ConditionCompare.Greater => 2,
                ConditionCompare.GreaterOrEqual => 3,
                ConditionCompare.Less => 4,
                ConditionCompare.LessOrEqual => 5,
                ConditionCompare.Odd => 6,
                ConditionCompare.Even => 7,
                _ => 0
            };
            var amount = Spin(0, 52, Math.Clamp(_row.Amount, 0, 52));
            void ShowAmount() => amount.Visible = compare.SelectedIndex < 6;
            compare.SelectedIndexChanged += (_, _) => ShowAmount();
            root.Controls.Add(EditorBits.Row(compare, amount));
            string hint = _row.Kind == EventConditionKind.EventTurn
                ? "This turn is 1 on the week the event starts, then 2, 3, and so on. Ongoing effects see 2 and later. Odd and even use that count, so the second week is even. The story writes turn == 2 or turn is odd. On When it can happen, the event has not started, so this test does not pass."
                : "Turns left includes the current week. A 3-week event has 3 left when it starts and 1 on its last week. An event kept until you end it counts as 9999 turns left. The story writes turns left <= 1 or turns left is odd.";
            root.Controls.Add(Hint(hint));
            ShowAmount();
            return () =>
            {
                _row.Compare = compare.SelectedIndex switch
                {
                    1 => ConditionCompare.NotEqual,
                    2 => ConditionCompare.Greater,
                    3 => ConditionCompare.GreaterOrEqual,
                    4 => ConditionCompare.Less,
                    5 => ConditionCompare.LessOrEqual,
                    6 => ConditionCompare.Odd,
                    7 => ConditionCompare.Even,
                    _ => ConditionCompare.Equal
                };
                _row.Amount = (int)amount.Value;
            };
        }

        private Action ProjectFields(FlowLayoutPanel root)
        {
            var project = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Width = 220, Text = _row.Text };
            try
            {
                var data = BuildingTypeService.GetInstance().GetBuildingData();
                var names = (data.buildings ?? new List<BuildingInfo>())
                    .SelectMany(building => building.availableProjects ?? new List<AvailableProjectInfo>())
                    .Select(item => item.projectName)
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name => name);
                foreach (string name in names)
                    project.Items.Add(name);
            }
            catch
            {
                // The name can still be typed.
            }
            var building = EditorBits.BuildingCombo();
            EditorBits.SelectBuilding(building, _row.Post);
            root.Controls.Add(EditorBits.Labeled("Project", project));
            root.Controls.Add(EditorBits.Labeled("Building", building));
            root.Controls.Add(Hint("The project has to be running at a standing building of that type. The story writes this as project \"Guard Duty\" at Barracks."));
            return () =>
            {
                _row.Text = project.Text.Trim();
                _row.Post = EditorBits.SelectedBuilding(building);
            };
        }

        private Action RollFields(FlowLayoutPanel root)
        {
            var name = new TextBox { Width = 220, Text = _row.Text };
            var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
            mode.Items.AddRange(new object[] { "Success", "Failure", "Total" });
            mode.SelectedIndex = _row.Value?.Trim().ToLowerInvariant() switch
            {
                "failure" => 1,
                "total" => 2,
                _ => 0
            };
            var compare = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
            compare.Items.AddRange(new object[] { ">=", ">", "==", "!=", "<", "<=" });
            compare.SelectedIndex = _row.Compare switch
            {
                ConditionCompare.Greater => 1,
                ConditionCompare.Equal => 2,
                ConditionCompare.NotEqual => 3,
                ConditionCompare.Less => 4,
                ConditionCompare.LessOrEqual => 5,
                _ => 0
            };
            var amount = Spin(-50, 200, _row.Amount);
            void ShowMode()
            {
                bool total = mode.SelectedIndex == 2;
                compare.Visible = total;
                amount.Visible = total;
            }
            mode.SelectedIndexChanged += (_, _) => ShowMode();
            root.Controls.Add(EditorBits.Labeled("Roll name", name));
            root.Controls.Add(EditorBits.Labeled("Test", mode));
            root.Controls.Add(EditorBits.Row(compare, amount));
            root.Controls.Add(Hint("Leave the name empty to use the latest table roll. The story writes this as roll success, roll failure, or roll total >= 15. A name with a space is quoted: roll \"Hold the fire\" success. The test is false until that roll has been entered."));
            ShowMode();
            return () =>
            {
                _row.Text = name.Text.Trim();
                if (mode.SelectedIndex == 1)
                {
                    _row.Value = "failure";
                    _row.Compare = ConditionCompare.Range;
                }
                else if (mode.SelectedIndex == 2)
                {
                    _row.Value = "total";
                    _row.Amount = (int)amount.Value;
                    _row.Compare = compare.SelectedIndex switch
                    {
                        1 => ConditionCompare.Greater,
                        2 => ConditionCompare.Equal,
                        3 => ConditionCompare.NotEqual,
                        4 => ConditionCompare.Less,
                        5 => ConditionCompare.LessOrEqual,
                        _ => ConditionCompare.GreaterOrEqual
                    };
                }
                else
                {
                    _row.Value = "success";
                    _row.Compare = ConditionCompare.Range;
                }
            };
        }

        private Action PeopleFields(FlowLayoutPanel root)
        {
            var type = EditorBits.NpcTypeCombo(includeRandom: false);
            type.Items.Insert(0, "(any)");
            if (string.IsNullOrWhiteSpace(_row.Text)) type.SelectedIndex = 0;
            else EditorBits.SelectString(type, _row.Text);
            root.Controls.Add(EditorBits.Labeled("Type", type));
            var count = CompareAmount(root, "at least", 1, 100, Math.Max(1, _row.Amount));

            var where = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            where.Items.AddRange(new object[]
            {
                "Any assignment",
                "Available",
                "Assigned to a building",
                "Assigned to a chosen building",
                "On a mission"
            });
            where.SelectedIndex = _row.Where switch
            {
                PersonWhere.Available => 1,
                PersonWhere.Assigned => 2,
                PersonWhere.Building => 3,
                PersonWhere.Mission => 4,
                _ => 0
            };
            var building = EditorBits.BuildingCombo();
            EditorBits.SelectBuilding(building, _row.Post);
            var buildingRow = EditorBits.Labeled("Building", building);
            void ShowBuilding() => buildingRow.Visible = where.SelectedIndex == 3;
            where.SelectedIndexChanged += (_, _) => ShowBuilding();
            ShowBuilding();
            root.Controls.Add(EditorBits.Labeled("Where", where));
            root.Controls.Add(buildingRow);

            var skill = EditorBits.SkillCombo();
            if (!string.IsNullOrWhiteSpace(_row.Skill)) EditorBits.SelectString(skill, _row.Skill);
            var skillLevel = Spin(1, 5, Math.Clamp(_row.SkillLevel > 0 ? _row.SkillLevel : 1, 1, 5));
            void ShowSkill() => skillLevel.Enabled = skill.SelectedIndex > 0;
            skill.SelectedIndexChanged += (_, _) => ShowSkill();
            ShowSkill();
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Skill", skill), EditorBits.Labeled("at least", skillLevel)));

            var health = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            health.Items.AddRange(new object[] { "Any health", "Well", "Sick", "Lightly injured", "Gravely injured", "Injured", "Dead" });
            health.SelectedIndex = Math.Clamp((int)_row.Health, 0, health.Items.Count - 1);
            var level = Spin(0, 20, Math.Clamp(_row.PersonLevel, 0, 20));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Health", health), EditorBits.Labeled("Level at least", level)));

            var trait = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            trait.Items.Add("(none)");
            foreach (NPCTraitType one in Enum.GetValues<NPCTraitType>())
                trait.Items.Add(one.ToString());
            EditorBits.SelectString(trait, string.IsNullOrWhiteSpace(_row.Trait) ? "(none)" : _row.Trait);
            root.Controls.Add(EditorBits.Labeled("Trait", trait));
            root.Controls.Add(Hint("Every fact on this row describes the same person. Available means free to assign. Level 0 means any character level. A skill level is a minimum, from 1 to 5."));

            return () =>
            {
                _row.Text = type.SelectedIndex <= 0 ? string.Empty : type.SelectedItem?.ToString() ?? string.Empty;
                count();
                _row.Where = where.SelectedIndex switch
                {
                    1 => PersonWhere.Available,
                    2 => PersonWhere.Assigned,
                    3 => PersonWhere.Building,
                    4 => PersonWhere.Mission,
                    _ => PersonWhere.Any
                };
                _row.Post = _row.Where == PersonWhere.Building ? EditorBits.SelectedBuilding(building) : string.Empty;
                if (_row.Where == PersonWhere.Building && _row.Post.Length == 0)
                    _row.Where = PersonWhere.Assigned;
                _row.Skill = skill.SelectedIndex <= 0 ? string.Empty : skill.SelectedItem?.ToString() ?? string.Empty;
                _row.SkillLevel = _row.Skill.Length == 0 ? 0 : (int)skillLevel.Value;
                _row.Health = (PersonHealth)Math.Max(0, health.SelectedIndex);
                _row.PersonLevel = (int)level.Value;
                string pickedTrait = trait.SelectedItem?.ToString() ?? string.Empty;
                _row.Trait = trait.SelectedIndex <= 0 || pickedTrait == "(none)" ? string.Empty : pickedTrait;
            };
        }

        private Action AddLogic(FlowLayoutPanel root)
        {
            var link = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 90 };
            link.Items.AddRange(new object[] { "and", "or", "nand", "nor", "xor" });
            link.SelectedIndex = Math.Clamp((int)_row.Link, 0, link.Items.Count - 1);
            var invert = new CheckBox { Text = "Not", AutoSize = true, Checked = _row.Invert };
            root.Controls.Add(EditorBits.Row(
                new Label { Text = "Join with the test above", AutoSize = true, Margin = new Padding(0, 6, 4, 0) },
                link,
                invert));
            root.Controls.Add(Hint("The first test in the list starts the chain, so its join is ignored. Not flips this test. Nand means not both. Nor means neither."));
            return () =>
            {
                _row.Link = (ConditionLink)Math.Max(0, link.SelectedIndex);
                _row.Invert = invert.Checked;
            };
        }

        private Action CompareAmount(FlowLayoutPanel root, string rangeLabel, int min, int max, int value)
        {
            var compare = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
            compare.Items.AddRange(new object[] { rangeLabel, "==", "!=", ">", ">=", "<", "<=" });
            compare.SelectedIndex = Math.Clamp((int)_row.Compare, 0, compare.Items.Count - 1);
            var amount = Spin(min, max, Math.Clamp(value, min, max));
            root.Controls.Add(EditorBits.Row(compare, amount));
            return () =>
            {
                _row.Compare = (ConditionCompare)Math.Max(0, compare.SelectedIndex);
                _row.Amount = (int)amount.Value;
            };
        }

        private Action Range(FlowLayoutPanel root, int max)
        {
            var compare = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
            compare.Items.AddRange(new object[] { "Between", "==", "!=", ">", ">=", "<", "<=" });
            compare.SelectedIndex = Math.Clamp((int)_row.Compare, 0, compare.Items.Count - 1);
            int seed = _row.Amount;
            if (_row.Compare == ConditionCompare.Range)
            {
                if (_row.Min >= 0) seed = _row.Min;
                else if (_row.Max >= 0) seed = _row.Max;
            }
            var amount = Spin(0, max, Math.Clamp(seed, 0, max));
            var minOn = new CheckBox { Text = "At least", AutoSize = true, Checked = _row.Min >= 0 };
            var min = Spin(0, max, Math.Max(0, _row.Min));
            var maxOn = new CheckBox { Text = "At most", AutoSize = true, Checked = _row.Max >= 0 };
            var maxBox = Spin(0, max, Math.Max(0, _row.Max));
            var single = EditorBits.Row(compare, amount);
            var span = EditorBits.Row(minOn, min, maxOn, maxBox);
            root.Controls.Add(single);
            root.Controls.Add(span);
            void ShowSpan()
            {
                bool between = compare.SelectedIndex <= 0;
                amount.Visible = !between;
                span.Visible = between;
            }
            compare.SelectedIndexChanged += (_, _) => ShowSpan();
            ShowSpan();
            root.Controls.Add(Hint("Between uses at least and at most. Uncheck both and this condition is dropped. The other signs compare against the single number."));
            return () =>
            {
                _row.Compare = (ConditionCompare)Math.Max(0, compare.SelectedIndex);
                if (_row.Compare == ConditionCompare.Range)
                {
                    _row.Min = minOn.Checked ? (int)min.Value : -1;
                    _row.Max = maxOn.Checked ? (int)maxBox.Value : -1;
                }
                else
                {
                    _row.Amount = (int)amount.Value;
                    _row.Min = -1;
                    _row.Max = -1;
                }
            };
        }

        private static NumericUpDown Spin(int min, int max, int value) => EditorBits.Spin(min, max, value);
        private static Label Hint(string text) => EditorBits.Hint(text);
    }

    internal class EffectDialog : Form
    {
        private readonly EventEffect _row;
        private readonly Stronghold? _stronghold;
        private readonly List<EventEffectGroup> _groups;
        private Action _apply;

        public EffectDialog(EventEffect row, IReadOnlyList<EventDefinition> events, string? skipEventId, Stronghold? stronghold, List<EventEffectGroup>? groups, bool alreadyThere, bool outline = false)
        {
            _row = row;
            _stronghold = stronghold;
            _groups = groups ?? new List<EventEffectGroup>();
            string when = EventEffect.IsOngoing(row.Kind) ? " — while it runs" : "";
            Text = (alreadyThere ? EventEffect.KindTitle(row.Kind) + " — already on this event" : EventEffect.KindTitle(row.Kind)) + when;
            Size = new Size(720, 560);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            var root = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                AutoScroll = true,
                WrapContents = false,
                Padding = new Padding(12)
            };
            _apply = Build(root, events, skipEventId);
            if (!outline && row.Kind != EventEffectKind.Comment)
            {
                AddConditions(root);
                if (row.Kind != EventEffectKind.TableRoll)
                    Size = new Size(720, 680);
            }
            if (row.Kind == EventEffectKind.TableRoll)
                Size = new Size(800, 640);
            if (row.Kind == EventEffectKind.Comment)
                Size = new Size(720, 280);
            if (row.Kind == EventEffectKind.Journal)
                Size = new Size(760, outline ? 460 : 720);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 44, Padding = new Padding(8) };
            var ok = new Button { Text = "OK", AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            ok.Click += (_, _) =>
            {
                _apply();
                DialogResult = DialogResult.OK;
            };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            Controls.Add(root);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void AddConditions(FlowLayoutPanel root)
        {
            _row.Conditions ??= new List<EventCondition>();
            var groupBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
            GroupPick? selected = null;
            groupBox.Items.Add(new GroupPick(string.Empty, "(none)"));
            foreach (var group in _groups)
            {
                if (group == null || string.IsNullOrWhiteSpace(group.Name)) continue;
                string label = ConditionScript.Pad(ConditionScript.Depth(_groups, group.Name)) + ConditionScript.ChoiceLabel(group);
                var pick = new GroupPick(group.Name.Trim(), label);
                groupBox.Items.Add(pick);
                if (string.Equals(pick.Name, _row.ConditionGroup?.Trim(), StringComparison.OrdinalIgnoreCase))
                    selected = pick;
            }
            groupBox.SelectedItem = selected ?? groupBox.Items[0];
            root.Controls.Add(EditorBits.Labeled("Group", groupBox));
            root.Controls.Add(EditorBits.Hint("If, else if, and else run as one chain. A branch inside another branch runs only when the outer one wins, and the outer one does not run its own effects. This effect's own tests are checked after the group."));
            var draft = _row.Conditions.Select(condition => condition.Copy()).ToList();
            var list = new ListBox { Width = 640, Height = 110, IntegralHeight = false };
            EditorBits.ShowAsScript(list);
            void Reload()
            {
                object? current = list.SelectedItem;
                list.Items.Clear();
                foreach (var condition in draft)
                    list.Items.Add(condition);
                if (current != null && list.Items.Contains(current))
                    list.SelectedItem = current;
            }
            Reload();
            root.Controls.Add(EditorBits.Hint("Joined from the top with and, or, nand, nor, or xor. An empty list adds no extra test. A random chance is rolled once, the first time it is checked."));
            root.Controls.Add(list);
            var buttons = new FlowLayoutPanel { AutoSize = true };
            var add = new Button { Text = "Add condition", AutoSize = true };
            var edit = new Button { Text = "Edit", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            var up = new Button { Text = "Up", AutoSize = true };
            var down = new Button { Text = "Down", AutoSize = true };
            add.Click += (_, _) => { if (EventRowDialogs.AddCondition(this, draft)) Reload(); };
            edit.Click += (_, _) =>
            {
                if (list.SelectedItem is not EventCondition condition) return;
                if (EventRowDialogs.EditCondition(this, condition)) Reload();
            };
            remove.Click += (_, _) =>
            {
                if (list.SelectedItem is not EventCondition condition) return;
                draft.Remove(condition);
                Reload();
            };
            up.Click += (_, _) =>
            {
                if (list.SelectedItem is not EventCondition condition) return;
                EditorBits.Move(draft, condition, -1);
                Reload();
                list.SelectedItem = condition;
            };
            down.Click += (_, _) =>
            {
                if (list.SelectedItem is not EventCondition condition) return;
                EditorBits.Move(draft, condition, 1);
                Reload();
                list.SelectedItem = condition;
            };
            buttons.Controls.Add(add);
            buttons.Controls.Add(edit);
            buttons.Controls.Add(remove);
            buttons.Controls.Add(up);
            buttons.Controls.Add(down);
            root.Controls.Add(buttons);
            var applyEffect = _apply;
            _apply = () =>
            {
                applyEffect();
                _row.Conditions = draft;
                _row.ConditionGroup = groupBox.SelectedItem is GroupPick pick ? pick.Name : string.Empty;
            };
        }

        private Action Build(FlowLayoutPanel root, IReadOnlyList<EventDefinition> events, string? skipEventId)
        {
            switch (_row.Kind)
            {
                case EventEffectKind.Heal:
                    return Heal(root);
                case EventEffectKind.Morale:
                case EventEffectKind.Reputation:
                case EventEffectKind.WeeklyMorale:
                    var amount = EditorBits.Spin(-100, 100, _row.Amount);
                    root.Controls.Add(EditorBits.Labeled("Amount", amount));
                    return () => _row.Amount = (int)amount.Value;
                case EventEffectKind.Perception:
                    var perception = EditorBits.Spin(-20, 20, _row.Amount);
                    root.Controls.Add(EditorBits.Labeled("Amount", perception));
                    root.Controls.Add(EditorBits.Hint("The watch uses this until the event ends. On Effects it covers the first week too. A line on Ongoing replaces it from that week on."));
                    return () => _row.Amount = (int)perception.Value;
                case EventEffectKind.WeeklyResource:
                    var weeklyResource = EditorBits.EnumCombo<ResourceType>();
                    weeklyResource.SelectedItem = _row.Resource;
                    var weeklyDelta = EditorBits.Spin(-999, 999, _row.Amount);
                    root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Resource", weeklyResource), EditorBits.Labeled("Amount", weeklyDelta)));
                    root.Controls.Add(EditorBits.Hint("Negative takes from the stores. Positive gives. Zero is dropped. This lasts for the weeks on the Story tab."));
                    return () =>
                    {
                        if (weeklyResource.SelectedItem is ResourceType weeklyType) _row.Resource = weeklyType;
                        _row.Amount = (int)weeklyDelta.Value;
                    };
                case EventEffectKind.Resource:
                    var resource = EditorBits.EnumCombo<ResourceType>();
                    resource.SelectedItem = _row.Resource;
                    var delta = EditorBits.Spin(-999, 999, _row.Amount);
                    var randomResource = new CheckBox { Text = "Random amount", AutoSize = true, Checked = _row.RandomAmount };
                    var resourceMin = EditorBits.Spin(-999, 999, _row.Min);
                    var resourceMax = EditorBits.Spin(-999, 999, _row.Max);
                    root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Resource", resource), EditorBits.Labeled("Amount", delta)));
                    root.Controls.Add(randomResource);
                    root.Controls.Add(EditorBits.Row(EditorBits.Labeled("From", resourceMin), EditorBits.Labeled("To", resourceMax)));
                    root.Controls.Add(EditorBits.Hint("Negative takes from the stores. Positive gives. Random uses From and To instead of Amount, and a loss still happens when the stores are short."));
                    return () =>
                    {
                        if (resource.SelectedItem is ResourceType type) _row.Resource = type;
                        _row.RandomAmount = randomResource.Checked;
                        _row.Amount = (int)delta.Value;
                        _row.Min = (int)resourceMin.Value;
                        _row.Max = (int)resourceMax.Value;
                    };
                case EventEffectKind.Damage:
                    return Damage(root);
                case EventEffectKind.Casualties:
                    return People(root);
                case EventEffectKind.Offer:
                    return Offer(root);
                case EventEffectKind.OpenRoute:
                    return Route(root);
                case EventEffectKind.WaivePlace:
                    root.Controls.Add(EditorBits.Hint("The settlement named by this event can be traded with even though reputation is still too low."));
                    return () => { };
                case EventEffectKind.OpenNamedPlace:
                    var namedFee = EditorBits.Spin(0, 9999, _row.Extra);
                    root.Controls.Add(EditorBits.Labeled("Gold fee", namedFee));
                    root.Controls.Add(EditorBits.Hint("Opens a route to the place named in the story. The hold must be able to pay the fee."));
                    return () => _row.Extra = (int)namedFee.Value;
                case EventEffectKind.Arrivals:
                    return Arrivals(root, events, skipEventId);
                case EventEffectKind.Progress:
                    var progressValue = EditorBits.Spin(0, 20, _row.Amount);
                    root.Controls.Add(EditorBits.Labeled("Set progress to", progressValue));
                    root.Controls.Add(EditorBits.Hint("Use this on a choice that leaves the decision waiting. The story then shows the matching [n] text."));
                    return () => _row.Amount = (int)progressValue.Value;
                case EventEffectKind.AddTag:
                case EventEffectKind.RemoveTag:
                    var tag = new TextBox { Width = 240, Text = _row.Text };
                    root.Controls.Add(EditorBits.Labeled("Mark", tag));
                    root.Controls.Add(EditorBits.Hint("The journal mentions a mark only when it is newly added or actually removed."));
                    return () => _row.Text = tag.Text;
                case EventEffectKind.Sickness:
                    var first = EditorBits.Spin(1, 50, Math.Max(1, _row.Extra));
                    root.Controls.Add(EditorBits.Labeled("People who fall ill", first));
                    root.Controls.Add(EditorBits.Hint("This many people fall ill when this line runs. Heroes are spared. Put another line on Ongoing for the weeks after the first."));
                    return () => _row.Extra = (int)first.Value;
                case EventEffectKind.Discovery:
                    var found = EditorBits.Spin(0, 100, _row.Chance);
                    var caught = EditorBits.Spin(0, 100, _row.Chance2);
                    var morale = EditorBits.Spin(-100, 100, _row.Extra);
                    var rep = EditorBits.Spin(-100, 100, _row.Extra2);
                    root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Discovered %", found), EditorBits.Labeled("Culprit caught %", caught)));
                    root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Morale if discovered", morale), EditorBits.Labeled("Reputation if discovered", rep)));
                    root.Controls.Add(EditorBits.Hint("The story is what people see first. The link to an earlier event is written only if this roll succeeds."));
                    return () =>
                    {
                        _row.Chance = (int)found.Value;
                        _row.Chance2 = (int)caught.Value;
                        _row.Extra = (int)morale.Value;
                        _row.Extra2 = (int)rep.Value;
                    };
                case EventEffectKind.FollowUp:
                    return Follow(root, events, skipEventId);
                case EventEffectKind.TableRoll:
                    return TableRollEditor.Build(this, root, _row, events, skipEventId, _stronghold);
                case EventEffectKind.Journal:
                    var journal = new RichTextBox
                    {
                        Width = 680,
                        Height = 220,
                        DetectUrls = false,
                        WordWrap = true,
                        ScrollBars = RichTextBoxScrollBars.Vertical,
                        Text = _row.Text ?? string.Empty
                    };
                    journal.TextChanged += (_, _) => StoryColor.Apply(journal);
                    journal.HandleCreated += (_, _) => StoryColor.Apply(journal);
                    var journalButtons = new FlowLayoutPanel { AutoSize = true };
                    var journalIndex = new Button { Text = "Index", AutoSize = true };
                    var journalConditions = new Button { Text = "Conditions", AutoSize = true };
                    journalIndex.Click += (_, _) => new EventTagIndexDialog(journal).ShowDialog(this);
                    journalConditions.Click += (_, _) => InsertStoryConditions(journal);
                    journalButtons.Controls.Add(journalIndex);
                    journalButtons.Controls.Add(journalConditions);
                    root.Controls.Add(journalButtons);
                    root.Controls.Add(journal);
                    root.Controls.Add(EditorBits.Hint("Written into the journal when this line runs. Tags and [if] work the same as in the story. The players see it."));
                    return () => _row.Text = (journal.Text ?? string.Empty).Trim();
                case EventEffectKind.Comment:
                    var comment = new TextBox
                    {
                        Width = 640,
                        Height = 96,
                        Multiline = true,
                        ScrollBars = ScrollBars.Vertical,
                        Text = _row.Text
                    };
                    root.Controls.Add(comment);
                    root.Controls.Add(EditorBits.Hint("A note for you. The players never see it, and it changes nothing."));
                    return () =>
                    {
                        string written = comment.Text.Trim();
                        if (written.StartsWith("//"))
                            written = written.Substring(2).Trim();
                        _row.Text = written;
                    };
                default:
                    return () => { };
            }
        }

        private void InsertStoryConditions(TextBoxBase box)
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

        private Action Heal(FlowLayoutPanel root)
        {
            var count = EditorBits.Spin(1, 20, Math.Max(1, _row.Amount));
            var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
            var picks = new List<ComboBox>();
            var saved = (_row.Targets ?? new List<string>()).ToList();
            bool building = false;

            void Rebuild()
            {
                if (building) return;
                building = true;
                var chosen = picks.Select(box => (box.SelectedItem as HealPick)?.Id ?? string.Empty).ToList();
                if (chosen.Count == 0)
                    chosen = saved.ToList();
                int n = (int)count.Value;
                while (chosen.Count < n)
                    chosen.Add(string.Empty);
                picks.Clear();
                table.Controls.Clear();
                table.RowStyles.Clear();
                table.RowCount = n;
                for (int i = 0; i < n; i++)
                {
                    table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 340 };
                    combo.Items.Add(new HealPick(string.Empty, "Random"));
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var npc in EventService.HealCandidates(_stronghold))
                    {
                        combo.Items.Add(new HealPick(npc.Id, EventService.HealCandidateLabel(npc)));
                        seen.Add(npc.Id);
                    }
                    if (!string.IsNullOrEmpty(chosen[i]) && !seen.Contains(chosen[i]))
                    {
                        var previous = _stronghold?.NPCs?.FirstOrDefault(n => n.Id == chosen[i]);
                        string label = previous == null ? "Chosen person (absent)" : EventService.HealCandidateLabel(previous);
                        combo.Items.Add(new HealPick(chosen[i], label));
                    }
                    SelectHeal(combo, chosen[i]);
                    picks.Add(combo);
                    table.Controls.Add(new Label { Text = (i + 1).ToString(), AutoSize = true, Margin = new Padding(0, 6, 0, 0) }, 0, i);
                    table.Controls.Add(combo, 1, i);
                }
                building = false;
            }

            count.ValueChanged += (_, _) => Rebuild();
            root.Controls.Add(EditorBits.Labeled("People", count));
            root.Controls.Add(table);
            root.Controls.Add(EditorBits.Hint("Each row is one person. Random is drawn from people who are here and lightly or gravely injured, or a hero who is short of hit points. Someone away from the hold is not on the list. A named person who no longer needs healing is left alone."));
            Rebuild();
            return () =>
            {
                _row.Amount = (int)count.Value;
                _row.Targets = picks.Select(box => (box.SelectedItem as HealPick)?.Id ?? string.Empty).ToList();
            };
        }

        private static void SelectHeal(ComboBox box, string id)
        {
            for (int i = 0; i < box.Items.Count; i++)
            {
                if (box.Items[i] is HealPick pick && pick.Id == (id ?? string.Empty))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
            box.SelectedIndex = 0;
        }

        private sealed class HealPick
        {
            public string Id { get; }
            private readonly string _label;
            public HealPick(string id, string label) { Id = id; _label = label; }
            public override string ToString() => _label;
        }

        private Action Damage(FlowLayoutPanel root)
        {
            var random = new CheckBox { Text = "Random damage", AutoSize = true, Checked = _row.RandomAmount };
            var min = EditorBits.Spin(0, 100, _row.Min);
            var max = EditorBits.Spin(0, 100, _row.Max);
            var amount = EditorBits.Spin(0, 100, _row.Amount);
            var randomCount = new CheckBox { Text = "Random number of buildings", AutoSize = true, Checked = _row.RandomCount };
            var countMin = EditorBits.Spin(0, 10, _row.CountMin);
            var countMax = EditorBits.Spin(0, 10, _row.CountMax);
            var count = EditorBits.Spin(1, 10, Math.Max(1, _row.Count));
            var target = EditorBits.BuildingCombo();
            EditorBits.SelectBuilding(target, _row.Text);
            void Mode()
            {
                amount.Enabled = !random.Checked;
                min.Enabled = max.Enabled = random.Checked;
                count.Enabled = !randomCount.Checked;
                countMin.Enabled = countMax.Enabled = randomCount.Checked;
            }
            random.CheckedChanged += (_, _) => Mode();
            randomCount.CheckedChanged += (_, _) => Mode();
            Mode();
            root.Controls.Add(EditorBits.Row(random, EditorBits.Labeled("Min %", min), EditorBits.Labeled("Max %", max)));
            root.Controls.Add(EditorBits.Row(randomCount, EditorBits.Labeled("At least", countMin), EditorBits.Labeled("At most", countMax)));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Damage", amount), EditorBits.Labeled("Buildings", count), EditorBits.Labeled("Target", target)));
            root.Controls.Add(EditorBits.Hint("100 drops a healthy building to nothing. A random count of zero means no building is hit this time. Leave the target on none to pick any standing building."));
            return () =>
            {
                _row.RandomAmount = random.Checked;
                _row.Min = (int)min.Value;
                _row.Max = (int)max.Value;
                _row.Amount = (int)amount.Value;
                _row.RandomCount = randomCount.Checked;
                _row.CountMin = (int)countMin.Value;
                _row.CountMax = (int)countMax.Value;
                _row.Count = (int)count.Value;
                _row.Text = EditorBits.SelectedBuilding(target);
            };
        }

        private Action People(FlowLayoutPanel root)
        {
            var spec = _row.Casualties ?? new CasualtySpec();
            var random = new CheckBox { Text = "Random number of people", AutoSize = true, Checked = spec.RandomCount };
            var countMin = EditorBits.Spin(0, 20, spec.CountMin);
            var countMax = EditorBits.Spin(0, 20, spec.CountMax);
            var count = EditorBits.Spin(0, 20, spec.Count);
            var pool = EditorBits.EnumCombo<CasualtyPool>();
            pool.SelectedItem = spec.Pool;
            var only = new CheckBox { Text = "Only people in the buildings that were hit", AutoSize = true, Checked = spec.OnlyFromDamagedBuildings };
            var death = EditorBits.Spin(0, 100, spec.DeathChance);
            var grave = EditorBits.Spin(0, 100, spec.GraveChance);
            var light = EditorBits.Spin(0, 100, spec.LightChance);
            var sick = EditorBits.Spin(0, 100, spec.SickChance);
            void Mode()
            {
                count.Enabled = !random.Checked;
                countMin.Enabled = countMax.Enabled = random.Checked;
            }
            random.CheckedChanged += (_, _) => Mode();
            Mode();
            root.Controls.Add(EditorBits.Row(random, EditorBits.Labeled("At least", countMin), EditorBits.Labeled("At most", countMax)));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("People hurt", count), EditorBits.Labeled("Who", pool), only));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Death %", death), EditorBits.Labeled("Grave %", grave), EditorBits.Labeled("Light %", light), EditorBits.Labeled("Sick %", sick)));
            root.Controls.Add(EditorBits.Hint("Each chosen person is rolled once: death, then a grave injury, then a light injury, then sickness. Heroes are spared. Zero people means nobody this time."));
            return () =>
            {
                _row.Casualties = new CasualtySpec
                {
                    RandomCount = random.Checked,
                    CountMin = (int)countMin.Value,
                    CountMax = (int)countMax.Value,
                    Count = (int)count.Value,
                    Pool = pool.SelectedItem is CasualtyPool who ? who : CasualtyPool.Anyone,
                    OnlyFromDamagedBuildings = only.Checked,
                    DeathChance = (int)death.Value,
                    GraveChance = (int)grave.Value,
                    LightChance = (int)light.Value,
                    SickChance = (int)sick.Value
                };
            };
        }

        private Action Offer(FlowLayoutPanel root)
        {
            var offer = _row.Offer ?? new GoodsOffer();
            var good = EditorBits.EnumCombo<ResourceType>();
            good.SelectedItem = offer.ResourceType;
            var qty = EditorBits.Spin(1, 999, Math.Max(1, offer.Amount));
            var gold = EditorBits.Spin(1, 9999, Math.Max(1, offer.GoldCost));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Goods", good), EditorBits.Labeled("Amount", qty), EditorBits.Labeled("Gold cost", gold)));
            return () =>
            {
                _row.Offer = new GoodsOffer
                {
                    ResourceType = good.SelectedItem is ResourceType type ? type : ResourceType.Food,
                    Amount = (int)qty.Value,
                    GoldCost = (int)gold.Value
                };
            };
        }

        private Action Route(FlowLayoutPanel root)
        {
            var route = EditorBits.DestinationCombo();
            EditorBits.SelectDestination(route, string.IsNullOrEmpty(_row.Text) ? "*" : _row.Text);
            var fee = EditorBits.Spin(0, 9999, _row.Extra);
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Destination", route), EditorBits.Labeled("Fee", fee)));
            return () =>
            {
                _row.Text = (route.SelectedItem as EditorBits.DestItem)?.Id ?? string.Empty;
                _row.Extra = (int)fee.Value;
            };
        }

        private Action Follow(FlowLayoutPanel root, IReadOnlyList<EventDefinition> events, string? skipEventId)
        {
            var pick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
            pick.Items.Add(new EditorBits.DestItem("", "(choose)"));
            foreach (var ev in events)
            {
                if (ev.Id == skipEventId) continue;
                pick.Items.Add(new EditorBits.DestItem(ev.Id, string.IsNullOrWhiteSpace(ev.Name) ? ev.Id : ev.Name));
            }
            EditorBits.SelectDestination(pick, _row.Text);
            var chance = EditorBits.Spin(1, 100, Math.Max(1, _row.Chance));
            var group = new TextBox { Width = 140, Text = _row.Group };
            var name = new CheckBox { Text = "Name someone who joined", AutoSize = true, Checked = _row.Flag };
            var link = new TextBox { Width = 360, Text = _row.LinkText };
            root.Controls.Add(EditorBits.Labeled("Later event", pick));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Chance %", chance), EditorBits.Labeled("Group", group)));
            root.Controls.Add(name);
            root.Controls.Add(EditorBits.Labeled("Link, if it is discovered", link));
            root.Controls.Add(EditorBits.Hint("An empty group rolls on its own. The same group is one roll: the chances add, and only one of those events starts. The link is written only if that later event is discovered."));
            return () =>
            {
                _row.Text = (pick.SelectedItem as EditorBits.DestItem)?.Id ?? string.Empty;
                _row.Chance = (int)chance.Value;
                _row.Group = group.Text;
                _row.Flag = name.Checked;
                _row.LinkText = link.Text;
            };
        }

        private Action Arrivals(FlowLayoutPanel root, IReadOnlyList<EventDefinition> events, string? skipEventId)
        {
            var spec = _row.Arrivals ?? new ArrivalSpec();
            var min = EditorBits.Spin(0, 20, spec.MinCount);
            var max = EditorBits.Spin(0, 20, spec.MaxCount);
            var trained = EditorBits.Spin(0, 100, spec.TrainedChancePercent);
            var bump = EditorBits.Spin(0, 100, spec.SkillBumpChancePercent);
            var type = EditorBits.NpcTypeCombo(includeRandom: true);
            EditorBits.SelectString(type, string.IsNullOrEmpty(spec.FixedType) ? "(random)" : spec.FixedType);
            var title = new TextBox { Width = 140, Text = spec.Title };
            var levelMin = EditorBits.Spin(1, 20, spec.LevelMin);
            var levelMax = EditorBits.Spin(1, 20, spec.LevelMax);
            var skill = EditorBits.SkillCombo();
            EditorBits.SelectString(skill, string.IsNullOrEmpty(spec.SkillName) ? "(none)" : spec.SkillName);
            var skillLevel = EditorBits.Spin(0, 5, spec.SkillLevel);
            var hero = EditorBits.Spin(0, 100, spec.HeroChancePercent);
            var injury = EditorBits.Spin(0, 100, spec.LightInjuryChancePercent);
            var caster = EditorBits.Spin(0, 100, spec.SpellcasterChancePercent);
            var spell = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
            spell.Items.AddRange(new object[] { "(none)", "Arcana", "Faith" });
            EditorBits.SelectString(spell, string.IsNullOrEmpty(spec.SpellSkill) ? "(none)" : spec.SpellSkill);
            var casterLevel = EditorBits.Spin(0, 20, spec.CasterLevel);
            var leave = EditorBits.Spin(0, 100, spec.LeaveIfNotCasterChancePercent);
            var leaveEvent = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
            leaveEvent.Items.Add(new EditorBits.DestItem("", "(none)"));
            foreach (var ev in events)
            {
                if (ev.Id == skipEventId) continue;
                leaveEvent.Items.Add(new EditorBits.DestItem(ev.Id, string.IsNullOrWhiteSpace(ev.Name) ? ev.Id : ev.Name));
            }
            EditorBits.SelectDestination(leaveEvent, spec.LeaveEventId);
            var leaveLink = new TextBox { Width = 280, Text = spec.LeaveLinkText };
            var leaderOn = new CheckBox { Text = "One of them is a leader", AutoSize = true, Checked = spec.Leader != null };
            var leader = spec.Leader ?? new ArrivalSpec { FixedType = NPCType.Militia.ToString(), LevelMin = 3, LevelMax = 3 };
            var leaderType = EditorBits.NpcTypeCombo(includeRandom: false);
            EditorBits.SelectString(leaderType, string.IsNullOrEmpty(leader.FixedType) ? NPCType.Militia.ToString() : leader.FixedType);
            var leaderTitle = new TextBox { Width = 120, Text = leader.Title };
            var leaderLevel = EditorBits.Spin(1, 20, leader.LevelMin);
            var leaderSkill = EditorBits.SkillCombo();
            EditorBits.SelectString(leaderSkill, string.IsNullOrEmpty(leader.SkillName) ? "(none)" : leader.SkillName);
            var leaderSkillLevel = EditorBits.Spin(0, 5, leader.SkillLevel);
            var leaderHero = EditorBits.Spin(0, 100, leader.HeroChancePercent);
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("At least", min), EditorBits.Labeled("At most", max), EditorBits.Labeled("Trained %", trained), EditorBits.Labeled("Better skill %", bump)));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Type", type), EditorBits.Labeled("Title", title), EditorBits.Labeled("Level", levelMin), EditorBits.Labeled("to", levelMax)));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Skill", skill), EditorBits.Labeled("Skill level", skillLevel), EditorBits.Labeled("Hero %", hero), EditorBits.Labeled("One lightly injured %", injury)));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Spellcaster %", caster), EditorBits.Labeled("School", spell), EditorBits.Labeled("Caster level", casterLevel)));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("If not a caster, leave %", leave), EditorBits.Labeled("And start", leaveEvent)));
            root.Controls.Add(EditorBits.Labeled("Link, if that event is discovered", leaveLink));
            root.Controls.Add(leaderOn);
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Leader", leaderType), EditorBits.Labeled("Title", leaderTitle), EditorBits.Labeled("Level", leaderLevel)));
            root.Controls.Add(EditorBits.Row(EditorBits.Labeled("Skill", leaderSkill), EditorBits.Labeled("Level", leaderSkillLevel), EditorBits.Labeled("Hero %", leaderHero)));
            root.Controls.Add(EditorBits.Hint("An empty type rolls mostly peasants. The leader counts toward the group. Trained % and the better-skill % apply only when the type is left random."));
            return () =>
            {
                var next = new ArrivalSpec
                {
                    MinCount = (int)min.Value,
                    MaxCount = (int)max.Value,
                    TrainedChancePercent = (int)trained.Value,
                    SkillBumpChancePercent = (int)bump.Value,
                    FixedType = type.SelectedIndex <= 0 ? string.Empty : type.SelectedItem?.ToString() ?? string.Empty,
                    Title = title.Text,
                    LevelMin = (int)levelMin.Value,
                    LevelMax = (int)levelMax.Value,
                    SkillName = skill.SelectedIndex <= 0 ? string.Empty : skill.SelectedItem?.ToString() ?? string.Empty,
                    SkillLevel = (int)skillLevel.Value,
                    HeroChancePercent = (int)hero.Value,
                    LightInjuryChancePercent = (int)injury.Value,
                    SpellcasterChancePercent = (int)caster.Value,
                    SpellSkill = spell.SelectedIndex <= 0 ? string.Empty : spell.SelectedItem?.ToString() ?? string.Empty,
                    CasterLevel = (int)casterLevel.Value,
                    LeaveIfNotCasterChancePercent = (int)leave.Value,
                    LeaveEventId = (leaveEvent.SelectedItem as EditorBits.DestItem)?.Id ?? string.Empty,
                    LeaveLinkText = leaveLink.Text
                };
                if (leaderOn.Checked)
                {
                    next.Leader = new ArrivalSpec
                    {
                        FixedType = leaderType.SelectedItem?.ToString() ?? NPCType.Militia.ToString(),
                        Title = leaderTitle.Text,
                        LevelMin = (int)leaderLevel.Value,
                        LevelMax = (int)leaderLevel.Value,
                        SkillName = leaderSkill.SelectedIndex <= 0 ? string.Empty : leaderSkill.SelectedItem?.ToString() ?? string.Empty,
                        SkillLevel = (int)leaderSkillLevel.Value,
                        HeroChancePercent = (int)leaderHero.Value
                    };
                }
                _row.Arrivals = next;
            };
        }

        private sealed class GroupPick
        {
            public string Name { get; }
            private readonly string _label;
            public GroupPick(string name, string label)
            {
                Name = name;
                _label = label;
            }
            public override string ToString() => _label;
        }
    }

    internal static class EditorBits
    {
        public static NumericUpDown Spin(int min, int max, int value) => new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            Width = 64
        };

        public static void PaintProgram(ListBox list)
        {
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = 18;
            list.DrawItem += (_, e) =>
            {
                if (e.Index < 0 || e.Index >= list.Items.Count) return;
                bool comment = list.Items[e.Index] is ScriptLine line && line.Effect?.Kind == EventEffectKind.Comment;
                bool splits = list.Items[e.Index] is ScriptLine gap && gap.Splits;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                if (splits && !selected)
                    e.Graphics.FillRectangle(Brushes.Khaki, e.Bounds);
                else
                    e.DrawBackground();
                string text = list.Items[e.Index]?.ToString() ?? string.Empty;
                var color = selected ? SystemColors.HighlightText : comment ? Color.DimGray : SystemColors.ControlText;
                TextRenderer.DrawText(e.Graphics, text, e.Font, e.Bounds, color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
        }

        public static void ShowAsScript(ListBox list)
        {
            list.Font = new Font("Consolas", 9f);
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = 18;
            list.HorizontalScrollbar = true;
            list.HorizontalExtent = 1400;
            list.DrawItem += (_, e) =>
            {
                if (e.Index < 0 || e.Index >= list.Items.Count) return;
                e.DrawBackground();
                string text = list.Items[e.Index] is EventCondition row
                    ? ConditionScript.Line(row, e.Index == 0)
                    : list.Items[e.Index]?.ToString() ?? string.Empty;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                var color = selected ? SystemColors.HighlightText : SystemColors.ControlText;
                TextRenderer.DrawText(e.Graphics, text, e.Font, e.Bounds, color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                e.DrawFocusRectangle();
            };
        }

        public static void Move<T>(List<T> rows, T row, int delta) where T : class
        {
            int index = rows.IndexOf(row);
            int next = index + delta;
            if (index < 0 || next < 0 || next >= rows.Count) return;
            rows.RemoveAt(index);
            rows.Insert(next, row);
        }

        public static Label Hint(string text) => new Label
        {
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = Color.DimGray,
            Text = text
        };

        public static Control Labeled(string caption, Control input)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 12, 4) };
            row.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            row.Controls.Add(input);
            return row;
        }

        public static FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(680, 0) };
            row.Controls.AddRange(controls);
            return row;
        }

        public static ComboBox EnumCombo<T>() where T : struct, Enum
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            foreach (T value in Enum.GetValues<T>())
                box.Items.Add(value);
            box.SelectedIndex = 0;
            return box;
        }

        public static ComboBox BuildingCombo()
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
            box.Items.Add("(none)");
            foreach (var type in BuildingTypeService.GetInstance().GetAvailableBuildingTypes().OrderBy(t => t))
                box.Items.Add(type);
            box.SelectedIndex = 0;
            return box;
        }

        public static string SelectedBuilding(ComboBox box) =>
            box.SelectedIndex <= 0 ? string.Empty : box.SelectedItem?.ToString() ?? string.Empty;

        public static void SelectBuilding(ComboBox box, string? typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName))
            {
                box.SelectedIndex = 0;
                return;
            }
            for (int i = 1; i < box.Items.Count; i++)
            {
                if (string.Equals(box.Items[i]?.ToString(), typeName, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
            box.Items.Add(typeName);
            box.SelectedIndex = box.Items.Count - 1;
        }

        public static ComboBox NpcTypeCombo(bool includeRandom)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
            if (includeRandom) box.Items.Add("(random)");
            foreach (NPCType type in Enum.GetValues<NPCType>())
                box.Items.Add(type.ToString());
            box.SelectedIndex = 0;
            return box;
        }

        public static ComboBox SkillCombo()
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
            box.Items.Add("(none)");
            foreach (string name in Enum.GetNames(typeof(BasicSkill)))
                box.Items.Add(name);
            foreach (string name in Enum.GetNames(typeof(AdvancedSkill)))
                box.Items.Add(name);
            box.SelectedIndex = 0;
            return box;
        }

        public static void SelectString(ComboBox box, string text)
        {
            for (int i = 0; i < box.Items.Count; i++)
            {
                if (string.Equals(box.Items[i]?.ToString(), text, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
            box.SelectedIndex = 0;
        }

        public static ComboBox DestinationCombo()
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
            box.Items.Add(new DestItem("", "(no route)"));
            box.Items.Add(new DestItem("*", "A settlement you do not trade with yet"));
            foreach (var dest in TradeDestinationService.GetInstance().GetDestinations())
                box.Items.Add(new DestItem(dest.Id, dest.Name));
            box.SelectedIndex = 0;
            return box;
        }

        public static void SelectDestination(ComboBox box, string? id)
        {
            for (int i = 0; i < box.Items.Count; i++)
            {
                if (box.Items[i] is DestItem item && item.Id == (id ?? string.Empty))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
            box.SelectedIndex = 0;
        }

        internal sealed class DestItem
        {
            public string Id { get; }
            public string Name { get; }
            public DestItem(string id, string name) { Id = id; Name = name; }
            public override string ToString() => Name;
        }
    }

    internal sealed class ProgressRuleDialog : Form
    {
        private readonly EventProgressRule _rule;
        private readonly NumericUpDown _progress;
        private readonly ListBox _conditions;

        public ProgressRuleDialog(EventProgressRule rule)
        {
            _rule = rule;
            _rule.Conditions ??= new System.Collections.Generic.List<EventCondition>();
            Text = "Progress rule";
            Size = new Size(520, 420);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(8) };
            _progress = new NumericUpDown { Minimum = 0, Maximum = 20, Width = 60, Value = Math.Clamp(rule.Progress, 0, 20) };
            root.Controls.Add(EditorBits.Labeled("Progress becomes", _progress));
            root.Controls.Add(EditorBits.Hint("Checked when the decision is opened, and again when Next Turn must settle it. An empty list always matches. Join the tests with and, or, nand, nor, or xor. Later rules win."));
            _conditions = new ListBox { Width = 460, Height = 180, IntegralHeight = false };
            EditorBits.ShowAsScript(_conditions);
            _conditions.DoubleClick += (_, _) => EditSelected();
            Reload();
            root.Controls.Add(_conditions);
            var buttons = new FlowLayoutPanel { AutoSize = true };
            var add = new Button { Text = "Add condition", AutoSize = true };
            var edit = new Button { Text = "Edit", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            add.Click += (_, _) => { if (EventRowDialogs.AddCondition(this, _rule.Conditions)) Reload(); };
            edit.Click += (_, _) => EditSelected();
            remove.Click += (_, _) =>
            {
                if (_conditions.SelectedItem is EventCondition row)
                {
                    _rule.Conditions.Remove(row);
                    Reload();
                }
            };
            var up = new Button { Text = "Up", AutoSize = true };
            var down = new Button { Text = "Down", AutoSize = true };
            up.Click += (_, _) =>
            {
                if (_conditions.SelectedItem is not EventCondition row) return;
                EditorBits.Move(_rule.Conditions, row, -1);
                Reload();
                _conditions.SelectedItem = row;
            };
            down.Click += (_, _) =>
            {
                if (_conditions.SelectedItem is not EventCondition row) return;
                EditorBits.Move(_rule.Conditions, row, 1);
                Reload();
                _conditions.SelectedItem = row;
            };
            buttons.Controls.Add(add);
            buttons.Controls.Add(edit);
            buttons.Controls.Add(remove);
            buttons.Controls.Add(up);
            buttons.Controls.Add(down);
            root.Controls.Add(buttons);
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            var closeRow = new FlowLayoutPanel { AutoSize = true };
            closeRow.Controls.Add(ok);
            closeRow.Controls.Add(cancel);
            root.Controls.Add(closeRow);
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);
            ok.Click += (_, _) => _rule.Progress = (int)_progress.Value;
        }

        private void EditSelected()
        {
            if (_conditions.SelectedItem is not EventCondition row) return;
            if (EventRowDialogs.EditCondition(this, row)) Reload();
        }

        private void Reload()
        {
            _rule.Conditions.RemoveAll(row => row.Kind == EventConditionKind.Progress);
            _conditions.Items.Clear();
            foreach (var row in _rule.Conditions)
                _conditions.Items.Add(row);
        }
    }

    internal sealed class EffectGroupsDialog : Form
    {
        private readonly List<EventEffectGroup> _groups;
        private readonly List<EventEffect> _effects;
        private readonly Dictionary<EventEffectGroup, string> _origin;
        private readonly ListBox _list;
        private readonly TextBox _preview;

        public EffectGroupsDialog(List<EventEffectGroup> groups, List<EventEffect> effects)
        {
            _groups = groups;
            _effects = effects;
            _origin = groups.ToDictionary(group => group, group => group.Name);
            Text = "Effect groups";
            Size = new Size(680, 640);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(8) };
            root.Controls.Add(EditorBits.Hint("If, else if, and else are one chain: the first branch that matches runs, and else ends that chain. Indent puts the selected branch inside the branch above it, and that outer branch only chooses which inner chain runs. Out brings it back up. A shared group is checked on its own. Up and Down move a branch among the ones at its level."));
            _list = new ListBox { Width = 620, Height = 180, IntegralHeight = false, Font = new Font("Consolas", 9f) };
            _list.FormattingEnabled = true;
            _list.Format += (_, args) =>
            {
                if (args.ListItem is not EventEffectGroup item) return;
                args.Value = ConditionScript.Pad(ConditionScript.Depth(_groups, item.Name)) + ConditionScript.OneLine(item);
            };
            _list.DoubleClick += (_, _) => EditSelected();
            root.Controls.Add(_list);
            root.Controls.Add(new Label { Text = "How it reads", AutoSize = true });
            _preview = new TextBox
            {
                Width = 620,
                Height = 200,
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                Font = new Font("Consolas", 9f)
            };
            root.Controls.Add(_preview);
            Reload();
            var buttons = new FlowLayoutPanel { AutoSize = true };
            var add = new Button { Text = "Add group", AutoSize = true };
            var inside = new Button { Text = "Add inside", AutoSize = true };
            var edit = new Button { Text = "Edit", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            var indent = new Button { Text = "Indent", AutoSize = true };
            var outdent = new Button { Text = "Out", AutoSize = true };
            var up = new Button { Text = "Up", AutoSize = true };
            var down = new Button { Text = "Down", AutoSize = true };
            add.Click += (_, _) => AddGroup(inside: false);
            inside.Click += (_, _) => AddGroup(inside: true);
            edit.Click += (_, _) => EditSelected();
            remove.Click += (_, _) => RemoveSelected();
            indent.Click += (_, _) => Indent();
            outdent.Click += (_, _) => Outdent();
            up.Click += (_, _) => Move(-1);
            down.Click += (_, _) => Move(1);
            buttons.Controls.Add(add);
            buttons.Controls.Add(inside);
            buttons.Controls.Add(edit);
            buttons.Controls.Add(remove);
            buttons.Controls.Add(indent);
            buttons.Controls.Add(outdent);
            buttons.Controls.Add(up);
            buttons.Controls.Add(down);
            root.Controls.Add(buttons);
            var closeRow = new FlowLayoutPanel { AutoSize = true };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            closeRow.Controls.Add(ok);
            closeRow.Controls.Add(cancel);
            root.Controls.Add(closeRow);
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);
        }

        private void AddGroup(bool inside)
        {
            var selected = _list.SelectedItem as EventEffectGroup;
            if (inside && selected == null) return;
            var group = new EventEffectGroup { Name = NextName() };
            if (inside)
            {
                group.Parent = selected!.Name.Trim();
                group.Clause = HasChildren(selected) ? GroupClause.ElseIf : GroupClause.If;
            }
            else if (selected != null)
                group.Parent = string.IsNullOrWhiteSpace(selected.Parent) ? null : selected.Parent.Trim();
            int at = selected == null ? _groups.Count : _groups.IndexOf(Subtree(selected)[^1]) + 1;
            _groups.Insert(at, group);
            if (!EventRowDialogs.EditGroup(this, group, _groups, null))
            {
                _groups.Remove(group);
                return;
            }
            _origin[group] = group.Name;
            Reload();
            _list.SelectedItem = group;
        }

        private void RemoveSelected()
        {
            if (_list.SelectedItem is not EventEffectGroup group) return;
            string fallback = group.Parent?.Trim() ?? string.Empty;
            foreach (var child in _groups)
            {
                if (child == null || ReferenceEquals(child, group)) continue;
                if (string.Equals(child.Parent?.Trim(), group.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                    child.Parent = fallback.Length == 0 ? null : fallback;
            }
            _groups.Remove(group);
            Reload();
        }

        private void Indent()
        {
            if (_list.SelectedItem is not EventEffectGroup group) return;
            var siblings = Siblings(group);
            int index = siblings.IndexOf(group);
            if (index <= 0) return;
            group.Parent = siblings[index - 1].Name.Trim();
            Reload();
            _list.SelectedItem = group;
        }

        private void Outdent()
        {
            if (_list.SelectedItem is not EventEffectGroup group) return;
            string parentName = group.Parent?.Trim() ?? string.Empty;
            if (parentName.Length == 0) return;
            var parent = _groups.FirstOrDefault(item => string.Equals(item.Name?.Trim(), parentName, StringComparison.OrdinalIgnoreCase));
            group.Parent = string.IsNullOrWhiteSpace(parent?.Parent) ? null : parent!.Parent!.Trim();
            Reload();
            _list.SelectedItem = group;
        }

        private void EditSelected()
        {
            if (_list.SelectedItem is not EventEffectGroup group) return;
            if (EventRowDialogs.EditGroup(this, group, _groups, null)) Reload();
        }

        private void Move(int delta)
        {
            if (_list.SelectedItem is not EventEffectGroup group) return;
            var siblings = Siblings(group);
            int index = siblings.IndexOf(group);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= siblings.Count) return;
            var block = Subtree(group);
            foreach (var item in block)
                _groups.Remove(item);
            var anchor = siblings[target];
            int at = delta < 0
                ? _groups.IndexOf(anchor)
                : _groups.IndexOf(Subtree(anchor)[^1]) + 1;
            if (at < 0) at = _groups.Count;
            _groups.InsertRange(at, block);
            Reload();
            _list.SelectedItem = group;
        }

        private List<EventEffectGroup> Siblings(EventEffectGroup group)
        {
            string parent = group.Parent?.Trim() ?? string.Empty;
            return _groups.Where(item => item != null && string.Equals(item.Parent?.Trim() ?? string.Empty, parent, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        private bool HasChildren(EventEffectGroup group) =>
            _groups.Any(item => item != null && string.Equals(item.Parent?.Trim(), group.Name?.Trim(), StringComparison.OrdinalIgnoreCase));

        private List<EventEffectGroup> Subtree(EventEffectGroup group)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { group.Name.Trim() };
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var item in _groups)
                {
                    if (item == null || string.IsNullOrWhiteSpace(item.Name)) continue;
                    string parent = item.Parent?.Trim() ?? string.Empty;
                    if (parent.Length > 0 && names.Contains(parent) && names.Add(item.Name.Trim()))
                        grew = true;
                }
            }
            return _groups.Where(item => item != null && names.Contains(item.Name.Trim())).ToList();
        }

        private string NextName()
        {
            int n = _groups.Count + 1;
            string name = "Group " + n;
            while (_groups.Any(group => string.Equals(group.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                n++;
                name = "Group " + n;
            }
            return name;
        }

        private void Reload()
        {
            object? selected = _list.SelectedItem;
            _list.Items.Clear();
            foreach (var group in Walk(string.Empty))
                _list.Items.Add(group);
            if (selected != null && _list.Items.Contains(selected))
                _list.SelectedItem = selected;
            var renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in _groups)
            {
                if (_origin.TryGetValue(group, out string? oldName)
                    && !string.IsNullOrWhiteSpace(oldName)
                    && !string.Equals(oldName, group.Name, StringComparison.Ordinal))
                    renamed[oldName] = group.Name;
            }
            _preview.Text = string.Join(Environment.NewLine, ConditionScript.Program(_effects, _groups, renamed).Select(line => line.Text));
        }

        private IEnumerable<EventEffectGroup> Walk(string parent)
        {
            foreach (var group in _groups)
            {
                if (group == null || string.IsNullOrWhiteSpace(group.Name)) continue;
                if (!string.Equals(group.Parent?.Trim() ?? string.Empty, parent, StringComparison.OrdinalIgnoreCase))
                    continue;
                yield return group;
                foreach (var child in Walk(group.Name.Trim()))
                    yield return child;
            }
        }
    }

    internal sealed class EffectGroupDialog : Form
    {
        private readonly EventEffectGroup _group;
        private readonly TextBox _name;
        private readonly ComboBox _clause;
        private readonly ComboBox _inside;
        private readonly ListBox _conditions;

        public EffectGroupDialog(EventEffectGroup group, List<EventEffectGroup> groups)
        {
            _group = group;
            Text = "Effect group";
            Size = new Size(560, 560);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            var root = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(8) };
            _name = new TextBox { Width = 280, Text = group.Name };
            _clause = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
            _clause.Items.AddRange(new object[] { "Shared conditions", "If", "Else if", "Else" });
            _clause.SelectedIndex = Math.Clamp((int)group.Clause, 0, _clause.Items.Count - 1);
            _inside = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
            var blocked = DescendantNames(groups, group);
            _inside.Items.Add(new ParentPick(string.Empty, "(top)"));
            ParentPick? current = (ParentPick)_inside.Items[0]!;
            foreach (var other in groups)
            {
                if (other == null || ReferenceEquals(other, group) || string.IsNullOrWhiteSpace(other.Name)) continue;
                if (blocked.Contains(other.Name.Trim())) continue;
                var pick = new ParentPick(other.Name.Trim(), ConditionScript.Pad(ConditionScript.Depth(groups, other.Name)) + other.Name.Trim());
                _inside.Items.Add(pick);
                if (string.Equals(pick.Name, group.Parent?.Trim(), StringComparison.OrdinalIgnoreCase))
                    current = pick;
            }
            _inside.SelectedItem = current;
            root.Controls.Add(EditorBits.Labeled("Name", _name));
            root.Controls.Add(EditorBits.Labeled("Kind", _clause));
            root.Controls.Add(EditorBits.Labeled("Inside", _inside));
            root.Controls.Add(EditorBits.Hint("If starts a chain. Else if is the next branch. Else runs when the branches above it did not, and it does not check these tests. Inside places this branch in another branch. The outer branch then only decides whether this chain runs."));
            _conditions = new ListBox { Width = 500, Height = 180, IntegralHeight = false };
            EditorBits.ShowAsScript(_conditions);
            _conditions.DoubleClick += (_, _) => EditSelected();
            Reload();
            root.Controls.Add(_conditions);
            var buttons = new FlowLayoutPanel { AutoSize = true };
            var add = new Button { Text = "Add condition", AutoSize = true };
            var edit = new Button { Text = "Edit", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            var up = new Button { Text = "Up", AutoSize = true };
            var down = new Button { Text = "Down", AutoSize = true };
            add.Click += (_, _) => { if (EventRowDialogs.AddCondition(this, _group.Conditions)) Reload(); };
            edit.Click += (_, _) => EditSelected();
            remove.Click += (_, _) =>
            {
                if (_conditions.SelectedItem is EventCondition row)
                {
                    _group.Conditions.Remove(row);
                    Reload();
                }
            };
            up.Click += (_, _) =>
            {
                if (_conditions.SelectedItem is not EventCondition row) return;
                EditorBits.Move(_group.Conditions, row, -1);
                Reload();
                _conditions.SelectedItem = row;
            };
            down.Click += (_, _) =>
            {
                if (_conditions.SelectedItem is not EventCondition row) return;
                EditorBits.Move(_group.Conditions, row, 1);
                Reload();
                _conditions.SelectedItem = row;
            };
            buttons.Controls.Add(add);
            buttons.Controls.Add(edit);
            buttons.Controls.Add(remove);
            buttons.Controls.Add(up);
            buttons.Controls.Add(down);
            root.Controls.Add(buttons);
            var closeRow = new FlowLayoutPanel { AutoSize = true };
            var ok = new Button { Text = "OK", AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            ok.Click += (_, _) =>
            {
                string name = _name.Text.Trim();
                if (name.Length == 0)
                {
                    MessageBox.Show(this, "Give the group a name.");
                    return;
                }
                bool taken = groups.Any(other => !ReferenceEquals(other, group)
                    && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase));
                if (taken)
                {
                    MessageBox.Show(this, "Another group already has that name.");
                    return;
                }
                string previous = _group.Name?.Trim() ?? string.Empty;
                string parent = _inside.SelectedItem is ParentPick pick ? pick.Name : string.Empty;
                _group.Name = name;
                _group.Clause = (GroupClause)Math.Max(0, _clause.SelectedIndex);
                _group.Parent = parent.Length == 0 ? null : parent;
                if (!string.Equals(previous, name, StringComparison.Ordinal))
                {
                    foreach (var other in groups)
                    {
                        if (other == null || ReferenceEquals(other, group)) continue;
                        if (string.Equals(other.Parent?.Trim(), previous, StringComparison.OrdinalIgnoreCase))
                            other.Parent = name;
                    }
                }
                DialogResult = DialogResult.OK;
            };
            closeRow.Controls.Add(ok);
            closeRow.Controls.Add(cancel);
            root.Controls.Add(closeRow);
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(root);
        }

        private void EditSelected()
        {
            if (_conditions.SelectedItem is not EventCondition row) return;
            if (EventRowDialogs.EditCondition(this, row)) Reload();
        }

        private void Reload()
        {
            _group.Conditions ??= new List<EventCondition>();
            _conditions.Items.Clear();
            foreach (var row in _group.Conditions)
                _conditions.Items.Add(row);
        }

        private static HashSet<string> DescendantNames(List<EventEffectGroup> groups, EventEffectGroup group)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pending = new Queue<string>();
            pending.Enqueue(group.Name?.Trim() ?? string.Empty);
            while (pending.Count > 0)
            {
                string name = pending.Dequeue();
                if (name.Length == 0 || !names.Add(name)) continue;
                foreach (var other in groups)
                {
                    if (other == null) continue;
                    if (string.Equals(other.Parent?.Trim(), name, StringComparison.OrdinalIgnoreCase))
                        pending.Enqueue(other.Name?.Trim() ?? string.Empty);
                }
            }
            names.Remove(group.Name?.Trim() ?? string.Empty);
            return names;
        }

        private sealed class ParentPick
        {
            public ParentPick(string name, string label)
            {
                Name = name;
                Label = label;
            }

            public string Name { get; }
            private string Label { get; }
            public override string ToString() => Label;
        }
    }
}
