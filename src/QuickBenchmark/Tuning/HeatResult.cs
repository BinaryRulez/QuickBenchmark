using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickBenchmark.Tuning
{
    internal sealed class HeatResult
    {
        public HeatPhase Phase;

        public readonly List<HeatSample> Samples = new List<HeatSample>();

        public double? GpuWork;

        public string Error;

        public const double DisturbedFrom = 0.12;

        public bool Maintenance;

        public bool Disturbed
        {
            get
            {
                if (!Maintenance)
                {
                    return Samples.Select((HeatSample s) => s.Others).Average() >= 0.12;
                }
                return true;
            }
        }

        public IEnumerable<HeatSample> Warm => Samples.Skip(Samples.Count / 2);

        public double? CpuSlowdown
        {
            get
            {
                int num = Samples.Count / 4;
                if (num == 0)
                {
                    return null;
                }
                double? num2 = Mean(Samples.Take(num), (HeatSample s) => s.CpuWork);
                double? num3 = Mean(Samples.Skip(Samples.Count - num), (HeatSample s) => s.CpuWork);
                if (!(num2 > 0.0) || !num3.HasValue)
                {
                    return null;
                }
                return Math.Max(0.0, 1.0 - num3.Value / num2.Value);
            }
        }

        public double? WarmMean(Func<HeatSample, double?> value)
        {
            return Mean(Warm, value);
        }

        public double? Max(Func<HeatSample, double?> value)
        {
            return Samples.Max(value);
        }

        private static double? Mean(IEnumerable<HeatSample> samples, Func<HeatSample, double?> value)
        {
            return samples.Select(value).Average();
        }
    }
}
