using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuickBenchmark.Bench;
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

        [Fact]
        public void The_suggested_limit_is_the_last_one_below_85_degrees()
        {
            var steps = new[] { 70.0, 80, 86, 92 }.Select((celsius, i) => new Step { Limit = 2000u + 200 * (uint)i, Result = Hot(celsius) }).ToList();
            Assert.Equal(2200u, Staircase.Suggested(steps));
            Assert.Null(Staircase.Suggested(steps.Take(2).ToList()));
        }

        private static HeatResult Hot(double celsius)
        {
            var result = new HeatResult();
            for (int i = 0; i < 6; i++) result.Samples.Add(new HeatSample { Sensors = new SensorReading { Cpu = celsius } });
            return result;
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
            var read = GameSession.Parse(GameSession.Compose(new[] { game })).Single();
            Assert.Equal(100, read.Fps.Value, 3);
            Assert.Equal(3, read.Minutes);
            Assert.Equal(3000u, read.CpuLimit);
            Assert.NotEmpty(read.Advice());
        }
    }
}
