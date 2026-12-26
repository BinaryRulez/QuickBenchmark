using System;

namespace QuickBenchmark.Bench
{
    /// <summary>
    /// A small CPU workload. Each thread owns one instance; <see cref="Run"/> allocates nothing and
    /// returns the amount of work done. <see cref="Sink"/> keeps the JIT from removing the computation.
    /// </summary>
    internal abstract class CpuKernel
    {
        public ulong Sink;
        public abstract double Run();
    }

    /// <summary>ChaCha20-style add/rotate/xor mixing (cryptography, hashing). Unit: MB.</summary>
    internal sealed class IntegerKernel : CpuKernel
    {
        private const int Blocks = 4096;
        private uint _counter;

        public override double Run()
        {
            uint acc = 0;
            for (int n = 0; n < Blocks; n++)
            {
                uint a0 = 0x61707865, a1 = 0x3320646e, a2 = 0x79622d32, a3 = 0x6b206574;
                uint b0 = 1, b1 = 2, b2 = 3, b3 = 4, c0 = 5, c1 = 6, c2 = 7, c3 = 8;
                uint d0 = _counter++, d1 = acc, d2 = 11, d3 = 12;
                for (int i = 0; i < 10; i++)
                {
                    Quarter(ref a0, ref b0, ref c0, ref d0);
                    Quarter(ref a1, ref b1, ref c1, ref d1);
                    Quarter(ref a2, ref b2, ref c2, ref d2);
                    Quarter(ref a3, ref b3, ref c3, ref d3);
                    Quarter(ref a0, ref b1, ref c2, ref d3);
                    Quarter(ref a1, ref b2, ref c3, ref d0);
                    Quarter(ref a2, ref b3, ref c0, ref d1);
                    Quarter(ref a3, ref b0, ref c1, ref d2);
                }
                acc ^= a0 ^ a1 ^ a2 ^ a3 ^ b0 ^ b1 ^ b2 ^ b3 ^ c0 ^ c1 ^ c2 ^ c3 ^ d0 ^ d1 ^ d2 ^ d3;
            }
            Sink += acc;
            return Blocks * 64 / 1e6;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private static void Quarter(ref uint a, ref uint b, ref uint c, ref uint d)
        {
            a += b; d ^= a; d = (d << 16) | (d >> 16);
            c += d; b ^= c; b = (b << 12) | (b >> 20);
            a += b; d ^= a; d = (d << 8) | (d >> 24);
            c += d; b ^= c; b = (b << 7) | (b >> 25);
        }
    }

    /// <summary>Gravity simulation in double precision (physics, 3D). Unit: million pair interactions.</summary>
    internal sealed class FloatingPointKernel : CpuKernel
    {
        private const int N = 64, Steps = 4;
        private readonly double[] _x = new double[N], _y = new double[N], _z = new double[N];
        private readonly double[] _vx = new double[N], _vy = new double[N], _vz = new double[N];

        public FloatingPointKernel()
        {
            var rnd = new Random(42);
            for (int i = 0; i < N; i++)
            {
                _x[i] = rnd.NextDouble() * 10; _y[i] = rnd.NextDouble() * 10; _z[i] = rnd.NextDouble() * 10;
            }
        }

        public override double Run()
        {
            const double dt = 1e-6;
            for (int step = 0; step < Steps; step++)
            {
                for (int i = 0; i < N; i++)
                {
                    double xi = _x[i], yi = _y[i], zi = _z[i], ax = 0, ay = 0, az = 0;
                    for (int j = 0; j < N; j++)
                    {
                        double dx = _x[j] - xi, dy = _y[j] - yi, dz = _z[j] - zi;
                        double d2 = dx * dx + dy * dy + dz * dz + 0.01;
                        double f = 1.0 / (d2 * Math.Sqrt(d2));
                        ax += dx * f; ay += dy * f; az += dz * f;
                    }
                    _vx[i] += ax * dt; _vy[i] += ay * dt; _vz[i] += az * dt;
                }
                for (int i = 0; i < N; i++) { _x[i] += _vx[i] * dt; _y[i] += _vy[i] * dt; _z[i] += _vz[i] * dt; }
            }
            Sink += (ulong)Math.Abs(_x[0] * 1000);
            return Steps * N * N / 1e6;
        }
    }

