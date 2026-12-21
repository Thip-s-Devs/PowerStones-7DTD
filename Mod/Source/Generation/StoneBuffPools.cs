using System.Collections.Generic;

namespace PowerStones.Generation
{
    /// <summary>
    /// Пулы бафов (ТЗ §5–9). Диапазоны — из ТЗ. Для снижений Sign = −1, модуль диапазона = «сила».
    /// Распределение по категориям редкости в ТЗ не задано (§15.3) — [ASSUMED], см. комментарии.
    /// </summary>
    public static class StoneBuffPools
    {
        private static readonly List<BuffDef> _small = new List<BuffDef>();
        private static readonly List<BuffDef> _medium = new List<BuffDef>();
        private static readonly List<BuffDef> _large = new List<BuffDef>();
        private static readonly Dictionary<string, BuffDef> _byId = new Dictionary<string, BuffDef>();

        private const BuffCategory O = BuffCategory.Ordinary;
        private const BuffCategory R = BuffCategory.Rare;
        private const BuffCategory V = BuffCategory.VeryRare;

        static StoneBuffPools()
        {
            // ---------------- ТЗ §5  Маленький (10), все — целые п.п. ----------------
            // [ASSUMED] категории: 5 обычных / 3 редких / 2 очень редких
            S("small_resource_yield",        "resource_yield",        V, +1,  5, 10); // №1
            S("small_block_damage",          "block_damage",          O, +1,  5, 10); // №2
            S("small_head_damage",           "head_damage",           R, +1,  5, 10); // №3
            S("small_food_drain",            "food_drain",            O, -1,  5, 10); // №4
            S("small_water_drain",           "water_drain",           O, -1,  5, 10); // №5
            S("small_stamina_drain",         "stamina_drain",         O, -1,  5, 10); // №6
            S("small_tool_durability_drain", "tool_durability_drain", R, -1,  5, 10); // №7
            S("small_reload_speed",          "reload_speed",          V, +1,  5, 10); // №8
            S("small_melee_damage",          "melee_damage",          O, +1,  5, 10); // №9
            S("small_ranged_damage",         "ranged_damage",         R, +1,  5, 10); // №10
            S("small_bag_drop_bonus",        "bag_drop_bonus",        O, +1,  3,  8); // №11 Шанс выпадения мешочков (ps_bag_drop_bonus)
            S("small_luck",                  "stone_luck",            R, +1,  3,  7); // №12 Удача: +% к удаче камней (Stoneluck); редкость «средне-высокая» = Rare

            // ---------------- ТЗ §6  Средний (11) ----------------
            // [ASSUMED] категории: 5 обычных / 4 редких / 2 очень редких
            M("medium_damage",               "damage",                O, +1, 10, 20); // №1
            M("medium_move_speed",           "move_speed",            O, +1, 10, 15); // №2
            M("medium_max_health",           "max_health",            R, +1, 10, 20); // №3
            M("medium_damage_taken",         "damage_taken",          R, -1,  5, 15); // №4
            M("medium_stamina_drain",        "stamina_drain",         O, -1, 10, 15); // №5
            M("medium_block_damage",         "block_damage",          O, +1, 10, 20); // №6
            M("medium_resource_yield",       "resource_yield",        O, +1, 10, 25); // №7
            M("medium_head_damage",          "head_damage",           R, +1, 15, 30); // №8
            M("medium_experience",           "experience",            V, +1,  5, 10); // №9
            M("medium_trade_efficiency",     "trade_efficiency",      R, +1,  5, 10); // №10
            // №11 Реген 0.2–1.0 HP/сек, шаг 0.1 (ТЗ §6.1/§15.6: шаг не утверждён, принят из ТЗ §16.1)
            Add(new BuffDef("medium_health_regen", "health_regen", StoneSize.Medium, V,
                            BuffKind.HpPerSecond, +1, 2, 10, 1, 10));
            M("medium_bag_drop_bonus",       "bag_drop_bonus",        O, +1,  8, 15); // №12 Шанс выпадения мешочков (ps_bag_drop_bonus)
            M("medium_luck",                 "stone_luck",            R, +1,  8, 15); // №14 Удача
            // №13 Вампиризм (уникальное): уровень 1 — от 1★, уровень 2 — от 4★ (см. StoneConfig.VampirismLevels)
            Add(new BuffDef("medium_vampirism", "vampirism", StoneSize.Medium, V, BuffKind.Level, +1, 1, 3, 1, 1, StoneConfig.VampirismMinStars(StoneSize.Medium)));

            // ---------------- ТЗ §7  Большой — основные (7) = Ordinary [ASSUMED] ----------------
            L("large_max_health",        "max_health",        O, +1, 20, 40); // №1
            L("large_run_speed",         "run_speed",         O, +1, 15, 30); // №2
            L("large_food_water_drain",  "food_water_drain",  O, -1, 10, 30); // №3
            L("large_head_damage",       "head_damage",       O, +1, 30, 60); // №4
            L("large_trade_efficiency",  "trade_efficiency",  O, +1, 10, 30); // №5
            L("large_loot_stage",        "loot_stage",        O, +1, 10, 20); // №6
            L("large_experience",        "experience",        O, +1, 10, 30); // №7
            L("large_bag_drop_bonus",    "bag_drop_bonus",    O, +1, 20, 30); // №8 Шанс выпадения мешочков (ps_bag_drop_bonus)
            L("large_luck",              "stone_luck",        R, +1, 15, 30); // Удача (Rare: «средне-высокая» редкость, не единичный и не обычный)

            // ---------------- ТЗ §8  Большой — вероятностные (3) = Rare [ASSUMED] ----------------
            L("large_ammo_save_chance",  "ammo_save_chance",  R, +1,  5, 20); // №1 (8.1)
            L("large_dodge_chance",      "dodge_chance",      R, +1,  5, 15); // №2 (8.2)
            L("large_crit_chance",       "crit_chance",       R, +1, 10, 20); // №3 (8.3)

            // ---------------- ТЗ §9  Большой — единичные (3) = VeryRare [ASSUMED] ----------------
            F("large_extra_skill_point", "extra_skill_point"); // 9.1
            F("large_new_life",          "new_life");          // 9.2
            F("large_stone_collector",   "stone_collector");   // 9.3 (ps_stone_collector)
            // Вампиризм (ps_vampirism_level): уровень 3 — большой камень от 2★
            Add(new BuffDef("large_vampirism", "vampirism", StoneSize.Large, V, BuffKind.Level, +1, 1, 3, 1, 1, StoneConfig.VampirismMinStars(StoneSize.Large)));
        }

