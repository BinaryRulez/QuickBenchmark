using System;
using System.Collections.Generic;

namespace QuickBenchmark.Checkup
{
    internal sealed class PcFacts
    {
        public bool Laptop;

        public bool OnBattery;

        public bool PowerSaver;

        public double? RamGb;

        public double? FreeRamGb;

        public int? RamModules;

        public double? RamMhz;

        public double? RamRatedMhz;

        public string SystemDrive;

        public List<DriveFacts> Drives = new List<DriveFacts>();

        public List<GameFacts> Games = new List<GameFacts>();

        public uint? CpuLimit;

        public int? ScreenHz;

        public int? ScreenMaxHz;

        public string ScreenOnIntegrated;

        public string GraphicsCard;

        public DateTime? DriverDate;

        public int? StartupPrograms;

        public double? DaysSinceRestart;

        public double? IdleLoad;

        public string BusiestProgram;

        public bool? Overheats;

        public double? HottestCpu;
    }
}
