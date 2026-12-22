using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OxyPlot.Axes;
using OxyPlot.Series;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class FormTests
    {
        private string path;
        private DateTime time = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        [TestInitialize]
        public void SetPath() => path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

        [TestCleanup]
        public void DeleteFile() => File.Delete(path);

        [STATestMethod]
        public void EachLevelShowsItsGraphs()
        {
            using (MainForm form = Open())
            {
                Add(form, 3);
                AssertGraphs(form, 1, "%", "Mbit/s");

                Pick(form, "Medium");
                AssertGraphs(form, 1, "%", "Mbit/s", "°C");

                Pick(form, "Full");
                AssertGraphs(form, 2, "%", "Mbit/s", "°C", "W", "MHz", "RPM");

                Pick(form, "Basic");
                AssertGraphs(form, 1, "%", "Mbit/s");
            }
        }

        [STATestMethod]
        public void HidesGraphsWithoutSensors()
        {
            using (MainForm form = Open())
            {
                Pick(form, "Full");
                AssertGraphs(form, 2);

                form.Add(time, new List<Reading> { New(Level.Basic, "CPU", "%", 1), New(Level.Full, "CPU clock", "MHz", 1) });
                AssertGraphs(form, 2, "%", "MHz");
            }
        }

        [STATestMethod]
        public void SwitchingKeepsTheHistory()
        {
            using (MainForm form = Open())
            {
                Add(form, 120);
                foreach (string level in new[] { "Full", "Medium", "Basic", "Full" })
                {
                    Pick(form, level);
                    for (int i = 0; i < 5; i++)
                        TimeList(form).SelectedIndex = i;
                }

                // Includes the lines that weren't visible at first.
                foreach (Graph graph in form.VisibleGraphs)
                    Assert.IsTrue(graph.Model.Series.Cast<LineSeries>().All(x => x.Points.Count == 120), graph.Unit);
            }
        }

        [STATestMethod]
        public void AllGraphsShareTheSelectedTime()
        {
            using (MainForm form = Open())
            {
                Add(form, 3);
                Pick(form, "Full");
                int[] minutes = { 1, 5, 10, 30, 60 };
                for (int i = 0; i < minutes.Length; i++)
                {
                    TimeList(form).SelectedIndex = i;
                    foreach (Graph graph in form.VisibleGraphs)
                    {
                        Axis axis = TimeAxis(graph);
                        Assert.AreEqual(form.History.Last, axis.Maximum);
                        Assert.AreEqual(minutes[i] * 60, axis.Maximum - axis.Minimum);
                    }
                }
            }
        }

        [STATestMethod]
        public void PercentGoesFrom0To100()
        {
            using (MainForm form = Open())
            {
                Add(form, 3);
                Axis axis = form.VisibleGraphs[0].Model.Axes.Single(x => x.Position == AxisPosition.Left);

                Assert.AreEqual(0, axis.Minimum);
                Assert.AreEqual(100, axis.Maximum);
            }
        }

        [STATestMethod]
        public void LegendHasLabelsAndCurrentValues()
        {
            using (MainForm form = Open())
            {
                form.Add(time, new List<Reading> { New(Level.Basic, "CPU", "%", 100), New(Level.Basic, "Download", "Mbit/s", float.NaN), New(Level.Basic, "Upload", "Mbit/s", 12.34f) });

                Assert.AreEqual("CPU 100 %", form.VisibleGraphs[0].Model.Series.Single().Title);
                Assert.AreEqual("Upload " + 12.3 + " Mbit/s", form.VisibleGraphs[1].Model.Series.Single().Title);
            }
        }

        [STATestMethod]
        public void RemembersLevelAndTime()
        {
            using (MainForm form = Open())
            {
                Assert.IsTrue(LevelButton(form, "Basic").Checked);
                Assert.AreEqual("10 min", TimeList(form).Text);

                Pick(form, "Full");
                TimeList(form).SelectedIndex = 4;
            }

            using (MainForm form = Open())
            {
                Assert.IsTrue(LevelButton(form, "Full").Checked);
                Assert.AreEqual("60 min", TimeList(form).Text);
            }
        }

        [STATestMethod]
        public void OffersTheDriverOnlyWhenMissing()
        {
            foreach (bool hasDriver in new[] { true, false })
            {
                using (var form = new MainForm(path, hasDriver))
                {
                    Pick(form, "Basic");
                    Assert.IsFalse(form.OffersDriver);
                    Pick(form, "Medium");
                    Assert.AreEqual(!hasDriver, form.OffersDriver);
                    Pick(form, "Full");
                    Assert.AreEqual(!hasDriver, form.OffersDriver);
                }
            }
        }

        [STATestMethod]
        public void DoesNotDrawWhileMinimized()
        {
            using (MainForm form = Open())
            {
                Add(form, 2);
                double before = TimeAxis(form.VisibleGraphs[0]).Maximum;

                form.WindowState = FormWindowState.Minimized;
                Add(form, 2);
                Assert.AreEqual(before, TimeAxis(form.VisibleGraphs[0]).Maximum);
                Assert.AreEqual(before + 2, form.History.Last);

                form.WindowState = FormWindowState.Normal;
                Add(form, 1);
                Assert.AreEqual(before + 3, TimeAxis(form.VisibleGraphs[0]).Maximum);
            }
        }

        private static Reading New(Level level, string label, string unit, float value) =>
            new Reading { Key = label, Level = level, Label = label, Unit = unit, Value = value };

        private static Axis TimeAxis(Graph graph) => graph.Model.Axes.Single(x => x.Position == AxisPosition.Bottom);

        private static void AssertGraphs(MainForm form, int columns, params string[] units)
        {
            CollectionAssert.AreEqual(units, form.VisibleGraphs.Select(x => x.Unit).ToArray());
            Assert.AreEqual(columns, form.Columns);
        }

        private static IEnumerable<Control> All(Control parent) =>
            parent.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x)));

        private static RadioButton LevelButton(Control form, string level) => All(form).OfType<RadioButton>().Single(x => x.Text == level);

        private static ComboBox TimeList(Control form) => All(form).OfType<ComboBox>().Single();

        private static void Pick(Control form, string level) => LevelButton(form, level).Checked = true;

        private MainForm Open() => new MainForm(path, true);

        private void Add(MainForm form, int seconds)
        {
            for (int i = 0; i < seconds; i++)
            {
                form.Add(time, new List<Reading>
                {
                    New(Level.Basic, "CPU", "%", 10),
                    New(Level.Basic, "Download", "Mbit/s", 1),
                    New(Level.Medium, "CPU temp", "°C", 50),
                    New(Level.Full, "CPU power", "W", 60),
                    New(Level.Full, "CPU clock", "MHz", 4000),
                    New(Level.Full, "Fan #1", "RPM", 900)
                });
                time = time.AddSeconds(1);
            }
        }
    }
}
