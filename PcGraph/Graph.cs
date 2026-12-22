using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Legends;
using OxyPlot.Series;
using OxyPlot.WindowsForms;

namespace PcGraph
{
    /// <summary>The graph of one unit.</summary>
    internal sealed class Graph : PlotView
    {
        private const double FontSize = 11.25;
        private const double LineWidth = 1.5;
        private const double LeftMargin = 58;

        // As wide as a digit.
        private const char FigureSpace = (char)0x2007;

        private static readonly OxyColor TextColor = OxyColor.FromRgb(0x40, 0x40, 0x40);
        private static readonly OxyColor GridColor = OxyColor.FromRgb(0xE6, 0xE6, 0xE6);

        // In an order that keeps neighbors distinguishable for color blind people.
        private static readonly OxyColor[] Colors =
        {
            OxyColor.FromRgb(0x25, 0x7D, 0xE0),
            OxyColor.FromRgb(0xF4, 0x72, 0x30),
            OxyColor.FromRgb(0x00, 0xB8, 0x94),
            OxyColor.FromRgb(0xF2, 0xA6, 0x00),
            OxyColor.FromRgb(0xEE, 0x7F, 0xAC),
            OxyColor.FromRgb(0x00, 0x8A, 0x17),
            OxyColor.FromRgb(0x6A, 0x4C, 0xE2),
            OxyColor.FromRgb(0xEC, 0x46, 0x47)
        };

        // After the last color, start again with another line style.
        private static readonly LineStyle[] Styles = { LineStyle.Solid, LineStyle.Dash, LineStyle.Dot };

        private readonly Dictionary<Line, LineSeries> series = new Dictionary<Line, LineSeries>();
        private readonly PlotModel model;
        private readonly Legend legend;
        private readonly LinearAxis timeAxis;
        private readonly LinearAxis valueAxis;
        private string timeFormat = "HH:mm";
        private int dpi;

        public Graph(string unit)
        {
            Unit = unit;
            BackColor = Color.White;
            AccessibleName = unit;

            // No zoom or pan: the time list sets the range.
            var controller = new PlotController();
            controller.UnbindAll();
            Controller = controller;

            timeAxis = new LinearAxis
            {
                Position = AxisPosition.Bottom,
                LabelFormatter = x => History.ToLocalTime(x).ToString(timeFormat)
            };
            valueAxis = new LinearAxis
            {
                Position = AxisPosition.Left,
                Title = unit,
                Minimum = 0,
                Maximum = MinTop(unit)
            };
            if (unit == "%")
                valueAxis.MajorStep = 25;

            foreach (LinearAxis axis in new[] { timeAxis, valueAxis })
            {
                axis.MajorGridlineStyle = LineStyle.Solid;
                axis.MajorGridlineColor = GridColor;
                axis.TickStyle = TickStyle.None;
                axis.TextColor = TextColor;
                axis.TitleColor = TextColor;
            }

            legend = new Legend
            {
                LegendPlacement = LegendPlacement.Outside,
                LegendPosition = LegendPosition.TopLeft,
                LegendOrientation = LegendOrientation.Horizontal,
                LegendTextColor = TextColor
            };

            model = new PlotModel { DefaultFont = "Segoe UI", PlotAreaBorderColor = GridColor };
            model.Axes.Add(timeAxis);
            model.Axes.Add(valueAxis);
            model.Legends.Add(legend);
            Model = model;
        }

        public string Unit { get; }

        /// <summary>Text of a value with a fixed width, so that the legend doesn't move.</summary>
        public static string Format(float value, string unit)
        {
            string text = float.IsNaN(value) ? "–" : value.ToString(unit == "Mbit/s" ? "0.0" : "0");
            int width = unit == "MHz" || unit == "RPM" || unit == "Mbit/s" ? 4 : 3;
            return text.PadLeft(width, FigureSpace) + " " + unit;
        }

        public void Draw(History history, IEnumerable<Line> lines, int minutes)
        {
            if (dpi != DeviceDpi)
                ApplyDpi();

            timeAxis.Maximum = history.Last;
            timeAxis.Minimum = history.Last - minutes * 60;
            timeAxis.MajorStep = minutes * 60 / (minutes == 5 || minutes == 10 ? 5 : 6);
            timeFormat = minutes == 1 ? "HH:mm:ss" : "HH:mm";

            double top = MinTop(Unit) / 1.1;
            model.Series.Clear();
            foreach (Line line in lines)
            {
                if (!series.TryGetValue(line, out LineSeries item))
                {
                    item = NewSeries(line.Slot);
                    series.Add(line, item);
                }

                item.Title = line.Label + " " + Format(line.Current, Unit);
                history.Fill(line, timeAxis.Minimum, item.Points);
                foreach (DataPoint point in item.Points)
                {
                    if (point.Y > top)
                        top = point.Y;
                }

                model.Series.Add(item);
            }

            valueAxis.Maximum = Unit == "%" ? 100 : top * 1.1;
            InvalidatePlot(true);
        }

        // Keeps small changes from looking like peaks.
        private static double MinTop(string unit)
        {
            switch (unit)
            {
                case "%":
                case "°C":
                    return 100;
                case "Mbit/s":
                    return 1;
                case "W":
                    return 10;
                default:
                    return 1000;
            }
        }

        private LineSeries NewSeries(int slot)
        {
            return new LineSeries
            {
                Color = Colors[slot % Colors.Length],
                LineStyle = Styles[slot / Colors.Length % Styles.Length],
                StrokeThickness = LineWidth * dpi / 96,
                Decimator = Decimator.Decimate
            };
        }

        private void ApplyDpi()
        {
            dpi = DeviceDpi;
            double scale = dpi / 96.0;

            // OxyPlot sets fonts in points, which already follow the DPI of the graphics object.
            using (Graphics graphics = CreateGraphics())
                model.DefaultFontSize = FontSize * dpi / graphics.DpiY;

            // Fixed side margins, so that the graphs line up.
            model.Padding = new OxyThickness(8 * scale, 4 * scale, 28 * scale, 4 * scale);
            model.PlotMargins = new OxyThickness(LeftMargin * scale, double.NaN, 0, double.NaN);
            legend.LegendPadding = 0;
            legend.LegendMargin = 4 * scale;
            legend.LegendSymbolLength = 16 * scale;
            legend.LegendItemSpacing = 16 * scale;
            valueAxis.IntervalLength = 40 * scale;

            foreach (LineSeries item in series.Values)
                item.StrokeThickness = LineWidth * scale;
        }
    }
}
