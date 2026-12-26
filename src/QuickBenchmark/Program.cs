using System;
using System.Drawing;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Setup;
using QuickBenchmark.UI;

namespace QuickBenchmark
{
    /// <summary>Command-line options. Without options, the exe installs itself unless it is the installed copy.</summary>
    internal sealed class Options
    {
        public bool Install, Uninstall, Quiet, Update, Installed, Updated, ReadProfile;
        public string SelfTestDir;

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
                    case "read-profile": o.ReadProfile = true; break;
                    case "self-test": o.SelfTestDir = i + 1 < args.Length ? args[++i] : "."; break;
                }
            }
            return o;
        }
    }

    internal static class Program
    {
        public static Icon AppIcon { get; private set; }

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
                if (options.ReadProfile)
                {
                    var profile = ProfileReader.ReadManufacturer();
                    return profile.HasValue ? ProfileReader.ExitCodeBase + (int)profile.Value : 1;
                }
                if (options.SelfTestDir != null) return SelfTest.Run(options.SelfTestDir);

                var settings = Settings.Load(AppInfo.SettingsFile);
                L.Apply(settings.Language);

                if (options.Uninstall) return Installer.Uninstall(options.Quiet);
                if (options.Install || !AppInfo.IsRunningInstalledCopy)
                    return Installer.Install(options.Quiet, launch: true, isUpdate: options.Update);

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
                if (!options.Quiet && options.SelfTestDir == null)
                    MessageBox.Show(L.T.Format(L.T.StartFailedFormat, ex.Message), AppInfo.Name,
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
