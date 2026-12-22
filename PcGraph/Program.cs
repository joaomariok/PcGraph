using System;
using System.IO;
using System.Windows.Forms;
using LibreHardwareMonitor.PawnIo;

namespace PcGraph
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
            using (var form = new MainForm(settingsPath, PawnIo.IsInstalled, Look.IsWindowsDark))
            {
                var reader = new Reader(form.Post);
                form.Shown += (sender, e) => reader.Start();
                form.FormClosed += (sender, e) =>
                {
                    // Closing the library can take a few seconds.
                    form.Hide();
                    reader.Stop();
                };
                Application.Run(form);
            }
        }
    }
}
