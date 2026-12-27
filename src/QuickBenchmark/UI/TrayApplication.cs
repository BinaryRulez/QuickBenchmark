using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Setup;
using QuickBenchmark.Tuning;
using Timer = System.Windows.Forms.Timer;

namespace QuickBenchmark.UI
{
    /// <summary>The notification-area application: icon, menu, benchmark runs and update checks.</summary>
    internal sealed class TrayApplication : ApplicationContext
    {
        private static readonly TimeSpan UpdateCheckPeriod = TimeSpan.FromHours(24);

        private readonly Settings _settings;
        private readonly History _history = new History(AppInfo.HistoryFile);
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly Icon _idleIcon = ArmIcon.Create(false), _runningIcon = ArmIcon.Create(true);
        private readonly Font _boldFont;
        private readonly MainForm _window;
        private readonly OptimizerForm _optimizer;
        private readonly Timer _updateTimer = new Timer { Interval = 5000 };
        private readonly SynchronizationContext _ui;
        private readonly EventWaitHandle _quitEvent, _showEvent;
        private readonly RegisteredWaitHandle _quitWait, _showWait;
        private CancellationTokenSource _run;
        private ReleaseInfo _update;
        private IReadOnlyList<GpuAdapter> _otherGpus = new GpuAdapter[0];
        private bool _updateAnnounced, _updating, _exiting;

        public TrayApplication(Settings settings, string startupNotice)
        {
            _settings = settings;
            _boldFont = new Font(_menu.Font, FontStyle.Bold);
            _window = new MainForm(_history); // also installs the WinForms synchronization context
            _ui = SynchronizationContext.Current;
            _window.RunRequested += (s, e) => StartBenchmark(null);
            _window.RunOnGpuRequested += StartBenchmark;
            _window.CancelRequested += (s, e) => _run?.Cancel();
            _window.HallOfFameRequested += OnHallOfFame;
            _window.OptimizeRequested += (s, e) => _optimizer.BringUp();
            _optimizer = new OptimizerForm(settings, new PowerTuner(new WindowsPowerPlan(), AppInfo.PowerBackupFile), _history, () => _run != null, () => StartBenchmark(null));

            Autostart.Enable(AppInfo.InstalledExe);

            _tray = new NotifyIcon { ContextMenuStrip = _menu, Icon = _idleIcon };
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) _window.BringUp(); };
            _tray.BalloonTipClicked += (s, e) => _window.BringUp();
            BuildMenu();
            UpdateTooltip(null);
            _tray.Visible = true;

