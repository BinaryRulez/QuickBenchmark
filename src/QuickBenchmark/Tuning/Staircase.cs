using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using QuickBenchmark.Bench;
using QuickBenchmark.Core;

namespace QuickBenchmark.Tuning
{
    internal static class Staircase
    {
        public const int StepSeconds = 60;

        public const int WarmUpSeconds = 120;

        public static int Minutes(int baseMhz)
        {
            return (int)Math.Ceiling((double)(120 + Limits(baseMhz).Count * 60) / 60.0);
        }

        public static List<uint> Limits(int baseMhz)
        {
            double num = ((baseMhz > 0) ? baseMhz : 2400);
            uint num2 = (uint)(Math.Round(0.75 * num / 200.0) * 200.0);
            uint num3 = (uint)(1.7 * num);
            uint num4 = ((num3 - num2 > 2600) ? 300u : 200u);
            List<uint> list = new List<uint>();
            for (uint num5 = num2; num5 <= num3; num5 += num4)
            {
                list.Add(num5);
            }
            return list;
        }

        public static uint? Suggested(IReadOnlyList<Step> steps)
        {
            uint? num = HotFrom(steps, 85.0);
            if (num.HasValue)
            {
                uint hot = num.GetValueOrDefault();
                return steps.Where((Step s) => s.Limit < hot && s.Temperature.HasValue).Select((Func<Step, uint?>)((Step s) => s.Limit)).LastOrDefault();
            }
            return null;
        }

        internal static bool Ignored(double? mhz, uint limit)
        {
            return mhz > 1.15 * (double)limit;
        }

        public static uint? HotFrom(IEnumerable<Step> steps, double celsius)
        {
            return steps.Where((Step s) => s.Temperature >= celsius).Select((Func<Step, uint?>)((Step s) => s.Limit)).FirstOrDefault();
        }

        public static async Task<List<Step>> RunAsync(PowerTuner tuner, ElevatedSensors elevated, Action<uint, double, HeatSample> progress, Action waiting, CancellationToken cancel)
        {
            List<Step> steps = (from l in Limits(HardwareInfo.BaseMhz)
                select new Step
                {
                    Limit = l
                }).ToList();
            uint first = steps[0].Limit;
            double total = 120 + steps.Count * 60;
            PowerSettings original = tuner.Original;
            tuner.BeginTrials();
            try
            {
                uint? min = 5u;
                uint? mhz = first;
                tuner.Apply(original.With(min, null, mhz));
                Step step = new Step
                {
                    Limit = first
                };
                Step step2 = step;
                step2.Result = await Hold(first, 120, 0.0).ConfigureAwait(continueOnCapturedContext: true);
                if (Ignored(step.Mhz, first))
                {
                    throw new NotSupportedException(L.Say("ce processeur n'obéit pas à la limite de fréquence de Windows", "this processor ignores the frequency limit of Windows"));
                }
                for (int i = 0; i < steps.Count; i++)
                {
                    uint? min2 = 5u;
                    mhz = steps[i].Limit;
                    tuner.Apply(original.With(min2, null, mhz));
                    double before2 = 120 + i * 60;
                    step = steps[i];
                    step.Result = await Hold(steps[i].Limit, 60, before2).ConfigureAwait(continueOnCapturedContext: true);
                    if (steps[i].Result.Disturbed)
                    {
                        step = steps[i];
                        step.Result = await Hold(steps[i].Limit, 60, before2).ConfigureAwait(continueOnCapturedContext: true);
                    }
                    if (i > 0 && steps[i].Reached == false && steps[i - 1].Reached == false)
                    {
                        steps.RemoveRange(i + 1, steps.Count - i - 1);
                        break;
                    }
                }
            }
            finally
            {
                tuner.EndTrials();
            }
            return steps;
            async Task<HeatResult> Hold(uint limit, int seconds, double before)
            {
                await WindowsMaintenance.WaitAsync(waiting, cancel).ConfigureAwait(continueOnCapturedContext: true);
                return (await HeatTest.RunAsync(new KeyValuePair<HeatPhase, int>[1]
                {
                    new KeyValuePair<HeatPhase, int>(HeatPhase.Cpu, seconds)
                }, elevated, delegate(HeatPhase phase, double fraction, HeatSample sample)
                {
                    progress(limit, (before + fraction * (double)seconds) / total, sample);
                }, cancel).ConfigureAwait(continueOnCapturedContext: true))[0];
            }
        }
    }
}
