using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        /// <summary>How many times that happened, and for how long in all. Zero for runs made with version 1.2.</summary>
        public int Episodes;
        public double LimitedSeconds;
        /// <summary>Speed lost between the first and the last pass of the same test: 0.1 = 10 % slower.</summary>
        public double? Slowdown;

        private bool _wasLimited, _inEpisode;

        /// <summary>Adds one reading. An episode starts at the second reading in a row, so that a stray one does not count.</summary>
        /// <param name="elapsed">Seconds since the previous reading.</param>
        public void Add(double? temperature, bool limited, double elapsed)
        {
            if (!MaxTemperature.HasValue || temperature > MaxTemperature) MaxTemperature = temperature ?? MaxTemperature;
            if (limited && _wasLimited)
            {
                if (!_inEpisode)
                {
                    _inEpisode = ThermalLimit = true;
                    Episodes++;
                }
                LimitedSeconds += elapsed;
            }
            if (!limited) _inEpisode = false;
            _wasLimited = limited;
        }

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
            ["Episodes"] = Episodes,
            ["LimitedSeconds"] = LimitedSeconds,
        };

        public static ThermalResult FromJson(Dictionary<string, object> o) => o == null ? null : new ThermalResult
        {
            MaxTemperature = o.GetDouble("MaxTemperature"),
            ThermalLimit = o.GetBool("ThermalLimit"),
            Slowdown = o.GetDouble("Slowdown"),
            Episodes = (int)(o.GetDouble("Episodes") ?? 0),
            LimitedSeconds = o.GetDouble("LimitedSeconds") ?? 0,
        };
    }

    /// <summary>
    /// Watches the temperatures twice a second during a run.
    /// </summary>
    internal sealed class ThermalMonitor : IDisposable
    {
        public const double HotCpu = 90, HotGpu = 83;
        /// <summary>Most laptop processors hold themselves back at 100 °C: this close to it, they are at their limit.</summary>
        public const double CpuLimit = 98;

        private readonly Sensors _sensors;
        private readonly Thread _thread;
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);
        private readonly object _gate = new object();
        private SensorReading _last;
        private readonly Stopwatch _sinceLast = Stopwatch.StartNew();

        public ThermalResult Cpu { get; } = new ThermalResult();
        public ThermalResult Gpu { get; } = new ThermalResult();

        public ThermalMonitor(Sensors sensors)
        {
            _sensors = sensors;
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
                double elapsed = _sinceLast.Elapsed.TotalSeconds;
                _sinceLast.Restart();
                Cpu.Add(r.Cpu, r.CpuThermalLimit || r.Cpu >= CpuLimit, elapsed);
                Gpu.Add(r.Gpu, r.GpuThermalLimit, elapsed);
            }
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
