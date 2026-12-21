using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace PowerStones.Generation
{
    /// <summary>
    /// Доступ к metadata экземпляра предмета (ItemValue). ЕДИНСТВЕННОЕ место, где используются
    /// SetMetadata/GetMetadata/HasMetadata. Доступ через рефлексию: референс 3.5 не приводит сигнатур,
    /// а типизированный вызов с неверной сигнатурой не соберётся. Metadata сериализуется самим ItemValue
    /// (сейв, сеть, установка в слот брони), поэтому переживает перезаход.
    /// </summary>
    public static class ItemMeta
    {
        public static void SetInt(ItemValue v, string key, int value) { Set(v, key, value, "Integer"); }
        public static void SetString(ItemValue v, string key, string value) { Set(v, key, value, "String"); }

        private static void Set(ItemValue v, string key, object value, string typeName)
        {
            foreach (MethodInfo m in typeof(ItemValue).GetMethods().Where(x => x.Name == "SetMetadata"))
            {
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length == 3 && ps[0].ParameterType == typeof(string) && ps[2].ParameterType.IsEnum &&
                    Enum.IsDefined(ps[2].ParameterType, typeName))
                {
                    m.Invoke(v, new object[] { key, value, Enum.Parse(ps[2].ParameterType, typeName) });
                    return;
                }
                if (ps.Length == 2 && ps[0].ParameterType == typeof(string) && ps[1].ParameterType.IsInstanceOfType(value))
                {
                    m.Invoke(v, new object[] { key, value });
                    return;
                }
            }
            throw new InvalidOperationException("ItemValue.SetMetadata с подходящей сигнатурой не найден");
        }

        public static object Get(ItemValue v, string key)
        {
            if (v == null) return null;
            object result;
            if (Refl.TryCall(v, "HasMetadata", out result, key) && result is bool && !(bool)result) return null;
            if (Refl.TryCall(v, "GetMetadata", out result, key)) return Unwrap(result);
            System.Collections.IDictionary dict = Refl.Get(v, "Metadata") as System.Collections.IDictionary;
            return dict != null && dict.Contains(key) ? Unwrap(dict[key]) : null;
        }

        private static object Unwrap(object o)
        {
            if (o != null && o.GetType().Name == "TypedMetadataValue")
            {
                object r;
                if (Refl.TryCall(o, "GetValue", out r)) return r;
                object v;
                if (Refl.TryGet(o, "Value", out v)) return v;
            }
            return o;
        }

        public static int GetInt(ItemValue v, string key, int fallback = -1)
        {
            object o = Get(v, key);
            return o == null ? fallback : Convert.ToInt32(o, CultureInfo.InvariantCulture);
        }

        public static string GetString(ItemValue v, string key)
        {
            object o = Get(v, key);
            return o == null ? null : Convert.ToString(o, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Запись/чтение <see cref="StoneRoll"/> в metadata.</summary>
    public static class StoneMetadata
    {
        public const string KeyVersion = "ps_ver";    // Integer, также признак «это ролленный камень»
        public const string KeySize    = "ps_size";   // Integer  0 small, 1 medium, 2 large
        public const string KeyStars   = "ps_stars";  // Integer  1..5
        public const string KeyColor   = "ps_color";  // String   "RRGGBB"
        public const string KeyCount   = "ps_count";  // Integer  число бафов (проверка целостности)
        public const string KeyBuffs   = "ps_buffs";  // String   "buffId=value;buffId=value"
        public const string KeyUid     = "ps_uid";    // String   уникальный id экземпляра (для stonetest verify)

        public static readonly string[] AllKeys = { KeyVersion, KeySize, KeyStars, KeyColor, KeyCount, KeyBuffs, KeyUid };

        public static void Write(ItemValue iv, StoneRoll roll)
        {
            if (iv == null) throw new ArgumentNullException("iv");
            if (roll == null) throw new ArgumentNullException("roll");

            ItemMeta.SetInt(iv, KeyVersion, StoneConfig.MetadataVersion);
            ItemMeta.SetInt(iv, KeySize, (int)roll.Size);
            ItemMeta.SetInt(iv, KeyStars, roll.Stars);
            ItemMeta.SetString(iv, KeyColor, roll.Color.ToHex());
            ItemMeta.SetInt(iv, KeyCount, roll.Buffs.Count);
            ItemMeta.SetString(iv, KeyBuffs, SerializeBuffs(roll.Buffs));
            ItemMeta.SetString(iv, KeyUid, Guid.NewGuid().ToString("N"));
            StoneIntegration.Write(iv, roll);   // ps_bag_drop_bonus / ps_stone_collector / ps_vampirism_level
        }

        public static bool IsStone(ItemValue iv)
        {
            return iv != null && ItemMeta.Get(iv, KeyVersion) != null;
        }

        /// <summary>false — не камень или данные повреждены. Неизвестные buffId пропускаются с предупреждением.</summary>
        // Ролл камня неизменен после создания: кэш по объекту ItemValue (UI читает его каждый кадр для каждой ячейки).
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ItemValue, StoneRoll> cache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ItemValue, StoneRoll>();

        public static bool TryRead(ItemValue iv, out StoneRoll roll)
        {
            roll = null;
            if (iv == null) return false;
            if (cache.TryGetValue(iv, out roll)) return true;
            if (!TryReadUncached(iv, out roll)) return false;
            try { cache.Add(iv, roll); } catch (ArgumentException) { }
            return true;
        }

        private static bool TryReadUncached(ItemValue iv, out StoneRoll roll)
        {
            roll = null;
            if (!IsStone(iv)) return false;
            try
            {
                int ver = ItemMeta.GetInt(iv, KeyVersion, -1);
                if (ver < 1 || ver > StoneConfig.MetadataVersion)
                {
                    PsLog.WarnOnce("meta.ver." + ver, "неподдерживаемая версия metadata: " + ver);
                    return false;
                }
                int size = ItemMeta.GetInt(iv, KeySize, -1);
                int stars = ItemMeta.GetInt(iv, KeyStars, -1);
                if (size < 0 || size > 2 || stars < StoneConfig.MinStars || stars > StoneConfig.MaxStars)
                {
                    PsLog.WarnOnce("meta.bad", "повреждённая metadata: size=" + size + " stars=" + stars);
                    return false;
                }
                StoneRgb rgb;
                if (!StoneRgb.TryParseHex(ItemMeta.GetString(iv, KeyColor), out rgb))
                {
                    PsLog.WarnOnce("meta.color", "повреждённая metadata: цвет");
                    return false;
                }
                StoneRoll r = new StoneRoll();
                r.Size = (StoneSize)size;
                r.Stars = stars;
                r.Color = rgb;
                r.Buffs = DeserializeBuffs(ItemMeta.GetString(iv, KeyBuffs));
                int expected = ItemMeta.GetInt(iv, KeyCount, r.Buffs.Count);
                if (expected != r.Buffs.Count)
                    PsLog.WarnOnce("meta.count", "число бафов в metadata не совпало: записано " + expected + ", разобрано " + r.Buffs.Count);
                roll = r;
                return true;
            }
            catch (Exception e)
            {
                PsLog.WarnOnce("meta.read", "не удалось прочитать metadata: " + e.Message);
                return false;
            }
        }

        public static string Snapshot(ItemValue v)
        {
            return string.Join("|", AllKeys.Select(k => k + "=" + (ItemMeta.GetString(v, k) ?? "<нет>")).ToArray());
        }

        public static string SerializeBuffs(IList<StoneBuff> buffs)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < buffs.Count; i++)
            {
                BuffDef def;
                if (!StoneBuffPools.TryGet(buffs[i].Id, out def))
                    throw new InvalidOperationException("Unknown buffId: " + buffs[i].Id);
                if (i > 0) sb.Append(';');
                sb.Append(buffs[i].Id).Append('=').Append(FormatValue(def, buffs[i].Raw));
            }
            return sb.ToString();
        }

        public static List<StoneBuff> DeserializeBuffs(string s)
        {
            List<StoneBuff> list = new List<StoneBuff>();
            if (string.IsNullOrEmpty(s)) return list;
            string[] parts = s.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                int eq = parts[i].IndexOf('=');
                if (eq <= 0) { PsLog.WarnOnce("buff.bad." + parts[i], "плохая запись бафа '" + parts[i] + "'"); continue; }
                string id = parts[i].Substring(0, eq);
                string val = parts[i].Substring(eq + 1);
                BuffDef def;
                if (!StoneBuffPools.TryGet(id, out def)) { PsLog.WarnOnce("buff.unk." + id, "неизвестный buffId (пропущен): " + id); continue; }
                double d;
                if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                { PsLog.WarnOnce("buff.val." + id, "плохое значение бафа " + id + ": '" + val + "'"); continue; }
                list.Add(new StoneBuff(id, (int)Math.Round(d * def.Scale)));
            }
            return list;
        }

        private static string FormatValue(BuffDef def, int raw)
        {
            return def.Scale == 1
                ? raw.ToString(CultureInfo.InvariantCulture)
                : def.ToValue(raw).ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
