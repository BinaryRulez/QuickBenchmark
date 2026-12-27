using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    internal sealed class PowerTuner
    {
        private readonly IPowerPlan _plan;

        private readonly string _backup;

        public bool HasBackup => File.Exists(_backup);

        public PowerSettings Current => _plan.Read(_plan.Active);

        public PowerSettings Original
        {
            get
            {
                Guid plan;
                return Load(out plan) ?? Current;
            }
        }

        private string TrialFile => _backup + ".essai";

        public PowerTuner(IPowerPlan plan, string backupFile)
        {
            _plan = plan;
            _backup = backupFile;
        }

        public void Apply(PowerSettings settings)
        {
            Guid active = _plan.Active;
            if (HasBackup)
            {
                Load(out var plan);
                if (plan != active)
                {
                    Restore();
                }
            }
            if (!HasBackup)
            {
                Save(active, _plan.Read(active));
            }
            _plan.Write(active, settings);
            PowerSettings powerSettings = _plan.Read(active);
            if (!powerSettings.Equals(settings))
            {
                throw new InvalidOperationException(L.Say("Windows a gardé d'autres valeurs : ", "Windows kept other values: ") + powerSettings);
            }
        }

        public void Restore()
        {
            Guid plan;
            PowerSettings powerSettings = Load(out plan);
            if (powerSettings != null)
            {
                _plan.Write(plan, powerSettings);
                if (!_plan.Read(plan).Equals(powerSettings))
                {
                    throw new InvalidOperationException(L.Say("Les réglages d'origine n'ont pas été remis.", "The original settings were not put back."));
                }
                File.Delete(_backup);
            }
        }

        public void BeginTrials()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_backup));
            File.WriteAllText(TrialFile, Json.Serialize(Current.ToJson()), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        public bool EndTrials()
        {
            if (!File.Exists(TrialFile))
            {
                return false;
            }
            PowerSettings powerSettings = PowerSettings.FromJson(Json.ParseObject(File.ReadAllText(TrialFile, Encoding.UTF8)));
            if (powerSettings != null)
            {
                if (HasBackup && powerSettings.Equals(Original))
                {
                    Restore();
                }
                else if (!powerSettings.Equals(Current))
                {
                    Apply(powerSettings);
                }
            }
            File.Delete(TrialFile);
            return true;
        }

        private void Save(Guid plan, PowerSettings settings)
        {
            Dictionary<string, object> dictionary = settings.ToJson();
            dictionary["Plan"] = plan.ToString();
            Directory.CreateDirectory(Path.GetDirectoryName(_backup));
            File.WriteAllText(_backup, Json.Serialize(dictionary), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        private PowerSettings Load(out Guid plan)
        {
            plan = Guid.Empty;
            if (!HasBackup)
            {
                return null;
            }
            Dictionary<string, object> o = Json.ParseObject(File.ReadAllText(_backup, Encoding.UTF8));
            PowerSettings powerSettings = PowerSettings.FromJson(o);
            if (powerSettings == null || !Guid.TryParse(o.GetString("Plan"), out plan))
            {
                throw new InvalidDataException("Sauvegarde illisible : " + _backup);
            }
            return powerSettings;
        }
    }
}
