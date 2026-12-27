using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QuickBenchmark.Bench
{
    /// <summary>Names of the PC's components, from the registry and kernel32 (no WMI here: slow, and antivirus-sensitive).</summary>
    internal static class HardwareInfo
    {
        public static string Cpu =>
            Clean(Read(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString")) ?? "CPU";

        public static string Windows
        {
            get
            {
                const string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
                string build = Read(key, "CurrentBuildNumber");
                int.TryParse(build, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number);
                // The registry's ProductName still says "Windows 10" on Windows 11.
                string name = (Read(key, "ProductName") ?? "Windows");
                if (number >= 22000) name = name.Replace("Windows 10", "Windows 11");
                return (name + " " + Read(key, "DisplayVersion")).Trim() + (number > 0 ? " (" + build + ")" : "");
            }
        }

        private const string BiosKey = @"HARDWARE\DESCRIPTION\System\BIOS";

        public static string Manufacturer => Clean(Read(BiosKey, "SystemManufacturer")) ?? "";

        /// <summary>Such as "LENOVO Legion Pro 5 16ARX8". Lenovo keeps the readable name in the version field.</summary>
        public static string Model
        {
            get
            {
                bool lenovo = Manufacturer.IndexOf("LENOVO", StringComparison.OrdinalIgnoreCase) >= 0;
                return Clean(Manufacturer + " " + Read(BiosKey, lenovo ? "SystemVersion" : "SystemProductName"));
            }
        }

        public static string Bios => Clean(Read(BiosKey, "BIOSVersion") + " (" + Read(BiosKey, "BIOSReleaseDate") + ")");

        public static int BaseMhz
        {
            get
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                    return k?.GetValue("~MHz") as int? ?? 0;
            }
        }

        public static double RamGb => Math.Round(Status().TotalPhys / (1024.0 * 1024 * 1024));

        public static ulong AvailableMemoryBytes => Status().AvailPhys;

        public static bool OnBattery => SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;

        internal static string Clean(string s) => string.IsNullOrWhiteSpace(s) ? null
            : Regex.Replace(Regex.Replace(s, @"\((R|TM|C)\)", "", RegexOptions.IgnoreCase), @"\s+", " ").Trim();

        private static string Read(string path, string value)
        {
            using (var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default))
            using (var k = hive.OpenSubKey(path))
                return k?.GetValue(value) as string;
        }

        private static MemoryStatus Status()
        {
            var s = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (!GlobalMemoryStatusEx(ref s)) throw new System.ComponentModel.Win32Exception();
            return s;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length, MemoryLoad;
            public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    }
}
