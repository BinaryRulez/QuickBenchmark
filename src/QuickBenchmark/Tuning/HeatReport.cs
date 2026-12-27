using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using QuickBenchmark.Bench;
using QuickBenchmark.Checkup;
using QuickBenchmark.Core;
using QuickBenchmark.Games;

namespace QuickBenchmark.Tuning
{
    internal static class HeatReport
    {
        private static Dictionary<HeatPhase, string> Phases => new Dictionary<HeatPhase, string>
        {
            [HeatPhase.Idle] = L.Say("Repos", "Rest"),
            [HeatPhase.Cpu] = L.Say("Processeur seul", "Processor alone"),
            [HeatPhase.Gpu] = L.Say("Carte graphique seule", "Graphics card alone"),
            [HeatPhase.Both] = L.Say("Les deux ensemble", "Both together"),
            [HeatPhase.Game] = L.Say("Partie suivie", "Recorded game")
        };

        public static string Name(HeatPhase phase)
        {
            return Phases[phase];
        }

        public static string Compose(DateTime date, PowerSettings current, PowerSettings original, IReadOnlyList<HeatResult> test, IReadOnlyList<Trial> trials, HeatResult game = null, IReadOnlyList<Step> steps = null, IReadOnlyList<GameSession> games = null, IReadOnlyList<Finding> findings = null)
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.AppendLine(L.Say("# Rapport QuickBenchmark", "# QuickBenchmark report")).AppendLine();
            stringBuilder.AppendLine(L.Say("Pour Claude : mesures de chauffe de ce PC, à comparer aux rapports précédents.", "For Claude, or any assistant: check-up and heat measurements of this PC, to compare with earlier reports.")).AppendLine();
            stringBuilder.AppendLine(L.Say("- Date : ", "- Date: ") + date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            stringBuilder.AppendLine(L.Say("- Version : ", "- Version: ") + AppInfo.VersionString);
            stringBuilder.AppendLine(L.Say("- PC : ", "- PC: ") + HardwareInfo.Model + ", BIOS " + HardwareInfo.Bios);
            stringBuilder.AppendLine(L.Say("- Processeur : ", "- Processor: ") + HardwareInfo.Cpu + ", " + Environment.ProcessorCount + L.Say(" fils, base ", " threads, base ") + HardwareInfo.BaseMhz + " MHz");
            stringBuilder.AppendLine(L.Say("- Mémoire : ", "- Memory: ") + HardwareInfo.RamGb + L.Say(" Go", " GB"));
            stringBuilder.AppendLine(L.Say("- Windows : ", "- Windows: ") + HardwareInfo.Windows);
            stringBuilder.AppendLine(L.Say("- Alimentation : ", "- Power: ") + (HardwareInfo.OnBattery ? L.Say("batterie", "battery") : L.Say("secteur", "mains")));
            stringBuilder.AppendLine(L.Say("- Réglages actuels : ", "- Current settings: ") + current);
            stringBuilder.AppendLine(L.Say("- Réglages d'origine : ", "- Original settings: ") + (original?.ToString() ?? L.Say("inconnus, l'app n'a rien changé jusqu'ici", "unknown, the app has changed nothing so far"))).AppendLine();
            if (findings != null)
            {
                AddFindings(stringBuilder, findings);
            }
            if (games != null && games.Count > 0)
            {
                AddGames(stringBuilder, games);
            }
            if (game != null)
            {
                AddMinutes(stringBuilder, game);
                AddTest(stringBuilder, L.Say("Dernière partie suivie", "Last recorded game"), new HeatResult[1] { game });
            }
            if (test != null)
            {
                AddTest(stringBuilder, L.Say("Test de chauffe", "Heat test"), test);
            }
            if (steps != null)
            {
                AddSteps(stringBuilder, steps);
            }
            if (trials != null)
            {
                AddTrials(stringBuilder, trials);
            }
            stringBuilder.AppendLine(L.Say("« – » : non mesuré. Les moyennes portent sur la seconde moitié de chaque phase, PC chaud.", "“–”: not measured. The averages cover the second half of each phase, once the PC is warm."));
            return stringBuilder.ToString();
        }

