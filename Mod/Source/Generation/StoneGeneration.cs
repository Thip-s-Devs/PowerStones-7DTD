using System;
using System.Collections.Generic;
using System.Text;

namespace PowerStones.Generation
{
    /// <summary>Откуда пришёл запрос генерации (попадает в лог).</summary>
    public static class GenSource
    {
        public const string UnknownStoneStudy = "UnknownStoneStudy";
        public const string LootContainer = "LootContainer";
        public const string ConsoleGive = "ConsoleGive";
        public const string Simulation = "Simulation";
        public const string Legacy = "Legacy";
    }

    /// <summary>
    /// Всё, что нужно генератору: удача, хранилище Soft Pity (Коллекционер сюда НЕ входит). ТОЧКА ИНТЕГРАЦИИ: модули 2/3 получают
    /// контекст через <see cref="GenerationContext.ForPlayer"/> и не считают вероятности сами.
    /// </summary>
    public sealed class GenerationContext
    {
        public string Source = GenSource.Legacy;
        public string PlayerName = "-";
        public int PlayerLevel;
        public int BaseLuck = StoneLuck.LegacyLuck;
        public bool PotionActive;
        public int EffectiveLuck = StoneLuck.LegacyLuck;
        /// <summary>null = Soft Pity выключен. Для настоящего игрока — его хранилище, для тестов — независимая память.</summary>
        public PityStore Pity;

        /// <summary>Поведение версии 0.4.1: Luck 100, без Soft Pity.</summary>
        public static GenerationContext Legacy()
        {
            return new GenerationContext();
        }

        /// <summary>Контекст для симуляции: заданная удача, свой счётчик Pity (или без него).</summary>
        public static GenerationContext Simulated(int luck, bool pity)
        {
            return new GenerationContext
            {
                Source = GenSource.Simulation, PlayerName = "(simulation)",
                BaseLuck = StoneLuck.Clamp(luck, StoneLuck.MaxEffective), EffectiveLuck = StoneLuck.Clamp(luck),
                Pity = pity ? new MemoryPityStore() : null
            };
        }

        /// <summary>Контекст настоящего игрока (уровень, зелье, счётчик Pity). Ошибка чтения → безопасный Luck по уровню/100.</summary>
        public static GenerationContext ForPlayer(object player, string source, bool commitPity = true)
        {
            GenerationContext c = new GenerationContext { Source = source };
            try
            {
                LuckSnapshot s = LuckService.Read(player);
                c.PlayerName = s.PlayerName; c.PlayerLevel = s.Level; c.BaseLuck = s.BaseLuck;
                c.PotionActive = s.Potion; c.EffectiveLuck = s.Effective;
                c.Pity = commitPity ? LuckService.PityOf(player) : new MemoryPityStore { Streak = LuckService.PityOf(player).Streak };
            }
            catch (Exception e)
            {
                PsLog.Error("Stoneluck: не удалось получить данные игрока, используется Luck " + StoneLuck.LegacyLuck + ": " + e.Message);
            }
            return c;
        }
    }

    /// <summary>Что произошло при генерации (для debug-лога и симулятора).</summary>
    public sealed class GenerationTrace
    {
        public string Source, PlayerName;
        public int PlayerLevel, BaseLuck, EffectiveLuck, PityBefore, PityAfter;
        public bool PotionActive, PityEnabled, PityApplied, PityWasActive, GoodResult, PityReset, Forced;
        public double PityMultiplier = 1.0;
        public StoneSize Size; public int Stars;
        public double[] SizeBase, SizeLuck, StarsBase, StarsLuck, StarsFinal, Rarity;
        public double UniqueCoefficient;
        public BuffCategory[] BuffRarity = new BuffCategory[0];
        public string[] Uniques = new string[0];

