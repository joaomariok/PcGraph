using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OxyPlot;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class HistoryTests
    {
        private static readonly DateTime Start = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private readonly History history = new History();

        [TestMethod]
        public void Keeps60MinutesAndDropsOlderValues()
        {
            for (int i = 0; i < 2 * 3600; i++)
                Add(i, New("CPU", i));

            List<DataPoint> points = Fill("CPU", 60 * 60);
            Assert.AreEqual(3602, points.Count);
            Assert.AreEqual(3598, points.First().Y);
            Assert.AreEqual(7199, points.Last().Y);
        }

        [TestMethod]
        public void FillReachesTheLeftEdge()
        {
            for (int i = 0; i < 100; i++)
                Add(i * 1.5, New("CPU", i));

            List<DataPoint> points = Fill("CPU", 60);

            double from = history.Last - 60;
            Assert.IsTrue(points[0].X < from && points[1].X >= from);
        }

        [TestMethod]
        public void MissingReadingIsAGap()
        {
            Add(0, New("CPU", 1), New("RAM", 1));
            Add(1, New("RAM", 1));
            Add(2, New("CPU", 3), New("RAM", 1));

            CollectionAssert.AreEqual(new[] { 1, double.NaN, 3 }, Fill("CPU", 60).Select(x => x.Y).ToArray());
        }

        [TestMethod]
        [DataRow(3600)]
        [DataRow(-3600)]
        public void SleepOrClockChangeIsAGap(int seconds)
        {
            Add(0, New("CPU", 1));
            Add(seconds, New("CPU", 2));

            CollectionAssert.AreEqual(
                new[] { 1, double.NaN, 2 },
                Fill("CPU", 2 * 3600).Select(x => x.Y).ToArray());
        }

        [TestMethod]
        public void SlowReadingIsNotAGap()
        {
            Add(0, New("CPU", 1));
            Add(4, New("CPU", 2));

            Assert.AreEqual(2, Fill("CPU", 60).Count);
        }

        [TestMethod]
        public void NewLineStartsWithAGap()
        {
            Add(0, New("CPU", 1));
            Add(1, New("CPU", 1), New("Drive", 5));

            CollectionAssert.AreEqual(new[] { double.NaN, 5 }, Fill("Drive", 60).Select(x => x.Y).ToArray());
        }

        [TestMethod]
        public void HidesLinesThatOnlyRead0()
        {
            Reading Fan(float value) => new Reading { Key = "Fan", Label = "Fan", Unit = "RPM", Value = value, HideZero = true };

            Add(0, Fan(0));
            Assert.IsFalse(Line("Fan").IsShown);

            Add(1, Fan(800));
            Add(2, Fan(0));
            Assert.IsTrue(Line("Fan").IsShown);
        }

        [TestMethod]
        public void ShowsOtherLinesAt0ButNotWithoutValues()
        {
            Add(0, New("GPU", 0), New("CPU", float.NaN));

            Assert.IsTrue(Line("GPU").IsShown);
            Assert.IsFalse(Line("CPU").IsShown);
        }

        [TestMethod]
        public void HidesRemovedDevicesAfter60Minutes()
        {
            Add(0, New("CPU", 1), New("Drive", 5));
            for (int i = 1; i < 3700; i++)
                Add(i, New("CPU", 1));
            Assert.IsTrue(Line("Drive").IsShown);

            Add(3700, New("CPU", 1));
            Assert.IsFalse(Line("Drive").IsShown);
        }

        [TestMethod]
        public void ColorsDoNotChange()
        {
            Add(0, New("CPU", 1), New("Drive", float.NaN), New("RAM", 1));
            Assert.AreEqual(-1, Line("Drive").Slot);

            Add(1, New("CPU", 1), New("Drive", 1), New("RAM", 1));

            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, history.Lines.Select(x => x.Slot).ToArray());
        }

        [TestMethod]
        public void LabelsAndCurrentValuesFollowTheLastReading()
        {
            Add(0, New("Drive", 1));
            Reading renamed = New("Drive", 2);
            renamed.Label = "Drive (A)";
            Add(1, renamed);

            Assert.AreEqual("Drive (A)", Line("Drive").Label);
            Assert.AreEqual(2, Line("Drive").Current);

            Add(2);
            Assert.IsTrue(float.IsNaN(Line("Drive").Current));
        }

        private static Reading New(string key, float value) => new Reading { Key = key, Label = key, Unit = "%", Value = value };

        private void Add(double seconds, params Reading[] readings) => history.Add(Start.AddSeconds(seconds), readings);

        private Line Line(string key) => history.Lines.Single(x => x.Key == key);

        private List<DataPoint> Fill(string key, int seconds)
        {
            var points = new List<DataPoint>();
            history.Fill(Line(key), history.Last - seconds, points);
            return points;
        }
    }
}
