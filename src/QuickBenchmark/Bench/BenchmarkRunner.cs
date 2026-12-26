using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    internal struct BenchmarkProgress
    {
        public Category Category;
        /// <summary>0 to 1, over the whole benchmark.</summary>
        public double Fraction;
    }

    /// <summary>Runs every test in turn on a background thread. A failing test does not stop the others.</summary>
    internal static class BenchmarkRunner
    {
        /// <param name="secondsPerTest">Duration of each individual measurement (there are 16).</param>
        public static Task<BenchmarkResult> RunAsync(string diskTestDir, IProgress<BenchmarkProgress> progress, CancellationToken cancel,
            double secondsPerTest = 1.5)
        {
            return Task.Factory.StartNew(() => Run(diskTestDir, progress, cancel, secondsPerTest), cancel,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        private static BenchmarkResult Run(string diskTestDir, IProgress<BenchmarkProgress> progress, CancellationToken cancel, double seconds)
        {
            var clock = Stopwatch.StartNew();
            var result = new BenchmarkResult
            {
                Date = DateTimeOffset.Now,
                AppVersion = AppInfo.VersionString,
                Cpu = HardwareInfo.Cpu,
                Threads = Environment.ProcessorCount,
                RamGb = HardwareInfo.RamGb,
                Windows = HardwareInfo.Windows,
                OnBattery = HardwareInfo.OnBattery,
            };
            var categories = (Category[])Enum.GetValues(typeof(Category));
            SetThreadExecutionState(0x80000001 /* CONTINUOUS | SYSTEM_REQUIRED */); // no sleep during the run
            try
            {
                for (int i = 0; i < categories.Length; i++)
                {
                    int index = i;
                    var category = new CategoryResult { Category = categories[i] };
                    void Report(double f) => progress?.Report(new BenchmarkProgress { Category = category.Category, Fraction = (index + f) / categories.Length });
                    Report(0);
                    try
                    {
                        switch (category.Category)
                        {
                            case Category.CpuSingle: CpuBenchmark.Run(category, false, seconds, Report, cancel); break;
                            case Category.CpuMulti: CpuBenchmark.Run(category, true, seconds, Report, cancel); break;
                            case Category.Graphics: RunGraphics(result, category, 2 * seconds, Report, cancel); break;
                            case Category.Memory: MemoryBenchmark.Run(category, seconds, Report, cancel); break;
                            case Category.Disk: DiskBenchmark.Run(category, diskTestDir, seconds, Report, cancel); break;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        Log.Error(category.Category + " test failed", ex);
                        category.Error = ex.Message;
                    }
                    result.Categories.Add(category);
                }
            }
            finally { SetThreadExecutionState(0x80000000); }
            result.DurationSeconds = clock.Elapsed.TotalSeconds;
            return result;
        }

        private static void RunGraphics(BenchmarkResult result, CategoryResult category, double seconds, Action<double> report, CancellationToken cancel)
        {
            using (var gpu = new GpuBenchmark())
            {
                result.Gpu = gpu.AdapterName;
                result.SoftwareGpu = gpu.IsSoftware;
                gpu.Run(category, seconds, report, cancel);
            }
        }

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);
    }
}
