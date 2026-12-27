using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;

namespace QuickBenchmark.UI
{
    /// <summary>Text versions of a result: window lines and the clipboard export.</summary>
    internal static class ResultText
    {
        public static string Hardware(BenchmarkResult r, Strings t) => t.Format(t.HardwareFormat, r.Cpu, r.Threads,
            r.IntegratedGpu ? t.Format(t.IntegratedGpuFormat, r.Gpu) : r.Gpu ?? "?", r.RamGb);

        public static string TestButton(GpuAdapter gpu, Strings t) => gpu.Integrated ? t.TestIntegrated : t.Format(t.TestOtherGpuFormat, gpu.Name);

        public static string Details(CategoryResult c, Strings t) => c.Error != null
            ? t.Format(t.NotMeasuredFormat, c.Error)
            : string.Join("  ·  ", Scoring.MetricsOf[c.Category].Where(c.Metrics.ContainsKey).Select(m => t.FormatMetric(m, c.Metrics[m])));

        public static string Score(int? score, Strings t) => score.HasValue ? score.Value.ToString("N0", t.Culture) : "–";

        /// <summary>"1 min 05 s"; null for old runs without a duration.</summary>
        public static string ShortDuration(BenchmarkResult r)
        {
            if (!r.DurationSeconds.HasValue) return null;
            int s = (int)Math.Round(r.DurationSeconds.Value);
            return s < 60 ? s + " s" : s / 60 + " min " + (s % 60).ToString("00") + " s";
        }

        /// <summary>The profile in a history row, then the processor limit if there was one; "?" marks one that is only guessed from Windows.</summary>
        public static string HistoryProfile(BenchmarkResult r, Strings t) =>
            (!r.Profile.HasValue ? "–" : t.Profiles[r.Profile.Value] + (r.ProfileSource == ProfileSource.Windows ? " ?" : ""))
            + (r.CpuLimit > 0 ? " · " + Ghz(r.CpuLimit.Value, t) : "");

        private static string Ghz(uint mhz, Strings t) => (mhz / 1000.0).ToString("0.0#", t.Culture) + " GHz";

        /// <summary>"Processor limited to 3.4 GHz"; null without a limit.</summary>
        public static string CpuLimit(BenchmarkResult r, Strings t) => r.CpuLimit > 0 ? t.Format(t.CpuLimitFormat, Ghz(r.CpuLimit.Value, t)) : null;

        /// <summary>
        /// How many times heat slowed the processor or the graphics card. "Yes" when it did but could not be counted;
        /// a dash for runs made before version 1.2.
        /// </summary>
        public static string ThrottlingCount(BenchmarkResult r, Strings t, out bool throttled)
        {
            throttled = false;
            if (r.CpuThermal == null || r.GpuThermal == null) return "–";
            int count = r.CpuThermal.Episodes + r.GpuThermal.Episodes;
            throttled = count > 0 || r.CpuThermal.Verdict(ThermalMonitor.HotCpu) == Bench.Throttling.Thermal
                || r.GpuThermal.Verdict(ThermalMonitor.HotGpu) == Bench.Throttling.Thermal;
            return throttled && count == 0 ? t.Yes : count.ToString(t.Culture);
        }

        /// <summary>"Test duration: 42 s"; null for old runs without a duration.</summary>
        public static string Duration(BenchmarkResult r, Strings t) =>
            r.DurationSeconds.HasValue ? t.Format(t.DurationFormat, ShortDuration(r)) : null;

        /// <summary>"Profile: Standard (from Windows, please check)".</summary>
        public static string Profile(BenchmarkResult r, Strings t)
        {
            string name = r.Profile.HasValue ? t.Profiles[r.Profile.Value] : t.ProfileUnknown;
            if (r.Profile.HasValue && r.ProfileSource != ProfileSource.Manufacturer)
                name += " (" + (r.ProfileSource == ProfileSource.User ? t.ProfileByUser : t.ProfileFromWindows) + ")";
            return t.Format(t.ProfileFormat, name);
        }

        /// <summary>One text per faster profile, or the reason why there is no estimate; empty when there is nothing to say.</summary>
        public static string[] Gains(BenchmarkResult r, IReadOnlyList<BenchmarkResult> history, Strings t, bool ranges)
        {
            if (!r.IsLaptop) return new string[0];
            if (r.Profile == PerformanceProfile.Custom) return new[] { t.ProfileCustomNote };
            if (r.OnBattery) return new[] { t.ProfileBatteryNote };
            if (r.Profile == PerformanceProfile.Full) return new[] { t.ProfileFastestNote };
            string Percent(double v) => v.ToString("+0;-0;0", t.Culture) + " %";
            string One(double v, double low, double high, bool measured) =>
                measured ? Percent(100 * v)
                : "≈ " + Percent(100 * v) + (ranges ? " (" + t.Format(t.GainRange, Percent(100 * low), Percent(100 * high)) + ")" : "");
            var gains = ProfileGain.Estimate(r, history);
            if (gains.Count == 0 && r.IntegratedGpu && r.Profile.HasValue) return new[] { t.GainIntegratedNote };
            return gains.Select(g =>
                t.Format(t.GainFormat, t.Profiles[g.Target], One(g.Cpu, g.CpuLow, g.CpuHigh, g.Measured), One(g.Gpu, g.GpuLow, g.GpuHigh, g.Measured))
                + (g.Measured ? " (" + t.GainsMeasured + ")" : "")).ToArray();
        }

        /// <summary>The estimates of one game at 1080p, 1440p and 4K.</summary>
        public static int?[] Fps(GameProfile game, BenchmarkResult r, Quality q, ProfileGain change = null) =>
            new[] { Resolution.FullHd, Resolution.Qhd, Resolution.UltraHd }.Select(x => GameEstimator.Estimate(game, r, x, q, change)).ToArray();

