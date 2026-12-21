// Чистая логика мешочков: бафф «Шанс выпадения мешочков» и «Коллекционер камней».
// Здесь НЕТ зависимостей от игры, ItemStack и инвентаря: файл целиком проверяется вне игры (Tools/Tests/PouchHarness.cs).
// Все проценты — «обычные» (20 = 20 %), если не сказано иное.
using System;

namespace PowerStones
{
    /// <summary>Результат проверки Коллекционера при открытии мешочка с зомби. Значение = число дополнительных камней.</summary>
    public enum ZombieBonus
    {
        None = 0,
        PlusOne = 1,
        PlusTwo = 2
    }

    /// <summary>Вероятности трёх взаимоисключающих исходов, в процентах. Сумма всегда 100.</summary>
    public struct CollectorOdds
    {
        public double PlusOne;
        public double PlusTwo;
        public double None;
    }

    public static class PouchMath
    {
        // ---------------- «Шанс выпадения мешочков» (ТЗ §3) ----------------

        /// <summary>До этой суммы бонус учитывается полностью.</summary>
        public const double BagBonusSoftCap = 50.0;

        /// <summary>Выше мягкого порога каждый процентный пункт считается с этим коэффициентом.</summary>
        public const double BagBonusOverCapFactor = 0.5;

        /// <summary>
        /// Эффективный бонус по сумме бонусов всех экипированных баффов: ≤ 50 — как есть, дальше каждый пункт вдвое слабее.
        /// 60 → 55, 90 → 70, 120 → 85, 150 → 100. Жёсткого потолка нет. Неположительное и нечисловое → 0.
        /// </summary>
        public static double EffectiveBagBonus(double raw)
        {
            if (double.IsNaN(raw) || double.IsInfinity(raw) || raw <= 0.0) return 0.0;
            if (raw <= BagBonusSoftCap) return raw;
            return BagBonusSoftCap + (raw - BagBonusSoftCap) * BagBonusOverCapFactor;
        }

        /// <summary>Множитель к базовому шансу: 1 + эффективный бонус / 100.</summary>
        public static double BagChanceMultiplier(double effectiveBonus)
        {
            return 1.0 + Math.Max(0.0, effectiveBonus) / 100.0;
        }

        /// <summary>
        /// Итоговый шанс = базовый × (1 + бонус / 100), в тех же единицах, что и базовый, но не выше maxValue
        /// (1.0 для доли, 100.0 для процентов). Бонус относительный: пункты к базе НЕ прибавляются.
        /// Нулевой бонус возвращает базовый шанс без изменений (в т.ч. значения выше maxValue не трогаются).
        /// </summary>
        public static double FinalChance(double baseChance, double effectiveBonus, double maxValue)
        {
            if (double.IsNaN(baseChance) || baseChance <= 0.0) return baseChance;
            if (effectiveBonus <= 0.0) return baseChance;
            double v = baseChance * BagChanceMultiplier(effectiveBonus);
            return v > maxValue ? Math.Max(baseChance, maxValue) : v;
        }

        // ---------------- «Коллекционер камней» — мешочек с зомби (ТЗ §5) ----------------

        public const double ZombieStepMultiplier = 1.125;     // 4-й и каждый следующий Коллекционер

        // Утверждённая таблица для 0..3 Коллекционеров, %.
        private static readonly double[] PlusOneTable = { 0.0, 20.0, 30.0, 42.0 };
        private static readonly double[] PlusTwoTable = { 0.0, 5.0, 7.5, 10.0 };

        /// <summary>
        /// Шансы исходов для n Коллекционеров. 0..3 — таблица; дальше обе ветви умножаются на 1,125 на каждого следующего
        /// (без округлений), «без бонуса» = остаток до 100 %. Если +1 и +2 вместе превысят 100 % — пропорциональная нормировка.
        /// </summary>
        public static CollectorOdds ZombieOdds(int collectors)
        {
            int n = Math.Max(0, collectors);
            double p1, p2;
            if (n < PlusOneTable.Length) { p1 = PlusOneTable[n]; p2 = PlusTwoTable[n]; }
            else
            {
                double k = Math.Pow(ZombieStepMultiplier, n - (PlusOneTable.Length - 1));
                p1 = PlusOneTable[PlusOneTable.Length - 1] * k;
                p2 = PlusTwoTable[PlusTwoTable.Length - 1] * k;
            }

            double sum = p1 + p2;
            CollectorOdds o = new CollectorOdds();
            if (sum > 100.0)
            {
                o.PlusOne = p1 / sum * 100.0;
                o.PlusTwo = p2 / sum * 100.0;
                o.None = 0.0;
            }
            else
            {
                o.PlusOne = p1;
                o.PlusTwo = p2;
                o.None = 100.0 - sum;
            }
            return o;
        }

        /// <summary>Базовое число неизвестных камней в мешочке зомби без Коллекционеров: всегда 1.</summary>
        public const int ZombieBaseStones = 1;

        /// <summary>Итог для мешочка зомби: 1 + бонус (0, 1 или 2), то есть 1, 2 или 3 камня.</summary>
        public static int ZombieTotalStones(ZombieBonus bonus) { return ZombieBaseStones + (int)bonus; }

        /// <summary>
        /// Сколько неизвестных камней надо добавить (&gt;0) или убрать (&lt;0), чтобы в мешке стало baseTarget + extra.
        /// baseTarget &lt; 0 — базовое содержимое не трогать (добавляется только extra).
        /// </summary>
        public static int ZombieStoneDelta(int currentUnknown, int extra, int baseTarget)
        {
            if (baseTarget < 0) return Math.Max(0, extra);
            return baseTarget + Math.Max(0, extra) - Math.Max(0, currentUnknown);
        }

        /// <summary>Исход по уже выпавшему числу r ∈ [0, 100): ровно один из трёх.</summary>
        public static ZombieBonus ZombieBonusFor(CollectorOdds odds, double r)
        {
            if (r < odds.PlusOne) return ZombieBonus.PlusOne;
            if (r < odds.PlusOne + odds.PlusTwo) return ZombieBonus.PlusTwo;
            return ZombieBonus.None;
        }

        /// <summary>Одна проверка на одно открытие мешочка. roll — выпавшее число 0..100 (для лога).</summary>
        public static ZombieBonus RollZombieBonus(Random rng, int collectors, out double roll)
        {
            roll = 0.0;
            if (collectors <= 0) return ZombieBonus.None;     // без Коллекционеров бросок не нужен
            roll = rng.NextDouble() * 100.0;
            return ZombieBonusFor(ZombieOdds(collectors), roll);
        }

        // ---------------- «Коллекционер камней» — крафтовый «Мешочек с камнями» (ТЗ §6) ----------------

        public const int CraftMin = 2;
        public const int CraftBaseMax = 5;

        public static int CraftMax(int collectors) { return CraftBaseMax + Math.Max(0, collectors); }

        /// <summary>Равномерно от 2 до 5 + Коллекционеры. Каждый Коллекционер двигает только верхнюю границу.</summary>
        public static int CraftCount(Random rng, int collectors)
        {
            return rng.Next(CraftMin, CraftMax(collectors) + 1);
        }
    }
}
