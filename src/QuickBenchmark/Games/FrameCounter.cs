using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using QuickBenchmark.Core;

namespace QuickBenchmark.Games
{
    internal sealed class FrameCounter : IDisposable
    {
        private delegate void EventCallback(IntPtr record);

        [StructLayout(LayoutKind.Explicit, Size = 448)]
        internal struct TraceLogfile
        {
            [FieldOffset(8)]
            public IntPtr LoggerName;

            [FieldOffset(28)]
            public uint Mode;

            [FieldOffset(424)]
            public IntPtr EventCallback;
        }

        private static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");

        private const ushort Present = 42;

        private const ushort PresentOverlay = 55;

        private const int PropertiesSize = 120;

        private const int NameBytes = 256;

        private readonly EventCallback _callback;

        private readonly Thread _thread;

        private readonly FrameTimes _times = new FrameTimes();

        private readonly ulong _session;

        private ulong _trace;

        private int _process;

        private volatile bool _ended;

        public bool Ended => _ended;

        public int Process
        {
            set
            {
                if (Interlocked.Exchange(ref _process, value) != value)
                {
                    _times.Clear();
                }
            }
        }

        public List<double> Take()
        {
            return _times.Take();
        }

        public FrameCounter(string name = "Frames")
        {
            string text = "QuickBenchmark-" + name;
            if (IntPtr.Size != 8)
            {
                throw new PlatformNotSupportedException("64-bit Windows only");
            }
            Control(0uL, text);
            IntPtr intPtr = Properties();
            try
            {
                Check(StartTrace(out _session, text, intPtr));
            }
            finally
            {
                Marshal.FreeHGlobal(intPtr);
            }
            try
            {
                Enable();
                _callback = OnEvent;
                TraceLogfile log = new TraceLogfile
                {
                    LoggerName = Marshal.StringToHGlobalUni(text),
                    Mode = 268435712u,
                    EventCallback = Marshal.GetFunctionPointerForDelegate(_callback)
                };
                try
                {
                    _trace = OpenTrace(ref log);
                    if (_trace == ulong.MaxValue)
                    {
                        throw new Win32Exception();
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(log.LoggerName);
                }
                _thread = new Thread((ThreadStart)delegate
                {
                    uint num = ProcessTrace(new ulong[1] { _trace }, 1u, IntPtr.Zero, IntPtr.Zero);
                    _ended = true;
                    Log.Info("Image counter ended: " + num);
                })
                {
                    IsBackground = true,
                    Name = "Image counter",
                    Priority = ThreadPriority.AboveNormal
                };
                _thread.Start();
            }
            catch
            {
                Control(_session, null);
                throw;
            }
        }

        private void Enable()
        {
            IntPtr intPtr = Marshal.AllocHGlobal(8);
            IntPtr intPtr2 = Marshal.AllocHGlobal(16);
            IntPtr intPtr3 = Marshal.AllocHGlobal(48);
            try
            {
                Marshal.WriteInt16(intPtr, 0, 1);
                Marshal.WriteInt16(intPtr, 2, 2);
                Marshal.WriteInt16(intPtr, 4, 42);
                Marshal.WriteInt16(intPtr, 6, 55);
                Marshal.WriteInt64(intPtr2, 0, intPtr.ToInt64());
                Marshal.WriteInt32(intPtr2, 8, 8);
                Marshal.WriteInt32(intPtr2, 12, -2147483136);
                for (int i = 0; i < 48; i += 8)
                {
                    Marshal.WriteInt64(intPtr3, i, 0L);
                }
                Marshal.WriteInt32(intPtr3, 0, 2);
                Marshal.WriteInt64(intPtr3, 32, intPtr2.ToInt64());
                Marshal.WriteInt32(intPtr3, 40, 1);
                Check(EnableTraceEx2(_session, in Dxgi, 1u, 5, 9223372036854775810uL, 0uL, 0u, intPtr3));
            }
            finally
            {
                Marshal.FreeHGlobal(intPtr3);
                Marshal.FreeHGlobal(intPtr2);
                Marshal.FreeHGlobal(intPtr);
            }
        }

        private void OnEvent(IntPtr record)
        {
            int num = Volatile.Read(ref _process);
            if (num == 0 || Marshal.ReadInt32(record, 12) != num)
            {
                return;
            }
            ushort num2 = (ushort)Marshal.ReadInt16(record, 40);
            if ((num2 == 42 || num2 == 55) && (ushort)Marshal.ReadInt16(record, 86) >= 12)
            {
                IntPtr ptr = Marshal.ReadIntPtr(record, 96);
                if ((Marshal.ReadInt32(ptr, 8) & 1) == 0)
                {
                    _times.Add(Marshal.ReadInt64(ptr), Marshal.ReadInt64(record, 16));
                }
            }
        }

        public void Dispose()
        {
            Control(_session, null);
            CloseTrace(_trace);
            _thread.Join(3000);
        }

        private static IntPtr Properties()
        {
            IntPtr intPtr = Marshal.AllocHGlobal(376);
            for (int i = 0; i < 376; i += 8)
            {
                Marshal.WriteInt64(intPtr, i, 0L);
            }
            Marshal.WriteInt32(intPtr, 0, 376);
            Marshal.WriteInt32(intPtr, 40, 1);
            Marshal.WriteInt32(intPtr, 44, 131072);
            Marshal.WriteInt32(intPtr, 48, 64);
            Marshal.WriteInt32(intPtr, 64, 256);
            Marshal.WriteInt32(intPtr, 68, 1);
            Marshal.WriteInt32(intPtr, 116, 120);
            return intPtr;
        }

        private static void Control(ulong session, string name)
        {
            IntPtr intPtr = Properties();
            try
            {
                ControlTrace(session, name, intPtr, 1u);
            }
            finally
            {
                Marshal.FreeHGlobal(intPtr);
            }
        }

        private static void Check(uint status)
        {
            if (status != 0)
            {
                throw new Win32Exception((int)status);
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "StartTraceW")]
        private static extern uint StartTrace(out ulong session, string name, IntPtr properties);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")]
        private static extern uint ControlTrace(ulong session, string name, IntPtr properties, uint control);

        [DllImport("advapi32.dll")]
        private static extern uint EnableTraceEx2(ulong session, in Guid provider, uint control, byte level, ulong any, ulong all, uint timeout, IntPtr parameters);

        [DllImport("advapi32.dll", EntryPoint = "OpenTraceW", SetLastError = true)]
        private static extern ulong OpenTrace(ref TraceLogfile log);

        [DllImport("advapi32.dll")]
        private static extern uint ProcessTrace([In] ulong[] traces, uint count, IntPtr start, IntPtr end);

        [DllImport("advapi32.dll")]
        private static extern uint CloseTrace(ulong trace);
    }
}
