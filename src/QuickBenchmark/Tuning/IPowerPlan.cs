using System;

namespace QuickBenchmark.Tuning
{
    internal interface IPowerPlan
    {
        Guid Active { get; }

        PowerSettings Read(Guid plan);

        void Write(Guid plan, PowerSettings settings);
    }
}
