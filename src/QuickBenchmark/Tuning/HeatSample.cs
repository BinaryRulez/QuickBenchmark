using System.Collections.Generic;
using QuickBenchmark.Bench;

namespace QuickBenchmark.Tuning
{
    internal sealed class HeatSample
    {
        public double Seconds;

        public double? CpuMhz;

        public double? CpuWork;

        public double? Others;

        public SensorReading Sensors;

        public bool OnScreen;

        public List<double> FrameTimes;
    }
}
