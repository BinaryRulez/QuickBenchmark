using System;
using System.Collections.Generic;
using System.Globalization;
using QuickBenchmark.Bench;

namespace QuickBenchmark.Core
{
    /// <summary>All user-visible strings. One instance per language; compile-time checked.</summary>
    internal sealed class Strings
    {
        public CultureInfo Culture;

        // Menu
        public string MenuRun, MenuCancel, MenuOpen, MenuLanguage, MenuLanguageSystem, MenuCheckUpdates, MenuInstallUpdateFormat,
            MenuAboutFormat, MenuQuit;

        // Tray messages
        public string TooltipIdle, TooltipScoreFormat, TooltipRunningFormat;
        public string FinishedFormat, FinishedPartial, RunFailedFormat;
        public string InstalledFormat, UpdatedFormat, UpToDateFormat, UpdateAvailableFormat, UpdateCheckFailedFormat, UpdateDownloading, UpdateFailedFormat;
        public string UninstallConfirm, UninstallDone, StartFailedFormat;

        // Window
        public string Overall, Points, NoResult, IncompleteResult, RunningFormat, Run, RunAgain, Cancel, Copy, Copied, HistoryTitle, NotMeasuredFormat;
        public string HardwareFormat;     // {0} cpu, {1} threads, {2} gpu, {3} RAM
        public string SoftwareGpu, OnBattery, ReferenceNote;
        public string DateFormat;
        public string DurationFormat;     // {0} = "42 s" or "1 min 05 s"
        public Dictionary<Category, string> Categories;
        public Dictionary<Category, string> ShortCategories;
        /// <summary>{0} = value.</summary>
        public Dictionary<Metric, string> Metrics;

        public static readonly Strings En = new Strings
        {
            Culture = CultureInfo.GetCultureInfo("en-US"),
            MenuRun = "Run a quick benchmark",
            MenuCancel = "Stop the benchmark",
            MenuOpen = "Open Quick Benchmark",
            MenuLanguage = "Language",
            MenuLanguageSystem = "System default",
            MenuCheckUpdates = "Check for updates",
            MenuInstallUpdateFormat = "Install update v{0}",
            MenuAboutFormat = "Quick Benchmark {0} on GitHub",
            MenuQuit = "Quit",
            TooltipIdle = "Quick Benchmark",
            TooltipScoreFormat = "Quick Benchmark: {0:N0} points",
            TooltipRunningFormat = "Benchmark running: {0:0} %",
            FinishedFormat = "Overall score: {0:N0} points. Click for details.",
            FinishedPartial = "Benchmark finished, but one test failed. Click for details.",
            RunFailedFormat = "The benchmark failed: {0}",
            InstalledFormat = "Version {0} is installed. Right click the lightning bolt to run a benchmark.",
            UpdatedFormat = "Updated to version {0}.",
            UpToDateFormat = "Version {0} is up to date.",
            UpdateAvailableFormat = "Update available: v{0} (right click › Install update)",
            UpdateCheckFailedFormat = "Could not check for updates: {0}",
            UpdateDownloading = "Downloading the update…",
            UpdateFailedFormat = "Update failed: {0}",
            UninstallConfirm = "Uninstall Quick Benchmark and delete its settings and results?",
            UninstallDone = "Quick Benchmark has been uninstalled.",
            StartFailedFormat = "Quick Benchmark could not start: {0}",
            Overall = "Overall score",
            Points = "points",
            NoResult = "No benchmark yet. It takes about a minute.\nClose games and heavy apps first.",
            IncompleteResult = "Incomplete: one test failed",
            RunningFormat = "Testing: {0}",
            Run = "Run the benchmark",
            RunAgain = "Run again",
            Cancel = "Stop",
            Copy = "Copy results",
            Copied = "Copied",
            HistoryTitle = "History",
            NotMeasuredFormat = "Test failed: {0}",
            HardwareFormat = "{0} ({1} threads)  ·  {2}  ·  {3:0} GB RAM",
            SoftwareGpu = "No usable graphics card: rendered by the CPU",
            OnBattery = "Measured on battery: plug the PC in for its full speed",
            ReferenceNote = "1,000 points ≈ a mid-range PC (provisional estimate)",
            DateFormat = "MMM d, yyyy HH:mm",
            DurationFormat = "Test duration: {0}",
            Categories = new Dictionary<Category, string>
            {
                [Category.CpuSingle] = "CPU, one core",
                [Category.CpuMulti] = "CPU, all cores",
                [Category.Graphics] = "Graphics",
                [Category.Memory] = "Memory",
                [Category.Disk] = "Disk",
            },
            ShortCategories = new Dictionary<Category, string>
            {
                [Category.CpuSingle] = "1 core",
                [Category.CpuMulti] = "All cores",
                [Category.Graphics] = "Graphics",
                [Category.Memory] = "Memory",
                [Category.Disk] = "Disk",
            },
            Metrics = new Dictionary<Metric, string>
            {
                [Metric.Integer] = "Integer {0} MB/s",
                [Metric.FloatingPoint] = "Physics {0} M/s",
                [Metric.Compression] = "Compression {0} MB/s",
                [Metric.Sorting] = "Sorting {0} M/s",
                [Metric.IntegerMulti] = "Integer {0} MB/s",
                [Metric.FloatingPointMulti] = "Physics {0} M/s",
                [Metric.CompressionMulti] = "Compression {0} MB/s",
                [Metric.SortingMulti] = "Sorting {0} M/s",
                [Metric.GpuCompute] = "Compute {0} GFLOPS",
                [Metric.GpuPixels] = "Effects {0} fps",
                [Metric.GpuScene] = "3D scene {0} fps",
                [Metric.MemoryCopy] = "Copy {0} GB/s",
                [Metric.MemoryLatency] = "Latency {0} ns",
                [Metric.DiskRead] = "Read {0} MB/s",
                [Metric.DiskWrite] = "Write {0} MB/s",
                [Metric.DiskRandomRead] = "Random 4K read {0} MB/s",
            },
        };

