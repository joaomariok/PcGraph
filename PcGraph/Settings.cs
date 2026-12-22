using System;
using System.IO;
using System.Linq;

namespace PcGraph
{
    internal enum Level
    {
        Basic,
        Medium,
        Full
    }

    internal enum Theme
    {
        System,
        Light,
        Dark
    }

    /// <summary>The last level, time and theme used, kept in settings.ini.</summary>
    internal sealed class Settings
    {
        public static readonly int[] Times = { 1, 5, 10, 30, 60 };

        public Level Level { get; set; } = Level.Basic;

        public int Minutes { get; set; } = 10;

        public Theme Theme { get; set; } = Theme.System;

        /// <summary>
        /// Returns the defaults if the file is missing, unreadable or invalid.
        /// The theme is separate, because older files don't have it.
        /// </summary>
        public static Settings Load(string path)
        {
            var settings = new Settings();
            try
            {
                string[] lines = File.ReadAllLines(path);
                string level = Find(lines, "level");
                string minutes = Find(lines, "minutes");
                string theme = Find(lines, "theme");

                // Compare names, because Enum.TryParse also accepts numbers.
                if (Enum.GetNames(typeof(Level)).Contains(level) &&
                    int.TryParse(minutes, out int time) && Times.Contains(time))
                {
                    settings.Level = (Level)Enum.Parse(typeof(Level), level);
                    settings.Minutes = time;
                }

                if (Enum.GetNames(typeof(Theme)).Contains(theme))
                    settings.Theme = (Theme)Enum.Parse(typeof(Theme), theme);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }

            return settings;
        }

        /// <summary>Does nothing if the file can't be written.</summary>
        public void Save(string path)
        {
            try
            {
                File.WriteAllLines(path, new[] { "level=" + Level, "minutes=" + Minutes, "theme=" + Theme });
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }

        private static string Find(string[] lines, string key)
        {
            string line = lines.FirstOrDefault(x => x.StartsWith(key + "=", StringComparison.Ordinal));
            return line?.Substring(key.Length + 1).Trim();
        }
    }
}
