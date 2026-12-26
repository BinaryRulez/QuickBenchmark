using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

namespace QuickBenchmark.UI
{
    /// <summary>The lightning bolt of the notification area, drawn at the exact size Windows needs.</summary>
    internal static class BoltIcon
    {
        // On a 32 x 32 grid. Assets/QuickBenchmark.ico uses the same shape (tools/make-icon.py).
        private static readonly PointF[] Shape =
        {
            new PointF(19, 1), new PointF(5, 18), new PointF(14.5f, 18), new PointF(11.5f, 31), new PointF(27, 12.5f), new PointF(17, 12.5f),
        };

        public static Bitmap Draw(int size, bool running)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) Paint(g, new RectangleF(0, 0, size, size), running);
            return bmp;
        }

        public static void Paint(Graphics g, RectangleF area, bool running)
        {
            var points = Shape.Select(p => new PointF(area.X + p.X * area.Width / 32, area.Y + p.Y * area.Height / 32)).ToArray();
            var saved = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // The dark outline keeps the bolt visible on a light taskbar.
            using (var fill = new SolidBrush(running ? Color.FromArgb(255, 122, 26) : Color.FromArgb(255, 200, 30)))
            using (var outline = new Pen(Color.FromArgb(120, 70, 0), Math.Max(1f, area.Width / 20)) { LineJoin = LineJoin.Round })
            {
                g.FillPolygon(fill, points);
                g.DrawPolygon(outline, points);
            }
            g.SmoothingMode = saved;
        }

        /// <summary>An icon that owns its data (the temporary native handle is released here).</summary>
        public static Icon Create(bool running)
        {
            using (var bmp = Draw(Dpi.TrayIconSize.Width, running))
            {
                IntPtr handle = bmp.GetHicon();
                try
                {
                    using (var temporary = Icon.FromHandle(handle)) return (Icon)temporary.Clone();
                }
                finally { NativeMethods.DestroyIcon(handle); }
            }
        }
    }
}
