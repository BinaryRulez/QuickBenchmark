using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;

namespace QuickBenchmark.UI
{
    /// <summary>The flexed arm of the notification area, drawn at the exact size Windows needs.</summary>
    internal static class ArmIcon
    {
        // On a 32 x 32 grid: M = move, L = line, C = curves, Z = close.
        // Assets/QuickBenchmark.ico and the Hall of Fame use the same shape (tools/make-icon.py).
        private const string Outline =
            "M 30.2 18.6 C 27.6 14.8 23.3 12.9 19.6 14.2 C 17.7 15 16.6 16.3 16 17.8 C 15.2 15.9 15 13.8 15.4 11.7 " +
            "C 17.3 12.1 19.6 11.3 20.1 9.2 C 20.7 6.5 20.2 3.8 17.9 2.8 C 15.2 1.6 10.8 1.6 8.9 3 C 7 4.4 7 6.7 7.6 9.2 " +
            "C 5.1 13.2 2.4 18.4 2.2 22.8 C 2.1 26.8 4.9 29.4 9.3 29.8 C 15 30.3 18.9 29.2 22.7 28.3 C 25.6 27.7 28 28 30.2 28.8 Z";
        private const string Details =
            "M 16 17.8 C 15.2 19.7 13.7 20.9 11.8 21.3 M 11.6 6.3 L 11.8 2.7 M 14.6 6.1 L 14.8 2.5 M 17.3 5.9 L 17.7 3.3 " +
            "M 15.4 11.7 C 13.1 11.3 11.8 9.8 12 8 C 12.2 6.5 13.5 6.1 15 6.1 L 20.1 5.9";

        public static Bitmap Draw(int size, bool running)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) Paint(g, new RectangleF(0, 0, size, size), running);
            return bmp;
        }

        public static void Paint(Graphics g, RectangleF area, bool running)
        {
            float scale = area.Width / 32;
            var saved = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // The dark outline keeps the arm visible on a light taskbar.
            using (var outline = Path(Outline, area, scale))
            using (var fill = new SolidBrush(running ? Color.FromArgb(255, 122, 26) : Color.FromArgb(255, 217, 15)))
            using (var pen = new Pen(Color.FromArgb(74, 44, 0), Math.Max(1f, 1.3f * scale)) { LineJoin = LineJoin.Round })
            {
                g.FillPath(fill, outline);
                g.DrawPath(pen, outline);
            }
            // Fingers would only be a stain on the smallest icons.
            if (area.Width >= 24)
                using (var details = Path(Details, area, scale))
                using (var pen = new Pen(Color.FromArgb(74, 44, 0), 1.1f * scale) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawPath(pen, details);
            g.SmoothingMode = saved;
        }

        private static GraphicsPath Path(string data, RectangleF area, float scale)
        {
            var path = new GraphicsPath();
            var tokens = data.Split(' ');
            var last = PointF.Empty;
            int i = 0;
            PointF Point()
            {
                float x = float.Parse(tokens[i++], CultureInfo.InvariantCulture), y = float.Parse(tokens[i++], CultureInfo.InvariantCulture);
                return new PointF(area.X + x * scale, area.Y + y * scale);
            }
            while (i < tokens.Length)
                switch (tokens[i++])
                {
                    case "M": path.StartFigure(); last = Point(); break;
                    case "L": { var to = Point(); path.AddLine(last, to); last = to; break; }
                    case "C": { var points = new[] { last, Point(), Point(), Point() }; path.AddBeziers(points); last = points.Last(); break; }
                    case "Z": path.CloseFigure(); break;
                    default: throw new FormatException(data);
                }
            return path;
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
