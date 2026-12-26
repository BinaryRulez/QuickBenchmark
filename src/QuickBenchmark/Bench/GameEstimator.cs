using System;
using System.Collections.Generic;

namespace QuickBenchmark.Bench
{
    internal enum Resolution { FullHd, Qhd, UltraHd }

    internal enum Quality { Medium, Maximum }

    /// <summary>What one game asks of a PC. Frame rates are those of the reference PC (1000 points everywhere).</summary>
    internal sealed class GameProfile
    {
        public string Name;
        /// <summary>Frame rate the processor can prepare, whatever the graphics card.</summary>
        public double CpuFps;
        /// <summary>Frame rate the graphics card can draw at 1920x1080.</summary>
        public double GpuMedium, GpuMaximum;
        /// <summary>How strongly the pixel count slows the graphics card: 0 = not at all, 1 = proportionally.</summary>
        public double PixelsMedium, PixelsMaximum;
    }

    /// <summary>
    /// Estimates the average frame rate of a few long-lived games from the benchmark scores. No game is run.
    /// The slower of the processor and the graphics card sets the pace; each side is scaled by its score.
    /// The profiles come from published measurements, native resolution, no ray tracing, upscaling or frame
    /// generation (see "Game estimates" in the README). Expect errors of about 30 %, more on unusual PCs.
    /// </summary>
    internal static class GameEstimator
    {
        /// <summary>From the lightest to the heaviest.</summary>
        public static readonly IReadOnlyList<GameProfile> Games = new[]
        {
            new GameProfile { Name = "League of Legends", CpuFps = 350, GpuMedium = 2600, GpuMaximum = 2000, PixelsMedium = 0.65, PixelsMaximum = 0.65 },
            new GameProfile { Name = "Minecraft (Java)", CpuFps = 353, GpuMedium = 1200, GpuMaximum = 900, PixelsMedium = 0.7, PixelsMaximum = 0.7 },
            new GameProfile { Name = "Counter-Strike 2", CpuFps = 220, GpuMedium = 194, GpuMaximum = 130, PixelsMedium = 0.74, PixelsMaximum = 0.74 },
            new GameProfile { Name = "GTA V", CpuFps = 155, GpuMedium = 250, GpuMaximum = 113, PixelsMedium = 0.75, PixelsMaximum = 0.75 },
            new GameProfile { Name = "The Witcher 3", CpuFps = 400, GpuMedium = 220, GpuMaximum = 102, PixelsMedium = 0.88, PixelsMaximum = 0.8 },
            new GameProfile { Name = "Red Dead Redemption 2", CpuFps = 150, GpuMedium = 125, GpuMaximum = 53, PixelsMedium = 0.6, PixelsMaximum = 0.45 },
            new GameProfile { Name = "Cyberpunk 2077", CpuFps = 115, GpuMedium = 100, GpuMaximum = 70, PixelsMedium = 0.9, PixelsMaximum = 0.9 },
        };

        /// <summary>Null when a score is missing or when there is no real graphics card.</summary>
        /// <param name="change">Estimates for another performance profile than the one of the run.</param>
        public static int? Estimate(GameProfile game, BenchmarkResult result, Resolution resolution, Quality quality, ProfileGain change = null)
        {
            if (change != null && change.Measured) return Estimate(game, change.Run, resolution, quality);
            if (result == null || result.SoftwareGpu) return null;
            int? single = result[Category.CpuSingle]?.Score, multi = result[Category.CpuMulti]?.Score, graphics = result[Category.Graphics]?.Score;
            if (!(single > 0 && multi > 0 && graphics > 0)) return null;

            // Games depend mostly on the speed of one core, and gain nothing from dozens of them.
            double processor = Math.Pow(single.Value, 0.75) * Math.Pow(Math.Min(multi.Value, 1.5 * single.Value), 0.25) / 1000;
            // The gain is that of all the cores; the few that a game uses are held back about half as much.
            if (change != null) processor *= Math.Sqrt(1 + change.Cpu);
            double cpu = game.CpuFps * processor;

            bool maximum = quality == Quality.Maximum;
            double pixels = resolution == Resolution.UltraHd ? 4 : resolution == Resolution.Qhd ? 16 / 9.0 : 1;
            double gpu = (maximum ? game.GpuMaximum : game.GpuMedium) * graphics.Value / 1000 * (1 + (change?.Gpu ?? 0))
                / Math.Pow(pixels, maximum ? game.PixelsMaximum : game.PixelsMedium);

            // A smooth minimum: when both are close, each one slows the other a little.
            return Round(Math.Pow(Math.Pow(cpu, -4) + Math.Pow(gpu, -4), -0.25));
        }

        /// <summary>Coarser as the value grows, so as not to suggest a precision that is not there.</summary>
        internal static int Round(double fps)
        {
            int step = fps < 20 ? 1 : fps < 100 ? 5 : 10;
            return (int)Math.Round(fps / step) * step;
        }
    }
}
