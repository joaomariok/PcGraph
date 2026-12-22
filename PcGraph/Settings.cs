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

    /// <summary>The last level and time used, kept in a two-line settings.ini.</summary>
    internal sealed class Settings
    {
        public static readonly int[] Times = { 1, 5, 10, 30, 60 };

        public Level Level { get; set; } = Level.Basic;

        public int Minutes { get; set; } = 10;

        /// <summary>Returns the defaults if the file is missing, unreadable or invalid.</summary>
        public static Settings Load(string path)
        {
            try
            {
                string[] lines = File.ReadAllLines(path);
                string level = Find(lines, "level");
                string minutes = Find(lines, "minutes");

                // Compare names, because Enum.TryParse also accepts numbers.
                if (Enum.GetNames(typeof(Level)).Contains(level) &&
                    int.TryParse(minutes, out int time) && Times.Contains(time))
                {
                    return new Settings { Level = (Level)Enum.Parse(typeof(Level), level), Minutes = time };
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }

            return new Settings();
        }

        /// <summary>Does nothing if the file can't be written.</summary>
        public void Save(string path)
        {
            try
            {
                File.WriteAllLines(path, new[] { "level=" + Level, "minutes=" + Minutes });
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
