using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace QuickBenchmark.Bench
{
    /// <summary>
    /// Speed of the drive that holds the user's data, through a temporary file and without the Windows cache
    /// (FILE_FLAG_NO_BUFFERING). Requests are sent one at a time (queue depth 1).
    /// </summary>
    internal static class DiskBenchmark
    {
        private const int Block = 1024 * 1024;
        private const int SmallBlock = 4096;
        private const long FileBytes = 512L * Block;

        public static void Run(CategoryResult result, string directory, double seconds, Action<double> progress, CancellationToken cancel)
        {
            Directory.CreateDirectory(directory);
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(directory)));
            if (drive.AvailableFreeSpace < 4 * FileBytes) throw new IOException("Not enough free disk space on " + drive.Name);

            string path = Path.Combine(directory, "disk-test.tmp");
            IntPtr buffer = VirtualAlloc(IntPtr.Zero, new IntPtr(Block), 0x3000 /* COMMIT | RESERVE */, 0x04 /* READWRITE */);
            if (buffer == IntPtr.Zero) throw new Win32Exception();
            try
            {
                var random = new byte[Block]; // random bytes: some drives compress
                new Random().NextBytes(random);
                Marshal.Copy(random, 0, buffer, Block);

                progress(0);
                long written = 0;
                using (var file = Open(path, write: true))
                {
                    var clock = Stopwatch.StartNew();
                    while (written < FileBytes && (clock.Elapsed.TotalSeconds < 2 * seconds || written < 16 * Block))
                    {
                        cancel.ThrowIfCancellationRequested();
                        Check(WriteFile(file, buffer, Block, out int n, IntPtr.Zero) && n == Block);
                        written += n;
                    }
                    Check(FlushFileBuffers(file));
                    result.Metrics[Metric.DiskWrite] = written / 1e6 / clock.Elapsed.TotalSeconds;
                }

                using (var file = Open(path, write: false))
                {
                    progress(0.4);
                    long bytes = 0, position = 0;
                    var clock = Stopwatch.StartNew();
                    while (clock.Elapsed.TotalSeconds < seconds)
                    {
                        cancel.ThrowIfCancellationRequested();
                        if (position >= written) { position = 0; Check(SetFilePointerEx(file, 0, IntPtr.Zero, 0)); }
                        Check(ReadFile(file, buffer, Block, out int n, IntPtr.Zero) && n == Block);
                        bytes += n;
                        position += n;
                    }
                    result.Metrics[Metric.DiskRead] = bytes / 1e6 / clock.Elapsed.TotalSeconds;

                    progress(0.7);
                    var rnd = new Random();
                    int blocks = (int)(written / SmallBlock);
                    bytes = 0;
                    clock.Restart();
                    while (clock.Elapsed.TotalSeconds < seconds)
                    {
                        cancel.ThrowIfCancellationRequested();
                        Check(SetFilePointerEx(file, (long)rnd.Next(blocks) * SmallBlock, IntPtr.Zero, 0));
                        Check(ReadFile(file, buffer, SmallBlock, out int n, IntPtr.Zero) && n == SmallBlock);
                        bytes += n;
                    }
                    result.Metrics[Metric.DiskRandomRead] = bytes / 1e6 / clock.Elapsed.TotalSeconds;
                }
            }
            finally
            {
                VirtualFree(buffer, IntPtr.Zero, 0x8000 /* RELEASE */);
                try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static SafeFileHandle Open(string path, bool write)
        {
            const uint noBuffering = 0x20000000, writeThrough = 0x80000000;
            var handle = CreateFile(path, write ? 0x40000000u : 0x80000000u, 0, IntPtr.Zero,
                write ? 2u /* CREATE_ALWAYS */ : 3u /* OPEN_EXISTING */, noBuffering | (write ? writeThrough : 0), IntPtr.Zero);
            Check(!handle.IsInvalid);
            return handle;
        }

        private static void Check(bool ok)
        {
            if (!ok) throw new Win32Exception();
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, int bytes, out int read, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(SafeFileHandle file, IntPtr buffer, int bytes, out int written, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFilePointerEx(SafeFileHandle file, long distance, IntPtr newPosition, uint method);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushFileBuffers(SafeFileHandle file);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(IntPtr address, IntPtr size, uint type, uint protect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFree(IntPtr address, IntPtr size, uint type);
    }
}
