using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using LibreHardwareMonitor.Hardware;

namespace PcGraph
{
    /// <summary>Opens, reads and closes the sensor library, always on the same background thread.</summary>
    internal sealed class Reader
    {
        private const int Interval = 1000;
        private const int CloseTimeout = 15000;

        private readonly Action<DateTime, List<Reading>> onRead;
        private readonly HashSet<IHardware> known = new HashSet<IHardware>();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly Thread thread;
        private volatile bool networkChanged = true;

        /// <param name="onRead">Called on the background thread after each reading.</param>
        public Reader(Action<DateTime, List<Reading>> onRead)
        {
            this.onRead = onRead;
            thread = new Thread(Run) { IsBackground = true, Name = "Reader" };
        }

        public void Start() => thread.Start();

        /// <summary>Stops the loop and waits until the library is closed.</summary>
        public void Stop()
        {
            stop.Set();
            if (thread.IsAlive)
                thread.Join(CloseTimeout);
        }

        /// <summary>Updates the hardware and returns the values of the sensor table.</summary>
        internal List<Reading> Read(IList<IHardware> hardware, string adapter)
        {
            var ready = new HashSet<IHardware>();
            known.IntersectWith(hardware);

            foreach (IHardware item in hardware)
            {
                try
                {
                    item.Update();
                    foreach (IHardware sub in item.SubHardware)
                        sub.Update();
                }
                catch (Exception)
                {
                    // One faulty device must not stop the others. It leaves a gap.
                    continue;
                }

                // The library also keeps 24 hours of every sensor. Turn that off to save memory.
                foreach (ISensor sensor in item.SubHardware.SelectMany(x => x.Sensors).Concat(item.Sensors))
                {
                    if (sensor.ValuesTimeWindow != TimeSpan.Zero)
                        sensor.ValuesTimeWindow = TimeSpan.Zero;
                }

                // The first reading of a device is discarded: drives report a false activity near 100%.
                if (!known.Add(item))
                    ready.Add(item);
            }

            return Rules.Read(hardware, ready, adapter);
        }

        private void Run()
        {
            NetworkAddressChangedEventHandler onNetworkChange = (sender, e) => networkChanged = true;
            NetworkChange.NetworkAddressChanged += onNetworkChange;

            var computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMemoryEnabled = true,
                IsMotherboardEnabled = true,
                IsStorageEnabled = true,
                IsNetworkEnabled = true
            };

            try
            {
                computer.Open();

                string adapter = null;
                Stopwatch clock = Stopwatch.StartNew();
                long next = 0;
                while (!stop.WaitOne((int)Math.Max(0, next - clock.ElapsedMilliseconds)))
                {
                    DateTime time = DateTime.UtcNow;
                    adapter = CheckNetwork(adapter);

                    IList<IHardware> hardware = List(computer);
                    if (hardware != null)
                        onRead(time, Read(hardware, adapter));

                    // Drives can take over a second to answer when they are busy. Then read again right away.
                    next = Math.Max(next + Interval, clock.ElapsedMilliseconds);
                }
            }
            finally
            {
                NetworkChange.NetworkAddressChanged -= onNetworkChange;
                computer.Close();
            }
        }

        private string CheckNetwork(string adapter)
        {
            if (!networkChanged && adapter != null)
                return adapter;

            networkChanged = false;
            try
            {
                return Net.FindActive();
            }
            catch (NetworkInformationException)
            {
                networkChanged = true;
                return adapter;
            }
        }

        private static IList<IHardware> List(Computer computer)
        {
            try
            {
                return computer.Hardware;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                // A drive was plugged in or removed while the library was making the list.
                return null;
            }
        }
    }
}
