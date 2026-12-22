using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;
using OxyPlot.WindowsForms;

namespace PcGraph
{
    /// <summary>A card with its name, the current values and the graph.</summary>
    internal sealed class Graph : Control
    {
        public const double Edge = 0.04;

        private const double LineWidth = 2.5;
        private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;

        // Every pair is distinguishable for color blind people. See Rules for the fixed ones.
        private static readonly OxyColor[] Colors =
        {
            OxyColor.FromRgb(0x23, 0x66, 0xE9),
            OxyColor.FromRgb(0x0F, 0xA0, 0x5C),
            OxyColor.FromRgb(0xF1, 0x5B, 0x00),
            OxyColor.FromRgb(0xB1, 0x39, 0xAB)
        };

        // After the last color, start again with another line style.
        private static readonly LineStyle[] Styles = { LineStyle.Solid, LineStyle.Dash, LineStyle.Dot };

        private static readonly OxyColor GridColor = OxyColor.FromRgb(0xE3, 0xE8, 0xEE);

        private readonly Dictionary<Line, LineSeries> averages = new Dictionary<Line, LineSeries>();
        private readonly Dictionary<Line, AreaSeries> peaks = new Dictionary<Line, AreaSeries>();
        private readonly PlotView plot;
        private readonly LinearAxis timeAxis;
        private readonly LinearAxis valueAxis;
        private readonly List<Item> items = new List<Item>();
        private string timeFormat = "HH:mm";
        private int minutes = 10;
        private int dpi;
        private bool isSmall;
        private Font titleFont;
        private Font labelFont;
        private Font valueFont;

        public Graph(Card card)
        {
            Card = card;
            BackColor = Look.Back;
            AccessibleName = card.Name;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);

            timeAxis = new LinearAxis
            {
                Position = AxisPosition.Bottom,
                LabelFormatter = x => History.ToLocalTime(x).ToString(timeFormat)
            };
            valueAxis = new LinearAxis
            {
                Position = AxisPosition.Left,
                MajorGridlineStyle = LineStyle.Solid,
                MajorGridlineColor = GridColor
            };

            Model = new PlotModel { DefaultFont = "Segoe UI", PlotAreaBorderThickness = new OxyThickness(0) };
            foreach (LinearAxis axis in new[] { timeAxis, valueAxis })
            {
                axis.TickStyle = OxyPlot.Axes.TickStyle.None;
                axis.TextColor = OxyColor.FromRgb(Look.SoftText.R, Look.SoftText.G, Look.SoftText.B);
                Model.Axes.Add(axis);
            }

            // No zoom or pan: the time buttons set the range.
            var controller = new PlotController();
            controller.UnbindAll();
            plot = new PlotView { BackColor = Color.White, Controller = controller, TabStop = false, Model = Model };
            Controls.Add(plot);
        }

        public Card Card { get; }

        public bool UseSmallText { get; set; }

        internal PlotModel Model { get; }

        public static string Format(float value, string unit) =>
            (float.IsNaN(value) ? "–" : value.ToString(unit == "Mbit/s" ? "0.0" : "0")) + " " + unit;

        /// <summary>Half of a round number that fits a value. The axis has labels at 0, this and twice this.</summary>
        public static double HalfOfTop(double value)
        {
            double half = value * 1.05 / 2;
            double power = Math.Pow(10, Math.Floor(Math.Log10(half)));
            foreach (double digit in new[] { 1, 1.5, 2, 3, 4, 5, 7.5 })
            {
                if (digit * power >= half)
                    return digit * power;
            }

            return 10 * power;
        }

        /// <summary>Seconds that each point covers, so that long times don't become a blur.</summary>
        public static int Step(int minutes) => minutes == 1 ? 0 : minutes / 2;

