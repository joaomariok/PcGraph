using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class NativeTests
    {
        [TestMethod]
        [DataRow(1000, 0)]
        [DataRow(750, 25)]
        [DataRow(0, 100)]
        [DataRow(1010, 0)]
        [DataRow(-10, 100)]
        public void DriveUseIsTheTimeThatItWasNotIdle(int idle, float expected)
        {
            var before = new DriveTimes { Idle = 5000, Total = 9000 };
            var after = new DriveTimes { Idle = 5000 + idle, Total = 10000 };

            Assert.AreEqual(expected, after.UseSince(before));
        }

        [TestMethod]
        public void DriveUseIsAGapWithoutTimeInBetween()
        {
            var times = new DriveTimes { Idle = 5, Total = 9 };

            Assert.IsTrue(float.IsNaN(times.UseSince(null)));
            Assert.IsTrue(float.IsNaN(times.UseSince(times)));
            Assert.IsTrue(float.IsNaN(new DriveTimes().UseSince(times)));
        }

        [TestMethod]
        public void ReadsTheMemoryOfThisPc()
        {
            Memory memory = Native.ReadMemory();

            Assert.IsGreaterThan(0, memory.Used);
            Assert.IsGreaterThan(memory.Used, memory.Total);
        }

        [TestMethod]
        public void ReadsTheFirstDriveOfThisPc()
        {
            DriveTimes before = Native.ReadDrive(@"\\.\PhysicalDrive0");
            Thread.Sleep(50);
            DriveTimes after = Native.ReadDrive(@"\\.\PhysicalDrive0");

            Assert.IsGreaterThan(before.Total, after.Total);
            Assert.IsFalse(float.IsNaN(after.UseSince(before)));
        }

        [TestMethod]
        public void MissingDriveGivesNull() => Assert.IsNull(Native.ReadDrive(@"\\.\PhysicalDrive999"));
    }
}
