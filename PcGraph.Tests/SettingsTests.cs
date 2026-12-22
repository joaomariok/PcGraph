using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class SettingsTests
    {
        private string folder;
        private string path;

        [TestInitialize]
        public void CreateFolder()
        {
            folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            path = Path.Combine(folder, "settings.ini");
            Directory.CreateDirectory(folder);
        }

        [TestCleanup]
        public void DeleteFolder() => Directory.Delete(folder, true);

        [TestMethod]
        public void MissingFileGivesDefaults() => AssertDefaults();

        [TestMethod]
        [DataRow("")]
        [DataRow("level=Full")]
        [DataRow("minutes=30")]
        [DataRow("level=Huge\nminutes=30")]
        [DataRow("level=2\nminutes=30")]
        [DataRow("level=Full\nminutes=7")]
        [DataRow("level=Full\nminutes=ten")]
        [DataRow("random text")]
        public void InvalidFileGivesDefaults(string content)
        {
            File.WriteAllText(path, content);

            AssertDefaults();
        }

        [TestMethod]
        public void SavesThreeLines()
        {
            new Settings { Level = Level.Medium, Minutes = 30, Theme = Theme.Dark }.Save(path);

            CollectionAssert.AreEqual(new[] { "level=Medium", "minutes=30", "theme=Dark" }, File.ReadAllLines(path));
        }

        [TestMethod]
        public void LoadsEveryLevelAndTime()
        {
            foreach (Level level in new[] { Level.Basic, Level.Medium, Level.Full })
            {
                foreach (int minutes in new[] { 1, 5, 10, 30, 60 })
                {
                    new Settings { Level = level, Minutes = minutes }.Save(path);
                    Settings loaded = Settings.Load(path);

                    Assert.AreEqual(level, loaded.Level);
                    Assert.AreEqual(minutes, loaded.Minutes);
                }
            }
        }

        [TestMethod]
        [DataRow(Theme.System)]
        [DataRow(Theme.Light)]
        [DataRow(Theme.Dark)]
        public void LoadsEveryTheme(object theme)
        {
            new Settings { Theme = (Theme)theme }.Save(path);

            Assert.AreEqual(theme, Settings.Load(path).Theme);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("\ntheme=Pink")]
        [DataRow("\ntheme=2")]
        public void MissingOrInvalidThemeKeepsTheRest(string theme)
        {
            File.WriteAllText(path, "level=Full\nminutes=30" + theme);

            Settings settings = Settings.Load(path);

            Assert.AreEqual(Level.Full, settings.Level);
            Assert.AreEqual(30, settings.Minutes);
            Assert.AreEqual(Theme.System, settings.Theme);
        }

        [TestMethod]
        public void UnusablePathIsIgnored()
        {
            // A folder can't be read or written as a file.
            Directory.CreateDirectory(path);

            new Settings { Level = Level.Full }.Save(path);

            AssertDefaults();
        }

        private void AssertDefaults()
        {
            Settings settings = Settings.Load(path);
            Assert.AreEqual(Level.Basic, settings.Level);
            Assert.AreEqual(10, settings.Minutes);
            Assert.AreEqual(Theme.System, settings.Theme);
        }
    }
}
