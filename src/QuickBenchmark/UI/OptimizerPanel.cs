using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickBenchmark.Bench;
using QuickBenchmark.Checkup;
using QuickBenchmark.Core;
using QuickBenchmark.Games;
using QuickBenchmark.Tuning;

namespace QuickBenchmark.UI
{
    /// <summary>
    /// "Optimize this PC": check-up, recorded games and processor limit. The right-hand side of the main window,
    /// shown when its button widens the window.
    /// </summary>
    internal sealed class OptimizerPanel : UserControl
    {
        internal enum Tab
        {
            Checkup,
            Games,
            Settings
        }

        private sealed class LimitChoice
        {
            public uint Mhz;

            public override string ToString()
            {
                if (Mhz != 0)
                {
                    return ((double)Mhz / 1000.0).ToString("0.0#", L.T.Culture) + " GHz";
                }
                return L.Say("Aucune limite", "No limit");
            }
        }

        /// <summary>Width in pixels at 100 % scaling. The height is the one of the main window.</summary>
        public const int W = 720;

        private const int Pad = 24;

        private const int Top0 = 156;

        private const int TestsTop = 446;

        private const int CurveTop = 300;

        private const int CurveHeight = 180;

        private static readonly Color Back = Color.FromArgb(24, 26, 33);

        private static readonly Color Track = Color.FromArgb(46, 50, 62);

        private static readonly Color Fore = Color.FromArgb(240, 242, 247);

        private static readonly Color Dim = Color.FromArgb(160, 167, 184);

        private static readonly Color Accent = Color.FromArgb(255, 200, 30);

        private static readonly Color Warning = Color.FromArgb(255, 150, 90);

        private static readonly Color Good = Color.FromArgb(110, 210, 130);

        private static readonly Color Blue = Color.FromArgb(105, 170, 255);

        private static readonly Color Red = Color.FromArgb(240, 105, 95);

        private readonly Settings _settings;

        private readonly PowerTuner _tuner;

        private readonly History _history;

        private readonly Func<bool> _benchmarkRunning;

        private readonly Action _runBenchmark;

        private readonly float _scale;

        private readonly Font _title;

        private readonly Font _bold;

        private readonly Font _normal;

        private readonly Font _small;

        private readonly Button[] _tabs = new Button[3]
        {
            new Button(),
            new Button(),
            new Button()
        };

        private readonly Button _stop = new Button();

        private readonly Button _again = new Button();

        private readonly Button _record = new Button();

        private readonly Button _apply = new Button();

        private readonly Button _search = new Button();

        private readonly Button _test = new Button();

        private readonly Button _restore = new Button();

        private readonly Button _copy = new Button();

        private readonly Button _open = new Button();

        private readonly ComboBox _limit = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat
        };

        /// <summary>Temperature that the search stays below.</summary>
        private readonly NumericUpDown _threshold = new NumericUpDown
        {
            Minimum = LimitSearch.MinThreshold,
            Maximum = LimitSearch.MaxThreshold,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center
        };

        private readonly List<Button> _rowButtons = new List<Button>();

        private Tab _tab;

        private List<Finding> _findings;

        private bool _checking;

        private List<HeatResult> _heat;

        private HeatResult _game;

        private readonly List<GameSession> _games = GameSession.Load(AppInfo.GamesFile);

        private TestLog _tests = new TestLog(AppInfo.TestsFile);

        private readonly List<HeatSample> _curve = new List<HeatSample>();

        private CancellationTokenSource _run;

        private double _fraction;

        private string _message = "";

        private Color _messageColor = Dim;

        public bool Busy => _run != null;

        /// <summary>A test starts or ends: no benchmark meanwhile.</summary>
        public event Action BusyChanged;

        private IEnumerable<Finding> ToFix => _findings.Where((Finding f) => f.Level != Level.Good).Take(6);