            // Signals from the installer (quit before an update) and from a second launch (show the window).
            _quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppInfo.QuitEventName);
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppInfo.ShowEventName);
            _quitWait = ThreadPool.RegisterWaitForSingleObject(_quitEvent, (s, t) => _ui.Post(_ => ExitApplication(), null), null, Timeout.Infinite, true);
            _showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent, (s, t) => _ui.Post(_ => _window.BringUp(), null), null, Timeout.Infinite, false);

            if (startupNotice != null) Notify(startupNotice, ToolTipIcon.Info);

            LoadGpus();

            // First check shortly after start, then hourly (at most one request per day).
            _updateTimer.Tick += async (s, e) =>
            {
                _updateTimer.Interval = 60 * 60 * 1000;
                await CheckForUpdateAsync(false);
            };
            if (!AppInfo.PersonalBuild) _updateTimer.Start();
        }

        private async void LoadGpus()
        {
            var gpus = await Task.Run((Func<IReadOnlyList<GpuAdapter>>)BenchmarkRunner.FindAdapters);
            if (_exiting) return;
            _otherGpus = gpus.Skip(1).ToList();
            _window.SetOtherGpus(_otherGpus);
            BuildMenu();
        }

        // ---- Benchmark ---------------------------------------------------------

        /// <param name="gpuName">Null for the default graphics adapter.</param>
        private async void StartBenchmark(string gpuName)
        {
            if (_run != null || _exiting || _optimizer.Busy) return;
            _window.BringUp();
            using (_run = new CancellationTokenSource())
            {
                _tray.Icon = _runningIcon;
                BuildMenu();
                var progress = new Progress<BenchmarkProgress>(p =>
                {
                    if (_run == null || _exiting) return; // a late report
                    _window.SetProgress(p);
                    UpdateTooltip(p.Fraction);
                });
                _window.SetProgress(new BenchmarkProgress());
                BenchmarkResult result = null;
                try
                {
                    result = await BenchmarkRunner.RunAsync(AppInfo.DataDir, gpuName, _settings.UseAdministrator, progress, _run.Token);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Log.Error("Benchmark failed", ex);
                    if (!_exiting) Notify(L.T.Format(L.T.RunFailedFormat, ex.Message), ToolTipIcon.Error);
                }
                _run = null;
                if (_exiting) return;

                if (result != null) _history.Add(result);
                if (result != null && result.AdministratorRefused)
                {
                    // Do not ask again at every run.
                    _settings.UseAdministrator = false;
                    Notify(L.T.AdministratorRefused, ToolTipIcon.Info);
                }
                _window.SetProgress(null);
                if (result != null) _window.ShowResult(result);
                _tray.Icon = _idleIcon;
                BuildMenu();
                UpdateTooltip(null);
                if (result != null && Form.ActiveForm != _window)
                    Notify(result.Overall.HasValue ? L.T.Format(L.T.FinishedFormat, result.Overall) : L.T.FinishedPartial, ToolTipIcon.Info);
            }
        }

        private void UpdateTooltip(double? fraction)
        {
            var t = L.T;
            int? last = _history.Runs.FirstOrDefault()?.Overall;
            _tray.Text = fraction.HasValue ? t.Format(t.TooltipRunningFormat, fraction.Value * 100)
                : last.HasValue ? t.Format(t.TooltipScoreFormat, last) : t.TooltipIdle;
        }

        // ---- Menu --------------------------------------------------------------

        private void BuildMenu()
        {
            var t = L.T;
            _menu.Items.Clear();
            if (_run == null) _menu.Items.Add(new ToolStripMenuItem(t.MenuRun, null, (s, e) => StartBenchmark(null)) { Font = _boldFont });
            else _menu.Items.Add(t.MenuCancel, null, (s, e) => _run?.Cancel());
            if (_run == null)
                foreach (var gpu in _otherGpus) _menu.Items.Add(ResultText.TestButton(gpu, t), null, (s, e) => StartBenchmark(gpu.Name));
            _menu.Items.Add(t.MenuOpen, null, (s, e) => _window.BringUp());
            _menu.Items.Add(new ToolStripMenuItem(L.Say("Optimiser ce PC", "Optimize this PC"), null, (s, e) => _optimizer.BringUp()) { Font = _boldFont, Enabled = _run == null });
            _menu.Items.Add(t.MenuGames, null, (s, e) => _window.ShowGames());
            _menu.Items.Add(t.MenuHallOfFame, null, (s, e) => Open(AppInfo.HallOfFameUrl));
            if (_settings.HallOfFameKey != null) _menu.Items.Add(t.MenuNickname, null, (s, e) => AskNickname());
            if (ElevatedSensors.Useful)
            {
                var administrator = new ToolStripMenuItem(t.MenuAdministrator) { Checked = _settings.UseAdministrator, Enabled = _run == null };
                administrator.Click += (s, e) =>
                {
                    _settings.UseAdministrator = !_settings.UseAdministrator;
                    BuildMenu();
                };
                _menu.Items.Add(administrator);
            }
            _menu.Items.Add(new ToolStripSeparator());

            var language = new ToolStripMenuItem(t.MenuLanguage);
            language.DropDownItems.Add(LanguageItem(t.MenuLanguageSystem, "auto"));
            language.DropDownItems.Add(LanguageItem("English", "en"));
            language.DropDownItems.Add(LanguageItem("Français", "fr"));
            _menu.Items.Add(language);

            bool newer = Updater.IsNewer(_update);
            var update = new ToolStripMenuItem(newer ? t.Format(t.MenuInstallUpdateFormat, _update.Version.ToString(3)) : t.MenuCheckUpdates,
                null, async (s, e) => await OnUpdateMenuAsync()) { Enabled = !_updating };
            if (newer) update.Font = _boldFont;
            if (!AppInfo.PersonalBuild) _menu.Items.Add(update);
            _menu.Items.Add(t.Format(t.MenuAboutFormat, AppInfo.VersionString), null, (s, e) => Open(AppInfo.RepoUrl));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(t.MenuQuit, null, (s, e) =>
            {
                // "Quit" also removes the autostart entry; launching the app again restores it.
                Autostart.Disable();
                ExitApplication();
            });
        }

        private ToolStripMenuItem LanguageItem(string text, string value)
        {
            var item = new ToolStripMenuItem(text) { Checked = string.Equals(_settings.Language, value, StringComparison.OrdinalIgnoreCase) };
            item.Click += (s, e) =>
            {
                _settings.Language = value;
                L.Apply(value);
                BuildMenu();
                if (_run == null) UpdateTooltip(null);
                _window.ApplyTexts();
                _optimizer.ApplyTexts();
            };
            return item;
        }

        private static void Open(string url)
        {
            try { Process.Start(url); }
            catch (Exception ex) { Log.Error("Could not open the browser", ex); }
        }

        private void Notify(string text, ToolTipIcon icon) => _tray.ShowBalloonTip(5000, "QuickBenchmark", text, icon);

        // ---- Hall of Fame ------------------------------------------------------

        /// <returns>False when the user gave up.</returns>
        private bool AskNickname()
        {
            using (var form = new NicknameForm(_settings.Nickname))
            {
                // Over the main window when it is open, alone on the screen otherwise.
                if (form.ShowDialog(_window.Visible ? _window : null) != DialogResult.OK) return false;
                _settings.Nickname = form.Nickname;
                return true;
            }
        }

        private async void OnHallOfFame(BenchmarkResult run)
        {
            if (run.HallOfFameId.HasValue)
            {
                Open(HallOfFame.PageUrl(run.HallOfFameId.Value, _settings.HallOfFameKey));
                return;
            }
            if (_settings.HallOfFameKey == null)
            {
                if (!AskNickname()) return;
                _settings.HallOfFameKey = HallOfFame.NewKey();
                BuildMenu();
            }
            _window.SetSending(true);
            try
            {
                var answer = await HallOfFame.SendAsync(AppInfo.HallOfFameUrl, run, _settings.Nickname, _settings.HallOfFameKey);
                run.HallOfFameId = (long?)answer.GetDouble("id");
                _history.Save();
                if (!_exiting) Notify(L.T.HallOfFameSent, ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                Log.Error("Hall of Fame", ex);
                if (!_exiting) Notify(L.T.Format(L.T.HallOfFameFailedFormat, ex.Message.StartsWith("HTTP 429") ? L.T.HallOfFameLimit : L.T.HallOfFameOffline), ToolTipIcon.Warning);
            }
            if (!_exiting) _window.SetSending(false);
        }

        // ---- Updates -----------------------------------------------------------

        private async Task OnUpdateMenuAsync()
        {
            if (!Updater.IsNewer(_update))
            {
                await CheckForUpdateAsync(true);
                return;
            }
            _updating = true;
            BuildMenu();
            try
            {
                Notify(L.T.UpdateDownloading, ToolTipIcon.Info);
                await Updater.DownloadAndInstallAsync(_update);
                // The downloaded installer signals this instance to quit, then starts the new version.
            }
            catch (Exception ex)
            {
                Log.Error("Update failed", ex);
                Notify(L.T.Format(L.T.UpdateFailedFormat, ex.Message), ToolTipIcon.Error);
                _updating = false;
                BuildMenu();
            }
        }

        private async Task CheckForUpdateAsync(bool interactive)
        {
            // Never in the middle of a benchmark: the network and CPU use would disturb it.
            if (!interactive && (_run != null || _optimizer.Busy || DateTimeOffset.Now - _settings.LastUpdateCheck < UpdateCheckPeriod)) return;
            try
            {
                var latest = await Updater.GetLatestAsync();
                if (_exiting) return;
                _settings.LastUpdateCheck = DateTimeOffset.Now;
                if (Updater.IsNewer(latest))
                {
                    _update = latest;
                    BuildMenu();
                    if (interactive || !_updateAnnounced)
                        Notify(L.T.Format(L.T.UpdateAvailableFormat, latest.Version.ToString(3)), ToolTipIcon.Info);
                    _updateAnnounced = true;
                }
                else if (interactive) Notify(L.T.Format(L.T.UpToDateFormat, AppInfo.VersionString), ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                Log.Error("Update check failed", ex);
                if (interactive && !_exiting) Notify(L.T.Format(L.T.UpdateCheckFailedFormat, ex.Message), ToolTipIcon.Warning);
            }
        }

        // ---- Lifetime ----------------------------------------------------------

        private void ExitApplication()
        {
            if (_exiting) return;
            _exiting = true;
            _run?.Cancel();
            _optimizer.Stop();
            _updateTimer.Stop();
            _tray.Visible = false;
            _window.Hide();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _quitWait.Unregister(null);
                _showWait.Unregister(null);
                _quitEvent.Dispose();
                _showEvent.Dispose();
                _updateTimer.Dispose();
                _tray.Dispose();
                _menu.Dispose();
                _window.Dispose();
                _optimizer.Dispose();
                _boldFont.Dispose();
                _idleIcon.Dispose();
                _runningIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
