using System;
using System.Collections.Generic;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

namespace PcGraph.Tests
{
    internal sealed class FakeHardware : IHardware
    {
        private readonly List<FakeSensor> sensors = new List<FakeSensor>();
        private readonly List<IHardware> subHardware = new List<IHardware>();

        public FakeHardware(HardwareType type, string name, params string[] identifier)
        {
            HardwareType = type;
            Name = name;
            Identifier = new Identifier(identifier.Length > 0 ? identifier : new[] { type.ToString(), name });
        }

        public HardwareType HardwareType { get; }

        public Identifier Identifier { get; }

        public string Name { get; set; }

        public IHardware Parent => null;

        public ISensor[] Sensors => sensors.ToArray<ISensor>();

        public IHardware[] SubHardware => subHardware.ToArray();

        public IDictionary<string, string> Properties => null;

        public int Updates { get; private set; }

        public bool Fails { get; set; }

        public event SensorEventHandler SensorAdded { add { } remove { } }

        public event SensorEventHandler SensorRemoved { add { } remove { } }

        public FakeHardware With(SensorType type, string name, float? value)
        {
            sensors.Add(new FakeSensor(this, type, name, value));
            return this;
        }

        public FakeHardware WithSub(FakeHardware hardware)
        {
            subHardware.Add(hardware);
            return this;
        }

        public void Set(string name, float? value) => sensors.Single(x => x.Name == name).Value = value;

        public void Update()
        {
            Updates++;
            if (Fails)
                throw new InvalidOperationException("Faulty device");
        }

        public string GetReport() => null;

        public void Accept(IVisitor visitor) => throw new NotSupportedException();

        public void Traverse(IVisitor visitor) => throw new NotSupportedException();
    }

    internal sealed class FakeSensor : ISensor
    {
        public FakeSensor(IHardware hardware, SensorType type, string name, float? value)
        {
            Hardware = hardware;
            SensorType = type;
            Name = name;
            Value = value;
            Identifier = new Identifier(hardware.Identifier, type.ToString(), name);
        }

        public IControl Control => null;

        public IHardware Hardware { get; }

        public Identifier Identifier { get; }

        public int Index => 0;

        public bool IsDefaultHidden => false;

        public float? Max => null;

        public float? Min => null;

        public string Name { get; set; }

        public IReadOnlyList<IParameter> Parameters => null;

        public SensorType SensorType { get; }

        public float? Value { get; set; }

        public IEnumerable<SensorValue> Values => throw new NotSupportedException("The app keeps its own history");

        public TimeSpan ValuesTimeWindow { get; set; } = TimeSpan.FromDays(1);

        public void ResetMin()
        {
        }

        public void ResetMax()
        {
        }

        public void ClearValues()
        {
        }

        public void Accept(IVisitor visitor) => throw new NotSupportedException();

        public void Traverse(IVisitor visitor) => throw new NotSupportedException();
    }
}
