using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PowerStones.Generation
{
    /// <summary>Тексты для stoneinfo / лога / подсказки (русские названия бафов, формат значения).</summary>
    public static class StoneText
    {
        public const char StarChar = '\u2605'; // ★

        private static readonly Dictionary<string, string> labels = new Dictionary<string, string>
        {
            { "resource_yield",        "Ресурсы при добыче" },
            { "block_damage",          "Урон по блокам" },
            { "head_damage",           "Урон в голову" },
            { "food_drain",            "Расход еды" },
            { "water_drain",           "Расход воды" },
            { "stamina_drain",         "Расход выносливости" },
            { "tool_durability_drain", "Расход прочности инструментов" },
            { "reload_speed",          "Скорость перезарядки" },
            { "melee_damage",          "Урон в ближнем бою" },
            { "ranged_damage",         "Урон в дальнем бою" },
            { "damage",                "Урон" },
            { "move_speed",            "Скорость передвижения" },
            { "max_health",            "Максимальное здоровье" },
            { "damage_taken",          "Получаемый урон" },
            { "experience",            "Опыт" },
            { "trade_efficiency",      "Эффективность обмена" },
            { "health_regen",          "Регенерация здоровья" },
            { "run_speed",             "Скорость бега" },
            { "food_water_drain",      "Расход еды и воды" },
            { "loot_stage",            "Loot Stage" },
            { "ammo_save_chance",      "Шанс не потратить патрон" },
            { "dodge_chance",          "Шанс уклониться от урона" },
            { "crit_chance",           "Шанс крита (×2 урона)" },
            { "extra_skill_point",     "+1 очко навыка за уровень" },
            { "new_life",              "Новая жизнь (35% HP, КД 200 с)" },
            { "stone_collector",       "Коллекционер камней" },
            { "bag_drop_bonus",        "Шанс выпадения мешочков" },
            { "stone_luck",            "Удача" },
            { "vampirism",             "Вампиризм" },
        };

        public static string Label(BuffDef def)
        {
            string l;
            return labels.TryGetValue(def.EffectKey, out l) ? l : def.EffectKey;
        }

        public static string FormatBuff(StoneBuff b)
        {
            BuffDef def = b.Def;
            if (def == null) return b.Id + " (неизвестный)";
            if (def.Kind == BuffKind.Level) return Label(def) + " (ур. " + b.Raw.ToString(CultureInfo.InvariantCulture) + ")";
            if (def.IsSingle) return Label(def) + " (единичный)";
            if (def.Kind == BuffKind.HpPerSecond)
                return Label(def) + " +" + def.ToValue(b.Raw).ToString("0.0", CultureInfo.InvariantCulture) + " HP/с";
            string sign = b.Raw >= 0 ? "+" : "-";
            return Label(def) + " " + sign + Math.Abs(b.Raw).ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>Единственный источник отображаемого названия размера: «Маленький камень» / «Средний камень» / «Большой камень».</summary>
        public static string SizeName(StoneSize size)
        {
            switch (size)
            {
                case StoneSize.Small:  return "Маленький камень";
                case StoneSize.Medium: return "Средний камень";
                default:               return "Большой камень";
            }
        }

        /// <summary>«Маленький камень (★★★)» — название размера + звёзды (инвентарь, экипировка, лог, консоль).</summary>
        public static string DisplayName(StoneSize size, int stars)
        {
            int s = Math.Max(StoneConfig.MinStars, Math.Min(StoneConfig.MaxStars, stars));
            StringBuilder sb = new StringBuilder(SizeName(size));
            sb.Append(" (").Append(StarChar, s).Append(')');
            return sb.ToString();
        }

        public static string DisplayName(StoneRoll roll) { return DisplayName(roll.Size, roll.Stars); }

        // ---- цвета UI (разметка [RRGGBB]текст[-]); в лог и консоль идёт обычный текст без кодов ----
        public const string ColorName  = "FFFFFF";   // название — белое
        public const string ColorStars = "D6B94F";   // звёзды — #D6B94F (утверждённая палитра)
        public const string ColorBuff  = "E8A04C";   // строки бафов — слегка оранжевые

        public static string Color(string rrggbb, string text) { return "[" + rrggbb + "]" + text + "[-]"; }

        /// <summary>Название белым (не цветом категории), звёзды #D6B94F, скобки белым.</summary>
        public static string DisplayNameColored(StoneRoll roll)
        {
            int s = Math.Max(StoneConfig.MinStars, Math.Min(StoneConfig.MaxStars, roll.Stars));
            return Color(ColorName, SizeName(roll.Size) + " (") + Color(ColorStars, new string(StarChar, s)) + Color(ColorName, ")");
        }

        /// <summary>Строки бафов для подсказки: название — цвет категории, значение — белое (одной строкой, без выравнивания).</summary>
        public static string BuffLinesColored(StoneRoll roll, string indent)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < roll.Buffs.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(indent).Append(RowName(roll.Buffs[i])).Append("  ").Append(RowValue(roll.Buffs[i]));
            }
            return sb.ToString();
        }

        // ---------------- карточка описания (справа от иконки) ----------------

        /// <summary>Категория бафа — определяет только цвет НАЗВАНИЯ строки (не редкость и не силу камня).</summary>
        public enum BuffGroup { Combat, Defense, Survival, Gathering, Progress, Utility, Collection }

        public const string ColorCombat     = "E05252";   // боевые
        public const string ColorDefense    = "4389D5";   // защита
        public const string ColorSurvival   = "42A875";   // выживание
        public const string ColorGathering  = "D99A42";   // сбор ресурсов
        public const string ColorProgress   = "B078D8";   // развитие
        public const string ColorUtility    = "42BFC3";   // утилитарные
        public const string ColorCollection = "D6B94F";   // коллекционирование
        public const string ColorValue      = "FFFFFF";   // значение бафа — всегда белое

        public const char StarEmptyChar = '\u2606';      // ☆ (пустая звезда в описании; если в шрифте игры нет глифа — заменить здесь)
        public const string ColorDivider = "202020";    // линия-разделитель: тёмно-чёрно-серая
        public const char DividerChar = '\u2014';        // — (длинное тире есть в любом шрифте; символ линии можно заменить здесь)
        public static int DividerLength = 34;             // сколько символов линии; подбирается командой «stonecard line N» без пересборки
        public const int CardRows = 5;                    // максимум бафов на камне (BuffCountTable)

        /// <summary>Ключ эффекта (BuffDef.EffectKey) → категория. false — ключ не сопоставлен (Harness проверяет полноту).</summary>
        public static bool TryGroupOf(string effectKey, out BuffGroup group)
        {
            switch (effectKey)
            {
                case "damage": case "melee_damage": case "ranged_damage": case "head_damage": case "crit_chance": case "vampirism":
                    group = BuffGroup.Combat; return true;
                case "max_health": case "damage_taken": case "dodge_chance": case "new_life":
                    group = BuffGroup.Defense; return true;
                case "food_drain": case "water_drain": case "food_water_drain": case "stamina_drain": case "health_regen":
                    group = BuffGroup.Survival; return true;
                case "resource_yield": case "block_damage": case "tool_durability_drain":
                    group = BuffGroup.Gathering; return true;
                case "experience": case "extra_skill_point": case "loot_stage":
                    group = BuffGroup.Progress; return true;
                case "reload_speed": case "ammo_save_chance": case "move_speed": case "run_speed": case "trade_efficiency":
                    group = BuffGroup.Utility; return true;
                case "stone_collector": case "bag_drop_bonus": case "stone_luck":
                    group = BuffGroup.Collection; return true;
                default:
                    group = BuffGroup.Utility; return false;
            }
        }

        public static string GroupColor(BuffGroup g)
        {
            switch (g)
            {
                case BuffGroup.Combat:     return ColorCombat;
                case BuffGroup.Defense:    return ColorDefense;
                case BuffGroup.Survival:   return ColorSurvival;
                case BuffGroup.Gathering:  return ColorGathering;
                case BuffGroup.Progress:   return ColorProgress;
                case BuffGroup.Collection: return ColorCollection;
                default:                   return ColorUtility;
            }
        }

        // Короткие названия для карточки (без пояснений в скобках). Остальные берутся из labels — как в stoneinfo.
        private static readonly Dictionary<string, string> uiLabels = new Dictionary<string, string>
        {
            { "melee_damage",          "Урон ближнего боя" },
            { "ranged_damage",         "Урон дальнего боя" },
            { "experience",            "Получаемый опыт" },
            { "crit_chance",           "Шанс критического удара" },
            { "dodge_chance",          "Шанс уклонения" },
            { "tool_durability_drain", "Износ инструментов" },
            { "extra_skill_point",     "Очко навыка за уровень" },
            { "new_life",              "Новая жизнь" },
        };

        public static string UiLabel(BuffDef def)
        {
            string l;
            return uiLabels.TryGetValue(def.EffectKey, out l) ? l : Label(def);
        }

        /// <summary>«+8%», «-10%», «+0.8 HP/с», «+1» (единичные). Само значение бафа не пересчитывается.</summary>
        public static string UiValue(StoneBuff b)
        {
            BuffDef def = b.Def;
            if (def == null) return "";
            if (def.Kind == BuffKind.Level) return "ур. " + b.Raw.ToString(CultureInfo.InvariantCulture);
            if (def.IsSingle) return "+1";
            if (def.Kind == BuffKind.HpPerSecond)
                return "+" + def.ToValue(b.Raw).ToString("0.0", CultureInfo.InvariantCulture) + " HP/с";
            return (b.Raw >= 0 ? "+" : "-") + Math.Abs(b.Raw).ToString(CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>Название бафа в цвете его категории.</summary>
        public static string RowName(StoneBuff b)
        {
            BuffDef def = b.Def;
            if (def == null) return Color(ColorValue, b.Id);
            BuffGroup g; TryGroupOf(def.EffectKey, out g);
            return Color(GroupColor(g), UiLabel(def));
        }

        /// <summary>Значение бафа — всегда белое.</summary>
        public static string RowValue(StoneBuff b)
        {
            return Color(ColorValue, UiValue(b));
        }

        /// <summary>«Маленький камень» / «Средний камень» / «Большой камень» — без «силы», звёзд и подписей.</summary>
        public static string CardTitle(StoneSize size) { return SizeName(size); }

        /// <summary>Только заполненные звёзды: 2 звезды — «★★», без пустых «☆».</summary>
        public static string StarsRow(int stars)
        {
            int s = Math.Max(StoneConfig.MinStars, Math.Min(StoneConfig.MaxStars, stars));
            return new string(StarChar, s);
        }

        /// <summary>Для описания: заполненные ★ и пустые ☆ до пяти, чтобы было видно «сколько из скольки».</summary>
        public static string StarsRowFull(int stars)
        {
            int s = Math.Max(StoneConfig.MinStars, Math.Min(StoneConfig.MaxStars, stars));
            return new string(StarChar, s) + new string(StarEmptyChar, StoneConfig.MaxStars - s);
        }

        public static string StarsRowColored(int stars) { return Color(ColorStars, StarsRow(stars)); }
        public static string StarsRowFullColored(int stars) { return Color(ColorStars, StarsRowFull(stars)); }

        /// <summary>Тёмная линия на всю ширину описания. Строка линии сама даёт отступ сверху и снизу (высота обычной строки текста).</summary>
        public static string DividerLine()
        {
            int n = Math.Max(5, Math.Min(120, DividerLength));
            return Color(ColorDivider, new string(DividerChar, n));
        }

        /// <summary>Подсказка при наведении: звёзды только в названии «Большой камень (★★★★★)», затем строки бафов.</summary>
        public static string TooltipText(StoneRoll roll)
        {
            return Color(ColorName, CardTitle(roll.Size) + " (") + StarsRowColored(roll.Stars) + Color(ColorName, ")") + "\n" + BuffLinesColored(roll, "");
        }

        /// <summary>Описание в окне предмета: название, звёзды с пустыми, тёмная линия, строки бафов.</summary>
        public static string DescriptionText(StoneRoll roll)
        {
            return Color(ColorName, CardTitle(roll.Size)) + "\n" + StarsRowFullColored(roll.Stars) + "\n" + DividerLine() + "\n" + BuffLinesColored(roll, "");
        }

        public const string UnknownName = "Неизвестный камень";
        public const string UnknownDesc = "Положите в рюкзак, чтобы изучить его свойства.";
        public const string UnknownIcon = "powerStoneUnknown";

        /// <summary>Многострочный полный набор бафов (подсказка, stoneinfo).</summary>
        public static string BuffLines(StoneRoll roll, string indent)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < roll.Buffs.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(indent).Append(FormatBuff(roll.Buffs[i]));
            }
            return sb.ToString();
        }
    }
}
