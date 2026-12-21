// Stoneluck в рантайме: уровень → базовая удача, зелье → эффективная, счётчик Soft Pity в сохранении игрока.
// Всё считается по запросу и на тике 2 Гц (уже существующий Runtime.Tick); отдельных циклов по игрокам нет.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PowerStones.Generation;

namespace PowerStones
{
    public struct LuckSnapshot
    {
        public string PlayerName;
        public int Level, BaseLuck, Effective;
        public int StoneBonus;      // сумма баффов камней «Удача», %
        public bool Potion;
    }

    public static class LuckService
    {
        /// <summary>CVar счётчика Soft Pity. «$» — как у остальных CVar мода (хранится в сохранении игрока).</summary>
        public const string PityCVar = "$ps_pity_streak";

        private static int lastLevel = -1;
        private static bool lastPotion;
        private static int lastStoneBonus = -1;
        private static int lastPityActiveLogged = -1;

        // Кэш строк интерфейса: пересчитывается на тике, а не каждый кадр.
        public static string UiLuckLine = "";
        public static string UiPotionLine = "";
        // Раздельные название/значение для строк таблицы статистики персонажа (player_stats_entry: textcontent / valuecontent).
        public static string UiLuckTitle = "", UiLuckValue = "", UiPotionTitle = "", UiPotionValue = "";

        public static void Init()
        {
            // Точка интеграции модуля 2: строка про мешочки и Коллекционера в выводе stoneluck
            LuckCommandExtras.Lines.Add(pl =>
            {
                PouchModifiers m = PouchBonuses.Read(pl);
                return "POUCH: бонус мешочков +" + LuckFmt.P(m.RawBagBonus / 100.0) + "% (эффективно +" + LuckFmt.P(m.EffectiveBagBonus / 100.0) + "%) | Коллекционеров: " + m.CollectorCount;
            });
            LuckCommandExtras.Lines.Add(pl => "UI: строка «Удача» в окне персонажа " + (LuckUi.firstRequestLogged
                ? "подключена (окно запросило {psstoneluck})"
                : "НЕ подтверждена: окно ещё не запрашивало {psstoneluck} (откройте окно персонажа; если не меняется — в windows.xml нет строки, см. отчёт)"));
            PsLog.Info("Stoneluck: инициализация. BaseStoneluck=Min(Level×" + StoneLuck.LevelMultiplier + ", " + StoneLuck.MaxBase +
                       "), зелье +" + (int)(StoneLuck.PotionBonus * 100) + "% до " + StoneLuck.MaxEffective + ", Soft Pity: порог " + SoftPityConfig.Threshold +
                       ", шаг " + SoftPityConfig.StepPerFailure + ", макс. ×" + SoftPityConfig.MaxMultiplier);
        }

        public static void Reset() { lastLevel = -1; lastPotion = false; lastStoneBonus = -1; lastPityActiveLogged = -1; UiLuckLine = ""; UiPotionLine = ""; UiLuckTitle = ""; UiLuckValue = ""; UiPotionTitle = ""; UiPotionValue = ""; }

        public static int LevelOf(object player)
        {
            object prog = Refl.Get(player, "Progression");
            int level = Refl.ToInt(Refl.Get(prog, "Level"), 0);
            return Math.Max(0, level);
        }

        public static bool PotionActive(object player)
        {
            object buffs = Refl.Get(player, "Buffs");
            return buffs != null && Refl.CallBool(buffs, "HasBuff", StoneLuck.PotionBuff);
        }

        /// <summary>Базовая удача берётся из уровня; отдельного хранимого значения нет (старые сохранения считаются сами).</summary>
        public static LuckSnapshot Read(object player)
        {
            LuckSnapshot s = new LuckSnapshot();
            s.PlayerName = Convert.ToString(Refl.GetFirst(player, "EntityName", "entityName", "PlayerDisplayName") ?? ("entity#" + G.EntityId(player)));
            s.Level = LevelOf(player);
            s.BaseLuck = StoneLuck.BaseFromLevel(s.Level);
            s.Potion = PotionActive(player);
            s.StoneBonus = StoneLuckBonusOf(player);
            s.Effective = StoneLuck.Effective(s.BaseLuck, s.Potion, s.StoneBonus);
            return s;
        }

