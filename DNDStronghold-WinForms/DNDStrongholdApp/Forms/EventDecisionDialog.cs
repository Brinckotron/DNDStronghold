using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;

namespace DNDStrongholdApp.Forms
{
    /// <summary>Shown when an event offers a decision instead of resolving itself.</summary>
    public class EventDecisionDialog : Form
    {
        public EventChoice? Choice { get; private set; }
        private readonly bool _allowLater;

        public EventDecisionDialog(EventDefinition ev, string? story = null, IEnumerable<EventChoice>? choices = null, bool allowLater = true, int weeksWaiting = 0)
        {
            ev.Normalize();
            _allowLater = allowLater;
            Text = ev.PendingTitle(weeksWaiting);
            Size = new Size(640, 480);
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ControlBox = allowLater;
            if (weeksWaiting > 0)
            {
                string waited = weeksWaiting == 1
                    ? "This has been pending for 1 week."
                    : $"This has been pending for {weeksWaiting} weeks.";
                story = string.IsNullOrWhiteSpace(story) ? waited : waited + "\n\n" + story.Trim();
            }

            var storyBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Text = string.IsNullOrWhiteSpace(story)
                    ? (string.IsNullOrWhiteSpace(ev.Description) ? ev.Name : ev.Description)
                    : story
            };

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 120,
                FlowDirection = FlowDirection.TopDown,
                AutoScroll = true,
                Padding = new Padding(8)
            };
            foreach (var choice in choices ?? ev.Choices)
            {
                var button = new Button
                {
                    Text = choice.Label,
                    AutoSize = true,
                    MinimumSize = new Size(280, 28),
                    Tag = choice
                };
                button.Click += (_, _) =>
                {
                    Choice = choice;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                buttons.Controls.Add(button);
            }
            if (allowLater)
            {
                var later = new Button { Text = "Decide later", AutoSize = true };
                later.Click += (_, _) =>
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                };
                buttons.Controls.Add(later);
            }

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
                Dock = DockStyle.Top,
                Height = 48,
                Text = hintText
            };
            FormClosing += (_, e) =>
            {
                if (!_allowLater && Choice == null)
                    e.Cancel = true;
            };
            Controls.Add(storyBox);
            Controls.Add(buttons);
            Controls.Add(hint);
        }
    }
}
