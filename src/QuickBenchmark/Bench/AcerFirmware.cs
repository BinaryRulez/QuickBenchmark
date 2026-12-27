using System;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    internal sealed class AcerFirmware : IDisposable
    {
        public const uint CpuTemperature = 1u;

        public const uint CpuFan = 2u;

        public const uint GpuFan = 6u;

        public const uint GpuTemperature = 10u;

        private readonly ManagementObject _gaming;

        public AcerFirmware()
        {
            try
            {
                using ManagementClass managementClass = new ManagementClass("root\\WMI", "AcerGamingFunction", null);
                using ManagementObjectCollection source = managementClass.GetInstances();
                _gaming = source.Cast<ManagementObject>().FirstOrDefault();
            }
            catch (Exception ex) when (ex is ManagementException || ex is UnauthorizedAccessException)
            {
                Log.Info("AcerGamingFunction not available: " + ex.Message);
            }
        }

        public double? ReadCpuTemperature()
        {
            return Sensors.Plausible(Read(1u).GetValueOrDefault());
        }

        public int? ReadCpuFan()
        {
            return Read(2u);
        }

        public int? ReadGpuFan()
        {
            return Read(6u);
        }

        private int? Read(uint sensor)
        {
            if (_gaming == null)
            {
                return null;
            }
            try
            {
                using ManagementBaseObject managementBaseObject = _gaming.GetMethodParameters("GetGamingSysInfo");
                managementBaseObject["gmInput"] = Request(sensor);
                using ManagementBaseObject managementBaseObject2 = _gaming.InvokeMethod("GetGamingSysInfo", managementBaseObject, null);
                return Decode(Convert.ToUInt64(managementBaseObject2["gmOutput"]));
            }
            catch (Exception ex) when (ex is ManagementException || ex is UnauthorizedAccessException || ex is COMException)
            {
                return null;
            }
        }

        internal static uint Request(uint sensor)
        {
            return 1u | (sensor << 8);
        }

        internal static int? Decode(ulong output)
        {
            if ((output & 0xFF) == 0L)
            {
                return (int)((output >> 8) & 0xFFFF);
            }
            return null;
        }

        public void Dispose()
        {
            _gaming?.Dispose();
        }
    }
}
