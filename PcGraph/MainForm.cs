using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PcGraph
{
    internal sealed class MainForm : Form
    {
        // The graphs scroll if the window is too small for this.
        private const int MinRowHeight = 150;
        private const int MinWidthFor3 = 960;

        private readonly History history = new History();
        private readonly Settings settings;
        private readonly string settingsPath;
        private readonly bool hasDriver;
        private readonly Button driverButton;
        private readonly TableLayoutPanel grid;
        private readonly Graph[] graphs;
        private Graph[] visible = new Graph[0];
        private int columns;
        private bool wasMinimized;

        public MainForm(string settingsPath, bool hasDriver)
        {
            this.settingsPath = settingsPath;
            this.hasDriver = hasDriver;
            settings = Settings.Load(settingsPath);
            graphs = Card.All.Select(x => new Graph(x) { Dock = DockStyle.Fill, Margin = new Padding(6) }).ToArray();

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "PcGraph";
            Font = SystemFonts.MessageBoxFont;
            BackColor = Look.Back;
            ClientSize = new Size(1200, 820);
            MinimumSize = new Size(800, 480);
            StartPosition = FormStartPosition.CenterScreen;

            // Until the first reading arrives.
            UseWaitCursor = true;

            driverButton = new Button { Text = "Install PawnIO", AutoSize = true, Padding = new Padding(8, 3, 8, 3), Anchor = AnchorStyles.Left, UseVisualStyleBackColor = true };
            // Explorer opens the browser without administrator rights.
            driverButton.Click += (sender, e) => Process.Start("explorer.exe", "https://pawnio.eu");

            var levels = new ChoiceBar("Level");
            levels.Controls.AddRange(Enum.GetValues(typeof(Level)).Cast<Level>()
                .Select(x => NewChoice(x.ToString(), x == settings.Level, () => settings.Level = x)).ToArray());
            var times = new ChoiceBar("Time");
            times.Controls.AddRange(Settings.Times
                .Select(x => NewChoice(x + " min", x == settings.Minutes, () => settings.Minutes = x)).ToArray());

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(16, 9, 0, 3), Font = new Font(Font.FontFamily, 10.5f) };
            bar.Controls.Add(levels);
            bar.Controls.Add(times);
            bar.Controls.Add(driverButton);

            grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 10, 10), AutoScroll = true };
            Controls.Add(grid);
            Controls.Add(bar);
            ResumeLayout(false);
            PerformLayout();

            Draw();
        }

        internal History History => history;

        internal IReadOnlyList<Graph> VisibleGraphs => visible;

        internal int Columns => columns;

        internal bool OffersDriver { get; private set; }

        /// <summary>Receives a reading from the background thread.</summary>
        public void Post(DateTime utc, List<Reading> readings)
        {
            BeginInvoke((Action)(() => Add(utc, readings)));
        }

        internal void Add(DateTime utc, List<Reading> readings)
        {
            history.Add(utc, readings);
            if (readings.Count > 0)
                UseWaitCursor = false;

            Draw();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // Fit small screens.
            Rectangle screen = Screen.FromControl(this).WorkingArea;
            Bounds = Rectangle.Intersect(Bounds, screen);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            bool isMinimized = WindowState == FormWindowState.Minimized;
            if (wasMinimized && !isMinimized)
                Draw();

            wasMinimized = isMinimized;
        }

        protected override void Dispose(bool disposing)
        {
            // Hidden graphs aren't in the window, so it doesn't dispose of them.
            if (disposing)
            {
                foreach (Graph graph in graphs)
                    graph.Dispose();
            }

            base.Dispose(disposing);
        }

        private Control NewChoice(string text, bool isChecked, Action select)
        {
            var choice = new Choice(text) { Checked = isChecked };
            choice.CheckedChanged += (sender, e) =>
            {
                if (choice.Checked)
                {
                    select();
                    Apply();
                }
            };
            return choice;
        }

        private void Apply()
        {
            settings.Save(settingsPath);
            Draw();
        }

        private void Draw()
        {
            OffersDriver = !hasDriver && settings.Level != Level.Basic;
            driverButton.Visible = OffersDriver;

            if (WindowState == FormWindowState.Minimized)
                return;

            ILookup<Card, Line> lines = history.Lines
                .Where(x => x.IsShown && x.Level <= settings.Level)
                .ToLookup(x => x.Card);

            Arrange(graphs.Where(x => lines.Contains(x.Card)).ToArray(), settings.Level == Level.Full && ClientSize.Width >= MinWidthFor3 * DeviceDpi / 96 ? 3 : 2);

            foreach (Graph graph in visible)
                graph.Draw(history, lines[graph.Card], settings.Minutes);
        }

        private void Arrange(Graph[] wanted, int wantedColumns)
        {
            if (wantedColumns == columns && wanted.SequenceEqual(visible))
                return;

            visible = wanted;
            columns = wantedColumns;
            int rows = (visible.Length + columns - 1) / columns;
            grid.AutoScrollMinSize = new Size(0, rows * MinRowHeight * DeviceDpi / 96);

            grid.SuspendLayout();
            grid.Controls.Clear();
            grid.ColumnStyles.Clear();
            grid.RowStyles.Clear();
            grid.ColumnCount = columns;
            grid.RowCount = Math.Max(1, rows);
            for (int i = 0; i < columns; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));

            for (int i = 0; i < rows; i++)
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));

            for (int i = 0; i < visible.Length; i++)
            {
                visible[i].UseSmallText = columns > 2;
                grid.Controls.Add(visible[i], i % columns, i / columns);

                // The last graph takes the rest of the row.
                grid.SetColumnSpan(visible[i], i == visible.Length - 1 ? columns - i % columns : 1);
            }

            grid.ResumeLayout();
        }
    }
}