        public static readonly Strings Fr = new Strings
        {
            Culture = CultureInfo.GetCultureInfo("fr-FR"),
            MenuRun = "Lancer un benchmark rapide",
            MenuCancel = "Arrêter le benchmark",
            MenuOpen = "Ouvrir Quick Benchmark",
            MenuLanguage = "Langue",
            MenuLanguageSystem = "Langue du système",
            MenuCheckUpdates = "Rechercher une mise à jour",
            MenuInstallUpdateFormat = "Installer la mise à jour v{0}",
            MenuAboutFormat = "Quick Benchmark {0} sur GitHub",
            MenuQuit = "Quitter",
            TooltipIdle = "Quick Benchmark",
            TooltipScoreFormat = "Quick Benchmark : {0:N0} points",
            TooltipRunningFormat = "Benchmark en cours : {0:0} %",
            FinishedFormat = "Score global : {0:N0} points. Clique pour voir le détail.",
            FinishedPartial = "Benchmark terminé, mais un test a échoué. Clique pour voir le détail.",
            RunFailedFormat = "Le benchmark a échoué : {0}",
            InstalledFormat = "La version {0} est installée. Clic droit sur l'éclair pour lancer un benchmark.",
            UpdatedFormat = "Mis à jour en version {0}.",
            UpToDateFormat = "La version {0} est à jour.",
            UpdateAvailableFormat = "Mise à jour disponible : v{0} (clic droit › Installer la mise à jour)",
            UpdateCheckFailedFormat = "Impossible de vérifier les mises à jour : {0}",
            UpdateDownloading = "Téléchargement de la mise à jour…",
            UpdateFailedFormat = "Échec de la mise à jour : {0}",
            UninstallConfirm = "Désinstaller Quick Benchmark et supprimer ses réglages et ses résultats ?",
            UninstallDone = "Quick Benchmark a été désinstallé.",
            StartFailedFormat = "Quick Benchmark n'a pas pu démarrer : {0}",
            Overall = "Score global",
            Points = "points",
            NoResult = "Aucun benchmark pour l'instant. Compte environ une minute.\nFerme d'abord les jeux et les applis lourdes.",
            IncompleteResult = "Incomplet : un test a échoué",
            RunningFormat = "Test en cours : {0}",
            Run = "Lancer le benchmark",
            RunAgain = "Relancer",
            Cancel = "Arrêter",
            Copy = "Copier les résultats",
            Copied = "Copié",
            HistoryTitle = "Historique",
            NotMeasuredFormat = "Test échoué : {0}",
            HardwareFormat = "{0} ({1} threads)  ·  {2}  ·  {3:0} Go de RAM",
            SoftwareGpu = "Pas de carte graphique utilisable : rendu fait par le processeur",
            OnBattery = "Mesuré sur batterie : branche le PC pour sa pleine vitesse",
            ReferenceNote = "1 000 points ≈ un PC de milieu de gamme (estimation provisoire)",
            DateFormat = "d MMM yyyy HH:mm",
            DurationFormat = "Durée du test : {0}",
            Categories = new Dictionary<Category, string>
            {
                [Category.CpuSingle] = "Processeur, un cœur",
                [Category.CpuMulti] = "Processeur, tous les cœurs",
                [Category.Graphics] = "Carte graphique",
                [Category.Memory] = "Mémoire",
                [Category.Disk] = "Disque",
            },
            ShortCategories = new Dictionary<Category, string>
            {
                [Category.CpuSingle] = "1 cœur",
                [Category.CpuMulti] = "Tous cœurs",
                [Category.Graphics] = "Graphique",
                [Category.Memory] = "Mémoire",
                [Category.Disk] = "Disque",
            },
            Metrics = new Dictionary<Metric, string>
            {
                [Metric.Integer] = "Entiers {0} Mo/s",
                [Metric.FloatingPoint] = "Physique {0} M/s",
                [Metric.Compression] = "Compression {0} Mo/s",
                [Metric.Sorting] = "Tri {0} M/s",
                [Metric.IntegerMulti] = "Entiers {0} Mo/s",
                [Metric.FloatingPointMulti] = "Physique {0} M/s",
                [Metric.CompressionMulti] = "Compression {0} Mo/s",
                [Metric.SortingMulti] = "Tri {0} M/s",
                [Metric.GpuCompute] = "Calcul {0} GFLOPS",
                [Metric.GpuPixels] = "Effets {0} i/s",
                [Metric.GpuScene] = "Scène 3D {0} i/s",
                [Metric.MemoryCopy] = "Copie {0} Go/s",
                [Metric.MemoryLatency] = "Latence {0} ns",
                [Metric.DiskRead] = "Lecture {0} Mo/s",
                [Metric.DiskWrite] = "Écriture {0} Mo/s",
                [Metric.DiskRandomRead] = "Lecture aléatoire 4K {0} Mo/s",
            },
        };

        public string Format(string format, params object[] args) => string.Format(Culture, format, args);

        /// <summary>"Copy 18.4 GB/s": one decimal below 100, none above.</summary>
        public string FormatMetric(Metric m, double value) => Format(Metrics[m], value.ToString(value < 100 ? "0.0" : "N0", Culture));
    }

    /// <summary>Holds the active language. Setting values: "auto" (system), "en", "fr".</summary>
    internal static class L
    {
        public static Strings T { get; private set; } = Strings.En;

        public static void Apply(string setting) => T = Resolve(setting, CultureInfo.CurrentUICulture);

        public static Strings Resolve(string setting, CultureInfo systemCulture)
        {
            switch ((setting ?? "auto").ToLowerInvariant())
            {
                case "en": return Strings.En;
                case "fr": return Strings.Fr;
                default:
                    return string.Equals(systemCulture?.TwoLetterISOLanguageName, "fr", StringComparison.OrdinalIgnoreCase)
                        ? Strings.Fr : Strings.En;
            }
        }
    }
}
