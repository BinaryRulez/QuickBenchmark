using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Games;
using QuickBenchmark.Setup;
using QuickBenchmark.Tuning;
using QuickBenchmark.UI;

namespace QuickBenchmark
{
    /// <summary>Command-line options. Without options, the exe installs itself unless it is the installed copy.</summary>
    internal sealed class Options
    {
        public bool Install, Uninstall, Quiet, Update, Installed, Updated, Trials, GameSensors;
        public string SelfTestDir, SensorPipe, FramesOf;

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant().TrimStart('-', '/'))
                {
                    case "install": o.Install = true; break;
                    case "uninstall": o.Uninstall = true; break;
                    case "quiet": case "silent": case "s": o.Quiet = true; break;
                    case "update": o.Update = true; break;
                    case "installed": o.Installed = true; break;
                    case "updated": o.Updated = true; break;
                    case "sensors": o.SensorPipe = i + 1 < args.Length ? args[++i] : ""; break;
                    case "game-sensors": o.GameSensors = true; o.SensorPipe = i + 1 < args.Length ? args[++i] : ""; break;
                    case "frames": o.FramesOf = i + 1 < args.Length ? args[++i] : ""; break;
                    case "trials": o.Trials = true; break;
                    case "self-test": o.SelfTestDir = i + 1 < args.Length ? args[++i] : "."; break;
                }
            }
            return o;
        }
    }

    internal static class Program
    {
        public static Icon AppIcon { get; private set; }

        private static int RunTrials(Settings settings)
        {
            if (HardwareInfo.OnBattery)
            {
                throw new InvalidOperationException("On battery");
            }
            PowerTuner powerTuner = new PowerTuner(new WindowsPowerPlan(), AppInfo.PowerBackupFile);
            powerTuner.EndTrials();
            List<Trial> trials = Optimizer.Candidates(powerTuner.Original, HardwareInfo.BaseMhz, powerTuner.HasBackup);
            bool refused;
            using (ElevatedSensors elevatedSensors = ((settings.UseAdministrator && ElevatedSensors.Useful) ? BenchmarkRunner.StartElevated(out refused) : null))
            {
                elevatedSensors?.WaitForValues();
                Optimizer.RunAsync(powerTuner, trials, elevatedSensors, delegate
                {
                }, delegate
                {
                }, CancellationToken.None).GetAwaiter().GetResult();
            }
            HeatReport.Save(AppInfo.ReportFile, HeatReport.Compose(DateTime.Now, powerTuner.Current, powerTuner.HasBackup ? powerTuner.Original : null, null, trials));
            return 0;
        }

        private static int CountFrames(string process)
        {
            string contents;
            try
            {
                int process2 = Siege.FindProcess(process) ?? throw new InvalidOperationException(process + " is not running");
                using FrameCounter frameCounter = new FrameCounter("Check")
                {
                    Process = process2
                };
                Thread.Sleep(10000);
                List<double> list = frameCounter.Take();
                contents = process + ": " + list.Count + " images, " + $"{GameSession.Rate(list):0.0} per second, 1 % low {GameSession.SlowRate(list):0.0}, longest {list.DefaultIfEmpty().Max():0} ms";
            }
            catch (Exception ex)
            {
                contents = ex.ToString();
            }
            File.WriteAllText(Path.Combine(AppInfo.DataDir, "frames.txt"), contents);
            return 0;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            LibLoader.Register();
            Log.FilePath = AppInfo.LogFile;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var options = Options.Parse(args);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { AppIcon = Icon.ExtractAssociatedIcon(AppInfo.CurrentExe); }
            catch { AppIcon = SystemIcons.Application; }

            try
            {
                if (options.SensorPipe != null) return ElevatedSensors.Serve(options.SensorPipe, options.GameSensors);
                if (options.FramesOf != null) return CountFrames(options.FramesOf);
                if (options.SelfTestDir != null) return SelfTest.Run(options.SelfTestDir);

                var settings = Settings.Load(AppInfo.SettingsFile);
                L.Apply(settings.Language);

                if (options.Uninstall) return Installer.Uninstall(options.Quiet);
                if (options.Install || !AppInfo.IsRunningInstalledCopy)
                    return Installer.Install(options.Quiet, launch: true, isUpdate: options.Update);

                if (options.Trials) return RunTrials(settings);

                using (var mutex = new Mutex(true, AppInfo.MutexName, out bool createdNew))
                {
                    if (!createdNew)
                    {
                        // Already running: a second launch (Start menu) opens its window.
                        if (EventWaitHandle.TryOpenExisting(AppInfo.ShowEventName, out var show)) using (show) show.Set();
                        return 0;
                    }
                    string notice = options.Installed ? L.T.Format(L.T.InstalledFormat, AppInfo.VersionString)
                        : options.Updated ? L.T.Format(L.T.UpdatedFormat, AppInfo.VersionString)
                        : null;
                    using (var app = new TrayApplication(settings, notice)) Application.Run(app);
                    GC.KeepAlive(mutex);
                }
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Fatal error", ex);
                if (!options.Quiet && options.SelfTestDir == null && options.SensorPipe == null)
                    MessageBox.Show(L.T.Format(L.T.StartFailedFormat, ex.Message), AppInfo.Name,
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
