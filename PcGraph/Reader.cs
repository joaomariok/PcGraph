using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;

namespace PcGraph
{
    /// <summary>Opens, reads and closes the sensor library, always on the same background thread.</summary>
    internal sealed class Reader
    {
        private const int Interval = 1000;
        private const int CloseTimeout = 15000;

        // Reading the health of a drive, which has its temperature, can take over a second. So it is read only once per this many readings.
        private const int DriveInterval = 60;

        private readonly Action<DateTime, List<Reading>> onRead;
        private readonly Func<IHardware, DriveTimes> readTimes;
        private readonly Dictionary<IHardware, Drive> drives = new Dictionary<IHardware, Drive>();
        private readonly HashSet<IHardware> known = new HashSet<IHardware>();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly Thread thread;
        private volatile bool networkChanged = true;
        private int count;

        /// <param name="onRead">Called on the background thread after each reading.</param>
        public Reader(Action<DateTime, List<Reading>> onRead)
            : this(onRead, x => x is StorageDevice drive ? Native.ReadDrive(drive.Storage.PhysicalPath) : null)
        {
        }

        internal Reader(Action<DateTime, List<Reading>> onRead, Func<IHardware, DriveTimes> readTimes)
        {
            this.onRead = onRead;
            this.readTimes = readTimes;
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
        internal List<Reading> Read(IList<IHardware> hardware, string adapter, Memory memory)
        {
            var ready = new HashSet<IHardware>();
            var driveUse = new Dictionary<IHardware, float>();

            count++;
            known.IntersectWith(hardware);
            foreach (IHardware removed in drives.Keys.Except(hardware).ToList())
                drives.Remove(removed);

            foreach (IHardware item in hardware)
            {
                if (item.HardwareType == HardwareType.Storage)
                {
                    driveUse.Add(item, ReadDrive(item));
                    if (drives[item].IsReady)
                        ready.Add(item);
                }
                else if (Update(item) && !known.Add(item))
                {
                    // Some values are about the time since the previous reading, so the first one is discarded.
                    ready.Add(item);
                }
            }

            return Rules.Read(hardware, ready, adapter, memory, driveUse);
        }

        /// <summary>Returns false if the device failed. One faulty device must not stop the others. It leaves a gap.</summary>
        private static bool Update(IHardware hardware)
        {
            try
            {
                hardware.Update();
                foreach (IHardware sub in hardware.SubHardware)
                    sub.Update();
            }
            catch (Exception)
            {
                return false;
            }

            // The library also keeps 24 hours of every sensor. Turn that off to save memory.
            foreach (ISensor sensor in hardware.SubHardware.SelectMany(x => x.Sensors).Concat(hardware.Sensors))
            {
                if (sensor.ValuesTimeWindow != TimeSpan.Zero)
                    sensor.ValuesTimeWindow = TimeSpan.Zero;
            }

            return true;
        }

        /// <summary>Returns the use of a drive since the previous reading, and updates its sensors if it is time to.</summary>
        private float ReadDrive(IHardware hardware)
        {
            bool isNew = !drives.TryGetValue(hardware, out Drive drive);
            if (isNew)
            {
                drive = new Drive { NextUpdate = count };
                drives.Add(hardware, drive);
            }

            DriveTimes times = readTimes(hardware);
            float use = times?.UseSince(drive.Times) ?? float.NaN;

            if (count >= drive.NextUpdate)
            {
                // The later updates of each drive are in different readings, so that they don't add up.
                drive.IsReady = Update(hardware);
                drive.NextUpdate = count + DriveInterval + (isNew ? drives.Count - 1 : 0);

                // The update counts as activity of the drive, so leave it out.
                times = readTimes(hardware);
            }

            drive.Times = times;
            return use;
        }

        private void Run()
        {
            NetworkAddressChangedEventHandler onNetworkChange = (sender, e) => networkChanged = true;
            NetworkChange.NetworkAddressChanged += onNetworkChange;

            var computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true,
                IsMotherboardEnabled = true,
                IsStorageEnabled = true,
                IsNetworkEnabled = true
            };

            try
            {
                computer.Open();

                string adapter = null;
                bool isFirst = true;
                Stopwatch clock = Stopwatch.StartNew();
                long next = 0;
                while (!stop.WaitOne((int)Math.Max(0, next - clock.ElapsedMilliseconds)))
                {
                    DateTime time = DateTime.UtcNow;
                    adapter = CheckNetwork(adapter);

                    IList<IHardware> hardware = List(computer);
                    if (hardware != null)
                    {
                        List<Reading> readings = Read(hardware, adapter, Native.ReadMemory());

                        // Most devices have no values in the first reading. Wait for the second to show them all at once.
                        if (!isFirst)
                            onRead(time, readings);

                        isFirst = false;
                    }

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

        private sealed class Drive
        {
            /// <summary>The counters at the previous reading, or null.</summary>
            public DriveTimes Times { get; set; }

            /// <summary>Number of the reading that updates the sensors.</summary>
            public int NextUpdate { get; set; }

            /// <summary>False if the last update failed.</summary>
            public bool IsReady { get; set; }
        }
    }
}
