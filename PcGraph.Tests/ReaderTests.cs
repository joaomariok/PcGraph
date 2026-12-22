using System;
using System.Collections.Generic;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class ReaderTests
    {
        private readonly Reader reader = new Reader((time, readings) => { });

        [TestMethod]
        public void DiscardsTheFirstReadingOfEachDevice()
        {
            var disk = new FakeHardware(HardwareType.Storage, "A").With(SensorType.Load, "Total Activity", 99.99f);
            Assert.IsEmpty(Read(disk));

            disk.Set("Total Activity", 3);
            Assert.AreEqual(3, Read(disk).Single().Value);

            var plugged = new FakeHardware(HardwareType.Storage, "B").With(SensorType.Load, "Total Activity", 99.99f);
            Assert.AreEqual("Drive (A)", Read(disk, plugged).Single().Label);
            Assert.HasCount(2, Read(disk, plugged));
        }

        [TestMethod]
        public void UpdatesSubHardware()
        {
            var chip = new FakeHardware(HardwareType.SuperIO, "Chip").With(SensorType.Fan, "Fan #1", 700);
            var board = new FakeHardware(HardwareType.Motherboard, "Board").WithSub(chip);

            Read(board);
            Reading fan = Read(board).Single();

            Assert.AreEqual(2, chip.Updates);
            Assert.AreEqual("Fan #1", fan.Label);
        }

        [TestMethod]
        public void FaultyDeviceDoesNotStopTheOthers()
        {
            var bad = new FakeHardware(HardwareType.GpuAmd, "GPU").With(SensorType.Load, "GPU Core", 50);
            var good = new FakeHardware(HardwareType.Cpu, "CPU").With(SensorType.Load, "CPU Total", 10);
            Read(bad, good);
            Assert.HasCount(2, Read(bad, good));

            bad.Fails = true;
            Assert.AreEqual("CPU", Read(bad, good).Single().Label);

            bad.Fails = false;
            Assert.HasCount(2, Read(bad, good));
        }

        [TestMethod]
        public void TurnsOffTheHistoryOfTheLibrary()
        {
            var chip = new FakeHardware(HardwareType.SuperIO, "Chip").With(SensorType.Voltage, "Vcore", 1);
            var board = new FakeHardware(HardwareType.Motherboard, "Board").With(SensorType.Voltage, "Battery", 3).WithSub(chip);

            Read(board);

            Assert.AreEqual(TimeSpan.Zero, board.Sensors.Single().ValuesTimeWindow);
            Assert.AreEqual(TimeSpan.Zero, chip.Sensors.Single().ValuesTimeWindow);
        }

        private List<Reading> Read(params IHardware[] hardware) => reader.Read(hardware, null);
    }
}