        /// <summary>"CPU 78 °C, graphics not reported".</summary>
        public static string Temperatures(double? cpu, double? gpu, Strings t, string format = "{0}, {1}")
        {
            string Degrees(double? v) => v.HasValue ? v.Value.ToString("0", t.Culture) + " °C" : t.TemperatureUnknown;
            return t.Format(format, t.Format(t.CpuTemperatureFormat, Degrees(cpu)), t.Format(t.GpuTemperatureFormat, Degrees(gpu)));
        }

        /// <summary>One line on throttling; <paramref name="warning"/> tells whether there was any. Null for old runs.</summary>
        public static string Throttling(BenchmarkResult r, Strings t, out bool warning)
        {
            warning = false;
            if (r.CpuThermal == null || r.GpuThermal == null) return null;
            var parts = new List<string>();
            var cpu = r.CpuThermal.Verdict(ThermalMonitor.HotCpu);
            var gpu = r.GpuThermal.Verdict(ThermalMonitor.HotGpu);
            if (cpu == Bench.Throttling.Thermal) parts.Add(t.CpuThrottling + Details(r.CpuThermal, t));
            if (gpu == Bench.Throttling.Thermal) parts.Add(t.GpuThrottling + Details(r.GpuThermal, t));
            if (cpu == Bench.Throttling.Slowdown) parts.Add(t.Format(t.CpuSlowdownFormat, r.CpuThermal.Slowdown * 100));
            if (gpu == Bench.Throttling.Slowdown) parts.Add(t.Format(t.GpuSlowdownFormat, r.GpuThermal.Slowdown * 100));
            warning = parts.Count > 0;
            // Never claim that all is well when a test did not run to its end.
            if (!warning) return r.CpuThermal.Slowdown.HasValue && r.GpuThermal.Slowdown.HasValue ? t.NoThrottling : null;
            return string.Join("  ·  ", parts) + ". " + t.ThrottlingEffect;
        }

        /// <summary>" (3 times, 8 s in all)".</summary>
        private static string Details(ThermalResult r, Strings t) =>
            r.Episodes > 0 ? " (" + t.Format(r.Episodes == 1 ? t.ThrottlingOnceFormat : t.ThrottlingTimesFormat, r.Episodes, Math.Max(1, r.LimitedSeconds)) + ")"
            : r.Slowdown >= ThermalResult.SlowdownThreshold ? " (" + t.Format(t.ThrottlingSlowdownFormat, 100 * r.Slowdown) + ")" : "";

        public static string Export(BenchmarkResult r, IReadOnlyList<BenchmarkResult> history, Strings t)
        {
            var sb = new StringBuilder();
            sb.AppendLine("QuickBenchmark " + r.AppVersion + " · " + r.Date.LocalDateTime.ToString(t.DateFormat, t.Culture));
            sb.AppendLine(Hardware(r, t));
            if (!string.IsNullOrEmpty(r.OtherGpus)) sb.AppendLine(t.Format(t.OtherGpusFormat, r.OtherGpus));
            if (r.Model != null) sb.AppendLine(r.Model);
            sb.AppendLine(r.Windows);
            if (r.IsLaptop) sb.AppendLine(Profile(r, t));
            if (r.CpuLimit > 0) sb.AppendLine(CpuLimit(r, t));
            if (r.DurationSeconds.HasValue) sb.AppendLine(Duration(r, t));
            if (r.SoftwareGpu) sb.AppendLine(t.SoftwareGpu);
            if (r.OnBattery) sb.AppendLine(t.OnBattery);
            if (r.CpuThermal != null && r.GpuThermal != null)
                sb.AppendLine(Temperatures(r.CpuThermal.MaxTemperature, r.GpuThermal.MaxTemperature, t, t.MaxTemperaturesFormat));
            string throttling = Throttling(r, t, out _);
            if (throttling != null) sb.AppendLine(throttling);
            sb.AppendLine();
            sb.AppendLine(t.Overall + " : " + Score(r.Overall, t));
            foreach (var c in r.Categories)
                sb.AppendLine(t.Categories[c.Category] + " : " + Score(c.Score, t) + "  (" + Details(c, t) + ")");
            sb.AppendLine();
            sb.AppendLine(t.ReferenceNote);
            var gains = Gains(r, history, t, true);
            if (gains.Length > 0)
            {
                sb.AppendLine();
                if (ProfileGain.Estimate(r, history).Any(g => !g.Measured)) sb.AppendLine(t.GainsTypical);
                foreach (string gain in gains) sb.AppendLine(gain);
            }
            bool several = ProfileGain.All.Any(p => ProfileGain.To(p, r, history) != null);
            void Games(Quality q, PerformanceProfile? profile, ProfileGain change)
            {
                if (!GameEstimator.Estimate(GameEstimator.Games[0], r, Resolution.FullHd, q).HasValue) return;
                sb.AppendLine();
                sb.AppendLine(t.GamesTitle + " (" + (several && profile.HasValue ? t.Profiles[profile.Value] + ", " : "") + t.Qualities[q] + ", 1080p / 1440p / 4K)");
                foreach (var game in GameEstimator.Games) sb.AppendLine(game.Name + " : " + string.Join(" / ", Fps(game, r, q, change)));
            }
            Games(Quality.Medium, r.Profile, null);
            Games(Quality.Maximum, r.Profile, null);
            foreach (var gain in ProfileGain.Estimate(r, history)) Games(Quality.Maximum, gain.Target, gain);
            sb.AppendLine();
            sb.AppendLine(t.GamesNote);
            return sb.ToString();
        }
    }
}
