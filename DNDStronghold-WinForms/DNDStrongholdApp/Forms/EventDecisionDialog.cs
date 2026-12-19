using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Shown when an event offers a decision instead of resolving itself.</summary>
    public class EventDecisionDialog : Form
    {
        public EventChoice? Choice { get; private set; }
        private readonly bool _allowLater;
        private readonly Panel _choicesPanel = null!;
        private readonly List<Button> _choiceButtons = new();

        public EventDecisionDialog(EventDefinition ev, string? story = null, IEnumerable<EventChoice>? choices = null, bool allowLater = true, int weeksWaiting = 0)
        {
            ev.Normalize();
            _allowLater = allowLater;
            Text = ev.PendingTitle(weeksWaiting);
            DesktopLayout.Dialog(this, new Size(680, 540), new Size(560, 420));
            ControlBox = allowLater;
            if (weeksWaiting > 0)
            {
                string waited = weeksWaiting == 1
                    ? "This has been pending for 1 week."
                    : $"This has been pending for {weeksWaiting} weeks.";
                story = string.IsNullOrWhiteSpace(story) ? waited : waited + Environment.NewLine + Environment.NewLine + story.Trim();
            }

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(10)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            bool due = !allowLater && ev.DecisionDueThisTurn(weeksWaiting);
            string hintText = due
                ? "The time to put this off has run out. Pick an outcome. The week does not advance until you do."
                : allowLater
                    ? "This event waits for a decision. Decide later leaves it pending."
                    : "This event needs a decision now.";
            if (weeksWaiting > 0)
                hintText += weeksWaiting == 1
                    ? " It has been pending for 1 week."
                    : $" It has been pending for {weeksWaiting} weeks.";
            if (allowLater && ev.PendingLimitWeeks > 0)
            {
                int left = ev.PendingLimitWeeks - Math.Max(0, weeksWaiting);
                if (left <= 1)
                    hintText += " Next turn will require a decision.";
                else
                    hintText += $" A decision will be required in {left} weeks.";
            }
            var hint = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ForeColor = Color.DimGray,
                Margin = new Padding(0, 0, 0, 8),
                Text = hintText
            };

            var storyBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Margin = new Padding(0, 0, 0, 8),
                Text = string.IsNullOrWhiteSpace(story)
                    ? (string.IsNullOrWhiteSpace(ev.Description) ? ev.Name : ev.Description)
                    : story
            };

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var prompt = new Label
            {
                Text = "What will you do?",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };

            _choicesPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true
            };

            foreach (var choice in choices ?? ev.Choices)
            {
                var button = new Button
                {
                    Text = choice.Label,
                    Tag = choice,
                    TextAlign = ContentAlignment.MiddleLeft
                };
                button.Click += (_, _) =>
                {
                    Choice = choice;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                _choiceButtons.Add(button);
                _choicesPanel.Controls.Add(button);
            }

            bottom.Controls.Add(prompt, 0, 0);
            bottom.Controls.Add(_choicesPanel, 0, 1);

            if (allowLater)
            {
                var later = new Button { Text = "Decide later" };
                later.Click += (_, _) =>
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                };
                var actions = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    AutoSize = true,
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(4)
                };
                later.AutoSize = true;
                later.Padding = new Padding(6, 2, 6, 2);
                actions.Controls.Add(later);
                bottom.Controls.Add(actions, 0, 2);
                CancelButton = later;
            }

            _choicesPanel.Resize += (_, _) => LayoutChoices();
            Load += (_, _) => LayoutStory();
            root.Resize += (_, _) => LayoutStory();

            FormClosing += (_, e) =>
            {
                if (!_allowLater && Choice == null)
                    e.Cancel = true;
            };

            _root = root;
            _storyBox = storyBox;
            root.Controls.Add(hint, 0, 0);
            root.Controls.Add(storyBox, 0, 1);
            root.Controls.Add(bottom, 0, 2);
            Controls.Add(root);
        }

        private readonly TableLayoutPanel _root = null!;
        private readonly TextBox _storyBox = null!;

        // The story row is sized to what the narrative actually needs, capped so a
        // long story scrolls instead of starving the choices below it.
        private void LayoutStory()
        {
            if (_root.ClientSize.IsEmpty) return;
            int width = Math.Max(200, _root.ClientSize.Width - _root.Padding.Horizontal);
            int available = Math.Max(120, _root.ClientSize.Height - _root.Padding.Vertical
                - _root.GetRowHeights()[0]);
            var text = TextRenderer.MeasureText(
                _storyBox.Text, _storyBox.Font,
                new Size(width - 12, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            int needed = text.Height + _storyBox.Margin.Vertical + 10;
            int height = Math.Clamp(needed, 46, available * 3 / 5);
            _root.RowStyles[1] = new RowStyle(SizeType.Absolute, height);
            LayoutChoices();
        }

        // Choices are hand-positioned so each button wraps its label at the panel's
        // current width; scrolling stays vertical no matter how long the labels are.
        private void LayoutChoices()
        {
            int width = Math.Max(200, _choicesPanel.ClientSize.Width - 26);
            _choicesPanel.SuspendLayout();
            int y = 4;
            foreach (var button in _choiceButtons)
            {
                var text = TextRenderer.MeasureText(
                    button.Text, button.Font,
                    new Size(width - 16, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                button.SetBounds(4, y, width, Math.Max(30, text.Height + 12));
                y += button.Height + 6;
            }
            _choicesPanel.ResumeLayout();
        }
    }
}