        static string F(double[] a)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; a != null && i < a.Length; i++) sb.Append(i > 0 ? "/" : "").Append((a[i] * 100).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public string ToLog()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("Player=").Append(PlayerName).Append('\n');
            sb.Append("PlayerLevel=").Append(PlayerLevel).Append("\nBaseLuck=").Append(BaseLuck).Append("\nPotionActive=").Append(PotionActive)
              .Append("\nEffectiveLuck=").Append(EffectiveLuck).Append("\nPityStreak=").Append(PityBefore).Append("\n\n");
            sb.Append("SizeRoll=").Append(Size).Append("\nStarRoll=").Append(Stars).Append("\nBuffRarity=");
            for (int i = 0; i < BuffRarity.Length; i++) sb.Append(i > 0 ? "," : "").Append(BuffRarity[i]);
            sb.Append("\nUniqueProperty=").Append(Uniques.Length == 0 ? "None" : string.Join(",", Uniques)).Append("\n\n");
            sb.Append("PityApplied=").Append(PityApplied).Append("\nGoodResult=").Append(GoodResult).Append("\nPityReset=").Append(PityReset)
              .Append("\nGenerationSource=").Append(Source).Append("\n\n");
            sb.Append("BaseProb size=").Append(F(SizeBase)).Append(" stars=").Append(F(StarsBase)).Append('\n');
            sb.Append("LuckProb size=").Append(F(SizeLuck)).Append(" stars=").Append(F(StarsLuck)).Append(" rarity=").Append(F(Rarity)).Append('\n');
            sb.Append("UniqueCoefficient=").Append(UniqueCoefficient.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))
              .Append(" (общий пул редкости, повторный множитель не применяется)\n");
            sb.Append("PityEnabled=").Append(PityEnabled).Append(" mult=").Append(PityMultiplier.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
              .Append(" starsAfterPity=").Append(F(StarsFinal)).Append(" pity ").Append(PityBefore).Append("->").Append(PityAfter);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Единый контракт metadata для модулей 2 и 3. Источник истины — ps_buffs (id=значение); те же данные дублируются
    /// в отдельные целочисленные ключи, чтобы другие модули не разбирали строку.
    /// </summary>
    public static class StoneIntegration
    {
        public const string KeyBagDropBonus   = "ps_bag_drop_bonus";   // Integer, % (3..8 / 8..15 / 20..30); нет ключа = свойства нет
        public const string KeyStoneCollector = "ps_stone_collector";  // Integer, 1 = свойство есть
        public const string KeyVampirismLevel = "ps_vampirism_level";  // Integer, 1..3; нет ключа = свойства нет

        public const string EffectBagDrop = "bag_drop_bonus";
        public const string EffectCollector = "stone_collector";
        public const string EffectVampirism = "vampirism";

        public static readonly string[] ContractKeys = { KeyBagDropBonus, KeyStoneCollector, KeyVampirismLevel };

        public static int BagDropBonus(StoneRoll roll) { return Sum(roll, EffectBagDrop); }
        public static bool HasCollector(StoneRoll roll) { return Sum(roll, EffectCollector) > 0; }
        public static int VampirismLevel(StoneRoll roll) { return Max(roll, EffectVampirism); }

        private static int Sum(StoneRoll r, string effect)
        {
            int t = 0; if (r == null) return 0;
            foreach (StoneBuff b in r.Buffs) { BuffDef d = b.Def; if (d != null && d.EffectKey == effect) t += Math.Abs(b.Raw); }
            return t;
        }
        private static int Max(StoneRoll r, string effect)
        {
            int t = 0; if (r == null) return 0;
            foreach (StoneBuff b in r.Buffs) { BuffDef d = b.Def; if (d != null && d.EffectKey == effect) t = Math.Max(t, Math.Abs(b.Raw)); }
            return t;
        }

        /// <summary>Читает контрактный ключ напрямую из metadata предмета (-1 нет). Для готового камня без повторного разбора ps_buffs.</summary>
        public static int ReadKey(ItemValue iv, string key) { return ItemMeta.GetInt(iv, key, -1); }

        /// <summary>Пишет контрактные ключи по ролу. Вызывает StoneMetadata.Write.</summary>
        public static void Write(ItemValue iv, StoneRoll roll)
        {
            int bag = BagDropBonus(roll), vamp = VampirismLevel(roll);
            if (bag > 0) ItemMeta.SetInt(iv, KeyBagDropBonus, bag);
            if (HasCollector(roll)) ItemMeta.SetInt(iv, KeyStoneCollector, 1);
            if (vamp > 0) ItemMeta.SetInt(iv, KeyVampirismLevel, vamp);
        }
    }
}
