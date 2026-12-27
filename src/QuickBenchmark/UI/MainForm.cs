using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Setup;

namespace QuickBenchmark.UI
{
    /// <summary>
    /// The main window: overall score, a tab with one bar per category, a tab with game estimates, and the history. Everything but the buttons is
    /// painted by hand. Closing the window only hides it; the app stays in the notification area.
    /// </summary>
    internal sealed class MainForm : Form
    {
        // Layout in pixels at 100 % scaling.
        private const int W = 860, Pad = 24;
        public const int H = 676;
        private const int RowsTop = 238, RowHeight = 58, HistoryTop = RowsTop + 5 * RowHeight + 8, HistoryRow = 22, HistoryRows = 4;

        private static readonly Color Back = Color.FromArgb(24, 26, 33), Track = Color.FromArgb(46, 50, 62), Fore = Color.FromArgb(240, 242, 247),
            Dim = Color.FromArgb(160, 167, 184), Accent = Color.FromArgb(255, 200, 30), Warning = Color.FromArgb(255, 150, 90),
            Selected = Color.FromArgb(40, 44, 56), Good = Color.FromArgb(110, 210, 130), Bad = Color.FromArgb(240, 105, 95);

        private readonly History _history;
        private readonly OptimizerPanel _optimizer;
        private readonly float _scale;
        /// <summary>How far opening the panel moved the window to the left, to keep it on the screen.</summary>
        private int _movedBy;
        private readonly Button _run = new Button(), _copy = new Button(), _profile = new Button(), _otherGpu = new Button(), _hallOfFame = new Button(), _optimize = new Button();
        private readonly ContextMenuStrip _profileMenu = new ContextMenuStrip();
        private readonly Button _scoresTab = new Button(), _gamesTab = new Button(), _medium = new Button(), _maximum = new Button();
        private readonly Font _title, _huge, _bold, _normal, _small;
        private BenchmarkResult _shown;
        private BenchmarkProgress? _progress;
        private int _firstHistoryRow;
        private IReadOnlyList<GpuAdapter> _otherGpus = new GpuAdapter[0];
        private bool _showGames, _sending;
        private Quality _quality = Quality.Maximum;
        /// <summary>Profile of the game estimates; null = the one of the run.</summary>
        private PerformanceProfile? _gamesProfile;
        private readonly Dictionary<PerformanceProfile, Button> _gamesProfiles = new Dictionary<PerformanceProfile, Button>();

        /// <summary>With the name of the graphics adapter.</summary>
        public event Action<string> RunOnGpuRequested;
        /// <summary>To send this run, or to show it if it was already sent.</summary>
        public event Action<BenchmarkResult> HallOfFameRequested;
        public event EventHandler RunRequested, CancelRequested;

        /// <param name="optimizer">The panel that the window shows on its right when asked.</param>
        public MainForm(History history, OptimizerPanel optimizer)
        {
            _history = history;
            _optimizer = optimizer;
            _shown = history.Runs.FirstOrDefault();
            _scale = FitScale();

            Text = "QuickBenchmark";
            Icon = Program.AppIcon;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(W), S(H));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Back;
            ForeColor = Fore;
            DoubleBuffered = true;

            _title = MakeFont(20, FontStyle.Bold);
            _huge = MakeFont(46, FontStyle.Bold);
            _bold = MakeFont(15, FontStyle.Bold);
            _normal = MakeFont(14, FontStyle.Regular);
            _small = MakeFont(12, FontStyle.Regular);

