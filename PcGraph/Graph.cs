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

        // After the last color, start again with another line style.
        private static readonly LineStyle[] Styles = { LineStyle.Solid, LineStyle.Dash, LineStyle.Dot };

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
                MajorGridlineStyle = LineStyle.Solid
            };

            Model = new PlotModel { DefaultFont = "Segoe UI", PlotAreaBorderThickness = new OxyThickness(0) };
            foreach (LinearAxis axis in new[] { timeAxis, valueAxis })
            {
                axis.TickStyle = OxyPlot.Axes.TickStyle.None;
                Model.Axes.Add(axis);
            }

            // No zoom or pan: the time buttons set the range.
            var controller = new PlotController();
            controller.UnbindAll();
            plot = new PlotView { Controller = controller, TabStop = false, Model = Model };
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
            Look look = Look.Current;
            BackColor = look.Back;
            plot.BackColor = look.Card;
            timeAxis.TextColor = valueAxis.TextColor = look.SoftText.ToOxyColor();
            valueAxis.MajorGridlineColor = look.Grid.ToOxyColor();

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
                    average = new LineSeries { LineStyle = Styles[line.Slot / look.Lines.Length % Styles.Length], LineJoin = LineJoin.Round };
                    averages.Add(line, average);
                    peaks.Add(line, new AreaSeries { Color2 = OxyColors.Transparent });
                }

                AreaSeries peak = peaks[line];
                OxyColor color = LineColor(line).ToOxyColor();
                average.Color = color;
                peak.Color = OxyColor.FromAColor(150, color);
                peak.Fill = OxyColor.FromAColor(70, color);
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
                items.Add(new Item { Line = line, Value = Format(line.Current, Card.Unit), Amount = line.Amount });
            }

            double half = Card.Unit == "%" ? 50 : HalfOfTop(top);
            valueAxis.MajorStep = half;
            // A bit more on both sides, so that lines at the limits aren't cut in half.
            valueAxis.Minimum = -half * Edge;
            valueAxis.Maximum = half * (2 + Edge);
            AccessibleDescription = string.Join(", ", items.Select(x => x.Line.Label + " " + x.Value + (x.Amount == null ? "" : " (" + x.Amount + ")")));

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
            Look look = Look.Current;
            Look.Round(e.Graphics, ClientRectangle, Scale(10), look.Card, look.Border);
            if (titleFont == null)
                return;

            TextRenderer.DrawText(e.Graphics, Card.Name, titleFont, new Point(Scale(14), Scale(9)), look.Text, TextFlags);
            foreach (Item item in items)
            {
                PaintMark(e.Graphics, item);
                TextRenderer.DrawText(e.Graphics, item.Line.Label, labelFont, item.LabelArea, look.SoftText, TextFlags);
                TextRenderer.DrawText(e.Graphics, item.Value, valueFont, item.ValueArea, look.Text, TextFlags);
                if (item.AmountArea.Width > 0)
                    TextRenderer.DrawText(e.Graphics, item.Amount, labelFont, item.AmountArea, look.SoftText, TextFlags);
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

        private static Color LineColor(Line line) => Look.Current.Lines[line.Slot % Look.Current.Lines.Length];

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
                int amount = item.Amount == null ? 0 : TextWidth(item.Amount, labelFont);

                // The label matters more than the amount, if the card is too narrow for both.
                if (left + mark + gap + label + gap + value + gap + amount > right)
                    amount = 0;

                int extra = amount > 0 ? gap + amount : 0;
                if (x > left && x + mark + gap + label + gap + value + extra > right)
                {
                    x = left;
                    y += valueFont.Height;
                }

                label = Math.Max(0, Math.Min(label, right - x - mark - gap - gap - value));
                int baseline = y + Ascent(valueFont);
                item.Mark = new Rectangle(x, baseline - mark + Scale(1), mark, mark);
                item.LabelArea = new Rectangle(x + mark + gap, baseline - Ascent(labelFont), label, labelFont.Height);
                item.ValueArea = new Rectangle(item.LabelArea.Right + gap, y, value, valueFont.Height);
                item.AmountArea = new Rectangle(item.ValueArea.Right + gap, item.LabelArea.Y, amount, labelFont.Height);
                x = item.ValueArea.Right + extra + Scale(12);
            }

            y += valueFont.Height + Scale(2);
            plot.Bounds = new Rectangle(Scale(8), y, Math.Max(0, ClientSize.Width - Scale(16)), Math.Max(0, ClientSize.Height - y - Scale(5)));

            // Half of a time label, so that the last one isn't cut off.
            Model.Padding = new OxyThickness(0, 0, Scale(minutes == 1 ? 24 : 16), 0);

            // Fewer time labels if they don't fit.
            int parts = minutes == 5 || minutes == 10 ? 5 : 6;
            timeAxis.MajorStep = minutes * 60 / (plot.Width < Scale(minutes == 1 ? 480 : 320) ? parts / 2.0 : parts);
        }

        private void PaintMark(Graphics graphics, Item item)
        {
            // In as many pieces as the line style: one if solid, two if dashed, three if dotted.
            int pieces = item.Line.Slot / Look.Current.Lines.Length % Styles.Length + 1;
            int gap = Scale(2);
            int width = (item.Mark.Width - gap * (pieces - 1)) / pieces;
            using (var brush = new SolidBrush(LineColor(item.Line)))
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

                // Fixed side margins, so that the graphs line up. See Arrange for the right one.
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

            public string Amount { get; set; }

            public Rectangle Mark { get; set; }

            public Rectangle LabelArea { get; set; }

            public Rectangle ValueArea { get; set; }

            /// <summary>Empty if there is no amount, or no room for it.</summary>
            public Rectangle AmountArea { get; set; }
        }
    }
}
