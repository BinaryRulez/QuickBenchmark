using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using QuickBenchmark.Bench;
using QuickBenchmark.Checkup;
using QuickBenchmark.Core;
using QuickBenchmark.Games;
using QuickBenchmark.Tuning;
using QuickBenchmark.UI;

namespace QuickBenchmark.Setup
{
    /// <summary>
    /// "--self-test DIR": run by CI on the published exe. Runs the whole benchmark and writes the results,
    /// pictures of the graphics tests, of the icon and of the window into DIR. Exit code 0 = OK.
    /// </summary>
    internal static class SelfTest
    {
        private static readonly StringBuilder Report = new StringBuilder();
        private static int _failures;

        public static int Run(string dir)
        {
            dir = Path.GetFullPath(dir);
            Directory.CreateDirectory(dir);
            Log.FilePath = Path.Combine(dir, "error.log");
            Report.AppendLine("QuickBenchmark " + AppInfo.VersionString + " self-test");

            BenchmarkResult result = null;
            Check("benchmark", () =>
            {
                result = BenchmarkRunner.RunAsync(dir, null, true, null, CancellationToken.None).GetAwaiter().GetResult();
                foreach (var c in result.Categories) if (c.Error != null) throw new Exception(c.Category + ": " + c.Error);
                if (!result.Overall.HasValue) throw new Exception("no overall score");
            });
            if (result != null) Report.AppendLine(ResultText.Export(result, new[] { result }, Strings.En));

            Check("sensors", () =>
            {
                var adapters = GpuBenchmark.FindAdapters();
                using (var sensors = new Sensors(adapters, adapters.FirstOrDefault(), null))
                {
                    var r = sensors.Read();
                    Report.AppendLine("     " + adapters.Count + " adapter(s), " + ResultText.Temperatures(r.Cpu, r.Gpu, Strings.En));
                }
            });
            Check("elevated sensors", () =>
            {
                int Copies() => System.Diagnostics.Process.GetProcessesByName("QuickBenchmark").Length;
                int before = Copies();
                // CI runs as an administrator, without a question. There is no Lenovo firmware there: only the link is tested.
                using (var elevated = new ElevatedSensors())
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var profile = elevated.Profile;
                    if (clock.Elapsed.TotalSeconds > 7) throw new Exception("no values received");
                    Report.AppendLine("     profile: " + profile + ", CPU: " + elevated.Cpu);
                }
                System.Threading.Thread.Sleep(2000);
                if (Copies() > before) throw new Exception("the second process is still running");
            });
            Check("performance profile", () =>
            {
                var profile = ProfileReader.Read(out var source);
                Report.AppendLine("     " + HardwareInfo.Model + ", laptop: " + ProfileReader.IsLaptop + ", " + profile + " (" + source + ")");
                if (!profile.HasValue) throw new Exception("not even the Windows power mode");
            });
            Check("graphics pictures", () => CaptureGraphics(dir));
            Check("icons", () =>
            {
                foreach (int size in new[] { 16, 20, 24, 32, 64 })
                    using (var bmp = ArmIcon.Draw(size, false)) bmp.Save(Path.Combine(dir, "icon-" + size + ".png"), ImageFormat.Png);
                using (ArmIcon.Create(true)) { }
            });
            Check("window", () =>
            {
                string file = Path.Combine(dir, "results.json");
                var history = new History(file);
                CaptureWindow(history, "fr", null, Path.Combine(dir, "window-empty.png"));
                if (result != null) history.Add(result);
                var reloaded = new History(file);
                if (result != null && reloaded.Runs[0].Overall != result.Overall) throw new Exception("history round trip");
                CaptureWindow(reloaded, "en", null, Path.Combine(dir, "window-en.png"));
                CaptureWindow(reloaded, "fr", null, Path.Combine(dir, "window-fr.png"));
                CaptureWindow(reloaded, "fr", new BenchmarkProgress { Category = Category.Graphics, Fraction = 0.5, CpuTemperature = 78, GpuTemperature = 71 }, Path.Combine(dir, "window-running.png"));
                CaptureWindow(reloaded, "en", null, Path.Combine(dir, "window-games-unavailable.png"), games: true);
                if (result != null)
                {
                    result.SoftwareGpu = false; // CI has no graphics card: show the layout with made-up graphics results
                    result.Gpu = "Example graphics card";
                    result.CpuThermal = new ThermalResult { MaxTemperature = 95, ThermalLimit = true, Episodes = 3, LimitedSeconds = 8.4 };
                    result.GpuThermal = new ThermalResult { MaxTemperature = 74, Slowdown = 0.09 };
                    CaptureWindow(history, "fr", null, Path.Combine(dir, "window-throttling.png"));
                    foreach (var m in Scoring.MetricsOf[Category.Graphics]) result[Category.Graphics].Metrics[m] = Scoring.Reference[m];
                    result.IsLaptop = true;
                    result.OnBattery = false;
                    result.Profile = PerformanceProfile.Eco;
                    result.ProfileSource = ProfileSource.Windows;
                    CaptureWindow(history, "fr", null, Path.Combine(dir, "window-profile-eco.png"), otherGpu: true);
                    result.IntegratedGpu = true;
                    result.Profile = PerformanceProfile.Custom;
                    result.ProfileSource = ProfileSource.Manufacturer;
                    CaptureWindow(history, "en", null, Path.Combine(dir, "window-profile-custom.png"));
                    result.IntegratedGpu = false;
                    result.Profile = PerformanceProfile.Standard;
                    result.CpuLimit = 3400;
                    CaptureWindow(history, "fr", null, Path.Combine(dir, "window-games.png"), games: true);
                    CaptureWindow(history, "fr", null, Path.Combine(dir, "window-games-full.png"), games: true, profile: PerformanceProfile.Full);
                    history.Add(new BenchmarkResult
                    {
                        Date = result.Date, IntegratedGpu = true, DurationSeconds = 95, Profile = PerformanceProfile.Full, ProfileSource = ProfileSource.Windows,
                        CpuThermal = new ThermalResult(), GpuThermal = new ThermalResult(),
                    });
                    history.Add(new BenchmarkResult { Date = result.Date });
                    CaptureWindow(history, "fr", null, Path.Combine(dir, "window-history.png"));
                }
            });