        public OptimizerPanel(Settings settings, PowerTuner tuner, History history, Func<bool> benchmarkRunning, Action runBenchmark)
        {
            _settings = settings;
            _tuner = tuner;
            _history = history;
            _benchmarkRunning = benchmarkRunning;
            _runBenchmark = runBenchmark;
            _scale = MainForm.FitScale();
            base.AutoScaleMode = AutoScaleMode.None;
            base.Size = new Size(S(W), S(MainForm.H));
            base.Visible = false;
            BackColor = Back;
            DoubleBuffered = true;
            _title = MakeFont(22f, FontStyle.Bold);
            _bold = MakeFont(15f, FontStyle.Bold);
            _normal = MakeFont(14f, FontStyle.Regular);
            _small = MakeFont(12f, FontStyle.Regular);
            for (int i = 0; i < _tabs.Length; i++)
            {
                Tab tab = (Tab)i;
                SetUp(_tabs[i], new Rectangle(24 + i * 136, 52, 130, 34), Track, Fore, _bold, delegate
                {
                    Open(tab);
                });
            }
            SetUp(_stop, new Rectangle(24, 156, 184, 42), Accent, Color.Black, _bold, delegate
            {
                _run?.Cancel();
            });
            SetUp(_record, new Rectangle(24, 156, 230, 42), Accent, Color.Black, _bold, WatchGame);
            SetUp(_apply, new Rectangle(390, 156, 110, 34), Accent, Color.Black, _bold, ApplyLimit);
            SetUp(_restore, new Rectangle(520, 156, 176, 34), Track, Fore, _normal, RestoreOriginal);
            SetUp(_search, new Rectangle(24, 206, 230, 42), Track, Fore, _normal, RunSearch);
            SetUp(_test, new Rectangle(516, 206, 180, 42), Track, Fore, _normal, RunHeatTest);
            SetUp(_copy, new Rectangle(24, 626, 200, 34), Good, Color.Black, _normal, CopyReport);
            SetUp(_open, new Rectangle(236, 626, 170, 34), Track, Fore, _normal, OpenReport);
            SetUp(_again, new Rectangle(536, 626, 160, 34), Track, Fore, _normal, CheckAgain);
            _limit.Bounds = new Rectangle(S(200f), S(159f), S(180f), S(30f));
            _limit.Font = _normal;
            _limit.BackColor = Track;
            _limit.ForeColor = Fore;
            base.Controls.Add(_limit);
            _threshold.Font = _normal;
            _threshold.Bounds = new Rectangle(S(400f), S(215f), S(62f), S(26f));
            _threshold.BackColor = Track;
            _threshold.ForeColor = Fore;
            _threshold.Value = (decimal)Math.Max(LimitSearch.MinThreshold, Math.Min(LimitSearch.MaxThreshold, Math.Round(settings.LimitTemperature ?? LimitSearch.DefaultThreshold)));
            base.Controls.Add(_threshold);
            try
            {
                if (_tuner.EndTrials())
                {
                    Say(L.Say("Un essai avait été interrompu : tes réglages d'avant ont été remis.", "A trial was interrupted: your earlier settings are back."), Warning);
                }
            }
            catch (Exception ex)
            {
                Fail(L.Say("Les réglages d'avant l'essai n'ont pas pu être remis", "The settings from before the trial could not be put back"), ex);
            }
            UpdateButtons();
        }

        /// <summary>When the panel opens, and whenever the window comes back to the front.</summary>
        public void ShowUp()
        {
            UpdateButtons();
            RefreshCheckup();
        }

        private void CheckAgain()
        {
            if (_benchmarkRunning())
            {
                Say(L.Say("Attends la fin du benchmark.", "Wait for the end of the benchmark."), Warning);
                return;
            }
            RunCheckup();
        }

        public void RefreshCheckup()
        {
            if (base.Visible && _findings == null && !Busy && !_benchmarkRunning())
            {
                RunCheckup();
            }
        }

        public void ApplyTexts()
        {
            _findings = null;
            if (!Busy)
            {
                Say("", Dim);
            }
            UpdateButtons();
            RefreshCheckup();
        }

        public void Stop()
        {
            _run?.Cancel();
            try
            {
                _tuner.EndTrials();
            }
            catch (Exception ex)
            {
                Log.Error("End of trials", ex);
            }
        }

        internal void Preview(Tab tab, List<Finding> findings = null, TestLog tests = null, GameSession game = null)
        {
            _findings = findings ?? _findings;
            _tests = tests ?? _tests;
            if (game != null)
            {
                _games.Add(game);
            }
            Open(tab);
        }

        private void Open(Tab tab)
        {
            _tab = tab;
            if (!Busy)
            {
                switch (tab)
                {
                case Tab.Checkup:
                    SayVerdict();
                    break;
                case Tab.Games:
                    Say(L.Say("Je mesure tes images par seconde et la chaleur, puis je te dis quoi changer.", "I measure your images per second and the heat, then say what to change."), Dim);
                    break;
                default:
                    Say(L.Say("Moins de fréquence, moins de chaleur. Tout se remet comme avant en un clic.", "Lower frequency, less heat. One click puts everything back."), Dim);
                    break;
                }
                UpdateButtons();
                if (tab == Tab.Checkup)
                {
                    RefreshCheckup();
                }
            }
        }

        private void SayVerdict()
        {
            if (_findings == null)
            {
                Say(_checking ? L.Say("Je regarde ton PC…", "Looking at your PC…") : "", Dim);
                return;
            }
            Say(Judge.Verdict(_findings), _findings.Any((Finding f) => f.Level == Level.Bad) ? Red : (_findings.Any((Finding f) => f.Level == Level.Warning) ? Accent : Good));
        }

        private async void RunCheckup()
        {
            if (Busy || _checking)
            {
                return;
            }
            _checking = true;
            _findings = null;
            if (_tab == Tab.Checkup)
            {
                SayVerdict();
            }
            UpdateButtons();
            List<BenchmarkResult> runs = _history.Runs.ToList();
            List<GameSession> games = _games.ToList();
            try
            {
                List<Finding> findings = await Task.Run(() => Judge.Judgements(PcReader.Read(runs, games), DateTime.Today));
                if (base.IsDisposed)
                {
                    return;
                }
                _findings = findings;
                _checking = false;
                if (_tab == Tab.Checkup && !Busy)
                {
                    SayVerdict();
                }
            }
            catch (Exception ex)
            {
                Fail(L.Say("Le bilan a échoué", "The check-up failed"), ex);
            }
            _checking = false;
            if (!base.IsDisposed)
            {
                UpdateButtons();
            }
        }

