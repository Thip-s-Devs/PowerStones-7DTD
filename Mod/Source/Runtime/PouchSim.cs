// Симуляция открытия мешочков для команды stonepouchtest. Без игры: ни ItemStack, ни инвентаря, ни экипировки, ни счётчиков
// других систем (Soft Pity / Stoneluck) здесь нет. Используется ТА ЖЕ математика, что и в игре (PouchMath), но собственный RNG.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerStones
{
    public sealed class PouchSimResult
    {
        public long Openings;
        public int Collectors;
        public double BaseStoneChancePercent;
        public CollectorOdds Odds;

        // мешочек зомби
        public long BaseOpeningsWithStone;      // открытий, где в базовом содержимом был неизвестный камень
        public long BaseStones;
        public long PlusOne, PlusTwo, NoBonus;
        public long ExtraStones;                // +1 × PlusOne + 2 × PlusTwo
        public long ZombieTotalStones { get { return BaseStones + ExtraStones; } }

        // крафтовый мешочек
        public int CraftMax;
        public long[] CraftCounts;              // индекс = число камней
        public long CraftTotalStones;
    }

    public static class PouchSim
    {
        /// <summary>Базовое содержимое мешочка зомби по Config/loot.xml: 1 неизвестный камень с шансом veryLow, принятым в моде за 5 %.</summary>
        public const double DefaultBaseStoneChancePercent = 5.0;

        public static PouchSimResult Run(long openings, int collectors, double baseStoneChancePercent, Random rng)
        {
            PouchSimResult r = new PouchSimResult();
            r.Openings = openings;
            r.Collectors = Math.Max(0, collectors);
            r.BaseStoneChancePercent = baseStoneChancePercent;
            r.Odds = PouchMath.ZombieOdds(r.Collectors);
            r.CraftMax = PouchMath.CraftMax(r.Collectors);
            r.CraftCounts = new long[r.CraftMax + 1];

            for (long i = 0; i < openings; i++)
            {
                // мешочек с зомби: реальное базовое содержимое + одна проверка Коллекционера
                if (rng.NextDouble() * 100.0 < baseStoneChancePercent) { r.BaseStones++; r.BaseOpeningsWithStone++; }
                double roll;
                ZombieBonus b = PouchMath.RollZombieBonus(rng, r.Collectors, out roll);
                switch (b)
                {
                    case ZombieBonus.PlusOne: r.PlusOne++; r.ExtraStones += 1; break;
                    case ZombieBonus.PlusTwo: r.PlusTwo++; r.ExtraStones += 2; break;
                    default: r.NoBonus++; break;
                }

                // крафтовый мешочек: равномерно 2..5+C, без бонуса +1/+2
                int c = PouchMath.CraftCount(rng, r.Collectors);
                r.CraftCounts[c]++;
                r.CraftTotalStones += c;
            }
            return r;
        }

        private static string P(long n, long total)
        {
            return (total == 0 ? 0.0 : 100.0 * n / total).ToString("0.00", CultureInfo.InvariantCulture) + "%";
        }

        private static string D(double v, string fmt) { return v.ToString(fmt, CultureInfo.InvariantCulture); }

        /// <summary>Строки вывода в формате ТЗ §7.3. Невозможные варианты скрываются.</summary>
        public static List<string> Format(PouchSimResult r)
        {
            List<string> l = new List<string>();
            l.Add("STONEPOUCHTEST | OPENINGS:" + r.Openings + " | COLLECTORS:" + r.Collectors);
            l.Add("");
            l.Add("ZOMBIE BAG");
            l.Add("BASE CONTENT: " + r.BaseStones + " unknown stones in " + r.BaseOpeningsWithStone + " openings (" + P(r.BaseOpeningsWithStone, r.Openings) +
                  "); model: 1 unknown stone at " + D(r.BaseStoneChancePercent, "0.##") + "% (Config/loot.xml)");
            if (r.Odds.PlusOne > 0.0) l.Add("+1: " + r.PlusOne + " (" + P(r.PlusOne, r.Openings) + ") | expected " + D(r.Odds.PlusOne, "0.####") + "%");
            if (r.Odds.PlusTwo > 0.0) l.Add("+2: " + r.PlusTwo + " (" + P(r.PlusTwo, r.Openings) + ") | expected " + D(r.Odds.PlusTwo, "0.####") + "%");
            if (r.Odds.None > 0.0) l.Add("NO BONUS: " + r.NoBonus + " (" + P(r.NoBonus, r.Openings) + ") | expected " + D(r.Odds.None, "0.####") + "%");
            double expZombie = r.BaseStoneChancePercent / 100.0 + (r.Odds.PlusOne + 2.0 * r.Odds.PlusTwo) / 100.0;
            l.Add("AVG CONTENT: " + D(r.Openings == 0 ? 0.0 : (double)r.ZombieTotalStones / r.Openings, "0.0000") + " unknown stones per opening | expected " + D(expZombie, "0.0000"));
            l.Add("TOTAL STONES: " + r.ZombieTotalStones + " (base " + r.BaseStones + " + extra " + r.ExtraStones + ")");
            l.Add("");
            l.Add("CRAFT BAG");
            for (int c = PouchMath.CraftMin; c <= r.CraftMax; c++)
                l.Add(c + ": " + r.CraftCounts[c] + " (" + P(r.CraftCounts[c], r.Openings) + ")");
            double expCraft = (PouchMath.CraftMin + r.CraftMax) / 2.0;
            l.Add("AVG CONTENT: " + D(r.Openings == 0 ? 0.0 : (double)r.CraftTotalStones / r.Openings, "0.0000") + " | expected " + D(expCraft, "0.0000"));
            l.Add("TOTAL STONES: " + r.CraftTotalStones);
            return l;
        }
    }
}
