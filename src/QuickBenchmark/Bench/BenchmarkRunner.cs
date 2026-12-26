using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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
        /// <summary>Paused to let the PC cool down.</summary>
        public bool Cooling;
        public double? CpuTemperature, GpuTemperature;
    }

    /// <summary>Runs every test in turn on a background thread. A failing test does not stop the others.</summary>
    internal static class BenchmarkRunner
    {
        /// <param name="limitThrottling">Pause before each demanding test to let the PC cool down.</param>
        /// <param name="secondsPerTest">Duration of each individual measurement (there are 16).</param>
        /// <param name="gpuName">Graphics adapter to test; null or unknown = the default one, a graphics card if there is one.</param>
        public static Task<BenchmarkResult> RunAsync(string diskTestDir, bool limitThrottling, string gpuName, IProgress<BenchmarkProgress> progress, CancellationToken cancel,
            double secondsPerTest = 1.5)
        {
            return Task.Factory.StartNew(() => Run(diskTestDir, limitThrottling, gpuName, progress, cancel, secondsPerTest), cancel,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        private static BenchmarkResult Run(string diskTestDir, bool limitThrottling, string gpuName, IProgress<BenchmarkProgress> progress,
            CancellationToken cancel, double seconds)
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
                LimitedThrottling = limitThrottling,
                Model = HardwareInfo.Model,
                IsLaptop = ProfileReader.IsLaptop,
            };
            if (result.IsLaptop) result.Profile = ProfileReader.Read(out result.ProfileSource);
            var categories = (Category[])Enum.GetValues(typeof(Category));
            SetThreadExecutionState(0x80000001 /* CONTINUOUS | SYSTEM_REQUIRED */); // no sleep during the run
            var adapters = FindAdapters();
            var tested = adapters.FirstOrDefault(a => a.Name == gpuName) ?? adapters.FirstOrDefault();
            result.IntegratedGpu = tested != null && tested.Integrated;
            result.OtherGpus = string.Join(", ", adapters.Where(a => a != tested).Select(a => a.Name));
            var monitor = new ThermalMonitor(new Sensors(adapters, tested), limitThrottling);
            try
            {
                result.CpuThermal = monitor.Cpu;
                result.GpuThermal = monitor.Gpu;
                for (int i = 0; i < categories.Length; i++)
                {
                    int index = i;
                    var category = new CategoryResult { Category = categories[i] };
                    double fraction = 0;
                    void Send(bool cooling)
                    {
                        var reading = monitor.Last;
                        progress?.Report(new BenchmarkProgress
                        {
                            Category = category.Category,
                            Fraction = (index + fraction) / categories.Length,
                            Cooling = cooling,
                            CpuTemperature = reading.Cpu,
                            GpuTemperature = reading.Gpu,
                        });
                    }
                    void Report(double f)
                    {
                        fraction = f;
                        Send(false);
                    }
                    void CoolDown() => monitor.CoolDown(Send, cancel);
                    Report(0);
                    try
                    {
                        switch (category.Category)
                        {
                            case Category.CpuSingle: CpuBenchmark.Run(category, false, seconds, Report, CoolDown, monitor.Cpu, cancel); break;
                            case Category.CpuMulti: CpuBenchmark.Run(category, true, seconds, Report, CoolDown, monitor.Cpu, cancel); break;
                            case Category.Graphics: RunGraphics(tested, result, category, 2 * seconds, Report, CoolDown, monitor.Gpu, cancel); break;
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
            finally
            {
                monitor.Dispose();
                SetThreadExecutionState(0x80000000);
            }
            result.DurationSeconds = clock.Elapsed.TotalSeconds;
            return result;
        }

        public static IReadOnlyList<GpuAdapter> FindAdapters()
        {
            try { return GpuBenchmark.FindAdapters(); }
            catch (Exception ex)
            {
                Log.Error("Graphics adapters", ex);
                return new GpuAdapter[0];
            }
        }

        private static void RunGraphics(GpuAdapter tested, BenchmarkResult result, CategoryResult category, double seconds, Action<double> report,
            Action coolDown, ThermalResult thermal, CancellationToken cancel)
        {
            using (var gpu = new GpuBenchmark(tested))
            {
                result.Gpu = gpu.AdapterName;
                result.SoftwareGpu = gpu.IsSoftware;
                gpu.Run(category, seconds, report, coolDown, thermal, cancel);
            }
        }

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);
    }
}
