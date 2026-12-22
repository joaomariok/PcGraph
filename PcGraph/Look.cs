using System.Drawing;
using System.Drawing.Drawing2D;

namespace PcGraph
{
    /// <summary>Colors and shapes shared by the controls.</summary>
    internal static class Look
    {
        public static readonly Color Back = Color.FromArgb(0xF1, 0xF4, 0xF8);
        public static readonly Color Border = Color.FromArgb(0xDD, 0xE3, 0xEA);
        public static readonly Color Track = Color.FromArgb(0xDF, 0xE5, 0xEC);
        public static readonly Color Hover = Color.FromArgb(0xCD, 0xD6, 0xE0);
        public static readonly Color Accent = Color.FromArgb(0x1D, 0x5F, 0xC4);
        public static readonly Color Text = Color.FromArgb(0x1F, 0x29, 0x33);
        public static readonly Color SoftText = Color.FromArgb(0x46, 0x53, 0x62);

        public static void Round(Graphics graphics, Rectangle area, int radius, Color fill, Color border)
        {
            if (area.Width <= 2 * radius || area.Height <= 2 * radius)
                return;

            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(border))
            {
                int size = 2 * radius;
                path.AddArc(area.Left, area.Top, size, size, 180, 90);
                path.AddArc(area.Right - size - 1, area.Top, size, size, 270, 90);
                path.AddArc(area.Right - size - 1, area.Bottom - size - 1, size, size, 0, 90);
                path.AddArc(area.Left, area.Bottom - size - 1, size, size, 90, 90);
                path.CloseFigure();

                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.FillPath(brush, path);
                graphics.DrawPath(pen, path);
                graphics.SmoothingMode = SmoothingMode.Default;
            }
        }
    }
}
