using System;
using System.Linq;
using System.Management;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    /// <summary>Reads Lenovo gaming laptops (Legion, LOQ, IdeaPad Gaming) through WMI. Needs administrator rights.</summary>
    internal sealed class LenovoFirmware : IDisposable
    {
        private const uint CpuTemperature = 0x05040000;

        private readonly ManagementObject _gameZone = Find("LENOVO_GAMEZONE_DATA"), _other = Find("LENOVO_OTHER_METHOD");

        private static ManagementObject Find(string name)
        {
            try
            {
                using (var type = new ManagementClass(@"root\WMI", name, null))
                using (var instances = type.GetInstances())
                    return instances.Cast<ManagementObject>().FirstOrDefault();
            }
            catch (Exception ex) when (ex is ManagementException || ex is UnauthorizedAccessException)
            {
                Log.Info(name + " not available: " + ex.Message);
                return null;
            }
        }

        private static int? Call(ManagementObject target, string method, string output, uint? id = null)
        {
            if (target == null) return null;
            try
            {
                using (var input = id.HasValue ? target.GetMethodParameters(method) : null)
                {
                    if (id.HasValue) input["IDs"] = id.Value;
                    using (var answer = target.InvokeMethod(method, input, null)) return Convert.ToInt32(answer[output]);
                }
            }
            catch (Exception ex) when (ex is ManagementException || ex is UnauthorizedAccessException || ex is System.Runtime.InteropServices.COMException)
            {
                return null; // not supported by this model
            }
        }

        public PerformanceProfile? ReadProfile() => FromMode(Call(_gameZone, "GetSmartFanMode", "Data") ?? 0);

        public double? ReadCpuTemperature()
        {
            // Checked on a Legion Pro 5 16ARX8, where GetCPUTemp always answers 0. Older models only have GetCPUTemp.
            return Sensors.Plausible(Call(_other, "GetFeatureValue", "Value", CpuTemperature) ?? 0)
                ?? Sensors.Plausible(Call(_gameZone, "GetCPUTemp", "Data") ?? 0);
        }

        internal static PerformanceProfile? FromMode(int mode)
        {
            switch (mode)
            {
                case 1: return PerformanceProfile.Eco;          // Quiet, blue light
                case 2: return PerformanceProfile.Standard;     // Balance, white light
                case 3: case 224: return PerformanceProfile.Full; // Performance (red light), Extreme
                case 255: return PerformanceProfile.Custom;
                default: return null;
            }
        }

        public void Dispose()
        {
            _gameZone?.Dispose();
            _other?.Dispose();
        }
    }
}