        private static string RemedyText(Remedy remedy)
        {
            return remedy switch
            {
                Remedy.None or Remedy.Restart => null, // nothing to open 
                Remedy.Heat => L.Say("Régler", "Adjust"), 
                Remedy.Benchmark => L.Say("Mesurer", "Measure"), 
                _ => L.Say("Ouvrir", "Open"), 
            };
        }

        private void Follow(Remedy remedy)
        {
            string text = null;
            switch (remedy)
            {
            case Remedy.Heat:
                Open(Tab.Settings);
                return;
            case Remedy.Benchmark:
                _runBenchmark();
                _findings = null;
                Say(L.Say("Le bilan reprend après le benchmark.", "The check-up goes on after the benchmark."), Dim);
                UpdateButtons();
                return;
            case Remedy.Display:
                text = "ms-settings:display";
                break;
            case Remedy.Startup:
                text = "ms-settings:startupapps";
                break;
            case Remedy.Storage:
                text = "ms-settings:storagesense";
                break;
            case Remedy.PowerMode:
                text = "ms-settings:powersleep";
                break;
            case Remedy.TaskManager:
                text = "taskmgr.exe";
                break;
            case Remedy.Driver:
                text = (BenchmarkRunner.FindAdapters().FirstOrDefault()?.VendorId ?? 0) switch
                {
                    4098 => "https://www.amd.com/support", 
                    4318 => "https://www.nvidia.com/drivers", 
                    _ => "https://www.intel.com/content/www/us/en/download-center/home.html", 
                };
                break;
            }
            if (text != null)
            {
                Launch(text);
            }
        }

        private void Launch(string target)
        {
            try
            {
                using (Process.Start(new ProcessStartInfo(target)
                {
                    UseShellExecute = true
                }))
                {
                }
            }
            catch (Exception ex)
            {
                Fail(L.Say("Ouverture impossible", "Could not open it"), ex);
            }
        }

        private async void RunSearch()
        {
            double threshold = (double)_threshold.Value;
            _settings.LimitTemperature = threshold;
            await RunAsync(L.Say("Recherche de la limite", "Looking for the limit"), game: false, async delegate(ElevatedSensors elevated, CancellationToken cancel)
            {
                var record = NewRecord(TestKind.LimitSearch, elevated);
                record.Threshold = threshold;
                var samples = new List<HeatSample>();
                var search = await LimitSearch.RunAsync(_tuner, threshold, elevated, delegate(LimitSearch s, HeatSample sample)
                {
                    samples.Add(sample);
                    Report(s.Limit == 0 ? L.Say("Chauffe, tout à fond", "Heating up, full load") : L.Say("Limite ", "Limit ") + TestText.Ghz(s.Limit), s.Progress, sample);
                }, SayWaiting, cancel);
                record.Read(samples);
                record.Outcome = search.Outcome;
                record.Found = search.Outcome == SearchOutcome.Found ? search.Limit : 0;
                record.Steps = search.Steps.ToList();
                _tests.Add(record);
                bool good = search.Outcome == SearchOutcome.Found || search.Outcome == SearchOutcome.NotNeeded;
                if (search.Outcome == SearchOutcome.Found) Choose(search.Limit);
                Say(Advice(record), good ? Good : Warning);
            });
        }

        private static string Advice(TestRecord r)
        {
            string threshold = r.Threshold.ToString("0") + " °C";
            switch (r.Outcome)
            {
                case SearchOutcome.Found:
                    return L.Say("Trouvé : " + TestText.Ghz(r.Found) + " pour rester sous " + threshold + ". Clique sur « Appliquer ».",
                        "Found: " + TestText.Ghz(r.Found) + " to stay below " + threshold + ". Click “Apply”.");
                case SearchOutcome.NotNeeded:
                    return L.Say("À fond, ton PC reste sous " + threshold + " : aucune limite nécessaire.", "At full load, your PC stays below " + threshold + ": no limit needed.");
                case SearchOutcome.TooHot:
                    return L.Say("Même au plus bas, le processeur dépasse " + threshold + ". Choisis une température plus haute.",
                        "Even at the lowest step, the processor is above " + threshold + ". Choose a higher temperature.");
                case SearchOutcome.Ignored:
                    return L.Say("Ce processeur n'obéit pas à la limite de fréquence de Windows.", "This processor ignores the frequency limit of Windows.");
                default:
                    return L.Say("La température du processeur n'a pas été lue : aucun conseil possible.", "The processor temperature was not read: no advice possible.");
            }
        }

        /// <summary>With the profile and the limit in place now, before the test changes anything.</summary>
        private TestRecord NewRecord(TestKind kind, ElevatedSensors elevated)
        {
            var record = new TestRecord { Date = DateTime.Now, Kind = kind, CpuLimit = _tuner.Current.MaxMhz };
            record.Profile = ProfileReader.Read(elevated, out record.ProfileSource);
            return record;
        }

        private void SayWaiting()
        {
            Say(L.Say("Windows fait sa maintenance. J'attends la fin pour ne pas fausser l'essai…", "Windows is doing its maintenance. Waiting for the end so that the trial stays fair…"), Dim);
        }

