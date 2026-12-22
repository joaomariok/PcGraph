using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PcGraph
{
    /// <summary>A row of buttons with one selected.</summary>
    internal sealed class ChoiceBar : FlowLayoutPanel
    {
        public ChoiceBar(string name)
        {
            AccessibleName = name;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            WrapContents = false;
            Padding = new Padding(3);
            Margin = new Padding(0, 3, 16, 3);
            Anchor = AnchorStyles.Left;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Look.Round(e.Graphics, ClientRectangle, 8 * DeviceDpi / 96, Look.Current.Track, Look.Current.Track);
        }
    }

    internal sealed class Choice : RadioButton
    {
        public Choice(string text)
        {
            Text = text;
            AutoSize = true;
            Margin = Padding.Empty;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public override Size GetPreferredSize(Size proposedSize) =>
            TextRenderer.MeasureText(Text, Font) + new Size(20 * DeviceDpi / 96, 14 * DeviceDpi / 96);

        protected override void OnPaint(PaintEventArgs e)
        {
            Look look = Look.Current;
            e.Graphics.Clear(look.Track);

            bool isHover = ClientRectangle.Contains(PointToClient(MousePosition));
            Color fill = Checked ? look.Accent : isHover ? look.Hover : look.Track;
            Look.Round(e.Graphics, ClientRectangle, 6 * DeviceDpi / 96, fill, fill);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Checked ? Color.White : look.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3));
        }
    }

    /// <summary>A button that looks like a bar of choices.</summary>
    internal class BarButton : Button
    {
        public BarButton()
        {
            AutoSize = true;
            Margin = new Padding(0, 3, 16, 3);
            Anchor = AnchorStyles.Left;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        // As tall as a bar, which has some space around its choices.
        public override Size GetPreferredSize(Size proposedSize) =>
            TextRenderer.MeasureText(Text, Font) + new Size(26 * DeviceDpi / 96, 20 * DeviceDpi / 96);

        protected virtual Rectangle TextArea => ClientRectangle;

        protected override void OnPaint(PaintEventArgs e)
        {
            Look look = Look.Current;
            e.Graphics.Clear(look.Back);

            bool isHover = ClientRectangle.Contains(PointToClient(MousePosition));
            Color fill = isHover ? look.Hover : look.Track;
            Look.Round(e.Graphics, ClientRectangle, 8 * DeviceDpi / 96, fill, fill);
            TextRenderer.DrawText(e.Graphics, Text, Font, TextArea, look.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4));
        }
    }

    /// <summary>A button with a list to select from.</summary>
    internal sealed class Dropdown : BarButton
    {
        private readonly string name;
        private object selectedItem;
        private bool closeOnly;
        private int closedAt = Environment.TickCount - 1000;

        public Dropdown(string name, IEnumerable<object> items, object selectedItem)
        {
            this.name = name;
            AccessibleRole = AccessibleRole.ButtonDropDown;
            Menu = new ToolStripDropDown { LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow, Renderer = new MenuRenderer() };
            Menu.Closed += (sender, e) => closedAt = Environment.TickCount;
            Menu.HandleCreated += (sender, e) => Look.RoundCorners(Menu);
            foreach (object item in items)
                Menu.Items.Add(new ToolStripMenuItem(item.ToString(), null, (sender, e) => SelectedItem = item) { Tag = item });

            SelectedItem = selectedItem;
        }

        public event EventHandler SelectedItemChanged;

        public ToolStripDropDown Menu { get; }

        public object SelectedItem
        {
            get => selectedItem;
            set
            {
                if (Equals(value, selectedItem))
                    return;

                selectedItem = value;
                Text = name + ": " + value;
                foreach (ToolStripMenuItem item in Menu.Items)
                    item.Checked = Equals(item.Tag, value);

                SelectedItemChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override Rectangle TextArea => new Rectangle(0, 0, Width - ArrowSpace, Height);

        private int ArrowSpace => 18 * DeviceDpi / 96;

        // Fits every item, so that the width doesn't change.
        public override Size GetPreferredSize(Size proposedSize)
        {
            Size size = base.GetPreferredSize(proposedSize);
            int widest = Menu.Items.Cast<ToolStripItem>().Max(x => TextRenderer.MeasureText(name + ": " + x.Text, Font).Width);
            return new Size(widest + 26 * DeviceDpi / 96 + ArrowSpace, size.Height);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            // A click outside the list closes it, and this must not open it again.
            closeOnly = Environment.TickCount - closedAt < 200;
            base.OnMouseDown(e);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!closeOnly)
                Open();

            closeOnly = false;
        }

        internal void Open()
        {
            int space = 3 * DeviceDpi / 96;
            Menu.Font = Font;
            Menu.Padding = new Padding(space);
            foreach (ToolStripItem item in Menu.Items)
            {
                item.AutoSize = false;
                item.Margin = Padding.Empty;
                item.Size = new Size(Width - 2 * space, TextRenderer.MeasureText(item.Text, Font).Height + 14 * DeviceDpi / 96);
            }

            Menu.Show(this, new Point(0, Height + 4 * DeviceDpi / 96));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            int size = 4 * DeviceDpi / 96;
            int x = Width - ArrowSpace;
            int y = (Height - size) / 2;
            using (var pen = new Pen(Look.Current.Text, 1.5f * DeviceDpi / 96))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawLines(pen, new[] { new Point(x - size, y), new Point(x, y + size), new Point(x + size, y) });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                Menu.Dispose();

            base.Dispose(disposing);
        }

        private sealed class MenuRenderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Look.Current.Track);

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                Look look = Look.Current;
                bool isSelected = ((ToolStripMenuItem)e.Item).Checked;
                Color fill = isSelected ? look.Accent : e.Item.Selected ? look.Hover : look.Track;
                Look.Round(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), 6 * e.ToolStrip.DeviceDpi / 96, fill, fill);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                bool isSelected = ((ToolStripMenuItem)e.Item).Checked;
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, new Rectangle(Point.Empty, e.Item.Size), isSelected ? Color.White : Look.Current.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            // The color already shows which one is selected.
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
            }
        }
    }
}
