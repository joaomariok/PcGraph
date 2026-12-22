using System;
using System.Collections.Generic;
using System.Linq;
using OxyPlot;

namespace PcGraph
{
    /// <summary>One line of a graph, with its values in memory.</summary>
    internal sealed class Line
    {
        private readonly float[] values;
        private readonly bool hideZero;
        private int count;
        private bool nonZero;

        public Line(Reading first, int size)
        {
            Key = first.Key;
            Level = first.Level;
            Card = first.Card;
            Color = first.Color;
            hideZero = first.HideZero;
            values = Enumerable.Repeat(float.NaN, size).ToArray();
        }

        public string Key { get; }

        public Level Level { get; }

        public Card Card { get; }

        /// <summary>The preferred slot, or null.</summary>
        public int? Color { get; }

        public string Label { get; set; }

        /// <summary>The last amount of memory, or null.</summary>
        public string Amount { get; set; }

        /// <summary>The last value, or NaN.</summary>
        public float Current { get; private set; } = float.NaN;

        /// <summary>Decides the color. Unique among the lines of the same card. -1 until first shown.</summary>
        public int Slot { get; set; } = -1;

        /// <summary>False if there is nothing to draw in the whole history.</summary>
        public bool IsShown => count > 0 && (nonZero || !hideZero);

        public float this[int index]
        {
            get => values[index];
            set
            {
                if (!float.IsNaN(values[index]))
                    count--;
                if (!float.IsNaN(value))
                    count++;

                values[index] = value;
                Current = value;
                nonZero |= value > 0;
            }
        }
    }

    /// <summary>The last 60 minutes of every line. Used only by the UI thread.</summary>
    internal sealed class History
    {
        // One reading per second for 60 minutes, with some room for gaps.
        private const int Size = 3700;

        // Readings further apart than this, such as after sleep, aren't joined.
        private const double MaxStep = 5;

        private readonly double[] times = new double[Size];
        private readonly List<Line> lines = new List<Line>();
        private int next;
        private int count;

        public IReadOnlyList<Line> Lines => lines;

        /// <summary>Time of the last reading, in seconds.</summary>
        public double Last { get; private set; }

        public static double ToSeconds(DateTime utc) => (double)utc.Ticks / TimeSpan.TicksPerSecond;

        public static DateTime ToLocalTime(double seconds) =>
            new DateTime((long)Math.Round(seconds * 1000) * TimeSpan.TicksPerMillisecond, DateTimeKind.Utc).ToLocalTime();

        public void Add(DateTime utc, IReadOnlyCollection<Reading> readings)
        {
            double time = ToSeconds(utc);
            double step = time - Last;
            if (count > 0 && (step > MaxStep || step < 0))
                AddRow(time, new Reading[0]);

            AddRow(time, readings);
        }

        /// <summary>Replaces the points with the values since a time, and a bit before it so the line reaches the edge.</summary>
        /// <param name="step">Seconds that each point covers, or 0 for one point per reading.</param>
        public void Fill(Line line, double from, double step, List<DataPoint> averages, List<DataPoint> peaks)
        {
            averages.Clear();
            peaks.Clear();

            // Steps start at fixed times, so that the finished points don't change as time passes.
            if (step > 0)
                from = (Math.Floor(from / step) - 1) * step;

            int length = 0;
            while (length < count)
            {
                length++;
                if (times[Index(length)] < from)
                    break;
            }

            double current = 0;
            double time = 0;
            double sum = 0;
            double peak = 0;
            int readings = 0;

            void AddPoint()
            {
                if (readings == 0)
                    return;

                averages.Add(new DataPoint(time / readings, sum / readings));
                peaks.Add(new DataPoint(time / readings, peak));
                time = sum = peak = readings = 0;
            }

            for (int age = length; age > 0; age--)
            {
                int index = Index(age);
                float value = line[index];
                if (float.IsNaN(value))
                {
                    AddPoint();
                    if (averages.Count == 0 || !double.IsNaN(averages[averages.Count - 1].Y))
                    {
                        averages.Add(new DataPoint(times[index], double.NaN));
                        peaks.Add(new DataPoint(times[index], double.NaN));
                    }

                    continue;
                }

                double point = step > 0 ? Math.Floor(times[index] / step) : age;
                if (point != current)
                    AddPoint();

                current = point;
                time += times[index];
                sum += value;
                peak = Math.Max(peak, value);
                readings++;
            }

            AddPoint();
        }

        // Age 1 is the last row.
        private int Index(int age) => (next - age + Size) % Size;

        private int FreeSlot(Line line)
        {
            var used = new HashSet<int>(lines.Where(x => x.Card == line.Card).Select(x => x.Slot));
            if (line.Color != null && !used.Contains(line.Color.Value))
                return line.Color.Value;

            // The first two are for the CPU and the GPU, so use them last.
            int[] order = { 2, 3, 0, 1 };
            return order.Concat(Enumerable.Range(order.Length, used.Count + 1)).First(x => !used.Contains(x));
        }

        private void AddRow(double time, IReadOnlyCollection<Reading> readings)
        {
            times[next] = time;

            Dictionary<string, Reading> pending = readings.ToDictionary(x => x.Key);
            foreach (Line line in lines)
            {
                if (pending.TryGetValue(line.Key, out Reading reading))
                {
                    line.Label = reading.Label;
                    line.Amount = reading.Amount;
                    line[next] = reading.Value;
                    pending.Remove(line.Key);
                }
                else
                {
                    line.Amount = null;
                    line[next] = float.NaN;
                }
            }

            foreach (Reading reading in readings.Where(x => pending.ContainsKey(x.Key)))
                lines.Add(new Line(reading, Size) { Label = reading.Label, Amount = reading.Amount, [next] = reading.Value });

            foreach (Line line in lines.Where(x => x.Slot < 0 && x.IsShown))
                line.Slot = FreeSlot(line);

            next = (next + 1) % Size;
            count = Math.Min(count + 1, Size);
            Last = time;
        }
    }
}
