using System.Collections.Generic;
using System.Linq;

namespace QuickBenchmark.Tuning
{
    internal sealed class Step
    {
        public uint Limit;

        public HeatResult Result;

        private IEnumerable<HeatSample> Settled => Result.Samples.Skip(Result.Samples.Count * 2 / 3);

        public double? Temperature => Settled.Select((HeatSample s) => s.Sensors.Cpu).Average();

        public double? Mhz => Settled.Select((HeatSample s) => s.CpuMhz).Average();

        public bool? Reached
        {
            get
            {
                if (!Mhz.HasValue)
                {
                    return null;
                }
                return Mhz >= (double)Limit * 0.94;
            }
        }
    }
}
