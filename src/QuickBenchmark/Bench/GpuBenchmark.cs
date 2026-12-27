using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using SharpDX;
using SharpDX.D3DCompiler;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Mathematics.Interop;
using Device = SharpDX.Direct3D11.Device;
using MapFlags = SharpDX.Direct3D11.MapFlags;

namespace QuickBenchmark.Bench
{
    /// <summary>A graphics adapter able to run the test.</summary>
    internal sealed class GpuAdapter
    {
        public const int Nvidia = 0x10DE;

        public string Name;
        public int VendorId;
        public long DedicatedMemory;
        public long Luid;
        /// <summary>Built into the processor.</summary>
        public bool Integrated;
    }

    /// <summary>
    /// Direct3D 11 tests rendered off-screen at 1920x1080, so neither the monitor nor V-Sync limits them:
    /// raw computing power, a heavy full-screen pixel shader and a 3D scene of about 2 million triangles.
    /// </summary>
    internal sealed class GpuBenchmark : IDisposable
    {
        private const int Width = 1920, Height = 1080;
        private const int Groups = 1024;
        private const double OperationsPerDispatch = Groups * 64.0 * 8192;
        private const int Slices = 32, Stacks = 16, Spheres = 13 * 13 * 13;
        private const int IndexCount = Slices * Stacks * 6;

        private readonly List<IDisposable> _resources = new List<IDisposable>();
        private readonly Device _device;
        private readonly DeviceContext _context;
        private readonly Query _fence;
        private readonly SharpDX.Direct3D11.Buffer _constants;
        private readonly Texture2D _target;
        private readonly RenderTargetView _targetView;
        private readonly DepthStencilView _depthView;
        private readonly ComputeShader _compute;
        private readonly UnorderedAccessView _output;
        private readonly VertexShader _screenVertex, _sceneVertex;
        private readonly PixelShader _pixels, _scenePixel;
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public string AdapterName { get; }
        /// <summary>True when Windows renders with the CPU (no usable graphics card or driver).</summary>
        public bool IsSoftware { get; }

