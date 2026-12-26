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
            return t.Format(t.DurationFormat, s < 60 ? s + " s" : s / 60 + " min " + (s % 60).ToString("00") + " s");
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
            sb.AppendLine();
            sb.AppendLine(t.Overall + " : " + Score(r.Overall, t));
            foreach (var c in r.Categories)
                sb.AppendLine(t.Categories[c.Category] + " : " + Score(c.Score, t) + "  (" + Details(c, t) + ")");
            sb.AppendLine();
            sb.AppendLine(t.ReferenceNote);
            return sb.ToString();
        }
    }
}
