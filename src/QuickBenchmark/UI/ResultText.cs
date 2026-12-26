using System;
using System.Linq;
using System.Text;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;

namespace QuickBenchmark.UI
{
    /// <summary>Text versions of a result: window lines and the clipboard export.</summary>
    internal static class ResultText
    {
        public static string Hardware(BenchmarkResult r, Strings t) => t.Format(t.HardwareFormat, r.Cpu, r.Threads, r.Gpu ?? "?", r.RamGb);

        public static string Details(CategoryResult c, Strings t) => c.Error != null
            ? t.Format(t.NotMeasuredFormat, c.Error)
            : string.Join("  ·  ", Scoring.MetricsOf[c.Category].Where(c.Metrics.ContainsKey).Select(m => t.FormatMetric(m, c.Metrics[m])));

        public static string Score(int? score, Strings t) => score.HasValue ? score.Value.ToString("N0", t.Culture) : "–";

        /// <summary>"Test duration: 42 s"; null for old runs without a duration.</summary>
        public static string Duration(BenchmarkResult r, Strings t)
        {
            if (!r.DurationSeconds.HasValue) return null;
            int s = (int)Math.Round(r.DurationSeconds.Value);
            string text = t.Format(t.DurationFormat, s < 60 ? s + " s" : s / 60 + " min " + (s % 60).ToString("00") + " s");
            return r.LimitedThrottling ? text + ", " + t.LimitedThrottling : text;
        }

        /// <summary>The estimates of one game at 1080p, 1440p and 4K.</summary>
        public static int?[] Fps(GameProfile game, BenchmarkResult r, Quality q) =>
            new[] { Resolution.FullHd, Resolution.Qhd, Resolution.UltraHd }.Select(x => GameEstimator.Estimate(game, r, x, q)).ToArray();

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
            var parts = new System.Collections.Generic.List<string>();
            var cpu = r.CpuThermal.Verdict(ThermalMonitor.HotCpu);
            var gpu = r.GpuThermal.Verdict(ThermalMonitor.HotGpu);
            if (cpu == Bench.Throttling.Thermal) parts.Add(t.CpuThrottling);
            if (gpu == Bench.Throttling.Thermal) parts.Add(t.GpuThrottling);
            if (cpu == Bench.Throttling.Slowdown) parts.Add(t.Format(t.CpuSlowdownFormat, r.CpuThermal.Slowdown * 100));
            if (gpu == Bench.Throttling.Slowdown) parts.Add(t.Format(t.GpuSlowdownFormat, r.GpuThermal.Slowdown * 100));
            warning = parts.Count > 0;
            // Never claim that all is well when a test did not run to its end.
            if (!warning) return r.CpuThermal.Slowdown.HasValue && r.GpuThermal.Slowdown.HasValue ? t.NoThrottling : null;
            return string.Join("  ·  ", parts);
        }

        public static string Export(BenchmarkResult r, Strings t)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Quick Benchmark " + r.AppVersion + " · " + r.Date.LocalDateTime.ToString(t.DateFormat, t.Culture));
            sb.AppendLine(Hardware(r, t));
            sb.AppendLine(r.Windows);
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
            foreach (Quality q in Enum.GetValues(typeof(Quality)))
            {
                if (!GameEstimator.Estimate(GameEstimator.Games[0], r, Resolution.FullHd, q).HasValue) break;
                sb.AppendLine();
                sb.AppendLine(t.GamesTitle + " (" + t.Qualities[q] + ", 1080p / 1440p / 4K)");
                foreach (var game in GameEstimator.Games) sb.AppendLine(game.Name + " : " + string.Join(" / ", Fps(game, r, q)));
            }
            sb.AppendLine();
            sb.AppendLine(t.GamesNote);
            return sb.ToString();
        }
    }
}
