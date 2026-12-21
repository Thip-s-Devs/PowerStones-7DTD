// Чтение «Шанса выпадения мешочков» и «Коллекционера камней» с надетых камней.
// Считывание идёт ТОЛЬКО по событию (смерть зомби, открытие мешочка, команда, окно stoneluck), не каждый кадр и не тиком:
// экипировка читается через Armor.Scan, как и везде в моде.
//
// Источники значений (центральный генератор принадлежит агенту 1, формат записи заранее неизвестен, поэтому читаются оба):
//   1) прямой ключ metadata камня: ps_bag_drop_bonus (число, %) и ps_stone_collector (≠0 / true — свойство есть);
//   2) запасной путь: баф в ps_buffs, у которого BuffDef.EffectKey входит в BagBonusEffectKeys / равен CollectorEffectKey.
// Если у камня есть прямой ключ — он считается итогом по камню, баффы этого камня не суммируются повторно.
// Один камень даёт Коллекционера максимум один раз; один и тот же экземпляр (по ps_uid / ссылке) не считается дважды.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PowerStones.Generation;

namespace PowerStones
{
    /// <summary>Итог по надетым камням игрока для мешочков.</summary>
    public sealed class PouchModifiers
    {
        public static readonly PouchModifiers Empty = new PouchModifiers();

        public int CollectorCount;          // число надетых Коллекционеров
        public double RawBagBonus;          // сумма «Шанс выпадения мешочков», %
        public int StonesCounted;           // сколько различных камней учтено

        public double EffectiveBagBonus { get { return PouchMath.EffectiveBagBonus(RawBagBonus); } }
        public double BagMultiplier { get { return PouchMath.BagChanceMultiplier(EffectiveBagBonus); } }
    }

    public static class PouchBonuses
    {
        public const string KeyBagDropBonus = "ps_bag_drop_bonus";
        public const string KeyStoneCollector = "ps_stone_collector";

        /// <summary>EffectKey бафа «Шанс выпадения мешочков» в StoneBuffPools (если агент 1 заведёт его как обычный баф).
        /// Интегратор: поправьте список под фактический ключ, если он отличается.</summary>
        public static readonly string[] BagBonusEffectKeys = { "bag_drop_chance", "bag_drop_bonus", "pouch_drop_chance" };

        public const string CollectorEffectKey = "stone_collector";

        // ---------------- чтение ----------------

        /// <summary>Считывает экипировку игрока сейчас. Любая ошибка → пустой результат (мешочки работают как раньше).</summary>
        public static PouchModifiers Read(object player)
        {
            if (player == null) return PouchModifiers.Empty;
            try { return FromStones(Armor.Scan(player)); }
            catch (Exception e)
            {
                PsLog.WarnOnce("pouch.read", "не удалось прочитать камни игрока для мешочков: " + e.Message);
                return PouchModifiers.Empty;
            }
        }

        public static PouchModifiers FromStones(IEnumerable<EquippedStone> stones)
        {
            PouchModifiers m = new PouchModifiers();
            if (stones == null) return m;
            HashSet<string> seenUid = new HashSet<string>();
            List<object> seenRef = new List<object>();
            foreach (EquippedStone s in stones)
            {
                if (s == null || s.ArmorBroken || s.Mod == null) continue;      // сломанная броня не работает, как и в StoneTotals
                string uid = ItemMeta.GetString(s.Mod, StoneMetadata.KeyUid);
                if (!string.IsNullOrEmpty(uid)) { if (!seenUid.Add(uid)) continue; }
                else
                {
                    bool dup = false;
                    foreach (object o in seenRef) if (ReferenceEquals(o, s.Mod)) { dup = true; break; }
                    if (dup) continue;
                    seenRef.Add(s.Mod);
                }

                double bag; bool collector;
                ReadStone(s.Mod, s.Roll, out bag, out collector);
                m.StonesCounted++;
                m.RawBagBonus += bag;
                if (collector) m.CollectorCount++;
            }
            return m;
        }

        /// <summary>Вклад одного камня: бонус шанса мешочков (≥ 0) и наличие Коллекционера.</summary>
        public static void ReadStone(ItemValue mod, StoneRoll roll, out double bagBonus, out bool collector)
        {
            bagBonus = 0.0;
            collector = false;

            // прямые ключи metadata
            double meta;
            bool hasMeta = TryNumber(ItemMeta.Get(mod, KeyBagDropBonus), out meta);
            if (hasMeta) bagBonus = meta > 0.0 ? meta : 0.0;

            double coll;
            if (TryNumber(ItemMeta.Get(mod, KeyStoneCollector), out coll) && coll != 0.0) collector = true;

            // запасной путь: баффы в ps_buffs
            if (roll != null && roll.Buffs != null)
            {
                double fromBuffs = 0.0;
                for (int i = 0; i < roll.Buffs.Count; i++)
                {
                    BuffDef def = roll.Buffs[i].Def;
                    if (def == null) continue;
                    if (Array.IndexOf(BagBonusEffectKeys, def.EffectKey) >= 0)
                        fromBuffs += Math.Abs(roll.Buffs[i].Value);
                    else if (def.EffectKey == CollectorEffectKey)
                        collector = true;
                }
                if (!hasMeta) bagBonus = fromBuffs;
            }
        }

        private static bool TryNumber(object o, out double value)
        {
            value = 0.0;
            if (o == null) return false;
            try
            {
                if (o is bool) { value = (bool)o ? 1.0 : 0.0; return true; }
                string s = o as string;
                if (s != null)
                {
                    if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase)) { value = 1.0; return true; }
                    if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase)) { value = 0.0; return true; }
                    if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
                }
                else value = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                if (double.IsNaN(value) || double.IsInfinity(value)) { value = 0.0; return false; }
                return true;
            }
            catch (Exception) { value = 0.0; return false; }
        }

        // ---------------- для окна / команды stoneluck ----------------

        /// <summary>
        /// Строки для вывода в stoneluck (подключает интегратор): шанс мешочков и Коллекционеры игрока.
        /// baseChancePercent — показываемый базовый шанс мешочка (реальный у каждого зомби свой, поле lootDropProb; 5 — пример из ТЗ).
        /// </summary>
        public static List<string> DescribeLines(object player, double baseChancePercent)
        {
            return DescribeLines(Read(player), baseChancePercent);
        }

        public static List<string> DescribeLines(PouchModifiers m, double baseChancePercent)
        {
            List<string> lines = new List<string>();
            double eff = m.EffectiveBagBonus;
            double fin = PouchMath.FinalChance(baseChancePercent, eff, 100.0);
            lines.Add("Шанс выпадения мешочков: сумма +" + F(m.RawBagBonus) + "%, эффективно +" + F(eff) +
                      "% (×" + F(m.BagMultiplier) + "); при базовом " + F(baseChancePercent) + "% итог " + F(fin) + "%");

            CollectorOdds o = PouchMath.ZombieOdds(m.CollectorCount);
            lines.Add("Коллекционеры камней: " + m.CollectorCount +
                      "; мешочек зомби: +1 камень " + F(o.PlusOne) + "%, +2 камня " + F(o.PlusTwo) + "%, без бонуса " + F(o.None) +
                      "%; мешочек с камнями: " + PouchMath.CraftMin + "–" + PouchMath.CraftMax(m.CollectorCount));
            return lines;
        }

        private static string F(double v) { return Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture); }
    }
}
