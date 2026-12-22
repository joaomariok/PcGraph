using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PcGraph
{
    /// <summary>The colors of a theme, and drawing shared by the controls.</summary>
    internal sealed class Look
    {
        // In each theme, every pair of line colors is distinguishable for color blind people.
        // See Rules for the fixed ones.
        public static readonly Look Light = new Look
        {
            IsDark = false,
            Back = Color.FromArgb(0xF1, 0xF4, 0xF8),
            Card = Color.FromArgb(0xFF, 0xFF, 0xFF),
            Border = Color.FromArgb(0xDD, 0xE3, 0xEA),
            Grid = Color.FromArgb(0xE3, 0xE8, 0xEE),
            Track = Color.FromArgb(0xDF, 0xE5, 0xEC),
            Hover = Color.FromArgb(0xCD, 0xD6, 0xE0),
            Accent = Color.FromArgb(0x1D, 0x5F, 0xC4),
            Text = Color.FromArgb(0x1F, 0x29, 0x33),
            SoftText = Color.FromArgb(0x46, 0x53, 0x62),
            Lines = new[]
            {
                Color.FromArgb(0x23, 0x66, 0xE9),
                Color.FromArgb(0x0F, 0xA0, 0x5C),
                Color.FromArgb(0xF1, 0x5B, 0x00),
                Color.FromArgb(0xB1, 0x39, 0xAB)
            }
        };

        public static readonly Look Dark = new Look
        {
            IsDark = true,
            Back = Color.FromArgb(0x14, 0x18, 0x1D),
            Card = Color.FromArgb(0x1E, 0x25, 0x2D),
            Border = Color.FromArgb(0x32, 0x3C, 0x47),
            Grid = Color.FromArgb(0x32, 0x3C, 0x47),
            Track = Color.FromArgb(0x2A, 0x33, 0x3D),
            Hover = Color.FromArgb(0x3A, 0x45, 0x51),
            Accent = Color.FromArgb(0x2F, 0x6F, 0xDB),
            Text = Color.FromArgb(0xE6, 0xEB, 0xF0),
            SoftText = Color.FromArgb(0xA9, 0xB4, 0xC0),
            Lines = new[]
            {
                Color.FromArgb(0x22, 0x79, 0xDC),
                Color.FromArgb(0x23, 0xB3, 0x74),
                Color.FromArgb(0xFB, 0x6C, 0x2B),
                Color.FromArgb(0xBD, 0x3D, 0xA8)
            }
        };

        // Attributes of DwmSetWindowAttribute.
        private const int DarkTitleBar = 20;
        private const int CornerPreference = 33;

        private Look()
        {
        }

        /// <summary>The colors in use.</summary>
        public static Look Current { get; set; } = Light;

        public bool IsDark { get; private set; }

        public Color Back { get; private set; }

        public Color Card { get; private set; }

        public Color Border { get; private set; }

        public Color Grid { get; private set; }

        public Color Track { get; private set; }

        public Color Hover { get; private set; }

        public Color Accent { get; private set; }

        public Color Text { get; private set; }

        public Color SoftText { get; private set; }

        public Color[] Lines { get; private set; }

        /// <summary>True if Windows is set to dark apps.</summary>
        public static bool IsWindowsDark()
        {
            try
            {
                object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return value is int light && light == 0;
            }
            catch (Exception e) when (e is IOException || e is SecurityException)
            {
                return false;
            }
        }

        /// <summary>Does nothing on Windows versions without dark title bars.</summary>
        public static void PaintTitleBar(Form form)
        {
            if (!form.IsHandleCreated)
                return;

            int isDark = Current.IsDark ? 1 : 0;
            DwmSetWindowAttribute(form.Handle, DarkTitleBar, ref isDark, sizeof(int));
        }

        /// <summary>Does nothing before Windows 11.</summary>
        public static void RoundCorners(Control window)
        {
            int round = 2;
            DwmSetWindowAttribute(window.Handle, CornerPreference, ref round, sizeof(int));
        }

        /// <summary>
        /// Lets Windows draw the scrollbars in dark. The name isn't documented,
        /// but Windows ignores the ones it doesn't know, and the scrollbars stay light.
        /// </summary>
        public static void PaintScrollBars(Control control)
        {
            if (control.IsHandleCreated)
                SetWindowTheme(control.Handle, Current.IsDark ? "DarkMode_Explorer" : null, null);
        }

        public static void Round(Graphics graphics, Rectangle area, int radius, Color fill, Color border)
        {
            if (area.Width <= 2 * radius || area.Height <= 2 * radius)
                return;

            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(border))
            {
                int size = 2 * radius;
                path.AddArc(area.Left, area.Top, size, size, 180, 90);
                path.AddArc(area.Right - size - 1, area.Top, size, size, 270, 90);
                path.AddArc(area.Right - size - 1, area.Bottom - size - 1, size, size, 0, 90);
                path.AddArc(area.Left, area.Bottom - size - 1, size, size, 90, 90);
                path.CloseFigure();

                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.FillPath(brush, path);
                graphics.DrawPath(pen, path);
                graphics.SmoothingMode = SmoothingMode.Default;
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string name, string classes);
    }
}
