using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Threading;
using QuickBenchmark.Core;

namespace QuickBenchmark.Bench
{
    /// <summary>
    /// Lenovo laptops only tell their processor temperature and performance profile to an administrator.
    /// For the time of a run, this same exe is started a second time with administrator rights (Windows asks the
    /// user), and sends both values through a pipe. It only reads, and stops as soon as the pipe is closed.
    /// The main app never has administrator rights.
    /// </summary>
    internal sealed class ElevatedSensors : IDisposable
    {
        private readonly NamedPipeServerStream _pipe;
        private readonly ManualResetEvent _first = new ManualResetEvent(false);
        private readonly object _gate = new object();
        private double? _cpu;
        private PerformanceProfile? _profile;

        public double? Cpu { get { lock (_gate) return _cpu; } }

        /// <summary>The profile, once the first values have arrived; null when there is none.</summary>
        public PerformanceProfile? Profile
        {
            get
            {
                _first.WaitOne(8000);
                lock (_gate) return _profile;
            }
        }

        /// <exception cref="Win32Exception">The user refused.</exception>
        public ElevatedSensors()
        {
            string name = "QuickBenchmark-" + Guid.NewGuid().ToString("N");
            _pipe = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            try
            {
                using (Process.Start(new ProcessStartInfo(AppInfo.CurrentExe, "--sensors " + name) { UseShellExecute = true, Verb = "runas" })) { }
                var connection = _pipe.BeginWaitForConnection(null, null);
                if (!connection.AsyncWaitHandle.WaitOne(10000)) throw new TimeoutException("The sensor process did not answer");
                _pipe.EndWaitForConnection(connection);
            }
            catch
            {
                _pipe.Dispose();
                throw;
            }
            new Thread(Receive) { IsBackground = true, Name = "Elevated sensors" }.Start();
        }

        private void Receive()
        {
            try
            {
                using (var reader = new StreamReader(_pipe))
                    for (string line; (line = reader.ReadLine()) != null;)
                    {
                        Parse(line, out var profile, out var cpu);
                        lock (_gate)
                        {
                            _profile = profile;
                            _cpu = cpu;
                        }
                        _first.Set();
                    }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException) { } // end of the run
            _first.Set();
        }

        internal static string Compose(PerformanceProfile? profile, double? cpu) =>
            profile + ";" + cpu?.ToString("0.#", CultureInfo.InvariantCulture);

        internal static void Parse(string line, out PerformanceProfile? profile, out double? cpu)
        {
            var parts = line.Split(';');
            profile = Enum.TryParse(parts[0], out PerformanceProfile p) && Enum.IsDefined(typeof(PerformanceProfile), p) ? p : (PerformanceProfile?)null;
            cpu = parts.Length > 1 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double c) ? Sensors.Plausible(c) : null;
        }

        public void Dispose() => _pipe.Dispose();

        /// <summary>The process with administrator rights: "--sensors &lt;pipe&gt;".</summary>
        public static int Serve(string pipeName)
        {
            // Identification: whoever owns the other end cannot act with this process's rights.
            using (var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Identification))
            {
                pipe.Connect(5000);
                using (var lenovo = new LenovoFirmware())
                using (var writer = new StreamWriter(pipe) { AutoFlush = true })
                    try
                    {
                        while (true)
                        {
                            writer.WriteLine(Compose(lenovo.ReadProfile(), lenovo.ReadCpuTemperature()));
                            Thread.Sleep(500);
                        }
                    }
                    catch (IOException) { return 0; } // the run is over
            }
        }
    }
}
