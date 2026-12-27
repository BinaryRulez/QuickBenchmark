using System.Collections.Generic;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    /// <summary>One processor limit tried by the search, with what was measured at its end.</summary>
    internal sealed class Step
    {
        /// <summary>In MHz; 0 = no limit, while the PC heats up.</summary>
        public uint Limit;
        public double? Mhz, Temperature;
        /// <summary>Heat was holding the processor back.</summary>
        public bool Throttled;
        public double Seconds;

        public Dictionary<string, object> ToJson() => new Dictionary<string, object>
        {
            ["Limit"] = (double)Limit,
            ["Mhz"] = Mhz,
            ["Temperature"] = Temperature,
            ["Throttled"] = Throttled,
            ["Seconds"] = Seconds,
        };

        public static Step FromJson(Dictionary<string, object> o) => new Step
        {
            Limit = (uint)(o.GetDouble("Limit") ?? 0),
            Mhz = o.GetDouble("Mhz"),
            Temperature = o.GetDouble("Temperature"),
            Throttled = o.GetBool("Throttled"),
            Seconds = o.GetDouble("Seconds") ?? 0,
        };
    }
}
