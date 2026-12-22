using System;
using System.Collections.Generic;
using System.Linq;
using LibreHardwareMonitor.Hardware;

namespace PcGraph
{
    /// <summary>One value of one line at one moment. NaN is a gap.</summary>
    internal sealed class Reading
    {
        /// <summary>Identifies the line between readings.</summary>
        public string Key { get; set; }

        public Level Level { get; set; }

        public string Unit { get; set; }

        public string Label { get; set; }

        public float Value { get; set; }

        /// <summary>Hide the line while it has only read 0, which means that nothing is connected or readable.</summary>
        public bool HideZero { get; set; }
    }

    /// <summary>The sensor table: which library sensors are shown, and how.</summary>
    internal static class Rules
    {
        // In the order of the graphs on screen.
        public static readonly string[] Units = { "%", "Mbit/s", "°C", "W", "MHz", "RPM" };

        private const float BytesToMbit = 8f / 1000 / 1000;

        private static readonly Rule[] Table =
        {
            new Rule(Level.Basic, "CPU", "%", HardwareType.Cpu, SensorType.Load, "CPU Total"),
            new Rule(Level.Basic, "RAM", "%", HardwareType.Memory, SensorType.Load, "Memory"),
            new Rule(Level.Basic, "GPU", "%", Gpu, SensorType.Load, "GPU Core", "D3D 3D"),
            new Rule(Level.Basic, "Drive", "%", HardwareType.Storage, SensorType.Load, "Total Activity"),
            new Rule(Level.Basic, "Download", "Mbit/s", HardwareType.Network, SensorType.Throughput, "Download Speed") { Scale = BytesToMbit },
            new Rule(Level.Basic, "Upload", "Mbit/s", HardwareType.Network, SensorType.Throughput, "Upload Speed") { Scale = BytesToMbit },
            new Rule(Level.Medium, "Busiest core", "%", HardwareType.Cpu, SensorType.Load, "CPU Core Max"),
            new Rule(Level.Medium, "GPU memory", "%", Gpu, SensorType.Load, "GPU Memory"),
            new Rule(Level.Medium, "CPU temp", "°C", HardwareType.Cpu, SensorType.Temperature, "CPU Package", "Core (Tctl/Tdie)", "Core (Tdie)", "Core (Tctl)")
            {
                HighestOf = name => !name.Contains("Distance to TjMax")
            },
            new Rule(Level.Medium, "GPU temp", "°C", Gpu, SensorType.Temperature, "GPU Core"),
            new Rule(Level.Full, "GPU hot spot", "°C", Gpu, SensorType.Temperature, "GPU Hot Spot"),
            // NVMe drives use the second name. The library reports 0 when it can't read the temperature.
            new Rule(Level.Full, "Drive temp", "°C", HardwareType.Storage, SensorType.Temperature, "Temperature", "Composite Temperature") { HideZero = true },
            // The library reports 0 W without the PawnIO driver.
            new Rule(Level.Full, "CPU power", "W", HardwareType.Cpu, SensorType.Power, "CPU Package", "Package") { HideZero = true },
            new Rule(Level.Full, "GPU power", "W", Gpu, SensorType.Power, "GPU Package", "GPU Power") { HideZero = true },
            // Leaves out "Bus Speed" and the "Memory", "Fabric" and "Uncore" clocks of AMD processors.
            new Rule(Level.Full, "CPU clock", "MHz", HardwareType.Cpu, SensorType.Clock) { HighestOf = name => name.Contains("Core") },
            new Rule(Level.Full, "GPU clock", "MHz", Gpu, SensorType.Clock, "GPU Core")
        };

        // Stands for the three GPU types. See Kind.
        private const HardwareType Gpu = HardwareType.GpuNvidia;

        /// <param name="hardware">Everything the library lists.</param>
        /// <param name="ready">The hardware with a valid reading. The rest leaves a gap.</param>
        /// <param name="adapter">Identifier of the active network adapter, or null.</param>
        public static List<Reading> Read(IList<IHardware> hardware, ICollection<IHardware> ready, string adapter)
        {
            var readings = new List<Reading>();
            Dictionary<IHardware, string> names = DeviceNames(hardware);

            foreach (Rule rule in Table)
            {
                foreach (IHardware item in hardware)
                {
                    if (Kind(item) != rule.Hardware || !ready.Contains(item) || !IsWanted(item, adapter))
                        continue;

                    ISensor sensor = rule.Find(item.Sensors);
                    if (sensor == null)
                        continue;

                    // The network lines continue when the active adapter changes.
                    string device = rule.Hardware == HardwareType.Network ? "" : item.Identifier.ToString();
                    readings.Add(new Reading
                    {
                        Key = rule.Label + device,
                        Level = rule.Level,
                        Unit = rule.Unit,
                        Label = rule.Label + names[item],
                        Value = Clean(sensor.Value, rule),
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
                        Unit = "RPM",
                        Label = sensor.Name + names[item],
                        Value = Clean(sensor.Value, null),
                        HideZero = true
                    });
                }
            }

            return readings;
        }

        private static bool IsWanted(IHardware item, string adapter)
        {
            switch (item.HardwareType)
            {
                case HardwareType.Memory:
                    return item.Name == "Total Memory";
                case HardwareType.Network:
                    return item.Identifier.ToString() == adapter;
                default:
                    return true;
            }
        }

        private static float Clean(float? value, Rule rule)
        {
            if (value == null || float.IsNaN(value.Value) || float.IsInfinity(value.Value))
                return float.NaN;

            float scaled = value.Value * (rule?.Scale ?? 1);
            return rule?.Unit == "%" ? Math.Max(0, Math.Min(100, scaled)) : scaled;
        }

        /// <summary>The text added to the labels: empty, unless there is more than one device of the same kind.</summary>
        private static Dictionary<IHardware, string> DeviceNames(IList<IHardware> hardware)
        {
            Dictionary<IHardware, string> names = hardware.ToDictionary(x => x, x => "");

            foreach (IGrouping<HardwareType, IHardware> kind in hardware.GroupBy(Kind))
            {
                bool named = kind.Key == HardwareType.Cpu || kind.Key == Gpu || kind.Key == HardwareType.Storage;
                if (!named || kind.Count() == 1)
                    continue;

                foreach (IGrouping<string, IHardware> same in kind.GroupBy(x => x.Name))
                {
                    int number = 1;
                    foreach (IHardware item in same)
                        names[item] = " (" + same.Key + (same.Count() > 1 ? " #" + number++ : "") + ")";
                }
            }

            return names;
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

            public Rule(Level level, string label, string unit, HardwareType hardware, SensorType type, params string[] sensorNames)
            {
                Level = level;
                Label = label;
                Unit = unit;
                Hardware = hardware;
                this.type = type;
                this.sensorNames = sensorNames;
            }

            public Level Level { get; }

            public string Label { get; }

            public string Unit { get; }

            public HardwareType Hardware { get; }

            public float Scale { get; set; } = 1;

            public bool HideZero { get; set; }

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
