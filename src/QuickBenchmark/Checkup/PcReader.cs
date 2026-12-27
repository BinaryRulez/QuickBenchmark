using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;
using QuickBenchmark.Games;
using QuickBenchmark.Tuning;

namespace QuickBenchmark.Checkup
{
    internal static class PcReader
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct DeviceMode
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string DeviceName;

            public ushort SpecVersion;

            public ushort DriverVersion;

            public ushort Size;

            public ushort DriverExtra;

            public uint Fields;

            public int X;

            public int Y;

            public uint Orientation;

            public uint FixedOutput;

            public short Color;

            public short Duplex;

            public short YResolution;

            public short TrueType;

            public short Collate;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string FormName;

            public ushort LogPixels;

            public uint BitsPerPixel;

            public uint Width;

            public uint Height;

            public uint Flags;

            public uint Frequency;

            public uint IcmMethod;

            public uint IcmIntent;

            public uint MediaType;

            public uint DitherType;

            public uint Reserved1;

            public uint Reserved2;

            public uint PanningWidth;

            public uint PanningHeight;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct DisplayDevice
        {
            public int Size;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string Name;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;

            public uint Flags;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Id;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Key;
        }

        public static PcFacts Read(IReadOnlyList<BenchmarkResult> runs, IReadOnlyList<GameSession> games)
        {
            PcFacts f = new PcFacts
            {
                SystemDrive = Path.GetPathRoot(Environment.SystemDirectory).Substring(0, 2)
            };
            IReadOnlyList<GpuAdapter> adapters = BenchmarkRunner.FindAdapters();
            Try("power", delegate
            {
                f.Laptop = ProfileReader.IsLaptop;
                f.OnBattery = HardwareInfo.OnBattery;
                f.PowerSaver = ProfileReader.Read(out var source) == PerformanceProfile.Eco && source == ProfileSource.Windows;
            });
            Try("processor load", delegate
            {
                ReadLoad(f);
            });
            Try("memory", delegate
            {
                f.RamGb = HardwareInfo.RamGb;
                f.FreeRamGb = (double)HardwareInfo.AvailableMemoryBytes / 1073741824.0;
            });
            Try("memory modules", delegate
            {
                ReadModules(f);
            });
            Try("drives", delegate
            {
                f.Drives = ReadDrives();
            });
            Try("games", delegate
            {
                f.Games = (from g in GameLibrary.Find()
                    select new GameFacts
                    {
                        Name = g.Name,
                        Folder = g.Folder,
                        Drive = Path.GetPathRoot(g.Folder).TrimEnd('\\').ToUpperInvariant()
                    }).ToList();
            });
            Try("screen", delegate
            {
                ReadScreen(f, adapters);
            });
            Try("graphics driver", delegate
            {
                ReadDriver(f, adapters.FirstOrDefault());
            });
            Try("startup", delegate
            {
                f.StartupPrograms = CountStartup();
            });
            Try("uptime", delegate
            {
                f.DaysSinceRestart = (double)GetTickCount64() / 86400000.0;
            });
            Try("game sizes", delegate
            {
                MeasureGames(f);
            });
            Try("processor limit", delegate
            {
                WindowsPowerPlan windowsPowerPlan = new WindowsPowerPlan();
                f.CpuLimit = windowsPowerPlan.Read(windowsPowerPlan.Active).MaxMhz;
            });
            Heat(f, runs, games, DateTime.Now);
            return f;
        }

        internal static void Heat(PcFacts f, IReadOnlyList<BenchmarkResult> runs, IReadOnlyList<GameSession> games, DateTime now)
        {
            BenchmarkResult benchmarkResult = runs.FirstOrDefault((BenchmarkResult r) => !r.OnBattery && r.CpuThermal != null && r.GpuThermal != null);
            List<GameSession> list = games.Where((GameSession g) => g.CpuMaxC.HasValue && g.CpuLimit == f.CpuLimit.GetValueOrDefault() && (now - g.Date).TotalDays < 30.0).ToList();
            if (benchmarkResult != null || list.Count != 0)
            {
                f.HottestCpu = list.Select((GameSession g) => g.CpuMaxC).Concat(new double?[1] { benchmarkResult?.CpuThermal.MaxTemperature }).Max();
                f.Overheats = (benchmarkResult != null && (benchmarkResult.CpuThermal.Verdict(90.0) == Throttling.Thermal || benchmarkResult.GpuThermal.Verdict(83.0) == Throttling.Thermal)) || list.Any((GameSession g) => g.CpuMaxC >= 95.0 || g.CpuC >= 88.0);
            }
        }

