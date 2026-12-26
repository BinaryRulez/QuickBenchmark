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

        public static string Export(BenchmarkResult r, Strings t)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Quick Benchmark " + r.AppVersion + " · " + r.Date.LocalDateTime.ToString(t.DateFormat, t.Culture));
            sb.AppendLine(Hardware(r, t));
            sb.AppendLine(r.Windows);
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
