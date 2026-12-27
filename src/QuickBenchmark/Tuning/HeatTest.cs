using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Games;

namespace QuickBenchmark.Tuning
{
    internal static class HeatTest
    {
        private sealed class CpuLoad
        {
            private readonly double[] _work;

            private readonly Thread[] _threads;

            public double Total
            {
                get
                {
                    double num = 0.0;
                    for (int i = 0; i < _work.Length; i++)
                    {
                        num += Volatile.Read(ref _work[i]);
                    }
                    return num;
                }
            }

            public CpuLoad(int threads, CancellationToken cancel)
            {
                CpuLoad cpuLoad = this;
                _work = new double[threads * 16 + 1];
                _threads = (from i in Enumerable.Range(0, threads)
                    select new Thread((ThreadStart)delegate
                    {
                        CpuKernel[] array = new CpuKernel[2]
                        {
                            new IntegerKernel(),
                            new FloatingPointKernel()
                        };
                        double num = 0.0;
                        int num2 = 0;
                        while (!cancel.IsCancellationRequested)
                        {
                            num += array[num2 % array.Length].Run();
                            Volatile.Write(ref cpuLoad._work[i * 16], num);
                            num2++;
                        }
                    })
                    {
                        IsBackground = true,
                        Priority = ThreadPriority.BelowNormal,
                        Name = "Processor load"
                    }).ToArray();
                Thread[] threads2 = _threads;
                for (int j = 0; j < threads2.Length; j++)
                {
                    threads2[j].Start();
                }
            }

            public void Join()
            {
                Thread[] threads = _threads;
                for (int i = 0; i < threads.Length; i++)
                {
                    threads[i].Join();
                }
            }
        }

        private sealed class OtherPrograms
        {
            private long _busy;

            private long _all;

            private TimeSpan _own;

            public OtherPrograms()
            {
                Read();
            }

            public double? Read()
            {
                if (!GetSystemTimes(out var idle, out var kernel, out var user))
                {
                    return null;
                }
                long num = kernel + user;
                long num2 = num - idle;
                TimeSpan totalProcessorTime;
                using (Process process = Process.GetCurrentProcess())
                {
                    totalProcessorTime = process.TotalProcessorTime;
                }
                double val = ((num == _all) ? 0.0 : ((double)(num2 - _busy - (totalProcessorTime - _own).Ticks) / (double)(num - _all)));
                _busy = num2;
                _all = num;
                _own = totalProcessorTime;
                return Math.Max(0.0, Math.Min(1.0, val));
            }