            SetUpButton(_run, new Rectangle(W - Pad - 240, 82, 240, 40), Accent, Color.Black);
            SetUpButton(_hallOfFame, new Rectangle(W - Pad - 240, 128, 164, 28), Track, Accent);
            _hallOfFame.Font = _small;
            _hallOfFame.Click += (s, e) => HallOfFameRequested?.Invoke(_shown);
            SetUpButton(_copy, new Rectangle(W - Pad - 70, 128, 70, 28), Track, Fore);
            _copy.Font = _small;
            SetUpToggle(_scoresTab, new Rectangle(W - Pad - 360, 10, 90, 26), () => _showGames = false);
            SetUpToggle(_gamesTab, new Rectangle(W - Pad - 266, 10, 90, 26), () => _showGames = true);
            SetUpToggle(_medium, new Rectangle(Pad, RowsTop, 130, 24), () => _quality = Quality.Medium);
            SetUpToggle(_maximum, new Rectangle(Pad + 134, RowsTop, 130, 24), () => _quality = Quality.Maximum);
            SetUpButton(_otherGpu, new Rectangle(W - Pad - 240, 160, 240, 28), Track, Fore);
            _otherGpu.Font = _small;
            _otherGpu.AutoEllipsis = true;
            _otherGpu.Click += (s, e) => RunOnGpuRequested?.Invoke(_otherGpus[0].Name);
            foreach (var p in ProfileGain.All)
            {
                var button = _gamesProfiles[p] = new Button();
                SetUpToggle(button, new Rectangle(Pad + _gamesProfiles.Count * 134 - 134, 200, 130, 24), () => _gamesProfile = p);
            }
            SetUpButton(_optimize, new Rectangle(W - Pad - 160, 10, 160, 26), Good, Color.Black);
            _optimize.Font = _small;
            _optimize.Click += (s, e) => OpenOptimizer(!OptimizerOpen);
            _optimizer.Location = new Point(S(W), 0);
            _optimizer.BusyChanged += ApplyTexts;
            Controls.Add(_optimizer);
            SetUpButton(_profile, new Rectangle(Pad, 200, 100, 22), Track, Fore);
            _profile.Font = _small;
            _profile.AutoSize = true;
            _profile.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _profile.Click += (s, e) => { if (CanSetProfile) ShowProfileMenu(); };
            _run.Click += (s, e) => (_progress.HasValue ? CancelRequested : RunRequested)?.Invoke(this, EventArgs.Empty);
            _copy.Click += (s, e) => CopyResults();
            ApplyTexts();
        }

        // ---- State -------------------------------------------------------------

        /// <summary>Null when no benchmark is running.</summary>
        public void SetProgress(BenchmarkProgress? progress)
        {
            _progress = progress;
            ApplyTexts();
            if (progress == null) _optimizer.RefreshCheckup();
        }

        /// <summary>The graphics adapters that a normal run does not test.</summary>
        public void SetOtherGpus(IReadOnlyList<GpuAdapter> gpus)
        {
            _otherGpus = gpus;
            ApplyTexts();
        }

        public void SetSending(bool sending)
        {
            _sending = sending;
            ApplyTexts();
        }

        public void ShowResult(BenchmarkResult result)
        {
            _shown = result;
            _gamesProfile = null;
            _firstHistoryRow = 0;
            ApplyTexts();
        }

