using System;

namespace PowerStones.Generation
{
    /// <summary>
    /// Все числовые константы генерации. Менять баланс — только здесь.
    /// Помечено: [ТЗ] — взято из ТЗ, [REF] — из референса 3.5 (§12.2 «контракт ролла»),
    /// [ASSUMED] — в ТЗ не задано (ТЗ §15), принято по указанию задачи и подлежит согласованию.
    /// </summary>
    public static class StoneConfig
    {
        // ------------------------------------------------------------------
        // 1. РАЗМЕР  [REF §12.2]  (ориентир: из 1000 → ~125 large, ~250 medium, ~625 small)
        //    Целые веса на 1000. Сумма обязана быть 1000.
        //      Small  625 → 62.5 %
        //      Medium 250 → 25.0 %
        //      Large  125 → 12.5 %
        // ------------------------------------------------------------------
        public const int SizeWeightSmall  = 625;
        public const int SizeWeightMedium = 250;
        public const int SizeWeightLarge  = 125;
        public const int SizeWeightTotal  = 1000;

        // ------------------------------------------------------------------
        // 2. ЗВЁЗДЫ  [REF §12.2]  независимо от размера, одинаковая логика для всех размеров.
        //      1★ 678 (67.8 %)   2★ 288 (28.8 %)   3★ 15 (1.5 %)   4★ 10 (1.0 %)   5★ 9 (0.9 %)
        //    (референс §12.2 даёт 68/28.8/1.5/1/0.7; 5★ поднято на 0.2 п.п. за счёт 1★, чтобы large 5★ ≈ 1.1 на 1000, а не 0.9)
        //    Ожидание на 1000 камней: large 3+★ ≈ 125 × 0.034 = 4.25 (цель 3–5);
        //                              large 5★  ≈ 125 × 0.009 ≈ 1.1 (цель 1–2).
        // ------------------------------------------------------------------
        public static readonly int[] StarWeights = { 678, 288, 15, 10, 9 };   // индекс 0 = 1★
        public const int StarWeightTotal = 1000;
        public const int MinStars = 1;
        public const int MaxStars = 5;

        // ------------------------------------------------------------------
        // 3. КОЛИЧЕСТВО БАФОВ  [ТЗ §3.1]  — [размер][звёзды-1]
        //    Large: единичные входят в общее количество (допущение ТЗ §16.1, вопрос §15.7 открыт).
        // ------------------------------------------------------------------
        public static readonly int[][] BuffCountTable =
        {
            /* Small  */ new[] { 1, 1, 2, 2, 3 },
            /* Medium */ new[] { 2, 2, 3, 3, 4 },
            /* Large  */ new[] { 2, 2, 3, 4, 5 }
        };

        // ------------------------------------------------------------------
        // 4. РЕДКОСТЬ БАФОВ  [ASSUMED]  (ТЗ §4.2 веса не задал; по задаче — 70/25/5)
        //    Вес категории делится поровну между бафами этой категории в пуле.
        // ------------------------------------------------------------------
        public const double CategoryWeightOrdinary = 70.0;
        public const double CategoryWeightRare     = 25.0;
        public const double CategoryWeightVeryRare = 5.0;

        // ------------------------------------------------------------------
        // 5. ПОВТОРЫ  [ASSUMED]  (ТЗ §15.4 коэффициент не задал; по задаче — 0.35)
        //    Если неединичный баф уже есть на камне, его вес умножается на 0.35 (один раз,
        //    независимо от числа уже выпавших копий). Единичные: вес 0 после первого выпадения.
        // ------------------------------------------------------------------
        public const double RepeatWeightFactor = 0.35;

        // ------------------------------------------------------------------
        // 6. ОКНО ЗНАЧЕНИЯ ОТ ЗВЁЗД  [ASSUMED]  (ТЗ §3 формулу не утвердил)
        //    Диапазон бафа нормируется в [0, 1000]‰. Для s звёзд окно значений:
        //        lo(s) = ShiftPerStar × (s − 1)
        //        hi(s) = min(1000, WindowWidth + ShiftPerStar × (s − 1))
        //    При WindowWidth = 600, ShiftPerStar = 200:
        //        1★ [  0, 600]   2★ [200, 800]   3★ [400, 1000]   4★ [600, 1000]   5★ [800, 1000]
        //    Максимум диапазона достижим только с 3★ (hi < 1000 при 1–2★) — проверяется SelfCheck().
        //    Значение выбирается равномерно среди дискретных шагов, попадающих в окно.
        // ------------------------------------------------------------------
        public const int WindowWidthPermille = 600;
        public const int ShiftPerStarPermille = 200;
        public const int MaxReachedAtStars = 3;

