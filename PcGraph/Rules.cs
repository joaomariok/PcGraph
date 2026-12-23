using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;

namespace PcGraph
{
    /// <summary>One graph, with everything about one part of the PC.</summary>
    internal sealed class Card
    {
        public static readonly Card Cpu = new Card("CPU", "%");
        public static readonly Card Memory = new Card("Memory", "%");
        public static readonly Card Gpu = new Card("GPU", "%");
        public static readonly Card Drives = new Card("Drives", "%");
        public static readonly Card Network = new Card("Network", "Mbit/s");
        public static readonly Card Temperature = new Card("Temperature", "°C");
        public static readonly Card DriveTemperature = new Card("Drive temperature", "°C");
        public static readonly Card Power = new Card("Power", "W");
        public static readonly Card Clock = new Card("Clock", "MHz");
        public static readonly Card Fans = new Card("Fans", "RPM");

        // In the order on screen.
        public static readonly Card[] All = { Cpu, Memory, Gpu, Drives, Network, Temperature, DriveTemperature, Power, Clock, Fans };

        private Card(string name, string unit)
        {
            Name = name;
            Unit = unit;
        }

        public string Name { get; }

        public string Unit { get; }
    }

    /// <summary>One value of one line at one moment. NaN is a gap.</summary>
    internal sealed class Reading
    {
        /// <summary>Identifies the line between readings.</summary>
        public string Key { get; set; }

        public Level Level { get; set; }

        public Card Card { get; set; }

        public string Label { get; set; }

        /// <summary>The preferred color, or null for any free one.</summary>
        public int? Color { get; set; }

        public float Value { get; set; }

        /// <summary>The value as an amount of memory, such as "21.2 of 31.8 GB", or null.</summary>
        public string Amount { get; set; }

        /// <summary>Hide the line while it has only read 0, which means that nothing is connected or readable.</summary>
        public bool HideZero { get; set; }
    }

    /// <summary>The sensor table: which sensors are shown, and how.</summary>
    internal static class Rules
    {
        // The CPU and the first GPU have the same color on every card.
        private const int CpuColor = 0;
        private const int GpuColor = 1;
        private const int MemoryColor = 3;

        private const float BytesToMbit = 8f / 1000 / 1000;

        // RAM and drive use come from Windows. See Read.
        private static readonly Rule[] Table =
        {
            new Rule(Level.Basic, Card.Cpu, "Use", HardwareType.Cpu, SensorType.Load, "CPU Total") { Color = CpuColor },
            new Rule(Level.Basic, Card.Gpu, "Use", Gpu, SensorType.Load, "GPU Core", "D3D 3D") { Color = GpuColor },
            new Rule(Level.Basic, Card.Network, "Download", HardwareType.Network, SensorType.Throughput, "Download Speed") { Scale = BytesToMbit, Color = CpuColor },
            new Rule(Level.Basic, Card.Network, "Upload", HardwareType.Network, SensorType.Throughput, "Upload Speed") { Scale = BytesToMbit },
            new Rule(Level.Medium, Card.Cpu, "Busiest core", HardwareType.Cpu, SensorType.Load, "CPU Core Max") { Suffix = " busiest core" },
            new Rule(Level.Medium, Card.Gpu, "Memory", Gpu, SensorType.Load, "GPU Memory") { Suffix = " memory", Used = "GPU Memory Used", Total = "GPU Memory Total" },
            new Rule(Level.Medium, Card.Temperature, "CPU", HardwareType.Cpu, SensorType.Temperature, "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)")
            {
                Color = CpuColor,
                HighestOf = name => !name.Contains("Distance to TjMax")
            },
            new Rule(Level.Medium, Card.Temperature, "GPU", Gpu, SensorType.Temperature, "GPU Core") { Color = GpuColor },
            new Rule(Level.Full, Card.Temperature, "GPU hot spot", Gpu, SensorType.Temperature, "GPU Hot Spot") { Suffix = " hot spot" },
            // NVMe drives use the second name. The library reports 0 when it can't read the temperature.
            new Rule(Level.Full, Card.DriveTemperature, "Drive", HardwareType.Storage, SensorType.Temperature, "Temperature", "Composite Temperature") { HideZero = true },
            // The library reports 0 W without the PawnIO driver.
            new Rule(Level.Full, Card.Power, "CPU", HardwareType.Cpu, SensorType.Power, "CPU Package", "Package") { HideZero = true, Color = CpuColor },
            new Rule(Level.Full, Card.Power, "GPU", Gpu, SensorType.Power, "GPU Package", "GPU Power") { HideZero = true, Color = GpuColor },
            // Leaves out "Bus Speed" and the "Memory", "Fabric" and "Uncore" clocks of AMD processors.
            new Rule(Level.Full, Card.Clock, "CPU", HardwareType.Cpu, SensorType.Clock) { HighestOf = name => name.Contains("Core"), Color = CpuColor },
            new Rule(Level.Full, Card.Clock, "GPU", Gpu, SensorType.Clock, "GPU Core") { Color = GpuColor }
        };

