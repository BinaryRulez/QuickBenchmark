using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    internal struct SensorReading
    {
        /// <summary>Degrees Celsius; null when the PC does not report the temperature.</summary>
        public double? Cpu, Gpu;
        /// <summary>True when Windows or the graphics driver says that heat is slowing the component right now.</summary>
        public bool CpuThermalLimit, GpuThermalLimit;
        public bool GpuPowerLimit;
        public double? GpuMhz, GpuWatts, GpuLoad;
        public int? CpuFan, GpuFan;
    }

    /// <summary>
    /// Temperatures readable without administrator rights or a kernel driver:
    /// - processor: the manufacturer's own sensor (ASUS; Lenovo with ElevatedSensors), then the ACPI thermal zones, through Windows performance counters. Many PCs have none, or one
    ///   that never moves. Otherwise the graphics part built into the processor, when it reports a temperature;
    /// - graphics card: NVIDIA's NVML, otherwise the value shown by the Task Manager (any recent driver).
    /// Every source is optional: a failure only leaves the value empty.
    /// </summary>
    internal sealed class Sensors : IDisposable
    {
        private readonly ElevatedSensors _elevated;
        private readonly SafeFileHandle _asus;
        private readonly ThermalZones _zones;
        private readonly Nvml _nvml;
        private readonly GpuEngines _engines;
        private readonly AdapterTemperature _gpu, _integrated;

        /// <param name="tested">The adapter the graphics test uses; null when there is none.</param>
        /// <param name="elevated">Null unless the laptop needs it and the user agreed. Not disposed here.</param>
        public Sensors(IReadOnlyList<GpuAdapter> adapters, GpuAdapter tested, ElevatedSensors elevated)
        {
            _elevated = elevated;
            if (ProfileReader.IsAsus) _asus = Try("ASUS temperature", ProfileReader.OpenAsus);
            _zones = Try("Thermal zones", () => new ThermalZones());
            if (tested == null) return;
            if (tested.VendorId == GpuAdapter.Nvidia) _nvml = Try("NVML", () => new Nvml(tested.Name));
            if (_nvml == null) _engines = Try("Graphics load", () => new GpuEngines(tested.Luid));
            _gpu = Try("Graphics temperature", () => new AdapterTemperature(tested.Luid));
            var integrated = adapters.FirstOrDefault(a => a.Integrated);
            if (integrated != null) _integrated = Try("Integrated graphics temperature", () => new AdapterTemperature(integrated.Luid));
        }

        public SensorReading Read()
        {
            var r = new SensorReading();
            double? zone = null;
            if (_zones != null) zone = _zones.Read(out r.CpuThermalLimit);
            r.Cpu = _elevated?.Cpu ?? ReadAsus() ?? zone ?? _integrated?.Read();
            r.CpuFan = _elevated?.CpuFan;
            r.GpuFan = _elevated?.GpuFan;
            if (_nvml != null) r.Gpu = _nvml.Read(ref r);
            r.GpuLoad = r.GpuLoad ?? _engines?.Read();
            r.Gpu = r.Gpu ?? _gpu?.Read();
            return r;
        }

        private double? ReadAsus() =>
            _asus == null ? null : Plausible(ProfileReader.AsusStatus(_asus, ProfileReader.AsusCpuTemperature) & 0xFFFF);

        public void Dispose()
        {
            _asus?.Dispose();
            _zones?.Dispose();
            _nvml?.Dispose();
            _engines?.Dispose();
            _gpu?.Dispose();
            _integrated?.Dispose();
        }

        internal static double? Plausible(double celsius) => celsius > 5 && celsius < 125 ? celsius : (double?)null;

        private static T Try<T>(string name, Func<T> create) where T : class
        {
            try { return create(); }
            catch (Exception ex)
            {
                Log.Info(name + " not available: " + ex.Message);
                return null;
            }
        }

        // ---- Processor: ACPI thermal zones -------------------------------------

        private sealed class ThermalZones : IDisposable
        {
            private readonly IntPtr _query;
            private readonly IntPtr _temperature, _reasons;
            /// <summary>First value of each zone, until it moves: many PCs expose zones that never do.</summary>
            private readonly Dictionary<string, double> _still = new Dictionary<string, double>();
            private readonly HashSet<string> _alive = new HashSet<string>();

            public ThermalZones()
            {
                Pdh.Check(Pdh.PdhOpenQuery(null, IntPtr.Zero, out _query));
                try
                {
                    // "English" counters: the names are the same whatever the Windows language.
                    Pdh.Check(Pdh.PdhAddEnglishCounter(_query, @"\Thermal Zone Information(*)\High Precision Temperature", IntPtr.Zero, out _temperature));
                    Pdh.Check(Pdh.PdhAddEnglishCounter(_query, @"\Thermal Zone Information(*)\Throttle Reasons", IntPtr.Zero, out _reasons));
                    Pdh.Check(Pdh.PdhCollectQueryData(_query));
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            /// <summary>The hottest zone that has moved since the start.</summary>
            public double? Read(out bool thermalLimit)
            {
                thermalLimit = false;
                if (Pdh.PdhCollectQueryData(_query) != 0) return null;
                thermalLimit = Pdh.Values(_reasons).Any(v => ((int)v.Value & 1) != 0); // 1 = heat, 2 = electrical current
                double? hottest = null;
                foreach (var zone in Pdh.Values(_temperature))
                {
                    var celsius = Plausible(zone.Value / 10 - 273.15); // tenths of a kelvin
                    if (!celsius.HasValue) continue;
                    if (!_still.TryGetValue(zone.Key, out double first)) _still[zone.Key] = first = celsius.Value;
                    if (Math.Abs(celsius.Value - first) >= 1) _alive.Add(zone.Key);
                    if (_alive.Contains(zone.Key) && !(hottest >= celsius)) hottest = celsius;
                }
                return hottest;
            }

            public void Dispose() => Pdh.PdhCloseQuery(_query);
        }

        // ---- Any graphics adapter: its load, as in the Task Manager --------------

        private sealed class GpuEngines : IDisposable
        {
            private readonly IntPtr _query, _load;
            private readonly string _card;

            public GpuEngines(long luid)
            {
                _card = "_luid_0x" + ((uint)(luid >> 32)).ToString("X8") + "_0x" + ((uint)luid).ToString("X8") + "_";
                Pdh.Check(Pdh.PdhOpenQuery(null, IntPtr.Zero, out _query));
                try
                {
                    Pdh.Check(Pdh.PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _load));
                    Pdh.Check(Pdh.PdhCollectQueryData(_query));
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public double? Read() => Pdh.PdhCollectQueryData(_query) == 0 ? Busiest(Pdh.Values(_load), _card) : null;

            public void Dispose() => Pdh.PdhCloseQuery(_query);
        }

        /// <summary>Load of the busiest engine of a card: the sum over the programs that use it.</summary>
        internal static double? Busiest(IEnumerable<KeyValuePair<string, double>> values, string card)
        {
            var engines = values.Where(v => v.Key.IndexOf(card, StringComparison.OrdinalIgnoreCase) >= 0)
                .GroupBy(v => v.Key.Substring(v.Key.IndexOf(card, StringComparison.OrdinalIgnoreCase) + card.Length)).ToList();
            return engines.Count == 0 ? (double?)null : Math.Min(100, engines.Max(e => e.Sum(v => v.Value)));
        }

        /// <summary>Windows performance counters.</summary>
        private static class Pdh
        {
            public static List<KeyValuePair<string, double>> Values(IntPtr counter)
            {
                var values = new List<KeyValuePair<string, double>>();
                const uint asDouble = 0x200, moreData = 0x800007D2;
                int bytes = 0;
                if (PdhGetFormattedCounterArray(counter, asDouble, ref bytes, out int count, IntPtr.Zero) != moreData) return values;
                IntPtr buffer = Marshal.AllocHGlobal(bytes);
                try
                {
                    if (PdhGetFormattedCounterArray(counter, asDouble, ref bytes, out count, buffer) != 0) return values;
                    int size = Marshal.SizeOf(typeof(CounterItem));
                    for (int i = 0; i < count; i++)
                    {
                        var item = (CounterItem)Marshal.PtrToStructure(buffer + i * size, typeof(CounterItem));
                        if (item.Status <= 1) values.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(item.Name) ?? "", item.Value));
                    }
                }
                finally { Marshal.FreeHGlobal(buffer); }
                return values;
            }

            public static void Check(uint status)
            {
                if (status != 0) throw new InvalidOperationException("PDH 0x" + status.ToString("X8"));
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct CounterItem
            {
                public IntPtr Name;
                public uint Status;
                public double Value;
            }

            [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
            public static extern uint PdhOpenQuery(string source, IntPtr userData, out IntPtr query);

            [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
            public static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

            [DllImport("pdh.dll")]
            public static extern uint PdhCollectQueryData(IntPtr query);

            [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
            public static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref int bytes, out int count, IntPtr items);

            [DllImport("pdh.dll")]
            public static extern uint PdhCloseQuery(IntPtr query);
        }

        // ---- NVIDIA graphics cards ----------------------------------------------

        private sealed class Nvml : IDisposable
        {
            private const ulong SoftwarePower = 4, SoftwareThermal = 0x20, HardwareThermal = 0x40;
            private readonly IntPtr _device;

            public Nvml(string gpuName)
            {
                Check(nvmlInit_v2());
                try
                {
                    Check(nvmlDeviceGetCount_v2(out uint count));
                    for (uint i = 0; i < count; i++)
                    {
                        if (nvmlDeviceGetHandleByIndex_v2(i, out IntPtr device) != 0) continue;
                        var name = new StringBuilder(96);
                        bool same = nvmlDeviceGetName(device, name, (uint)name.Capacity) == 0
                            && gpuName.IndexOf(name.ToString(), StringComparison.OrdinalIgnoreCase) >= 0;
                        if (_device == IntPtr.Zero || same) _device = device;
                        if (same) break;
                    }
                    if (_device == IntPtr.Zero) throw new InvalidOperationException("no device");
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public double? Read(ref SensorReading r)
            {
                bool known = nvmlDeviceGetCurrentClocksThrottleReasons(_device, out ulong reasons) == 0;
                r.GpuThermalLimit = known && (reasons & (SoftwareThermal | HardwareThermal)) != 0;
                r.GpuPowerLimit = known && (reasons & SoftwarePower) != 0;
                if (nvmlDeviceGetClockInfo(_device, 0, out uint mhz) == 0) r.GpuMhz = mhz;
                if (nvmlDeviceGetPowerUsage(_device, out uint milliwatts) == 0) r.GpuWatts = milliwatts / 1000.0;
                if (nvmlDeviceGetUtilizationRates(_device, out var utilization) == 0) r.GpuLoad = utilization.Graphics;
                return nvmlDeviceGetTemperature(_device, 0, out uint celsius) == 0 ? Plausible(celsius) : null;
            }

            private static void Check(int status)
            {
                if (status != 0) throw new InvalidOperationException("NVML error " + status);
            }

            public void Dispose() => nvmlShutdown();

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlInit_v2();

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlShutdown();

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetCount_v2(out uint count);

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);

            [DllImport("nvml.dll", CharSet = CharSet.Ansi), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetName(IntPtr device, StringBuilder name, uint length);

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint celsius);

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr device, out ulong reasons);

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetClockInfo(IntPtr device, int clock, out uint mhz);

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliwatts);

            [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization utilization);

            [StructLayout(LayoutKind.Sequential)]
            private struct Utilization
            {
                public uint Graphics, Memory;
            }
        }

        // ---- Any graphics adapter: the Task Manager's temperature ----------------

        private sealed class AdapterTemperature : IDisposable
        {
            private const int AdapterPerfData = 62; // KMTQAITYPE_ADAPTERPERFDATA
            private readonly uint _adapter;

            public AdapterTemperature(long luid)
            {
                var open = new OpenAdapter { Luid = new Luid { Low = (uint)luid, High = (int)(luid >> 32) } };
                int status = D3DKMTOpenAdapterFromLuid(ref open);
                if (status != 0) throw new InvalidOperationException("D3DKMT 0x" + status.ToString("X8"));
                _adapter = open.Adapter;
            }

            public double? Read()
            {
                int size = Marshal.SizeOf(typeof(PerfData));
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(new PerfData(), buffer, false);
                    var query = new QueryAdapter { Adapter = _adapter, Type = AdapterPerfData, Data = buffer, Size = (uint)size };
                    if (D3DKMTQueryAdapterInfo(ref query) != 0) return null;
                    return Plausible(((PerfData)Marshal.PtrToStructure(buffer, typeof(PerfData))).Temperature / 10.0); // 0 = not reported
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }

            public void Dispose()
            {
                uint adapter = _adapter;
                D3DKMTCloseAdapter(ref adapter);
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct Luid
            {
                public uint Low;
                public int High;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct OpenAdapter
            {
                public Luid Luid;
                public uint Adapter;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct QueryAdapter
            {
                public uint Adapter;
                public int Type;
                public IntPtr Data;
                public uint Size;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct PerfData
            {
                public uint PhysicalAdapterIndex;
                public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOC, MemoryBandwidth, PcieBandwidth;
                public uint FanRpm, Power, Temperature;
                public byte PowerStateOverride;
            }

            [DllImport("gdi32.dll")]
            private static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapter data);

            [DllImport("gdi32.dll")]
            private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapter data);

            [DllImport("gdi32.dll")]
            private static extern int D3DKMTCloseAdapter(ref uint adapter);
        }
    }
}
