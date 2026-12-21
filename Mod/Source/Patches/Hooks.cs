// Ð£ÑÑ‚Ð°Ð½Ð¾Ð²ÐºÐ° Harmony-Ð¿Ð°Ñ‚Ñ‡ÐµÐ¹. ÐšÐ°Ð¶Ð´Ñ‹Ð¹ Ð¿Ð°Ñ‚Ñ‡ Ð¸Ð·Ð¾Ð»Ð¸Ñ€Ð¾Ð²Ð°Ð½: Ð½Ðµ Ð²ÑÑ‚Ð°Ð» â€” Ð¾Ñ‚ÐºÐ»ÑŽÑ‡Ð°ÐµÑ‚ÑÑ Ð¾Ð´Ð¸Ð½ ÑÑ„Ñ„ÐµÐºÑ‚, Ð¼Ð¾Ð´ Ð¸ Ð¾ÑÑ‚Ð°Ð»ÑŒÐ½Ñ‹Ðµ Ð¿Ð°Ñ‚Ñ‡Ð¸ Ð¶Ð¸Ð²ÑƒÑ‚.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace PowerStones
{
    public class PowerStonesMod : IModApi
    {
        public void InitMod(Mod _modInstance)
        {
            try
            {
                string dir = Path.Combine(Convert.ToString(Refl.Get(_modInstance, "Path")), "Logs");
                Directory.CreateDirectory(dir);
                PsLog.FilePath = Path.Combine(dir, "powerstones.log");
            }
            catch (Exception e) { PsLog.Info("Ð¤Ð°Ð¹Ð» Ð»Ð¾Ð³Ð° Ð½ÐµÐ´Ð¾ÑÑ‚ÑƒÐ¿ÐµÐ½: " + e.Message); }

            try { Hooks.Install(); }
            catch (Exception e) { PsLog.Error("Hooks.Install: " + e); }
        }
    }

    public static class Hooks
    {
        public const string Version = "0.5.0";

        /// <summary>Ð˜Ð¼Ñ Ñ…ÑƒÐºÐ° â†’ Ð²ÑÑ‚Ð°Ð» Ð»Ð¸ Ð¾Ð½. ÐŸÐ¾Ñ€ÑÐ´Ð¾Ðº Ð²ÑÑ‚Ð°Ð²ÐºÐ¸ ÑÐ¾Ñ…Ñ€Ð°Ð½ÑÐµÑ‚ÑÑ Ð´Ð»Ñ Ð²Ñ‹Ð²Ð¾Ð´Ð°.</summary>
        public static readonly List<KeyValuePair<string, bool>> Status = new List<KeyValuePair<string, bool>>();
        private static Harmony harmony;

        public static bool Ok(string key)
        {
            foreach (KeyValuePair<string, bool> kv in Status) if (kv.Key == key && kv.Value) return true;
            return false;
        }

        public static string StatusLine()
        {
            StringBuilder sb = new StringBuilder();
            foreach (KeyValuePair<string, bool> kv in Status) sb.Append(sb.Length > 0 ? ", " : "").Append(kv.Key).Append('=').Append(kv.Value);
            return sb.ToString();
        }

        public static void Install()
        {
            string err;
            if (!Generation.StoneConfig.SelfCheck(out err)) PsLog.Error("StoneConfig: " + err);

            harmony = new Harmony("powerstones");
            Register("tick",     PatchTick());
            Register("loot",     LootPatch.Install(harmony));
            Register("bagdrop",  BagDropPatch.Install(harmony));
            Register("vampirism", VampirismPatch.Install(harmony));
            Register("damage",   DamagePatch.Install(harmony));
            Register("kill",     KillPatch.Install(harmony));
            Register("ammo",     AmmoPatch.Install(harmony));
            Register("tint",     VisualPatch.InstallTint(harmony));
            Register("name",     VisualPatch.InstallName(harmony));
            Register("desc",     VisualPatch.InstallDescription(harmony));
            Register("ui",       VisualPatch.InstallBindings(harmony));
            Register("actions",  ActionPatch.Install(harmony));
            Register("luckui",   LuckUi.Install(harmony));
            Register("popup",    PotionPopupPatch.Install(harmony));
            Register("workshopui", WorkshopUiPatch.Install(harmony));
            LuckService.Init();

            PsLog.Info("PowerStones " + Version + " Ð·Ð°Ð³Ñ€ÑƒÐ¶ÐµÐ½. Ð¥ÑƒÐºÐ¸: " + StatusLine());
            if (!Ok("tick")) PsLog.Error("Ñ‚Ð¸Ðº Ð½Ðµ Ð²ÑÑ‚Ð°Ð» â€” ÑÑ‚Ð°Ñ‚Ñ‹ ÐºÐ°Ð¼Ð½ÐµÐ¹ Ð¿Ñ€Ð¸Ð¼ÐµÐ½ÑÑ‚ÑŒÑÑ Ð½Ðµ Ð±ÑƒÐ´ÑƒÑ‚");
        }

        private static void Register(string key, bool ok) { Status.Add(new KeyValuePair<string, bool>(key, ok)); }

        // ---------- Ð¾Ð±Ñ‰Ð¸Ðµ Ð¿Ð¾Ð¼Ð¾Ñ‰Ð½Ð¸ÐºÐ¸ ----------

        public static bool Patch(MethodBase target, Type holder, string prefix, string postfix)
        {
            try
            {
                if (target == null) return false;
                harmony.Patch(target,
                    prefix == null ? null : new HarmonyMethod(holder, prefix),
                    postfix == null ? null : new HarmonyMethod(holder, postfix));
                PsLog.Trace("Ð¿Ð°Ñ‚Ñ‡: " + target.DeclaringType.Name + "." + target.Name);
                return true;
            }
            catch (Exception e)
            {
                PsLog.Error("Ð¿Ð°Ñ‚Ñ‡ " + (target == null ? "?" : target.DeclaringType.Name + "." + target.Name) + ": " + e.Message);
                return false;
            }
        }

        /// <summary>ÐœÐµÑ‚Ð¾Ð´Ñ‹, Ð¾Ð±ÑŠÑÐ²Ð»ÐµÐ½Ð½Ñ‹Ðµ Ð¸Ð¼ÐµÐ½Ð½Ð¾ Ð² ÑÑ‚Ð¾Ð¼ Ñ‚Ð¸Ð¿Ðµ (Ð±ÐµÐ· ÑƒÐ½Ð°ÑÐ»ÐµÐ´Ð¾Ð²Ð°Ð½Ð½Ñ‹Ñ…), Ñ‡Ñ‚Ð¾Ð±Ñ‹ Ð½Ðµ Ð¿Ð°Ñ‚Ñ‡Ð¸Ñ‚ÑŒ Ð±Ð°Ð·Ñƒ Ð´Ð²Ð°Ð¶Ð´Ñ‹.</summary>
        public static List<MethodInfo> Declared(string typeName, params string[] methodNames)
        {
            List<MethodInfo> list = new List<MethodInfo>();
            Type t = Refl.TypeByName(typeName);
            if (t == null) return list;
            foreach (MethodInfo m in t.GetMethods(Refl.Any | BindingFlags.DeclaredOnly))
                if (Array.IndexOf(methodNames, m.Name) >= 0 && !m.IsAbstract) list.Add(m);
            return list;
        }

        private static bool PatchTick()
        {
            Type gm = Refl.TypeByName("GameManager");
            MethodInfo m = gm == null ? null : gm.GetMethod("Update", Refl.Any | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
            if (m == null) { PsLog.Error("Ð½Ðµ Ð½Ð°Ð¹Ð´ÐµÐ½ GameManager.Update"); return false; }
            return Patch(m, typeof(Hooks), null, "TickPostfix");
        }

        public static void TickPostfix()
        {
            try { Runtime.Tick(); } catch (Exception e) { PsLog.WarnOnce("tickpatch", e.ToString()); }
        }

        // ---------- ÑˆÐ°Ð½Ñ ----------

        private static readonly Random rng = new Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode());

        /// <summary>true Ñ Ð²ÐµÑ€Ð¾ÑÑ‚Ð½Ð¾ÑÑ‚ÑŒÑŽ percent %.</summary>
        public static bool Chance(int percent)
        {
            if (percent <= 0) return false;
            lock (rng) return rng.NextDouble() * 100.0 < percent;
        }

        // ---------- Â«ÐºÑ‚Ð¾ ÑƒÐ±Ð¸Ð»Â»: Ð¿Ð¾ÑÐ»ÐµÐ´Ð½Ð¸Ð¹ Ð¸Ð³Ñ€Ð¾Ðº, ÑƒÐ´Ð°Ñ€Ð¸Ð²ÑˆÐ¸Ð¹ Ð¶ÐµÑ€Ñ‚Ð²Ñƒ ----------

        private static readonly Dictionary<int, int> lastAttacker = new Dictionary<int, int>();

        public static void RecordAttacker(int victimId, int attackerId)
        {
            lock (lastAttacker)
            {
                if (lastAttacker.Count > 512) lastAttacker.Clear();
                lastAttacker[victimId] = attackerId;
            }
        }

        public static object KillerOf(object victim)
        {
            object direct = Refl.GetFirst(victim, "entityThatKilledMe", "lastAttacker");
            if (direct != null && G.IsPlayer(direct)) return direct;
            int id;
            lock (lastAttacker) { if (!lastAttacker.TryGetValue(G.EntityId(victim), out id)) return null; }
            object e = G.Entity(id);
            return G.IsPlayer(e) ? e : null;
        }

        public static StoneTotals TotalsFor(object player)
        {
            return G.IsLocalPlayer(player) ? Runtime.Local : Armor.TotalsOf(player);
        }
    }
}
