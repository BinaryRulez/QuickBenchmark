using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.UI;
using Xunit;

namespace QuickBenchmark.Tests
{
    public class ThermalTests
    {
        [Theory]
        [InlineData(null, false, 0.02, "None")]
        [InlineData(95.0, false, 0.02, "None")]       // hot but as fast as at the start
        [InlineData(95.0, false, 0.12, "Thermal")]
        [InlineData(70.0, false, 0.12, "Slowdown")]   // slower but cool: probably a power limit
        [InlineData(null, false, 0.12, "Slowdown")]
        [InlineData(null, true, 0.0, "Thermal")]      // the driver says so
        [InlineData(95.0, false, null, "None")]
        public void Verdicts(double? max, bool limit, double? slowdown, string expected)
        {
            var r = new ThermalResult { MaxTemperature = max, ThermalLimit = limit, Slowdown = slowdown };
            Assert.Equal(expected, r.Verdict(90).ToString());
        }

        [Fact]
        public void SurvivesTheHistoryAndTheExport()
        {
            var r = new BenchmarkResult
            {
                DurationSeconds = 80,
                CpuThermal = new ThermalResult { MaxTemperature = 96.4, Slowdown = 0.2 },
                GpuThermal = new ThermalResult { Slowdown = 0.1 },
            };
            var saved = BenchmarkResult.FromJson(Json.ParseObject(Json.Serialize(r.ToJson())));
            string text = ResultText.Export(saved, new[] { saved }, Strings.En);
            Assert.Contains("CPU 96 °C, graphics not reported", text);
            Assert.Contains("Thermal throttling: CPU (20 % slower at the end)", text);
            Assert.Contains("Graphics 10 % slower", text);
        }

        [Fact]
        public void OldRunsSayNothingAboutTemperatures()
        {
            Assert.Null(ResultText.Throttling(new BenchmarkResult(), Strings.En, out bool warning));
            Assert.False(warning);
        }

        [Fact]
        public void CountsEpisodes()
        {
            var r = new ThermalResult();
            // One stray reading, then two episodes of 3 and 2 readings.
            foreach (char c in "0100111011000") r.Add(80, c == '1', 0.5);
            Assert.Equal(2, r.Episodes);
            Assert.Equal(1.5, r.LimitedSeconds, 3);

            var run = new BenchmarkResult { CpuThermal = r, GpuThermal = new ThermalResult { Slowdown = 0 } };
            Assert.StartsWith("Thermal throttling: CPU (2 times, 2 s in all). This lowers", ResultText.Throttling(run, Strings.En, out bool warning));
            Assert.True(warning);
        }

        [Fact]
        public void HistoryShowsProfileDurationAndThrottling()
        {
            var r = new BenchmarkResult
            {
                DurationSeconds = 65, Profile = PerformanceProfile.Eco, ProfileSource = ProfileSource.Windows,
                CpuThermal = new ThermalResult { ThermalLimit = true, Episodes = 2 },
                GpuThermal = new ThermalResult { ThermalLimit = true, Episodes = 1 },
            };
            Assert.Equal("3", ResultText.ThrottlingCount(r, Strings.En, out bool throttled));
            Assert.True(throttled);
            Assert.Equal("1 min 05 s", ResultText.ShortDuration(r));
            Assert.Equal("Eco ?", ResultText.HistoryProfile(r, Strings.En));

            r.CpuThermal = new ThermalResult();
            r.GpuThermal = new ThermalResult { MaxTemperature = 88, Slowdown = 0.2 };
            Assert.Equal("yes", ResultText.ThrottlingCount(r, Strings.En, out _));
            r.GpuThermal = new ThermalResult();
            Assert.Equal("0", ResultText.ThrottlingCount(r, Strings.En, out throttled));
            Assert.False(throttled);
            Assert.Equal("–", ResultText.ThrottlingCount(new BenchmarkResult(), Strings.En, out _));
        }

        [Fact]
        public void KeepsTheHighestTemperature()
        {
            var r = new ThermalResult();
            foreach (double? c in new double?[] { null, 60, 85, null, 70 }) r.Add(c, false, 0.5);
            Assert.Equal(85, r.MaxTemperature);
            Assert.Equal(0, r.Episodes);
        }
    }
}
