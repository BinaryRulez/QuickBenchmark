using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.UI;

namespace QuickBenchmark.Setup
{
    /// <summary>
    /// "--self-test DIR": run by CI on the published exe. Runs the whole benchmark and writes the results,
    /// pictures of the graphics tests, of the icon and of the window into DIR. Exit code 0 = OK.
    /// </summary>
    internal static class SelfTest
    {
        private static readonly StringBuilder Report = new StringBuilder();
        private static int _failures;

        public static int Run(string dir)
        {
            dir = Path.GetFullPath(dir);
            Directory.CreateDirectory(dir);
            Log.FilePath = Path.Combine(dir, "error.log");
            Report.AppendLine("QuickBenchmark " + AppInfo.VersionString + " self-test");

            BenchmarkResult result = null;
            Check("benchmark", () =>
            {
                result = BenchmarkRunner.RunAsync(dir, null, CancellationToken.None).GetAwaiter().GetResult();
                foreach (var c in result.Categories) if (c.Error != null) throw new Exception(c.Category + ": " + c.Error);
                if (!result.Overall.HasValue) throw new Exception("no overall score");
            });
            if (result != null) Report.AppendLine(ResultText.Export(result, Strings.En));

            Check("graphics pictures", () => CaptureGraphics(dir));
            Check("icons", () =>
            {
                foreach (int size in new[] { 16, 20, 24, 32, 64 })
                    using (var bmp = BoltIcon.Draw(size, false)) bmp.Save(Path.Combine(dir, "icon-" + size + ".png"), ImageFormat.Png);
                using (BoltIcon.Create(true)) { }
            });
            Check("window", () =>
            {
                string file = Path.Combine(dir, "results.json");
                var history = new History(file);
                CaptureWindow(history, "fr", null, Path.Combine(dir, "window-empty.png"));
                if (result != null) history.Add(result);
                var reloaded = new History(file);
                if (result != null && reloaded.Runs[0].Overall != result.Overall) throw new Exception("history round trip");
                CaptureWindow(reloaded, "en", null, Path.Combine(dir, "window-en.png"));
                CaptureWindow(reloaded, "fr", null, Path.Combine(dir, "window-fr.png"));
                CaptureWindow(reloaded, "fr", new BenchmarkProgress { Category = Category.Graphics, Fraction = 0.5 }, Path.Combine(dir, "window-running.png"));
            });

            Report.AppendLine(_failures == 0 ? "PASSED" : "FAILED (" + _failures + ")");
            File.WriteAllText(Path.Combine(dir, "self-test.txt"), Report.ToString(), Encoding.UTF8);
            return _failures == 0 ? 0 : 1;
        }

        private static void Check(string name, Action action)
        {
            try
            {
                action();
                Report.AppendLine("OK   " + name);
            }
            catch (Exception ex)
            {
                _failures++;
                Report.AppendLine("FAIL " + name + ": " + ex);
            }
        }

        private static void CaptureGraphics(string dir)
        {
            using (var gpu = new GpuBenchmark())
            {
                Report.AppendLine("     adapter: " + gpu.AdapterName);
                foreach (bool scene in new[] { false, true })
                    using (var bmp = gpu.Capture(scene))
                    {
                        if (bmp.GetPixel(bmp.Width / 2, bmp.Height / 2) == bmp.GetPixel(bmp.Width / 3, bmp.Height / 3)) throw new Exception("blank picture");
                        bmp.Save(Path.Combine(dir, scene ? "gpu-scene.png" : "gpu-pixels.png"), ImageFormat.Png);
                    }
            }
        }

        private static void CaptureWindow(History history, string language, BenchmarkProgress? progress, string file)
        {
            L.Apply(language);
            using (var form = new MainForm(history))
            {
                form.SetProgress(progress);
                form.Show();
                Application.DoEvents();
                using (var bmp = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bmp, new Rectangle(Point.Empty, form.Size));
                    bmp.Save(file, ImageFormat.Png);
                }
            }
        }
    }
}