        /// <param name="gpu">One of FindAdapters; null renders with the processor.</param>
        public GpuBenchmark(GpuAdapter gpu)
        {
            try
            {
                if (gpu != null)
                {
                    using (var adapter = Open(gpu)) _device = Keep(new Device(adapter, DeviceCreationFlags.None, FeatureLevel.Level_11_0));
                    AdapterName = gpu.Name;
                }
                else
                {
                    _device = Keep(new Device(DriverType.Warp, DeviceCreationFlags.None, FeatureLevel.Level_11_0));
                    AdapterName = "Microsoft WARP";
                    IsSoftware = true;
                }
                _context = _device.ImmediateContext;
                _fence = Keep(new Query(_device, new QueryDescription { Type = QueryType.Event }));
                _constants = Keep(new SharpDX.Direct3D11.Buffer(_device, 16, ResourceUsage.Default, BindFlags.ConstantBuffer, CpuAccessFlags.None, ResourceOptionFlags.None, 0));

                string source = ReadShaders();
                using (var code = Compile(source, "ComputeMain", "cs_5_0")) _compute = Keep(new ComputeShader(_device, code));
                using (var code = Compile(source, "ScreenVS", "vs_5_0")) _screenVertex = Keep(new VertexShader(_device, code));
                using (var code = Compile(source, "PixelsPS", "ps_5_0")) _pixels = Keep(new PixelShader(_device, code));
                using (var code = Compile(source, "SceneVS", "vs_5_0")) _sceneVertex = Keep(new VertexShader(_device, code));
                using (var code = Compile(source, "ScenePS", "ps_5_0")) _scenePixel = Keep(new PixelShader(_device, code));

                var buffer = Keep(new SharpDX.Direct3D11.Buffer(_device, 65536 * 16, ResourceUsage.Default,
                    BindFlags.UnorderedAccess, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, 16));
                _output = Keep(new UnorderedAccessView(_device, buffer));

                _target = Keep(new Texture2D(_device, Describe(Width, Height, 1, Format.R8G8B8A8_UNorm, BindFlags.RenderTarget)));
                _targetView = Keep(new RenderTargetView(_device, _target));
                var depth = Keep(new Texture2D(_device, Describe(Width, Height, 1, Format.D32_Float, BindFlags.DepthStencil)));
                _depthView = Keep(new DepthStencilView(_device, depth));

                SetUpPipeline();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <param name="thermal">Receives the speed lost between the start and the end.</param>
        public void Run(CategoryResult result, double seconds, Action<double> progress, ThermalResult thermal, CancellationToken cancel)
        {
            // The speed of a laptop's graphics card swings from one second to the next, as it shares its power with the
            // processor. Taking the tests in turn, several times, gives each of them the same share of highs and lows.
            const int rounds = 4;
            var tests = new[]
            {
                new Workload { Metric = Metric.GpuCompute, Action = Dispatch, Unit = OperationsPerDispatch / 1e9 },
                new Workload { Metric = Metric.GpuPixels, Action = DrawPixels, Unit = 1 },
                new Workload { Metric = Metric.GpuScene, Action = DrawScene, Unit = 1 },
            };
            progress(0);
            foreach (var test in tests) RunBatch(test.Action, 1, cancel); // shader compilation by the driver, first use of the resources
            Measure(tests[0], 0.4 * seconds, cancel); // the card leaves its idle state
            var speeds = new double[rounds]; // of a whole round, as a geometric mean
            for (int round = 0; round < rounds; round++)
            {
                double sum = 0;
                for (int i = 0; i < tests.Length; i++)
                {
                    progress(0.1 + 0.9 * (round * tests.Length + i) / (rounds * tests.Length));
                    double speed = Measure(tests[i], seconds / rounds, cancel);
                    tests[i].Total += speed;
                    sum += Math.Log(speed);
                }
                speeds[round] = Math.Exp(sum / tests.Length);
            }
            foreach (var test in tests) result.Metrics[test.Metric] = test.Total / rounds * test.Unit;
            thermal.Slowdown = Math.Max(0, 1 - speeds[rounds - 1] / speeds[0]);
        }

        // ---- Measurement -----------------------------------------------------

        private sealed class Workload
        {
            public Metric Metric;
            public Action Action;
            /// <summary>Result of one repetition per second.</summary>
            public double Unit;
            /// <summary>Repetitions sent at once; kept from one round to the next.</summary>
            public int Batch = 1;
            public double Total;
        }

        /// <summary>
        /// Repetitions per second. Work is submitted in batches sized to keep the GPU busy for about 50 ms,
        /// far below the 2 seconds after which Windows resets a graphics driver.
        /// </summary>
        private double Measure(Workload work, double seconds, CancellationToken cancel)
        {
            long done = 0;
            double busy = 0;
            var total = Stopwatch.StartNew();
            do
            {
                double t = RunBatch(work.Action, work.Batch, cancel);
                if (t < 0.025 && work.Batch < 8192) { work.Batch *= 2; done = 0; busy = 0; continue; } // still ramping up
                done += work.Batch;
                busy += t;
                if (t > 0.1 && work.Batch > 1) work.Batch /= 2;
            }
            while (busy == 0 || total.Elapsed.TotalSeconds < seconds);
            return done / busy;
        }

        private double RunBatch(Action work, int count, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < count; i++) work();
            _context.End(_fence);
            _context.Flush();
            while (!_context.GetData(_fence, out RawBool _))
            {
                if (clock.Elapsed.TotalSeconds > 30) throw new TimeoutException("The graphics card does not answer.");
                if (_device.DeviceRemovedReason.Failure) _device.DeviceRemovedReason.CheckError();
                Thread.Sleep(0);
            }
            return clock.Elapsed.TotalSeconds;
        }

        // ---- Workloads -------------------------------------------------------

        private void SetConstants(float time)
        {
            var values = new[] { time, (float)Width / Height, 0.5f, 0f };
            _context.UpdateSubresource(values, _constants);
        }

        private void Dispatch()
        {
            _context.Dispatch(Groups, 1, 1);
        }

        private void DrawPixels() => DrawPixels((float)_clock.Elapsed.TotalSeconds);

        private void DrawPixels(float time)
        {
            SetConstants(time);
            _context.OutputMerger.SetTargets(_targetView);
            _context.VertexShader.Set(_screenVertex);
            _context.PixelShader.Set(_pixels);
            _context.Draw(3, 0);
        }

        private void DrawScene() => DrawScene((float)_clock.Elapsed.TotalSeconds);

        private void DrawScene(float time)
        {
            SetConstants(time);
            _context.OutputMerger.SetTargets(_depthView, _targetView);
            _context.ClearRenderTargetView(_targetView, new RawColor4(0.02f, 0.03f, 0.06f, 1));
            _context.ClearDepthStencilView(_depthView, DepthStencilClearFlags.Depth, 1, 0);
            _context.VertexShader.Set(_sceneVertex);
            _context.PixelShader.Set(_scenePixel);
            _context.DrawIndexedInstanced(IndexCount, Spheres, 0, 0, 0);
        }

        // ---- Set-up ----------------------------------------------------------

        /// <summary>
        /// The usable adapters, the default one first: graphics cards before the graphics part built into the
        /// processor, then the most dedicated memory. Empty when Windows can only render with the processor.
        /// </summary>
        public static IReadOnlyList<GpuAdapter> FindAdapters()
        {
            var list = new List<GpuAdapter>();
            using (var factory = new Factory1())
                foreach (var adapter in factory.Adapters1)
                    using (adapter)
                    {
                        var d = adapter.Description1;
                        // 0x1414 = Microsoft Basic Render Driver
                        if ((d.Flags & AdapterFlags.Software) != 0 || d.VendorId == 0x1414) continue;
                        string name = HardwareInfo.Clean(d.Description.TrimEnd('\0'));
                        // Some laptops with two graphics chips list one of them twice.
                        if (list.Any(a => a.Name == name) || !TryReadKind(adapter, out bool integrated)) continue;
                        list.Add(new GpuAdapter
                        {
                            Name = name,
                            VendorId = d.VendorId,
                            DedicatedMemory = (long)d.DedicatedVideoMemory,
                            Luid = d.Luid,
                            Integrated = integrated,
                        });
                    }
            return list.OrderBy(a => a.Integrated).ThenByDescending(a => a.DedicatedMemory).ToList();
        }

        /// <summary>False when the adapter cannot run the test.</summary>
        private static bool TryReadKind(Adapter1 adapter, out bool integrated)
        {
            integrated = false;
            try
            {
                using (var device = new Device(adapter, DeviceCreationFlags.None, FeatureLevel.Level_11_0))
                {
                    // Shares its memory with the processor: more reliable than the amount of memory,
                    // which the BIOS can set to several gigabytes for an integrated chip.
                    try { integrated = device.CheckD3D113Features2().UnifiedMemoryArchitecture; }
                    catch (SharpDXException) { integrated = adapter.Description1.DedicatedVideoMemory < 1L << 30; } // before Windows 10
                }
                return true;
            }
            catch (SharpDXException ex)
            {
                Core.Log.Info("Graphics adapter not usable: " + ex.Message);
                return false;
            }
        }

        private static Adapter1 Open(GpuAdapter wanted)
        {
            Adapter1 found = null;
            using (var factory = new Factory1())
                foreach (var adapter in factory.Adapters1)
                {
                    if (found == null && adapter.Description1.Luid == wanted.Luid) found = adapter;
                    else adapter.Dispose();
                }
            return found ?? throw new InvalidOperationException(wanted.Name + " is no longer available");
        }

        private void SetUpPipeline()
        {
            _context.ComputeShader.Set(_compute);
            _context.ComputeShader.SetConstantBuffer(0, _constants);
            _context.ComputeShader.SetUnorderedAccessView(0, _output);
            _context.VertexShader.SetConstantBuffer(0, _constants);
            _context.PixelShader.SetConstantBuffer(0, _constants);
            _context.Rasterizer.SetViewport(0, 0, Width, Height);
            _context.InputAssembler.PrimitiveTopology = PrimitiveTopology.TriangleList;

            var indices = new ushort[IndexCount];
            int k = 0;
            for (int stack = 0; stack < Stacks; stack++)
                for (int slice = 0; slice < Slices; slice++)
                {
                    int a = stack * (Slices + 1) + slice, b = a + Slices + 1;
                    foreach (int v in new[] { a, a + 1, b, a + 1, b + 1, b }) indices[k++] = (ushort)v;
                }
            var indexBuffer = Keep(SharpDX.Direct3D11.Buffer.Create(_device, BindFlags.IndexBuffer, indices));
            _context.InputAssembler.SetIndexBuffer(indexBuffer, Format.R16_UInt, 0);

            const int size = 1024;
            var description = Describe(size, size, 0, Format.R8G8B8A8_UNorm, BindFlags.ShaderResource | BindFlags.RenderTarget);
            description.OptionFlags = ResourceOptionFlags.GenerateMipMaps;
            var texture = Keep(new Texture2D(_device, description));
            var pixels = new int[size * size];
            var rnd = new Random(3);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int v = ((x / 64 + y / 64) % 2 == 0 ? 230 : 150) + rnd.Next(-25, 26);
                    pixels[y * size + x] = v | v << 8 | v << 16 | 255 << 24;
                }
            _context.UpdateSubresource(pixels, texture, 0, size * 4);
            var view = Keep(new ShaderResourceView(_device, texture));
            _context.GenerateMips(view);
            _context.PixelShader.SetShaderResource(0, view);
            _context.PixelShader.SetSampler(0, Keep(new SamplerState(_device, new SamplerStateDescription
            {
                Filter = Filter.Anisotropic,
                MaximumAnisotropy = 8,
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                ComparisonFunction = Comparison.Never,
                MaximumLod = float.MaxValue,
            })));
            SetConstants(0);
        }