    /// <summary>LZ77 compression with a hash table (zip, asset loading). Unit: MB of input.</summary>
    internal sealed class CompressionKernel : CpuKernel
    {
        public const int InputSize = 256 * 1024;
        private const int HashBits = 14;
        private readonly byte[] _input = MakeText();
        private readonly byte[] _output = new byte[InputSize + InputSize / 64 + 64];
        private readonly int[] _table = new int[1 << HashBits];

        internal byte[] Input => _input;
        internal byte[] Output => _output;
        internal int OutputLength { get; private set; }

        /// <summary>Deterministic word soup with a skewed distribution: compresses roughly like text.</summary>
        private static byte[] MakeText()
        {
            var rnd = new Random(7);
            var words = new byte[2048][];
            for (int i = 0; i < words.Length; i++)
            {
                words[i] = new byte[rnd.Next(2, 11)];
                for (int j = 0; j < words[i].Length; j++) words[i][j] = (byte)('a' + rnd.Next(26));
            }
            var text = new byte[InputSize];
            int p = 0;
            while (p < text.Length)
            {
                double u = rnd.NextDouble();
                var w = words[(int)(u * u * u * words.Length)];
                for (int j = 0; j < w.Length && p < text.Length; j++) text[p++] = w[j];
                if (p < text.Length) text[p++] = (byte)' ';
            }
            return text;
        }

        public override double Run()
        {
            OutputLength = Compress();
            Sink += (ulong)OutputLength;
            return InputSize / 1e6;
        }

        // Output tokens: 0x00-0x7F = that many + 1 literals follow; 0x80-0xFF = match of (value - 0x80 + 4) bytes,
        // followed by a 16-bit little-endian distance.
        private unsafe int Compress()
        {
            Array.Clear(_table, 0, _table.Length);
            fixed (byte* src = _input, dst = _output)
            fixed (int* table = _table)
            {
                int i = 0, o = 0, literals = 0, end = InputSize - 4;
                while (i < end)
                {
                    uint word = *(uint*)(src + i);
                    uint h = (word * 2654435761u) >> (32 - HashBits);
                    int candidate = table[h] - 1;
                    table[h] = i + 1;
                    if (candidate >= 0 && i - candidate <= 65535 && *(uint*)(src + candidate) == word)
                    {
                        o = Flush(src, dst, i - literals, literals, o);
                        literals = 0;
                        int length = 4;
                        while (length < 131 && i + length < InputSize && src[candidate + length] == src[i + length]) length++;
                        int distance = i - candidate;
                        dst[o++] = (byte)(0x80 + length - 4);
                        dst[o++] = (byte)distance;
                        dst[o++] = (byte)(distance >> 8);
                        i += length;
                    }
                    else
                    {
                        i++;
                        literals++;
                    }
                }
                literals += InputSize - i;
                return Flush(src, dst, InputSize - literals, literals, o);
            }
        }

        private static unsafe int Flush(byte* src, byte* dst, int from, int count, int o)
        {
            while (count > 0)
            {
                int n = Math.Min(128, count);
                dst[o++] = (byte)(n - 1);
                for (int k = 0; k < n; k++) dst[o++] = src[from++];
                count -= n;
            }
            return o;
        }
    }

    /// <summary>Quicksort of random integers: hard-to-predict branches (databases, game logic). Unit: million keys.</summary>
    internal sealed class SortingKernel : CpuKernel
    {
        private const int N = 32768;
        private readonly int[] _data = new int[N];
        private uint _seed = 2463534242;

        internal int[] Data => _data;

        public override double Run()
        {
            for (int i = 0; i < N; i++)
            {
                _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
                _data[i] = (int)_seed;
            }
            Sort(_data, 0, N - 1);
            Sink += (uint)_data[N / 2];
            return N / 1e6;
        }

        private static void Sort(int[] a, int lo, int hi)
        {
            while (hi - lo > 16)
            {
                int pivot = a[lo + (hi - lo) / 2], i = lo, j = hi;
                while (i <= j)
                {
                    while (a[i] < pivot) i++;
                    while (a[j] > pivot) j--;
                    if (i <= j) { int t = a[i]; a[i] = a[j]; a[j] = t; i++; j--; }
                }
                if (j - lo < hi - i) { Sort(a, lo, j); lo = i; }
                else { Sort(a, i, hi); hi = j; }
            }
            for (int i = lo + 1; i <= hi; i++)
            {
                int v = a[i], j = i - 1;
                while (j >= lo && a[j] > v) { a[j + 1] = a[j]; j--; }
                a[j + 1] = v;
            }
        }
    }
}
