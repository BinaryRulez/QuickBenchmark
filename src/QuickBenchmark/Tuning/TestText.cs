using QuickBenchmark.Bench;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    /// <summary>Texts about the tests, for the window and the report.</summary>
    internal static class TestText
    {
        public static string Ghz(double? mhz) => mhz.HasValue ? (mhz.Value / 1000).ToString("0.0#", L.T.Culture) + " GHz" : "–";

        public static string Limit(uint? mhz) => mhz > 0 ? Ghz(mhz) : "–";

        /// <summary>"?" marks a profile that is only guessed from Windows.</summary>
        public static string Profile(PerformanceProfile? profile, ProfileSource source) =>
            !profile.HasValue ? "–" : L.T.Profiles[profile.Value] + (source == ProfileSource.Windows ? " ?" : "");

        public static string Name(TestRecord t) =>
            t.Kind == TestKind.LimitSearch ? L.Say("Recherche de limite", "Limit search") : L.Say("Test de chauffe", "Heat test");

        public static string Result(TestRecord t)
        {
            if (t.Kind == TestKind.HeatTest)
                return "max " + Degrees(t.MaxCpu) + L.Say(", carte ", ", card ") + Degrees(t.MaxGpu)
                    + (t.ThrottledSeconds >= 2 ? L.Say(", bridé ", ", held back ") + t.ThrottledSeconds.ToString("0") + " s" : "");
            string threshold = Degrees(t.Threshold);
            switch (t.Outcome)
            {
                case SearchOutcome.Found: return Ghz(t.Found) + L.Say(" pour rester sous ", " to stay below ") + threshold;
                case SearchOutcome.NotNeeded: return L.Say("Toujours sous ", "Always below ") + threshold;
                case SearchOutcome.TooHot: return L.Say("Jamais sous ", "Never below ") + threshold;
                case SearchOutcome.Ignored: return L.Say("Limite ignorée par le processeur", "Limit ignored by the processor");
                default: return L.Say("Température non lue", "Temperature not read");
            }
        }

        private static string Degrees(double? celsius) => (celsius?.ToString("0") ?? "–") + " °C";
    }
}
