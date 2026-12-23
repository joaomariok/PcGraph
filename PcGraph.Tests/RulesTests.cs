using System.Collections.Generic;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PcGraph.Tests
{
    [TestClass]
    public sealed class RulesTests
    {
        [TestMethod]
        public void ReadsTheWholeTable()
        {
            var nic = new FakeHardware(HardwareType.Network, "Ethernet", "nic", "{1}")
                .With(SensorType.Throughput, "Download Speed", 1000000)
                .With(SensorType.Throughput, "Upload Speed", 125000);
            var disk = new FakeHardware(HardwareType.Storage, "Disk").With(SensorType.Temperature, "Temperature", 35);
            var hardware = new IHardware[]
            {
                new FakeHardware(HardwareType.Motherboard, "Board").WithSub(
                    new FakeHardware(HardwareType.SuperIO, "Chip").With(SensorType.Fan, "Fan #1", 900)),
                new FakeHardware(HardwareType.Cpu, "Intel")
                    .With(SensorType.Load, "CPU Total", 10)
                    .With(SensorType.Load, "CPU Core Max", 20)
                    .With(SensorType.Temperature, "CPU Package", 50)
                    .With(SensorType.Power, "CPU Package", 65)
                    .With(SensorType.Clock, "Bus Speed", 9999)
                    .With(SensorType.Clock, "P-Core #1", 4000)
                    .With(SensorType.Clock, "P-Core #2", 4500),
                new FakeHardware(HardwareType.GpuNvidia, "RTX")
                    .With(SensorType.Load, "GPU Core", 30)
                    .With(SensorType.Load, "D3D 3D", 31)
                    .With(SensorType.Load, "GPU Memory", 40)
                    .With(SensorType.Temperature, "GPU Core", 55)
                    .With(SensorType.Temperature, "GPU Hot Spot", 65)
                    .With(SensorType.Power, "GPU Package", 100)
                    .With(SensorType.Clock, "GPU Core", 1800),
                disk,
                nic
            };
            var driveUse = new Dictionary<IHardware, float> { { disk, 5 } };

            string[] actual = Rules.Read(hardware, hardware, nic.Identifier.ToString(), new Memory { Used = 6, Total = 10 }, driveUse)
                .Select(x => $"{x.Level} {x.Card.Name}: {x.Label} {x.Value} {x.Card.Unit}")
                .ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "Basic Memory: Use 60 %",
                "Basic Drives: Use 5 %",
                "Basic CPU: Use 10 %",
                "Basic GPU: Use 30 %",
                "Basic Network: Download 8 Mbit/s",
                "Basic Network: Upload 1 Mbit/s",
                "Medium CPU: Busiest core 20 %",
                "Medium GPU: Memory 40 %",
                "Medium Temperature: CPU 50 °C",
                "Medium Temperature: GPU 55 °C",
                "Full Temperature: GPU hot spot 65 °C",
                "Full Drive temperature: Drive 35 °C",
                "Full Power: CPU 65 W",
                "Full Power: GPU 100 W",
                "Full Clock: CPU 4500 MHz",
                "Full Clock: GPU 1800 MHz",
                "Full Fans: Fan #1 900 RPM"
            }, actual);
        }

        [TestMethod]
        public void SkipsMissingSensors()
        {
            Assert.IsEmpty(Read(null, new FakeHardware(HardwareType.Cpu, "CPU")));
        }

        [TestMethod]
        public void IntegratedIntelGpuUsesOtherNames()
        {
            var gpu = new FakeHardware(HardwareType.GpuIntel, "UHD")
                .With(SensorType.Load, "D3D 3D", 12)
                .With(SensorType.Power, "GPU Power", 3);

            List<Reading> readings = Read(null, gpu);

            Assert.AreEqual(12, Find(readings, Card.Gpu).Value);
            Assert.AreEqual(3, Find(readings, Card.Power).Value);
        }

        [TestMethod]
        [DataRow("Core (Tctl/Tdie)")]
        [DataRow("Core (Tdie)")]
        [DataRow("Core (Tctl)")]
        public void AmdTemperatureFollowsTheOrder(string expected)
        {
            string[] order = { "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)" };
            var cpu = new FakeHardware(HardwareType.Cpu, "Ryzen").With(SensorType.Temperature, "CCD1", 90);
            foreach (string name in order.Reverse().TakeWhile(x => x != expected).Concat(new[] { expected }))
                cpu.With(SensorType.Temperature, name, name == expected ? 50 : 70);

            Assert.AreEqual(50, Find(Read(null, cpu), Card.Temperature).Value);
        }

        [TestMethod]
        public void CpuTemperatureFallsBackToTheHighest()
        {
            var cpu = new FakeHardware(HardwareType.Cpu, "Old")
                .With(SensorType.Temperature, "Core #1", 41)
                .With(SensorType.Temperature, "Core #2", 44)
                .With(SensorType.Temperature, "Core #2 Distance to TjMax", 56);

            Assert.AreEqual(44, Find(Read(null, cpu), Card.Temperature).Value);
        }

        [TestMethod]
        public void AmdPowerAndClock()
        {
            var cpu = new FakeHardware(HardwareType.Cpu, "Ryzen")
                .With(SensorType.Power, "Package", 88)
                .With(SensorType.Clock, "Bus Speed", 100)
                .With(SensorType.Clock, "Memory", 3000)
                .With(SensorType.Clock, "Fabric", 3000)
                .With(SensorType.Clock, "Uncore", 3000)
                .With(SensorType.Clock, "Core #1", 2200);

            List<Reading> readings = Read(null, cpu);

            Assert.AreEqual(88, Find(readings, Card.Power).Value);
            Assert.AreEqual(2200, Find(readings, Card.Clock).Value);
        }

        [TestMethod]
        public void NvmeTemperatureHasAnotherName()
        {
            var drive = new FakeHardware(HardwareType.Storage, "NVMe")
                .With(SensorType.Temperature, "Composite Temperature", 42)
                .With(SensorType.Temperature, "Warning Temperature", 80);

            Assert.AreEqual(42, Find(Read(null, drive), Card.DriveTemperature).Value);
        }

        [TestMethod]
        public void AddsDeviceNamesOnlyWhenThereAreSeveral()
        {
            var one = new FakeHardware(HardwareType.Storage, "Same", "hdd", "0").With(SensorType.Temperature, "Temperature", 1);
            var two = new FakeHardware(HardwareType.Storage, "Same", "hdd", "1").With(SensorType.Temperature, "Temperature", 2);
            var other = new FakeHardware(HardwareType.Storage, "Other", "ssd", "2").With(SensorType.Temperature, "Temperature", 3);
            var gpu = new FakeHardware(HardwareType.GpuAmd, "RX").With(SensorType.Load, "GPU Core", 4);

            CollectionAssert.AreEqual(
                new[] { "Use", "Same #1", "Same #2", "Other" },
                Read(null, one, two, other, gpu).Select(x => x.Label).ToArray());
        }

        [TestMethod]
        public void GpusOfDifferentBrandsCountTogether()
        {
            var nvidia = new FakeHardware(HardwareType.GpuNvidia, "RTX").With(SensorType.Load, "GPU Core", 1);
            var intel = new FakeHardware(HardwareType.GpuIntel, "UHD").With(SensorType.Load, "D3D 3D", 2);

            CollectionAssert.AreEqual(
                new[] { "RTX", "UHD" },
                Read(null, nvidia, intel).Select(x => x.Label).ToArray());
        }

        [TestMethod]
        [DataRow("NVIDIA GeForce RTX 3060", "RTX 3060")]
        [DataRow("Intel(R) UHD Graphics 770", "UHD 770")]
        [DataRow("AMD Radeon RX 6700 XT", "RX 6700 XT")]
        [DataRow("AMD Radeon(TM) Graphics", "AMD Radeon Graphics")]
        [DataRow("WDC WDS480G2G0C-00AJM0", "WDS480G2G0C")]
        [DataRow("WDC WD10JMVW-11AJGS2", "WD10JMVW")]
        [DataRow("TOSHIBA MQ04UBF100", "MQ04UBF100")]
        [DataRow("TOSHIBA-TR200", "TOSHIBA-TR200")]
        [DataRow("ST2000DM008-2FR102", "ST2000DM008")]
        [DataRow("Samsung SSD 980 PRO 1TB", "Samsung SSD 980 PRO 1TB")]
        public void ShortensDeviceNames(string name, string expected)
        {
            Assert.AreEqual(expected, Rules.ShortName(name));
        }

        [TestMethod]
        public void NumbersDevicesWithTheSameShortName()
        {
            var one = new FakeHardware(HardwareType.Storage, "ST2000DM008-2FR102", "hdd", "0").With(SensorType.Temperature, "Temperature", 1);
            var two = new FakeHardware(HardwareType.Storage, "ST2000DM008-2UB102", "hdd", "1").With(SensorType.Temperature, "Temperature", 2);

            CollectionAssert.AreEqual(
                new[] { "ST2000DM008 #1", "ST2000DM008 #2" },
                Read(null, one, two).Select(x => x.Label).ToArray());
        }

        [TestMethod]
        public void SeveralDevicesKeepTheKindOfValueInTheLabel()
        {
            var nvidia = new FakeHardware(HardwareType.GpuNvidia, "RTX")
                .With(SensorType.Load, "GPU Memory", 1)
                .With(SensorType.Temperature, "GPU Hot Spot", 2)
                .With(SensorType.Fan, "GPU Fan 1", 3);
            var intel = new FakeHardware(HardwareType.GpuIntel, "UHD");
            FakeHardware Cpu(string id) => new FakeHardware(HardwareType.Cpu, "Xeon", "cpu", id).With(SensorType.Load, "CPU Core Max", 4);

            CollectionAssert.AreEqual(
                new[] { "CPU #1 busiest core", "CPU #2 busiest core", "RTX memory", "RTX hot spot", "GPU Fan 1 (RTX)" },
                Read(null, nvidia, intel, Cpu("0"), Cpu("1")).Select(x => x.Label).ToArray());
        }

        [TestMethod]
        public void OnlyTheFirstGpuPrefersTheGpuColor()
        {
            FakeHardware NewGpu(string id) => new FakeHardware(HardwareType.GpuAmd, "RX", "gpu", id)
                .With(SensorType.Load, "GPU Core", 1)
                .With(SensorType.Temperature, "GPU Core", 1);

            int?[] colors = Read(null, NewGpu("0"), NewGpu("1")).Select(x => x.Color).ToArray();

            Assert.IsNotNull(colors[0]);
            CollectionAssert.AreEqual(new[] { colors[0], null, colors[0], null }, colors);
        }

        [TestMethod]
        public void ReadsOnlyTheActiveAdapterAndKeepsItsLine()
        {
            var lan = new FakeHardware(HardwareType.Network, "LAN", "nic", "{1}").With(SensorType.Throughput, "Download Speed", 125000);
            var wifi = new FakeHardware(HardwareType.Network, "WiFi", "nic", "{2}").With(SensorType.Throughput, "Download Speed", 250000);

            Reading before = Read(lan.Identifier.ToString(), lan, wifi).Single();
            Reading after = Read(wifi.Identifier.ToString(), lan, wifi).Single();

            Assert.AreEqual(1, before.Value);
            Assert.AreEqual(2, after.Value);
            Assert.AreEqual(before.Key, after.Key);
            Assert.IsEmpty(Read(null, lan, wifi));
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow(float.NaN)]
        [DataRow(float.PositiveInfinity)]
        public void InvalidValuesAreGaps(float? value)
        {
            var cpu = new FakeHardware(HardwareType.Cpu, "CPU").With(SensorType.Load, "CPU Total", value);

            Assert.IsTrue(float.IsNaN(Read(null, cpu).Single().Value));
        }

        [TestMethod]
        public void PercentStaysBetween0And100()
        {
            var gpu = new FakeHardware(HardwareType.GpuIntel, "UHD").With(SensorType.Load, "D3D 3D", 104);

            Assert.AreEqual(100, Read(null, gpu).Single().Value);
        }

        [TestMethod]
        public void MemoryHasTheAmount()
        {
            Reading reading = Read(new Memory { Used = 21.2f, Total = 31.8f }).Single();

            Assert.AreEqual(66.7, reading.Value, 0.1);
            Assert.AreEqual($"{21.2:0.0} of {31.8:0.0} GB", reading.Amount);
            Assert.IsEmpty(Read((Memory)null));
        }

        [TestMethod]
        public void DriveUseHasTheNamesOfTheDrives()
        {
            var one = new FakeHardware(HardwareType.Storage, "Samsung SSD 980 PRO 1TB");
            var two = new FakeHardware(HardwareType.Storage, "WDC WD10JMVW-11AJGS2");
            string[] Labels(params IHardware[] drives) =>
                Rules.Read(drives, new IHardware[0], null, null, drives.ToDictionary(x => x, x => 1f)).Select(x => x.Label).ToArray();

            CollectionAssert.AreEqual(new[] { "Use" }, Labels(one));
            CollectionAssert.AreEqual(new[] { "Samsung SSD 980 PRO 1TB", "WD10JMVW" }, Labels(one, two));
        }

        [TestMethod]
        public void GpuMemoryHasTheAmountInMegabytesBelow1Gigabyte()
        {
            var gpu = new FakeHardware(HardwareType.GpuNvidia, "RTX")
                .With(SensorType.Load, "GPU Core", 5)
                .With(SensorType.Load, "GPU Memory", 14)
                .With(SensorType.SmallData, "GPU Memory Used", 1792)
                .With(SensorType.SmallData, "GPU Memory Total", 12288);

            CollectionAssert.AreEqual(new[] { null, $"{1.75:0.0} of {12:0.0} GB" }, Read(null, gpu).Select(x => x.Amount).ToArray());

            gpu.Set("GPU Memory Used", 750);
            Assert.AreEqual($"750 MB of {12:0.0} GB", Read(null, gpu)[1].Amount);
        }

        [TestMethod]
        [DataRow(50f, null, 8f)]
        [DataRow(50f, 4f, null)]
        [DataRow(50f, 4f, float.NaN)]
        [DataRow(50f, 0f, 0f)]
        [DataRow(null, 4f, 8f)]
        public void NoAmountWithoutAllTheValues(float? load, float? used, float? total)
        {
            var gpu = new FakeHardware(HardwareType.GpuNvidia, "RTX")
                .With(SensorType.Load, "GPU Memory", load)
                .With(SensorType.SmallData, "GPU Memory Used", used)
                .With(SensorType.SmallData, "GPU Memory Total", total);

            Assert.IsNull(Read(null, gpu).Single().Amount);
        }

        private static List<Reading> Read(string adapter, params IHardware[] hardware) =>
            Rules.Read(hardware, hardware, adapter, null, new Dictionary<IHardware, float>());

        private static List<Reading> Read(Memory memory) =>
            Rules.Read(new IHardware[0], new IHardware[0], null, memory, new Dictionary<IHardware, float>());

        private static Reading Find(IEnumerable<Reading> readings, Card card) => readings.Single(x => x.Card == card);
    }
}
