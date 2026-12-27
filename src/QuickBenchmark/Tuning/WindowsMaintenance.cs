using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    internal static class WindowsMaintenance
    {
        private const int RunningState = 3;

        public static bool IsRunning => RanSince(DateTime.UtcNow, Read());

        public static async Task WaitAsync(Action waiting, CancellationToken cancel)
        {
            for (int waited = 0; waited < 1200; waited += 5)
            {
                if (!IsRunning)
                {
                    break;
                }
                waiting();
                await Task.Delay(5000, cancel).ConfigureAwait(continueOnCapturedContext: true);
            }
        }

        public static bool RanSince(DateTime utc)
        {
            return RanSince(utc, Read());
        }

        internal static bool RanSince(DateTime utc, IEnumerable<KeyValuePair<DateTime, int>> events)
        {
            foreach (KeyValuePair<DateTime, int> @event in events)
            {
                if (@event.Key <= utc)
                {
                    return @event.Value == 3 && @event.Key > utc.AddHours(-2.0);
                }
                if (@event.Value == 3)
                {
                    return true;
                }
            }
            return false;
        }

        private static List<KeyValuePair<DateTime, int>> Read()
        {
            List<KeyValuePair<DateTime, int>> list = new List<KeyValuePair<DateTime, int>>();
            try
            {
                using EventLogReader eventLogReader = new EventLogReader(new EventLogQuery("Microsoft-Windows-TaskScheduler/Maintenance", PathType.LogName, "*[System[EventID=800]]")
                {
                    ReverseDirection = true
                });
                while (list.Count < 100)
                {
                    using EventRecord eventRecord = eventLogReader.ReadEvent();
                    if (eventRecord == null)
                    {
                        break;
                    }
                    list.Add(Parse(eventRecord.ToXml()));
                    continue;
                }
            }
            catch (Exception ex)
            {
                Log.Info("Maintenance log not available: " + ex.Message);
            }
            return list;
        }

        internal static KeyValuePair<DateTime, int> Parse(string xml)
        {
            XmlDocument xmlDocument = new XmlDocument();
            xmlDocument.LoadXml(xml);
            string value = xmlDocument.SelectSingleNode("//*[local-name()='TimeCreated']/@SystemTime").Value;
            string innerText = xmlDocument.SelectSingleNode("//*[local-name()='Data'][@Name='hc_stateid']").InnerText;
            return new KeyValuePair<DateTime, int>(DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal), int.Parse(innerText, CultureInfo.InvariantCulture));
        }
    }
}
