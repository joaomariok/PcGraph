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
        private const float FirstRowExtra = 0.5f;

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
            graphs = Rules.Units.Select(x => new Graph(x) { Dock = DockStyle.Fill, Margin = Padding.Empty }).ToArray();

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "PcGraph";
            Font = SystemFonts.MessageBoxFont;
            BackColor = Color.White;
            ClientSize = new Size(1200, 820);
            MinimumSize = new Size(560, 400);
            StartPosition = FormStartPosition.CenterScreen;

            // Until the first reading arrives.
            UseWaitCursor = true;

            driverButton = new Button { Text = "Install PawnIO", AutoSize = true, Margin = new Padding(12, 3, 3, 3) };
            // Explorer opens the browser without administrator rights.
            driverButton.Click += (sender, e) => Process.Start("explorer.exe", "https://pawnio.eu");

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 2) };
            bar.Controls.AddRange(Enum.GetValues(typeof(Level)).Cast<Level>().Select(NewLevelButton).ToArray());
            bar.Controls.Add(NewTimeList());
            bar.Controls.Add(driverButton);

            grid = new TableLayoutPanel { Dock = DockStyle.Fill };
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

        private Control NewLevelButton(Level level)
        {
            var button = new RadioButton
            {
                Text = level.ToString(),
                Appearance = Appearance.Button,
                AutoSize = true,
                Margin = new Padding(0, 3, 0, 3),
                Checked = level == settings.Level
            };
            button.CheckedChanged += (sender, e) =>
            {
                if (button.Checked)
                {
                    settings.Level = level;
                    Apply();
                }
            };
            return button;
        }

        private Control NewTimeList()
        {
            var list = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 80,
                Margin = new Padding(12, 4, 0, 3),
                AccessibleName = "Time"
            };
            list.Items.AddRange(Settings.Times.Select(x => (object)(x + " min")).ToArray());
            list.SelectedIndex = Array.IndexOf(Settings.Times, settings.Minutes);
            list.SelectedIndexChanged += (sender, e) =>
            {
                settings.Minutes = Settings.Times[list.SelectedIndex];
                Apply();
            };
            return list;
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

            ILookup<string, Line> lines = history.Lines
                .Where(x => x.IsShown && x.Level <= settings.Level)
                .ToLookup(x => x.Unit);

            Arrange(graphs.Where(x => lines.Contains(x.Unit)).ToArray(), settings.Level == Level.Full ? 2 : 1);

            foreach (Graph graph in visible)
                graph.Draw(history, lines[graph.Unit], settings.Minutes);
        }

        private void Arrange(Graph[] wanted, int wantedColumns)
        {
            if (wantedColumns == columns && wanted.SequenceEqual(visible))
                return;

            visible = wanted;
            columns = wantedColumns;
            int rows = (visible.Length + columns - 1) / columns;

            grid.SuspendLayout();
            grid.Controls.Clear();
            grid.ColumnStyles.Clear();
            grid.RowStyles.Clear();
            grid.ColumnCount = columns;
            grid.RowCount = Math.Max(1, rows);
            for (int i = 0; i < columns; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));

            // The first row has the graph with the most lines, so it gets more space.
            float share = 100f / (rows + FirstRowExtra);
            for (int i = 0; i < rows; i++)
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, i == 0 ? share * (1 + FirstRowExtra) : share));

            for (int i = 0; i < visible.Length; i++)
            {
                grid.Controls.Add(visible[i], i % columns, i / columns);

                // The last graph takes the whole row if it is alone there.
                bool isAlone = i == visible.Length - 1 && i % columns == 0;
                grid.SetColumnSpan(visible[i], isAlone ? columns : 1);
            }

            grid.ResumeLayout();
        }
    }
}