        /// <summary>Сумма баффов «Удача» на надетых камнях. Локальный игрок — из кэша Runtime.Local (обновляется при смене экипировки), остальные — по сканированию.</summary>
        public static int StoneLuckBonusOf(object player)
        {
            try { StoneTotals t = Hooks.TotalsFor(player); return t == null ? 0 : Math.Max(0, t.LuckBonus); }
            catch (Exception e) { PsLog.WarnOnce("luck.stonebonus", "не удалось прочитать бафф «Удача» камней: " + e.Message); return 0; }
        }

        public static PityStore PityOf(object player) { return new PlayerPityStore(player); }

        /// <summary>Тик 2 Гц: лог смены уровня/зелья, обновление строк интерфейса.</summary>
        public static void Tick(object p)
        {
            LuckSnapshot s = Read(p);
            if (s.Level != lastLevel)
            {
                if (lastLevel >= 0) PsLog.Info("Stoneluck: уровень " + lastLevel + " → " + s.Level + ", базовая удача " + StoneLuck.BaseFromLevel(lastLevel) + " → " + s.BaseLuck);
                else PsLog.Info("Stoneluck: уровень " + s.Level + ", базовая удача " + s.BaseLuck);
                lastLevel = s.Level;
            }
            if (s.Potion != lastPotion)
            {
                PsLog.Info(s.Potion ? "Зелье удачи: активно, эффективная удача " + s.Effective : "Зелье удачи: действие закончилось");
                lastPotion = s.Potion;
            }
            if (s.StoneBonus != lastStoneBonus)
            {
                if (lastStoneBonus >= 0 || s.StoneBonus > 0)
                    PsLog.Info("Stoneluck: баффы камней «Удача» +" + s.StoneBonus + "%, базовая удача " + s.BaseLuck + ", эффективная " + s.Effective);
                lastStoneBonus = s.StoneBonus;
            }
            // В окне персонажа одна строка «Удача» = ЭФФЕКТИВНАЯ удача (с зельем и баффами камней), как «Поиск добычи» — меняется вместе с баффами.
            string title = Localization.Get("powerStoneLuckLabel"), value = s.Effective.ToString();
            UiLuckLine = title + ": " + value;
            UiPotionLine = "";
            UiLuckTitle = title;
            UiLuckValue = value;
            UiPotionTitle = "";      // второй строки больше нет; привязки остаются пустыми для совместимости со старым windows.xml
            UiPotionValue = "";
        }
    }

    /// <summary>
    /// Счётчик неудач игрока: CVar в сохранении (переживает выход, переподключение; старые сейвы дают 0).
    /// Смерть: если CVar был обнулён игрой без нашего сброса, значение восстанавливается из теневой копии сессии.
    /// </summary>
    public sealed class PlayerPityStore : PityStore
    {
        private static readonly Dictionary<int, int> shadow = new Dictionary<int, int>();
        private readonly object player;
        private readonly int id;

        public PlayerPityStore(object player) { this.player = player; id = G.EntityId(player); }

