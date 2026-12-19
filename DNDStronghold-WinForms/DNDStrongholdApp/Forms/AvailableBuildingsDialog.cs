using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;

namespace DNDStrongholdApp.Forms
{
    // Which catalog buildings this stronghold is allowed to raise. Buildings already standing are left alone.
    public class AvailableBuildingsDialog : Form
    {
        private readonly Stronghold _stronghold;
        private readonly CheckedListBox _list;
        private readonly List<string> _types;

        public AvailableBuildingsDialog(Stronghold stronghold)
        {
            _stronghold = stronghold;
            var catalog = BuildingTypeService.GetInstance();
            _types = catalog.GetAvailableBuildingTypesExcludingCentral();

            Text = "Available Buildings";
            DesktopLayout.Dialog(this, new Size(460, 560), new Size(420, 440));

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

            var intro = new Label
            {
                Text = "Checked buildings can be raised here. The Keep is always available. A building already standing stays even if you uncheck it.",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 8)
            };

            _list = new CheckedListBox
            {
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                IntegralHeight = false
            };

            bool offerAll = stronghold.AvailableBuildingTypes == null;
            foreach (var type in _types)
            {
                int keep = catalog.RequiredKeepLevel(type);
                string label = keep <= 1 ? type : $"{type}  (Keep {keep})";
                bool offered = offerAll || stronghold.OffersBuildingType(type);
                _list.Items.Add(label, offered);
            }

            var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var leftBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };

            var allButton = new Button { Text = "All", AutoSize = true };
            var noneButton = new Button { Text = "None", AutoSize = true };
            var okButton = new Button { Text = "OK", AutoSize = true, DialogResult = DialogResult.OK };
            var cancelButton = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };

            allButton.Click += (_, _) => SetAll(true);
            noneButton.Click += (_, _) => SetAll(false);
            leftBar.Controls.AddRange(new Control[] { allButton, noneButton });
            bar.Controls.Add(leftBar, 0, 0);
            var rightBar = DesktopLayout.Actions(cancelButton, okButton);
            rightBar.WrapContents = false;
            bar.Controls.Add(rightBar, 1, 0);
            AcceptButton = okButton;
            CancelButton = cancelButton;

            root.Controls.Add(intro, 0, 0);
            root.Controls.Add(_list, 0, 1);
            root.Controls.Add(bar, 0, 2);
            Controls.Add(root);
        }

        private void SetAll(bool check)
        {
            for (int i = 0; i < _list.Items.Count; i++)
                _list.SetItemChecked(i, check);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK)
            {
                _stronghold.AvailableBuildingTypes = _types
                    .Where((_, i) => _list.GetItemChecked(i))
                    .ToList();
            }
            base.OnFormClosing(e);
        }
    }
}
