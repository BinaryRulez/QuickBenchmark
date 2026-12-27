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
    internal sealed class OptimizerForm : Form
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

        private const int W = 860;

        private const int H = 650;

        private const int Pad = 24;

        private const int Top0 = 156;

        private const int RowsTop = 268;

        private const int RowHeight = 44;

        private const int CurveTop = 300;

        private const int CurveHeight = 180;

        private const int FindingHeight = 62;

        private const int MaxFindings = 6;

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

        private readonly Button _optimize = new Button();

        private readonly Button _stairs = new Button();

        private readonly Button _test = new Button();

        private readonly Button _restore = new Button();

        private readonly Button _copy = new Button();

        private readonly Button _open = new Button();

        private readonly ComboBox _limit = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat
        };

        private readonly List<Button> _rowButtons = new List<Button>();

        private Tab _tab;

        private List<Finding> _findings;

        private bool _checking;

        private List<Trial> _trials;

        private List<HeatResult> _heat;

        private HeatResult _game;

        private readonly List<GameSession> _games = GameSession.Load(AppInfo.GamesFile);

        private List<Step> _steps;

        private bool _showSteps;

        private readonly List<HeatSample> _curve = new List<HeatSample>();

        private CancellationTokenSource _run;

        private double _fraction;

        private string _message = "";

        private Color _messageColor = Dim;

        public bool Busy => _run != null;

        private IEnumerable<Finding> ToFix => _findings.Where((Finding f) => f.Level != Level.Good).Take(6);

        public OptimizerForm(Settings settings, PowerTuner tuner, History history, Func<bool> benchmarkRunning, Action runBenchmark)
        {
            _settings = settings;
            _tuner = tuner;
            _history = history;
            _benchmarkRunning = benchmarkRunning;
            _runBenchmark = runBenchmark;
            _scale = Math.Min(Dpi.Scale, (float)Screen.PrimaryScreen.WorkingArea.Height * 0.93f / 690f);
            base.Icon = Program.AppIcon;
            base.AutoScaleMode = AutoScaleMode.None;
            base.ClientSize = new Size(S(860f), S(650f));
            base.FormBorderStyle = FormBorderStyle.FixedSingle;
            base.MaximizeBox = false;
            base.StartPosition = FormStartPosition.CenterScreen;
            BackColor = Back;
            DoubleBuffered = true;
            _title = MakeFont(22f, FontStyle.Bold);
            _bold = MakeFont(15f, FontStyle.Bold);
            _normal = MakeFont(14f, FontStyle.Regular);
            _small = MakeFont(12f, FontStyle.Regular);
            for (int i = 0; i < _tabs.Length; i++)
            {
                Tab tab = (Tab)i;
                SetUp(_tabs[i], new Rectangle(24 + i * 136, 76, 130, 34), Track, Fore, _bold, delegate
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
            SetUp(_restore, new Rectangle(656, 156, 180, 34), Track, Fore, _normal, RestoreOriginal);
            SetUp(_optimize, new Rectangle(24, 206, 230, 42), Track, Fore, _normal, RunTrials);
            SetUp(_stairs, new Rectangle(264, 206, 230, 42), Track, Fore, _normal, RunStairs);
            SetUp(_test, new Rectangle(504, 206, 200, 42), Track, Fore, _normal, RunHeatTest);
            SetUp(_copy, new Rectangle(24, 600, 200, 34), Good, Color.Black, _normal, CopyReport);
            SetUp(_open, new Rectangle(236, 600, 170, 34), Track, Fore, _normal, OpenReport);
            SetUp(_again, new Rectangle(676, 600, 160, 34), Track, Fore, _normal, RunCheckup);
            _limit.Bounds = new Rectangle(S(200f), S(159f), S(180f), S(30f));
            _limit.Font = _normal;
            _limit.BackColor = Track;
            _limit.ForeColor = Fore;
            base.Controls.Add(_limit);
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

        public void BringUp()
        {
            Show();
            if (base.WindowState == FormWindowState.Minimized)
            {
                base.WindowState = FormWindowState.Normal;
            }
            Activate();
            UpdateButtons();
            RefreshCheckup();
        }

        private void RefreshCheckup()
        {
            if (base.Visible && _findings == null && !Busy && !_benchmarkRunning())
            {
                RunCheckup();
            }
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            RefreshCheckup();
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

        internal void Preview(Tab tab, List<Finding> findings = null, List<Trial> trials = null, List<Step> steps = null, GameSession game = null)
        {
            _findings = findings ?? _findings;
            _trials = trials ?? _trials;
            _steps = steps ?? _steps;
            _showSteps = steps != null;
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
                _findings = null;
                _runBenchmark();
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

        private async void RunTrials()
        {
            await RunAsync(L.Say("Essais en cours", "Trials running"), game: false, async delegate(ElevatedSensors elevated, CancellationToken cancel)
            {
                List<Trial> trials = Optimizer.Candidates(_tuner.Original, HardwareInfo.BaseMhz, _tuner.HasBackup);
                await Optimizer.RunAsync(_tuner, trials, elevated, delegate(Trial trial, double fraction, HeatSample sample)
                {
                    Report(trial?.Name ?? L.Say("Mise en température", "Warming up"), fraction, sample);
                }, SayWaiting, cancel);
                _trials = trials;
                _showSteps = false;
                Trial trial2 = Optimizer.Recommend(trials);
                Say((trial2 == null) ? (L.Say("Rien n'a été changé, aucun conseil : ", "Nothing was changed, no advice: ") + (Optimizer.Problem(trials) ?? L.Say("mesures incomplètes", "incomplete measurements")) + ".") : (trial2.Original ? L.Say("Tes réglages sont déjà les meilleurs. Rien n'a été changé.", "Your settings are already the best. Nothing was changed.") : L.Say("Conseillé : " + trial2.Name + ". Clique sur « Utiliser » pour l'activer.", "Recommended: " + trial2.Name + ". Click “Use” to turn it on.")), (trial2 == null) ? Warning : Good);
            });
        }

        private async void RunStairs()
        {
            await RunAsync(L.Say("Recherche de la meilleure limite", "Looking for the best limit"), game: false, async delegate(ElevatedSensors elevated, CancellationToken cancel)
            {
                _steps = await Staircase.RunAsync(_tuner, elevated, delegate(uint limit, double fraction, HeatSample sample)
                {
                    Report(L.Say("Limite " + limit + " MHz", "Limit " + limit + " MHz"), fraction, sample);
                }, SayWaiting, cancel);
                _showSteps = true;
                uint? num = Staircase.Suggested(_steps);
                if (num.HasValue)
                {
                    Choose(num.Value);
                }
                object text;
                if (!num.HasValue)
                {
                    text = ((_steps.All((Step s) => s.Temperature.HasValue) && !Staircase.HotFrom(_steps, 85.0).HasValue) ? L.Say("Ton processeur ne dépasse jamais 85 °C : aucune limite nécessaire.", "Your processor never goes above 85 °C: no limit needed.") : (_steps.All((Step s) => s.Temperature.HasValue) ? L.Say("Même au plus bas, le processeur atteint 85 °C : le refroidissement a un problème.", "Even at the lowest step, the processor reaches 85 °C: the cooling has a problem.") : L.Say("Ce PC ne donne pas la température de son processeur : aucun conseil possible.", "This PC does not report its processor temperature: no advice possible.")));
                }
                else
                {
                    uint? num2 = num;
                    string french = "Conseillé : " + num2 + " MHz, le plus rapide sous 85 °C. Clique sur « Appliquer ».";
                    num2 = num;
                    text = L.Say(french, "Recommended: " + num2 + " MHz, the fastest below 85 °C. Click “Apply”.");
                }
                Say((string)text, num.HasValue ? Good : Warning);
            });
        }

        private void SayWaiting()
        {
            Say(L.Say("Windows fait sa maintenance. J'attends la fin pour ne pas fausser l'essai…", "Windows is doing its maintenance. Waiting for the end so that the trial stays fair…"), Dim);
        }

        private async void RunHeatTest()
        {
            await RunAsync(L.Say("Test de chauffe", "Heat test"), game: false, async delegate(ElevatedSensors elevated, CancellationToken cancel)
            {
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
                Say(L.Say("Test terminé. Le détail est dans le rapport.", "Test finished. The details are in the report."), Good);
            });
        }

        private async void WatchGame()
        {
            await RunAsync(L.Say("Lance ton jeu, en plein écran", "Start your game, full screen"), game: true, async delegate(ElevatedSensors elevated, CancellationToken cancel)
            {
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
            List<uint> list = (from v in new uint[2] { 0u, current }.Concat(Staircase.Limits(HardwareInfo.BaseMhz)).Distinct()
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
            return HeatReport.Compose(DateTime.Now, _tuner.Current, _tuner.HasBackup ? _tuner.Original : null, _heat, _trials, _game, _steps, _games, _findings);
        }

        private string FullReport()
        {
            bool num = _heat != null || _trials != null || _game != null || _steps != null;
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
            Text = "QuickBenchmark – " + L.Say("Optimiser ce PC", "Optimize this PC");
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
            int num = Staircase.Minutes(HardwareInfo.BaseMhz);
            _stairs.Text = L.Say("Trouver la limite (" + num + " min)", "Find the limit (" + num + " min)");
            _optimize.Text = L.Say("Comparer 5 réglages (" + Optimizer.Minutes(6) + " min)", "Compare 5 settings (" + Optimizer.Minutes(6) + " min)");
            _test.Text = L.Say("Test de chauffe (9 min)", "Heat test (9 min)");
            _copy.Text = L.Say("Copier pour Claude", "Copy for Claude");
            _open.Text = L.Say("Ouvrir le rapport", "Open the report");
            bool flag2 = _tab == Tab.Settings && !Busy;
            _stop.Visible = Busy;
            _record.Visible = _tab == Tab.Games && !Busy;
            ComboBox limit = _limit;
            Button apply = _apply;
            Button optimize = _optimize;
            Button stairs = _stairs;
            bool flag4 = (_test.Visible = flag2);
            bool flag6 = (stairs.Visible = flag4);
            bool flag8 = (optimize.Visible = flag6);
            bool visible = (apply.Visible = flag8);
            limit.Visible = visible;
            _restore.Visible = flag2 && _tuner.HasBackup;
            Button copy = _copy;
            visible = (_open.Visible = !Busy);
            copy.Visible = visible;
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
            if (flag2 && _trials != null && !_showSteps)
            {
                for (int j = 0; j < _trials.Count; j++)
                {
                    Trial trial = _trials[j];
                    bool flag11 = trial.Settings.Equals(powerSettings);
                    AddRowButton(flag11 ? L.Say("Actif", "Active") : L.Say("Utiliser", "Use"), 294 + j * 44, flag11, delegate
                    {
                        Use(trial.Settings, trial.Name);
                    });
                }
            }
            if (_tab == Tab.Checkup && !Busy && _findings != null)
            {
                int num2 = 0;
                foreach (Finding f in ToFix)
                {
                    string text = RemedyText(f.Remedy);
                    if (text != null)
                    {
                        AddRowButton(text, 168 + num2 * 62, inactive: false, delegate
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
            SetUp(button, new Rectangle(740, y, 96, 30), inactive ? Track : Accent, Color.Black, _small, click);
            _rowButtons.Add(button);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Write(graphics, L.Say("Optimiser ce PC", "Optimize this PC"), _title, Fore, 24f, 14f, 500f, 30f);
            Write(graphics, HardwareInfo.Model + "  ·  " + HardwareInfo.Cpu, _small, Dim, 24f, 46f, 812f, 18f);
            Write(graphics, _message, _bold, _messageColor, 24f, 122f, 812f, 24f);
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
                    g.FillRectangle(brush, R(24f, num, 812f, 56f));
                }
                using (SolidBrush brush2 = new SolidBrush((item.Level == Level.Bad) ? Red : Accent))
                {
                    g.FillRectangle(brush2, R(24f, num, 4f, 56f));
                }
                Write(g, item.Title, _bold, Fore, 40f, num + 3, 682f, 20f);
                Write(g, item.Detail, _small, Dim, 40f, num + 23, 682f, 32f);
                num += 62;
            }
            int num2 = _findings.Count((Finding f) => f.Level != Level.Good) - 6;
            string text = string.Join(", ", from f in _findings
                where f.Level == Level.Good
                select f.Title);
            if (text.Length > 0)
            {
                Write(g, "✓  " + L.Say("Déjà bon : ", "Already good: ") + text + "." + ((num2 > 0) ? L.Say("  Et " + num2 + " autre(s) piste(s) dans le rapport.", "  And " + num2 + " more in the report.") : ""), _normal, Good, 24f, num + 6, 812f, 44f);
            }
        }

        private void PaintGames(Graphics g)
        {
            if (_games.Count == 0)
            {
                Write(g, L.Say("1.  Clique sur « Enregistrer une partie » et réponds Oui à Windows.\n2.  Lance n'importe quel jeu en plein écran et joue au moins 5 minutes.\n3.  Ferme le jeu : les conseils s'affichent ici.\n\nWindows compte les images. Rien n'est ajouté ni changé dans le jeu.", "1.  Click “Record a game” and answer Yes to Windows.\n2.  Start any game full screen and play for at least 5 minutes.\n3.  Close the game: the advice shows up here.\n\nWindows counts the images. Nothing is added to the game or changed in it."), _normal, Dim, 24f, 216f, 812f, 160f);
                return;
            }
            GameSession gameSession = _games[_games.Count - 1];
            string text = ((gameSession.CpuLimit == 0) ? L.Say("aucune", "none") : (gameSession.CpuLimit + " MHz"));
            Write(g, gameSession.Game + "  ·  " + gameSession.Minutes.ToString("0") + " min  ·  " + L.Say("limite processeur : ", "processor limit: ") + text, _bold, Fore, 24f, 212f, 812f, 24f);
            Write(g, Number(gameSession.Usual, " images/s") + L.Say("  (1 % lent : ", "  (1 % low: ") + Number(gameSession.Low, "") + ")   ·   " + L.Say("processeur ", "processor ") + Number(gameSession.CpuC, " °C") + ", max " + Number(gameSession.CpuMaxC, " °C") + "   ·   " + L.Say("carte graphique ", "graphics card ") + Number(gameSession.GpuC, " °C") + L.Say(", occupée à ", ", busy at ") + Number(gameSession.GpuLoad, " %"), _normal, Dim, 24f, 238f, 812f, 22f);
            int num = 268;
            foreach (string item in gameSession.Advice().Take(3))
            {
                Write(g, "→  " + item, _normal, Accent, 24f, num, 812f, 40f);
                num += 43;
            }
            string text2 = gameSession.Compare(GameSession.Before(_games, gameSession));
            if (text2 != null)
            {
                Write(g, text2, _normal, Blue, 24f, num, 812f, 40f);
            }
            float[] array = new float[6] { 0f, 330f, 430f, 530f, 640f, 740f };
            string[] array2 = new string[6]
            {
                L.Say("Dernières parties", "Last games"),
                "Date",
                "Images/s",
                L.Say("1 % lent", "1 % low"),
                L.Say("Max proc.", "Max proc."),
                L.Say("Limite", "Limit")
            };
            for (int i = 0; i < array2.Length; i++)
            {
                Write(g, array2[i], _small, Dim, 24f + array[i], 446f, (i == 0) ? 320 : 95, 18f);
            }
            int num2 = 1;
            foreach (GameSession item2 in Enumerable.Reverse(_games).Take(5))
            {
                string[] array3 = new string[6]
                {
                    item2.Game,
                    item2.Date.ToString("dd/MM HH:mm"),
                    Number(item2.Usual, ""),
                    Number(item2.Low, ""),
                    Number(item2.CpuMaxC, " °C"),
                    (item2.CpuLimit == 0) ? "–" : item2.CpuLimit.ToString()
                };
                for (int j = 0; j < array3.Length; j++)
                {
                    Write(g, array3[j], _normal, Fore, 24f + array[j], 446 + 22 * num2, (j == 0) ? 320 : 95, 20f);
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
            if (_showSteps)
            {
                PaintSteps(g);
            }
            else if (_trials != null)
            {
                PaintTrials(g);
            }
            else
            {
                Write(g, L.Say("« Trouver la limite » monte la fréquence pas à pas et te conseille la plus rapide sous 85 °C.\n\n« Comparer 5 réglages » les essaie avec la carte graphique, comme en jeu.\n\nPC branché, jeux fermés. Tes réglages sont remis à la fin : rien n'est gardé sans ton clic. Aucun pilote n'est installé.", "“Find the limit” raises the frequency step by step and recommends the fastest one below 85 °C.\n\n“Compare 5 settings” tries them with the graphics card at work, as in a game.\n\nPC plugged in, games closed. Your settings are put back at the end: nothing is kept without your click. No driver is installed."), _normal, Dim, 24f, 278f, 812f, 180f);
            }
        }

        private void PaintCurve(Graphics g)
        {
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(31, 34, 43)))
            {
                g.FillRectangle(brush, R(24f, 300f, 812f, 180f));
            }
            Line((HeatSample s) => s.Sensors.Cpu, 30.0, 105.0, Warning);
            Line((HeatSample s) => s.Sensors.Gpu, 30.0, 105.0, Good);
            Line((HeatSample s) => s.CpuMhz, 0.0, 5000.0, Blue);
            Write(g, L.Say("Processeur °C", "Processor °C"), _small, Warning, 24f, 486f, 110f, 18f);
            Write(g, L.Say("Carte graphique °C", "Graphics card °C"), _small, Good, 140f, 486f, 140f, 18f);
            Write(g, L.Say("Fréquence du processeur", "Processor frequency"), _small, Blue, 286f, 486f, 200f, 18f);
            using (SolidBrush brush2 = new SolidBrush(Track))
            {
                g.FillRectangle(brush2, R(24f, 290f, 812f, 6f));
            }
            using (SolidBrush brush3 = new SolidBrush(Accent))
            {
                g.FillRectangle(brush3, R(24f, 290f, (float)(812.0 * _fraction), 6f));
            }
            void Line(Func<HeatSample, double?> value, double low, double high, Color color)
            {
                PointF[] array = (from p in _curve.Select((HeatSample s, int i) => new
                    {
                        i = i,
                        v = value(s)
                    })
                    where p.v.HasValue
                    select new PointF((float)(24.0 + 812.0 * (double)p.i / (double)Math.Max(60, _curve.Count)) * _scale, (float)(300.0 + 180.0 * (1.0 - Math.Max(0.0, Math.Min(1.0, (p.v.Value - low) / (high - low))))) * _scale)).ToArray();
                if (array.Length < 2)
                {
                    return;
                }
                using Pen pen = new Pen(color, 2f * _scale);
                g.DrawLines(pen, array);
            }
        }

        private void PaintSteps(Graphics g)
        {
            string[] array = new string[4]
            {
                L.Say("Limite", "Limit"),
                L.Say("Fréquence réelle", "Real frequency"),
                L.Say("Température", "Temperature"),
                ""
            };
            float[] array2 = new float[4] { 100f, 250f, 380f, 640f };
            for (int i = 0; i < array.Length; i++)
            {
                Write(g, array[i], _small, Dim, 24f + array2[i] - 130f, 268f, 130f, 18f, StringAlignment.Far);
            }
            for (int j = 0; j < _steps.Count; j++)
            {
                Step step = _steps[j];
                Color color = ((step.Temperature >= 90.0) ? Color.FromArgb(240, 105, 95) : ((step.Temperature >= 80.0) ? Accent : Good));
                string[] array3 = new string[4]
                {
                    Ghz(step.Limit),
                    Ghz(step.Mhz),
                    step.Temperature.HasValue ? (step.Temperature.Value.ToString("0") + " °C") : "–",
                    (step.Reached == false) ? L.Say("bridé, n'atteint pas la limite", "held back, below the limit") : ""
                };
                for (int k = 0; k < array3.Length; k++)
                {
                    Write(g, array3[k], _normal, k switch
                    {
                        3 => Dim, 
                        2 => color, 
                        _ => Fore, 
                    }, 24f + array2[k] - (float)((k == 3) ? 250 : 130), 290 + j * 21, (k == 3) ? 250 : 130, 20f, StringAlignment.Far);
                }
            }
            static string Ghz(double? mhz)
            {
                if (!mhz.HasValue)
                {
                    return "–";
                }
                return (mhz.Value / 1000.0).ToString("0.0", L.T.Culture) + " GHz";
            }
        }

        private void PaintTrials(Graphics g)
        {
            float[] array = new float[5] { 290f, 390f, 490f, 590f, 690f };
            string[] array2 = new string[5]
            {
                L.Say("Processeur", "Processor"),
                L.Say("Fréquence", "Frequency"),
                L.Say("Vitesse", "Speed"),
                L.Say("Graphique", "Graphics"),
                L.Say("Vit. graph.", "Gr. speed")
            };
            for (int i = 0; i < array2.Length; i++)
            {
                Write(g, array2[i], _small, Dim, 24f + array[i] - 100f, 268f, 100f, 18f, StringAlignment.Far);
            }
            Trial trial = _trials[0];
            Trial trial2 = Optimizer.Recommend(_trials);
            for (int j = 0; j < _trials.Count; j++)
            {
                Trial trial3 = _trials[j];
                float num = 292 + j * 44;
                using (SolidBrush brush = new SolidBrush(Track))
                {
                    g.FillRectangle(brush, R(24f, num - 1f, 812f, 1f));
                }
                Write(g, trial3.Name, _normal, (trial3 == trial2) ? Good : Fore, 24f, num + 4f, 210f, 20f);
                if (trial3 == trial2)
                {
                    Write(g, L.Say("conseillé", "recommended"), _small, Good, 24f, num + 22f, 200f, 18f);
                }
                if (trial3.Result != null)
                {
                    double? num2 = trial3.Result.WarmMean((HeatSample s) => s.CpuMhz);
                    string[] array3 = new string[5]
                    {
                        Degrees(trial3.Temperature),
                        num2.HasValue ? ((num2.Value / 1000.0).ToString("0.0", L.T.Culture) + " GHz") : "–",
                        Change(trial3.CpuWork, trial.CpuWork),
                        Degrees(trial3.Result.WarmMean((HeatSample s) => s.Sensors.Gpu)),
                        Change(trial3.GpuWork, trial.GpuWork)
                    };
                    for (int k = 0; k < array3.Length; k++)
                    {
                        Write(g, array3[k], _normal, Fore, 24f + array[k] - 100f, num + 10f, 100f, 20f, StringAlignment.Far);
                    }
                }
            }
            static string Change(double? v, double? from)
            {
                if (!(v > 0.0) || !(from > 0.0))
                {
                    return "–";
                }
                return (100.0 * (v.Value / from.Value - 1.0)).ToString("+0;-0;0") + " %";
            }
            static string Degrees(double? v)
            {
                if (!v.HasValue)
                {
                    return "–";
                }
                return v.Value.ToString("0") + " °C";
            }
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