        internal static void AddFindings(StringBuilder sb, IReadOnlyList<Finding> findings)
        {
            sb.AppendLine(L.Say("## Bilan", "## Check-up")).AppendLine();
            sb.AppendLine(Judge.Verdict(findings)).AppendLine();
            foreach (Finding finding in findings)
            {
                sb.AppendLine("- " + ((finding.Level == Level.Bad) ? L.Say("PROBLÈME", "PROBLEM") : ((finding.Level == Level.Warning) ? L.Say("À AMÉLIORER", "TO IMPROVE") : "OK")) + " · " + finding.Title + ((finding.Detail == null) ? "" : (". " + finding.Detail)));
            }
            sb.AppendLine();
        }

        internal static void AddGames(StringBuilder sb, IReadOnlyList<GameSession> games)
        {
            sb.AppendLine(L.Say("## Parties enregistrées", "## Recorded games")).AppendLine();
            sb.AppendLine(L.Say("Seulement quand le jeu est à l'écran, menus compris. « 1 % lent » : 99 % des images vont au moins à cette vitesse.", "Only while the game is on screen, menus included. “1 % low”: 99 % of the images come at least this fast.")).AppendLine();
            sb.AppendLine(L.Say("| Date | Limite CPU MHz | Minutes | Images/s | 1 % lent | CPU °C moy. | CPU °C max | CPU MHz | GPU °C | GPU occupé % | GPU W | Jeu | Images figées > 0,1 s | Pire image ms |", "| Date | CPU limit MHz | Minutes | Images/s | 1 % low | CPU °C mean | CPU °C max | CPU MHz | GPU °C | GPU busy % | GPU W | Game | Freezes > 0.1 s | Worst image ms |"));
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (GameSession game in games)
            {
                sb.AppendLine("| " + string.Join(" | ", game.Date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), (game.CpuLimit == 0) ? L.Say("aucune", "none") : game.CpuLimit.ToString(CultureInfo.InvariantCulture), Text(game.Minutes), Text(game.Fps), Text(game.Low), Text(game.CpuC), Text(game.CpuMaxC), Text(game.CpuMhz), Text(game.GpuC), Text(game.GpuLoad), Text(game.GpuWatts), game.Game, game.Freezes.ToString(CultureInfo.InvariantCulture), Text(game.WorstMs)) + " |");
            }
            GameSession gameSession = games[games.Count - 1];
            sb.AppendLine().AppendLine(L.Say("### Conseils après la dernière partie", "### Advice after the last game")).AppendLine();
            foreach (string item in gameSession.Advice())
            {
                sb.AppendLine("- " + item);
            }
            string text = gameSession.Compare(GameSession.Before(games, gameSession));
            if (text != null)
            {
                sb.AppendLine("- " + text);
            }
            sb.AppendLine().AppendLine(L.Say("### Réglages du jeu, dernière partie", "### Game settings, last game")).AppendLine();
            sb.AppendLine((gameSession.Settings.Count == 0) ? L.Say("Fichier non lu.", "Not known for this game.") : string.Join(", ", gameSession.Settings.Select((KeyValuePair<string, string> s) => s.Key + "=" + s.Value))).AppendLine();
        }

        private static void AddMinutes(StringBuilder sb, HeatResult game)
        {
            sb.AppendLine(L.Say("## Dernière partie, minute par minute", "## Last game, minute by minute")).AppendLine();
            sb.AppendLine(L.Say("| Minute | À l'écran | Images/s | 1 % lent | Pire image ms | CPU °C | CPU MHz | GPU °C | GPU occupé % |", "| Minute | On screen | Images/s | 1 % low | Worst image ms | CPU °C | CPU MHz | GPU °C | GPU busy % |")).AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (IGrouping<int, HeatSample> item in from s in game.Samples
                group s by (int)(s.Seconds - game.Samples[0].Seconds) / 60)
            {
                IGrouping<int, HeatSample> minute = item;
                List<HeatSample> list = minute.Where((HeatSample s) => s.OnScreen).ToList();
                List<double> list2 = GameSession.Times(list);
                sb.AppendLine("| " + string.Join(" | ", (minute.Key + 1).ToString(CultureInfo.InvariantCulture), Percent((double)list.Count / (double)minute.Count()), Text(GameSession.Rate(list2)), Text(GameSession.SlowRate(list2)), Text((list2.Count > 0) ? new double?(list2.Max()) : null), Text(Mean((HeatSample s) => s.Sensors.Cpu)), Text(Mean((HeatSample s) => s.CpuMhz)), Text(Mean((HeatSample s) => s.Sensors.Gpu)), Text(Mean((HeatSample s) => s.Sensors.GpuLoad))) + " |");
                double? Mean(Func<HeatSample, double?> value)
                {
                    return minute.Select(value).Average();
                }
            }
            sb.AppendLine();
        }