        public void ApplyTexts()
        {
            var t = L.T;
            _run.Text = _progress.HasValue ? t.Cancel : _shown == null ? t.Run : t.RunAgain;
            _copy.Text = t.Copy;
            _optimize.Text = OptimizerOpen ? "←  " + L.Say("Optimiser ce PC", "Optimize this PC") : L.Say("Optimiser ce PC", "Optimize this PC") + "  →";
            // A test of the panel and a benchmark would disturb each other.
            _run.Enabled = _otherGpu.Enabled = !_optimizer.Busy;
            _copy.Visible = _shown != null && !_progress.HasValue;
            _hallOfFame.Visible = _shown != null && !_progress.HasValue && HallOfFame.CanSend(_shown);
            _hallOfFame.Enabled = !_sending;
            _hallOfFame.Text = _sending ? t.HallOfFameSending : _shown?.HallOfFameId != null ? t.HallOfFameView : t.HallOfFameSend;
            // Not read back from Visible, which is false as long as the window itself is hidden.
            bool otherGpu = _otherGpus.Count > 0 && !_progress.HasValue, profile = _shown != null && _shown.IsLaptop && !_progress.HasValue;
            _otherGpu.Visible = otherGpu;
            if (otherGpu) _otherGpu.Text = ResultText.TestButton(_otherGpus[0], t);
            bool gamesProfiles = profile && _showGames && ProfileGain.All.Any(p => Change(p) != null);
            foreach (var b in _gamesProfiles)
            {
                bool tested = profile && b.Key == _shown.Profile;
                b.Value.Visible = gamesProfiles && (tested || Change(b.Key) != null);
                b.Value.Text = tested ? t.Format(t.TestedProfileFormat, t.Profiles[b.Key]) : t.Profiles[b.Key];
                Highlight(b.Value, b.Key == (_gamesProfile ?? _shown?.Profile));
            }
            _profile.Visible = profile && !gamesProfiles;
            // A profile read from the firmware is a fact: only the others can be corrected.
            _profile.Cursor = profile && CanSetProfile ? Cursors.Hand : Cursors.Default;
            if (profile) _profile.Text = ResultText.Profile(_shown, t) + (CanSetProfile ? "  ▾" : "");
            _scoresTab.Text = t.TabScores;
            _gamesTab.Text = t.TabGames;
            _medium.Text = t.Qualities[Quality.Medium];
            _maximum.Text = t.Qualities[Quality.Maximum];
            Highlight(_scoresTab, !_showGames);
            Highlight(_gamesTab, _showGames);
            Highlight(_medium, _quality == Quality.Medium);
            Highlight(_maximum, _quality == Quality.Maximum);
            _medium.Visible = _maximum.Visible = _showGames;
            Invalidate();
        }

        public void SetGamesProfile(PerformanceProfile profile)
        {
            _gamesProfile = profile;
            ApplyTexts();
        }

        public void ShowGames()
        {
            _showGames = true;
            ApplyTexts();
            BringUp();
        }

        private bool OptimizerOpen => ClientSize.Width > S(W);

        /// <summary>Widens the window to the right for the panel, or puts it back.</summary>
        public void OpenOptimizer(bool open)
        {
            if (open == OptimizerOpen) return;
            var screen = Screen.FromControl(this).WorkingArea;
            ClientSize = new Size(S(W) + (open ? S(OptimizerPanel.W) : 0), ClientSize.Height);
            if (open)
            {
                int left = Math.Max(screen.Left, Math.Min(Left, screen.Right - Width));
                _movedBy = Math.Max(0, Left - left);
                Left -= _movedBy;
            }
            else
            {
                Left += _movedBy;
                _movedBy = 0;
            }
            _optimizer.Visible = open;
            if (open) _optimizer.ShowUp();
            ApplyTexts();
        }

        public void ShowOptimizer()
        {
            BringUp();
            OpenOptimizer(true);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _optimizer.RefreshCheckup();
        }

        public void BringUp()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        /// <summary>What another profile changes for the run on screen; null when unknown or for the profile of the run.</summary>
        private ProfileGain Change(PerformanceProfile? target) =>
            _shown == null || !target.HasValue ? null : ProfileGain.To(target.Value, _shown, _history.Runs);

        private bool CanSetProfile => !_shown.Profile.HasValue || _shown.ProfileSource != ProfileSource.Manufacturer;

        private void ShowProfileMenu()
        {
            var t = L.T;
            var run = _shown;
            _profileMenu.Items.Clear();
            foreach (PerformanceProfile p in Enum.GetValues(typeof(PerformanceProfile)))
                _profileMenu.Items.Add(new ToolStripMenuItem(t.Profiles[p], null, (s, e) => SetProfile(run, p, ProfileSource.User)) { Checked = run.Profile == p });
            _profileMenu.Show(_profile, new Point(0, _profile.Height));
        }

        private void SetProfile(BenchmarkResult run, PerformanceProfile? profile, ProfileSource source)
        {
            run.Profile = profile;
            run.ProfileSource = source;
            _gamesProfile = null;
            _history.Save();
            ApplyTexts();
        }