        private async void RunHeatTest()
        {
            await RunAsync(L.Say("Test de chauffe", "Heat test"), game: false, async delegate(ElevatedSensors elevated, CancellationToken cancel)
            {
                var record = NewRecord(TestKind.HeatTest, elevated);
                _heat = await HeatTest.RunAsync(new Dictionary<HeatPhase, int>
                {
                    [HeatPhase.Idle] = 60,
                    [HeatPhase.Cpu] = 120,
                    [HeatPhase.Gpu] = 120,
                    [HeatPhase.Both] = 240
                }.ToList(), elevated, delegate(HeatPhase phase, double fraction, HeatSample sample)
                {
                    Report(HeatReport.Name(phase), fraction, sample);
                }, cancel);
                record.Read(_heat.SelectMany(h => h.Samples).ToList());
                _tests.Add(record);
                Say(L.Say("Test terminé. Le détail est dans le rapport.", "Test finished. The details are in the report."), Good);
            });
        }

        private async void WatchGame()
        {
            await RunAsync(L.Say("Lance ton jeu, en plein écran", "Start your game, full screen"), game: true, async delegate(ElevatedSensors elevated, CancellationToken cancel)
            {
                var profile = ProfileReader.Read(elevated, out var source);
                GameFinder finder = new GameFinder();
                _game = await HeatTest.WatchAsync(finder, elevated, delegate(HeatSample sample)
                {
                    Report(Following(finder, sample), 0.0, sample);
                }, cancel);
                if (_game.Samples.Count == 0)
                {
                    _game = null;
                    Say(L.Say("Aucun jeu en plein écran n'a été vu : rien à enregistrer.", "No full-screen game was seen: nothing to record."), Warning);
                }
                else
                {
                    GameSession gameSession = await Task.Run(() => Describe(finder.Name, _game));
                    gameSession.Profile = profile;
                    gameSession.ProfileSource = source;
                    if (gameSession.Minutes < 1.0)
                    {
                        _game = null;
                        Say(L.Say("Moins d'une minute de jeu à l'écran : rien n'a été gardé.", "Less than a minute of play on screen: nothing was kept."), Warning);
                    }
                    else
                    {
                        _games.Add(gameSession);
                        GameSession.Save(AppInfo.GamesFile, _games);
                        _findings = null;
                        Say(L.Say("Partie enregistrée. Voici quoi faire :", "Game recorded. Here is what to do:"), Good);
                    }
                }
            });
        }

        private GameSession Describe(string process, HeatResult recorded)
        {
            bool flag = string.Equals(process, "RainbowSix", StringComparison.OrdinalIgnoreCase);
            GameSession gameSession = GameSession.From(recorded.Samples, _tuner.Current.MaxMhz, flag ? Siege.ReadSettings() : null, DateTime.Now);
            gameSession.Process = process;
            gameSession.Game = (flag ? "Rainbow Six Siege" : process);
            try
            {
                gameSession.ScreenHz = PcReader.ReadScreenRate();
                InstalledGame game = GameLibrary.Owner(GameLibrary.Find(), process);
                if (game != null)
                {
                    if (!flag)
                    {
                        gameSession.Game = game.Name;
                    }
                    gameSession.OnHardDisk = PcReader.ReadDrives().FirstOrDefault((DriveFacts d) => game.Folder.StartsWith(d.Letter, StringComparison.OrdinalIgnoreCase))?.HardDisk;
                }
            }
            catch (Exception ex)
            {
                Log.Info("Recorded game: " + ex.Message);
            }
            return gameSession;
        }

        private static string Following(GameFinder finder, HeatSample sample)
        {
            if (!finder.Process.HasValue)
            {
                return L.Say("Lance ton jeu en plein écran, je l'attends", "Start your game full screen, I am waiting");
            }
            double? num = GameSession.Rate(GameSession.Times(new HeatSample[1] { sample }));
            return finder.Name + (num.HasValue ? (", " + num.Value.ToString("0") + L.Say(" images/s", " images/s")) : L.Say(", images/s non lues", ", images/s not read")) + L.Say(". Joue, puis ferme le jeu", ". Play, then close the game");
        }

        private async Task RunAsync(string what, bool game, Func<ElevatedSensors, CancellationToken, Task> work)
        {
            if (Busy)
            {
                return;
            }
            if (_benchmarkRunning())
            {
                Say(L.Say("Attends la fin du benchmark.", "Wait for the end of the benchmark."), Warning);
                return;
            }
            if (HardwareInfo.OnBattery)
            {
                Say(L.Say("Branche le PC : sur batterie, les mesures ne veulent rien dire.", "Plug the PC in: on battery, the measurements mean nothing."), Warning);
                return;
            }
            _curve.Clear();
            _fraction = 0.0;
            ElevatedSensors elevated = null;
            using (_run = new CancellationTokenSource())
            {
                Say(what + "…", Fore);
                UpdateButtons();
                BusyChanged?.Invoke();
                try
                {
                    if (game || (_settings.UseAdministrator && ElevatedSensors.Useful))
                    {
                        elevated = await Task.Run(delegate
                        {
                            bool refused;
                            ElevatedSensors elevatedSensors = BenchmarkRunner.StartElevated(out refused, game);
                            if (elevatedSensors != null)
                            {
                                elevatedSensors.WaitForValues();
                                return elevatedSensors;
                            }
                            return elevatedSensors;
                        });
                    }
                    await work(elevated, _run.Token);
                    HeatReport.Save(AppInfo.ReportFile, Compose());
                }
                catch (OperationCanceledException)
                {
                    Say(L.Say("Arrêté. Tes réglages d'avant sont en place.", "Stopped. Your earlier settings are in place."), Dim);
                }
                catch (Exception ex2)
                {
                    Fail(L.Say("Le test a échoué", "The test failed"), ex2);
                }
                finally
                {
                    elevated?.Dispose();
                }
            }
            _run = null;
            if (!base.IsDisposed)
            {
                UpdateButtons();
                BusyChanged?.Invoke();
            }
        }

