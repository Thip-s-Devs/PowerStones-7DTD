using System;

namespace PowerStones.Generation
{
    /// <summary>Параметры Soft Pity. Менять баланс — только здесь.</summary>
    public static class SoftPityConfig
    {
        /// <summary>Сколько подряд неудачных камней не влияют на вероятность.</summary>
        public const int Threshold = 25;
        /// <summary>Прирост множителя «хорошей» массы за каждую неудачу сверх порога: +2%.</summary>
        public const double StepPerFailure = 0.02;
        /// <summary>Максимальный множитель вероятности хорошей находки (достигается через 100 шагов).</summary>
        public const double MaxMultiplier = 3.0;
        /// <summary>Жёсткий потолок итоговой вероятности хорошей находки (гарантии нет никогда).</summary>
        public const double MaxGoodProbability = 0.90;
        /// <summary>Защита счётчика от переполнения/мусора в сохранении.</summary>
        public const int MaxStreak = 100000;
    }

    /// <summary>Хранилище счётчика неудач: у игрока — CVar в его сохранении, в тестах — память.</summary>
    public abstract class PityStore
    {
        public abstract int Streak { get; set; }
    }

    public sealed class MemoryPityStore : PityStore
    {
        private int streak;
        public override int Streak { get { return streak; } set { streak = Math.Max(0, Math.Min(SoftPityConfig.MaxStreak, value)); } }
    }

    /// <summary>
    /// Soft Pity. Размер уже выбран и не меняется. Пусть p[i] — вероятности звёзд (после удачи и Коллекционера),
    /// G — множество «хороших» звёзд для этого размера, Pg = Σ p[i∈G].
    ///   n  = streak ≥ 25 ? streak − 25 + 1 : 0
    ///   M  = min(3.0, 1 + 0.02·n)
    ///   Pg' = max(Pg, min(Pg·M, 0.90))
    ///   p'[i∈G] = p[i]·Pg'/Pg ;  p'[i∉G] = p[i]·(1−Pg')/(1−Pg)   (сумма остаётся 1)
    /// Хорошо: малый — 5★, средний — 3★+, большой — 2★+. Хорошая находка обнуляет счётчик, иначе +1.
    /// </summary>
    public static class SoftPity
    {
        public static bool IsGood(StoneSize size, int stars)
        {
            switch (size)
            {
                case StoneSize.Small:  return stars >= 5;
                case StoneSize.Medium: return stars >= 3;
                default:               return stars >= 2;
            }
        }

        public static int MinGoodStars(StoneSize size)
        {
            return size == StoneSize.Small ? 5 : size == StoneSize.Medium ? 3 : 2;
        }

        public static int Steps(int streak)
        {
            return streak >= SoftPityConfig.Threshold ? streak - SoftPityConfig.Threshold + 1 : 0;
        }

        public static bool IsActive(int streak) { return Steps(streak) > 0; }

        public static double Multiplier(int streak)
        {
            return Math.Min(SoftPityConfig.MaxMultiplier, 1.0 + SoftPityConfig.StepPerFailure * Steps(streak));
        }

        /// <summary>Возвращает новый массив вероятностей звёзд; applied=true, если вероятности реально изменились.</summary>
        public static double[] Apply(StoneSize size, double[] p, int streak, out bool applied)
        {
            applied = false;
            if (!IsActive(streak)) return p;
            int min = MinGoodStars(size);
            double pg = 0;
            for (int i = 0; i < p.Length; i++) if (i + 1 >= min) pg += p[i];
            double pb = 1.0 - pg;
            if (pg <= 1e-12 || pb <= 1e-12) return p;
            double target = Math.Max(pg, Math.Min(pg * Multiplier(streak), SoftPityConfig.MaxGoodProbability));
            if (target <= pg + 1e-12) return p;
            double[] r = new double[p.Length];
            for (int i = 0; i < p.Length; i++) r[i] = p[i] * (i + 1 >= min ? target / pg : (1.0 - target) / pb);
            applied = true;
            return r;
        }
    }
}
