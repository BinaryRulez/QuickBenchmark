using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    internal static class Optimizer
    {
        public const int LoadSeconds = 90;

        public const int RestSeconds = 30;

        public const int WarmUpSeconds = 240;

        public const double AcceptedDrift = 0.05;

        public const double AcceptedLoss = 0.03;

        public static int Minutes(int trials)
        {
            return (int)Math.Ceiling((double)(240 + trials * 120) / 60.0);
        }

        public static List<Trial> Candidates(PowerSettings original, int baseMhz, bool changed = true)
        {
            string text = (changed ? L.Say("Réglages d'origine", "Original settings") : L.Say("Tes réglages", "Your settings"));
            List<Trial> obj = new List<Trial>
            {
                new Trial
                {
                    Name = text,
                    Original = true,
                    Settings = original
                }
            };
            Trial obj2 = new Trial
            {
                Name = L.Say("Plus économe", "Energy saving")
            };
            uint? min = 5u;
            uint? preference = 50u;
            obj2.Settings = original.With(min, null, null, preference);
            obj.Add(obj2);
            List<Trial> list = obj;
            if (baseMhz > 0)
            {
                double[] array = new double[2] { 1.3333333333333333, 1.1666666666666667 };
                foreach (double ratio2 in array)
                {
                    Trial obj3 = new Trial
                    {
                        Name = L.Say("Turbo limité à ", "Turbo limited to ") + ((double)Limit(ratio2) / 1000.0).ToString("0.0", L.T.Culture) + " GHz"
                    };
                    uint? min2 = 5u;
                    preference = Limit(ratio2);
                    obj3.Settings = original.With(min2, null, preference);
                    list.Add(obj3);
                }
            }
            list.Add(new Trial
            {
                Name = L.Say("Sans turbo", "No turbo"),
                Settings = original.With(5u, 0u)
            });
            list.Add(new Trial
            {
                Name = text + L.Say(", à la fin", ", at the end"),
                Again = true,
                Settings = original
            });
            return list;
            uint Limit(double ratio)
            {
                return (uint)(Math.Round((double)baseMhz * ratio / 100.0) * 100.0);
            }
        }

        public static string Problem(IReadOnlyList<Trial> trials)
        {
            List<string> list = (from t in trials
                where t.Result != null && t.Result.Disturbed
                select t.Name).ToList();
            if (list.Count > 0)
            {
                return L.Say("Windows ou un autre programme a travaillé pendant : ", "Windows or another program was at work during: ") + string.Join(", ", list);
            }
            Trial trial = trials.FirstOrDefault((Trial t) => t.Original);
            Trial trial2 = trials.FirstOrDefault((Trial t) => t.Again);
            if (trial == null || trial2 == null)
            {
                return null;
            }
            if (!(trial.CpuWork > 0.0) || !(trial2.CpuWork > 0.0) || !(trial.GpuWork > 0.0) || !(trial2.GpuWork > 0.0))
            {
                return L.Say("mesures incomplètes", "incomplete measurements");
            }
            double num = Math.Max(Math.Abs(trial2.CpuWork.Value / trial.CpuWork.Value - 1.0), Math.Abs(trial2.GpuWork.Value / trial.GpuWork.Value - 1.0));
            if (!(num > 0.05))
            {
                return null;
            }
            return L.Say("les mêmes réglages donnent " + (100.0 * num).ToString("0") + " % d'écart entre le début et la fin", "the same settings differ by " + (100.0 * num).ToString("0") + " % between the start and the end");
        }

        public static Trial Recommend(IReadOnlyList<Trial> trials)
        {
            Trial original = trials.FirstOrDefault((Trial t) => t.Original);
            Trial trial = original;
            if (trial == null || !trial.SpeedAgainst(original).HasValue || Problem(trials) != null)
            {
                return null;
            }
            List<Trial> source = trials.Where((Trial t) => !t.Again && t.SpeedAgainst(original).HasValue && t.CpuWork >= original.CpuWork * 0.97 && t.GpuWork >= original.GpuWork * 0.97).ToList();
            if (!source.All((Trial t) => t.Temperature.HasValue))
            {
                return source.OrderByDescending((Trial t) => t.SpeedAgainst(original)).First();
            }
            return source.OrderBy((Trial t) => t.Temperature).First();
        }

        public static async Task RunAsync(PowerTuner tuner, IReadOnlyList<Trial> trials, ElevatedSensors elevated, Action<Trial, double, HeatSample> progress, Action waiting, CancellationToken cancel)
        {
            KeyValuePair<HeatPhase, int>[] phases = new KeyValuePair<HeatPhase, int>[2]
            {
                new KeyValuePair<HeatPhase, int>(HeatPhase.Idle, 30),
                new KeyValuePair<HeatPhase, int>(HeatPhase.Both, 90)
            };
            double total = 240 + trials.Count * 120;
            tuner.BeginTrials();
            try
            {
                await HeatTest.RunAsync(new KeyValuePair<HeatPhase, int>[1]
                {
                    new KeyValuePair<HeatPhase, int>(HeatPhase.Both, 240)
                }, elevated, delegate(HeatPhase phase, double fraction, HeatSample sample)
                {
                    progress(null, fraction * 240.0 / total, sample);
                }, cancel).ConfigureAwait(continueOnCapturedContext: true);
                for (int i = 0; i < trials.Count; i++)
                {
                    int index = i;
                    Trial trial = trials[i];
                    tuner.Apply(trial.Settings);
                    for (int attempt = 0; attempt == 0 || (attempt == 1 && trial.Result.Disturbed); attempt++)
                    {
                        await WindowsMaintenance.WaitAsync(waiting, cancel).ConfigureAwait(continueOnCapturedContext: true);
                        List<HeatResult> source = await HeatTest.RunAsync(phases, elevated, delegate(HeatPhase phase, double fraction, HeatSample sample)
                        {
                            progress(trial, (240.0 + ((double)index + fraction) * 120.0) / total, sample);
                        }, cancel).ConfigureAwait(continueOnCapturedContext: true);
                        trial.Idle = source.First();
                        trial.Result = source.Last();
                    }
                }
            }
            finally
            {
                tuner.EndTrials();
            }
        }
    }
}