        private static Texture2DDescription Describe(int width, int height, int mips, Format format, BindFlags bind) => new Texture2DDescription
        {
            Width = width,
            Height = height,
            MipLevels = mips,
            ArraySize = 1,
            Format = format,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = bind,
        };

        private static string ReadShaders()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Shaders.hlsl"))
            using (var r = new StreamReader(s))
                return r.ReadToEnd();
        }

        private static ShaderBytecode Compile(string source, string entry, string profile)
        {
            var result = ShaderBytecode.Compile(source, entry, profile, ShaderFlags.OptimizationLevel3);
            if (result.HasErrors || result.Bytecode == null) throw new InvalidOperationException(entry + ": " + result.Message);
            return result.Bytecode;
        }

        private T Keep<T>(T resource) where T : IDisposable
        {
            _resources.Add(resource);
            return resource;
        }

        // ---- Self-test ---------------------------------------------------------

        /// <summary>Renders one frame of a visual test to a picture (used by --self-test only).</summary>
        public Bitmap Capture(bool scene)
        {
            if (scene) DrawScene(1f);
            else DrawPixels(1f);
            var description = _target.Description;
            description.Usage = ResourceUsage.Staging;
            description.BindFlags = BindFlags.None;
            description.CpuAccessFlags = CpuAccessFlags.Read;
            using (var staging = new Texture2D(_device, description))
            {
                _context.CopyResource(_target, staging);
                var box = _context.MapSubresource(staging, 0, MapMode.Read, MapFlags.None);
                var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppRgb);
                var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                var row = new byte[Width * 4];
                for (int y = 0; y < Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(box.DataPointer + y * box.RowPitch, row, 0, row.Length);
                    for (int x = 0; x < row.Length; x += 4) { byte t = row[x]; row[x] = row[x + 2]; row[x + 2] = t; } // RGBA to BGRA
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, row.Length);
                }
                bitmap.UnlockBits(data);
                _context.UnmapSubresource(staging, 0);
                return bitmap;
            }
        }

        public void Dispose()
        {
            for (int i = _resources.Count - 1; i >= 0; i--) _resources[i].Dispose();
            _resources.Clear();
        }
    }
}