        private static void AddTest(StringBuilder sb, string title, IReadOnlyList<HeatResult> test)
        {
            sb.AppendLine("## " + title).AppendLine();
            Header(sb, "Phase");
            foreach (HeatResult item in test)
            {
                Row(sb, Phases[item.Phase], item);
            }
            sb.AppendLine();
            foreach (HeatResult item2 in test.Where((HeatResult r) => r.Error != null))
            {
                sb.AppendLine(L.Say("Erreur graphique, ", "Graphics error, ") + Phases[item2.Phase] + " : " + item2.Error).AppendLine();
            }
            AddSamples(sb, test.Select((HeatResult r) => new KeyValuePair<string, HeatResult>(r.Phase.ToString(), r)));
        }

        private static void AddSamples(StringBuilder sb, IEnumerable<KeyValuePair<string, HeatResult>> results)
        {
            sb.AppendLine(L.Say("### Une mesure toutes les 10 secondes", "### One reading every 10 seconds")).AppendLine();
            sb.AppendLine("```csv").AppendLine(L.Say("phase,secondes,cpu_c,cpu_mhz,cpu_travail,gpu_c,gpu_mhz,gpu_w,ventilateur_cpu,ventilateur_gpu,autres_programmes_pct", "phase,seconds,cpu_c,cpu_mhz,cpu_work,gpu_c,gpu_mhz,gpu_w,cpu_fan,gpu_fan,other_programs_pct"));
            foreach (KeyValuePair<string, HeatResult> result in results)
            {
                foreach (HeatSample item in result.Value.Samples.Where((HeatSample s, int i) => i % 10 == 0))
                {
                    sb.AppendLine(string.Join(",", result.Key, Raw(item.Seconds), Raw(item.Sensors.Cpu), Raw(item.CpuMhz), Raw(item.CpuWork), Raw(item.Sensors.Gpu), Raw(item.Sensors.GpuMhz), Raw(item.Sensors.GpuWatts), Raw(item.Sensors.CpuFan), Raw(item.Sensors.GpuFan), Raw(100.0 * item.Others)));
                }
            }
            sb.AppendLine("```").AppendLine();
        }

        private static void AddSteps(StringBuilder sb, IReadOnlyList<Step> steps)
        {
            sb.AppendLine(L.Say("## Paliers de fréquence, processeur à fond", "## Frequency steps, processor at full load")).AppendLine();
            sb.AppendLine(L.Say("| Limite MHz | MHz réels | CPU °C | Ventil. CPU | Travail CPU/s | Limite atteinte | Perturbé |", "| Limit MHz | Real MHz | CPU °C | CPU fan | CPU work/s | Limit reached | Disturbed |")).AppendLine("|---|---|---|---|---|---|---|");
            foreach (Step step in steps)
            {
                sb.AppendLine("| " + string.Join(" | ", step.Limit.ToString(CultureInfo.InvariantCulture), Text(step.Mhz), Text(step.Temperature), Text(step.Result.WarmMean((HeatSample x) => x.Sensors.CpuFan)), Text(step.Result.WarmMean((HeatSample x) => x.CpuWork)), (!step.Reached.HasValue) ? "–" : (step.Reached.Value ? L.Say("oui", "yes") : L.Say("non", "no")), step.Result.Disturbed ? L.Say("oui", "yes") : L.Say("non", "no")) + " |");
            }
            sb.AppendLine();
            int[] array = new int[3] { 80, 85, 90 };
            for (int i = 0; i < array.Length; i++)
            {
                int num = array[i];
                string text = num.ToString();
                string text2 = L.Say(" °C ou plus à partir de : ", " °C or more from: ");
                uint? num2 = Staircase.HotFrom(steps, num);
                sb.AppendLine("- " + text + text2 + (num2.HasValue ? (num2.GetValueOrDefault() + " MHz") : L.Say("jamais", "never")));
            }
            sb.AppendLine();
        }

