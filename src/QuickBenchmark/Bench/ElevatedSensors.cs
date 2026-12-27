using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using QuickBenchmark.Core;
using QuickBenchmark.Games;

namespace QuickBenchmark.Bench
{
    /// <summary>
    /// Lenovo and Acer laptops only tell their processor temperature to an administrator, and Windows only counts the images of a game for one.
    /// For the time of a run, this same exe is started a second time with administrator rights (Windows asks the
    /// user), and sends the values through a pipe. It only reads, and stops as soon as the pipe is closed.
    /// The main app never has administrator rights.
    /// </summary>
    internal sealed class ElevatedSensors : IDisposable
    {
        private readonly NamedPipeServerStream _pipe;

        private readonly ManualResetEvent _first = new ManualResetEvent(initialState: false);

        private readonly object _gate = new object();

        private double? _cpu;

        private int? _cpuFan;

        private int? _gpuFan;

        private int? _game;

        private PerformanceProfile? _profile;

        private readonly List<double> _frames = new List<double>();

        public static bool Useful
        {
            get
            {
                if (ProfileReader.IsLaptop)
                {
                    if (!ProfileReader.IsLenovo)
                    {
                        return ProfileReader.IsAcer;
                    }
                    return true;
                }
                return false;
            }
        }

        public double? Cpu
        {
            get
            {
                lock (_gate)
                {
                    return _cpu;
                }
            }
        }

        public int? CpuFan
        {
            get
            {
                lock (_gate)
                {
                    return _cpuFan;
                }
            }
        }

        public int? GpuFan
        {
            get
            {
                lock (_gate)
                {
                    return _gpuFan;
                }
            }
        }

        public int? Game
        {
            get
            {
                lock (_gate)
                {
                    return _game;
                }
            }
        }

        public PerformanceProfile? Profile
        {
            get
            {
                WaitForValues();
                lock (_gate)
                {
                    return _profile;
                }
            }
        }

        public List<double> TakeFrames()
        {
            lock (_gate)
            {
                List<double> result = _frames.ToList();
                _frames.Clear();
                return result;
            }
        }

        public void WaitForValues()
        {
            _first.WaitOne(8000);
        }

        public ElevatedSensors(bool game = false)
        {
            string text = "QuickBenchmark-" + Guid.NewGuid().ToString("N");
            _pipe = new NamedPipeServerStream(text, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            try
            {
                using (Process.Start(new ProcessStartInfo(AppInfo.CurrentExe, (game ? "--game-sensors " : "--sensors ") + text)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                }))
                {
                }
                IAsyncResult asyncResult = _pipe.BeginWaitForConnection(null, null);
                if (!asyncResult.AsyncWaitHandle.WaitOne(10000))
                {
                    throw new TimeoutException("The sensor process did not answer");
                }
                _pipe.EndWaitForConnection(asyncResult);
            }
            catch
            {
                _pipe.Dispose();
                throw;
            }
            Thread thread = new Thread(Receive);
            thread.IsBackground = true;
            thread.Name = "Elevated sensors";
            thread.Start();
        }

