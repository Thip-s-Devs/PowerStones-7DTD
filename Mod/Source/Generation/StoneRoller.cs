using System;
using System.Collections.Generic;

namespace PowerStones.Generation
{
    /// <summary>Потокобезопасный источник случайности по умолчанию (System.Random, не UnityEngine.Random).</summary>
    public static class StoneRng
    {
        [ThreadStatic] private static Random _shared;
        private static int _seedCounter = Environment.TickCount;

        public static Random Shared
        {
            get
            {
                if (_shared == null)
                {
                    int seed = System.Threading.Interlocked.Increment(ref _seedCounter) ^ Guid.NewGuid().GetHashCode();
                    _shared = new Random(seed);
                }
                return _shared;
            }
        }
    }

    /// <summary>
    /// Чистая логика ролла камня (без зависимостей от игры → тестируется отдельно).
    /// Порядок: размер → звёзды (Stoneluck, Soft Pity; «Коллекционер камней» на размер и звёзды НЕ влияет) → число бафов → выбор бафов (редкость от Stoneluck) → значения → цвет.
    /// Все методы принимают Random; null = <see cref="StoneRng.Shared"/>.
    /// </summary>
    public static class StoneRoller
    {
        static StoneRoller()
        {
            string err;
            if (!StoneConfig.SelfCheck(out err)) PsLog.Error("StoneConfig invalid: " + err);
        }

        // ------------------------------------------------------------------ полный ролл

        /// <summary>Совместимость с 0.4.1: Luck 100, без Soft Pity.</summary>
        public static StoneRoll Roll(Random rng = null, StoneSize? size = null, int? stars = null)
        {
            return Roll(rng, GenerationContext.Legacy(), size, stars);
        }

        /// <summary>
        /// ЕДИНАЯ точка генерации. size/stars заданы → ролл «принудительный» (команды выдачи): Soft Pity не применяется и не меняется.
        /// Счётчик Pity меняется только если и размер, и звёзды выпали случайно и у контекста есть хранилище.
        /// </summary>
        public static StoneRoll Roll(Random rng, GenerationContext ctx, StoneSize? size = null, int? stars = null)
        {
            rng = rng ?? StoneRng.Shared;
            ctx = ctx ?? GenerationContext.Legacy();
            double luck = ctx.EffectiveLuck;

            GenerationTrace tr = new GenerationTrace
            {
                Source = ctx.Source, PlayerName = ctx.PlayerName, PlayerLevel = ctx.PlayerLevel, BaseLuck = ctx.BaseLuck,
                PotionActive = ctx.PotionActive, EffectiveLuck = ctx.EffectiveLuck,
                SizeBase = LuckTables.SizeProbs(StoneLuck.LegacyLuck), StarsBase = LuckTables.StarProbs(StoneLuck.LegacyLuck),
                SizeLuck = LuckTables.SizeProbs(luck), StarsLuck = LuckTables.StarProbs(luck),
                Rarity = LuckTables.RarityProbs(luck), UniqueCoefficient = LuckTables.UniqueCoefficient(luck),
                Forced = size.HasValue || stars.HasValue
            };

            StoneRoll roll = new StoneRoll();
            roll.Size = size.HasValue ? size.Value : (StoneSize)Sample(rng, tr.SizeLuck);
            roll.Size = (StoneSize)Math.Max(0, Math.Min(2, (int)roll.Size));

            double[] starP = tr.StarsLuck;
            tr.PityEnabled = ctx.Pity != null && !tr.Forced;
            tr.PityBefore = ctx.Pity != null ? ctx.Pity.Streak : 0;
            tr.PityWasActive = tr.PityEnabled && SoftPity.IsActive(tr.PityBefore);
            if (tr.PityEnabled)
            {
                bool applied;
                starP = SoftPity.Apply(roll.Size, starP, tr.PityBefore, out applied);
                tr.PityApplied = applied;
                tr.PityMultiplier = SoftPity.Multiplier(tr.PityBefore);
            }
            tr.StarsFinal = starP;

            roll.Stars = stars.HasValue
                ? Math.Max(StoneConfig.MinStars, Math.Min(StoneConfig.MaxStars, stars.Value))
                : Sample(rng, starP) + 1;

            roll.Buffs = RollBuffs(rng, roll.Size, roll.Stars, tr.Rarity);
            roll.Color = RollColor(rng);

            tr.Size = roll.Size; tr.Stars = roll.Stars;
            tr.GoodResult = SoftPity.IsGood(roll.Size, roll.Stars);
            if (tr.PityEnabled)
            {
                ctx.Pity.Streak = tr.GoodResult ? 0 : tr.PityBefore + 1;
                tr.PityReset = tr.GoodResult && tr.PityBefore > 0;
            }
            tr.PityAfter = ctx.Pity != null ? ctx.Pity.Streak : 0;

            List<BuffCategory> cats = new List<BuffCategory>(); List<string> uniq = new List<string>();
            foreach (StoneBuff b in roll.Buffs)
            {
                BuffDef d = b.Def; if (d == null) continue;
                cats.Add(d.Category);
                if (d.IsUnique) uniq.Add(d.EffectKey + (d.Kind == BuffKind.Level ? ":" + b.Raw : ""));
            }
            tr.BuffRarity = cats.ToArray(); tr.Uniques = uniq.ToArray();
            roll.Trace = tr;
            return roll;
        }

