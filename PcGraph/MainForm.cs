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

        private const int WmSettingChange = 0x1A;

        private readonly History history = new History();
        private readonly Settings settings;
        private readonly string settingsPath;
        private readonly bool hasDriver;
        private readonly Func<bool> isWindowsDark;
        private readonly BarButton driverButton;
        private readonly Dropdown themeList;
        private readonly TableLayoutPanel grid;
        private readonly Graph[] graphs;
        private Graph[] visible = new Graph[0];
        private int columns;
        private bool wasMinimized;

        public MainForm(string settingsPath, bool hasDriver, Func<bool> isWindowsDark)
        {
            this.isWindowsDark = isWindowsDark;
            this.settingsPath = settingsPath;
            this.hasDriver = hasDriver;
            settings = Settings.Load(settingsPath);
            graphs = Card.All.Select(x => new Graph(x) { Dock = DockStyle.Fill, Margin = new Padding(6) }).ToArray();

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "PcGraph";
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(1200, 820);
            MinimumSize = new Size(800, 480);
            StartPosition = FormStartPosition.CenterScreen;

            // Until the first reading arrives.
            UseWaitCursor = true;

            driverButton = new BarButton { Text = "Install PawnIO" };
            // Explorer opens the browser without administrator rights.
            driverButton.Click += (sender, e) => Process.Start("explorer.exe", "https://pawnio.eu");

            var levels = new ChoiceBar("Level");
            levels.Controls.AddRange(Enum.GetValues(typeof(Level)).Cast<Level>()
                .Select(x => NewChoice(x.ToString(), x == settings.Level, () => settings.Level = x)).ToArray());
            var times = new ChoiceBar("Time");
            times.Controls.AddRange(Settings.Times
                .Select(x => NewChoice(x + " min", x == settings.Minutes, () => settings.Minutes = x)).ToArray());

            themeList = new Dropdown("Theme", Enum.GetValues(typeof(Theme)).Cast<object>(), settings.Theme) { Anchor = AnchorStyles.Top };
            themeList.SelectedItemChanged += (sender, e) =>
            {
                settings.Theme = (Theme)themeList.SelectedItem;
                ApplyTheme();
                Apply();
            };

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
            buttons.Controls.Add(levels);
            buttons.Controls.Add(times);
            buttons.Controls.Add(driverButton);

            var bar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, RowCount = 1, Padding = new Padding(16, 9, 0, 3), Font = new Font(Font.FontFamily, 10.5f) };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.ColumnStyles.Add(new ColumnStyle());
            bar.Controls.Add(buttons, 0, 0);
            bar.Controls.Add(themeList, 1, 0);

            grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 10, 10), AutoScroll = true };
            Controls.Add(grid);
            Controls.Add(bar);
            ResumeLayout(false);
            PerformLayout();

            grid.HandleCreated += (sender, e) => Look.PaintScrollBars(grid);
            ApplyTheme();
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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Look.PaintTitleBar(this);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            // Windows sends this when its app mode changes, among other settings.
            if (m.Msg == WmSettingChange && settings.Theme == Theme.System && isWindowsDark() != Look.Current.IsDark)
            {
                ApplyTheme();
                Draw();
            }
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

        private void ApplyTheme()
        {
            bool isDark = settings.Theme == Theme.Dark || (settings.Theme == Theme.System && isWindowsDark());
            Look look = isDark ? Look.Dark : Look.Light;
            Look.Current = look;

            BackColor = look.Back;
            ForeColor = look.Text;

            Look.PaintTitleBar(this);
            Look.PaintScrollBars(grid);
            Invalidate(true);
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
