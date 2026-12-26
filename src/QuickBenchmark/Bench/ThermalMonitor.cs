using System;
using System.Collections.Generic;
using System.Threading;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    internal enum Throttling
    {
        /// <summary>No slowdown seen.</summary>
        None,
        /// <summary>The same test got slower along the run, but nothing proves that heat is the cause (it can be a power limit).</summary>
        Slowdown,
        /// <summary>Slowed down by heat.</summary>
        Thermal,
    }

    /// <summary>What happened to one component during a run.</summary>
    internal sealed class ThermalResult
    {
        /// <summary>Slower than this at the end of a test than at its start counts as a slowdown.</summary>
        public const double SlowdownThreshold = 0.07;

        /// <summary>Highest temperature in degrees Celsius; null when the PC does not report it.</summary>
        public double? MaxTemperature;
        /// <summary>Windows or the graphics driver reported a thermal limit.</summary>
        public bool ThermalLimit;
        /// <summary>Speed lost between the first and the last pass of the same test: 0.1 = 10 % slower.</summary>
        public double? Slowdown;

        /// <param name="hot">Temperature from which a slowdown is put down to heat.</param>
        public Throttling Verdict(double hot) =>
            ThermalLimit ? Throttling.Thermal
            : !(Slowdown >= SlowdownThreshold) ? Throttling.None
            : MaxTemperature >= hot ? Throttling.Thermal : Throttling.Slowdown;

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["MaxTemperature"] = MaxTemperature,
            ["ThermalLimit"] = ThermalLimit,
            ["Slowdown"] = Slowdown,
        };

        public static ThermalResult FromJson(Dictionary<string, object> o) => o == null ? null : new ThermalResult
        {
            MaxTemperature = o.GetDouble("MaxTemperature"),
            ThermalLimit = o.GetBool("ThermalLimit"),
            Slowdown = o.GetDouble("Slowdown"),
        };
    }

    /// <summary>
    /// Watches the temperatures twice a second during a run and, when asked to limit throttling,
    /// lets the PC cool down before each demanding test.
    /// </summary>
    internal sealed class ThermalMonitor : IDisposable
    {
        public const double HotCpu = 90, HotGpu = 83;
        private const double LongestPause = 20, BlindPause = 8;

        private readonly Sensors _sensors;
        private readonly bool _coolDown;
        private readonly Thread _thread;
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);
        private readonly object _gate = new object();
        private SensorReading _last;
        private double? _firstCpu, _firstGpu;
        private int _cpuLimits, _gpuLimits;

        public ThermalResult Cpu { get; } = new ThermalResult();
        public ThermalResult Gpu { get; } = new ThermalResult();

        public ThermalMonitor(Sensors sensors, bool coolDown)
        {
            _sensors = sensors;
            _coolDown = coolDown;
            Sample();
            _thread = new Thread(() => { while (!_stop.WaitOne(500)) Sample(); }) { IsBackground = true, Name = "Sensors" };
            _thread.Start();
        }

        public SensorReading Last { get { lock (_gate) return _last; } }

        private void Sample()
        {
            SensorReading r;
            try { r = _sensors.Read(); }
            catch (Exception ex)
            {
                Log.Error("Sensors", ex);
                return;
            }
            lock (_gate)
            {
                _last = r;
                _firstCpu = _firstCpu ?? r.Cpu;
                _firstGpu = _firstGpu ?? r.Gpu;
                Cpu.MaxTemperature = Max(Cpu.MaxTemperature, r.Cpu);
                Gpu.MaxTemperature = Max(Gpu.MaxTemperature, r.Gpu);
                // Twice, so that one stray reading does not count.
                if (r.CpuThermalLimit && ++_cpuLimits >= 2) Cpu.ThermalLimit = true;
                if (r.GpuThermalLimit && ++_gpuLimits >= 2) Gpu.ThermalLimit = true;
            }
        }

        private static double? Max(double? a, double? b) => !a.HasValue || b > a ? b : a;

        /// <summary>
        /// Waits until both components are nearly as cool as at the start (20 seconds at most), or 8 seconds
        /// when no temperature can be read. Does nothing unless the user chose to limit throttling.
        /// </summary>
        public void CoolDown(Action<bool> cooling, CancellationToken cancel)
        {
            if (!_coolDown) return;
            cooling(true);
            var start = DateTime.UtcNow;
            while (true)
            {
                if (cancel.WaitHandle.WaitOne(500)) cancel.ThrowIfCancellationRequested();
                double waited = (DateTime.UtcNow - start).TotalSeconds;
                bool done;
                lock (_gate) done = IsCool(waited, _last, _firstCpu, _firstGpu);
                if (done) break;
            }
            cooling(false);
        }

        internal static bool IsCool(double waited, SensorReading now, double? firstCpu, double? firstGpu)
        {
            if (waited >= LongestPause) return true;
            if (!now.Cpu.HasValue && !now.Gpu.HasValue) return waited >= BlindPause;
            // One unknown temperature: also give that component the fixed pause.
            if ((!now.Cpu.HasValue || !now.Gpu.HasValue) && waited < BlindPause) return false;
            return waited >= 2
                && !(now.Cpu > Math.Max(55, firstCpu.GetValueOrDefault() + 8))
                && !(now.Gpu > Math.Max(50, firstGpu.GetValueOrDefault() + 8));
        }

        public void Dispose()
        {
            _stop.Set();
            _thread.Join();
            _sensors.Dispose();
            _stop.Dispose();
        }
    }
}