        /// <summary>Выбор индекса по вероятностям (сумма ≈ 1).</summary>
        public static int Sample(Random rng, double[] p)
        {
            double x = rng.NextDouble(), acc = 0;
            for (int i = 0; i < p.Length; i++) { acc += p[i]; if (x < acc) return i; }
            for (int i = p.Length - 1; i >= 0; i--) if (p[i] > 0) return i;
            return p.Length - 1;
        }

        // ------------------------------------------------------------------ 1. размер

        public static StoneSize RollSize(Random rng, double luck = StoneLuck.LegacyLuck)
        {
            return (StoneSize)Sample(rng, LuckTables.SizeProbs(luck));
        }

        // ------------------------------------------------------------------ 2. звёзды

        public static int RollStars(Random rng, double luck = StoneLuck.LegacyLuck)
        {
            return Sample(rng, LuckTables.StarProbs(luck)) + 1;
        }

        // ------------------------------------------------------------------ 3. число бафов (ТЗ §3.1)

        public static int BuffCount(StoneSize size, int stars)
        {
            int s = Math.Max(StoneConfig.MinStars, Math.Min(StoneConfig.MaxStars, stars));
            return StoneConfig.BuffCountTable[(int)size][s - 1];
        }

        // ------------------------------------------------------------------ 4. выбор бафов

        /// <summary>
        /// Вес бафа = вероятность его категории (зависит от Stoneluck) / число доступных бафов категории в пуле.
        /// «Доступен» = звёзд хватает (Вампиризм ур.3 — с 2★), поэтому доля категории не искажается.
        /// Предпочтения сочетаний (повторы ×0.35, единичные не повторяются) не менялись.
        /// </summary>
        public static List<StoneBuff> RollBuffs(Random rng, StoneSize size, int stars, double[] rarity = null)
        {
            rarity = rarity ?? LuckTables.RarityProbs(StoneLuck.LegacyLuck);
            IList<BuffDef> pool = StoneBuffPools.ForSize(size);
            int count = BuffCount(size, stars);

            int[] perCat = new int[3];
            for (int i = 0; i < pool.Count; i++) if (pool[i].MinStars <= stars) perCat[(int)pool[i].Category]++;
            double[] baseW = new double[pool.Count];
            for (int i = 0; i < pool.Count; i++)
                baseW[i] = pool[i].MinStars <= stars ? rarity[(int)pool[i].Category] / perCat[(int)pool[i].Category] : 0.0;

            List<StoneBuff> result = new List<StoneBuff>(count);
            int[] taken = new int[pool.Count];
            double[] w = new double[pool.Count];

            for (int n = 0; n < count; n++)
            {
                double total = 0.0;
                for (int i = 0; i < pool.Count; i++)
                {
                    double wi = baseW[i];
                    if (taken[i] > 0)
                        wi = pool[i].IsSingle ? 0.0 : wi * StoneConfig.RepeatWeightFactor;
                    w[i] = wi;
                    total += wi;
                }
                if (total <= 0.0) break; // пул исчерпан (в норме недостижимо)

                double pick = rng.NextDouble() * total;
                int chosen = pool.Count - 1;
                double acc = 0.0;
                for (int i = 0; i < pool.Count; i++)
                {
                    acc += w[i];
                    if (pick < acc && w[i] > 0.0) { chosen = i; break; }
                }
                while (w[chosen] <= 0.0 && chosen > 0) chosen--;

                taken[chosen]++;
                BuffDef def = pool[chosen];
                result.Add(new StoneBuff(def.Id, RollValue(rng, def, stars)));
            }
            return result;
        }

