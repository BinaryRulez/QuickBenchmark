using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;

namespace QuickBenchmark.Setup
{
    /// <summary>
    /// Sends a run to the public ranking (its code is in the "server" folder), only when the user asks for it.
    /// </summary>
    internal static class HallOfFame
    {
        public const int MaxNickname = 24;

        /// <summary>The server refuses incomplete runs, those without a graphics card and those of older versions.</summary>
        public static bool CanSend(BenchmarkResult r) => r.Overall.HasValue && !r.SoftwareGpu && r.IsFullyComparable;

        /// <summary>A random secret, not tied to the PC. It allows its owner to delete the results that were sent with it.</summary>
        public static string NewKey()
        {
            var bytes = new byte[16];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return string.Concat(bytes.Select(b => b.ToString("x2")));
        }

        /// <summary>Everything that leaves the PC.</summary>
        public static Dictionary<string, object> Payload(BenchmarkResult r, string nickname, string key)
        {
            var metrics = new Dictionary<string, object>();
            foreach (var m in r.Categories.SelectMany(c => c.Metrics)) metrics[m.Key.ToString()] = m.Value;
            return new Dictionary<string, object>
            {
                ["key"] = key,
                ["version"] = r.AppVersion,
                ["nickname"] = nickname,
                ["model"] = r.Model,
                ["laptop"] = r.IsLaptop,
                ["cpu"] = r.Cpu,
                ["threads"] = r.Threads,
                ["gpu"] = r.Gpu,
                ["integrated"] = r.IntegratedGpu,
                ["ram"] = r.RamGb,
                // Windows' own power mode says nothing sure about the laptop's profile.
                ["profile"] = r.IsLaptop && r.ProfileSource != ProfileSource.Windows ? r.Profile?.ToString() : null,
                ["battery"] = r.OnBattery,
                ["cpuTemperature"] = r.CpuThermal?.MaxTemperature,
                ["gpuTemperature"] = r.GpuThermal?.MaxTemperature,
                ["throttling"] = r.CpuThermal == null || r.GpuThermal == null ? (object)null : r.CpuThermal.Episodes + r.GpuThermal.Episodes,
                ["metrics"] = metrics,
            };
        }

        /// <summary>Returns the number of the run in the ranking.</summary>
        public static Task<Dictionary<string, object>> SendAsync(string server, BenchmarkResult r, string nickname, string key) =>
            CallAsync(HttpMethod.Post, server, Payload(r, nickname, key));

        /// <summary>Deletes everything that was sent with this key.</summary>
        public static Task<Dictionary<string, object>> DeleteAsync(string server, string key) =>
            CallAsync(HttpMethod.Delete, server, new Dictionary<string, object> { ["key"] = key });

        /// <summary>The page, showing one run. Browsers do not send what follows the # to the server.</summary>
        public static string PageUrl(long id, string key) => AppInfo.HallOfFameUrl + "/#run=" + id + "&key=" + key;

        private static async Task<Dictionary<string, object>> CallAsync(HttpMethod method, string server, Dictionary<string, object> body)
        {
            using (var request = new HttpRequestMessage(method, server + "/api/runs"))
            {
                request.Content = new StringContent(Json.Serialize(body, false), Encoding.UTF8, "application/json");
                using (var response = await Http.Client.SendAsync(request).ConfigureAwait(true))
                {
                    string text = await response.Content.ReadAsStringAsync().ConfigureAwait(true);
                    if (!response.IsSuccessStatusCode) throw new HttpRequestException("HTTP " + (int)response.StatusCode + " " + text);
                    return Json.ParseObject(text);
                }
            }
        }
    }
}
