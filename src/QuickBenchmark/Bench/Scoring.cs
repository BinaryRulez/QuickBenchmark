using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBenchmark.Bench
{
    /// <summary>
    /// Turns raw measurements into points. 1000 points = the reference value of a metric; twice as fast = 2000.
    /// The references are ESTIMATES for a mid-range desktop PC (6 cores / 12 threads, GeForce RTX 3060 class GPU,
    /// dual-channel DDR4-3200, PCIe 3 NVMe SSD). They are extrapolated from two real PCs: an AMD EPYC 7763 core,
    /// and a laptop with a Ryzen 7 7745HX (rated 1.7 x the reference on all cores) and a GeForce RTX 4070 Laptop
    /// in its fastest performance profile (1.4 x).
    /// Changing one changes every score: past runs are rescored too,
    /// because only raw measurements are stored.
    /// </summary>
    internal static class Scoring
    {
        public static readonly IReadOnlyDictionary<Metric, double> Reference = new Dictionary<Metric, double>
        {
            [Metric.Integer] = 620,              // MB/s
            [Metric.FloatingPoint] = 270,        // million body interactions/s
            [Metric.Compression] = 360,          // MB/s
            [Metric.Sorting] = 23,               // million keys/s
            [Metric.IntegerMulti] = 4600,
            [Metric.FloatingPointMulti] = 1700,
            [Metric.CompressionMulti] = 2350,
            [Metric.SortingMulti] = 180,
            [Metric.GpuCompute] = 11500,        // GFLOPS
            [Metric.GpuPixels] = 660,            // frames/s, 1920x1080
            [Metric.GpuScene] = 1100,             // frames/s, 1920x1080
            [Metric.MemoryCopy] = 18,            // GB/s copied
            [Metric.MemoryLatency] = 85,         // ns, lower is better
            [Metric.DiskRead] = 2000,            // MB/s
            [Metric.DiskWrite] = 1500,           // MB/s
            [Metric.DiskRandomRead] = 50,        // MB/s, 4 KB blocks, one at a time
        };

        public static readonly IReadOnlyDictionary<Category, Metric[]> MetricsOf = new Dictionary<Category, Metric[]>
        {
            [Category.CpuSingle] = new[] { Metric.Integer, Metric.FloatingPoint, Metric.Compression, Metric.Sorting },
            [Category.CpuMulti] = new[] { Metric.IntegerMulti, Metric.FloatingPointMulti, Metric.CompressionMulti, Metric.SortingMulti },
            [Category.Graphics] = new[] { Metric.GpuCompute, Metric.GpuPixels, Metric.GpuScene },
            [Category.Memory] = new[] { Metric.MemoryCopy, Metric.MemoryLatency },
            [Category.Disk] = new[] { Metric.DiskRead, Metric.DiskWrite, Metric.DiskRandomRead },
        };

        /// <summary>Share of each category in the overall score.</summary>
        public static readonly IReadOnlyDictionary<Category, double> Weight = new Dictionary<Category, double>
        {
            [Category.CpuSingle] = 0.20,
            [Category.CpuMulti] = 0.20,
            [Category.Graphics] = 0.35,
            [Category.Memory] = 0.10,
            [Category.Disk] = 0.15,
        };

        public static double Ratio(Metric m, double value) =>
            m == Metric.MemoryLatency ? Reference[m] / value : value / Reference[m];

        /// <summary>1000 × geometric mean of the metric ratios; null when a metric is missing.</summary>
        public static int? CategoryScore(Category c, IReadOnlyDictionary<Metric, double> values)
        {
            double sum = 0;
            foreach (var m in MetricsOf[c])
            {
                if (!values.TryGetValue(m, out double v) || !(v > 0)) return null;
                sum += Math.Log(Ratio(m, v));
            }
            return (int)Math.Round(1000 * Math.Exp(sum / MetricsOf[c].Length));
        }

        /// <summary>Weighted geometric mean of the categories; null unless every category succeeded.</summary>
        public static int? Overall(BenchmarkResult r)
        {
            double sum = 0;
            foreach (var w in Weight)
            {
                int? score = r[w.Key]?.Score;
                if (!(score > 0)) return null;
                sum += w.Value * Math.Log(score.Value);
            }
            return (int)Math.Round(Math.Exp(sum / Weight.Values.Sum()));
        }
    }
}
