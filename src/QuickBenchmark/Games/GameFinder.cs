using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QuickBenchmark.Games
{
    internal sealed class GameFinder
    {
        private struct Rect
        {
            public int Left;

            public int Top;

            public int Right;

            public int Bottom;
        }

        private static readonly HashSet<string> NotGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "vlc", "mpc-hc64",
            "Netflix", "Spotify", "Discord", "Teams", "ms-teams", "Zoom", "obs64", "PotPlayerMini64", "Video.UI", "Microsoft.Media.Player",
            "wmplayer", "POWERPNT", "WINWORD", "EXCEL", "Acrobat", "Code", "devenv", "claude", "mstsc", "ApplicationFrameHost",
            "SearchApp", "SearchHost", "SearchUI", "StartMenuExperienceHost", "ShellExperienceHost", "LockApp", "LogonUI", "consent", "dwm", "ScreenClippingHost",
            "SnippingTool", "Photos", "steam", "steamwebhelper", "upc", "UplayWebCore", "EpicGamesLauncher", "GalaxyClient", "Battle.net", "EADesktop",
            "XboxPcApp", "RainbowSixLauncher", "QuickBenchmark", "WindowsTerminal"
        };

        private const int Needed = 3;

        private int _candidate;

        private int _seen;

        public int? Process { get; private set; }

        public string Name { get; private set; }

        public bool OnScreen { get; private set; }

        public void Follow(int process)
        {
            string text = Running(process);
            if (text != null)
            {
                Process = process;
                Name = text;
            }
        }

        public bool Look()
        {
            IntPtr foregroundWindow = GetForegroundWindow();
            GetWindowThreadProcessId(foregroundWindow, out var process);
            if (Process.HasValue)
            {
                OnScreen = process == Process;
                return Running(Process.Value) == Name;
            }
            string text = ((process == 0) ? null : Running((int)process));
            bool flag = text != null && !NotGames.Contains(text) && FillsScreen(foregroundWindow);
            _seen = ((flag && process == _candidate) ? (_seen + 1) : (flag ? 1 : 0));
            _candidate = (int)process;
            if (_seen == 0 && Siege.FindProcess() is int siege)
            {
                Follow(siege);
                OnScreen = Process == process;
            }
            else if (_seen >= Needed)
            {
                Process = _candidate;
                Name = text;
                OnScreen = true;
            }
            return true;
        }

        private static string Running(int id)
        {
            try
            {
                using Process process = System.Diagnostics.Process.GetProcessById(id);
                return process.ProcessName;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                return null;
            }
        }

        private static bool FillsScreen(IntPtr window)
        {
            if (GetWindowRect(window, out var rect) && Covers(Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom), Screen.FromHandle(window).Bounds))
            {
                return (GetWindowLong(window, -16) & 0xC00000) != 12582912;
            }
            return false;
        }

        internal static bool Covers(Rectangle window, Rectangle screen)
        {
            return window.Contains(screen);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr window, out Rect rect);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr window, int index);
    }
}
