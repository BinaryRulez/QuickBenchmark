using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Setup;
using Xunit;

namespace QuickBenchmark.Tests
{
    public class HallOfFameTests
    {
        private static BenchmarkResult Make()
        {
            var r = new BenchmarkResult
            {
                AppVersion = "1.6.0", Cpu = "Test CPU", Gpu = "Test GPU", Threads = 12, RamGb = 32, Windows = "Windows 11 Pro", OtherGpus = "Other GPU",
                IsLaptop = true, Profile = PerformanceProfile.Full, ProfileSource = ProfileSource.Manufacturer,
                CpuThermal = new ThermalResult { MaxTemperature = 95, Episodes = 2 }, GpuThermal = new ThermalResult { Episodes = 1 },
            };
            foreach (Category c in Enum.GetValues(typeof(Category)))
            {
                var category = new CategoryResult { Category = c };
                foreach (var m in Scoring.MetricsOf[c]) category.Metrics[m] = Scoring.Reference[m];
                r.Categories.Add(category);
            }
            return r;
        }

        [Fact]
        public void OnlyCompleteAndComparableRunsCanBeSent()
        {
            Assert.True(HallOfFame.CanSend(Make()));
            var old = Make();
            old.AppVersion = "1.4.0";
            Assert.False(HallOfFame.CanSend(old));
            var software = Make();
            software.SoftwareGpu = true;
            Assert.False(HallOfFame.CanSend(software));
            var failed = Make();
            failed[Category.Disk].Error = "full";
            Assert.False(HallOfFame.CanSend(failed));
        }

        [Fact]
        public void OnlyTheAnnouncedFieldsAreSent()
        {
            var o = HallOfFame.Payload(Make(), "Ada", HallOfFame.NewKey());
            Assert.Equal(new[] { "battery", "cpu", "cpuTemperature", "gpu", "gpuTemperature", "integrated", "key", "laptop", "metrics", "model", "nickname",
                "profile", "ram", "threads", "throttling", "version" }, o.Keys.OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal("Full", o["profile"]);
            Assert.Equal(3, o["throttling"]);
            Assert.Equal(16, o.GetObject("metrics").Count);
        }

        [Fact]
        public void AProfileGuessedFromWindowsIsNotSent()
        {
            var r = Make();
            r.ProfileSource = ProfileSource.Windows;
            Assert.Null(HallOfFame.Payload(r, null, HallOfFame.NewKey())["profile"]);
        }

        [Fact]
        public void KeysAreRandom()
        {
            Assert.Matches("^[0-9a-f]{32}$", HallOfFame.NewKey());
            Assert.NotEqual(HallOfFame.NewKey(), HallOfFame.NewKey());
        }

        [Fact]
        public void TheNumberOfASentRunIsKept()
        {
            var r = Make();
            Assert.Null(BenchmarkResult.FromJson(Json.ParseObject(Json.Serialize(r.ToJson()))).HallOfFameId);
            r.HallOfFameId = 42;
            Assert.Equal(42, BenchmarkResult.FromJson(Json.ParseObject(Json.Serialize(r.ToJson()))).HallOfFameId);
        }

        /// <summary>The web page computes the same scores as the app.</summary>
        [Fact]
        public void TheServerUsesTheSameScale()
        {
            var folder = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (!File.Exists(Path.Combine(folder.FullName, "QuickBenchmark.sln"))) folder = folder.Parent;
            string code = File.ReadAllText(Path.Combine(folder.FullName, "server", "public", "scoring.js"));
            double Number(string pattern) => double.Parse(Regex.Match(code, pattern).Groups[1].Value, CultureInfo.InvariantCulture);
            foreach (var m in Scoring.Reference) Assert.Equal(m.Value, Number(@"\b" + m.Key + @": ([\d.]+),"));
            foreach (var w in Scoring.Weight)
            {
                Assert.Equal(w.Value, Number(@"\b" + w.Key + @": \{ weight: ([\d.]+),"));
                Assert.Contains("metrics: [" + string.Join(", ", Scoring.MetricsOf[w.Key].Select(m => "'" + m + "'")) + "]", code);
            }
        }
    }
}
