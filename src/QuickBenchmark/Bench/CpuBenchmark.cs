using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace QuickBenchmark.Bench
{
    /// <summary>Runs the CPU kernels on one thread, then on every logical processor.</summary>
    internal static class CpuBenchmark
    {
        private static readonly Func<CpuKernel>[] Kernels =
        {
            () => new IntegerKernel(), () => new FloatingPointKernel(), () => new CompressionKernel(), () => new SortingKernel(),
        };

        /// <param name="coolDown">Called before each demanding test.</param>
        /// <param name="thermal">Receives the speed lost between the start and the end; all-cores test only.</param>
        public static void Run(CategoryResult result, bool multi, double seconds, Action<double> progress, Action coolDown,
            ThermalResult thermal, CancellationToken cancel)
        {
            var metrics = Scoring.MetricsOf[result.Category];
            for (int i = 0; i < Kernels.Length; i++)
            {
                progress((double)i / Kernels.Length);
                if (multi) coolDown();
                result.Metrics[metrics[i]] = multi
                    ? MeasureParallel(Kernels[i], Environment.ProcessorCount, seconds, cancel)
                    : Enumerable.Range(0, 3).Max(_ => MeasureParallel(Kernels[i], 1, seconds / 3, cancel)); // best slice: least disturbed
            }
            if (!multi) return;
            // Same work as the first test, now that the processor has been busy for a while.
            coolDown();
            double again = MeasureParallel(Kernels[0], Environment.ProcessorCount, seconds, cancel);
            thermal.Slowdown = Math.Max(0, 1 - again / result.Metrics[metrics[0]]);
        }

        /// <summary>Total work per second over all threads, after a warm-up (JIT, CPU frequency).</summary>
        internal static double MeasureParallel(Func<CpuKernel> create, int threads, double seconds, CancellationToken cancel)
        {
            var rates = new double[threads];
            Exception failure = null;
            using (var barrier = new Barrier(threads))
            {
                var workers = new Thread[threads];
                for (int t = 0; t < threads; t++)
                {
                    int index = t;
                    workers[t] = new Thread(() =>
                    {
                        CpuKernel kernel = null;
                        try { kernel = create(); }
                        catch (Exception ex) { failure = ex; }
                        if (kernel == null) { barrier.RemoveParticipant(); return; } // the others must not wait for us
                        barrier.SignalAndWait();
                        Loop(kernel, 0.15, cancel);
                        barrier.SignalAndWait();
                        rates[index] = Loop(kernel, seconds, cancel);
                    })
                    {
                        IsBackground = true,
                        // Alone: stay ahead of background tasks. On every core: leave the window responsive.
                        Priority = threads == 1 ? ThreadPriority.AboveNormal : ThreadPriority.Normal,
                    };
                }
                foreach (var w in workers) w.Start();
                foreach (var w in workers) w.Join();
            }
            cancel.ThrowIfCancellationRequested();
            if (failure != null) throw failure;
            return rates.Sum();
        }

        private static double Loop(CpuKernel kernel, double seconds, CancellationToken cancel)
        {
            var clock = Stopwatch.StartNew();
            double work = 0, elapsed;
            do
            {
                work += kernel.Run();
                elapsed = clock.Elapsed.TotalSeconds;
            }
            while (elapsed < seconds && !cancel.IsCancellationRequested);
            return work / elapsed;
        }
    }
}
