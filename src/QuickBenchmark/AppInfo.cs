using System;
using System.IO;
using System.Reflection;

namespace QuickBenchmark
{
    /// <summary>Names, version and well-known paths of the application.</summary>
    internal static class AppInfo
    {
        public const string Name = "QuickBenchmark";
        public const string Publisher = "BinaryRulez";
        public const string RepoOwner = "BinaryRulez";
        public const string RepoName = "QuickBenchmark";
        public const string RepoUrl = "https://github.com/" + RepoOwner + "/" + RepoName;
        public const string HallOfFameUrl = "https://quickbenchmark.pages.dev";
        /// <summary>True: no update check and no update menu, so that the official release does not replace this version.</summary>
        public static readonly bool PersonalBuild = true;
        public const string ReleaseAssetName = Name + ".exe";

        /// <summary>Kernel object names: single instance, quit signal from the installer, "show the window" from a second launch.</summary>
        public const string MutexName = @"Local\" + Name;
        public const string QuitEventName = @"Local\" + Name + "-Quit";
        public const string ShowEventName = @"Local\" + Name + "-Show";

        public static Version Version
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }

        public static string VersionString => Version.ToString(3);

        private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        /// <summary>Per-user program folder: %LOCALAPPDATA%\Programs\QuickBenchmark.</summary>
        public static string InstallDir => Path.Combine(LocalAppData, "Programs", Name);
        public static string InstalledExe => Path.Combine(InstallDir, Name + ".exe");

        /// <summary>Per-user data folder: %LOCALAPPDATA%\QuickBenchmark (settings, results, log).</summary>
        public static string DataDir => Path.Combine(LocalAppData, Name);
        public static string SettingsFile => Path.Combine(DataDir, "config.json");
        public static string HistoryFile => Path.Combine(DataDir, "results.json");
        public static string LogFile => Path.Combine(DataDir, "error.log");
        public static string PowerBackupFile => Path.Combine(DataDir, "power-backup.json");
        public static string GamesFile => Path.Combine(DataDir, "games.json");
        public static string ReportFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), Name, "rapport-pc.md");

        public static string StartMenuShortcut =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk");

        public static string CurrentExe => Assembly.GetExecutingAssembly().Location;

        public static bool IsRunningInstalledCopy =>
            string.Equals(Path.GetFullPath(CurrentExe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);
    }
}