        private void Report(string step, double fraction, HeatSample sample)
        {
            if (!base.IsHandleCreated)
            {
                return;
            }
            BeginInvoke((Action)delegate
            {
                if (Busy)
                {
                    _fraction = Math.Min(1.0, fraction);
                    _curve.Add(sample);
                    Say(step + "  ·  " + ResultText.Temperatures(sample.Sensors.Cpu, sample.Sensors.Gpu, L.T) + (sample.CpuMhz.HasValue ? ("  ·  " + (sample.CpuMhz.Value / 1000.0).ToString("0.0", L.T.Culture) + " GHz") : ""), Fore);
                }
            });
        }

        private void Use(PowerSettings settings, string name)
        {
            try
            {
                if (settings.Equals(_tuner.Original))
                {
                    _tuner.Restore();
                }
                else
                {
                    _tuner.Apply(settings);
                }
                Say(L.Say("Réglage actif : " + name + ". Il reste en place après un redémarrage.", "Active setting: " + name + ". It stays after a restart."), Good);
            }
            catch (Exception ex)
            {
                Fail(L.Say("Le réglage n'a pas été appliqué", "The setting was not applied"), ex);
            }
            UpdateButtons();
        }

        private void ApplyLimit()
        {
            if (_limit.SelectedItem is LimitChoice limitChoice)
            {
                PowerSettings settings;
                try
                {
                    PowerSettings current = _tuner.Current;
                    uint? mhz = limitChoice.Mhz;
                    settings = current.With(null, null, mhz);
                }
                catch (Exception ex)
                {
                    Fail(L.Say("Le réglage n'a pas été appliqué", "The setting was not applied"), ex);
                    return;
                }
                Use(settings, (limitChoice.Mhz == 0) ? L.Say("aucune limite", "no limit") : (L.Say("processeur limité à ", "processor limited to ") + limitChoice));
            }
        }

        private void Choose(uint mhz)
        {
            foreach (LimitChoice item in _limit.Items)
            {
                if (item.Mhz == mhz)
                {
                    _limit.SelectedItem = item;
                }
            }
        }

        private void FillLimits(uint current)
        {
            uint? num = (_limit.SelectedItem as LimitChoice)?.Mhz;
            List<uint> list = (from v in new uint[2] { 0u, current }.Concat(LimitSearch.Limits(HardwareInfo.BaseMhz)).Distinct()
                orderby v
                select v).ToList();
            if ((from LimitChoice c in _limit.Items
                select c.Mhz).SequenceEqual(list) && _limit.Tag == L.T)
            {
                return;
            }
            _limit.Tag = L.T;
            _limit.Items.Clear();
            foreach (uint item in list)
            {
                _limit.Items.Add(new LimitChoice
                {
                    Mhz = item
                });
            }
            Choose(num ?? current);
        }

        private void RestoreOriginal()
        {
            try
            {
                _tuner.Restore();
                Choose(_tuner.Current.MaxMhz);
                Say(L.Say("Tes réglages d'origine sont remis.", "Your original settings are back."), Good);
            }
            catch (Exception ex)
            {
                Fail(L.Say("Les réglages d'origine n'ont pas été remis", "The original settings were not put back"), ex);
            }
            UpdateButtons();
        }

        private string Compose()
        {
            return HeatReport.Compose(DateTime.Now, _tuner.Current, _tuner.HasBackup ? _tuner.Original : null, _heat, _tests.Tests, _game, _games, _findings);
        }

        private string FullReport()
        {
            bool num = _heat != null || _game != null;
            string text = (File.Exists(AppInfo.ReportFile) ? File.ReadAllText(AppInfo.ReportFile) : null);
            if (num && text != null)
            {
                return text;
            }
            return Compose() + ((text == null) ? "" : (Environment.NewLine + L.Say("Rapport précédent :", "Earlier report:") + Environment.NewLine + Environment.NewLine + text));
        }

        private void CopyReport()
        {
            try
            {
                Clipboard.SetText(FullReport());
                Say(L.Say("Rapport copié : colle-le dans ta conversation avec Claude.", "Report copied: paste it into your conversation with Claude."), Good);
            }
            catch (Exception ex)
            {
                Fail(L.Say("Le rapport n'a pas été copié", "The report was not copied"), ex);
            }
        }

        private void OpenReport()
        {
            try
            {
                if (!File.Exists(AppInfo.ReportFile))
                {
                    HeatReport.Save(AppInfo.ReportFile, Compose());
                }
            }
            catch (Exception ex)
            {
                Fail(L.Say("Le rapport n'a pas été écrit", "The report was not written"), ex);
                return;
            }
            Launch(AppInfo.ReportFile);
        }

        private void Say(string text, Color color)
        {
            _message = text;
            _messageColor = color;
            Invalidate();
        }

        private void Fail(string text, Exception ex)
        {
            Log.Error(text, ex);
            Say(text + L.Say(" : ", ": ") + ex.Message, Warning);
        }

