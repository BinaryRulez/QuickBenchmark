namespace QuickBenchmark.Tuning
{
    internal enum HeatPhase
    {
        Idle,
        Cpu,
        Gpu,
        /// <summary>Both, with some processor threads left free, as in a game.</summary>
        Both,
        /// <summary>Both, with every processor thread.</summary>
        Full,
        Game
    }
}
