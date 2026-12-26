using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace QuickBenchmark.Bench
{
    /// <summary>RAM copy speed (all channels busy) and access latency (random pointer chase beyond the CPU caches).</summary>
    internal static class MemoryBenchmark
    {
        private const int LatencyBytes = 128 * 1024 * 1024;
        private const int NodeInts = 16; // one 64-byte cache line per node

        public static void Run(CategoryResult result, double seconds, Action<double> progress, CancellationToken cancel)
        {
            int threads = Math.Max(1, Math.Min(Environment.ProcessorCount, 8));
            // Up to 512 MB in total, and never more than a quarter of the free memory.
            long budget = Math.Min(512L << 20, (long)(HardwareInfo.AvailableMemoryBytes / 4));
            int bytes = (int)(budget / threads / 2) & ~4095;
            if (bytes < 4 << 20) throw new InvalidOperationException("Not enough free memory.");

            progress(0);
            result.Metrics[Metric.MemoryCopy] = CpuBenchmark.MeasureParallel(() => new CopyKernel(bytes), threads, seconds, cancel);
            GC.Collect();

            progress(0.6);
            result.Metrics[Metric.MemoryLatency] = Latency(seconds, cancel);
            GC.Collect();
        }

        /// <summary>Unit: GB copied.</summary>
        private sealed class CopyKernel : CpuKernel
        {
            private readonly byte[] _source, _target;

            public CopyKernel(int bytes)
            {
                _source = new byte[bytes];
                _target = new byte[bytes];
                for (int i = 0; i < bytes; i += 512) _source[i] = (byte)(i >> 9); // commit the pages
            }

            public override double Run()
            {
                Buffer.BlockCopy(_source, 0, _target, 0, _source.Length);
                Sink += _target[_target.Length / 2];
                return _source.Length / 1e9;
            }
        }

        /// <summary>Average nanoseconds per dependent random read.</summary>
        private static double Latency(double seconds, CancellationToken cancel)
        {
            int nodes = LatencyBytes / 4 / NodeInts;
            var next = new int[LatencyBytes / 4];
            // Sattolo's algorithm: one single cycle through every node.
            var order = Enumerable.Range(0, nodes).ToArray();
            var rnd = new Random(1);
            for (int i = nodes - 1; i > 0; i--)
            {
                int j = rnd.Next(i);
                int t = order[i]; order[i] = order[j]; order[j] = t;
            }
            for (int i = 0; i < nodes; i++) next[i * NodeInts] = order[i] * NodeInts;

            int p = 0;
            long reads = 0;
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                cancel.ThrowIfCancellationRequested();
                for (int i = 0; i < 100000; i++) p = next[p];
                reads += 100000;
            }
            double ns = clock.Elapsed.TotalMilliseconds * 1e6 / reads;
            GC.KeepAlive(p);
            return ns;
        }
    }
}