        // Stands for the three GPU types. See Kind.
        private const HardwareType Gpu = HardwareType.GpuNvidia;

        /// <param name="hardware">Everything the library lists.</param>
        /// <param name="ready">The hardware with a valid reading. The rest leaves a gap.</param>
        /// <param name="adapter">Identifier of the active network adapter, or null.</param>
        /// <param name="memory">The RAM, or null for a gap.</param>
        /// <param name="driveUse">Percentage of each drive. NaN leaves a gap.</param>
        public static List<Reading> Read(IList<IHardware> hardware, ICollection<IHardware> ready, string adapter, Memory memory, IDictionary<IHardware, float> driveUse)
        {
            var readings = new List<Reading>();
            Dictionary<IHardware, string> names = DeviceNames(hardware);

            if (memory != null)
            {
                readings.Add(new Reading
                {
                    Key = Card.Memory.Name,
                    Level = Level.Basic,
                    Card = Card.Memory,
                    Label = "Use",
                    Color = MemoryColor,
                    Value = 100 * memory.Used / memory.Total,
                    Amount = Amount(memory.Used, memory.Total)
                });
            }

            foreach (IHardware item in hardware.Where(driveUse.ContainsKey))
            {
                readings.Add(new Reading
                {
                    Key = Card.Drives.Name + " " + item.Identifier,
                    Level = Level.Basic,
                    Card = Card.Drives,
                    Label = names[item] ?? "Use",
                    Value = driveUse[item]
                });
            }

            foreach (Rule rule in Table)
            {
                IHardware first = hardware.FirstOrDefault(x => Kind(x) == rule.Hardware && IsWanted(x, adapter));
                foreach (IHardware item in hardware)
                {
                    if (Kind(item) != rule.Hardware || !ready.Contains(item) || !IsWanted(item, adapter))
                        continue;

                    ISensor sensor = rule.Find(item.Sensors);
                    if (sensor == null)
                        continue;

                    // The network lines continue when the active adapter changes.
                    string device = rule.Hardware == HardwareType.Network ? "" : item.Identifier.ToString();
                    float value = Clean(sensor.Value, rule);
                    readings.Add(new Reading
                    {
                        Key = rule.Card.Name + " " + rule.Label + device,
                        Level = rule.Level,
                        Card = rule.Card,
                        Label = names[item] == null ? rule.Label : names[item] + rule.Suffix,
                        Color = item == first ? rule.Color : null,
                        Value = value,
                        Amount = float.IsNaN(value) ? null : Amount(Gigabytes(item.Sensors, rule.Used), Gigabytes(item.Sensors, rule.Total)),
                        HideZero = rule.HideZero
                    });
                }
            }

            foreach (IHardware item in hardware.Where(ready.Contains))
            {
                foreach (ISensor sensor in item.SubHardware.SelectMany(x => x.Sensors).Concat(item.Sensors))
                {
                    if (sensor.SensorType != SensorType.Fan)
                        continue;

                    readings.Add(new Reading
                    {
                        Key = sensor.Identifier.ToString(),
                        Level = Level.Full,
                        Card = Card.Fans,
                        Label = names[item] == null ? sensor.Name : sensor.Name + " (" + names[item] + ")",
                        Value = Clean(sensor.Value, null),
                        HideZero = true
                    });
                }
            }

            return readings;
        }

        private static bool IsWanted(IHardware item, string adapter) =>
            item.HardwareType != HardwareType.Network || item.Identifier.ToString() == adapter;

        private static float Clean(float? value, Rule rule)
        {
            if (value == null || float.IsNaN(value.Value) || float.IsInfinity(value.Value))
                return float.NaN;

            float scaled = value.Value * (rule?.Scale ?? 1);
            return rule?.Card.Unit == "%" ? Math.Max(0, Math.Min(100, scaled)) : scaled;
        }

