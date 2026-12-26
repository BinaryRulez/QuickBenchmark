using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using QuickBenchmark.Bench;
using Xunit;

namespace QuickBenchmark.Tests
{
    public class CpuKernelTests
    {
        [Fact]
        public void CompressionIsLosslessAndEffective()
        {
            var kernel = new CompressionKernel();
            kernel.Run();
            Assert.InRange(kernel.OutputLength, 1, CompressionKernel.InputSize * 3 / 4);
            Assert.Equal(kernel.Input, Decompress(kernel.Output, kernel.OutputLength));
        }

        private static byte[] Decompress(byte[] data, int length)
        {
            var output = new List<byte>();
            for (int i = 0; i < length;)
            {
                int token = data[i++];
                if (token < 0x80)
                {
                    for (int k = 0; k <= token; k++) output.Add(data[i++]);
                    continue;
                }
                int distance = data[i] | data[i + 1] << 8;
                i += 2;
                for (int k = 0; k < token - 0x80 + 4; k++) output.Add(output[output.Count - distance]);
            }
            return output.ToArray();
        }

        [Fact]
        public void SortingSorts()
        {
            var kernel = new SortingKernel();
            kernel.Run();
            Assert.Equal(kernel.Data.OrderBy(x => x), kernel.Data);
        }

        [Fact]
        public void MeasuresOnSeveralThreads()
        {
            Assert.True(CpuBenchmark.MeasureParallel(() => new IntegerKernel(), 4, 0.05, CancellationToken.None) > 0);
        }

        [Fact]
        public void ReportsAKernelThatCannotStart()
        {
            int n = 0;
            Assert.Throws<OutOfMemoryException>(() => CpuBenchmark.MeasureParallel(
                () => Interlocked.Increment(ref n) == 2 ? throw new OutOfMemoryException() : new IntegerKernel(), 4, 0.05, CancellationToken.None));
        }

        [Fact]
        public void CanBeCancelled()
        {
            using (var cancel = new CancellationTokenSource(100))
                Assert.Throws<OperationCanceledException>(() => CpuBenchmark.MeasureParallel(() => new IntegerKernel(), 2, 30, cancel.Token));
        }
    }
}
