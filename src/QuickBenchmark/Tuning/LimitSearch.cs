using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using QuickBenchmark.Bench;

namespace QuickBenchmark.Tuning
{
    internal enum SearchOutcome
    {
        Running,
        /// <summary>The temperature stayed below the threshold at Limit.</summary>
        Found,
        /// <summary>Without any limit, the PC never got as hot as the threshold.</summary>
        NotNeeded,
        /// <summary>Still too hot at the lowest limit.</summary>
        TooHot,
        NoTemperature,
        /// <summary>The processor runs faster than the limit asks.</summary>
        Ignored,
    }

    /// <summary>
    /// Looks for the highest processor frequency that keeps a hot PC below a temperature. Processor and graphics card
    /// first run at full load without a limit, until the temperature stops rising. The limit then goes down by
    /// 0.1 GHz at a time, still at full load, until the temperature has stayed below the threshold for 5 seconds.
    /// This class only decides, one reading per second; RunAsync does the work.
    /// </summary>
    internal sealed class LimitSearch
    {
        public const uint StepMhz = 100;
        public const int MinThreshold = 60, MaxThreshold = 100, DefaultThreshold = 85;
        /// <summary>Readings in a row below the threshold that end the search.</summary>
        public const int StableReadings = 5;
        private const int MinHeating = 30, MaxHeating = 90;
        /// <summary>A limit is kept this long, and longer as long as the temperature is still falling.</summary>
        private const int MinHold = 5, MaxHold = 15;
        private const int MissingReadings = 10;

        private readonly double _threshold;
        private readonly int _baseMhz;
        private readonly List<HeatSample> _step = new List<HeatSample>();
        private readonly List<Step> _steps = new List<Step>();
        private int _below, _missing, _ignored;
        private double? _start;

        public LimitSearch(double threshold, int baseMhz)
        {
            _threshold = threshold;
            _baseMhz = baseMhz > 0 ? baseMhz : 2400;
        }

        /// <summary>The limit to apply now; 0 = none.</summary>
        public uint Limit { get; private set; }
        public SearchOutcome Outcome { get; private set; }
        /// <summary>Share of the way done, between 0 and 1.</summary>
        public double Progress { get; private set; }
        /// <summary>The limits already tried, in order, starting with the heating without a limit.</summary>
        public IReadOnlyList<Step> Steps => _steps;

        /// <summary>The limits a user can choose, every 0.1 GHz.</summary>
        public static List<uint> Limits(int baseMhz)
        {
            var limits = new List<uint>();
            double known = baseMhz > 0 ? baseMhz : 2400;
            for (uint mhz = Lowest(baseMhz); mhz <= 1.7 * known; mhz += StepMhz) limits.Add(mhz);
            return limits;
        }

        private static uint Lowest(int baseMhz) => Math.Max(800, Round(0.4 * (baseMhz > 0 ? baseMhz : 2400)));

        private static uint Round(double mhz) => (uint)(mhz / StepMhz) * StepMhz;

        /// <summary>Takes the reading of the last second into account. Limit and Outcome tell what to do next.</summary>
        public void Add(HeatSample sample)
        {
            if (Outcome != SearchOutcome.Running) return;
            _step.Add(sample);
            double? celsius = sample.Sensors.Cpu;
            if (!celsius.HasValue)
            {
                _below = 0;
                if (++_missing >= MissingReadings) End(SearchOutcome.NoTemperature);
                return;
            }
            _missing = 0;
            _below = celsius < _threshold ? _below + 1 : 0;
            if (Limit == 0) Heat();
            else Descend(celsius.Value);
        }

        private void Heat()
        {
            Progress = 0.3 * Math.Min(1, _step.Count / (double)MinHeating);
            if (_step.Count < MinHeating) return;
            bool steady = Math.Abs(Mean(0, 10) - Mean(10, 10)) < 1;
            if (!steady && _step.Count < MaxHeating) return;
            if (_below >= StableReadings)
            {
                End(SearchOutcome.NotNeeded);
                return;
            }
            _start = Mean(0, 5);
            // Limits above the frequency that heat already imposes would change nothing.
            double mhz = Last(5).Average(s => s.CpuMhz) ?? 1.7 * _baseMhz;
            Next(Math.Max(Lowest(_baseMhz), Round(mhz)));
        }

        private void Descend(double celsius)
        {
            double way = _start > _threshold ? (_start.Value - celsius) / (_start.Value - _threshold) : 1;
            Progress = Math.Max(Progress, 0.3 + 0.65 * Math.Max(0, Math.Min(1, way)));
            if (_below >= StableReadings)
            {
                End(SearchOutcome.Found);
                return;
            }
            if (_below > 0 || _step.Count < MinHold) return;
            bool falling = Mean(3, 2) - Mean(0, 2) >= 1;
            if (falling && _step.Count < MaxHold) return;
            _ignored = Last(3).Average(s => s.CpuMhz) > 1.15 * Limit ? _ignored + 1 : 0;
            if (_ignored >= 3) End(SearchOutcome.Ignored);
            else if (Limit <= Lowest(_baseMhz)) End(SearchOutcome.TooHot);
            else Next(Limit - StepMhz);
        }

        private void Next(uint limit)
        {
            Close();
            Limit = limit;
            _below = 0;
        }

        private void End(SearchOutcome outcome)
        {
            Close();
            Outcome = outcome;
            Progress = 1;
        }

        private void Close()
        {
            _steps.Add(new Step
            {
                Limit = Limit,
                Mhz = Last(5).Average(s => s.CpuMhz),
                Temperature = Last(5).Average(s => s.Sensors.Cpu),
                Throttled = Last(5).Count(IsThrottled) >= 2,
                Seconds = _step.Count,
            });
            _step.Clear();
        }

        public static bool IsThrottled(HeatSample s) => s.Sensors.CpuThermalLimit || s.Sensors.Cpu >= ThermalMonitor.CpuLimit;

        private IEnumerable<HeatSample> Last(int count) => _step.Skip(_step.Count - count);

        /// <summary>Mean temperature of some readings, skipping the latest ones; 0 when none has a value.</summary>
        private double Mean(int skip, int count) =>
            _step.Skip(_step.Count - skip - count).Take(count).Average(s => s.Sensors.Cpu) ?? 0;

        /// <summary>The settings from before the search are back when it ends, whatever the outcome.</summary>
        public static async Task<LimitSearch> RunAsync(PowerTuner tuner, double threshold, ElevatedSensors elevated, Action<LimitSearch, HeatSample> progress,
            Action waiting, CancellationToken cancel)
        {
            await WindowsMaintenance.WaitAsync(waiting, cancel).ConfigureAwait(true);
            var search = new LimitSearch(threshold, HardwareInfo.BaseMhz);
            var original = tuner.Original;
            tuner.BeginTrials();
            try
            {
                tuner.Apply(original.With(min: 5, mhz: 0));
                await HeatTest.HoldAsync(HeatPhase.Full, elevated, sample =>
                {
                    uint before = search.Limit;
                    search.Add(sample);
                    progress?.Invoke(search, sample);
                    if (search.Outcome != SearchOutcome.Running) return false;
                    if (search.Limit != before) tuner.Apply(original.With(min: 5, mhz: search.Limit));
                    return true;
                }, cancel).ConfigureAwait(true);
            }
            finally { tuner.EndTrials(); }
            return search;
        }
    }
}
