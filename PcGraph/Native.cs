using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PcGraph
{
    /// <summary>The memory of the PC, in GB. Like Windows, it counts 1024 MB in each GB.</summary>
    internal sealed class Memory
    {
        public float Used { get; set; }

        public float Total { get; set; }
    }

    /// <summary>Counters of a drive at one moment. Only the difference between two moments has a meaning.</summary>
    internal sealed class DriveTimes
    {
        public long Idle { get; set; }

        public long Total { get; set; }

        /// <summary>Percentage of the time that the drive was busy since then, or NaN if unknown.</summary>
        public float UseSince(DriveTimes before)
        {
            if (before == null || Total <= before.Total)
                return float.NaN;

            // The two counters aren't read at exactly the same moment.
            double idle = (double)(Idle - before.Idle) / (Total - before.Total);
            return (float)(100 - 100 * Math.Max(0, Math.Min(1, idle)));
        }
    }

    /// <summary>Values that Windows gives much faster than the sensor library.</summary>
    internal static class Native
    {
        private const int DiskPerformance = 0x70020;
        private const int ShareAll = 7;
        private const int OpenExisting = 3;

        /// <summary>Returns null if Windows doesn't answer.</summary>
        public static Memory ReadMemory()
        {
            var status = new MemoryStatus { Length = Marshal.SizeOf(typeof(MemoryStatus)) };
            if (!GlobalMemoryStatusEx(ref status))
                return null;

            const float Gigabyte = 1024 * 1024 * 1024;
            return new Memory { Used = (status.Total - status.Free) / Gigabyte, Total = status.Total / Gigabyte };
        }

        /// <summary>Returns null if Windows doesn't answer. Windows keeps these counters, so this doesn't access the drive.</summary>
        public static DriveTimes ReadDrive(string path)
        {
            using (SafeFileHandle drive = CreateFile(path, 0, ShareAll, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero))
            {
                if (drive.IsInvalid || !DeviceIoControl(drive, DiskPerformance, IntPtr.Zero, 0, out DriveStatus status, Marshal.SizeOf(typeof(DriveStatus)), out _, IntPtr.Zero))
                    return null;

                return new DriveTimes { Idle = status.IdleTime, Total = status.QueryTime };
            }
        }

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string name, int access, int share, IntPtr security, int creation, int flags, IntPtr template);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(SafeFileHandle device, int code, IntPtr input, int inputSize, out DriveStatus output, int outputSize, out int returned, IntPtr overlapped);

        // MEMORYSTATUSEX
        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public int Length;
            public int Load;
            public ulong Total;
            public ulong Free;
            public ulong TotalPageFile;
            public ulong FreePageFile;
            public ulong TotalVirtual;
            public ulong FreeVirtual;
            public ulong FreeExtendedVirtual;
        }

        // DISK_PERFORMANCE
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DriveStatus
        {
            public long BytesRead;
            public long BytesWritten;
            public long ReadTime;
            public long WriteTime;
            public long IdleTime;
            public int ReadCount;
            public int WriteCount;
            public int QueueDepth;
            public int SplitCount;
            public long QueryTime;
            public int DeviceNumber;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 8)]
            public string ManagerName;
        }
    }
}
