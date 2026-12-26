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
                LimitedThrottling = true,
                CpuThermal = new ThermalResult { MaxTemperature = 96.4, Slowdown = 0.2 },
                GpuThermal = new ThermalResult { Slowdown = 0.1 },
            };
            var saved = BenchmarkResult.FromJson(Json.ParseObject(Json.Serialize(r.ToJson())));
            string text = ResultText.Export(saved, new[] { saved }, Strings.En);
            Assert.Contains("CPU 96 °C, graphics not reported", text);
            Assert.Contains("Thermal throttling: CPU", text);
            Assert.Contains("Graphics 10 % slower", text);
            Assert.Contains("1 min 20 s, with cooling pauses", text);
        }

        [Fact]
        public void OldRunsSayNothingAboutTemperatures()
        {
            Assert.Null(ResultText.Throttling(new BenchmarkResult(), Strings.En, out bool warning));
            Assert.False(warning);
        }

        [Fact]
        public void PausesUntilCool()
        {
            var hot = new SensorReading { Cpu = 85, Gpu = 45 };
            var cool = new SensorReading { Cpu = 50, Gpu = 45 };
            Assert.False(ThermalMonitor.IsCool(5, hot, 45, 40));
            Assert.True(ThermalMonitor.IsCool(5, cool, 45, 40));
            Assert.False(ThermalMonitor.IsCool(1, cool, 45, 40));  // at least 2 seconds
            Assert.True(ThermalMonitor.IsCool(20, hot, 45, 40));   // never forever
            Assert.False(ThermalMonitor.IsCool(5, default(SensorReading), null, null));
            Assert.True(ThermalMonitor.IsCool(8, default(SensorReading), null, null));
        }
    }
}
