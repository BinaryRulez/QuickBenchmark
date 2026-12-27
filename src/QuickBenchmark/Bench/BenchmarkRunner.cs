using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using QuickBenchmark.Core;
using QuickBenchmark.Tuning;

namespace QuickBenchmark.Bench
{
    internal struct BenchmarkProgress
    {
        public Category Category;
        /// <summary>0 to 1, over the whole benchmark.</summary>
        public double Fraction;
        public double? CpuTemperature, GpuTemperature;
    }

    /// <summary>Runs every test in turn on a background thread. A failing test does not stop the others.</summary>
    internal static class BenchmarkRunner
    {
        /// <param name="useAdministrator">On a Lenovo or Acer laptop, ask for administrator rights to read more sensors.</param>
        /// <param name="secondsPerTest">Duration of each individual measurement (there are 16).</param>
        /// <param name="gpuName">Graphics adapter to test; null or unknown = the default one, a graphics card if there is one.</param>
        public static Task<BenchmarkResult> RunAsync(string diskTestDir, string gpuName, bool useAdministrator, IProgress<BenchmarkProgress> progress, CancellationToken cancel,
            double secondsPerTest = 1.5)
        {
            return Task.Factory.StartNew(() => Run(diskTestDir, gpuName, useAdministrator, progress, cancel, secondsPerTest), cancel,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        private static BenchmarkResult Run(string diskTestDir, string gpuName, bool useAdministrator, IProgress<BenchmarkProgress> progress,
            CancellationToken cancel, double seconds)
        {
            bool refused = false;
            var elevated = useAdministrator && ElevatedSensors.Useful ? StartElevated(out refused) : null;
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
                Model = HardwareInfo.Model,
                IsLaptop = ProfileReader.IsLaptop,
                AdministratorRefused = refused,
            };
            elevated?.WaitForValues();
            result.Profile = ProfileReader.Read(elevated, out result.ProfileSource);
            if (!result.OnBattery) result.CpuLimit = WindowsPowerPlan.CurrentLimit(); // the limit is only set for mains power
            var categories = (Category[])Enum.GetValues(typeof(Category));
            SetThreadExecutionState(0x80000001 /* CONTINUOUS | SYSTEM_REQUIRED */); // no sleep during the run
            var adapters = FindAdapters();
            var tested = adapters.FirstOrDefault(a => a.Name == gpuName) ?? adapters.FirstOrDefault();
            result.IntegratedGpu = tested != null && tested.Integrated;
            result.OtherGpus = string.Join(", ", adapters.Where(a => a != tested).Select(a => a.Name));
            var monitor = new ThermalMonitor(new Sensors(adapters, tested, elevated));
            try
            {
                result.CpuThermal = monitor.Cpu;
                result.GpuThermal = monitor.Gpu;
                for (int i = 0; i < categories.Length; i++)
                {
                    int index = i;
                    var category = new CategoryResult { Category = categories[i] };
                    void Report(double fraction)
                    {
                        var reading = monitor.Last;
                        progress?.Report(new BenchmarkProgress
                        {
                            Category = category.Category,
                            Fraction = (index + fraction) / categories.Length,
                            CpuTemperature = reading.Cpu,
                            GpuTemperature = reading.Gpu,
                        });
                    }
                    Report(0);
                    try
                    {
                        switch (category.Category)
                        {
                            case Category.CpuSingle: CpuBenchmark.Run(category, false, seconds, Report, monitor.Cpu, cancel); break;
                            case Category.CpuMulti: CpuBenchmark.Run(category, true, seconds, Report, monitor.Cpu, cancel); break;
                            case Category.Graphics: RunGraphics(tested, result, category, 2 * seconds, Report, monitor.Gpu, cancel); break;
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
                elevated?.Dispose();
                SetThreadExecutionState(0x80000000);
            }
            result.DurationSeconds = clock.Elapsed.TotalSeconds;
            return result;
        }

        internal static ElevatedSensors StartElevated(out bool refused, bool game = false)
        {
            refused = false;
            try { return new ElevatedSensors(game); }
            catch (System.ComponentModel.Win32Exception ex)
            {
                refused = true;
                Log.Info("Elevated sensors: " + ex.Message);
            }
            catch (Exception ex) { Log.Error("Elevated sensors", ex); }
            return null;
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
            ThermalResult thermal, CancellationToken cancel)
        {
            using (var gpu = new GpuBenchmark(tested))
            {
                result.Gpu = gpu.AdapterName;
                result.SoftwareGpu = gpu.IsSoftware;
                gpu.Run(category, seconds, report, thermal, cancel);
            }
        }

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);
    }
}