        public override int Streak
        {
            get
            {
                try
                {
                    int v = (int)Math.Round(Runtime.GetCVar(player, LuckService.PityCVar));
                    int sh;
                    if (shadow.TryGetValue(id, out sh) && v < sh)
                    {
                        PsLog.Warn("Soft Pity: счётчик в сохранении (" + v + ") меньше ожидаемого (" + sh + "), восстановлен");
                        Runtime.SetCVar(player, LuckService.PityCVar, sh);
                        v = sh;
                    }
                    return Math.Max(0, Math.Min(SoftPityConfig.MaxStreak, v));
                }
                catch (Exception e) { PsLog.WarnOnce("pity.read", "Soft Pity: не удалось прочитать счётчик, считаю 0: " + e.Message); return 0; }
            }
            set
            {
                int v = Math.Max(0, Math.Min(SoftPityConfig.MaxStreak, value));
                shadow[id] = v;
                try
                {
                    if (!Runtime.SetCVar(player, LuckService.PityCVar, v))
                        PsLog.WarnOnce("pity.write", "Soft Pity: не удалось записать счётчик в CVar игрока");
                }
                catch (Exception e) { PsLog.WarnOnce("pity.write2", "Soft Pity: ошибка записи счётчика: " + e.Message); }
            }
        }
    }

    /// <summary>Обычный лог и debug-лог генерации.</summary>
    public static class LuckLog
    {
        public static void AfterGenerate(StoneRoll roll, GenerationContext ctx)
        {
            GenerationTrace t = roll == null ? null : roll.Trace;
            if (t == null) return;
            try
            {
                if (t.PityApplied)
                    PsLog.Info("Soft Pity: сработал (неудач подряд " + t.PityBefore + ", множитель ×" + t.PityMultiplier.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")");
                if (t.PityReset && t.PityWasActive)
                    PsLog.Info("Soft Pity: хорошая находка (" + StoneText.DisplayName(roll) + "), счётчик " + t.PityBefore + " → 0");
                else if (t.PityEnabled && !t.PityWasActive && t.PityAfter == SoftPityConfig.Threshold)
                    PsLog.Info("Soft Pity: достигнут порог " + SoftPityConfig.Threshold + " неудач, усиление начнётся со следующего камня");
                if (PsLog.Debug) PsLog.DebugBlock("Generate", t.ToLog());
            }
            catch (Exception e) { PsLog.WarnOnce("luck.log", e.Message); }
        }
    }

    /// <summary>
    /// Строка «Удача» (эффективная удача) в окне персонажа. Данные: привязки {psstoneluck} и {psstonelucktip}; кэшируются на тике.
    /// Сбой патча не влияет на генерацию. Привязка к конкретному окну требует XML (см. INTEGRATION_REPORT).
    /// </summary>
    public static class LuckUi
    {
        public const string BindLuck = "psstoneluck";
        public const string BindPotion = "psstonepotion";
        public const string BindLuckTitle = "psstonelucktitle", BindLuckValue = "psstoneluckvalue";
        public const string BindPotionTitle = "psstonepotiontitle", BindPotionValue = "psstonepotionvalue";
        /// <summary>Было ли хоть раз запрошено {psstoneluck}/{psstonepotion}: доказательство, что XML-строка реально подключена (см. команду stoneluck).</summary>
        public static bool firstRequestLogged;
        private static readonly string[] TypePrefixes = { "XUiC_Character", "XUiC_PlayerStat", "XUiC_Stats" };

        public static bool Install(Harmony h)
        {
            try
            {
                int count = 0;
                foreach (Type t in typeof(ItemValue).Assembly.GetTypes())
                {
                    bool match = false;
                    foreach (string pre in TypePrefixes) if (t.Name.StartsWith(pre)) { match = true; break; }
                    if (!match) continue;
                    foreach (MethodInfo m in t.GetMethods(Refl.Any | BindingFlags.DeclaredOnly))
                    {
                        if ((m.Name != "GetBindingValueInternal" && m.Name != "GetBindingValue") || m.ReturnType != typeof(bool)) continue;
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length < 2 || !ps[0].ParameterType.IsByRef || ps[0].ParameterType.GetElementType() != typeof(string) || ps[1].ParameterType != typeof(string)) continue;
                        if (Hooks.Patch(m, typeof(LuckUi), null, "BindingPostfix")) { count++; PsLog.Info("UI-патч (удача камней): " + t.Name + "." + m.Name); }
                    }
                }
                // Базовый XUiController: привязка резолвится у ближайшего контроллера элемента, поэтому строка работает в любом окне,
                // даже если контроллер окна не попал под префиксы выше. Нет такого метода — остаются патчи по префиксам.
                foreach (MethodInfo m in Hooks.Declared("XUiController", "GetBindingValueInternal", "GetBindingValue"))
                {
                    ParameterInfo[] ps = m.GetParameters();
                    if (m.ReturnType != typeof(bool) || ps.Length < 2 || !ps[0].ParameterType.IsByRef || ps[1].ParameterType != typeof(string)) continue;
                    if (Hooks.Patch(m, typeof(LuckUi), null, "BindingPostfix")) { count++; PsLog.Info("UI-патч (удача камней): XUiController." + m.Name); }
                }
                return count > 0;
            }
            catch (Exception e) { PsLog.Error("LuckUi.Install: " + e.Message); return false; }
        }

