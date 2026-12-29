using System;
using System.Linq;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.UI;
using Xunit;

namespace QuickBenchmark.Tests
{
    public class GameEstimatorTests
    {
        /// <summary>A result with the given category scores.</summary>
        private static BenchmarkResult Make(double single, double multi, double graphics)
        {
            var r = new BenchmarkResult { Cpu = "CPU", Gpu = "GPU" };
            foreach (var (category, score) in new[] { (Category.CpuSingle, single), (Category.CpuMulti, multi), (Category.Graphics, graphics) })
            {
                var c = new CategoryResult { Category = category };
                foreach (var m in Scoring.MetricsOf[category]) c.Metrics[m] = Scoring.Reference[m] * score / 1000;
                r.Categories.Add(c);
            }
            return r;
        }

        private static GameProfile Game(string name) => GameEstimator.Games.Single(g => g.Name == name);

        // Published averages for the laptop whose scores are used here: Ryzen 7 7745HX (or a comparable
        // Core i9-13900HX) and GeForce RTX 4070 Laptop. Sources in the README.
        [Theory]
        [InlineData("Counter-Strike 2", "FullHd", "Medium", 170.7)]
        [InlineData("Counter-Strike 2", "FullHd", "Maximum", 141)]
        [InlineData("Counter-Strike 2", "Qhd", "Maximum", 100.6)]
        [InlineData("Counter-Strike 2", "UltraHd", "Maximum", 55.4)]
        [InlineData("GTA V", "FullHd", "Maximum", 119.9)]
        [InlineData("GTA V", "Qhd", "Maximum", 92.2)]
        [InlineData("Red Dead Redemption 2", "FullHd", "Maximum", 79.8)]
        [InlineData("Red Dead Redemption 2", "Qhd", "Maximum", 63.7)]
        [InlineData("Cyberpunk 2077", "FullHd", "Medium", 120)]
        [InlineData("Cyberpunk 2077", "FullHd", "Maximum", 89.5)]
        [InlineData("Cyberpunk 2077", "Qhd", "Maximum", 55.4)]
        [InlineData("Cyberpunk 2077", "UltraHd", "Maximum", 24)]
        public void IsCloseToPublishedMeasurements(string game, string resolution, string quality, double measured)
        {
            int? fps = GameEstimator.Estimate(Game(game), Make(1215, 1705, 1400),
                (Resolution)Enum.Parse(typeof(Resolution), resolution), (Quality)Enum.Parse(typeof(Quality), quality));
            Assert.InRange(fps.Value, measured * 0.75, measured * 1.25);
        }

        /// <summary>Graphics results of a Legion Pro 5 with an RTX 4070 in its three profiles.</summary>
        private static BenchmarkResult Legion(double compute, double pixels, double scene)
        {
            var r = Make(1215, 1705, 1000);
            var metrics = r[Category.Graphics].Metrics;
            metrics[Metric.GpuCompute] = compute;
            metrics[Metric.GpuPixels] = pixels;
            metrics[Metric.GpuScene] = scene;
            return r;
        }

        [Fact]
        public void TheWitcher3InEcoIsCloseToARealGame()
        {
            // 55 FPS measured on that PC: eco, 1440p, medium.
            int? fps = GameEstimator.Estimate(Game("The Witcher 3 Remastered"), Legion(8753, 494, 1344), Resolution.Qhd, Quality.Medium);
            Assert.InRange(fps.Value, 50, 65);
        }

        [Fact]
        public void ProfilesSlowGamesAsPublished()
        {
            // Silent, balanced and performance modes of a Legion Pro 5i with the same card: 43, 57 and 67 FPS in Cyberpunk 2077.
            int Fps(BenchmarkResult r) => GameEstimator.Estimate(Game("Cyberpunk 2077"), r, Resolution.Qhd, Quality.Maximum).Value;
            double full = Fps(Legion(17085, 694, 1959));
            Assert.InRange(Fps(Legion(8753, 494, 1344)) / full, 0.55, 0.8);
            Assert.InRange(Fps(Legion(11779, 670, 1566)) / full, 0.75, 1);
        }

        [Fact]
        public void HigherSettingsAreNeverFaster()
        {
            foreach (var pc in new[] { Make(400, 200, 30), Make(1000, 1000, 1000), Make(1500, 3000, 4000) })
                foreach (var game in GameEstimator.Games)
                {
                    var medium = ResultText.Fps(game, pc, Quality.Medium);
                    var maximum = ResultText.Fps(game, pc, Quality.Maximum);
                    for (int i = 0; i < 3; i++)
                    {
                        Assert.True(maximum[i] <= medium[i]);
                        if (i > 0) Assert.True(medium[i] <= medium[i - 1] && maximum[i] <= maximum[i - 1]);
                    }
                }
        }

        [Fact]
        public void NoEstimateWithoutARealGraphicsCardOrAScore()
        {
            var software = Make(1000, 1000, 5);
            software.SoftwareGpu = true;
            Assert.Null(GameEstimator.Estimate(GameEstimator.Games[0], software, Resolution.FullHd, Quality.Medium));
            var failed = Make(1000, 1000, 1000);
            failed[Category.Graphics].Error = "driver";
            Assert.Null(GameEstimator.Estimate(GameEstimator.Games[0], failed, Resolution.FullHd, Quality.Medium));
            Assert.Null(GameEstimator.Estimate(GameEstimator.Games[0], null, Resolution.FullHd, Quality.Medium));
        }

        [Fact]
        public void EstimatesAreInTheCopiedResults()
        {
            var r = Make(1215, 1705, 1400);
            string text = ResultText.Export(r, new[] { r }, Strings.En);
            foreach (var game in GameEstimator.Games) Assert.Contains(game.Name, text);
        }

        [Theory]
        [InlineData(7.4, 7)]
        [InlineData(58, 60)]
        [InlineData(143, 140)]
        public void RoundsCoarsely(double fps, int expected) => Assert.Equal(expected, GameEstimator.Round(fps));
    }
}
