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
        public string MenuRun, MenuCancel, MenuOpen, MenuGames, MenuAdministrator, AdministratorRefused, MenuLanguage, MenuLanguageSystem, MenuCheckUpdates, MenuInstallUpdateFormat,
            MenuAboutFormat, MenuQuit;

        // Hall of Fame
        public string HallOfFame, HallOfFameSend, HallOfFameSending, HallOfFameView, HallOfFameSent, HallOfFameFailedFormat, HallOfFameLimit, HallOfFameOffline,
            HallOfFameNickname, HallOfFameExplanation, HallOfFameConfirm, CancelDialog, MenuHallOfFame, MenuNickname;

        // Tray messages
        public string TooltipIdle, TooltipScoreFormat, TooltipRunningFormat;
        public string FinishedFormat, FinishedPartial, RunFailedFormat;
        public string InstalledFormat, UpdatedFormat, UpToDateFormat, UpdateAvailableFormat, UpdateCheckFailedFormat, UpdateDownloading, UpdateFailedFormat;
        public string UninstallConfirm, UninstallDone, StartFailedFormat;

        // Window
        public string Overall, Points, NoResult, IncompleteResult, RunningFormat, Run, RunAgain, Cancel, Copy, Copied, HistoryTitle, NotMeasuredFormat;
        public string HardwareFormat;     // {0} cpu, {1} threads, {2} gpu, {3} RAM
        public string SoftwareGpu, OnBattery, ReferenceNote;
        public string TabScores, TabGames, GamesTitle, GamesNote, GamesUnavailable;
        public string DateFormat;
        public Dictionary<Quality, string> Qualities;
        // Temperatures: {0} = degrees or percentage
        public string CpuTemperatureFormat, GpuTemperatureFormat, TemperatureUnknown, MaxTemperaturesFormat;
        public string NoThrottling, CpuThrottling, GpuThrottling, CpuSlowdownFormat, GpuSlowdownFormat;
        /// <summary>{0} = number of times, {1} = seconds.</summary>
        public string ThrottlingOnceFormat, ThrottlingTimesFormat;
        /// <summary>{0} = percentage.</summary>
        public string ThrottlingSlowdownFormat;
        public string ThrottlingEffect;
        public string HistoryProfile, HistoryDuration, HistoryThrottling, HistoryOverall, Yes;
        // Several graphics chips: {0} = name
        public string TestIntegrated, TestOtherGpuFormat, IntegratedGpuFormat, OtherGpusFormat, IntegratedRun, GainIntegratedNote;
        // Performance profiles: {0} = profile
        public string ProfileFormat, ProfileUnknown, ProfileFromWindows, ProfileByUser, ProfileCustomNote, ProfileBatteryNote, ProfileFastestNote;
        /// <summary>{0} = profile, {1} = processor, {2} = graphics card.</summary>
        public string GainFormat;
        /// <summary>{0} = profile.</summary>
        public string TestedProfileFormat;
        public string FpsTested, FpsMeasured, FpsEstimated;
        public string GainsTypical, GainsMeasured, GainRange;
        public Dictionary<PerformanceProfile, string> Profiles;
        public string CpuLimitFormat;     // {0} = "3.4 GHz"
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
            MenuOpen = "Open QuickBenchmark",
            MenuGames = "Game FPS estimates",
            MenuAdministrator = "Read the CPU temperature and profile (administrator)",
            AdministratorRefused = "No CPU temperature without administrator rights. You can turn it back on in the menu.",
            CpuTemperatureFormat = "CPU {0}",
            GpuTemperatureFormat = "graphics {0}",
            TemperatureUnknown = "not reported",
            MaxTemperaturesFormat = "Highest temperatures: {0}, {1}",
            NoThrottling = "No throttling detected",
            CpuThrottling = "Thermal throttling: CPU",
            GpuThrottling = "Thermal throttling: graphics card",
            CpuSlowdownFormat = "CPU {0:0} % slower at the end (heat or power limit)",
            GpuSlowdownFormat = "Graphics {0:0} % slower at the end (heat or power limit)",
            ThrottlingOnceFormat = "once, {1:0} s",
            ThrottlingTimesFormat = "{0} times, {1:0} s in all",
            ThrottlingSlowdownFormat = "{0:0} % slower at the end",
            ThrottlingEffect = "This lowers the scores.",
            HistoryProfile = "Profile",
            HistoryDuration = "Duration",
            HistoryThrottling = "Throttling",
            HistoryOverall = "Overall",
            Yes = "yes",
            TestIntegrated = "Test the integrated graphics",
            TestOtherGpuFormat = "Test {0}",
            IntegratedGpuFormat = "{0} (integrated)",
            OtherGpusFormat = "Other graphics chip, not tested: {0}",
            IntegratedRun = "integrated",
            GainIntegratedNote = "Run the test in each profile to measure the gain",
            ProfileFormat = "Profile: {0}",
            ProfileUnknown = "unknown",
            ProfileFromWindows = "from Windows, please check",
            ProfileByUser = "set by you",
            ProfileCustomNote = "Custom profile: no estimate possible",
            ProfileBatteryNote = "On battery: plug in for an estimate",
            ProfileFastestNote = "Already the fastest profile",
            GainFormat = "{0}: CPU {1}, graphics {2}",
            TestedProfileFormat = "{0} (tested)",
            FpsTested = "Profile used during the test",
            FpsMeasured = "From your last test in this profile",
            FpsEstimated = "Gain estimated from other laptops",
            GainsTypical = "Possible gains, estimated from published tests of other laptops",
            GainsMeasured = "measured on this PC",
            GainRange = "{0} to {1}",
            Profiles = new Dictionary<PerformanceProfile, string>
            {
                [PerformanceProfile.Eco] = "Eco",
                [PerformanceProfile.Standard] = "Standard",
                [PerformanceProfile.Full] = "Full power",
                [PerformanceProfile.Custom] = "Custom",
            },
            HallOfFame = "Hall of Fame",
            HallOfFameSend = "Send to Hall of Fame",
            HallOfFameSending = "Sending…",
            HallOfFameView = "View the Hall of Fame",
            HallOfFameSent = "Your result is in the Hall of Fame.",
            HallOfFameFailedFormat = "The result was not sent: {0}",
            HallOfFameLimit = "too many results sent, try again later",
            HallOfFameOffline = "the Hall of Fame did not answer, try again later",
            HallOfFameNickname = "Nickname, public (optional)",
            HallOfFameExplanation = "Your result will be public on quickbenchmark.pages.dev, with your PC model, processor, graphics card, memory size, profile and temperatures.\n\nYour Windows name and files are never sent. You can delete your results on that page at any time.",
            HallOfFameConfirm = "OK",
            CancelDialog = "Cancel",
            MenuHallOfFame = "Hall of Fame",
            MenuNickname = "Hall of Fame nickname…",
            MenuLanguage = "Language",
            MenuLanguageSystem = "System default",
            MenuCheckUpdates = "Check for updates",
            MenuInstallUpdateFormat = "Install update v{0}",
            MenuAboutFormat = "QuickBenchmark {0} on GitHub",
            MenuQuit = "Quit",
            TooltipIdle = "QuickBenchmark",
            TooltipScoreFormat = "QuickBenchmark: {0:N0} points",
            TooltipRunningFormat = "Benchmark running: {0:0} %",
            FinishedFormat = "Overall score: {0:N0} points. Click for details.",
            FinishedPartial = "Benchmark finished, but one test failed. Click for details.",
            RunFailedFormat = "The benchmark failed: {0}",
            InstalledFormat = "Version {0} is installed. Right click the flexed arm to run a benchmark.",
            UpdatedFormat = "Updated to version {0}.",
            UpToDateFormat = "Version {0} is up to date.",
            UpdateAvailableFormat = "Update available: v{0} (right click › Install update)",
            UpdateCheckFailedFormat = "Could not check for updates: {0}",
            UpdateDownloading = "Downloading the update…",
            UpdateFailedFormat = "Update failed: {0}",
            UninstallConfirm = "Uninstall QuickBenchmark and delete its settings and results?",
            UninstallDone = "QuickBenchmark has been uninstalled.",
            StartFailedFormat = "QuickBenchmark could not start: {0}",
            Overall = "Overall score",
            Points = "points",
            NoResult = "No benchmark yet. It takes about a minute.\nClose games and heavy apps first.",
            IncompleteResult = "Incomplete: one test failed",
            RunningFormat = "Testing: {0}",
            Run = "Run the benchmark",
            RunAgain = "Run again",
            Cancel = "Stop",
            Copy = "Copy",
            Copied = "Copied",
            HistoryTitle = "History",
            NotMeasuredFormat = "Test failed: {0}",
            HardwareFormat = "{0} ({1} threads)  ·  {2}  ·  {3:0} GB RAM",
            SoftwareGpu = "No usable graphics card: rendered by the CPU",
            OnBattery = "Measured on battery: plug the PC in for its full speed",
            ReferenceNote = "1,000 points ≈ a mid-range PC (provisional estimate)",
            TabScores = "Scores",
            TabGames = "Games",
            GamesTitle = "Estimated FPS in games",
            GamesNote = "Estimated from your scores, about ±30 %. No game was run. Without ray tracing, DLSS or FSR.",
            GamesUnavailable = "Run a complete benchmark on a PC with a graphics card to see the estimates.",
            DateFormat = "MMM d, yyyy HH:mm",
            Qualities = new Dictionary<Quality, string> { [Quality.Medium] = "Medium quality", [Quality.Maximum] = "Maximum quality" },
            CpuLimitFormat = "Processor limited to {0}",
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
            MenuOpen = "Ouvrir QuickBenchmark",
            MenuGames = "Estimation des FPS en jeu",
            MenuAdministrator = "Lire la température du processeur et le profil (administrateur)",
            AdministratorRefused = "Pas de température du processeur sans droits administrateur. Tu peux la réactiver dans le menu.",
            CpuTemperatureFormat = "processeur {0}",
            GpuTemperatureFormat = "carte graphique {0}",
            TemperatureUnknown = "non disponible",
            MaxTemperaturesFormat = "Températures max : {0}, {1}",
            NoThrottling = "Pas de throttling détecté",
            CpuThrottling = "Thermal throttling : processeur",
            GpuThrottling = "Thermal throttling : carte graphique",
            CpuSlowdownFormat = "Processeur ralenti de {0:0} % en fin de test (chaleur ou limite de puissance)",
            GpuSlowdownFormat = "Carte graphique ralentie de {0:0} % en fin de test (chaleur ou limite de puissance)",
            ThrottlingOnceFormat = "1 fois, {1:0} s",
            ThrottlingTimesFormat = "{0} fois, {1:0} s au total",
            ThrottlingSlowdownFormat = "ralenti de {0:0} % en fin de test",
            ThrottlingEffect = "Cela réduit les scores.",
            HistoryProfile = "Profil",
            HistoryDuration = "Durée",
            HistoryThrottling = "Throttling",
            HistoryOverall = "Global",
            Yes = "oui",
            TestIntegrated = "Tester le chipset intégré",
            TestOtherGpuFormat = "Tester {0}",
            IntegratedGpuFormat = "{0} (intégré)",
            OtherGpusFormat = "Autre chipset graphique, non testé : {0}",
            IntegratedRun = "intégré",
            GainIntegratedNote = "Lance le test dans chaque profil pour mesurer le gain",
            ProfileFormat = "Profil : {0}",
            ProfileUnknown = "inconnu",
            ProfileFromWindows = "d'après Windows, à vérifier",
            ProfileByUser = "indiqué par toi",
            ProfileCustomNote = "Profil personnalisé : aucune estimation possible",
            ProfileBatteryNote = "Sur batterie : branche le PC pour une estimation",
            ProfileFastestNote = "Déjà le profil le plus rapide",
            GainFormat = "{0} : processeur {1}, graphique {2}",
            TestedProfileFormat = "{0} (testé)",
            FpsTested = "Profil utilisé pendant le test",
            FpsMeasured = "D'après ton dernier test dans ce profil",
            FpsEstimated = "Écart estimé d'après d'autres laptops",
            GainsTypical = "Gains possibles, estimés d'après des tests publiés sur d'autres laptops",
            GainsMeasured = "mesuré sur ce PC",
            GainRange = "{0} à {1}",
            Profiles = new Dictionary<PerformanceProfile, string>
            {
                [PerformanceProfile.Eco] = "Éco",
                [PerformanceProfile.Standard] = "Standard",
                [PerformanceProfile.Full] = "Full power",
                [PerformanceProfile.Custom] = "Personnalisé",
            },
            HallOfFame = "Hall of Fame",
            HallOfFameSend = "Envoyer au Hall of Fame",
            HallOfFameSending = "Envoi…",
            HallOfFameView = "Voir le Hall of Fame",
            HallOfFameSent = "Ton résultat est dans le Hall of Fame.",
            HallOfFameFailedFormat = "Le résultat n'a pas été envoyé : {0}",
            HallOfFameLimit = "trop de résultats envoyés, réessaie plus tard",
            HallOfFameOffline = "le Hall of Fame ne répond pas, réessaie plus tard",
            HallOfFameNickname = "Pseudo, public (facultatif)",
            HallOfFameExplanation = "Ton résultat sera public sur quickbenchmark.pages.dev, avec le modèle de ton PC, le processeur, la carte graphique, la quantité de mémoire, le profil et les températures.\n\nTon nom Windows et tes fichiers ne sont jamais envoyés. Tu peux supprimer tes résultats sur cette page à tout moment.",
            HallOfFameConfirm = "OK",
            CancelDialog = "Annuler",
            MenuHallOfFame = "Hall of Fame",
            MenuNickname = "Pseudo du Hall of Fame…",
            MenuLanguage = "Langue",
            MenuLanguageSystem = "Langue du système",
            MenuCheckUpdates = "Rechercher une mise à jour",
            MenuInstallUpdateFormat = "Installer la mise à jour v{0}",
            MenuAboutFormat = "QuickBenchmark {0} sur GitHub",
            MenuQuit = "Quitter",
            TooltipIdle = "QuickBenchmark",
            TooltipScoreFormat = "QuickBenchmark : {0:N0} points",
            TooltipRunningFormat = "Benchmark en cours : {0:0} %",
            FinishedFormat = "Score global : {0:N0} points. Clique pour voir le détail.",
            FinishedPartial = "Benchmark terminé, mais un test a échoué. Clique pour voir le détail.",
            RunFailedFormat = "Le benchmark a échoué : {0}",
            InstalledFormat = "La version {0} est installée. Clic droit sur le bras musclé pour lancer un benchmark.",
            UpdatedFormat = "Mis à jour en version {0}.",
            UpToDateFormat = "La version {0} est à jour.",
            UpdateAvailableFormat = "Mise à jour disponible : v{0} (clic droit › Installer la mise à jour)",
            UpdateCheckFailedFormat = "Impossible de vérifier les mises à jour : {0}",
            UpdateDownloading = "Téléchargement de la mise à jour…",
            UpdateFailedFormat = "Échec de la mise à jour : {0}",
            UninstallConfirm = "Désinstaller QuickBenchmark et supprimer ses réglages et ses résultats ?",
            UninstallDone = "QuickBenchmark a été désinstallé.",
            StartFailedFormat = "QuickBenchmark n'a pas pu démarrer : {0}",
            Overall = "Score global",
            Points = "points",
            NoResult = "Aucun benchmark pour l'instant. Compte environ une minute.\nFerme d'abord les jeux et les applis lourdes.",
            IncompleteResult = "Incomplet : un test a échoué",
            RunningFormat = "Test en cours : {0}",
            Run = "Lancer le benchmark",
            RunAgain = "Relancer",
            Cancel = "Arrêter",
            Copy = "Copier",
            Copied = "Copié",
            HistoryTitle = "Historique",
            NotMeasuredFormat = "Test échoué : {0}",
            HardwareFormat = "{0} ({1} threads)  ·  {2}  ·  {3:0} Go de RAM",
            SoftwareGpu = "Pas de carte graphique utilisable : rendu fait par le processeur",
            OnBattery = "Mesuré sur batterie : branche le PC pour sa pleine vitesse",
            ReferenceNote = "1 000 points ≈ un PC de milieu de gamme (estimation provisoire)",
            TabScores = "Scores",
            TabGames = "Jeux",
            GamesTitle = "FPS estimés en jeu",
            GamesNote = "Estimé d'après tes scores, à environ ±30 %. Aucun jeu n'est lancé. Sans ray tracing, DLSS ni FSR.",
            GamesUnavailable = "Lance un benchmark complet sur un PC avec carte graphique pour voir les estimations.",
            DateFormat = "d MMM yyyy HH:mm",
            Qualities = new Dictionary<Quality, string> { [Quality.Medium] = "Qualité moyenne", [Quality.Maximum] = "Qualité maximale" },
            CpuLimitFormat = "Processeur limité à {0}",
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

        public static string Say(string french, string english) => T == Strings.Fr ? french : english;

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