        private static void AddTrials(StringBuilder sb, IReadOnlyList<Trial> trials)
        {
            sb.AppendLine(L.Say("## Comparaison des réglages, processeur et carte graphique ensemble", "## Settings compared, processor and graphics card together")).AppendLine();
            Header(sb, L.Say("Réglage", "Setting"));
            foreach (Trial item in trials.Where((Trial t) => t.Result != null))
            {
                Row(sb, item.Name + " (" + item.Settings?.ToString() + ")", item.Result);
            }
            Trial trial = Optimizer.Recommend(trials);
            sb.AppendLine().AppendLine(L.Say("Conseillé : ", "Recommended: ") + ((trial == null) ? (L.Say("impossible à dire, ", "cannot say, ") + (Optimizer.Problem(trials) ?? L.Say("mesures incomplètes", "incomplete measurements"))) : trial.Name)).AppendLine();
            sb.AppendLine(L.Say("Au repos avant chaque essai (dernières secondes) :", "At rest before each trial (last seconds):")).AppendLine();
            foreach (Trial item2 in trials.Where((Trial t) => t.Idle != null))
            {
                sb.AppendLine("- " + item2.Name + " : " + Text(item2.Idle.WarmMean((HeatSample s) => s.Sensors.Cpu)) + " °C, " + Text(item2.Idle.WarmMean((HeatSample s) => s.CpuMhz)) + " MHz");
            }
            sb.AppendLine();
            AddSamples(sb, trials.Where((Trial t) => t.Result != null).Select((Trial t, int i) => new KeyValuePair<string, HeatResult>(L.Say("essai", "trial") + (i + 1), t.Result)));
        }

        private static void Header(StringBuilder sb, string first)
        {
            sb.AppendLine("| " + first + L.Say(" | CPU °C moy. | CPU °C max | CPU MHz | Travail CPU/s | Perte de vitesse CPU | GPU °C | GPU MHz | GPU W | Travail GPU | Limite GPU | Ventil. CPU |", " | CPU °C mean | CPU °C max | CPU MHz | CPU work/s | CPU speed lost | GPU °C | GPU MHz | GPU W | GPU work | GPU limit | CPU fan |"));
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
        }

        private static void Row(StringBuilder sb, string name, HeatResult r)
        {
            int num = Math.Max(1, r.Warm.Count());
            string text = Percent((double)r.Warm.Count((HeatSample s) => s.Sensors.GpuThermalLimit) / (double)num) + L.Say(" chaleur, ", " heat, ") + Percent((double)r.Warm.Count((HeatSample s) => s.Sensors.GpuPowerLimit) / (double)num) + L.Say(" puissance", " power");
            sb.AppendLine("| " + string.Join(" | ", name, Text(r.WarmMean((HeatSample s) => s.Sensors.Cpu)), Text(r.Max((HeatSample s) => s.Sensors.Cpu)), Text(r.WarmMean((HeatSample s) => s.CpuMhz)), Text(r.WarmMean((HeatSample s) => s.CpuWork)), r.CpuSlowdown.HasValue ? Percent(r.CpuSlowdown.Value) : "–", Text(r.WarmMean((HeatSample s) => s.Sensors.Gpu)), Text(r.WarmMean((HeatSample s) => s.Sensors.GpuMhz)), Text(r.WarmMean((HeatSample s) => s.Sensors.GpuWatts)), Text(r.GpuWork), text, Text(r.WarmMean((HeatSample s) => s.Sensors.CpuFan))) + " |");
        }

        private static string Percent(double v)
        {
            return (100.0 * v).ToString("0", CultureInfo.InvariantCulture) + " %";
        }

        private static string Text(double? v)
        {
            return v?.ToString("0", CultureInfo.InvariantCulture) ?? "–";
        }

        private static string Raw(double? v)
        {
            return v?.ToString("0.#", CultureInfo.InvariantCulture) ?? "";
        }

        public static void Save(string path, string report)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
    }
}
