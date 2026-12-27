using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using QuickBenchmark.Core;

namespace QuickBenchmark.Games
{
    internal static class GameLibrary
    {
        public static List<InstalledGame> Find()
        {
            List<InstalledGame> list = new List<InstalledGame>();
            Func<IEnumerable<InstalledGame>>[] array = new Func<IEnumerable<InstalledGame>>[4] { Steam, Ubisoft, Epic, Gog };
            foreach (Func<IEnumerable<InstalledGame>> func in array)
            {
                try
                {
                    list.AddRange(func());
                }
                catch (Exception ex)
                {
                    Log.Info("Game list: " + ex.Message);
                }
            }
            return (from g in list.Where((InstalledGame g) => Directory.Exists(g.Folder)).GroupBy((InstalledGame g) => g.Folder.TrimEnd('\\'), StringComparer.OrdinalIgnoreCase)
                select g.First()).ToList();
        }

        private static IEnumerable<InstalledGame> Steam()
        {
            if (!(Registry.GetValue("HKEY_CURRENT_USER\\Software\\Valve\\Steam", "SteamPath", null) is string text))
            {
                yield break;
            }
            string path = Path.Combine(text, "steamapps", "libraryfolders.vdf");
            List<string> list = new List<string> { text };
            if (File.Exists(path))
            {
                list.AddRange(Values(File.ReadAllText(path), "path"));
            }
            foreach (string item in list.Select((string l) => l.Replace('/', '\\')).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string apps = Path.Combine(item, "steamapps");
                if (!Directory.Exists(apps))
                {
                    continue;
                }
                string[] files = Directory.GetFiles(apps, "appmanifest_*.acf");
                for (int i = 0; i < files.Length; i++)
                {
                    string text2 = File.ReadAllText(files[i]);
                    string text3 = Values(text2, "installdir").FirstOrDefault();
                    string text4 = Values(text2, "name").FirstOrDefault();
                    if (text3 != null && text4 != null && !text4.StartsWith("Steamworks"))
                    {
                        yield return new InstalledGame
                        {
                            Name = text4,
                            Folder = Path.Combine(apps, "common", text3)
                        };
                    }
                }
            }
        }

        internal static List<string> Values(string text, string key)
        {
            return (from Match m in Regex.Matches(text, "\"" + key + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase)
                select m.Groups[1].Value.Replace("\\\\", "\\")).ToList();
        }

        private static IEnumerable<InstalledGame> Ubisoft()
        {
            return FromRegistry("SOFTWARE\\Ubisoft\\Launcher\\Installs", "InstallDir", null);
        }

        private static IEnumerable<InstalledGame> Gog()
        {
            return FromRegistry("SOFTWARE\\GOG.com\\Games", "path", "gameName");
        }

        private static List<InstalledGame> FromRegistry(string path, string folderValue, string nameValue)
        {
            List<InstalledGame> list = new List<InstalledGame>();
            using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using RegistryKey registryKey2 = registryKey.OpenSubKey(path);
            string[] array = registryKey2?.GetSubKeyNames() ?? new string[0];
            foreach (string name in array)
            {
                using RegistryKey registryKey3 = registryKey2.OpenSubKey(name);
                string text = (registryKey3?.GetValue(folderValue) as string)?.Replace('/', '\\').TrimEnd('\\');
                if (!string.IsNullOrEmpty(text))
                {
                    list.Add(new InstalledGame
                    {
                        Folder = text,
                        Name = (((nameValue == null) ? null : (registryKey3.GetValue(nameValue) as string)) ?? Path.GetFileName(text))
                    });
                }
            }
            return list;
        }

        private static IEnumerable<InstalledGame> Epic()
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic\\EpicGamesLauncher\\Data\\Manifests");
            if (!Directory.Exists(path))
            {
                yield break;
            }
            string[] files = Directory.GetFiles(path, "*.item");
            for (int i = 0; i < files.Length; i++)
            {
                Dictionary<string, object> o = Json.ParseObject(File.ReadAllText(files[i]));
                string @string = o.GetString("InstallLocation");
                if (@string != null)
                {
                    yield return new InstalledGame
                    {
                        Name = (o.GetString("DisplayName") ?? Path.GetFileName(@string)),
                        Folder = @string
                    };
                }
            }
        }

        public static InstalledGame Owner(IEnumerable<InstalledGame> games, string process)
        {
            foreach (InstalledGame game in games)
            {
                int budget = 400;
                if (Holds(new DirectoryInfo(game.Folder), process + ".exe", 4, ref budget))
                {
                    return game;
                }
            }
            return null;
        }

        private static bool Holds(DirectoryInfo folder, string file, int depth, ref int budget)
        {
            if (budget-- <= 0)
            {
                return false;
            }
            try
            {
                if (File.Exists(Path.Combine(folder.FullName, file)))
                {
                    return true;
                }
                if (depth > 0)
                {
                    DirectoryInfo[] directories = folder.GetDirectories();
                    for (int i = 0; i < directories.Length; i++)
                    {
                        if (Holds(directories[i], file, depth - 1, ref budget))
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return false;
        }
    }
}
