using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    internal enum Category { CpuSingle, CpuMulti, Graphics, Memory, Disk }

    /// <summary>Everything the benchmark measures. The names are also the keys stored in results.json.</summary>
    internal enum Metric
    {
        Integer, FloatingPoint, Compression, Sorting,
        IntegerMulti, FloatingPointMulti, CompressionMulti, SortingMulti,
        GpuCompute, GpuPixels, GpuScene,
        MemoryCopy, MemoryLatency,
        DiskRead, DiskWrite, DiskRandomRead,
    }

    internal sealed class CategoryResult
    {
        public Category Category;
        public readonly Dictionary<Metric, double> Metrics = new Dictionary<Metric, double>();
        /// <summary>Null when the test succeeded.</summary>
        public string Error;

        public int? Score => Error == null ? Scoring.CategoryScore(Category, Metrics) : null;
    }

    /// <summary>One complete benchmark run.</summary>
    internal sealed class BenchmarkResult
    {
        public DateTimeOffset Date;
        public string AppVersion;
        public string Cpu, Gpu, Windows;
        public int Threads;
        public double RamGb;
        public bool SoftwareGpu;
        /// <summary>The graphics chip tested is built into the processor.</summary>
        public bool IntegratedGpu;
        /// <summary>Graphics chips of the PC that this run did not test, separated by commas.</summary>
        public string OtherGpus;
        public bool OnBattery;
        /// <summary>Duration of the whole run; null for runs made before version 1.1.</summary>
        public double? DurationSeconds;
        /// <summary>Temperatures and slowdowns; null for runs made before version 1.2.</summary>
        public ThermalResult CpuThermal, GpuThermal;
        /// <summary>The user said no when Windows asked for administrator rights. Not stored.</summary>
        public bool AdministratorRefused;
        public string Model;
        /// <summary>False too for runs made before version 1.3.</summary>
        public bool IsLaptop;
        /// <summary>Performance profile during the run; null when unknown.</summary>
        public PerformanceProfile? Profile;
        public ProfileSource ProfileSource;
        /// <summary>Processor frequency limit during the run, in MHz; 0 = none, null = unknown, on battery or made before version 2.2.</summary>
        public uint? CpuLimit;
        /// <summary>Number of the run in the Hall of Fame; null when it was not sent.</summary>
        public long? HallOfFameId;
        public readonly List<CategoryResult> Categories = new List<CategoryResult>();

        public CategoryResult this[Category c] => Categories.FirstOrDefault(x => x.Category == c);

        public int? Overall => Scoring.Overall(this);

        /// <summary>
        /// Whether both runs measured the PC in the same way. Since version 1.5 the graphics tests take
        /// turns, which can give very different speeds on a laptop. A processor limit changes the speeds too.
        /// </summary>
        public bool IsComparableTo(BenchmarkResult other) => GraphicsTakeTurns == other.GraphicsTakeTurns && (CpuLimit ?? 0) == (other.CpuLimit ?? 0);

        /// <summary>Measured in the same way as today.</summary>
        public bool IsFullyComparable => GraphicsTakeTurns;

        private bool GraphicsTakeTurns => Version.TryParse(AppVersion, out var v) && v >= new Version(1, 5);

        public Dictionary<string, object> ToJson()
        {
            var categories = new Dictionary<string, object>();
            foreach (var c in Categories)
            {
                var o = new Dictionary<string, object>();
                foreach (var m in c.Metrics) o[m.Key.ToString()] = m.Value;
                if (c.Error != null) o["Error"] = c.Error;
                categories[c.Category.ToString()] = o;
            }
            return new Dictionary<string, object>
            {
                ["Date"] = Date.ToString("o", CultureInfo.InvariantCulture),
                ["AppVersion"] = AppVersion,
                ["Cpu"] = Cpu,
                ["Threads"] = Threads,
                ["Gpu"] = Gpu,
                ["SoftwareGpu"] = SoftwareGpu,
                ["IntegratedGpu"] = IntegratedGpu,
                ["OtherGpus"] = OtherGpus,
                ["RamGb"] = RamGb,
                ["Windows"] = Windows,
                ["OnBattery"] = OnBattery,
                ["DurationSeconds"] = DurationSeconds,
                ["CpuThermal"] = CpuThermal?.ToJson(),
                ["GpuThermal"] = GpuThermal?.ToJson(),
                ["Model"] = Model,
                ["IsLaptop"] = IsLaptop,
                ["Profile"] = Profile?.ToString(),
                ["ProfileSource"] = ProfileSource.ToString(),
                ["CpuLimit"] = (double?)CpuLimit,
                ["HallOfFameId"] = HallOfFameId,
                ["Overall"] = Overall,
                ["Categories"] = categories,
            };
        }

        public static BenchmarkResult FromJson(Dictionary<string, object> o)
        {
            var r = new BenchmarkResult
            {
                Date = o.GetDate("Date") ?? DateTimeOffset.MinValue,
                AppVersion = o.GetString("AppVersion"),
                Cpu = o.GetString("Cpu"),
                Threads = (int)(o.GetDouble("Threads") ?? 0),
                Gpu = o.GetString("Gpu"),
                SoftwareGpu = o.GetBool("SoftwareGpu"),
                IntegratedGpu = o.GetBool("IntegratedGpu"),
                OtherGpus = o.GetString("OtherGpus"),
                RamGb = o.GetDouble("RamGb") ?? 0,
                Windows = o.GetString("Windows"),
                OnBattery = o.GetBool("OnBattery"),
                DurationSeconds = o.GetDouble("DurationSeconds"),
                CpuThermal = ThermalResult.FromJson(o.GetObject("CpuThermal")),
                GpuThermal = ThermalResult.FromJson(o.GetObject("GpuThermal")),
                Model = o.GetString("Model"),
                IsLaptop = o.GetBool("IsLaptop"),
                CpuLimit = (uint?)o.GetDouble("CpuLimit"),
                HallOfFameId = (long?)o.GetDouble("HallOfFameId"),
            };
            if (Enum.TryParse(o.GetString("Profile"), out PerformanceProfile profile)) r.Profile = profile;
            if (Enum.TryParse(o.GetString("ProfileSource"), out ProfileSource source)) r.ProfileSource = source;
            var categories = o.GetObject("Categories");
            foreach (Category c in Enum.GetValues(typeof(Category)))
            {
                var values = categories.GetObject(c.ToString());
                if (values == null) continue;
                var category = new CategoryResult { Category = c, Error = values.GetString("Error") };
                foreach (Metric m in Enum.GetValues(typeof(Metric)))
                {
                    var v = values.GetDouble(m.ToString());
                    if (v.HasValue) category.Metrics[m] = v.Value;
                }
                r.Categories.Add(category);
            }
            return r;
        }
    }

    /// <summary>The last runs, newest first, in %LOCALAPPDATA%\QuickBenchmark\results.json.</summary>
    internal sealed class History
    {
        private const int MaxRuns = 100;
        private readonly string _path;
        private readonly List<BenchmarkResult> _runs = new List<BenchmarkResult>();

        public History(string path)
        {
            _path = path;
            try
            {
                if (!File.Exists(path)) return;
                if (Json.Parse(File.ReadAllText(path, Encoding.UTF8)) is List<object> list)
                    _runs.AddRange(list.OfType<Dictionary<string, object>>().Select(BenchmarkResult.FromJson));
            }
            catch (Exception ex) { Log.Error("Unreadable history, starting fresh", ex); }
        }

        public IReadOnlyList<BenchmarkResult> Runs => _runs;

        public void Add(BenchmarkResult result)
        {
            _runs.Insert(0, result);
            if (_runs.Count > MaxRuns) _runs.RemoveRange(MaxRuns, _runs.Count - MaxRuns);
            Save();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                File.WriteAllText(_path, Json.Serialize(_runs.Select(r => r.ToJson()).ToList()), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Error("Could not save the history", ex); }
        }
    }
}
