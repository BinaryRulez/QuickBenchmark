using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    internal sealed class WindowsPowerPlan : IPowerPlan
    {
        private static Guid _processor = new Guid("54533251-82be-4824-96c1-47b60b740d00");

        private static readonly Guid Min = new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c");

        private static readonly Guid Max = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec");

        private static readonly Guid Boost = new Guid("be337238-0d82-4146-a960-4f3749d470c7");

        private static readonly Guid Frequency = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100");

        private static readonly Guid FrequencyFast = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101");

        private static readonly Guid Preference = new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863");

        public Guid Active
        {
            get
            {
                Check(PowerGetActiveScheme(IntPtr.Zero, out var scheme));
                try
                {
                    return (Guid)Marshal.PtrToStructure(scheme, typeof(Guid));
                }
                finally
                {
                    LocalFree(scheme);
                }
            }
        }

        /// <summary>The processor frequency limit in place on mains power, in MHz; 0 = none, null = unknown.</summary>
        public static uint? CurrentLimit()
        {
            try
            {
                var plan = new WindowsPowerPlan();
                return Get(plan.Active, Frequency);
            }
            catch (Win32Exception ex)
            {
                Log.Info("Processor limit not available: " + ex.Message);
                return null;
            }
        }

        public PowerSettings Read(Guid plan)
        {
            return new PowerSettings
            {
                MinState = Get(plan, Min),
                MaxState = Get(plan, Max),
                Boost = Get(plan, Boost),
                MaxMhz = Get(plan, Frequency),
                Preference = Get(plan, Preference),
                MaxMhzFast = Find(plan, FrequencyFast)
            };
        }

        public void Write(Guid plan, PowerSettings s)
        {
            Set(plan, Min, s.MinState);
            Set(plan, Max, s.MaxState);
            Set(plan, Boost, s.Boost);
            Set(plan, Frequency, s.MaxMhz);
            if (Find(plan, FrequencyFast).HasValue)
            {
                Set(plan, FrequencyFast, s.MaxMhzFast.GetValueOrDefault());
            }
            Set(plan, Preference, s.Preference);
            if (plan == Active)
            {
                Check(PowerSetActiveScheme(IntPtr.Zero, ref plan));
            }
        }

        private static uint Get(Guid plan, Guid setting)
        {
            Check(PowerReadACValueIndex(IntPtr.Zero, ref plan, ref _processor, ref setting, out var value));
            return value;
        }

        private static uint? Find(Guid plan, Guid setting)
        {
            if (PowerReadACValueIndex(IntPtr.Zero, ref plan, ref _processor, ref setting, out var value) != 0)
            {
                return null;
            }
            return value;
        }

        private static void Set(Guid plan, Guid setting, uint value)
        {
            Check(PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref _processor, ref setting, value));
        }

        private static void Check(uint error)
        {
            if (error != 0)
            {
                throw new Win32Exception((int)error);
            }
        }

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);
    }
}
