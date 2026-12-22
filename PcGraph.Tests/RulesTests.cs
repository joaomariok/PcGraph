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
                new FakeHardware(HardwareType.Memory, "Virtual Memory").With(SensorType.Load, "Memory", 99),
                new FakeHardware(HardwareType.Memory, "Total Memory").With(SensorType.Load, "Memory", 60),
                new FakeHardware(HardwareType.GpuNvidia, "RTX")
                    .With(SensorType.Load, "GPU Core", 30)
                    .With(SensorType.Load, "D3D 3D", 31)
                    .With(SensorType.Load, "GPU Memory", 40)
                    .With(SensorType.Temperature, "GPU Core", 55)
                    .With(SensorType.Temperature, "GPU Hot Spot", 65)
                    .With(SensorType.Power, "GPU Package", 100)
                    .With(SensorType.Clock, "GPU Core", 1800),
                new FakeHardware(HardwareType.Storage, "Disk")
                    .With(SensorType.Load, "Total Activity", 5)
                    .With(SensorType.Temperature, "Temperature", 35),
                nic
            };

            string[] actual = Read(nic.Identifier.ToString(), hardware)
                .Select(x => $"{x.Level} {x.Label} {x.Value} {x.Unit}")
                .ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "Basic CPU 10 %",
                "Basic RAM 60 %",
                "Basic GPU 30 %",
                "Basic Drive 5 %",
                "Basic Download 8 Mbit/s",
                "Basic Upload 1 Mbit/s",
                "Medium Busiest core 20 %",
                "Medium GPU memory 40 %",
                "Medium CPU temp 50 °C",
                "Medium GPU temp 55 °C",
                "Full GPU hot spot 65 °C",
                "Full Drive temp 35 °C",
                "Full CPU power 65 W",
                "Full GPU power 100 W",
                "Full CPU clock 4500 MHz",
                "Full GPU clock 1800 MHz",
                "Full Fan #1 900 RPM"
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

            Assert.AreEqual(12, Find(readings, "GPU").Value);
            Assert.AreEqual(3, Find(readings, "GPU power").Value);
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

            Assert.AreEqual(50, Find(Read(null, cpu), "CPU temp").Value);
        }

        [TestMethod]
        public void CpuTemperatureFallsBackToTheHighest()
        {
            var cpu = new FakeHardware(HardwareType.Cpu, "Old")
                .With(SensorType.Temperature, "Core #1", 41)
                .With(SensorType.Temperature, "Core #2", 44)
                .With(SensorType.Temperature, "Core #2 Distance to TjMax", 56);

            Assert.AreEqual(44, Find(Read(null, cpu), "CPU temp").Value);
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

            Assert.AreEqual(88, Find(readings, "CPU power").Value);
            Assert.AreEqual(2200, Find(readings, "CPU clock").Value);
        }

        [TestMethod]
        public void NvmeTemperatureHasAnotherName()
        {
            var drive = new FakeHardware(HardwareType.Storage, "NVMe")
                .With(SensorType.Temperature, "Composite Temperature", 42)
                .With(SensorType.Temperature, "Warning Temperature", 80);

            Assert.AreEqual(42, Find(Read(null, drive), "Drive temp").Value);
        }

        [TestMethod]
        public void AddsDeviceNamesOnlyWhenThereAreSeveral()
        {
            var one = new FakeHardware(HardwareType.Storage, "Same", "hdd", "0").With(SensorType.Load, "Total Activity", 1);
            var two = new FakeHardware(HardwareType.Storage, "Same", "hdd", "1").With(SensorType.Load, "Total Activity", 2);
            var other = new FakeHardware(HardwareType.Storage, "Other", "ssd", "2").With(SensorType.Load, "Total Activity", 3);
            var gpu = new FakeHardware(HardwareType.GpuAmd, "RX").With(SensorType.Load, "GPU Core", 4);

            CollectionAssert.AreEqual(
                new[] { "GPU", "Drive (Same #1)", "Drive (Same #2)", "Drive (Other)" },
                Read(null, one, two, other, gpu).Select(x => x.Label).ToArray());
        }

        [TestMethod]
        public void GpusOfDifferentBrandsCountTogether()
        {
            var nvidia = new FakeHardware(HardwareType.GpuNvidia, "RTX").With(SensorType.Load, "GPU Core", 1);
            var intel = new FakeHardware(HardwareType.GpuIntel, "UHD").With(SensorType.Load, "D3D 3D", 2);

            CollectionAssert.AreEqual(
                new[] { "GPU (RTX)", "GPU (UHD)" },
                Read(null, nvidia, intel).Select(x => x.Label).ToArray());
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

        private static List<Reading> Read(string adapter, params IHardware[] hardware) =>
            Rules.Read(hardware, hardware, adapter);

        private static Reading Find(IEnumerable<Reading> readings, string label) => readings.Single(x => x.Label == label);
    }
}
