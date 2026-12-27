using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    internal enum TestKind { LimitSearch, HeatTest }

    /// <summary>A finished test of the Settings tab, with the state of the PC when it started.</summary>
    internal sealed class TestRecord
    {
        public DateTime Date;
        public TestKind Kind;
        /// <summary>Null on a desktop PC or when unknown.</summary>
        public PerformanceProfile? Profile;
        public ProfileSource ProfileSource;
        /// <summary>Processor limit in place before the test, in MHz; 0 = none.</summary>
        public uint CpuLimit;
        public double Seconds;
        public double? MaxCpu, MaxGpu;
        /// <summary>Seconds during which heat held the processor back.</summary>
        public double ThrottledSeconds;
        // Limit search only.
        public double Threshold;
        public SearchOutcome Outcome;
        public uint Found;
        public List<Step> Steps = new List<Step>();

        /// <summary>Takes what every test measures from its readings, one per second.</summary>
        public void Read(IReadOnlyCollection<HeatSample> samples)
        {
            Seconds = samples.Count;
            MaxCpu = samples.Max(s => s.Sensors.Cpu);
            MaxGpu = samples.Max(s => s.Sensors.Gpu);
            ThrottledSeconds = samples.Count(LimitSearch.IsThrottled);
        }

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["Date"] = Date.ToString("s", CultureInfo.InvariantCulture),
            ["Kind"] = Kind.ToString(),
            ["Profile"] = Profile?.ToString(),
            ["ProfileSource"] = ProfileSource.ToString(),
            ["CpuLimit"] = (double)CpuLimit,
            ["Seconds"] = Seconds,
            ["MaxCpu"] = MaxCpu,
            ["MaxGpu"] = MaxGpu,
            ["ThrottledSeconds"] = ThrottledSeconds,
            ["Threshold"] = Threshold,
            ["Outcome"] = Outcome.ToString(),
            ["Found"] = (double)Found,
            ["Steps"] = Steps.Select(s => (object)s.ToJson()).ToList(),
        };

        public static TestRecord FromJson(Dictionary<string, object> o)
        {
            var r = new TestRecord
            {
                Date = DateTime.Parse(o.GetString("Date"), CultureInfo.InvariantCulture),
                CpuLimit = (uint)(o.GetDouble("CpuLimit") ?? 0),
                Seconds = o.GetDouble("Seconds") ?? 0,
                MaxCpu = o.GetDouble("MaxCpu"),
                MaxGpu = o.GetDouble("MaxGpu"),
                ThrottledSeconds = o.GetDouble("ThrottledSeconds") ?? 0,
                Threshold = o.GetDouble("Threshold") ?? 0,
                Found = (uint)(o.GetDouble("Found") ?? 0),
            };
            if (Enum.TryParse(o.GetString("Kind"), out TestKind kind)) r.Kind = kind;
            if (Enum.TryParse(o.GetString("Profile"), out PerformanceProfile profile)) r.Profile = profile;
            if (Enum.TryParse(o.GetString("ProfileSource"), out ProfileSource source)) r.ProfileSource = source;
            if (Enum.TryParse(o.GetString("Outcome"), out SearchOutcome outcome)) r.Outcome = outcome;
            if (o.TryGetValue("Steps", out var steps) && steps is List<object> list)
                r.Steps = list.OfType<Dictionary<string, object>>().Select(Step.FromJson).ToList();
            return r;
        }
    }

    /// <summary>The last tests, newest first, in %LOCALAPPDATA%\QuickBenchmark\tests.json.</summary>
    internal sealed class TestLog
    {
        private const int MaxTests = 100;
        private readonly string _path;
        private readonly List<TestRecord> _tests = new List<TestRecord>();

        public TestLog(string path)
        {
            _path = path;
            try
            {
                if (File.Exists(path) && Json.Parse(File.ReadAllText(path, Encoding.UTF8)) is List<object> list)
                    _tests.AddRange(list.OfType<Dictionary<string, object>>().Select(TestRecord.FromJson));
            }
            catch (Exception ex) { Log.Error("Unreadable tests, starting fresh", ex); }
        }

        public IReadOnlyList<TestRecord> Tests => _tests;

        public void Add(TestRecord test)
        {
            _tests.Insert(0, test);
            if (_tests.Count > MaxTests) _tests.RemoveRange(MaxTests, _tests.Count - MaxTests);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                File.WriteAllText(_path, Json.Serialize(_tests.Select(t => (object)t.ToJson()).ToList()), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Error("Could not save the tests", ex); }
        }
    }
}