            [DllImport("kernel32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        }

        private sealed class CpuClock : IDisposable
        {
            private readonly PerformanceCounter _performance;

            private readonly double _base;

            public CpuClock()
            {
                try
                {
                    _base = HardwareInfo.BaseMhz;
                    _performance = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", readOnly: true);
                }
                catch (Exception ex)
                {
                    Log.Info("Processor frequency not available: " + ex.Message);
                }
            }

            public double? Read()
            {
                if (_performance == null)
                {
                    return null;
                }
                try
                {
                    double num = (double)(_performance.NextValue() / 100f) * _base;
                    return (num > 0.0) ? new double?(num) : null;
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is Win32Exception)
                {
                    return null;
                }
            }

            public void Dispose()
            {
                _performance?.Dispose();
            }
        }

        internal static int GameThreads(int logical)
        {
            return Math.Max(1, logical * 3 / 4);
        }

        public static Task<List<HeatResult>> RunAsync(IReadOnlyList<KeyValuePair<HeatPhase, int>> phases, ElevatedSensors elevated, Action<HeatPhase, double, HeatSample> progress, CancellationToken cancel)
        {
            return Task.Factory.StartNew(() => Run(phases, elevated, progress, cancel), cancel, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        public static Task<HeatResult> WatchAsync(GameFinder finder, ElevatedSensors elevated, Action<HeatSample> progress, CancellationToken stop)
        {
            return Task.Factory.StartNew(delegate
            {
                IReadOnlyList<GpuAdapter> readOnlyList = BenchmarkRunner.FindAdapters();
                HeatResult heatResult = new HeatResult
                {
                    Phase = HeatPhase.Game
                };
                using (Sensors sensors = new Sensors(readOnlyList, readOnlyList.FirstOrDefault(), elevated))
                {
                    using CpuClock cpuClock = new CpuClock();
                    Stopwatch stopwatch = Stopwatch.StartNew();
                    cpuClock.Read();
                    while (!stop.WaitHandle.WaitOne(1000) && stopwatch.Elapsed.TotalHours < 4.0)
                    {
                        if (elevated == null || finder.Process.HasValue)
                        {
                            if (!finder.Look())
                            {
                                break;
                            }
                        }
                        else
                        {
                            int? game = elevated.Game;
                            if (game.HasValue)
                            {
                                int valueOrDefault = game.GetValueOrDefault();
                                finder.Follow(valueOrDefault);
                            }
                        }
                        HeatSample heatSample = new HeatSample
                        {
                            Seconds = stopwatch.Elapsed.TotalSeconds,
                            CpuMhz = cpuClock.Read(),
                            Sensors = sensors.Read(),
                            OnScreen = (finder.Process.HasValue && finder.OnScreen),
                            FrameTimes = elevated?.TakeFrames()
                        };
                        if (finder.Process.HasValue)
                        {
                            heatResult.Samples.Add(heatSample);
                        }
                        progress(heatSample);
                    }
                }
                return heatResult;
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        private static List<HeatResult> Run(IReadOnlyList<KeyValuePair<HeatPhase, int>> phases, ElevatedSensors elevated, Action<HeatPhase, double, HeatSample> progress, CancellationToken cancel)
        {
            IReadOnlyList<GpuAdapter> readOnlyList = BenchmarkRunner.FindAdapters();
            GpuAdapter gpuAdapter = readOnlyList.FirstOrDefault();
            List<HeatResult> list = new List<HeatResult>();
            double total = phases.Sum((KeyValuePair<HeatPhase, int> p) => p.Value);
            double num = 0.0;
            using Sensors sensors = new Sensors(readOnlyList, gpuAdapter, elevated);
            using CpuClock clock = new CpuClock();
            foreach (KeyValuePair<HeatPhase, int> phase in phases)
            {
                double start = num;
                list.Add(RunPhase(phase.Key, gpuAdapter, sensors, clock, delegate(HeatSample s)
                {
                    progress?.Invoke(phase.Key, (start + s.Seconds) / total, s);
                    return s.Seconds < phase.Value;
                }, cancel));
                num += (double)phase.Value;
            }
            return list;
        }

        /// <summary>One load, for as long as <paramref name="more"/> answers true. It gets one reading per second, on the thread of the test.</summary>
        public static Task<HeatResult> HoldAsync(HeatPhase phase, ElevatedSensors elevated, Func<HeatSample, bool> more, CancellationToken cancel)
        {
            return Task.Factory.StartNew(() =>
            {
                var adapters = BenchmarkRunner.FindAdapters();
                var card = adapters.FirstOrDefault();
                using (var sensors = new Sensors(adapters, card, elevated))
                using (var clock = new CpuClock())
                    return RunPhase(phase, card, sensors, clock, more, cancel);
            }, cancel, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        private static HeatResult RunPhase(HeatPhase phase, GpuAdapter card, Sensors sensors, CpuClock clock, Func<HeatSample, bool> sampled, CancellationToken cancel)
        {
            HeatResult result = new HeatResult
            {
                Phase = phase
            };
            DateTime utcNow = DateTime.UtcNow;
            CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            try
            {
                bool num = phase == HeatPhase.Gpu || phase == HeatPhase.Both || phase == HeatPhase.Full;
                int num2 = phase switch
                {
                    HeatPhase.Both => GameThreads(Environment.ProcessorCount), 
                    HeatPhase.Cpu or HeatPhase.Full => Environment.ProcessorCount, 
                    _ => 0, 
                };
                CpuLoad cpuLoad = new CpuLoad(num2, stop.Token);
                Thread thread = (num ? new Thread((ThreadStart)delegate
                {
                    LoadGraphics(card, result, stop.Token);
                })
                {
                    IsBackground = true,
                    Name = "Graphics load"
                } : null);
                try
                {
                    thread?.Start();
                    Stopwatch stopwatch = Stopwatch.StartNew();
                    double num3 = 0.0;
                    double num4 = 0.0;
                    clock.Read();
                    OtherPrograms otherPrograms = new OtherPrograms();
                    for (bool more = true; more;)
                    {
                        cancel.WaitHandle.WaitOne(1000);
                        cancel.ThrowIfCancellationRequested();
                        double totalSeconds = stopwatch.Elapsed.TotalSeconds;
                        double total = cpuLoad.Total;
                        HeatSample heatSample = new HeatSample
                        {
                            Seconds = totalSeconds,
                            CpuMhz = clock.Read(),
                            CpuWork = ((num2 > 0) ? new double?((total - num3) / (totalSeconds - num4)) : null),
                            Others = otherPrograms.Read(),
                            Sensors = sensors.Read()
                        };
                        num3 = total;
                        num4 = totalSeconds;
                        result.Samples.Add(heatSample);
                        more = sampled(heatSample);
                    }
                }
                finally
                {
                    stop.Cancel();
                    cpuLoad.Join();
                    thread?.Join();
                }
            }
            finally
            {
                if (stop != null)
                {
                    ((IDisposable)stop).Dispose();
                }
            }
            result.Maintenance = WindowsMaintenance.RanSince(utcNow);
            return result;
        }

        private static void LoadGraphics(GpuAdapter card, HeatResult result, CancellationToken cancel)
        {
            List<double> list = new List<double>();
            try
            {
                using GpuBenchmark gpuBenchmark = new GpuBenchmark(card);
                while (true)
                {
                    CategoryResult categoryResult = new CategoryResult
                    {
                        Category = Category.Graphics
                    };
                    gpuBenchmark.Run(categoryResult, 2.0, delegate
                    {
                    }, new ThermalResult(), cancel);
                    list.Add(Math.Exp(categoryResult.Metrics.Values.Average((double v) => Math.Log(v))));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex2)
            {
                Log.Error("Graphics load", ex2);
                result.Error = ex2.Message;
            }
            if (list.Count > 0)
            {
                result.GpuWork = list.Skip(list.Count / 2).Average();
            }
        }
    }
}