        // ------------------------------------------------------------------
        // 7. ЦВЕТ  [ASSUMED]  яркий, не серый, не тёмный (HSV)
        //    H ∈ [0,360), S ∈ [0.70, 1.00], V ∈ [0.85, 1.00]
        // ------------------------------------------------------------------
        public const double ColorSatMin = 0.70, ColorSatMax = 1.00;
        public const double ColorValMin = 0.85, ColorValMax = 1.00;

        // ------------------------------------------------------------------
        // 8. ПРОЧЕЕ
        // ------------------------------------------------------------------
        // Старые множители Коллекционера (CollectorBagDropMult 1.25, CollectorRollMult 1.30, CollectorMinStars 4) УДАЛЕНЫ:
        // новый «Коллекционер камней» работает только на мешочки (ZombiePouch / CraftPouch) и не влияет на размер, звёзды и Stoneluck.

        // ---- Вампиризм (ps_vampirism_level): допустимые уровни. Контракт с модулем 3. ----
        // {размер, уровень, минимум звёзд}: ур.1 — средний от 1★, ур.2 — средний от 4★, ур.3 — большой от 2★.
        // Если допустимо несколько уровней (средний 4★+), выбирается равновероятно [ASSUMED].
        public static readonly int[][] VampirismLevels =
        {
            new[] { (int)StoneSize.Medium, 1, 1 },
            new[] { (int)StoneSize.Medium, 2, 4 },
            new[] { (int)StoneSize.Large,  3, 2 },
        };

        /// <summary>Минимум звёзд, с которых вампиризм вообще возможен на камне этого размера (0 → недоступен: 99).</summary>
        public static int VampirismMinStars(StoneSize size)
        {
            int min = 99;
            foreach (int[] row in VampirismLevels) if (row[0] == (int)size) min = Math.Min(min, row[2]);
            return min;
        }

        /// <summary>Запасной носитель: если powerStone* ещё не объявлены (XML не загрузился), metadata едет на нём.</summary>
        public const string TestCarrier = "modArmorPlatingBasic";

        /// <summary>Формат metadata. Увеличивать при несовместимых изменениях.</summary>
        public const int MetadataVersion = 1;

        /// <summary>Дублировать звёзды в ItemValue.Quality. ВЫКЛ: эффекты идут через CVar, а Quality у мода брони может влиять на UI/ресурсы.</summary>
        public const bool MirrorStarsToQuality = false;

        // ---- Имена базовых предметов. ДОЛЖНЫ совпадать с <item name="..."> в items.xml (зона XML). ----
        public const string ItemNameSmall  = "powerStoneSmall";
        public const string ItemNameMedium = "powerStoneMedium";
        public const string ItemNameLarge  = "powerStoneLarge";

        /// <summary>Проверка согласованности констант. Возвращает false и текст ошибки, если что-то сломано.</summary>
        public static bool SelfCheck(out string error)
        {
            if (SizeWeightSmall + SizeWeightMedium + SizeWeightLarge != SizeWeightTotal)
            { error = "Size weights must sum to " + SizeWeightTotal; return false; }

            int sum = 0;
            for (int i = 0; i < StarWeights.Length; i++) sum += StarWeights[i];
            if (StarWeights.Length != MaxStars || sum != StarWeightTotal)
            { error = "Star weights must have 5 entries summing to " + StarWeightTotal; return false; }

            // Максимум недостижим при <3★ и достижим при ≥3★.
            if (HiPermille(MaxReachedAtStars - 1) >= 1000)
            { error = "Range max reachable below " + MaxReachedAtStars + " stars"; return false; }
            if (HiPermille(MaxReachedAtStars) < 1000)
            { error = "Range max not reachable at " + MaxReachedAtStars + " stars"; return false; }

            for (int s = MinStars; s <= MaxStars; s++)
                if (LoPermille(s) > HiPermille(s))
                { error = "Empty window at " + s + " stars"; return false; }

            for (int size = 0; size < 3; size++)
                if (BuffCountTable[size].Length != MaxStars)
                { error = "BuffCountTable row " + size + " must have 5 entries"; return false; }

            string luckErr;
            if (!LuckTables.SelfCheck(out luckErr)) { error = luckErr; return false; }

            error = null;
            return true;
        }

        public static int LoPermille(int stars)
        {
            return Math.Min(1000, ShiftPerStarPermille * (stars - 1));
        }

        public static int HiPermille(int stars)
        {
            return Math.Min(1000, WindowWidthPermille + ShiftPerStarPermille * (stars - 1));
        }

        public static string ItemNameFor(StoneSize size)
        {
            switch (size)
            {
                case StoneSize.Small:  return ItemNameSmall;
                case StoneSize.Medium: return ItemNameMedium;
                default:               return ItemNameLarge;
            }
        }
    }
}
