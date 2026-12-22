using System.Drawing;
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
            BackColor = Look.Back;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            Look.Round(e.Graphics, ClientRectangle, 8 * DeviceDpi / 96, Look.Track, Look.Track);
        }
    }

    internal sealed class Choice : RadioButton
    {
        public Choice(string text)
        {
            Text = text;
            AutoSize = true;
            Margin = Padding.Empty;
            BackColor = Look.Track;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public override Size GetPreferredSize(Size proposedSize) =>
            TextRenderer.MeasureText(Text, Font) + new Size(20 * DeviceDpi / 96, 14 * DeviceDpi / 96);

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);

            bool isHover = ClientRectangle.Contains(PointToClient(MousePosition));
            Color fill = Checked ? Look.Accent : isHover ? Look.Hover : BackColor;
            Look.Round(e.Graphics, ClientRectangle, 6 * DeviceDpi / 96, fill, fill);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Checked ? Color.White : Look.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -3, -3));
        }
    }
}