        private static string Amount(float used, float total)
        {
            if (float.IsNaN(used) || float.IsNaN(total) || total <= 0)
                return null;

            string text = used < 1 ? (used * 1024).ToString("0") + " MB" : used.ToString("0.0");
            return text + " of " + total.ToString("0.0") + " GB";
        }

        // Like Windows, the library counts 1024 MB in each GB.
        private static float Gigabytes(ISensor[] sensors, string name)
        {
            ISensor sensor = sensors.FirstOrDefault(x => x.Name == name && (x.SensorType == SensorType.Data || x.SensorType == SensorType.SmallData));
            return Clean(sensor?.Value, null) / (sensor?.SensorType == SensorType.SmallData ? 1024 : 1);
        }

        /// <summary>A short name of each device, or null unless there is more than one of the same kind.</summary>
        private static Dictionary<IHardware, string> DeviceNames(IList<IHardware> hardware)
        {
            Dictionary<IHardware, string> names = hardware.ToDictionary(x => x, x => (string)null);

            foreach (IGrouping<HardwareType, IHardware> kind in hardware.GroupBy(Kind))
            {
                bool named = kind.Key == HardwareType.Cpu || kind.Key == Gpu || kind.Key == HardwareType.Storage;
                if (!named || kind.Count() == 1)
                    continue;

                foreach (IGrouping<string, IHardware> same in kind.GroupBy(x => kind.Key == HardwareType.Cpu ? "CPU" : ShortName(x.Name)))
                {
                    int number = 1;
                    foreach (IHardware item in same)
                        names[item] = same.Key + (same.Count() > 1 ? " #" + number++ : "");
                }
            }

            return names;
        }

        /// <summary>Leaves out the brands and the second half of drive part numbers.</summary>
        internal static string ShortName(string name)
        {
            string text = Regex.Replace(name, @"\((R|TM)\)", "", RegexOptions.IgnoreCase);
            string brief = Regex.Replace(text, @"\b(NVIDIA|GeForce|AMD|Radeon|Intel|Graphics|WDC|TOSHIBA)(?=\s|$)", "", RegexOptions.IgnoreCase);
            brief = Regex.Replace(brief, @"(?<=\w{6})-\d[A-Z0-9]{5,6}$", "");
            brief = Regex.Replace(brief, @"\s+", " ").Trim();
            return brief.Length > 0 ? brief : text.Trim();
        }

        private static HardwareType Kind(IHardware hardware)
        {
            HardwareType type = hardware.HardwareType;
            return type == HardwareType.GpuAmd || type == HardwareType.GpuIntel ? Gpu : type;
        }

        private sealed class Rule
        {
            private readonly SensorType type;
            private readonly string[] sensorNames;

            public Rule(Level level, Card card, string label, HardwareType hardware, SensorType type, params string[] sensorNames)
            {
                Level = level;
                Card = card;
                Label = label;
                Hardware = hardware;
                this.type = type;
                this.sensorNames = sensorNames;
            }

            public Level Level { get; }

            public Card Card { get; }

            /// <summary>The label when there is only one device. Otherwise, it is the device name and the suffix.</summary>
            public string Label { get; }

            public string Suffix { get; set; } = "";

            /// <summary>The color of the first device.</summary>
            public int? Color { get; set; }

            public HardwareType Hardware { get; }

            public float Scale { get; set; } = 1;

            public bool HideZero { get; set; }

            /// <summary>Name of the sensor with the used memory, or null if the value isn't about memory.</summary>
            public string Used { get; set; }

            public string Total { get; set; }

            /// <summary>If no name matches, use the highest value among the sensors accepted here.</summary>
            public Func<string, bool> HighestOf { get; set; }

            public ISensor Find(ISensor[] sensors)
            {
                foreach (string name in sensorNames)
                {
                    ISensor match = sensors.FirstOrDefault(x => x.SensorType == type && x.Name == name);
                    if (match != null)
                        return match;
                }

                if (HighestOf == null)
                    return null;

                return sensors.Where(x => x.SensorType == type && HighestOf(x.Name))
                              .OrderByDescending(x => x.Value ?? float.MinValue)
                              .FirstOrDefault();
            }
        }
    }
}
