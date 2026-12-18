using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Builds an [if] / [else if] / [else] block from the same tests an effect uses.</summary>
    internal class StoryConditionDialog : Form
    {
        private readonly List<Branch> _branches = new() { new Branch() };
        private readonly ListBox _branchesBox;
        private readonly ListBox _tests;
        private readonly TextBox _passage;
        private readonly Button _addTest;
        private readonly Button _editTest;
        private readonly Button _removeTest;
        private readonly Button _testUp;
        private readonly Button _testDown;
        private bool _loading;

        public string Markup { get; private set; } = string.Empty;
        public int Caret { get; private set; }

        public StoryConditionDialog()
        {
            Text = "Story conditions";
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(760, 520);
            Font = SystemFonts.MessageBoxFont;

            var note = new Label
            {
                Dock = DockStyle.Top,
                Height = 40,
                Padding = new Padding(8, 8, 8, 0),
                Text = "The story shows the first branch that passes. The tests are the same ones an effect uses. Wrap groups the selected test with the next one."
            };

            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(8)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _branchesBox = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            _branchesBox.SelectedIndexChanged += (_, _) => ShowBranch();
            var branchButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
            var addElseIf = new Button { Text = "Add else if", AutoSize = true };
            var addElse = new Button { Text = "Add else", AutoSize = true };
            var removeBranch = new Button { Text = "Remove", AutoSize = true };
            var branchUp = new Button { Text = "Up", AutoSize = true };
            var branchDown = new Button { Text = "Down", AutoSize = true };
            addElseIf.Click += (_, _) => AddBranch(elseBranch: false);
            addElse.Click += (_, _) => AddBranch(elseBranch: true);
            removeBranch.Click += (_, _) => RemoveBranch();
            branchUp.Click += (_, _) => MoveBranch(-1);
            branchDown.Click += (_, _) => MoveBranch(1);
            branchButtons.Controls.Add(addElseIf);
            branchButtons.Controls.Add(addElse);
            branchButtons.Controls.Add(removeBranch);
            branchButtons.Controls.Add(branchUp);
            branchButtons.Controls.Add(branchDown);
            left.Controls.Add(_branchesBox, 0, 0);
            left.Controls.Add(branchButtons, 0, 1);

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8, 0, 0, 0) };
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            _tests = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            EditorBits.ShowAsScript(_tests);
            _tests.DoubleClick += (_, _) => EditTest();
            var testButtons = new FlowLayoutPanel { AutoSize = true };
            _addTest = new Button { Text = "Add condition", AutoSize = true };
            _editTest = new Button { Text = "Edit", AutoSize = true };
            _removeTest = new Button { Text = "Remove", AutoSize = true };
            _testUp = new Button { Text = "Up", AutoSize = true };
            _testDown = new Button { Text = "Down", AutoSize = true };
            var testWrap = new Button { Text = "Wrap", AutoSize = true };
            var testUnwrap = new Button { Text = "Unwrap", AutoSize = true };
            _addTest.Click += (_, _) => AddTest();
            _editTest.Click += (_, _) => EditTest();
            _removeTest.Click += (_, _) => RemoveTest();
            _testUp.Click += (_, _) => MoveTest(-1);
            _testDown.Click += (_, _) => MoveTest(1);
            testWrap.Click += (_, _) => WrapTest();
            testUnwrap.Click += (_, _) => UnwrapTest();
            testButtons.Controls.Add(_addTest);
            testButtons.Controls.Add(_editTest);
            testButtons.Controls.Add(_removeTest);
            testButtons.Controls.Add(_testUp);
            testButtons.Controls.Add(_testDown);
            testButtons.Controls.Add(testWrap);
            testButtons.Controls.Add(testUnwrap);
            right.Controls.Add(_tests, 0, 0);
            right.Controls.Add(testButtons, 0, 1);
            right.Controls.Add(new Label { Text = "Text", AutoSize = true, Margin = new Padding(0, 8, 0, 2) }, 0, 2);
            _passage = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical };
            _passage.TextChanged += (_, _) =>
            {
                if (_loading || Current() is not Branch branch) return;
                branch.Text = _passage.Text;
            };
            right.Controls.Add(_passage, 0, 3);

            split.Controls.Add(left, 0, 0);
            split.Controls.Add(right, 1, 0);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 44,
                Padding = new Padding(8)
            };
            var ok = new Button { Text = "Insert", AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            ok.Click += (_, _) =>
            {
                Markup = StoryTests.Block(_branches.Select(branch => (branch.Clause, (IList<EventCondition>?)branch.Tests, (string?)branch.Text)), out int caret);
                Caret = caret;
                DialogResult = DialogResult.OK;
            };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(split);
            Controls.Add(buttons);
            Controls.Add(note);
            ReloadBranches(_branches[0]);
        }

        private Branch? Current() => _branchesBox.SelectedItem as Branch;

        private void AddTest()
        {
            var branch = Current();
            if (branch == null || branch.Clause == GroupClause.Else) return;
            if (!EventRowDialogs.AddCondition(this, branch.Tests)) return;
            ShowTests(branch);
            RefreshBranch(branch);
        }

        private void EditTest()
        {
            var branch = Current();
            if (branch == null || _tests.SelectedItem is not EventCondition condition) return;
            if (!EventRowDialogs.EditCondition(this, condition)) return;
            ShowTests(branch);
            RefreshBranch(branch);
        }

        private void RemoveTest()
        {
            var branch = Current();
            if (branch == null || _tests.SelectedItem is not EventCondition condition) return;
            branch.Tests.Remove(condition);
            ShowTests(branch);
            RefreshBranch(branch);
        }

        private void WrapTest()
        {
            var branch = Current();
            if (branch == null || _tests.SelectedItem is not EventCondition condition) return;
            if (!ConditionScript.Wrap(branch.Tests, condition)) return;
            ShowTests(branch);
            _tests.SelectedItem = condition;
            RefreshBranch(branch);
        }

        private void UnwrapTest()
        {
            var branch = Current();
            if (branch == null || _tests.SelectedItem is not EventCondition condition) return;
            if (!ConditionScript.Unwrap(branch.Tests, condition)) return;
            ShowTests(branch);
            _tests.SelectedItem = condition;
            RefreshBranch(branch);
        }

        private void MoveTest(int delta)
        {
            var branch = Current();
            if (branch == null || _tests.SelectedItem is not EventCondition condition) return;
            EditorBits.Move(branch.Tests, condition, delta);
            ShowTests(branch);
            _tests.SelectedItem = condition;
            RefreshBranch(branch);
        }

        private void AddBranch(bool elseBranch)
        {
            if (elseBranch && _branches.Any(branch => branch.Clause == GroupClause.Else))
            {
                ReloadBranches(_branches.First(branch => branch.Clause == GroupClause.Else));
                return;
            }
            var created = new Branch { Clause = elseBranch ? GroupClause.Else : GroupClause.ElseIf };
            int elseAt = _branches.FindIndex(branch => branch.Clause == GroupClause.Else);
            if (!elseBranch && elseAt >= 0) _branches.Insert(elseAt, created);
            else _branches.Add(created);
            Normalize();
            ReloadBranches(created);
        }

        private void RemoveBranch()
        {
            var branch = Current();
            if (branch == null || _branches.Count == 1) return;
            _branches.Remove(branch);
            Normalize();
            ReloadBranches(_branches[0]);
        }

        private void MoveBranch(int delta)
        {
            var branch = Current();
            if (branch == null) return;
            EditorBits.Move(_branches, branch, delta);
            Normalize();
            ReloadBranches(branch);
        }

        private void Normalize()
        {
            var tests = _branches.Where(branch => branch.Clause != GroupClause.Else).ToList();
            var otherwise = _branches.FirstOrDefault(branch => branch.Clause == GroupClause.Else);
            if (tests.Count == 0) tests.Add(new Branch());
            tests[0].Clause = GroupClause.If;
            for (int i = 1; i < tests.Count; i++)
                tests[i].Clause = GroupClause.ElseIf;
            _branches.Clear();
            _branches.AddRange(tests);
            if (otherwise != null) _branches.Add(otherwise);
        }

        private void ReloadBranches(Branch? select)
        {
            _branchesBox.Items.Clear();
            foreach (var branch in _branches)
                _branchesBox.Items.Add(branch);
            _branchesBox.SelectedItem = select ?? _branches[0];
        }

        private void RefreshBranch(Branch branch)
        {
            int index = _branchesBox.Items.IndexOf(branch);
            if (index < 0) return;
            _branchesBox.Items[index] = branch;
            _branchesBox.SelectedItem = branch;
        }

        private void ShowBranch()
        {
            var branch = Current();
            _loading = true;
            _passage.Text = branch?.Text ?? string.Empty;
            _loading = false;
            bool tests = branch != null && branch.Clause != GroupClause.Else;
            _tests.Enabled = tests;
            _addTest.Enabled = tests;
            _editTest.Enabled = tests;
            _removeTest.Enabled = tests;
            _testUp.Enabled = tests;
            _testDown.Enabled = tests;
            ShowTests(branch);
        }

        private void ShowTests(Branch? branch)
        {
            object? current = _tests.SelectedItem;
            _tests.Items.Clear();
            if (branch == null) return;
            foreach (var condition in branch.Tests)
                _tests.Items.Add(condition);
            if (current != null && _tests.Items.Contains(current))
                _tests.SelectedItem = current;
        }

        private sealed class Branch
        {
            public GroupClause Clause { get; set; } = GroupClause.If;
            public List<EventCondition> Tests { get; } = new();
            public string Text { get; set; } = string.Empty;

            public override string ToString()
            {
                if (Clause == GroupClause.Else) return "else";
                string tests = ConditionScript.Inline(Tests);
                string name = Clause == GroupClause.ElseIf ? "else if" : "if";
                return tests.Length == 0 ? name : name + ": " + tests;
            }
        }
    }
}
