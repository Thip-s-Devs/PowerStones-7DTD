using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace PowerStones.Generation
{
    /// <summary>
    /// Ð”Ð¾ÑÑ‚ÑƒÐ¿ Ðº metadata ÑÐºÐ·ÐµÐ¼Ð¿Ð»ÑÑ€Ð° Ð¿Ñ€ÐµÐ´Ð¼ÐµÑ‚Ð° (ItemValue). Ð•Ð”Ð˜ÐÐ¡Ð¢Ð’Ð•ÐÐÐžÐ• Ð¼ÐµÑÑ‚Ð¾, Ð³Ð´Ðµ Ð¸ÑÐ¿Ð¾Ð»ÑŒÐ·ÑƒÑŽÑ‚ÑÑ
    /// SetMetadata/GetMetadata/HasMetadata. Ð”Ð¾ÑÑ‚ÑƒÐ¿ Ñ‡ÐµÑ€ÐµÐ· Ñ€ÐµÑ„Ð»ÐµÐºÑÐ¸ÑŽ: Ñ€ÐµÑ„ÐµÑ€ÐµÐ½Ñ 3.5 Ð½Ðµ Ð¿Ñ€Ð¸Ð²Ð¾Ð´Ð¸Ñ‚ ÑÐ¸Ð³Ð½Ð°Ñ‚ÑƒÑ€,
    /// Ð° Ñ‚Ð¸Ð¿Ð¸Ð·Ð¸Ñ€Ð¾Ð²Ð°Ð½Ð½Ñ‹Ð¹ Ð²Ñ‹Ð·Ð¾Ð² Ñ Ð½ÐµÐ²ÐµÑ€Ð½Ð¾Ð¹ ÑÐ¸Ð³Ð½Ð°Ñ‚ÑƒÑ€Ð¾Ð¹ Ð½Ðµ ÑÐ¾Ð±ÐµÑ€Ñ‘Ñ‚ÑÑ. Metadata ÑÐµÑ€Ð¸Ð°Ð»Ð¸Ð·ÑƒÐµÑ‚ÑÑ ÑÐ°Ð¼Ð¸Ð¼ ItemValue
    /// (ÑÐµÐ¹Ð², ÑÐµÑ‚ÑŒ, ÑƒÑÑ‚Ð°Ð½Ð¾Ð²ÐºÐ° Ð² ÑÐ»Ð¾Ñ‚ Ð±Ñ€Ð¾Ð½Ð¸), Ð¿Ð¾ÑÑ‚Ð¾Ð¼Ñƒ Ð¿ÐµÑ€ÐµÐ¶Ð¸Ð²Ð°ÐµÑ‚ Ð¿ÐµÑ€ÐµÐ·Ð°Ñ…Ð¾Ð´.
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
            throw new InvalidOperationException("ItemValue.SetMetadata Ñ Ð¿Ð¾Ð´Ñ…Ð¾Ð´ÑÑ‰ÐµÐ¹ ÑÐ¸Ð³Ð½Ð°Ñ‚ÑƒÑ€Ð¾Ð¹ Ð½Ðµ Ð½Ð°Ð¹Ð´ÐµÐ½");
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

    /// <summary>Ð—Ð°Ð¿Ð¸ÑÑŒ/Ñ‡Ñ‚ÐµÐ½Ð¸Ðµ <see cref="StoneRoll"/> Ð² metadata.</summary>
    public static class StoneMetadata
    {
        public const string KeyVersion = "ps_ver";    // Integer, Ñ‚Ð°ÐºÐ¶Ðµ Ð¿Ñ€Ð¸Ð·Ð½Ð°Ðº Â«ÑÑ‚Ð¾ Ñ€Ð¾Ð»Ð»ÐµÐ½Ð½Ñ‹Ð¹ ÐºÐ°Ð¼ÐµÐ½ÑŒÂ»
        public const string KeySize    = "ps_size";   // Integer  0 small, 1 medium, 2 large
        public const string KeyStars   = "ps_stars";  // Integer  1..5
        public const string KeyColor   = "ps_color";  // String   "RRGGBB"
        public const string KeyCount   = "ps_count";  // Integer  Ñ‡Ð¸ÑÐ»Ð¾ Ð±Ð°Ñ„Ð¾Ð² (Ð¿Ñ€Ð¾Ð²ÐµÑ€ÐºÐ° Ñ†ÐµÐ»Ð¾ÑÑ‚Ð½Ð¾ÑÑ‚Ð¸)
        public const string KeyBuffs   = "ps_buffs";  // String   "buffId=value;buffId=value"
        public const string KeyUid     = "ps_uid";    // String   ÑƒÐ½Ð¸ÐºÐ°Ð»ÑŒÐ½Ñ‹Ð¹ id ÑÐºÐ·ÐµÐ¼Ð¿Ð»ÑÑ€Ð° (Ð´Ð»Ñ stonetest verify)
        public const string KeyLocks = "ps_locked"; // persistent workshop lock bits

        public static readonly string[] AllKeys = { KeyVersion, KeySize, KeyStars, KeyColor, KeyCount, KeyBuffs, KeyUid, KeyLocks };

        public static void Write(ItemValue iv, StoneRoll roll, bool preserveUid = false)
        {
            if (iv == null) throw new ArgumentNullException("iv");
            if (roll == null) throw new ArgumentNullException("roll");

            ItemMeta.SetInt(iv, KeyVersion, StoneConfig.MetadataVersion);
            ItemMeta.SetInt(iv, KeySize, (int)roll.Size);
            ItemMeta.SetInt(iv, KeyStars, roll.Stars);
            ItemMeta.SetString(iv, KeyColor, roll.Color.ToHex());
            ItemMeta.SetInt(iv, KeyCount, roll.Buffs.Count);
            ItemMeta.SetString(iv, KeyBuffs, SerializeBuffs(roll.Buffs));
            if (!preserveUid || string.IsNullOrEmpty(ItemMeta.GetString(iv, KeyUid))) ItemMeta.SetString(iv, KeyUid, Guid.NewGuid().ToString("N"));
            StoneIntegration.Write(iv, roll);   // ps_bag_drop_bonus / ps_stone_collector / ps_vampirism_level
        }

        public static bool IsStone(ItemValue iv)
        {
            return iv != null && ItemMeta.Get(iv, KeyVersion) != null;
        }

        /// <summary>false â€” Ð½Ðµ ÐºÐ°Ð¼ÐµÐ½ÑŒ Ð¸Ð»Ð¸ Ð´Ð°Ð½Ð½Ñ‹Ðµ Ð¿Ð¾Ð²Ñ€ÐµÐ¶Ð´ÐµÐ½Ñ‹. ÐÐµÐ¸Ð·Ð²ÐµÑÑ‚Ð½Ñ‹Ðµ buffId Ð¿Ñ€Ð¾Ð¿ÑƒÑÐºÐ°ÑŽÑ‚ÑÑ Ñ Ð¿Ñ€ÐµÐ´ÑƒÐ¿Ñ€ÐµÐ¶Ð´ÐµÐ½Ð¸ÐµÐ¼.</summary>
        // Ð Ð¾Ð»Ð» ÐºÐ°Ð¼Ð½Ñ Ð½ÐµÐ¸Ð·Ð¼ÐµÐ½ÐµÐ½ Ð¿Ð¾ÑÐ»Ðµ ÑÐ¾Ð·Ð´Ð°Ð½Ð¸Ñ: ÐºÑÑˆ Ð¿Ð¾ Ð¾Ð±ÑŠÐµÐºÑ‚Ñƒ ItemValue (UI Ñ‡Ð¸Ñ‚Ð°ÐµÑ‚ ÐµÐ³Ð¾ ÐºÐ°Ð¶Ð´Ñ‹Ð¹ ÐºÐ°Ð´Ñ€ Ð´Ð»Ñ ÐºÐ°Ð¶Ð´Ð¾Ð¹ ÑÑ‡ÐµÐ¹ÐºÐ¸).
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ItemValue, StoneRoll> cache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<ItemValue, StoneRoll>();

        /// <summary>Call after changing metadata on an existing ItemValue so the next read sees the new roll.</summary>
        public static void Forget(ItemValue iv)
        {
            if (iv != null) cache.Remove(iv);
        }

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
                    PsLog.WarnOnce("meta.ver." + ver, "Ð½ÐµÐ¿Ð¾Ð´Ð´ÐµÑ€Ð¶Ð¸Ð²Ð°ÐµÐ¼Ð°Ñ Ð²ÐµÑ€ÑÐ¸Ñ metadata: " + ver);
                    return false;
                }
                int size = ItemMeta.GetInt(iv, KeySize, -1);
                int stars = ItemMeta.GetInt(iv, KeyStars, -1);
                if (size < 0 || size > 2 || stars < StoneConfig.MinStars || stars > StoneConfig.MaxStars)
                {
                    PsLog.WarnOnce("meta.bad", "Ð¿Ð¾Ð²Ñ€ÐµÐ¶Ð´Ñ‘Ð½Ð½Ð°Ñ metadata: size=" + size + " stars=" + stars);
                    return false;
                }
                StoneRgb rgb;
                if (!StoneRgb.TryParseHex(ItemMeta.GetString(iv, KeyColor), out rgb))
                {
                    PsLog.WarnOnce("meta.color", "Ð¿Ð¾Ð²Ñ€ÐµÐ¶Ð´Ñ‘Ð½Ð½Ð°Ñ metadata: Ñ†Ð²ÐµÑ‚");
                    return false;
                }
                StoneRoll r = new StoneRoll();
                r.Size = (StoneSize)size;
                r.Stars = stars;
                r.Color = rgb;
                r.Buffs = DeserializeBuffs(ItemMeta.GetString(iv, KeyBuffs));
                int expected = ItemMeta.GetInt(iv, KeyCount, r.Buffs.Count);
                if (expected != r.Buffs.Count)
                    PsLog.WarnOnce("meta.count", "Ñ‡Ð¸ÑÐ»Ð¾ Ð±Ð°Ñ„Ð¾Ð² Ð² metadata Ð½Ðµ ÑÐ¾Ð²Ð¿Ð°Ð»Ð¾: Ð·Ð°Ð¿Ð¸ÑÐ°Ð½Ð¾ " + expected + ", Ñ€Ð°Ð·Ð¾Ð±Ñ€Ð°Ð½Ð¾ " + r.Buffs.Count);
                roll = r;
                return true;
            }
            catch (Exception e)
            {
                PsLog.WarnOnce("meta.read", "Ð½Ðµ ÑƒÐ´Ð°Ð»Ð¾ÑÑŒ Ð¿Ñ€Ð¾Ñ‡Ð¸Ñ‚Ð°Ñ‚ÑŒ metadata: " + e.Message);
                return false;
            }
        }

        public static string Snapshot(ItemValue v)
        {
            return string.Join("|", AllKeys.Select(k => k + "=" + (ItemMeta.GetString(v, k) ?? "<Ð½ÐµÑ‚>")).ToArray());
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
                if (eq <= 0) { PsLog.WarnOnce("buff.bad." + parts[i], "Ð¿Ð»Ð¾Ñ…Ð°Ñ Ð·Ð°Ð¿Ð¸ÑÑŒ Ð±Ð°Ñ„Ð° '" + parts[i] + "'"); continue; }
                string id = parts[i].Substring(0, eq);
                string val = parts[i].Substring(eq + 1);
                BuffDef def;
                if (!StoneBuffPools.TryGet(id, out def)) { PsLog.WarnOnce("buff.unk." + id, "Ð½ÐµÐ¸Ð·Ð²ÐµÑÑ‚Ð½Ñ‹Ð¹ buffId (Ð¿Ñ€Ð¾Ð¿ÑƒÑ‰ÐµÐ½): " + id); continue; }
                double d;
                if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                { PsLog.WarnOnce("buff.val." + id, "Ð¿Ð»Ð¾Ñ…Ð¾Ðµ Ð·Ð½Ð°Ñ‡ÐµÐ½Ð¸Ðµ Ð±Ð°Ñ„Ð° " + id + ": '" + val + "'"); continue; }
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
