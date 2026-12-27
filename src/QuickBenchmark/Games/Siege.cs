using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using QuickBenchmark.Core;

namespace QuickBenchmark.Games
{
    internal static class Siege
    {
        public const string Name = "Rainbow Six Siege";

        public const string Executable = "RainbowSix";

        private static readonly string[] Display = new string[7] { "FPSLimit", "NVReflex", "ResolutionWidth", "ResolutionHeight", "RefreshRate", "WindowMode", "VSync" };

        public static int? FindProcess()
        {
            return FindProcess("RainbowSix");
        }

        public static int? FindProcess(string name)
        {
            Process[] processesByName = Process.GetProcessesByName(name);
            try
            {
                return (processesByName.Length != 0) ? new int?(processesByName[0].Id) : null;
            }
            finally
            {
                Process[] array = processesByName;
                for (int i = 0; i < array.Length; i++)
                {
                    array[i].Dispose();
                }
            }
        }

        public static Dictionary<string, string> ReadSettings()
        {
            try
            {
                DirectoryInfo directoryInfo = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "My Games", "Rainbow Six - Siege"));
                if (!directoryInfo.Exists)
                {
                    return null;
                }
                FileInfo fileInfo = (from d in directoryInfo.GetDirectories()
                    select new FileInfo(Path.Combine(d.FullName, "GameSettings.ini")) into f
                    where f.Exists
                    orderby f.LastWriteTimeUtc descending
                    select f).FirstOrDefault();
                if (fileInfo == null)
                {
                    return null;
                }
                using FileStream stream = new FileStream(fileInfo.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using StreamReader streamReader = new StreamReader(stream);
                return ParseSettings(streamReader.ReadToEnd());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.Error("Rainbow Six settings", ex);
                return null;
            }
        }

        internal static Dictionary<string, string> ParseSettings(string text)
        {
            Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string text2 = "";
            string[] array = text.Split('\n');
            for (int i = 0; i < array.Length; i++)
            {
                string text3 = array[i].Trim();
                if (text3.Length == 0 || text3[0] == ';')
                {
                    continue;
                }
                if (text3[0] == '[')
                {
                    text2 = text3.Trim('[', ']');
                    continue;
                }
                int num = text3.IndexOf('=');
                if (num < 1)
                {
                    continue;
                }
                string text4 = text3.Substring(0, num).Trim();
                switch (text2)
                {
                case "DISPLAY":
                case "DISPLAY_SETTINGS":
                    if (!Display.Contains(text4, StringComparer.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    break;
                case "CUSTOM_QUALITY":
                    break;
                default:
                    continue;
                }
                dictionary[text4] = text3.Substring(num + 1).Trim();
            }
            return dictionary;
        }
    }
}
