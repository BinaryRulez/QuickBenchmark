using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace QuickBenchmark.Core
{
    /// <summary>User settings stored as JSON in %LOCALAPPDATA%\QuickBenchmark\config.json. Unknown keys are preserved.</summary>
    internal sealed class Settings
    {
        private const string KeyLanguage = "Language";
        private const string KeyLastUpdateCheck = "LastUpdateCheck";
        private const string KeyNoAdministrator = "NoAdministrator";
        private const string KeyNickname = "Nickname";
        private const string KeyLimitTemperature = "LimitTemperature";
        private const string KeyHallOfFameKey = "HallOfFameKey";

        private readonly string _path;
        private readonly Dictionary<string, object> _values;

        private Settings(string path, Dictionary<string, object> values)
        {
            _path = path;
            _values = values;
        }

        public static Settings Load(string path)
        {
            var values = new Dictionary<string, object>(StringComparer.Ordinal);
            try
            {
                if (File.Exists(path))
                    foreach (var kv in Json.ParseObject(File.ReadAllText(path, Encoding.UTF8))) values[kv.Key] = kv.Value;
            }
            catch (Exception ex)
            {
                Log.Error("Unreadable settings, starting fresh", ex);
            }
            return new Settings(path, values);
        }

        /// <summary>"auto", "en" or "fr".</summary>
        public string Language
        {
            get => _values.GetString(KeyLanguage) ?? "auto";
            set { _values[KeyLanguage] = value; Save(); }
        }

        public DateTimeOffset? LastUpdateCheck
        {
            get => _values.GetDate(KeyLastUpdateCheck);
            set { _values[KeyLastUpdateCheck] = value?.ToString("o", CultureInfo.InvariantCulture); Save(); }
        }

        /// <summary>Lenovo laptops: ask for administrator rights during a run to read the processor temperature and the profile.</summary>
        public bool UseAdministrator
        {
            get => !_values.GetBool(KeyNoAdministrator);
            set { _values[KeyNoAdministrator] = !value; Save(); }
        }

        /// <summary>Shown in the Hall of Fame; null = anonymous.</summary>
        public string Nickname
        {
            get => _values.GetString(KeyNickname);
            set { _values[KeyNickname] = value; Save(); }
        }

        /// <summary>Temperature in degrees Celsius that "Find the limit" stays below; null = not chosen yet.</summary>
        public double? LimitTemperature
        {
            get => _values.GetDouble(KeyLimitTemperature);
            set { _values[KeyLimitTemperature] = value; Save(); }
        }

        /// <summary>Secret of this PC in the Hall of Fame; null until the user agreed to send a first result.</summary>
        public string HallOfFameKey
        {
            get => _values.GetString(KeyHallOfFameKey);
            set { _values[KeyHallOfFameKey] = value; Save(); }
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                File.WriteAllText(_path, Json.Serialize(_values), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Error("Could not save settings", ex);
            }
        }
    }
}
