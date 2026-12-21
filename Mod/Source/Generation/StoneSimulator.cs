using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PowerStones.Generation
{
    public sealed class SimResult
    {
        public int Luck, Requested, Done;
        public bool PityOn, Truncated;
        public int[] Size = new int[3], Stars = new int[5], Rarity = new int[3];
        public int[,] StarsBySize = new int[3, 5];
        public int Good, StonesWithUnique, UniqueTotal, PityRolls, PityActivations, PityResets, MaxFailStreak;
        public Dictionary<string, int> Uniques = new Dictionary<string, int>();
        public double Ms;
        public int Buffs { get { return Rarity[0] + Rarity[1] + Rarity[2]; } }
    }

    /// <summary>
    /// Симулятор для stonetest: гоняет НАСТОЯЩИЙ <see cref="StoneRoller.Roll(Random, GenerationContext, StoneSize?, int?)"/>,
    /// но только как расчёт StoneRoll: ни ItemValue, ни инвентарь, ни счётчик игрока не затрагиваются —
    /// у каждого сценария свой MemoryPityStore.
    /// </summary>
    public static class StoneSimulator
    {
        public const int MaxCount = 100000;      // на один сценарий
        public const int TimeLimitMs = 3000;     // страховка от зависания

        public static SimResult Run(int count, int luck, bool pity, int seed)
        {
            count = Math.Max(1, Math.Min(MaxCount, count));
            SimResult r = new SimResult { Luck = StoneLuck.Clamp(luck), Requested = count, PityOn = pity };
            GenerationContext ctx = GenerationContext.Simulated(luck, pity);   // независимый счётчик
            Random rng = new Random(seed);
            Stopwatch sw = Stopwatch.StartNew();
            int fail = 0;
            for (int i = 0; i < count; i++)
            {
                if ((i & 255) == 255 && sw.ElapsedMilliseconds > TimeLimitMs) { r.Truncated = true; break; }
                StoneRoll roll = StoneRoller.Roll(rng, ctx);
                GenerationTrace t = roll.Trace;
                r.Done++;
                r.Size[(int)roll.Size]++; r.Stars[roll.Stars - 1]++; r.StarsBySize[(int)roll.Size, roll.Stars - 1]++;
                bool hasUnique = false;
                foreach (StoneBuff b in roll.Buffs)
                {
                    BuffDef d = b.Def; if (d == null) continue;
                    r.Rarity[(int)d.Category]++;
                    if (d.IsUnique)
                    {
                        hasUnique = true; r.UniqueTotal++;
                        string k = d.EffectKey + (d.Kind == BuffKind.Level ? "_L" + b.Raw : "");
                        int c; r.Uniques.TryGetValue(k, out c); r.Uniques[k] = c + 1;
                    }
                }
                if (hasUnique) r.StonesWithUnique++;
                if (t.GoodResult) { r.Good++; fail = 0; } else { fail++; if (fail > r.MaxFailStreak) r.MaxFailStreak = fail; }
                if (t.PityApplied) r.PityRolls++;
                if (t.PityEnabled && !t.PityWasActive && t.PityAfter == SoftPityConfig.Threshold) r.PityActivations++;
                if (t.PityReset && t.PityWasActive) r.PityResets++;
            }
            r.Ms = sw.Elapsed.TotalMilliseconds;
            return r;
        }
    }
}
