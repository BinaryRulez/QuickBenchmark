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
        [InlineData("The Witcher 3", "FullHd", "Medium", 257.3)]
        [InlineData("The Witcher 3", "FullHd", "Maximum", 119.8)]
        [InlineData("The Witcher 3", "UltraHd", "Medium", 76.2)]
        [InlineData("Cyberpunk 2077", "FullHd", "Maximum", 91)]
        [InlineData("Cyberpunk 2077", "Qhd", "Maximum", 57)]
        [InlineData("Cyberpunk 2077", "UltraHd", "Maximum", 26)]
        public void IsCloseToPublishedMeasurements(string game, string resolution, string quality, double measured)
        {
            int? fps = GameEstimator.Estimate(Game(game), Make(1135, 1402, 1187),
                (Resolution)Enum.Parse(typeof(Resolution), resolution), (Quality)Enum.Parse(typeof(Quality), quality));
            Assert.InRange(fps.Value, measured * 0.75, measured * 1.25);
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
            var r = Make(1135, 1402, 1187);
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
