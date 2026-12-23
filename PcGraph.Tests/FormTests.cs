using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OxyPlot.Axes;
using OxyPlot.Series;
using OxyPlot.WindowsForms;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class FormTests
    {
        private const int WmSettingChange = 0x1A;

        private string path;
        private bool isWindowsDark;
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
                AssertGraphs(form, 2, "CPU", "Network");

                Pick(form, "Medium");
                AssertGraphs(form, 2, "CPU", "Network", "Temperature");

                Pick(form, "Full");
                AssertGraphs(form, 3, "CPU", "Network", "Temperature", "Power", "Clock", "Fans");

                Pick(form, "Basic");
                AssertGraphs(form, 2, "CPU", "Network");
            }
        }

        [STATestMethod]
        public void HidesGraphsWithoutSensors()
        {
            using (MainForm form = Open())
            {
                Pick(form, "Full");
                AssertGraphs(form, 3);

                form.Add(time, new List<Reading> { New(Level.Basic, "Use", Card.Cpu, 1), New(Level.Full, "CPU", Card.Clock, 1) });
                AssertGraphs(form, 3, "CPU", "Clock");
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
                    foreach (int minutes in Settings.Times)
                        Pick(form, minutes + " min");
                }

                // Includes the lines that weren't visible at first. One point covers 30 seconds.
                foreach (Graph graph in form.VisibleGraphs)
                    Assert.HasCount(4, Lines(graph).Single().Points, graph.Card.Name);
            }
        }

        [STATestMethod]
        public void AllGraphsShareTheSelectedTime()
        {
            using (MainForm form = Open())
            {
                Add(form, 3);
                Pick(form, "Full");
                foreach (int minutes in new[] { 1, 5, 10, 30, 60 })
                {
                    Pick(form, minutes + " min");
                    foreach (Graph graph in form.VisibleGraphs)
                    {
                        Axis axis = TimeAxis(graph);
                        Assert.AreEqual(form.History.Last, axis.Maximum);
                        Assert.AreEqual(minutes * 60, axis.Maximum - axis.Minimum);
                    }
                }
            }
        }

        [STATestMethod]
        public void TimeLabelsFitAtTheRightEdge()
        {
            using (MainForm form = Open())
            using (Graphics graphics = form.CreateGraphics())
            using (var context = new GraphicsRenderContext(graphics))
            {
                form.Show();
                Pick(form, "Full");
                Add(form, 3);
                foreach (int minutes in Settings.Times)
                {
                    Pick(form, minutes + " min");
                    foreach (Graph graph in form.VisibleGraphs)
                    {
                        All(graph).Single().Refresh();
                        Axis axis = TimeAxis(graph);
                        double width = context.MeasureText(axis.FormatValue(axis.Maximum), graph.Model.DefaultFont, graph.Model.DefaultFontSize, OxyPlot.FontWeights.Normal).Width;

                        // The labels are centered on their time.
                        Assert.IsLessThanOrEqualTo(graph.Model.Width, graph.Model.PlotArea.Right + width / 2, minutes + " min, " + graph.Card.Name);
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

                // Plus the small space at the edges.
                Assert.AreEqual(0, axis.Minimum, 50 * Graph.Edge);
                Assert.AreEqual(100, axis.Maximum, 50 * Graph.Edge);
            }
        }

        [STATestMethod]
        public void ShowsLabelsAndCurrentValues()
        {
            using (MainForm form = Open())
            {
                Pick(form, "Medium");
                form.Add(time, new List<Reading>
                {
                    New(Level.Basic, "Use", Card.Cpu, 100),
                    New(Level.Medium, "Busiest core", Card.Cpu, float.NaN),
                    New(Level.Medium, "CPU", Card.Temperature, 50),
                    New(Level.Basic, "Upload", Card.Network, 12.34f)
                });
                form.Add(time.AddSeconds(1), new List<Reading> { New(Level.Basic, "Use", Card.Cpu, 100), New(Level.Basic, "Upload", Card.Network, 12.34f) });

                CollectionAssert.AreEqual(
                    new[] { "Use 100 %", "Upload " + 12.3 + " Mbit/s", "CPU – °C" },
                    form.VisibleGraphs.Select(x => x.AccessibleDescription).ToArray());
            }
        }

        [STATestMethod]
        public void ShowsTheAmountOfMemory()
        {
            using (MainForm form = Open())
            {
                Reading reading = New(Level.Basic, "Use", Card.Memory, 67);
                reading.Amount = "21.2 of 31.8 GB";
                form.Add(time, new List<Reading> { reading });

                Assert.AreEqual("Use 67 % (21.2 of 31.8 GB)", form.VisibleGraphs.Single().AccessibleDescription);
            }
        }

        [STATestMethod]
        public void PeaksStayVisibleInLongTimes()
        {
            using (MainForm form = Open())
            {
                for (int i = 0; i < 60; i++)
                    form.Add(time.AddSeconds(i), new List<Reading> { New(Level.Basic, "Download", Card.Network, i == 30 ? 90 : 0) });
                Graph graph = form.VisibleGraphs.Single();

                foreach (string text in new[] { "5 min", "10 min", "30 min", "60 min" })
                {
                    Pick(form, text);
                    Assert.AreEqual(90, graph.Model.Series.OfType<AreaSeries>().Single().Points.Max(x => x.Y), text);
                    Assert.IsLessThan(90, Lines(graph).Single().Points.Max(x => x.Y), text);
                    Assert.IsGreaterThan(90, graph.Model.Axes.Single(x => x.Position == AxisPosition.Left).Maximum, text);
                }

                Pick(form, "1 min");
                Assert.IsEmpty(graph.Model.Series.OfType<AreaSeries>().Single().Points);
                Assert.HasCount(60, Lines(graph).Single().Points);
            }
        }

        [TestMethod]
        [DataRow(0.9, 0.5)]
        [DataRow(34.8, 20)]
        [DataRow(95, 50)]
        [DataRow(1186, 750)]
        [DataRow(4900, 3000)]
        [DataRow(1900, 1000)]
        [DataRow(1950, 1500)]
        public void AxisEndsAtARoundNumber(double value, double expected)
        {
            Assert.AreEqual(expected, Graph.HalfOfTop(value), 1e-9);
        }

        [STATestMethod]
        public void SmallWindowsScrollInsteadOfHidingGraphs()
        {
            using (MainForm form = Open())
            {
                form.Show();
                Pick(form, "Full");
                Add(form, 3);
                form.Size = form.MinimumSize;
                Add(form, 1);

                Assert.AreEqual(2, form.Columns);
                foreach (Graph graph in form.VisibleGraphs)
                    Assert.IsGreaterThan(50, All(graph).Single().Height, graph.Card.Name);
            }
        }

        [STATestMethod]
        public void RemembersLevelAndTime()
        {
            using (MainForm form = Open())
            {
                Assert.IsTrue(Button(form, "Basic").Checked);
                Assert.IsTrue(Button(form, "10 min").Checked);

                Pick(form, "Full");
                Pick(form, "60 min");
            }

            using (MainForm form = Open())
            {
                Assert.IsTrue(Button(form, "Full").Checked);
                Assert.IsTrue(Button(form, "60 min").Checked);
            }
        }

        [STATestMethod]
        public void SwitchingTheThemeKeepsTheHistoryAndIsRemembered()
        {
            using (MainForm form = Open())
            {
                Add(form, 3);
                Pick(form, "1 min");
                AssertTheme(form, Look.Light);

                ThemeList(form).Menu.Items[2].PerformClick();
                Assert.AreEqual("Theme: Dark", ThemeList(form).Text);
                AssertTheme(form, Look.Dark);
                Assert.HasCount(3, Lines(form.VisibleGraphs[0]).Single().Points);
            }

            using (MainForm form = Open())
            {
                Add(form, 1);
                Assert.AreEqual(Theme.Dark, ThemeList(form).SelectedItem);
                AssertTheme(form, Look.Dark);
            }
        }

        [STATestMethod]
        public void OnlyTheSystemThemeFollowsWindows()
        {
            using (MainForm form = Open())
            {
                Add(form, 1);
                AssertTheme(form, Look.Light);

                isWindowsDark = true;
                SendMessage(form.Handle, WmSettingChange, IntPtr.Zero, IntPtr.Zero);
                AssertTheme(form, Look.Dark);

                ThemeList(form).SelectedItem = Theme.Light;
                SendMessage(form.Handle, WmSettingChange, IntPtr.Zero, IntPtr.Zero);
                AssertTheme(form, Look.Light);

                ThemeList(form).SelectedItem = Theme.System;
                AssertTheme(form, Look.Dark);
            }
        }

        [STATestMethod]
        public void OffersTheDriverOnlyWhenMissing()
        {
            foreach (bool hasDriver in new[] { true, false })
            {
                using (var form = new MainForm(path, hasDriver, () => false))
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

        private static Reading New(Level level, string label, Card card, float value) =>
            new Reading { Key = card.Name + label, Level = level, Label = label, Card = card, Value = value };

        private static Axis TimeAxis(Graph graph) => graph.Model.Axes.Single(x => x.Position == AxisPosition.Bottom);

        private static void AssertGraphs(MainForm form, int columns, params string[] names)
        {
            CollectionAssert.AreEqual(names, form.VisibleGraphs.Select(x => x.Card.Name).ToArray());
            Assert.AreEqual(columns, form.Columns);
        }

        private static IEnumerable<Control> All(Control parent) =>
            parent.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x)));

        private static RadioButton Button(Control form, string text) => All(form).OfType<RadioButton>().Single(x => x.Text == text);

        private static IEnumerable<LineSeries> Lines(Graph graph) => graph.Model.Series.OfType<LineSeries>().Where(x => !(x is AreaSeries));

        private static Dropdown ThemeList(Control form) => All(form).OfType<Dropdown>().Single();

        private static void AssertTheme(MainForm form, Look look)
        {
            Assert.AreEqual(look.Back, form.BackColor);
            Assert.AreEqual(look.Lines[2].ToOxyColor(), Lines(form.VisibleGraphs[0]).First().Color);
            Assert.AreEqual(look.SoftText.ToOxyColor(), TimeAxis(form.VisibleGraphs[0]).TextColor);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr first, IntPtr second);

        private static void Pick(Control form, string text) => Button(form, text).Checked = true;

        private MainForm Open() => new MainForm(path, true, () => isWindowsDark);

        private void Add(MainForm form, int seconds)
        {
            for (int i = 0; i < seconds; i++)
            {
                form.Add(time, new List<Reading>
                {
                    New(Level.Basic, "Use", Card.Cpu, 10),
                    New(Level.Basic, "Download", Card.Network, 1),
                    New(Level.Medium, "CPU", Card.Temperature, 50),
                    New(Level.Full, "CPU", Card.Power, 60),
                    New(Level.Full, "CPU", Card.Clock, 4000),
                    New(Level.Full, "Fan #1", Card.Fans, 900)
                });
                time = time.AddSeconds(1);
            }
        }
    }
}