        private void Receive()
        {
            try
            {
                using StreamReader streamReader = new StreamReader(_pipe);
                string line;
                while ((line = streamReader.ReadLine()) != null)
                {
                    Parse(line, out var profile, out var cpu, out var cpuFan, out var gpuFan);
                    lock (_gate)
                    {
                        _profile = profile;
                        _cpu = cpu;
                        _cpuFan = cpuFan;
                        _gpuFan = gpuFan;
                        _game = ParseGame(line) ?? _game;
                        if (_frames.Count < 1000000)
                        {
                            _frames.AddRange(ParseFrames(line));
                        }
                    }
                    _first.Set();
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException)
            {
            }
            _first.Set();
        }

        internal static string Compose(PerformanceProfile? profile, double? cpu, int? cpuFan = null, int? gpuFan = null)
        {
            string[] array = new string[7];
            PerformanceProfile? performanceProfile = profile;
            array[0] = performanceProfile.ToString();
            array[1] = ";";
            array[2] = cpu?.ToString("0.#", CultureInfo.InvariantCulture);
            array[3] = ";";
            int? num = cpuFan;
            array[4] = num.ToString();
            array[5] = ";";
            num = gpuFan;
            array[6] = num.ToString();
            return string.Concat(array);
        }

        internal static string ComposeFrames(IEnumerable<double> times)
        {
            return ";" + string.Join(",", times.Select((double t) => Math.Round(100.0 * t).ToString(CultureInfo.InvariantCulture)));
        }

        internal static List<double> ParseFrames(string line)
        {
            List<double> list = new List<double>();
            string[] array = line.Split(';');
            if (array.Length > 4)
            {
                string[] array2 = array[4].Split(',');
                for (int i = 0; i < array2.Length; i++)
                {
                    if (int.TryParse(array2[i], NumberStyles.None, CultureInfo.InvariantCulture, out var result))
                    {
                        list.Add((double)result / 100.0);
                    }
                }
            }
            return list;
        }

        internal static int? ParseGame(string line)
        {
            string[] array = line.Split(';');
            if (array.Length <= 5 || !int.TryParse(array[5], NumberStyles.None, CultureInfo.InvariantCulture, out var result))
            {
                return null;
            }
            return result;
        }

        internal static void Parse(string line, out PerformanceProfile? profile, out double? cpu)
        {
            Parse(line, out profile, out cpu, out var _, out var _);
        }

        internal static void Parse(string line, out PerformanceProfile? profile, out double? cpu, out int? cpuFan, out int? gpuFan)
        {
            string[] parts = line.Split(';');
            profile = ((Enum.TryParse<PerformanceProfile>(parts[0], out var result) && Enum.IsDefined(typeof(PerformanceProfile), result)) ? new PerformanceProfile?(result) : null);
            cpuFan = Fan(2);
            gpuFan = Fan(3);
            cpu = ((parts.Length > 1 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var result2)) ? Sensors.Plausible(result2) : null);
            int? Fan(int i)
            {
                if (parts.Length <= i || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var result3) || result3 >= 20000)
                {
                    return null;
                }
                return result3;
            }
        }

        public void Dispose()
        {
            _pipe.Dispose();
        }

        public static int Serve(string pipeName, bool game)
        {
            using NamedPipeClientStream namedPipeClientStream = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Identification);
            namedPipeClientStream.Connect(5000);
            using AcerFirmware acerFirmware = (ProfileReader.IsAcer ? new AcerFirmware() : null);
            using LenovoFirmware lenovoFirmware = (ProfileReader.IsLenovo ? new LenovoFirmware() : null);
            FrameCounter frameCounter = (game ? StartFrameCounter() : null);
            GameFinder gameFinder = (game ? new GameFinder() : null);
            string text = null;
            StreamWriter streamWriter = new StreamWriter(namedPipeClientStream)
            {
                AutoFlush = true
            };
            try
            {
                int num = 0;
                while (true)
                {
                    if (!game || num % 3 == 0)
                    {
                        text = ((acerFirmware != null) ? Compose(null, acerFirmware.ReadCpuTemperature(), acerFirmware.ReadCpuFan(), acerFirmware.ReadGpuFan()) : ((lenovoFirmware != null) ? Compose(lenovoFirmware.ReadProfile(), lenovoFirmware.ReadCpuTemperature()) : Compose(null, null)));
                    }
                    if (game)
                    {
                        gameFinder.Look();
                        if (frameCounter != null && frameCounter.Ended)
                        {
                            frameCounter.Dispose();
                            frameCounter = StartFrameCounter();
                        }
                        if (frameCounter != null)
                        {
                            frameCounter.Process = gameFinder.Process.GetValueOrDefault();
                        }
                        streamWriter.WriteLine(text + ComposeFrames(frameCounter?.Take() ?? new List<double>()) + ";" + gameFinder.Process);
                    }
                    else
                    {
                        streamWriter.WriteLine(text);
                    }
                    Thread.Sleep(game ? 1000 : 500);
                    num++;
                }
            }
            catch (IOException)
            {
                return 0;
            }
            finally
            {
                frameCounter?.Dispose();
            }
        }

        private static FrameCounter StartFrameCounter()
        {
            try
            {
                return new FrameCounter();
            }
            catch (Exception ex)
            {
                Log.Error("Image counter", ex);
                return null;
            }
        }
    }
}