        private void CopyResults()
        {
            try
            {
                Clipboard.SetText(ResultText.Export(_shown, _history.Runs, L.T));
                _copy.Text = L.T.Copied;
            }
            catch (System.Runtime.InteropServices.ExternalException ex) { Log.Error("Clipboard", ex); } // held by another app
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

        // ---- History -------------------------------------------------------------

        private int HistoryIndexAt(Point p)
        {
            int row = (int)Math.Floor((p.Y / _scale - HistoryTop - 24) / HistoryRow);
            int index = _firstHistoryRow + row;
            return row >= 0 && row < HistoryRows && index < _history.Runs.Count ? index : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = HistoryIndexAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int index = HistoryIndexAt(e.Location);
            if (index >= 0)
            {
                _shown = _history.Runs[index];
                _gamesProfile = null;
                ApplyTexts();
            }
            base.OnMouseClick(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int last = Math.Max(0, _history.Runs.Count - HistoryRows);
            _firstHistoryRow = Math.Max(0, Math.Min(last, _firstHistoryRow - Math.Sign(e.Delta)));
            Invalidate();
            base.OnMouseWheel(e);
        }

        // ---- Painting --------------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var t = L.T;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            ArmIcon.Paint(g, R(Pad, 18, 32, 32), _progress.HasValue);
            Write(g, "QuickBenchmark", _title, Fore, Pad + 42, 12, 400, 26);
            if (_shown != null) Write(g, ResultText.Hardware(_shown, t), _small, Dim, Pad + 42, 38, W - 2 * Pad - 42, 18);

            if (_progress.HasValue) PaintProgress(g, t, _progress.Value);
            else PaintOverall(g, t);

            if (_showGames) PaintGames(g, t);
            else
            {
                int y = RowsTop;
                foreach (Category c in Enum.GetValues(typeof(Category)))
                {
                    PaintCategory(g, t, c, y);
                    y += RowHeight;
                }
            }
            PaintHistory(g, t);
            Write(g, _showGames ? t.GamesNote : t.ReferenceNote, _small, Dim, Pad, H - 24, W - 2 * Pad, 18);
        }

        private void PaintProgress(Graphics g, Strings t, BenchmarkProgress p)
        {
            Write(g, t.Format(t.RunningFormat, t.Categories[p.Category]), _bold, Fore, Pad, 84, 460, 22);
            Bar(g, Pad, 116, 460, 12, p.Fraction);
            if (p.CpuTemperature.HasValue || p.GpuTemperature.HasValue)
                Write(g, ResultText.Temperatures(p.CpuTemperature, p.GpuTemperature, t), _small, Dim, Pad, 136, 460, 18);
        }

        private void PaintOverall(Graphics g, Strings t)
        {
            if (_shown == null)
            {
                Write(g, t.NoResult, _normal, Dim, Pad, 84, 480, 50);
                return;
            }
            string duration = string.Concat(new[] { ResultText.Duration(_shown, t), ResultText.CpuLimit(_shown, t) }.Where(x => x != null).Select(x => "  ·  " + x));
            Write(g, t.Overall + duration, _normal, Dim, Pad, 66, 480, 20);
            string score = ResultText.Score(_shown.Overall, t);
            Write(g, score, _huge, Accent, Pad - 4, 80, 300, 60);
            float width = g.MeasureString(score, _huge, PointF.Empty, StringFormat.GenericTypographic).Width / _scale;
            Write(g, _shown.Overall.HasValue ? t.Points : t.IncompleteResult, _normal, Dim, Pad + width + 8, 112, 240, 20);
            if (_shown.CpuThermal != null && _shown.GpuThermal != null)
                Write(g, ResultText.Temperatures(_shown.CpuThermal.MaxTemperature, _shown.GpuThermal.MaxTemperature, t, t.MaxTemperaturesFormat),
                    _small, Dim, Pad, 144, 500, 18);
            string status = ResultText.Throttling(_shown, t, out bool throttled);
            string warning = throttled ? status : _shown.SoftwareGpu ? t.SoftwareGpu : _shown.OnBattery ? t.OnBattery : null;
            if (warning != null) Write(g, warning, _small, Warning, Pad, 162, 490, 34);
            else if (status != null) Write(g, status, _small, Good, Pad, 162, 490, 18);
            if (!_profile.Visible) return;
            float x = _profile.Right / _scale + 12;
            var gains = ResultText.Gains(_shown, _history.Runs, t, false);
            Write(g, string.Join("\n", gains), _small, Dim, x, gains.Length > 1 ? 196 : 204, W - Pad - x, 36);
        }

        private void PaintCategory(Graphics g, Strings t, Category c, int y)
        {
            var result = _progress.HasValue ? null : _shown?[c];
            bool active = _progress.HasValue && _progress.Value.Category == c;
            Write(g, t.Categories[c], _bold, active ? Accent : Fore, Pad, y, 400, 20);
            int? score = result?.Score;
            Write(g, ResultText.Score(score, t), _bold, score.HasValue ? Fore : Dim, W - Pad - 120, y, 120, 20, StringAlignment.Far);
            // Full bar = 2000 points, twice the reference.
            Bar(g, Pad, y + 22, W - 2 * Pad, 8, Math.Min(1, (score ?? 0) / 2000.0));
            if (result != null) Write(g, ResultText.Details(result, t), _small, result.Error == null ? Dim : Warning, Pad, y + 33, W - 2 * Pad, 18);
        }

        private void PaintGames(Graphics g, Strings t)
        {
            const float column = 110, rowHeight = 34;
            var titles = new[] { "1080p", "1440p", "4K" };
            for (int i = 0; i < titles.Length; i++)
                Write(g, titles[i], _normal, Dim, W - Pad - (titles.Length - i) * column, RowsTop + 3, column, 20, StringAlignment.Far);

            var change = _progress.HasValue ? null : Change(_gamesProfile);
            if (!_progress.HasValue && _shown != null && ProfileGain.All.Any(p => Change(p) != null))
                Write(g, change == null ? t.FpsTested : change.Measured ? t.FpsMeasured : t.FpsEstimated, _small, Dim, Pad + 3 * 134 + 8, 205, W - 2 * Pad - 3 * 134 - 8, 18);

            float y = RowsTop + 34;
            foreach (var game in GameEstimator.Games)
            {
                using (var line = new SolidBrush(Track)) g.FillRectangle(line, R(Pad, y - 1, W - 2 * Pad, 1));
                Write(g, game.Name, _bold, Fore, Pad, y + 6, 340, 20);
                var fps = ResultText.Fps(game, _progress.HasValue ? null : _shown, _quality, change);
                for (int i = 0; i < fps.Length; i++)
                    Write(g, fps[i].HasValue ? "≈ " + fps[i] : "–", _bold, !fps[i].HasValue ? Dim : fps[i] >= 60 ? Good : fps[i] >= 30 ? Accent : Bad,
                        W - Pad - (fps.Length - i) * column, y + 6, column, 20, StringAlignment.Far);
                y += rowHeight;
            }
            if (!_progress.HasValue && !ResultText.Fps(GameEstimator.Games[0], _shown, _quality)[0].HasValue)
                Write(g, t.GamesUnavailable, _small, Dim, Pad, y + 2, W - 2 * Pad, 18);
        }

        private void PaintHistory(Graphics g, Strings t)
        {
            if (_history.Runs.Count == 0) return;
            var categories = (Category[])Enum.GetValues(typeof(Category));
            // Date, profile, duration and throttling, then one column per score.
            var widths = new[] { 156f, 142f, 64f, 66f }.Concat(Enumerable.Repeat((W - 2 * Pad - 428f) / (categories.Length + 1), categories.Length + 1)).ToArray();
            void Row(float y, string[] cells, Color color, Color throttling)
            {
                float x = Pad;
                for (int i = 0; i < cells.Length; i++)
                {
                    Write(g, cells[i], _small, i == 3 ? throttling : color, x, y, widths[i], 18, i < 2 ? StringAlignment.Near : StringAlignment.Far);
                    x += widths[i];
                }
            }

            Row(HistoryTop, new[] { t.HistoryTitle, t.HistoryProfile, t.HistoryDuration, t.HistoryThrottling, t.HistoryOverall }
                .Concat(categories.Select(c => t.ShortCategories[c])).ToArray(), Dim, Dim);
            int line = 0;
            foreach (var r in _history.Runs.Skip(_firstHistoryRow).Take(HistoryRows))
            {
                float y = HistoryTop + 24 + line++ * HistoryRow;
                if (r == _shown)
                    using (var brush = new SolidBrush(Selected)) g.FillRectangle(brush, R(Pad - 8, y - 2, W - 2 * Pad + 16, HistoryRow));
                Row(y, new[]
                    {
                        r.Date.LocalDateTime.ToString(t.DateFormat, t.Culture) + (r.IntegratedGpu ? " · " + t.IntegratedRun : ""),
                        ResultText.HistoryProfile(r, t), ResultText.ShortDuration(r) ?? "–", ResultText.ThrottlingCount(r, t, out bool throttled),
                    }.Concat(new[] { r.Overall }.Concat(categories.Select(c => r[c]?.Score)).Select(s => ResultText.Score(s, t))).ToArray(),
                    Fore, throttled ? Warning : Fore);
            }
        }

        private void Bar(Graphics g, float x, float y, float width, float height, double fraction)
        {
            using (var track = new SolidBrush(Track)) g.FillRectangle(track, R(x, y, width, height));
            var filled = R(x, y, (float)(width * Math.Max(0, Math.Min(1, fraction))), height);
            if (filled.Width < 1) return;
            using (var brush = new LinearGradientBrush(R(x - 1, y, width + 2, height), Color.FromArgb(255, 122, 26), Accent, 0f))
                g.FillRectangle(brush, filled);
        }

        private void Write(Graphics g, string text, Font font, Color color, float x, float y, float width, float height,
            StringAlignment alignment = StringAlignment.Near)
        {
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = alignment, Trimming = StringTrimming.EllipsisCharacter })
                g.DrawString(text, font, brush, R(x, y, width, height), format);
        }

        // ---- Helpers -----------------------------------------------------------------

        /// <summary>The Windows scaling, less if the window with its panel would not fit on the screen.</summary>
        public static float FitScale()
        {
            var screen = Screen.PrimaryScreen.WorkingArea;
            return Math.Min(Dpi.Scale, Math.Min(screen.Height * 0.93f / (H + 40), screen.Width * 0.99f / (W + OptimizerPanel.W)));
        }

        private int S(float v) => (int)Math.Round(v * _scale);
        private RectangleF R(float x, float y, float w, float h) => new RectangleF(x * _scale, y * _scale, w * _scale, h * _scale);
        private Font MakeFont(float size, FontStyle style) => new Font("Segoe UI", size * _scale, style, GraphicsUnit.Pixel);

        private void SetUpButton(Button b, Rectangle bounds, Color back, Color fore)
        {
            b.Bounds = new Rectangle(S(bounds.X), S(bounds.Y), S(bounds.Width), S(bounds.Height));
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Font = _bold;
            b.Cursor = Cursors.Hand;
            Controls.Add(b);
        }

        private void SetUpToggle(Button b, Rectangle bounds, Action select)
        {
            SetUpButton(b, bounds, Track, Fore);
            b.Font = _small;
            b.Click += (s, e) => { select(); ApplyTexts(); };
        }

        private static void Highlight(Button b, bool selected)
        {
            b.BackColor = selected ? Accent : Track;
            b.ForeColor = selected ? Color.Black : Fore;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) _profileMenu.Dispose();
            if (disposing) foreach (var f in new[] { _title, _huge, _bold, _normal, _small }) f?.Dispose();
        }
    }
}
