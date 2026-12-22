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
        public void SavesTwoLines()
        {
            new Settings { Level = Level.Medium, Minutes = 30 }.Save(path);

            CollectionAssert.AreEqual(new[] { "level=Medium", "minutes=30" }, File.ReadAllLines(path));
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
        }
    }
}
