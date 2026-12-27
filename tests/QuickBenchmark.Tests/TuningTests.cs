using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Games;
using QuickBenchmark.Tuning;
using Xunit;

namespace QuickBenchmark.Tests
{
    public class TuningTests : IDisposable
    {
        private sealed class FakePlan : IPowerPlan
        {
            public readonly Dictionary<Guid, PowerSettings> Plans = new Dictionary<Guid, PowerSettings>();
            public Guid Active { get; set; }
            public PowerSettings Read(Guid plan) => Plans[plan];
            public void Write(Guid plan, PowerSettings settings) => Plans[plan] = settings;
        }

        private static readonly Guid First = Guid.NewGuid(), Second = Guid.NewGuid();
        private readonly string _dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        private readonly FakePlan _plan = new FakePlan { Active = First };
        private readonly PowerSettings _original = new PowerSettings { MinState = 10, MaxState = 100, Boost = 2, Preference = 33 };

        public TuningTests()
        {
            _plan.Plans[First] = _original;
            _plan.Plans[Second] = _original.With(min: 20);
        }

        public void Dispose()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        /// <summary>A new one each time, as after a restart of the app.</summary>
        private PowerTuner Tuner => new PowerTuner(_plan, Path.Combine(_dir, "backup.json"));

        [Fact]
        public void The_original_settings_survive_several_changes_and_a_restart()
        {
            Tuner.Apply(_original.With(mhz: 3000));
            Tuner.Apply(_original.With(mhz: 2000));
            Assert.Equal(2000u, _plan.Plans[First].MaxMhz);
            Assert.Equal(_original, Tuner.Original);
            Tuner.Restore();
            Assert.Equal(_original, _plan.Plans[First]);
            Assert.False(Tuner.HasBackup);
        }

        [Fact]
        public void An_interrupted_trial_puts_the_earlier_settings_back()
        {
            Tuner.Apply(_original.With(mhz: 3000));
            Tuner.BeginTrials();
            Tuner.Apply(_original.With(boost: 0));
            Assert.True(Tuner.EndTrials());
            Assert.Equal(_original.With(mhz: 3000), _plan.Plans[First]);
            Assert.Equal(_original, Tuner.Original);
            Assert.False(Tuner.EndTrials());
        }

        [Fact]
        public void Another_power_plan_gives_the_first_one_its_settings_back()
        {
            Tuner.Apply(_original.With(mhz: 3000));
            _plan.Active = Second;
            Tuner.Apply(_plan.Plans[Second].With(mhz: 2000));
            Assert.Equal(_original, _plan.Plans[First]);
            Tuner.Restore();
            Assert.Equal(_original.With(min: 20), _plan.Plans[Second]);
        }

        /// <summary>A PC whose processor settles at a temperature that depends on its frequency, with some inertia.</summary>
        private static LimitSearch Simulate(double threshold, double degreesPerGhz, double ambient, Func<uint, double> frequency = null, bool sensor = true)
        {
            var search = new LimitSearch(threshold, 3600);
            double celsius = 50;
            for (int second = 1; second < 1000 && search.Outcome == SearchOutcome.Running; second++)
            {
                double mhz = frequency?.Invoke(search.Limit) ?? (search.Limit == 0 ? 4850 : Math.Min(4850, search.Limit));
                celsius += (Math.Min(100, ambient + degreesPerGhz * mhz / 1000) - celsius) * 0.4;
                search.Add(new HeatSample { Seconds = second, CpuMhz = mhz, Sensors = new SensorReading { Cpu = sensor ? celsius : (double?)null } });
            }
            return search;
        }

        [Theory]
        [InlineData(95)]
        [InlineData(85)]
        [InlineData(84)]
        [InlineData(75)]
        public void The_search_finds_the_highest_frequency_below_the_threshold(double threshold)
        {
            // 40 °C + 13 °C per GHz.
            var search = Simulate(threshold, 13, 40);
            Assert.Equal(SearchOutcome.Found, search.Outcome);
            double exact = (threshold - 40) / 13 * 1000;
            Assert.InRange(search.Limit, exact - 200, exact + 1);
            Assert.InRange(search.Steps.Sum(s => s.Seconds), 30, 300);
        }

        [Fact]
        public void The_search_heats_without_a_limit_then_goes_down_by_100_MHz()
        {
            var search = Simulate(85, 13, 40);
            Assert.Equal(0u, search.Steps[0].Limit);
            Assert.True(search.Steps[0].Throttled);
            Assert.True(search.Steps[0].Seconds >= 30);
            Assert.Equal(4800u, search.Steps[1].Limit);
            for (int i = 2; i < search.Steps.Count; i++) Assert.Equal(100u, search.Steps[i - 1].Limit - search.Steps[i].Limit);
            Assert.False(search.Steps.Last().Throttled);
        }

