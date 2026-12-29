using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    /// <summary>From the quietest to the fastest; Custom cannot be compared.</summary>
    internal enum PerformanceProfile { Eco, Standard, Full, Custom }

    internal enum ProfileSource
    {
        /// <summary>The mode chosen with the laptop's own key or app.</summary>
        Manufacturer,
        /// <summary>Only the Windows power mode is known; the manufacturer's mode can differ.</summary>
        Windows,
        /// <summary>Chosen by hand in the window.</summary>
        User,
    }

    /// <summary>Reads the performance profile in use. Never changes it.</summary>
    internal static class ProfileReader
    {
        public static bool IsLaptop
        {
            get
            {
                try { return PowerDeterminePlatformRole() == 2; } // PlatformRoleMobile
                catch (Exception ex)
                {
                    Log.Error("Platform role", ex);
                    return false;
                }
            }
        }

        public static bool IsLenovo => HardwareInfo.Manufacturer.IndexOf("LENOVO", StringComparison.OrdinalIgnoreCase) >= 0;
        public static bool IsAcer => HardwareInfo.Manufacturer.IndexOf("ACER", StringComparison.OrdinalIgnoreCase) >= 0;
        internal static bool IsAsus => HardwareInfo.Manufacturer.IndexOf("ASUS", StringComparison.OrdinalIgnoreCase) >= 0;

        public static PerformanceProfile? Read(out ProfileSource source)
        {
            source = ProfileSource.Manufacturer;
            var profile = ReadManufacturer();
            if (profile.HasValue) return profile;
            source = ProfileSource.Windows;
            try { return ReadWindows(); }
            catch (Exception ex) // Windows 10 before 1709
            {
                Log.Info("Windows power mode not available: " + ex.Message);
                return null;
            }
        }

        /// <summary>The profile in use, from the firmware when a test runs with administrator rights; null on a desktop PC.</summary>
        public static PerformanceProfile? Read(ElevatedSensors elevated, out ProfileSource source)
        {
            source = ProfileSource.Manufacturer;
            return !IsLaptop ? null : elevated?.Profile ?? Read(out source);
        }

        /// <summary>Lenovo laptops: see ElevatedSensors.</summary>
        private static PerformanceProfile? ReadManufacturer()
        {
            try
            {
                if (IsAsus) return ReadAsus();
            }
            catch (Exception ex) { Log.Info("Manufacturer profile not available: " + ex.Message); }
            return null;
        }

        // ---- ASUS (ROG, TUF, Vivobook, Zenbook) -----------------------------------

        private const uint AsusPerformanceMode = 0x00120075, AsusFanProfile = 0x00110019;
        internal const uint AsusCpuTemperature = 0x00120094;

        /// <summary>The ASUS system driver; it also answers without administrator rights.</summary>
        internal static SafeFileHandle OpenAsus()
        {
            if (!IsAsus) throw new NotSupportedException("not an ASUS PC");
            var driver = CreateFile(@"\\.\ATKACPI", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
            if (driver.IsInvalid) throw new Win32Exception();
            return driver;
        }

        private static PerformanceProfile? ReadAsus()
        {
            using (var driver = OpenAsus())
            {
                return FromAsus(AsusStatus(driver, AsusPerformanceMode), false) ?? FromAsus(AsusStatus(driver, AsusFanProfile), true);
            }
        }

        /// <summary>Calls the read-only firmware method DSTS. Bit 16 of the answer = supported; the low bits hold the value.</summary>
        internal static uint AsusStatus(SafeFileHandle driver, uint device)
        {
            const uint controlCode = 0x0022240C, dsts = 0x53545344;
            var input = new[] { dsts, 8u, device, 0u };
            var output = new uint[4];
            if (!DeviceIoControl(driver, controlCode, input, 16, output, 16, out _, IntPtr.Zero)) throw new Win32Exception();
            return output[0];
        }

        internal static PerformanceProfile? FromAsus(uint status, bool fanProfile)
        {
            if ((status & 0x10000) == 0) return null;
            switch (status & 0xFF)
            {
                case 0: return PerformanceProfile.Standard;
                case 1: return fanProfile ? PerformanceProfile.Eco : PerformanceProfile.Full;
                case 2: return fanProfile ? PerformanceProfile.Full : PerformanceProfile.Eco;
                case 3: return PerformanceProfile.Full;
                case 4: return PerformanceProfile.Custom;
                default: return null;
            }
        }

        // ---- Windows ----------------------------------------------------------------

        private static PerformanceProfile? ReadWindows()
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr pointer) != 0) return null;
            Guid plan = (Guid)Marshal.PtrToStructure(pointer, typeof(Guid));
            LocalFree(pointer);
            Guid mode = PowerGetEffectiveOverlayScheme(out Guid overlay) == 0 ? overlay : Guid.Empty;
            return FromWindows(plan, mode);
        }

        /// <param name="plan">Control Panel power plan.</param>
        /// <param name="mode">Power mode of the Settings app.</param>
        internal static PerformanceProfile FromWindows(Guid plan, Guid mode)
        {
            if (plan == new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c") || mode == new Guid("ded574b5-45a0-4f42-8737-46345c09c238"))
                return PerformanceProfile.Full;
            if (plan == new Guid("a1841308-3541-4fab-bc81-f71556f20b4a") || mode == new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"))
                return PerformanceProfile.Eco;
            return PerformanceProfile.Standard;
        }

        [DllImport("powrprof.dll")]
        private static extern int PowerDeterminePlatformRole();

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, uint[] input, uint inputSize,
            [Out] uint[] output, uint outputSize, out uint returned, IntPtr overlapped);
    }

    /// <summary>What another profile would bring, as fractions: 0.1 = 10 % faster.</summary>
    internal sealed class ProfileGain
    {
        public PerformanceProfile Target;
        public double Cpu, Gpu;
        /// <summary>The latest run of this PC with the target profile; null = estimated from published tests of other laptops.</summary>
        public BenchmarkResult Run;
        public bool Measured => Run != null;
        /// <summary>Lowest and highest gains seen in the published tests; zero when measured.</summary>
        public double CpuLow, CpuHigh, GpuLow, GpuHigh;

        /// <summary>
        /// Typical values from published tests of gaming laptops (sources in README.md). "Cpu" is the all-cores speed:
        /// a single core hardly changes with the profile. "Gpu" is the speed in games.
        /// </summary>
        private static ProfileGain Typical(PerformanceProfile from, PerformanceProfile to)
        {
            if (from == PerformanceProfile.Standard)
                return new ProfileGain { Target = to, Cpu = 0.08, CpuLow = 0, CpuHigh = 0.15, Gpu = 0.15, GpuLow = 0, GpuHigh = 0.55 };
            return to == PerformanceProfile.Standard
                ? new ProfileGain { Target = to, Cpu = 0.05, CpuLow = 0, CpuHigh = 0.20, Gpu = 0.30, GpuLow = 0.20, GpuHigh = 0.60 }
                : new ProfileGain { Target = to, Cpu = 0.13, CpuLow = 0, CpuHigh = 0.25, Gpu = 0.50, GpuLow = 0.20, GpuHigh = 0.90 };
        }

        /// <summary>The gains of the faster profiles; empty when nothing can be said (see To) or already the fastest.</summary>
        public static IReadOnlyList<ProfileGain> Estimate(BenchmarkResult r, IReadOnlyList<BenchmarkResult> history) =>
            All.Where(p => p > r.Profile).Select(p => To(p, r, history)).Where(g => g != null).ToList();

        /// <summary>From the slowest to the fastest, without the custom profile.</summary>
        public static readonly IReadOnlyList<PerformanceProfile> All = new[] { PerformanceProfile.Eco, PerformanceProfile.Standard, PerformanceProfile.Full };

        /// <summary>
        /// What changes with another profile, faster or slower. Null when nothing can be said: custom or unknown
        /// profile, desktop PC, on battery (every profile is then held back), no graphics card, failed test or same profile.
        /// </summary>
        public static ProfileGain To(PerformanceProfile target, BenchmarkResult r, IReadOnlyList<BenchmarkResult> history)
        {
            if (!r.IsLaptop || r.OnBattery || r.SoftwareGpu || !r.Profile.HasValue || r.Profile == target
                || r.Profile == PerformanceProfile.Custom || !Scores(r, out double cpu, out double gpu)) return null;
            var other = history.FirstOrDefault(h => h.Profile == target && h.Cpu == r.Cpu && h.Gpu == r.Gpu && !h.OnBattery && h.IsComparableTo(r) && Scores(h, out _, out _));
            if (other != null)
            {
                Scores(other, out double otherCpu, out double otherGpu);
                return new ProfileGain { Target = target, Cpu = otherCpu / cpu - 1, Gpu = otherGpu / gpu - 1, Run = other };
            }
            if (r.IntegratedGpu) return null; // the published tests are about graphics cards
            if (target > r.Profile) return Typical(r.Profile.Value, target);
            var back = Typical(target, r.Profile.Value);
            return new ProfileGain
            {
                Target = target,
                Cpu = Inverse(back.Cpu), CpuLow = Inverse(back.CpuHigh), CpuHigh = Inverse(back.CpuLow),
                Gpu = Inverse(back.Gpu), GpuLow = Inverse(back.GpuHigh), GpuHigh = Inverse(back.GpuLow),
            };
        }

        private static double Inverse(double gain) => 1 / (1 + gain) - 1;

        private static bool Scores(BenchmarkResult r, out double cpu, out double gpu)
        {
            cpu = r[Category.CpuMulti]?.Score ?? 0;
            gpu = r[Category.Graphics]?.Score ?? 0;
            return cpu > 0 && gpu > 0;
        }
    }
}
