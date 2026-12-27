using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Tuning;

namespace QuickBenchmark.Games
{
    internal sealed class GameSession
    {
        public DateTime Date;

        public string Game = "Rainbow Six Siege";

        public string Process = "RainbowSix";

        public bool? OnHardDisk;

        public int? ScreenHz;

        public uint CpuLimit;

        /// <summary>Null on a desktop PC, when unknown, or for games recorded before version 2.2.</summary>
        public PerformanceProfile? Profile;

        public ProfileSource ProfileSource;

        public double Minutes;

        public double? Fps;

        public double? Low;

        public double? CpuC;

        public double? CpuMaxC;

        public double? CpuMhz;

        public double? GpuC;

        public double? GpuLoad;

        public double? GpuWatts;

        public double? Median;

        public double? WorstMs;

        public int Freezes;

        public const double FreezeMs = 100.0;

        public Dictionary<string, string> Settings = new Dictionary<string, string>();

        public const double MinMinutes = 2.0;

        private static readonly Dictionary<string, string[]> Costly = new Dictionary<string, string[]>
        {
            ["Shadow"] = new string[2] { "Ombres", "Shadows" },
            ["Lighting"] = new string[2] { "Éclairage", "Lighting" },
            ["Reflection"] = new string[2] { "Reflets", "Reflections" },
            ["AO"] = new string[2] { "Occlusion ambiante", "Ambient occlusion" },
            ["VFX"] = new string[2] { "Effets visuels", "Visual effects" },
            ["Geometry"] = new string[2] { "Niveau de détail", "Level of detail" },
            ["AntiAliasing"] = new string[2] { "Anticrénelage", "Anti-aliasing" },
            ["DOF"] = new string[2] { "Profondeur de champ", "Depth of field" },
            ["LensEffects"] = new string[2] { "Effets d'objectif", "Lens effects" }
        };

        private static readonly double[] UsualLimits = new double[18]
        {
            30.0, 40.0, 45.0, 48.0, 50.0, 60.0, 72.0, 75.0, 90.0, 100.0,
            120.0, 141.0, 144.0, 165.0, 180.0, 200.0, 240.0, 360.0
        };

        public double? Usual => Median ?? Fps;

        internal double Limit
        {
            get
            {
                if (Settings.ContainsKey("FPSLimit"))
                {
                    if (!(Number("FPSLimit") >= 30.0))
                    {
                        return 0.0;
                    }
                    return Number("FPSLimit");
                }
                if (!(Low >= 0.75 * Usual))
                {
                    return 0.0;
                }
                foreach (double item in UsualLimits.Concat((!ScreenHz.HasValue) ? new double[0] : new double[1] { ScreenHz.Value }))
                {
                    if (Math.Abs(Usual.Value - item) <= 0.012 * item)
                    {
                        return item;
                    }
                }
                return 0.0;
            }
        }

        public static GameSession From(IEnumerable<HeatSample> samples, uint cpuLimit, Dictionary<string, string> settings, DateTime date)
        {
            List<HeatSample> played = samples.Where((HeatSample s) => s.OnScreen).ToList();
            List<double> list = Times(played);
            return new GameSession
            {
                Date = date,
                CpuLimit = cpuLimit,
                Minutes = (double)played.Count / 60.0,
                Settings = (settings ?? new Dictionary<string, string>()),
                Fps = Rate(list),
                Low = SlowRate(list),
                CpuC = Mean((HeatSample s) => s.Sensors.Cpu),
                CpuMaxC = played.Max((HeatSample s) => s.Sensors.Cpu),
                CpuMhz = Mean((HeatSample s) => s.CpuMhz),
                GpuC = Mean((HeatSample s) => s.Sensors.Gpu),
                GpuLoad = Mean((HeatSample s) => s.Sensors.GpuLoad),
                GpuWatts = Mean((HeatSample s) => s.Sensors.GpuWatts),
                Median = ((list.Count < 30) ? null : new double?(1000.0 / list.OrderBy((double t) => t).ElementAt(list.Count / 2))),
                WorstMs = ((list.Count == 0) ? null : new double?(list.Max())),
                Freezes = list.Count((double t) => t >= 100.0)
            };
            double? Mean(Func<HeatSample, double?> value)
            {
                return played.Select(value).Average();
            }
        }

