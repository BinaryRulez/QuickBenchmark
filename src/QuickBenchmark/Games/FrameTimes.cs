using System.Collections.Generic;
using System.Linq;

namespace QuickBenchmark.Games
{
    internal sealed class FrameTimes
    {
        private sealed class Window
        {
            public long Last;

            public readonly List<double> Times = new List<double>();
        }

        private readonly Dictionary<long, Window> _windows = new Dictionary<long, Window>();

        public void Add(long window, long ticks)
        {
            lock (_windows)
            {
                if (!_windows.TryGetValue(window, out var value))
                {
                    value = (_windows[window] = new Window());
                }
                double num = (double)(ticks - value.Last) / 10000.0;
                if (value.Last != 0L && num > 0.0)
                {
                    value.Times.Add(num);
                }
                value.Last = ticks;
            }
        }

        public List<double> Take()
        {
            lock (_windows)
            {
                List<double> result = _windows.Values.OrderByDescending((Window w) => w.Times.Count).FirstOrDefault()?.Times.ToList() ?? new List<double>();
                foreach (Window value in _windows.Values)
                {
                    value.Times.Clear();
                }
                return result;
            }
        }

        public void Clear()
        {
            lock (_windows)
            {
                _windows.Clear();
            }
        }
    }
}
