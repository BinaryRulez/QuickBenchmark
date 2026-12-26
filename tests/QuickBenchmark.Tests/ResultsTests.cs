using System;
using System.IO;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.UI;
using Xunit;

namespace QuickBenchmark.Tests
{
    public class ResultsTests
    {
        /// <summary>A PC exactly <paramref name="speed"/> times as fast as the reference.</summary>
        private static BenchmarkResult Make(double speed)
        {
            var r = new BenchmarkResult { Date = new DateTimeOffset(2026, 12, 26, 20, 0, 0, TimeSpan.Zero), Cpu = "Test CPU", Gpu = "Test GPU", Threads = 12, RamGb = 32 };
            foreach (Category c in Enum.GetValues(typeof(Category)))
            {
                var category = new CategoryResult { Category = c };
                foreach (var m in Scoring.MetricsOf[c])
                    category.Metrics[m] = m == Metric.MemoryLatency ? Scoring.Reference[m] / speed : Scoring.Reference[m] * speed;
                r.Categories.Add(category);
            }
            return r;
        }

        [Theory]
        [InlineData(1, 1000)]
        [InlineData(2, 2000)]
        [InlineData(0.5, 500)]
        public void ScoresAreProportionalToSpeed(double speed, int expected)
        {
            var r = Make(speed);
            Assert.All(r.Categories, c => Assert.Equal(expected, c.Score));
            Assert.Equal(expected, r.Overall);
        }

        [Fact]
        public void NoOverallScoreWhenATestFailed()
        {
            var r = Make(1);
            r[Category.Graphics].Error = "no driver";
            Assert.Null(r[Category.Graphics].Score);
            Assert.Null(r.Overall);
            Assert.Contains("no driver", ResultText.Export(r, new[] { r }, Strings.En));
        }

        [Theory]
        [InlineData(41.6, "Test duration: 42 s")]
        [InlineData(59.7, "Test duration: 1 min 00 s")]
        [InlineData(65, "Test duration: 1 min 05 s")]
        public void DurationIsPartOfTheResults(double seconds, string expected)
        {
            var r = Make(1);
            Assert.Null(ResultText.Duration(r, Strings.En));
            r.DurationSeconds = seconds;
            var saved = BenchmarkResult.FromJson(Json.ParseObject(Json.Serialize(r.ToJson())));
            Assert.Equal(expected, ResultText.Duration(saved, Strings.En));
            Assert.Contains(expected, ResultText.Export(saved, new[] { saved }, Strings.En));
        }

        [Fact]
        public void HistoryIsSavedNewestFirst()
        {
            string path = Path.Combine(Path.GetTempPath(), "qb-test-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var history = new History(path);
                history.Add(Make(1));
                history.Add(Make(2));
                var again = new History(path);
                Assert.Equal(2, again.Runs.Count);
                Assert.Equal(2000, again.Runs[0].Overall);
                Assert.Equal("Test CPU", again.Runs[0].Cpu);
                Assert.Equal(12, again.Runs[0].Threads);
                Assert.Equal(history.Runs[1].Date, again.Runs[1].Date);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void EveryNameIsTranslated()
        {
            foreach (var t in new[] { Strings.En, Strings.Fr })
            {
                foreach (Category c in Enum.GetValues(typeof(Category)))
                {
                    Assert.True(t.Categories.ContainsKey(c) && t.ShortCategories.ContainsKey(c));
                    foreach (var m in Scoring.MetricsOf[c]) Assert.Contains("{0}", t.Metrics[m]);
                }
                foreach (var f in typeof(Strings).GetFields())
                    if (!f.IsStatic) Assert.True(f.GetValue(t) != null, f.Name);
            }
        }
    }
}