        // ------------------------------------------------------------------ 5–6. значение

        /// <summary>
        /// Индексное окно допустимых шагов [lo, hi] для бафа при заданных звёздах (включительно).
        /// Индекс 0 = минимум диапазона, ValueCount−1 = максимум.
        /// </summary>
        public static void ValueWindow(BuffDef def, int stars, out int lo, out int hi)
        {
            int n = def.ValueCount;
            if (n <= 1) { lo = 0; hi = 0; return; }

            int last = n - 1;
            int s = Math.Max(StoneConfig.MinStars, Math.Min(StoneConfig.MaxStars, stars));
            // целочисленно (промилле), без float-ошибок
            lo = (StoneConfig.LoPermille(s) * last + 999) / 1000;   // ceil
            hi = (StoneConfig.HiPermille(s) * last) / 1000;         // floor
            if (hi > last) hi = last;
            if (lo > hi) lo = hi;
        }

        /// <summary>Значение (Raw, со знаком). Единичные → 1. Проценты шагом 1 п.п.; реген шагом 0.1.</summary>
        public static int RollValue(Random rng, BuffDef def, int stars)
        {
            if (def.Kind == BuffKind.Level) return RollLevel(rng, def, stars);
            if (def.IsSingle) return 1;

            int lo, hi;
            ValueWindow(def, stars, out lo, out hi);
            int idx = lo + rng.Next(hi - lo + 1);
            int mag = def.MinMag + idx * def.Step;
            return def.Sign * mag;
        }

        // ------------------------------------------------------------------ 7. цвет

        /// <summary>Уровень Вампиризма среди допустимых для размера и звёзд (StoneConfig.VampirismLevels), равновероятно.</summary>
        public static int RollLevel(Random rng, BuffDef def, int stars)
        {
            List<int> levels = AllowedVampirismLevels(def.Pool, stars);
            return levels.Count == 0 ? 1 : levels[rng.Next(levels.Count)];
        }

        public static List<int> AllowedVampirismLevels(StoneSize size, int stars)
        {
            List<int> l = new List<int>();
            foreach (int[] row in StoneConfig.VampirismLevels) if (row[0] == (int)size && stars >= row[2]) l.Add(row[1]);
            return l;
        }

        /// <summary>Яркий случайный цвет: HSV, S∈[0.70,1], V∈[0.85,1] — не серый и не тёмный.</summary>
        public static StoneRgb RollColor(Random rng)
        {
            double h = rng.NextDouble() * 360.0;
            double s = StoneConfig.ColorSatMin + rng.NextDouble() * (StoneConfig.ColorSatMax - StoneConfig.ColorSatMin);
            double v = StoneConfig.ColorValMin + rng.NextDouble() * (StoneConfig.ColorValMax - StoneConfig.ColorValMin);
            return HsvToRgb(h, s, v);
        }

        public static StoneRgb HsvToRgb(double h, double s, double v)
        {
            double c = v * s;
            double hp = (h % 360.0) / 60.0;
            double x = c * (1.0 - Math.Abs(hp % 2.0 - 1.0));
            double r = 0, g = 0, b = 0;
            if      (hp < 1) { r = c; g = x; }
            else if (hp < 2) { r = x; g = c; }
            else if (hp < 3) { g = c; b = x; }
            else if (hp < 4) { g = x; b = c; }
            else if (hp < 5) { r = x; b = c; }
            else             { r = c; b = x; }
            double m = v - c;
            return new StoneRgb(ToByte(r + m), ToByte(g + m), ToByte(b + m));
        }

        private static byte ToByte(double d)
        {
            int i = (int)Math.Round(d * 255.0);
            return (byte)Math.Max(0, Math.Min(255, i));
        }

    }
}