        public void Draw(History history, IEnumerable<Line> lines, int minutes)
        {
            this.minutes = minutes;
            timeAxis.Maximum = history.Last;
            timeAxis.Minimum = history.Last - minutes * 60;
            timeFormat = minutes == 1 ? "HH:mm:ss" : "HH:mm";

            double top = MinTop(Card.Unit);
            Model.Series.Clear();
            items.Clear();
            foreach (Line line in lines)
            {
                if (!averages.TryGetValue(line, out LineSeries average))
                {
                    OxyColor color = Colors[line.Slot % Colors.Length];
                    average = new LineSeries { Color = color, LineStyle = Styles[line.Slot / Colors.Length % Styles.Length], LineJoin = LineJoin.Round };
                    averages.Add(line, average);
                    peaks.Add(line, new AreaSeries { Color = OxyColor.FromAColor(150, color), Color2 = OxyColors.Transparent, Fill = OxyColor.FromAColor(70, color) });
                }

                AreaSeries peak = peaks[line];
                history.Fill(line, timeAxis.Minimum, Step(minutes), average.Points, peak.Points);
                foreach (DataPoint point in peak.Points)
                {
                    if (point.Y > top)
                        top = point.Y;
                }

                peak.Points2.Clear();
                if (Step(minutes) > 0)
                    peak.Points2.AddRange(average.Points);
                else
                    peak.Points.Clear();

                // The areas go behind all the lines.
                Model.Series.Insert(items.Count, peak);
                Model.Series.Add(average);
                items.Add(new Item { Line = line, Value = Format(line.Current, Card.Unit) });
            }

            double half = Card.Unit == "%" ? 50 : HalfOfTop(top);
            valueAxis.MajorStep = half;
            // A bit more on both sides, so that lines at the limits aren't cut in half.
            valueAxis.Minimum = -half * Edge;
            valueAxis.Maximum = half * (2 + Edge);
            AccessibleDescription = string.Join(", ", items.Select(x => x.Line.Label + " " + x.Value));

            Arrange();
            plot.InvalidatePlot(true);
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (plot != null)
                Arrange();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Look.Round(e.Graphics, ClientRectangle, Scale(10), Color.White, Look.Border);
            if (titleFont == null)
                return;

            TextRenderer.DrawText(e.Graphics, Card.Name, titleFont, new Point(Scale(14), Scale(9)), Look.Text, TextFlags);
            foreach (Item item in items)
            {
                PaintMark(e.Graphics, item);
                TextRenderer.DrawText(e.Graphics, item.Line.Label, labelFont, item.LabelArea, Look.SoftText, TextFlags);
                TextRenderer.DrawText(e.Graphics, item.Value, valueFont, item.ValueArea, Look.Text, TextFlags);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                DisposeFonts();

            base.Dispose(disposing);
        }

        // Keeps small changes from looking like peaks.
        private static double MinTop(string unit)
        {
            switch (unit)
            {
                case "°C":
                    return 95;
                case "Mbit/s":
                    return 0.9;
                case "W":
                    return 9;
                default:
                    return 900;
            }
        }

        private static string Widest(string unit)
        {
            switch (unit)
            {
                case "MHz":
                case "RPM":
                    return Format(1000, unit);
                default:
                    return Format(100, unit);
            }
        }

        private static int TextWidth(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFlags & ~TextFormatFlags.EndEllipsis).Width + 1;

        private static int Ascent(Font font) =>
            (int)Math.Round(font.Size * font.FontFamily.GetCellAscent(font.Style) / font.FontFamily.GetEmHeight(font.Style));

        private int Scale(double size) => (int)Math.Round(size * DeviceDpi / 96);

        /// <summary>Places the values, in as many rows as they need, and the graph below.</summary>
        private void Arrange()
        {
            ApplySize();

            int left = Scale(14);
            int right = Math.Max(left, ClientSize.Width - left);
            int gap = Scale(6);
            int mark = Scale(12);
            int widest = TextWidth(Widest(Card.Unit), valueFont);
            int x = left;
            int y = Scale(9) + titleFont.Height + Scale(1);
            foreach (Item item in items)
            {
                // The values have a fixed width, so that the next ones don't move.
                int value = Math.Max(widest, TextWidth(item.Value, valueFont));
                int label = TextWidth(item.Line.Label, labelFont);
                if (x > left && x + mark + gap + label + gap + value > right)
                {
                    x = left;
                    y += valueFont.Height;
                }

                label = Math.Max(0, Math.Min(label, right - x - mark - gap - gap - value));
                int baseline = y + Ascent(valueFont);
                item.Mark = new Rectangle(x, baseline - mark + Scale(1), mark, mark);
                item.LabelArea = new Rectangle(x + mark + gap, baseline - Ascent(labelFont), label, labelFont.Height);
                item.ValueArea = new Rectangle(item.LabelArea.Right + gap, y, value, valueFont.Height);
                x = item.ValueArea.Right + Scale(12);
            }

            y += valueFont.Height + Scale(2);
            plot.Bounds = new Rectangle(Scale(8), y, Math.Max(0, ClientSize.Width - Scale(16)), Math.Max(0, ClientSize.Height - y - Scale(5)));

            // Fewer time labels if they don't fit.
            int parts = minutes == 5 || minutes == 10 ? 5 : 6;
            timeAxis.MajorStep = minutes * 60 / (plot.Width < Scale(minutes == 1 ? 480 : 320) ? parts / 2.0 : parts);
        }

        private void PaintMark(Graphics graphics, Item item)
        {
            // In as many pieces as the line style: one if solid, two if dashed, three if dotted.
            OxyColor color = Colors[item.Line.Slot % Colors.Length];
            int pieces = item.Line.Slot / Colors.Length % Styles.Length + 1;
            int gap = Scale(2);
            int width = (item.Mark.Width - gap * (pieces - 1)) / pieces;
            using (var brush = new SolidBrush(Color.FromArgb(color.R, color.G, color.B)))
            {
                for (int i = 0; i < pieces; i++)
                    graphics.FillRectangle(brush, item.Mark.X + i * (width + gap), item.Mark.Y, width, item.Mark.Height);
            }
        }

        private void ApplySize()
        {
            bool small = UseSmallText || ClientSize.Width < Scale(480);
            if (dpi != DeviceDpi || isSmall != small)
            {
                dpi = DeviceDpi;
                isSmall = small;

                DisposeFonts();
                titleFont = NewFont(16, FontStyle.Bold);
                labelFont = NewFont(small ? 12 : 13, FontStyle.Regular);
                valueFont = NewFont(small ? 16 : 20, FontStyle.Bold);

                // OxyPlot sets fonts in points, which already follow the DPI of the graphics object.
                using (Graphics graphics = CreateGraphics())
                    Model.DefaultFontSize = 12.0 * dpi / graphics.DpiY;

                // Fixed side margins, so that the graphs line up.
                Model.Padding = new OxyThickness(0, 0, Scale(12), 0);
                Model.PlotMargins = new OxyThickness(Scale(40), double.NaN, 0, double.NaN);
            }

            foreach (LineSeries item in averages.Values)
                item.StrokeThickness = LineWidth * dpi / 96;
            foreach (AreaSeries item in peaks.Values)
                item.StrokeThickness = dpi / 96.0;
        }

        private Font NewFont(int size, FontStyle style) => new Font("Segoe UI", Scale(size), style, GraphicsUnit.Pixel);

        private void DisposeFonts()
        {
            titleFont?.Dispose();
            labelFont?.Dispose();
            valueFont?.Dispose();
        }

        private sealed class Item
        {
            public Line Line { get; set; }

            public string Value { get; set; }

            public Rectangle Mark { get; set; }

            public Rectangle LabelArea { get; set; }

            public Rectangle ValueArea { get; set; }
        }
    }
}
