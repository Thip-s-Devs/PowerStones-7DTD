using System;
using System.Collections.Generic;
using System.Text;
using PowerStones.Generation;

namespace PowerStones
{
    /// <summary>
    /// Каналы статов, которые применяются через XML-бафф (Config/buffs.xml).
    /// Значение канала = сумма модулей бафов по всем надетым камням, целое в единицах Raw
    /// (проценты — п.п., реген — десятые HP/с). Знак эффекта (бонус/снижение) зашит в XML канала.
    /// ВАЖНО: список и порядок должны совпадать с Tools/gen_buffs.py.
    /// </summary>
    public static class StatChannels
    {
        public const int Bits = 8;                 // 8 бит: значение канала 0..255
        public const string CVarPrefix = "$ps_";   // $ps_<канал>_<бит>
        public const string StatsBuff = "buffPowerStoneStats";
        public const string NewLifeCooldownBuff = "buffPowerStoneNewLifeCD";

        public static readonly string[] All =
        {
            "resource_yield", "block_damage", "head_damage", "food_drain", "water_drain",
            "stamina_drain", "tool_wear", "reload_speed", "melee_damage", "ranged_damage",
            "damage", "move_speed", "run_speed", "max_health", "damage_taken",
            "experience", "trade", "health_regen", "loot_stage"
        };

        public static string CVar(string channel, int bit) { return CVarPrefix + channel + "_" + (1 << bit); }

        /// <summary>Потолок суммарного значения канала (защита от абсурда при 5–6 камнях сразу).</summary>
        public static int Cap(string channel)
        {
            switch (channel)
            {
                case "food_drain": case "water_drain": case "stamina_drain": case "tool_wear": return 90;
                case "damage_taken": return 75;
                default: return 255;
            }
        }
    }

    /// <summary>Сумма эффектов всех надетых камней.</summary>
    public sealed class StoneTotals
    {
        public static readonly StoneTotals Empty = new StoneTotals();

        public readonly Dictionary<string, int> Channel = new Dictionary<string, int>();
        public int AmmoSave;        // % шанса, 0..90
        public int Dodge;           // % шанса, 0..75
        public int Crit;            // % шанса, 0..100
        public bool ExtraSkillPoint;
        public bool NewLife;
        public bool Collector;
        /// <summary>ИНТЕГРАЦИЯ модуль 2: суммарный «Шанс выпадения мешочков» в % по надетым камням (ps_bag_drop_bonus). Не ограничен здесь.</summary>
        public int BagDropBonus;
        /// <summary>Сумма баффов «Удача» (stone_luck), %: прибавляется к бонусу удачи рядом с зельем (см. StoneLuck.Effective). Предела нет, итоговая удача ограничена 1100.</summary>
        public int LuckBonus;
        /// <summary>ИНТЕГРАЦИЯ модуль 3: максимальный уровень Вампиризма среди надетых камней, 0 = нет (ps_vampirism_level).</summary>
        public int VampirismLevel;
        public int StoneCount;

        public int Get(string channel)
        {
            int v; return Channel.TryGetValue(channel, out v) ? v : 0;
        }

        public bool Any
        {
            get { return StoneCount > 0; }
        }

        public static StoneTotals From(IList<StoneRoll> rolls)
        {
            StoneTotals t = new StoneTotals();
            for (int i = 0; i < rolls.Count; i++)
            {
                t.StoneCount++;
                IList<StoneBuff> buffs = rolls[i].Buffs;
                for (int b = 0; b < buffs.Count; b++) t.Add(buffs[b]);
            }
            t.Clamp();
            return t;
        }

        private void AddCh(string ch, int mag)
        {
            int v; Channel.TryGetValue(ch, out v); Channel[ch] = v + mag;
        }

        private void Add(StoneBuff b)
        {
            BuffDef def = b.Def;
            if (def == null) return;
            int mag = Math.Abs(b.Raw);
            switch (def.EffectKey)
            {
                case "tool_durability_drain": AddCh("tool_wear", mag); break;
                case "trade_efficiency": AddCh("trade", mag); break;
                case "food_water_drain": AddCh("food_drain", mag); AddCh("water_drain", mag); break;
                case "ammo_save_chance": AmmoSave += mag; break;
                case "dodge_chance": Dodge += mag; break;
                case "crit_chance": Crit += mag; break;
                case "extra_skill_point": ExtraSkillPoint = true; break;
                case "new_life": NewLife = true; break;
                case "stone_collector": Collector = true; break;
                case "bag_drop_bonus": BagDropBonus += mag; break;
                case "stone_luck": LuckBonus += mag; break;
                case "vampirism": VampirismLevel = Math.Max(VampirismLevel, mag); break;
                default:
                    if (Array.IndexOf(StatChannels.All, def.EffectKey) >= 0) AddCh(def.EffectKey, mag);
                    else PsLog.WarnOnce("fx.unknown." + def.EffectKey, "нет канала для эффекта " + def.EffectKey);
                    break;
            }
        }

        private void Clamp()
        {
            List<string> keys = new List<string>(Channel.Keys);
            foreach (string k in keys) Channel[k] = Math.Min(Channel[k], StatChannels.Cap(k));
            AmmoSave = Math.Min(AmmoSave, 90);
            Dodge = Math.Min(Dodge, 75);
            Crit = Math.Min(Crit, 100);
        }

        public bool SameAs(StoneTotals o)
        {
            if (o == null || StoneCount != o.StoneCount || AmmoSave != o.AmmoSave || Dodge != o.Dodge || Crit != o.Crit ||
                ExtraSkillPoint != o.ExtraSkillPoint || NewLife != o.NewLife || Collector != o.Collector ||
                BagDropBonus != o.BagDropBonus || LuckBonus != o.LuckBonus || VampirismLevel != o.VampirismLevel) return false;
            foreach (string ch in StatChannels.All) if (Get(ch) != o.Get(ch)) return false;
            return true;
        }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("камней=").Append(StoneCount);
            foreach (string ch in StatChannels.All) { int v = Get(ch); if (v != 0) sb.Append(' ').Append(ch).Append('=').Append(v); }
            if (AmmoSave > 0) sb.Append(" ammoSave=").Append(AmmoSave).Append('%');
            if (Dodge > 0) sb.Append(" dodge=").Append(Dodge).Append('%');
            if (Crit > 0) sb.Append(" crit=").Append(Crit).Append('%');
            if (ExtraSkillPoint) sb.Append(" +SP");
            if (NewLife) sb.Append(" NewLife");
            if (Collector) sb.Append(" Collector");
            if (BagDropBonus > 0) sb.Append(" bagDrop=").Append(BagDropBonus).Append('%');
            if (LuckBonus > 0) sb.Append(" luck=+").Append(LuckBonus).Append('%');
            if (VampirismLevel > 0) sb.Append(" vampirism=").Append(VampirismLevel);
            return sb.ToString();
        }
    }
}