        [Fact]
        public void The_search_says_why_there_is_no_limit()
        {
            Assert.Equal(SearchOutcome.NotNeeded, Simulate(85, 5, 40).Outcome);
            Assert.Equal(SearchOutcome.TooHot, Simulate(60, 5, 70).Outcome);
            Assert.Equal(SearchOutcome.NoTemperature, Simulate(85, 13, 40, sensor: false).Outcome);
            Assert.Equal(SearchOutcome.Ignored, Simulate(85, 13, 40, limit => 4850).Outcome);
        }

        [Fact]
        public void Limits_go_by_100_MHz()
        {
            var limits = LimitSearch.Limits(3600);
            Assert.Contains(3400u, limits);
            Assert.All(limits.Zip(limits.Skip(1), (a, b) => b - a), step => Assert.Equal(100u, step));
        }

        [Fact]
        public void Tests_remember_the_profile_and_the_limit()
        {
            string path = Path.Combine(_dir, "tests.json");
            new TestLog(path).Add(new TestRecord
            {
                Date = new DateTime(2026, 12, 27, 20, 0, 0), Profile = PerformanceProfile.Full, ProfileSource = ProfileSource.Manufacturer, CpuLimit = 3400,
                Threshold = 83, Outcome = SearchOutcome.Found, Found = 3900, MaxCpu = 100, Steps = { new Step { Limit = 3900, Mhz = 3890, Temperature = 82.4 } },
            });
            var read = new TestLog(path).Tests.Single();
            Assert.Equal(PerformanceProfile.Full, read.Profile);
            Assert.Equal(ProfileSource.Manufacturer, read.ProfileSource);
            Assert.Equal(3400u, read.CpuLimit);
            Assert.Equal(SearchOutcome.Found, read.Outcome);
            Assert.Equal(3900u, read.Found);
            Assert.Equal(83, read.Threshold);
            Assert.Null(read.MaxGpu);
            Assert.Equal(82.4, read.Steps.Single().Temperature);
        }

        [Fact]
        public void A_run_remembers_the_limit_and_is_only_compared_with_the_same_one()
        {
            var limited = BenchmarkResult.FromJson(Json.ParseObject(Json.Serialize(new BenchmarkResult { AppVersion = "2.2.0", CpuLimit = 3400 }.ToJson())));
            Assert.Equal(3400u, limited.CpuLimit);
            var free = new BenchmarkResult { AppVersion = "2.2.0", CpuLimit = 0 };
            Assert.False(limited.IsComparableTo(free));
            Assert.True(free.IsComparableTo(new BenchmarkResult { AppVersion = "2.1.0" })); // made before the limit was recorded
        }

        [Fact]
        public void Elevated_values_travel_through_the_pipe_format()
        {
            string line = ElevatedSensors.Compose(null, 71.5, 3200, 2900) + ElevatedSensors.ComposeFrames(new[] { 16.67, 8.3 }) + ";1234";
            ElevatedSensors.Parse(line, out var profile, out var cpu, out var cpuFan, out var gpuFan);
            Assert.Null(profile);
            Assert.Equal(71.5, cpu);
            Assert.Equal(3200, cpuFan);
            Assert.Equal(2900, gpuFan);
            Assert.Equal(new[] { 16.67, 8.3 }, ElevatedSensors.ParseFrames(line));
            Assert.Equal(1234, ElevatedSensors.ParseGame(line));
        }

        [Fact]
        public void A_recorded_game_survives_saving()
        {
            var samples = Enumerable.Range(0, 180).Select(i => new HeatSample { Seconds = i, OnScreen = true, FrameTimes = Enumerable.Repeat(10.0, 100).ToList() });
            var game = GameSession.From(samples, 3000, null, new DateTime(2026, 12, 27, 18, 0, 0));
            game.Profile = PerformanceProfile.Eco;
            var read = GameSession.Parse(GameSession.Compose(new[] { game })).Single();
            Assert.Equal(100, read.Fps.Value, 3);
            Assert.Equal(3, read.Minutes);
            Assert.Equal(3000u, read.CpuLimit);
            Assert.Equal(PerformanceProfile.Eco, read.Profile);
            Assert.NotEmpty(read.Advice());
        }
    }
}