        private static void MeasureGames(PcFacts f)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            foreach (GameFacts item in f.Games.Where((GameFacts g) => f.Drives.Any((DriveFacts d) => d.Letter == g.Drive && d.HardDisk == true)))
            {
                try
                {
                    long num = 0L;
                    foreach (FileInfo item2 in new DirectoryInfo(item.Folder).EnumerateFiles("*", SearchOption.AllDirectories))
                    {
                        num += item2.Length;
                        if (stopwatch.Elapsed.TotalSeconds > 5.0)
                        {
                            return;
                        }
                    }
                    item.SizeGb = (double)num / 1073741824.0;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }
            }
        }

        private static void Try(string what, Action read)
        {
            try
            {
                read();
            }
            catch (Exception ex)
            {
                Log.Info("Check-up, " + what + ": " + ex.Message);
            }
        }

        private static List<ManagementBaseObject> Query(string scope, string query)
        {
            using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher(scope, query);
            using ManagementObjectCollection source = managementObjectSearcher.Get();
            return source.Cast<ManagementBaseObject>().ToList();
        }

        private static void ReadModules(PcFacts f)
        {
            List<ManagementBaseObject> list = Query("root\\cimv2", "SELECT Capacity, Speed, ConfiguredClockSpeed FROM Win32_PhysicalMemory");
            if (list.Count != 0)
            {
                f.RamModules = list.Count;
                f.RamRatedMhz = list.Min((ManagementBaseObject m) => Convert.ToDouble(m["Speed"] ?? ((object)0)));
                f.RamMhz = list.Min((ManagementBaseObject m) => Convert.ToDouble(m["ConfiguredClockSpeed"] ?? ((object)0)));
            }
        }

        public static List<DriveFacts> ReadDrives()
        {
            List<DriveFacts> list = new List<DriveFacts>();
            foreach (DriveInfo item in from d in DriveInfo.GetDrives()
                where d.DriveType == DriveType.Fixed && d.IsReady
                select d)
            {
                list.Add(new DriveFacts
                {
                    Letter = item.Name.Substring(0, 2).ToUpperInvariant(),
                    FreeGb = (double)item.AvailableFreeSpace / 1073741824.0,
                    TotalGb = (double)item.TotalSize / 1073741824.0
                });
            }
            Dictionary<string, ManagementBaseObject> dictionary = Query("root\\Microsoft\\Windows\\Storage", "SELECT DeviceId, MediaType, HealthStatus FROM MSFT_PhysicalDisk").ToDictionary((ManagementBaseObject d) => Convert.ToString(d["DeviceId"]));
            foreach (ManagementBaseObject item2 in Query("root\\Microsoft\\Windows\\Storage", "SELECT DiskNumber, DriveLetter FROM MSFT_Partition"))
            {
                char letter = Convert.ToChar(item2["DriveLetter"] ?? ((object)'\0'));
                DriveFacts driveFacts = list.FirstOrDefault((DriveFacts d) => d.Letter[0] == letter);
                if (driveFacts != null && dictionary.TryGetValue(Convert.ToString(item2["DiskNumber"]), out var value))
                {
                    driveFacts.HardDisk = Convert.ToInt32(value["MediaType"] ?? ((object)0)) switch
                    {
                        4 => false, 
                        3 => true, 
                        _ => null, 
                    };
                    driveFacts.Unhealthy = Convert.ToInt32(value["HealthStatus"] ?? ((object)0)) == 2;
                }
            }
            return list;
        }

        private static void ReadDriver(PcFacts f, GpuAdapter card)
        {
            if (card != null)
            {
                ManagementBaseObject managementBaseObject = Query("root\\cimv2", "SELECT Name, DriverDate FROM Win32_VideoController").FirstOrDefault((ManagementBaseObject v) => string.Equals(v["Name"] as string, card.Name, StringComparison.OrdinalIgnoreCase));
                if (managementBaseObject != null && managementBaseObject["DriverDate"] != null)
                {
                    f.GraphicsCard = card.Name;
                    f.DriverDate = ManagementDateTimeConverter.ToDateTime((string)managementBaseObject["DriverDate"]);
                }
            }
        }

        public static int? ReadScreenRate()
        {
            DeviceMode settings = NewMode();
            if (!EnumDisplaySettings(null, -1, ref settings))
            {
                return null;
            }
            return (int)settings.Frequency;
        }

        private static void ReadScreen(PcFacts f, IReadOnlyList<GpuAdapter> adapters)
        {
            DeviceMode settings = NewMode();
            if (!EnumDisplaySettings(null, -1, ref settings))
            {
                return;
            }
            f.ScreenHz = (int)settings.Frequency;
            int num = (int)settings.Frequency;
            DeviceMode settings2 = NewMode();
            for (int i = 0; EnumDisplaySettings(null, i, ref settings2); i++)
            {
                if (settings2.Width == settings.Width && settings2.Height == settings.Height)
                {
                    num = Math.Max(num, (int)settings2.Frequency);
                }
            }
            f.ScreenMaxHz = num;
            GpuAdapter gpuAdapter = adapters.FirstOrDefault();
            if (f.Laptop || gpuAdapter == null || gpuAdapter.Integrated)
            {
                return;
            }
            DisplayDevice device = new DisplayDevice
            {
                Size = Marshal.SizeOf(typeof(DisplayDevice))
            };
            for (uint num2 = 0u; EnumDisplayDevices(null, num2, ref device, 0u); num2++)
            {
                if ((device.Flags & 4u) != 0 && adapters.Any((GpuAdapter a) => a.Integrated && a.Name == device.Description))
                {
                    f.ScreenOnIntegrated = gpuAdapter.Name;
                }
            }
        }

        private static DeviceMode NewMode()
        {
            DeviceMode result = default(DeviceMode);
            result.Size = (ushort)Marshal.SizeOf(typeof(DeviceMode));
            return result;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplaySettings(string device, int mode, ref DeviceMode settings);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice display, uint flags);

        private static void ReadLoad(PcFacts f)
        {
            int own = Process.GetCurrentProcess().Id;
            Dictionary<int, KeyValuePair<string, TimeSpan>> before = Times();
            GetSystemTimes(out var idle, out var kernel, out var user);
            Thread.Sleep(3000);
            GetSystemTimes(out var idle2, out var kernel2, out var user2);
            Dictionary<int, KeyValuePair<string, TimeSpan>> source = Times();
            double num = kernel2 + user2 - kernel - user;
            if (num <= 0.0)
            {
                return;
            }
            f.IdleLoad = Math.Max(0.0, 1.0 - (double)(idle2 - idle) / num);
            f.BusiestProgram = (from p in source
                where before.ContainsKey(p.Key)
                group p by p.Value.Key into g
                select new
                {
                    Key = g.Key,
                    Used = g.Sum((KeyValuePair<int, KeyValuePair<string, TimeSpan>> p) => (p.Value.Value - before[p.Key].Value).TotalMilliseconds)
                } into p
                where p.Used > 90.0 * (double)Environment.ProcessorCount
                orderby p.Used descending
                select p).FirstOrDefault()?.Key;
            Dictionary<int, KeyValuePair<string, TimeSpan>> Times()
            {
                Dictionary<int, KeyValuePair<string, TimeSpan>> dictionary = new Dictionary<int, KeyValuePair<string, TimeSpan>>();
                Process[] processes = Process.GetProcesses();
                foreach (Process process in processes)
                {
                    using (process)
                    {
                        try
                        {
                            if (process.Id != 0 && process.Id != own)
                            {
                                dictionary[process.Id] = new KeyValuePair<string, TimeSpan>(process.ProcessName, process.TotalProcessorTime);
                            }
                        }
                        catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException)
                        {
                        }
                    }
                }
                return dictionary;
            }
        }

        private static int CountStartup()
        {
            return Count(RegistryHive.CurrentUser, RegistryView.Registry64, "Run") + Count(RegistryHive.LocalMachine, RegistryView.Registry64, "Run") + Count(RegistryHive.LocalMachine, RegistryView.Registry32, "Run32");
            static int Count(RegistryHive hive, RegistryView view, string states)
            {
                using RegistryKey registryKey = RegistryKey.OpenBaseKey(hive, view);
                using RegistryKey registryKey2 = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using RegistryKey registryKey3 = registryKey.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
                RegistryKey state = registryKey2.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\" + states);
                try
                {
                    return registryKey3?.GetValueNames().Count((string n) => n.Length > 0 && Enabled(state?.GetValue(n) as byte[])) ?? 0;
                }
                finally
                {
                    if (state != null)
                    {
                        ((IDisposable)state).Dispose();
                    }
                }
            }
        }

        internal static bool Enabled(byte[] state)
        {
            if (state != null && state.Length != 0)
            {
                return (state[0] & 1) == 0;
            }
            return true;
        }

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();
    }
}