        private void UpdateButtons()
        {
            _tabs[0].Text = L.Say("Bilan", "Check-up");
            _tabs[1].Text = L.Say("Jeux", "Games");
            _tabs[2].Text = L.Say("Réglages", "Settings");
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool flag = _tab == (Tab)i;
                _tabs[i].BackColor = (flag ? Fore : Track);
                _tabs[i].ForeColor = (flag ? Color.Black : Fore);
                _tabs[i].Enabled = !Busy;
            }
            _stop.Text = L.Say("Arrêter", "Stop");
            _again.Text = L.Say("Refaire le bilan", "Check again");
            _record.Text = L.Say("Enregistrer une partie", "Record a game");
            _apply.Text = L.Say("Appliquer", "Apply");
            _restore.Text = L.Say("Remettre comme avant", "Put everything back");
            _search.Text = L.Say("Trouver la limite (2 à 5 min)", "Find the limit (2 to 5 min)");
            _test.Text = L.Say("Test de chauffe (9 min)", "Heat test (9 min)");
            _copy.Text = L.Say("Copier pour Claude", "Copy for Claude");
            _open.Text = L.Say("Ouvrir le rapport", "Open the report");
            bool flag2 = _tab == Tab.Settings && !Busy;
            _stop.Visible = Busy;
            _record.Visible = _tab == Tab.Games && !Busy;
            _limit.Visible = _apply.Visible = _search.Visible = _threshold.Visible = _test.Visible = flag2;
            _restore.Visible = flag2 && _tuner.HasBackup;
            _copy.Visible = _open.Visible = !Busy;
            _again.Visible = _tab == Tab.Checkup && !Busy;
            _again.Enabled = !_checking;
            foreach (Button rowButton in _rowButtons)
            {
                rowButton.Dispose();
            }
            _rowButtons.Clear();
            PowerSettings powerSettings = null;
            try
            {
                powerSettings = _tuner.Current;
            }
            catch (Exception ex)
            {
                Log.Error("Power settings", ex);
            }
            if (powerSettings != null)
            {
                FillLimits(powerSettings.MaxMhz);
            }
            if (_tab == Tab.Checkup && !Busy && _findings != null)
            {
                int num2 = 0;
                foreach (Finding f in ToFix)
                {
                    string text = RemedyText(f.Remedy);
                    if (text != null)
                    {
                        AddRowButton(text, 172 + num2 * 68, inactive: false, delegate
                        {
                            Follow(f.Remedy);
                        });
                    }
                    num2++;
                }
            }
            Invalidate();
        }

        private void AddRowButton(string text, int y, bool inactive, Action click)
        {
            Button button = new Button
            {
                Text = text,
                Enabled = !inactive
            };
            SetUp(button, new Rectangle(588, y, 96, 30), inactive ? Track : Accent, Color.Black, _small, click);
            _rowButtons.Add(button);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Write(graphics, L.Say("Optimiser ce PC", "Optimize this PC"), _title, Fore, 24f, 14f, 500f, 30f);
            using (SolidBrush line = new SolidBrush(Track))
            {
                graphics.FillRectangle(line, R(0f, 0f, 1f, MainForm.H));
            }
            // One or two lines, centred between the tabs and the content.
            using (SolidBrush brush = new SolidBrush(_messageColor))
            using (StringFormat format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                graphics.DrawString(_message, _bold, brush, R(24f, 90f, 672f, 62f), format);
            }
            if (Busy)
            {
                PaintCurve(graphics);
            }
            else if (_tab == Tab.Checkup)
            {
                PaintFindings(graphics);
            }
            else if (_tab == Tab.Games)
            {
                PaintGames(graphics);
            }
            else
            {
                PaintSettings(graphics);
            }
        }

        private void PaintFindings(Graphics g)
        {
            if (_findings == null)
            {
                return;
            }
            int num = 156;
            foreach (Finding item in ToFix)
            {
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(31, 34, 43)))
                {
                    g.FillRectangle(brush, R(24f, num, 672f, 62f));
                }
                using (SolidBrush brush2 = new SolidBrush((item.Level == Level.Bad) ? Red : Accent))
                {
                    g.FillRectangle(brush2, R(24f, num, 4f, 62f));
                }
                float width = RemedyText(item.Remedy) == null ? 640f : 536f;
                Write(g, item.Title, _bold, Fore, 40f, num + 5, width, 20f);
                Write(g, item.Detail, _small, Dim, 40f, num + 26, width, 34f);
                num += 68;
            }
            int num2 = _findings.Count((Finding f) => f.Level != Level.Good) - 6;
            string text = string.Join(", ", from f in _findings
                where f.Level == Level.Good
                select f.Title);
            if (text.Length > 0)
            {
                Write(g, "✓  " + L.Say("Déjà bon : ", "Already good: ") + text + "." + ((num2 > 0) ? L.Say("  Et " + num2 + " autre(s) piste(s) dans le rapport.", "  And " + num2 + " more in the report.") : ""), _normal, Good, 24f, num + 6, 672f, 44f);
            }
        }

        private void PaintGames(Graphics g)
        {
            if (_games.Count == 0)
            {
                Write(g, L.Say("1.  Clique sur « Enregistrer une partie » et réponds Oui à Windows.\n2.  Lance n'importe quel jeu en plein écran et joue au moins 5 minutes.\n3.  Ferme le jeu : les conseils s'affichent ici.\n\nWindows compte les images. Rien n'est ajouté ni changé dans le jeu.", "1.  Click “Record a game” and answer Yes to Windows.\n2.  Start any game full screen and play for at least 5 minutes.\n3.  Close the game: the advice shows up here.\n\nWindows counts the images. Nothing is added to the game or changed in it."), _normal, Dim, 24f, 216f, 672f, 160f);
                return;
            }
            GameSession gameSession = _games[_games.Count - 1];
            string text = ((gameSession.CpuLimit == 0) ? L.Say("aucune", "none") : (gameSession.CpuLimit + " MHz"));
            Write(g, gameSession.Game + "  ·  " + gameSession.Minutes.ToString("0") + " min  ·  " + L.Say("limite processeur : ", "processor limit: ") + text, _bold, Fore, 24f, 212f, 672f, 24f);
            Write(g, Number(gameSession.Usual, " images/s") + L.Say("  (1 % lent : ", "  (1 % low: ") + Number(gameSession.Low, "") + ")   ·   " + L.Say("processeur ", "processor ") + Number(gameSession.CpuC, " °C") + ", max " + Number(gameSession.CpuMaxC, " °C") + "   ·   " + L.Say("carte graphique ", "graphics card ") + Number(gameSession.GpuC, " °C") + L.Say(", occupée à ", ", busy at ") + Number(gameSession.GpuLoad, " %"), _normal, Dim, 24f, 236f, 672f, 40f);
            int num = 282;
            foreach (string item in gameSession.Advice().Take(3))
            {
                Write(g, "→  " + item, _normal, Accent, 24f, num, 672f, 40f);
                num += 43;
            }
            string text2 = gameSession.Compare(GameSession.Before(_games, gameSession));
            if (text2 != null)
            {
                Write(g, text2, _normal, Blue, 24f, num, 672f, 40f);
            }
            float[] array = new float[7] { 0f, 190f, 284f, 394f, 470f, 540f, 616f };
            string[] array2 = new string[7]
            {
                L.Say("Dernières parties", "Last games"),
                "Date",
                L.Say("Profil", "Profile"),
                "Images/s",
                L.Say("1 % lent", "1 % low"),
                L.Say("Max proc.", "Max proc."),
                L.Say("Limite", "Limit")
            };
            for (int i = 0; i < array2.Length; i++)
            {
                Write(g, array2[i], _small, Dim, 24f + array[i], 466f, (i + 1 < array.Length ? array[i + 1] : 672f) - array[i] - 6f, 18f);
            }
            int num2 = 1;
            foreach (GameSession item2 in Enumerable.Reverse(_games).Take(5))
            {
                string[] array3 = new string[7]
                {
                    item2.Game,
                    item2.Date.ToString("dd/MM HH:mm"),
                    TestText.Profile(item2.Profile, item2.ProfileSource),
                    Number(item2.Usual, ""),
                    Number(item2.Low, ""),
                    Number(item2.CpuMaxC, " °C"),
                    TestText.Limit(item2.CpuLimit)
                };
                for (int j = 0; j < array3.Length; j++)
                {
                    Write(g, array3[j], _normal, Fore, 24f + array[j], 466 + 22 * num2, (j + 1 < array.Length ? array[j + 1] : 672f) - array[j] - 6f, 20f);
                }
                num2++;
            }
            static string Number(double? v, string unit)
            {
                return (v?.ToString("0") ?? "–") + unit;
            }
        }

        private void PaintSettings(Graphics g)
        {
            Write(g, L.Say("Limite du processeur", "Processor limit"), _bold, Fore, 24f, 163f, 170f, 22f);
            Write(g, L.Say("pour rester sous", "to stay below"), _normal, Fore, 268f, 218f, 128f, 20f, StringAlignment.Far);
            Write(g, "°C", _normal, Fore, 468f, 218f, 30f, 20f);
            var search = _tests.Tests.FirstOrDefault(t => t.Kind == TestKind.LimitSearch);
            if (search != null) PaintSteps(g, search);
            else
                Write(g, L.Say("« Trouver la limite » met le processeur et la carte graphique à fond jusqu'à ce que le PC soit bien chaud, puis baisse la fréquence par pas de 0,1 GHz. Le test s'arrête dès que la température reste 5 secondes sous celle que tu as choisie.\n\nPC branché, jeux fermés. Tes réglages sont remis à la fin : rien n'est gardé sans ton clic.",
                    "“Find the limit” runs the processor and the graphics card at full load until the PC is hot, then lowers the frequency by 0.1 GHz at a time. The test stops once the temperature has stayed 5 seconds below the one you chose.\n\nPC plugged in, games closed. Your settings are put back at the end: nothing is kept without your click."),
                    _normal, Dim, 24f, 278f, 672f, 140f);
            PaintTests(g);
        }

        private void PaintTests(Graphics g)
        {
            if (_tests.Tests.Count == 0) return;
            float[] x = { 0f, 96f, 236f, 336f, 440f };
            void Row(float y, Color color, params string[] cells)
            {
                for (int i = 0; i < cells.Length; i++)
                    Write(g, cells[i], color == Dim ? _small : _normal, color, 24f + x[i], y, (i + 1 < x.Length ? x[i + 1] : 672f) - x[i] - 6f, 20f);
            }
            Row(TestsTop, Dim, L.Say("Derniers tests", "Last tests"), "Test", L.Say("Profil", "Profile"), L.Say("Limite en place", "Limit in place"), L.Say("Résultat", "Result"));
            int line = 0;
            foreach (var t in _tests.Tests.Take(6))
                Row(TestsTop + 22 + 22 * line++, Fore, t.Date.ToString("dd/MM HH:mm"), TestText.Name(t), TestText.Profile(t.Profile, t.ProfileSource), TestText.Limit(t.CpuLimit), TestText.Result(t));
        }

        private void PaintCurve(Graphics g)
        {
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(31, 34, 43)))
            {
                g.FillRectangle(brush, R(24f, 300f, 672f, 180f));
            }
            Line((HeatSample s) => s.Sensors.Cpu, 30.0, 105.0, Warning);
            Line((HeatSample s) => s.Sensors.Gpu, 30.0, 105.0, Good);
            Line((HeatSample s) => s.CpuMhz, 0.0, 5000.0, Blue);
            Write(g, L.Say("Processeur °C", "Processor °C"), _small, Warning, 24f, 486f, 110f, 18f);
            Write(g, L.Say("Carte graphique °C", "Graphics card °C"), _small, Good, 140f, 486f, 140f, 18f);
            Write(g, L.Say("Fréquence du processeur", "Processor frequency"), _small, Blue, 286f, 486f, 200f, 18f);
            using (SolidBrush brush2 = new SolidBrush(Track))
            {
                g.FillRectangle(brush2, R(24f, 290f, 672f, 6f));
            }
            using (SolidBrush brush3 = new SolidBrush(Accent))
            {
                g.FillRectangle(brush3, R(24f, 290f, (float)(672.0 * _fraction), 6f));
            }
            void Line(Func<HeatSample, double?> value, double low, double high, Color color)
            {
                PointF[] array = (from p in _curve.Select((HeatSample s, int i) => new
                    {
                        i = i,
                        v = value(s)
                    })
                    where p.v.HasValue
                    select new PointF((float)(24.0 + 672.0 * (double)p.i / (double)Math.Max(60, _curve.Count)) * _scale, (float)(300.0 + 180.0 * (1.0 - Math.Max(0.0, Math.Min(1.0, (p.v.Value - low) / (high - low))))) * _scale)).ToArray();
                if (array.Length < 2)
                {
                    return;
                }
                using Pen pen = new Pen(color, 2f * _scale);
                g.DrawLines(pen, array);
            }
        }

        /// <summary>The heating without a limit, then the last limits of a search.</summary>
        private void PaintSteps(Graphics g, TestRecord search)
        {
            float[] right = { 100f, 250f, 380f };
            void Row(float y, Color color, Color temperature, string note, params string[] cells)
            {
                for (int i = 0; i < cells.Length; i++)
                    Write(g, cells[i], color == Dim ? _small : _normal, i == 2 ? temperature : color, 24f + right[i] - 130f, y, 130f, 20f, StringAlignment.Far);
                Write(g, note, _normal, Warning, 24f + 400f, y, 272f, 20f);
            }
            Row(268f, Dim, Dim, "", L.Say("Limite", "Limit"), L.Say("Fréquence réelle", "Real frequency"), L.Say("Température", "Temperature"));
            var steps = search.Steps.Take(1).Concat(search.Steps.Skip(Math.Max(1, search.Steps.Count - 5)));
            int line = 0;
            foreach (var s in steps)
                Row(290f + 22f * line++, Fore, s.Temperature < search.Threshold ? Good : Red, s.Throttled ? L.Say("bridé par la chaleur", "held back by heat") : "",
                    s.Limit == 0 ? L.Say("aucune", "none") : TestText.Ghz(s.Limit), TestText.Ghz(s.Mhz), s.Temperature.HasValue ? s.Temperature.Value.ToString("0") + " °C" : "–");
        }

        private void Write(Graphics g, string text, Font font, Color color, float x, float y, float width, float height, StringAlignment alignment = StringAlignment.Near)
        {
            using SolidBrush brush = new SolidBrush(color);
            using StringFormat format = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = alignment,
                Trimming = StringTrimming.EllipsisCharacter
            };
            g.DrawString(text, font, brush, R(x, y, width, height), format);
        }

        private int S(float v)
        {
            return (int)Math.Round(v * _scale);
        }

        private RectangleF R(float x, float y, float w, float h)
        {
            return new RectangleF(x * _scale, y * _scale, w * _scale, h * _scale);
        }

        private Font MakeFont(float size, FontStyle style)
        {
            return new Font("Segoe UI", size * _scale, style, GraphicsUnit.Pixel);
        }

        private void SetUp(Button b, Rectangle bounds, Color back, Color fore, Font font, Action click)
        {
            b.Bounds = new Rectangle(S(bounds.X), S(bounds.Y), S(bounds.Width), S(bounds.Height));
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Font = font;
            b.Cursor = Cursors.Hand;
            b.Click += delegate
            {
                click();
            };
            base.Controls.Add(b);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                Font[] array = new Font[4] { _title, _bold, _normal, _small };
                for (int i = 0; i < array.Length; i++)
                {
                    array[i]?.Dispose();
                }
            }
        }
    }
}
