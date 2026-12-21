using System;

namespace PowerStones.Generation
{
    /// <summary>
    /// Stoneluck: базовая/эффективная удача и ВСЕ таблицы вероятностей, зависящих от удачи.
    /// Единственное место, где считаются распределения размера, звёзд и редкости баффов (Luck 100 = версия 0.4.1).
    /// </summary>
    public static class StoneLuck
    {
        public const int LevelMultiplier = 2;       // BaseStoneluck = Min(Level × 2, 1000)
        public const int MaxBase = 1000;
        public const int MaxEffective = 1100;
        public const int LegacyLuck = 100;          // уровень 50; поведение версии 0.4.1
        public const double PotionBonus = 0.10;     // +10% к базовой удаче
        public const double PotionSeconds = 360.0;  // 6 минут (длительность баффа в XML — buffPowerStoneLuckPotion)
        public const string PotionBuff = "buffPowerStoneLuckPotion";
        public const string PotionItem = "powerStoneLuckPotion";

        public static int BaseFromLevel(int level)
        {
            if (level <= 0) return 0;
            if (level >= MaxBase / LevelMultiplier) return MaxBase;
            return level * LevelMultiplier;
        }

        /// <summary>Эффективная удача: база + 10% при зелье (округление до целого), не выше 1100. Зелье не суммируется.</summary>
        public static int Effective(int baseLuck, bool potion)
        {
            int b = Clamp(baseLuck, MaxBase);
            if (!potion) return b;
            int e = (int)Math.Round(b * (1.0 + PotionBonus), MidpointRounding.AwayFromZero);
            return Math.Min(MaxEffective, e);
        }

        /// <summary>
        /// Эффективная удача с баффами камней «Удача»: база × (1 + зелье 10% + сумма баффов камней / 100), округление до целого, не выше 1100.
        /// Бонусы складываются между собой (а не перемножаются); зелье по-прежнему не суммируется с собой. stoneBonusPercent = 0 даёт ровно прежний результат.
        /// </summary>
        public static int Effective(int baseLuck, bool potion, double stoneBonusPercent)
        {
            int b = Clamp(baseLuck, MaxBase);
            double bonus = stoneBonusPercent > 0.0 ? stoneBonusPercent / 100.0 : 0.0;
            if (!potion && bonus <= 0.0) return b;
            double factor = 1.0 + (potion ? PotionBonus : 0.0) + bonus;
            int e = (int)Math.Round(b * factor, MidpointRounding.AwayFromZero);
            return Math.Min(MaxEffective, e);
        }

        public static int Clamp(int luck, int max = MaxEffective) { return Math.Max(0, Math.Min(max, luck)); }

        public static double Clamp(double luck) { return Math.Max(0.0, Math.Min(MaxEffective, luck)); }
    }

    /// <summary>Утверждённые таблицы и линейная интерполяция между контрольными точками. Значения — доли (сумма = 1).</summary>
    public static class LuckTables
    {
        public static readonly int[] Points = { 0, 100, 500, 1000, 1100 };

        // Строка Luck 100 берётся из StoneConfig (исходные веса 0.4.1) — значения не дублируются.
        public static readonly double[][] Size =
        {
            P(70, 25, 5), Legacy(SizeLegacy()), P(40.28, 25, 34.72), P(12.5, 25, 62.5), P(6.94, 25, 68.06)
        };
        public static readonly double[][] Stars =
        {
            P(80, 17.5, 1.5, 0.7, 0.3), Legacy(StarsLegacy()), P(50.85, 40.15, 5, 2.5, 1.5), P(33.9, 53.3, 8, 3, 1.8), P(30.5, 54.5, 9.3, 3.5, 2.2)
        };
        public static readonly double[][] Rarity =
        {
            P(80, 17, 3), Legacy(RarityLegacy()), P(52.5, 40, 7.5), P(35, 55, 10), P(31.5, 56.5, 12)
        };

        private static double[] P(params double[] percent)
        {
            double[] r = new double[percent.Length];
            for (int i = 0; i < r.Length; i++) r[i] = percent[i] / 100.0;
            return r;
        }
        private static double[] Legacy(double[] fractions) { return fractions; }
        private static double[] SizeLegacy()
        {
            return new[] { (double)StoneConfig.SizeWeightSmall / StoneConfig.SizeWeightTotal,
                           (double)StoneConfig.SizeWeightMedium / StoneConfig.SizeWeightTotal,
                           (double)StoneConfig.SizeWeightLarge / StoneConfig.SizeWeightTotal };
        }
        private static double[] StarsLegacy()
        {
            double[] r = new double[StoneConfig.StarWeights.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (double)StoneConfig.StarWeights[i] / StoneConfig.StarWeightTotal;
            return r;
        }
        private static double[] RarityLegacy()
        {
            double t = StoneConfig.CategoryWeightOrdinary + StoneConfig.CategoryWeightRare + StoneConfig.CategoryWeightVeryRare;
            return new[] { StoneConfig.CategoryWeightOrdinary / t, StoneConfig.CategoryWeightRare / t, StoneConfig.CategoryWeightVeryRare / t };
        }

        /// <summary>Вероятности малый/средний/большой.</summary>
        public static double[] SizeProbs(double luck) { return Interp(Size, luck); }
        /// <summary>Вероятности 1★..5★ (до Soft Pity и Коллекционера).</summary>
        public static double[] StarProbs(double luck) { return Interp(Stars, luck); }
        /// <summary>Вероятности обычный/редкий/очень редкий баф.</summary>
        public static double[] RarityProbs(double luck) { return Interp(Rarity, luck); }

        /// <summary>
        /// Коэффициент «отдельной проверки» уникальных свойств = P(очень редкий при Luck)/P(очень редкий при Luck 100).
        /// Здесь уникальные свойства идут через общий пул редкости (категория «очень редкий»), поэтому это ТОЛЬКО
        /// справочное число: второй раз он НЕ применяется.
        /// </summary>
        public static double UniqueCoefficient(double luck)
        {
            return RarityProbs(luck)[2] / Rarity[1][2];
        }

        public static double[] Interp(double[][] rows, double luck)
        {
            luck = StoneLuck.Clamp(luck);
            int seg = 0;
            while (seg < Points.Length - 2 && luck > Points[seg + 1]) seg++;
            double t = (luck - Points[seg]) / (Points[seg + 1] - Points[seg]);
            double[] a = rows[seg], b = rows[seg + 1], r = new double[a.Length];
            double sum = 0;
            for (int i = 0; i < r.Length; i++) { r[i] = a[i] + (b[i] - a[i]) * t; sum += r[i]; }
            for (int i = 0; i < r.Length; i++) r[i] /= sum;     // нормализация до 100%
            return r;
        }

        /// <summary>Проверка: все контрольные строки суммируются в 100%.</summary>
        public static bool SelfCheck(out string error)
        {
            foreach (double[][] t in new[] { Size, Stars, Rarity })
                foreach (double[] row in t)
                {
                    double s = 0; foreach (double v in row) s += v;
                    if (Math.Abs(s - 1.0) > 1e-9) { error = "Luck table row sums to " + s; return false; }
                }
            error = null; return true;
        }
    }
}