            // Set by CI, which runs the server on the same machine. Never the real one.
            string server = Environment.GetEnvironmentVariable("QUICKBENCHMARK_TEST_SERVER");
            if (result != null && !string.IsNullOrEmpty(server))
                Check("hall of fame", () =>
                {
                    // Here the graphics results are the made-up ones of the window pictures.
                    if (!HallOfFame.CanSend(result)) throw new Exception("this run cannot be sent");
                    string key = HallOfFame.NewKey();
                    var id = HallOfFame.SendAsync(server, result, "Élodie ★", key).GetAwaiter().GetResult().GetDouble("id");
                    var again = HallOfFame.SendAsync(server, result, "Élodie ★", key).GetAwaiter().GetResult().GetDouble("id");
                    if (!(id > 0) || again != id) throw new Exception("ids " + id + " and " + again);
                    if (HallOfFame.DeleteAsync(server, key).GetAwaiter().GetResult().GetDouble("deleted") != 1) throw new Exception("not deleted");
                });
            Check("optimizer", delegate
            {
                PowerTuner powerTuner = new PowerTuner(new WindowsPowerPlan(), Path.Combine(dir, "power-backup.json"));
                PowerSettings current2 = powerTuner.Current;
                Report.AppendLine("     power settings: " + current2);
                powerTuner.Apply(current2.With((current2.MinState == 5) ? 6u : 5u));
                powerTuner.Restore();
                if (!powerTuner.Current.Equals(current2))
                {
                    throw new Exception("not restored: " + powerTuner.Current);
                }
                List<HeatResult> result2 = HeatTest.RunAsync(new KeyValuePair<HeatPhase, int>[1]
                {
                    new KeyValuePair<HeatPhase, int>(HeatPhase.Both, 15)
                }, null, null, CancellationToken.None).GetAwaiter().GetResult();
                Report.AppendLine(HeatReport.Compose(DateTime.Now, current2, current2, result2));
                if (result2[0].Error != null)
                {
                    throw new Exception(result2[0].Error);
                }
                if (!result2[0].Samples.Any((HeatSample s) => s.CpuWork > 0.0) || !(result2[0].GpuWork > 0.0))
                {
                    throw new Exception("no load");
                }
                // The CI machine has no temperature: the search must say so and put the settings back.
                var search = LimitSearch.RunAsync(powerTuner, 85, null, null, () => { }, CancellationToken.None).GetAwaiter().GetResult();
                Report.AppendLine("     limit search: " + search.Outcome);
                if (search.Outcome == SearchOutcome.Running || !powerTuner.Current.Equals(current2)) throw new Exception("limit search");
            });
            Check("check-up", delegate
            {
                L.Apply("en");
                History history = new History(Path.Combine(dir, "none.json"));
                PcFacts pcFacts = PcReader.Read(history.Runs, new List<GameSession>());
                Report.AppendLine("     drives: " + string.Join(", ", pcFacts.Drives.Select(d => d.Letter + " " + (!d.HardDisk.HasValue ? "?" : d.HardDisk.Value ? "hard disk" : "SSD") + " " + d.FreeGb.ToString("0") + " GB free"))
                    + "; games: " + string.Join(", ", pcFacts.Games.Select(g => g.Name + " on " + g.Drive + " " + g.SizeGb?.ToString("0") + " GB"))
                    + "; memory modules: " + pcFacts.RamModules + " at " + pcFacts.RamMhz + "/" + pcFacts.RamRatedMhz
                    + "; screen " + pcFacts.ScreenHz + "/" + pcFacts.ScreenMaxHz + " Hz; startup: " + pcFacts.StartupPrograms
                    + "; driver: " + pcFacts.DriverDate + "; load: " + pcFacts.IdleLoad + " " + pcFacts.BusiestProgram);
                string[] array2 = new string[2] { "en", "fr" };
                foreach (string text2 in array2)
                {
                    L.Apply(text2);
                    List<Finding> list = Judge.Judgements(pcFacts, DateTime.Today);
                    foreach (Finding item in list)
                    {
                        Report.AppendLine("     " + item.Level.ToString() + ": " + item.Title + ". " + item.Detail);
                    }
                    var panel = new OptimizerPanel(Settings.Load(Path.Combine(dir, "none-settings.json")), new PowerTuner(new WindowsPowerPlan(), Path.Combine(dir, "power-backup.json")), history, () => false, delegate
                    {
                    });
                    using var window = new MainForm(new History(Path.Combine(dir, "results.json")), panel);
                    window.ShowOptimizer();
                    var tests = new TestLog(Path.Combine(dir, "tests-" + text2 + ".json"));
                    tests.Add(new TestRecord { Date = DateTime.Now, Kind = TestKind.HeatTest, Profile = PerformanceProfile.Standard, CpuLimit = 3600, MaxCpu = 91, MaxGpu = 78 });
                    tests.Add(new TestRecord
                    {
                        Date = DateTime.Now, Profile = PerformanceProfile.Full, Threshold = 85, Outcome = SearchOutcome.Found, Found = 3900,
                        Steps = Enumerable.Range(0, 9).Select(i => new Step { Limit = i == 0 ? 0 : 4700 - 100 * (uint)i, Mhz = 4650 - 95 * i, Temperature = 100 - 1.9 * i, Throttled = i < 2 }).ToList(),
                    });
                    foreach (OptimizerPanel.Tab value in Enum.GetValues(typeof(OptimizerPanel.Tab)))
                    {
                        panel.Preview(value, list, tests);
                        Application.DoEvents();
                        Save(window, Path.Combine(dir, "optimizer-" + value.ToString() + "-" + text2 + ".png"));
                    }
                    foreach (uint limit in new[] { 0u, 3900u })
                        panel.Preview(OptimizerPanel.Tab.Games, list, tests, new GameSession
                        {
                            Date = DateTime.Now, Minutes = 24, CpuLimit = limit, Profile = PerformanceProfile.Full, ProfileSource = ProfileSource.Windows, ScreenHz = 165,
                            Fps = 148, Median = 151, Low = 62, CpuC = 88, CpuMaxC = 100, CpuMhz = 4400, GpuC = 78, GpuLoad = 71, GpuWatts = 120, WorstMs = 180, Freezes = 9,
                        });
                    Application.DoEvents();
                    Save(window, Path.Combine(dir, "optimizer-recorded-" + text2 + ".png"));
                }
            });
            Check("nickname window", () =>
            {
                foreach (string language in new[] { "en", "fr" })
                {
                    L.Apply(language);
                    using (var form = new NicknameForm("BinaryRulez"))
                    {
                        form.Show();
                        Application.DoEvents();
                        Save(form, Path.Combine(dir, "nickname-" + language + ".png"));
                    }
                }
            });

