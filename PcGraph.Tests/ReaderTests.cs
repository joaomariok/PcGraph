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
        // One second passes between readings, and the drives are busy for as many milliseconds as this.
        private readonly Dictionary<IHardware, int> busy = new Dictionary<IHardware, int>();
        private readonly Dictionary<IHardware, DriveTimes> times = new Dictionary<IHardware, DriveTimes>();
        private readonly Reader reader;

        public ReaderTests()
        {
            reader = new Reader((time, readings) => { }, ReadTimes);
        }

        [TestMethod]
        public void DiscardsTheFirstReadingOfEachDevice()
        {
            var cpu = new FakeHardware(HardwareType.Cpu, "CPU").With(SensorType.Load, "CPU Total", 99);
            Assert.IsEmpty(Read(cpu));

            cpu.Set("CPU Total", 3);
            Assert.AreEqual(3, Read(cpu).Single().Value);

            var gpu = new FakeHardware(HardwareType.GpuAmd, "GPU").With(SensorType.Load, "GPU Core", 99);
            Assert.AreEqual(Card.Cpu, Read(cpu, gpu).Single().Card);
            Assert.HasCount(2, Read(cpu, gpu));
        }

        [TestMethod]
        public void DriveUseIsSinceThePreviousReading()
        {
            FakeHardware one = NewDrive("A");
            FakeHardware two = NewDrive("B");
            busy[one] = 200;
            busy[two] = 1000;
            CollectionAssert.AreEqual(new[] { float.NaN, float.NaN }, DriveUse(one, two));
            CollectionAssert.AreEqual(new[] { 20f, 100f }, DriveUse(one, two));

            busy[one] = 0;
            times[two] = null;
            CollectionAssert.AreEqual(new[] { 0f, float.NaN }, DriveUse(one, two));
        }

        [TestMethod]
        public void UpdatesEachDriveOncePerMinuteInDifferentReadings()
        {
            FakeHardware one = NewDrive("A");
            FakeHardware two = NewDrive("B");
            var updates = new List<string>();
            for (int second = 0; second < 125; second++)
            {
                int before1 = one.Updates;
                int before2 = two.Updates;
                List<Reading> readings = Read(one, two);

                if (one.Updates > before1)
                    updates.Add("A " + second);
                if (two.Updates > before2)
                    updates.Add("B " + second);

                // The last temperature stays until the next update.
                Assert.HasCount(2, readings.Where(x => x.Card == Card.DriveTemperature));
            }

            CollectionAssert.AreEqual(new[] { "A 0", "B 0", "A 60", "B 61", "A 120", "B 121" }, updates);
        }

        [TestMethod]
        public void UpdatingADriveDoesNotCountAsItsUse()
        {
            FakeHardware drive = NewDrive("A");
            long total = 0;
            var busyUpdates = new Reader((time, readings) => { }, x =>
            {
                total += 1000;
                return new DriveTimes { Idle = total - 500 * drive.Updates, Total = total };
            });

            busyUpdates.Read(new[] { drive }, null, null);
            for (int i = 0; i < 70; i++)
                Assert.AreEqual(0, busyUpdates.Read(new[] { drive }, null, null).Single(x => x.Card == Card.Drives).Value);

            Assert.AreEqual(2, drive.Updates);
        }

        [TestMethod]
        public void FaultyDriveKeepsItsUseButNotItsTemperature()
        {
            FakeHardware drive = NewDrive("A");
            drive.Fails = true;
            Read(drive);
            Assert.AreEqual(Card.Drives, Read(drive).Single().Card);

            drive.Fails = false;
            for (int i = 2; i < 60; i++)
                Assert.HasCount(1, Read(drive));

            Assert.HasCount(2, Read(drive));
        }

        [TestMethod]
        public void DriveThatComesBackStartsAgain()
        {
            FakeHardware drive = NewDrive("A");
            Read(drive);
            Read();

            Assert.IsTrue(float.IsNaN(DriveUse(drive).Single()));
            Assert.AreEqual(2, drive.Updates);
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
            Assert.AreEqual("Use", Read(bad, good).Single().Label);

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

        private static FakeHardware NewDrive(string name) =>
            new FakeHardware(HardwareType.Storage, name).With(SensorType.Temperature, "Temperature", 35);

        private DriveTimes ReadTimes(IHardware drive)
        {
            if (!times.TryGetValue(drive, out DriveTimes last))
                last = new DriveTimes();
            else if (last == null)
                return null;

            busy.TryGetValue(drive, out int time);
            return times[drive] = new DriveTimes { Idle = last.Idle + 1000 - time, Total = last.Total + 1000 };
        }

        private float[] DriveUse(params IHardware[] hardware) =>
            Read(hardware).Where(x => x.Card == Card.Drives).Select(x => x.Value).ToArray();

        private List<Reading> Read(params IHardware[] hardware) => reader.Read(hardware, null, null);
    }
}