        public static bool IsOurBinding(string n)
        {
            string ignored;
            return n != null && (TryOurValue(n, out ignored) || string.Equals(n, BindLuck, StringComparison.OrdinalIgnoreCase) || string.Equals(n, BindPotion, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Привязки строк таблицы статистики: «Удача | эффективная удача». Привязки зелья оставлены пустыми для старого windows.xml.</summary>
        public static bool TryOurValue(string n, out string value)
        {
            value = null;
            if (n == null) return false;
            if (string.Equals(n, BindLuckTitle, StringComparison.OrdinalIgnoreCase)) value = LuckService.UiLuckTitle;
            else if (string.Equals(n, BindLuckValue, StringComparison.OrdinalIgnoreCase)) value = LuckService.UiLuckValue;
            else if (string.Equals(n, BindPotionTitle, StringComparison.OrdinalIgnoreCase)) value = LuckService.UiPotionTitle;
            else if (string.Equals(n, BindPotionValue, StringComparison.OrdinalIgnoreCase)) value = LuckService.UiPotionValue;
            return value != null;
        }

        private static readonly System.Collections.Generic.HashSet<string> seenBindings = new System.Collections.Generic.HashSet<string>();
        private static readonly System.Text.RegularExpressions.Regex StatBindingRx =
            new System.Text.RegularExpressions.Regex("level|exp|xp|distance|travel|kill|death|score|life|stat", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static void BindingPostfix(ref string __0, string __1, ref bool __result)
        {
            try
            {
                // Диагностика для подключения строки в окно персонажа (только при stonedebug on): какие привязки про уровень/опыт/путь
                // запрашивает игра и какие значения отдаёт. По этим именам находится ванильная строка «опыт до следующего уровня».
                if (PsLog.Debug && __1 != null && __1.Length < 60)
                {
                    lock (seenBindings)
                        if (seenBindings.Count < 600 && seenBindings.Add(__1) && StatBindingRx.IsMatch(__1))
                            PsLog.Info("UI-привязка (диагностика): {" + __1 + "} = '" + (__0 ?? "") + "'");
                }
                if (__1 == null || __1.Length < 11 || __1[0] != 'p' || __1[1] != 's') return;
                if (!firstRequestLogged && IsOurBinding(__1))
                { firstRequestLogged = true; PsLog.Info("UI: окно запросило привязку {" + __1 + "} — строка «Удача» подключена к интерфейсу"); }
                string mine;
                if (TryOurValue(__1, out mine)) { __0 = mine; __result = true; return; }
                if (string.Equals(__1, BindLuck, StringComparison.OrdinalIgnoreCase)) { __0 = LuckService.UiLuckLine; __result = true; }
                else if (string.Equals(__1, BindPotion, StringComparison.OrdinalIgnoreCase)) { __0 = LuckService.UiPotionLine; __result = true; }
            }
            catch (Exception) { /* UI-хук не должен ломать ни UI, ни генерацию */ }
        }
    }
}