        internal static List<double> Times(IEnumerable<HeatSample> samples)
        {
            return (from t in samples.Where((HeatSample s) => s.FrameTimes != null).SelectMany((HeatSample s) => s.FrameTimes)
                where t < 1000.0
                select t).ToList();
        }

        internal static double? Rate(IReadOnlyCollection<double> times)
        {
            if (times.Count >= 30)
            {
                return (double)(1000 * times.Count) / times.Sum();
            }
            return null;
        }

        internal static double? SlowRate(IReadOnlyCollection<double> times)
        {
            if (times.Count < 100)
            {
                return null;
            }
            List<double> list = times.OrderBy((double t) => t).ToList();
            return 1000.0 / list[(int)(0.99 * (double)(list.Count - 1))];
        }

        public double Number(string key, double other = 0.0)
        {
            if (!Settings.TryGetValue(key, out var value) || !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
            {
                return other;
            }
            return result;
        }

        public List<string> Advice()
        {
            List<string> list = new List<string>();
            if (Minutes < 2.0)
            {
                list.Add(L.Say("Partie trop courte : joue au moins " + 2.0 + " minutes.", "Too short: play for at least " + 2.0 + " minutes."));
                return list;
            }
            string text = CpuC?.ToString("0");
            bool flag = CpuC >= 80.0 || GpuC >= 80.0;
            if (CpuC >= 88.0)
            {
                list.Add((CpuLimit == 0) ? L.Say("Processeur trop chaud (" + text + " °C en moyenne) : mets-lui une limite dans l'onglet Réglages.", "Processor too hot (" + text + " °C on average): give it a limit in the Settings tab.") : L.Say("Processeur trop chaud (" + text + " °C en moyenne) : baisse sa limite de 200 MHz.", "Processor too hot (" + text + " °C on average): lower its limit by 200 MHz."));
            }
            if (!Usual.HasValue)
            {
                list.Add(L.Say("Les images par seconde n'ont pas été lues : aucun conseil sur les graphismes. Accepte la question de Windows au début de l'enregistrement.", "The images per second were not read: no advice on the graphics. Accept the question from Windows when the recording starts."));
                return list;
            }
            double num = Math.Round(Number("RefreshRate", ScreenHz ?? 60));
            double limit = Limit;
            if (num < 30.0)
            {
                num = 60.0;
            }
            if (limit == 0.0 && Usual > num + 5.0 && flag)
            {
                list.Add(L.Say("Limite le jeu à " + num + " images par seconde : ton écran n'en montre pas plus. C'est ce qui fera le plus baisser la chaleur. En échange, les commandes répondent un tout petit peu moins vite.", "Limit the game to " + num + " images per second: your screen shows no more. Nothing lowers the heat as much. In exchange, the controls respond very slightly slower."));
            }
            if ((double)Freezes > Minutes / 2.0)
            {
                list.Add((OnHardDisk == true) ? L.Say(Freezes + " images figées plus de 0,1 s, et le jeu est sur un disque dur. Déplace-le sur un SSD si tu en as la place : c'est la première piste.", Freezes + " images froze for over 0.1 s, and the game is on a hard disk. Move it to an SSD if there is room: that is the first thing to try.") : L.Say(Freezes + " images figées plus de 0,1 s (la pire : " + WorstMs.Value.ToString("0") + " ms). Ferme les programmes en arrière-plan, puis refais une partie. Les chargements en font aussi.", Freezes + " images froze for over 0.1 s (worst: " + WorstMs.Value.ToString("0") + " ms). Close background programs, then play again. Loading screens cause some too."));
            }
            List<string> list2 = (from c in Costly
                where Number(c.Key) > 0.0
                select L.Say(c.Value[0], c.Value[1])).ToList();
            bool flag2 = limit > 0.0 && Usual >= 0.95 * limit;
            if (flag2 && Low < 0.8 * limit)
            {
                list.Add(L.Say("Le jeu tient sa limite en moyenne, avec des ralentissements : baisser les graphismes n'y changera sans doute rien.", "The game holds its limit on average, with slowdowns: lower graphics will probably not help."));
            }
            else if (flag2)
            {
                list.Add(L.Say("Le jeu tient sa limite de " + limit + " images par seconde. Garde ces réglages.", "The game holds its limit of " + limit + " images per second. Keep these settings.") + ((!flag && (GpuWatts < 35.0 || GpuLoad < 60.0)) ? L.Say(" La carte graphique a de la marge : tu peux monter les textures d'un cran si tu veux une plus belle image.", " The graphics card has room to spare: raise the textures one step for a nicer picture.") : ""));
            }
            else if (GpuLoad >= 95.0)
            {
                list.Add(L.Say("La carte graphique est à fond. ", "The graphics card is at full load. ") + ((list2.Count > 0) ? (L.Say("Baisse d'un cran : ", "Lower one step: ") + string.Join(", ", list2.Take(3)) + ".") : ((Settings.Count > 0) ? L.Say("Les graphismes sont déjà au plus bas dans le fichier du jeu : il ne reste que l'échelle de rendu.", "The graphics are already at their lowest in the game's file: only the render scale is left.") : L.Say("Pour plus d'images : baisse les ombres, puis les reflets, puis la résolution de rendu (ou active DLSS, FSR ou XeSS).", "For more images: lower the shadows, then the reflections, then the render resolution (or turn on DLSS, FSR or XeSS)."))));
            }
            else if (GpuLoad.HasValue && Low < num)
            {
                list.Add(L.Say("La carte graphique n'est pas à fond (" + GpuLoad.Value.ToString("0") + " %) : baisser les graphismes n'apportera presque rien. C'est le processeur, ou le jeu lui-même, qui freine.", "The graphics card is not at full load (" + GpuLoad.Value.ToString("0") + " %): lower graphics will bring almost nothing. The processor, or the game itself, is the limit."));
            }
            else if (GpuLoad < 80.0 && Low >= num && list2.Count == 0)
            {
                list.Add(L.Say("Tu as de la marge : monte les textures d'un cran si tu veux une plus belle image, puis refais une partie.", "There is room to spare: raise the textures one step for a nicer picture, then play again."));
            }
            if (list.Count == 0)
            {
                list.Add(L.Say("Rien à changer : le jeu est fluide et le PC tient.", "Nothing to change: the game is smooth and the PC copes."));
            }
            return list;
        }

        public string Compare(GameSession previous)
        {
            if (previous == null || Minutes < 2.0 || previous.Minutes < 2.0)
            {
                return null;
            }
            List<string> parts = new List<string>();
            Add(Usual, previous.Usual, L.Say(" images/s", " images/s"));
            Add(CpuC, previous.CpuC, L.Say(" °C processeur", " °C processor"));
            Add(GpuC, previous.GpuC, L.Say(" °C carte graphique", " °C graphics card"));
            if (parts.Count == 0)
            {
                return null;
            }
            string value;
            List<string> list = (from s in Settings
                where previous.Settings.TryGetValue(s.Key, out value) && value != s.Value && s.Key != "RefreshRate"
                select s.Key + " " + previous.Settings[s.Key] + " → " + s.Value).ToList();
            if (CpuLimit != previous.CpuLimit)
            {
                list.Insert(0, L.Say("limite processeur ", "processor limit ") + Mhz(previous.CpuLimit) + " → " + Mhz(CpuLimit));
            }
            return L.Say("Par rapport à la partie d'avant : ", "Compared with the time before: ") + string.Join(", ", parts) + "." + ((list.Count == 0) ? "" : (L.Say(" Changé : ", " Changed: ") + string.Join(", ", list.Take(4)) + ((list.Count > 4) ? "…" : ".")));
            void Add(double? now, double? before, string unit)
            {
                if (now.HasValue && before.HasValue)
                {
                    parts.Add((now.Value - before.Value).ToString("+0;−0;0") + unit);
                }
            }
            static string Mhz(uint mhz)
            {
                if (mhz != 0)
                {
                    return mhz.ToString(CultureInfo.InvariantCulture);
                }
                return L.Say("aucune", "none");
            }
        }

        public static GameSession Before(IReadOnlyList<GameSession> games, GameSession session)
        {
            return games.TakeWhile((GameSession g) => g != session).LastOrDefault((GameSession g) => string.Equals(g.Process, session.Process, StringComparison.OrdinalIgnoreCase));
        }

        public static List<GameSession> Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    return Parse(File.ReadAllText(path, Encoding.UTF8));
                }
            }
            catch (Exception ex)
            {
                Log.Error("Recorded games", ex);
            }
            return new List<GameSession>();
        }

        public static void Save(string path, IEnumerable<GameSession> sessions)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Compose(sessions), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        internal static string Compose(IEnumerable<GameSession> sessions)
        {
            return Json.Serialize(new Dictionary<string, object> { ["Games"] = sessions.Select((Func<GameSession, object>)delegate(GameSession s)
            {
                Dictionary<string, object> o = new Dictionary<string, object>
                {
                    ["Date"] = s.Date.ToString("s", CultureInfo.InvariantCulture),
                    ["CpuLimit"] = (double)s.CpuLimit,
                    ["Minutes"] = s.Minutes,
                    ["Settings"] = ((IEnumerable<KeyValuePair<string, string>>)s.Settings).ToDictionary((Func<KeyValuePair<string, string>, string>)((KeyValuePair<string, string> k) => k.Key), (Func<KeyValuePair<string, string>, object>)((KeyValuePair<string, string> k) => k.Value))
                };
                Put("Fps", s.Fps);
                Put("Low", s.Low);
                Put("CpuC", s.CpuC);
                Put("CpuMaxC", s.CpuMaxC);
                Put("CpuMhz", s.CpuMhz);
                Put("Median", s.Median);
                Put("WorstMs", s.WorstMs);
                Put("Freezes", s.Freezes);
                Put("ScreenHz", s.ScreenHz);
                o["Game"] = s.Game;
                o["Process"] = s.Process;
                o["Profile"] = s.Profile?.ToString();
                o["ProfileSource"] = s.ProfileSource.ToString();
                if (s.OnHardDisk.HasValue)
                {
                    o["OnHardDisk"] = s.OnHardDisk.Value;
                }
                Put("GpuC", s.GpuC);
                Put("GpuLoad", s.GpuLoad);
                Put("GpuWatts", s.GpuWatts);
                return o;
                void Put(string key, double? value)
                {
                    if (value.HasValue)
                    {
                        o[key] = value.Value;
                    }
                }
            }).ToList() });
        }

        internal static List<GameSession> Parse(string json)
        {
            return (from Dictionary<string, object> o in (IEnumerable<object>)Json.ParseObject(json)["Games"]
                select new GameSession
                {
                    Date = DateTime.Parse(o.GetString("Date"), CultureInfo.InvariantCulture),
                    CpuLimit = (uint)o.GetDouble("CpuLimit").GetValueOrDefault(),
                    Minutes = o.GetDouble("Minutes").GetValueOrDefault(),
                    Fps = o.GetDouble("Fps"),
                    Low = o.GetDouble("Low"),
                    CpuC = o.GetDouble("CpuC"),
                    CpuMaxC = o.GetDouble("CpuMaxC"),
                    CpuMhz = o.GetDouble("CpuMhz"),
                    GpuC = o.GetDouble("GpuC"),
                    GpuLoad = o.GetDouble("GpuLoad"),
                    GpuWatts = o.GetDouble("GpuWatts"),
                    Median = o.GetDouble("Median"),
                    WorstMs = o.GetDouble("WorstMs"),
                    Freezes = (int)o.GetDouble("Freezes").GetValueOrDefault(),
                    ScreenHz = (int?)o.GetDouble("ScreenHz"),
                    Game = (o.GetString("Game") ?? "Rainbow Six Siege"),
                    Profile = Enum.TryParse(o.GetString("Profile"), out PerformanceProfile profile) ? profile : (PerformanceProfile?)null,
                    ProfileSource = Enum.TryParse(o.GetString("ProfileSource"), out ProfileSource source) ? source : ProfileSource.Windows,
                    Process = (o.GetString("Process") ?? "RainbowSix"),
                    OnHardDisk = (o.ContainsKey("OnHardDisk") ? new bool?(o.GetBool("OnHardDisk")) : null),
                    Settings = (o.GetObject("Settings") ?? new Dictionary<string, object>()).ToDictionary((KeyValuePair<string, object> k) => k.Key, (KeyValuePair<string, object> k) => (k.Value as string) ?? "")
                }).ToList();
        }
    }
}
