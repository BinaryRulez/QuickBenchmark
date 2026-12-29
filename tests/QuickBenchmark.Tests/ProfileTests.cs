using System;
using System.Linq;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.UI;
using Xunit;

namespace QuickBenchmark.Tests
{
    public class ProfileTests
    {
        private static BenchmarkResult Run(string profile, double speed = 1)
        {
            var r = new BenchmarkResult { Cpu = "CPU", Gpu = "GPU", IsLaptop = true };
            if (profile != null) r.Profile = (PerformanceProfile)Enum.Parse(typeof(PerformanceProfile), profile);
            foreach (var c in Scoring.MetricsOf)
            {
                var category = new CategoryResult { Category = c.Key };
                foreach (var m in c.Value) category.Metrics[m] = m == Metric.MemoryLatency ? Scoring.Reference[m] / speed : Scoring.Reference[m] * speed;
                r.Categories.Add(category);
            }
            return r;
        }

        [Theory]
        [InlineData(1, "Eco")]
        [InlineData(2, "Standard")]
        [InlineData(3, "Full")]
        [InlineData(224, "Full")]
        [InlineData(255, "Custom")]
        [InlineData(0, null)]
        public void Lenovo(int mode, string expected) => Assert.Equal(expected, LenovoFirmware.FromMode(mode)?.ToString());

        [Theory]
        [InlineData("Full;83.5", "Full", 83.5)]
        [InlineData("Eco;", "Eco", null)]
        [InlineData(";70", null, 70.0)]
        [InlineData("99;-300", null, null)]
        [InlineData("", null, null)]
        public void ReadsTheElevatedProcess(string line, string profile, double? cpu)
        {
            ElevatedSensors.Parse(line, out var p, out var c);
            Assert.Equal(profile, p?.ToString());
            Assert.Equal(cpu, c);
            ElevatedSensors.Parse(ElevatedSensors.Compose(p, c), out var again, out _);
            Assert.Equal(p, again);
        }

        [Theory]
        [InlineData(0x10000u, false, "Standard")]
        [InlineData(0x10001u, false, "Full")]
        [InlineData(0x10002u, false, "Eco")]
        [InlineData(0x10004u, false, "Custom")]
        [InlineData(0x10001u, true, "Eco")]
        [InlineData(0x10002u, true, "Full")]
        [InlineData(0u, false, null)] // not supported by this laptop
        public void Asus(uint status, bool fanProfile, string expected) => Assert.Equal(expected, ProfileReader.FromAsus(status, fanProfile)?.ToString());

        [Theory]
        [InlineData("381b4222-f694-41f0-9685-ff5bb260df2e", "00000000-0000-0000-0000-000000000000", "Standard")]
        [InlineData("381b4222-f694-41f0-9685-ff5bb260df2e", "961cc777-2547-4f9d-8174-7d86181b8a7a", "Eco")]
        [InlineData("381b4222-f694-41f0-9685-ff5bb260df2e", "ded574b5-45a0-4f42-8737-46345c09c238", "Full")]
        [InlineData("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "00000000-0000-0000-0000-000000000000", "Full")]
        public void WindowsMode(string plan, string mode, string expected) =>
            Assert.Equal(expected, ProfileReader.FromWindows(new Guid(plan), new Guid(mode)).ToString());

        [Theory]
        [InlineData("Eco", 2)]
        [InlineData("Standard", 1)]
        [InlineData("Full", 0)]
        [InlineData("Custom", 0)]
        [InlineData(null, 0)]
        public void OnlyFasterProfilesAreEstimated(string profile, int expected)
        {
            var r = Run(profile);
            Assert.Equal(expected, ProfileGain.Estimate(r, new[] { r }).Count);
        }

        [Fact]
        public void GameEstimatesFollowTheProfile()
        {
            var standard = Run("Standard");
            int Fps(ProfileGain change) => GameEstimator.Estimate(GameEstimator.Games[6], standard, Resolution.Qhd, Quality.Maximum, change).Value;
            var alone = new[] { standard };
            int eco = Fps(ProfileGain.To(PerformanceProfile.Eco, standard, alone)), full = Fps(ProfileGain.To(PerformanceProfile.Full, standard, alone));
            Assert.True(eco < Fps(null) && Fps(null) <= full, eco + " " + Fps(null) + " " + full);

            // A real run in the other profile replaces the estimate.
            var measured = ProfileGain.To(PerformanceProfile.Full, standard, new[] { standard, Run("Full", 2) });
            Assert.Equal(GameEstimator.Estimate(GameEstimator.Games[6], Run("Full", 2), Resolution.Qhd, Quality.Maximum), Fps(measured));
            Assert.Null(ProfileGain.To(PerformanceProfile.Standard, standard, alone));
            Assert.Null(ProfileGain.To(PerformanceProfile.Full, Run("Custom"), alone));
        }

        [Fact]
        public void NothingOnBatteryOrOnADesktop()
        {
            var battery = Run("Standard");
            battery.OnBattery = true;
            var desktop = Run("Standard");
            desktop.IsLaptop = false;
            Assert.Empty(ProfileGain.Estimate(battery, new BenchmarkResult[0]));
            Assert.Empty(ProfileGain.Estimate(desktop, new BenchmarkResult[0]));
        }

        [Fact]
        public void IntegratedGraphicsOnlyUseRunsOfThisPc()
        {
            var r = Run("Standard");
            r.IntegratedGpu = true;
            Assert.Empty(ProfileGain.Estimate(r, new[] { r }));
            Assert.Single(ProfileGain.Estimate(r, new[] { r, Run("Full", 1.2) }));
            Assert.Contains("GPU (integrated)", ResultText.Hardware(r, Strings.En));
        }

        [Fact]
        public void PrefersARunOfThisPc()
        {
            var r = Run("Standard");
            var gain = ProfileGain.Estimate(r, new[] { r, Run("Full", 1.2) }).Single();
            Assert.True(gain.Measured);
            Assert.Equal(0.2, gain.Gpu, 2);

            // Before 1.5 the graphics card was tested in another way.
            var newer = Run("Standard");
            var older = Run("Full", 1.2);
            newer.AppVersion = "1.5.1";
            older.AppVersion = "1.4.0";
            Assert.False(ProfileGain.Estimate(newer, new[] { newer, older }).Single().Measured);
            older.AppVersion = "1.5.0";
            Assert.True(ProfileGain.Estimate(newer, new[] { newer, older }).Single().Measured);

            var otherPc = Run("Full", 1.2);
            otherPc.Gpu = "Other";
            Assert.False(ProfileGain.Estimate(r, new[] { r, otherPc }).Single().Measured);
        }

        [Fact]
        public void SurvivesTheHistoryAndTheExport()
        {
            var r = Run("Standard");
            r.ProfileSource = ProfileSource.User;
            var saved = BenchmarkResult.FromJson(Json.ParseObject(Json.Serialize(r.ToJson())));
            string text = ResultText.Export(saved, new[] { saved }, Strings.En);
            Assert.Contains("Profile: Standard (set by you)", text);
            Assert.Contains("Full power: CPU ≈ +8 % (0 % to +15 %), graphics ≈ +15 % (0 % to +55 %)", text);

            saved.Profile = PerformanceProfile.Custom;
            Assert.Contains("no estimate possible", ResultText.Export(saved, new[] { saved }, Strings.En));
        }
    }
}
