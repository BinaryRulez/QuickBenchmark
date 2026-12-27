using System;
using System.Collections.Generic;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    internal sealed class PowerSettings : IEquatable<PowerSettings>
    {
        public uint MinState;

        public uint MaxState;

        public uint Boost;

        public uint MaxMhz;

        public uint? MaxMhzFast;

        public uint Preference;

        public PowerSettings With(uint? min = null, uint? boost = null, uint? mhz = null, uint? preference = null)
        {
            return new PowerSettings
            {
                MinState = (min ?? MinState),
                MaxState = MaxState,
                Boost = (boost ?? Boost),
                MaxMhz = (mhz ?? MaxMhz),
                Preference = (preference ?? Preference),
                MaxMhzFast = ((MaxMhzFast.HasValue && mhz.HasValue) ? mhz : MaxMhzFast)
            };
        }

        public bool Equals(PowerSettings o)
        {
            if (o != null && MinState == o.MinState && MaxState == o.MaxState && Boost == o.Boost && MaxMhz == o.MaxMhz && MaxMhzFast.GetValueOrDefault() == o.MaxMhzFast.GetValueOrDefault())
            {
                return Preference == o.Preference;
            }
            return false;
        }

        public override bool Equals(object o)
        {
            return Equals(o as PowerSettings);
        }

        public override int GetHashCode()
        {
            return (int)(MinState ^ (MaxState << 7) ^ (Boost << 14) ^ (MaxMhz << 17) ^ (Preference << 5));
        }

        public override string ToString()
        {
            return $"min {MinState} %, max {MaxState} %, turbo {Boost}, " + ((MaxMhz == 0) ? L.Say("sans plafond", "no frequency limit") : (MaxMhz + " MHz")) + L.Say(", économie ", ", energy saving ") + Preference + " %";
        }

        public Dictionary<string, object> ToJson()
        {
            return new Dictionary<string, object>
            {
                ["MinState"] = (double)MinState,
                ["MaxState"] = (double)MaxState,
                ["Boost"] = (double)Boost,
                ["MaxMhz"] = (double)MaxMhz,
                ["Preference"] = (double)Preference,
                ["MaxMhzFast"] = (double?)MaxMhzFast
            };
        }

        public static PowerSettings FromJson(Dictionary<string, object> o)
        {
            double? @double = o.GetDouble("MinState");
            double? double2 = o.GetDouble("MaxState");
            double? double3 = o.GetDouble("Boost");
            double? double4 = o.GetDouble("MaxMhz");
            double? double5 = o.GetDouble("Preference");
            if (!@double.HasValue || !double2.HasValue || !double3.HasValue || !double4.HasValue || !double5.HasValue)
            {
                return null;
            }
            return new PowerSettings
            {
                MinState = (uint)@double.Value,
                MaxState = (uint)double2.Value,
                Boost = (uint)double3.Value,
                MaxMhz = (uint)double4.Value,
                Preference = (uint)double5.Value,
                MaxMhzFast = (uint?)o.GetDouble("MaxMhzFast")
            };
        }
    }
}