        private static void S(string id, string fx, BuffCategory c, int sign, int min, int max)
        { Add(new BuffDef(id, fx, StoneSize.Small, c, BuffKind.Percent, sign, min, max, 1, 1)); }

        private static void M(string id, string fx, BuffCategory c, int sign, int min, int max)
        { Add(new BuffDef(id, fx, StoneSize.Medium, c, BuffKind.Percent, sign, min, max, 1, 1)); }

        private static void L(string id, string fx, BuffCategory c, int sign, int min, int max)
        { Add(new BuffDef(id, fx, StoneSize.Large, c, BuffKind.Percent, sign, min, max, 1, 1)); }

        // Единичный: диапазона нет, Raw всегда 1.
        private static void F(string id, string fx)
        { Add(new BuffDef(id, fx, StoneSize.Large, V, BuffKind.Fixed, +1, 1, 1, 1, 1)); }

        private static void Add(BuffDef d)
        {
            switch (d.Pool)
            {
                case StoneSize.Small:  _small.Add(d);  break;
                case StoneSize.Medium: _medium.Add(d); break;
                default:               _large.Add(d);  break;
            }
            _byId.Add(d.Id, d);
        }

        public static IList<BuffDef> ForSize(StoneSize size)
        {
            switch (size)
            {
                case StoneSize.Small:  return _small.AsReadOnly();
                case StoneSize.Medium: return _medium.AsReadOnly();
                default:               return _large.AsReadOnly();
            }
        }

        public static bool TryGet(string id, out BuffDef def)
        {
            if (id == null) { def = null; return false; }
            return _byId.TryGetValue(id, out def);
        }

        public static ICollection<BuffDef> All { get { return _byId.Values; } }
    }
}