            Report.AppendLine(_failures == 0 ? "PASSED" : "FAILED (" + _failures + ")");
            File.WriteAllText(Path.Combine(dir, "self-test.txt"), Report.ToString(), Encoding.UTF8);
            return _failures == 0 ? 0 : 1;
        }

        private static void Check(string name, Action action)
        {
            try
            {
                action();
                Report.AppendLine("OK   " + name);
            }
            catch (Exception ex)
            {
                _failures++;
                Report.AppendLine("FAIL " + name + ": " + ex);
            }
        }

        private static void CaptureGraphics(string dir)
        {
            using (var gpu = new GpuBenchmark(GpuBenchmark.FindAdapters().FirstOrDefault()))
            {
                Report.AppendLine("     adapter: " + gpu.AdapterName);
                foreach (bool scene in new[] { false, true })
                    using (var bmp = gpu.Capture(scene))
                    {
                        if (bmp.GetPixel(bmp.Width / 2, bmp.Height / 2) == bmp.GetPixel(bmp.Width / 3, bmp.Height / 3)) throw new Exception("blank picture");
                        bmp.Save(Path.Combine(dir, scene ? "gpu-scene.png" : "gpu-pixels.png"), ImageFormat.Png);
                    }
            }
        }

        private static void CaptureWindow(History history, string language, BenchmarkProgress? progress, string file, bool games = false, bool otherGpu = false, PerformanceProfile? profile = null)
        {
            L.Apply(language);
            using (var form = new MainForm(history, new OptimizerPanel(Settings.Load(file + ".settings"), new PowerTuner(new WindowsPowerPlan(), Path.Combine(Path.GetDirectoryName(file), "power-backup.json")),
                history, () => progress.HasValue, () => { })))
            {
                form.SetProgress(progress);
                if (otherGpu) form.SetOtherGpus(new[] { new GpuAdapter { Name = "Example integrated graphics", Integrated = true } });
                if (profile.HasValue) form.SetGamesProfile(profile.Value);
                if (games) form.ShowGames();
                else form.Show();
                Application.DoEvents();
                Save(form, file);
            }
        }

        private static void Save(Form form, string file)
        {
            using (var bmp = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(Point.Empty, form.Size));
                bmp.Save(file, ImageFormat.Png);
            }
        }
    }
}
