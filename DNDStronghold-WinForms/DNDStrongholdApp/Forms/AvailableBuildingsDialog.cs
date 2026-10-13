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
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 520);

            var intro = new Label
            {
                Text = "Checked buildings can be raised here. The Keep is always available. A building already standing stays even if you uncheck it.",
                Location = new Point(16, 12),
                Size = new Size(388, 48)
            };

            _list = new CheckedListBox
            {
                Location = new Point(16, 64),
                Size = new Size(388, 380),
                CheckOnClick = true
            };

            bool offerAll = stronghold.AvailableBuildingTypes == null;
            foreach (var type in _types)
            {
                int keep = catalog.RequiredKeepLevel(type);
                string label = keep <= 1 ? type : $"{type}  (Keep {keep})";
                bool offered = offerAll || stronghold.OffersBuildingType(type);
                _list.Items.Add(label, offered);
            }

            var allButton = new Button { Text = "All", Location = new Point(16, 456), Width = 72 };
            var noneButton = new Button { Text = "None", Location = new Point(96, 456), Width = 72 };
            var okButton = new Button { Text = "OK", Location = new Point(236, 456), Width = 80, DialogResult = DialogResult.OK };
            var cancelButton = new Button { Text = "Cancel", Location = new Point(324, 456), Width = 80, DialogResult = DialogResult.Cancel };

            allButton.Click += (_, _) => SetAll(true);
            noneButton.Click += (_, _) => SetAll(false);
            AcceptButton = okButton;
            CancelButton = cancelButton;

            Controls.Add(intro);
            Controls.Add(_list);
            Controls.Add(allButton);
            Controls.Add(noneButton);
            Controls.Add(okButton);
            Controls.Add(cancelButton);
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
