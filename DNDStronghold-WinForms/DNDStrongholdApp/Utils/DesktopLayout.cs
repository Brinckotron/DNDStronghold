using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DNDStrongholdApp;

internal enum DesktopView { Compact, Standard, Expanded }

internal static class DesktopLayout
{
    internal static Rectangle Fit(Rectangle area, Size desired, Size minimum, Rectangle anchor)
    {
        int width = Math.Min(area.Width, Math.Max(minimum.Width, desired.Width));
        int height = Math.Min(area.Height, Math.Max(minimum.Height, desired.Height));
        return new Rectangle(
            Math.Clamp(anchor.Left + (anchor.Width - width) / 2, area.Left, area.Right - width),
            Math.Clamp(anchor.Top + (anchor.Height - height) / 2, area.Top, area.Bottom - height),
            width, height);
    }

    internal static void Dialog(Form form, Size preferred, Size minimum)
    {
        form.FormBorderStyle = FormBorderStyle.Sizable;
        form.StartPosition = FormStartPosition.CenterParent;
        form.MinimizeBox = false;
        form.Size = preferred;
        form.Load += (_, _) =>
        {
            var owner = form.Owner;
            var area = Screen.FromControl(owner ?? form).WorkingArea;
            form.MinimumSize = Fit(area, minimum, minimum, area).Size;
            form.Bounds = Fit(area, preferred, minimum, owner?.Bounds ?? area);
        };
    }

    internal static void Adapt(Control host, Action<DesktopView> apply)
    {
        (DesktopView View, int Height)? current = null;
        void Update(object? sender, EventArgs e)
        {
            if (!host.Visible || host.ClientSize.IsEmpty) return;
            var size = host.ClientSize;
            int line = Math.Max(20, host.Font.Height);
            var next = size.Width >= 82 * line && size.Height >= 39 * line ? DesktopView.Expanded
                : size.Width >= 66 * line && size.Height >= 33 * line ? DesktopView.Standard
                : DesktopView.Compact;
            if (current == (next, host.Font.Height)) return;
            current = (next, host.Font.Height);
            host.SuspendLayout();
            try { apply(next); }
            finally { host.ResumeLayout(true); }
        }
        host.SizeChanged += Update;
        host.VisibleChanged += Update;
        host.FontChanged += Update;
        host.DpiChangedAfterParent += Update;
    }

    internal static void Split(TableLayoutPanel layout, float compact, float standard, float expanded)
    {
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, standard));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - standard));
        Adapt(layout, view =>
        {
            float left = view == DesktopView.Expanded ? expanded : view == DesktopView.Compact ? compact : standard;
            layout.ColumnStyles[0].Width = left;
            layout.ColumnStyles[1].Width = 100 - left;
        });
    }

    internal static void Columns(ListView list, params int[] weights)
    {
        bool pending = false;
        void SizeColumns()
        {
            pending = false;
            if (!list.IsHandleCreated || list.Width <= 0) return;
            list.BeginUpdate();
            try
            {
                // Reserve the scrollbar even when absent. ClientSize can oscillate as
                // changing a native column adds/removes the other scrollbar.
                int width = Math.Max(0, list.Width - SystemInformation.VerticalScrollBarWidth - 6);
                int total = weights.Sum();
                for (int i = 0; i < weights.Length; i++)
                {
                    var column = list.Columns[i];
                    int header = TextRenderer.MeasureText(column.Text, list.Font).Width + 12;
                    int target = Math.Max(header, width * weights[i] / total);
                    if (column.Width != target) column.Width = target;
                }
            }
            finally { list.EndUpdate(); }
        }
        void Resize(object? sender, EventArgs e)
        {
            if (pending || !list.IsHandleCreated) return;
            pending = true;
            list.BeginInvoke(SizeColumns);
        }
        list.SizeChanged += Resize;
        list.HandleCreated += Resize;
        list.FontChanged += Resize;
        list.DpiChangedAfterParent += Resize;
        Resize(null, EventArgs.Empty);

        // A keyboard (Shift+F10) and mouse alternative to truncated native cells.
        if (list.ContextMenuStrip != null) return;
        var menu = new ContextMenuStrip();
        menu.Items.Add("View full row", null, (_, _) =>
        {
            if (list.SelectedItems.Count == 0) return;
            var row = list.SelectedItems[0];
            var lines = row.SubItems.Cast<ListViewItem.ListViewSubItem>().Take(list.Columns.Count)
                .Select((cell, i) => $"{list.Columns[i].Text}: {cell.Text}");
            MessageBox.Show(list, string.Join(Environment.NewLine, lines), "Full row");
        });
        menu.Opening += (_, e) => e.Cancel = list.SelectedItems.Count == 0;
        list.ContextMenuStrip = menu;
        list.Disposed += (_, _) => menu.Dispose();
    }

    internal static FlowLayoutPanel Actions(params Button[] buttons)
    {
        var row = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(4)
        };
        foreach (var button in buttons)
        {
            button.AutoSize = true;
            button.Padding = new Padding(6, 2, 6, 2);
            row.Controls.Add(button);
        }
        return row;
    }
}
