using System;

namespace QuickBenchmark.Tuning
{
    internal sealed class Trial
    {
        public string Name;

        public bool Original;

        public bool Again;

        public PowerSettings Settings;

        public HeatResult Result;

        public HeatResult Idle;

        public double? Temperature => Result?.WarmMean((HeatSample s) => s.Sensors.Cpu);

        public double? CpuWork => Result?.WarmMean((HeatSample s) => s.CpuWork);

        public double? GpuWork => Result?.GpuWork;

        public double? SpeedAgainst(Trial other)
        {
            if (!(CpuWork > 0.0) || !(other.CpuWork > 0.0) || !(GpuWork > 0.0) || !(other.GpuWork > 0.0))
            {
                return null;
            }
            return Math.Sqrt(CpuWork.Value / other.CpuWork.Value * GpuWork.Value / other.GpuWork.Value);
        }
    }
}
