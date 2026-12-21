// Установка Harmony-патчей. Каждый патч изолирован: не встал — отключается один эффект, мод и остальные патчи живут.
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
            catch (Exception e) { PsLog.Info("Файл лога недоступен: " + e.Message); }

            try { Hooks.Install(); }
            catch (Exception e) { PsLog.Error("Hooks.Install: " + e); }
        }
    }

    public static class Hooks
    {
        public const string Version = "0.4.2";

        /// <summary>Имя хука → встал ли он. Порядок вставки сохраняется для вывода.</summary>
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
            LuckService.Init();

            PsLog.Info("PowerStones " + Version + " загружен. Хуки: " + StatusLine());
            if (!Ok("tick")) PsLog.Error("тик не встал — статы камней применяться не будут");
        }

        private static void Register(string key, bool ok) { Status.Add(new KeyValuePair<string, bool>(key, ok)); }

        // ---------- общие помощники ----------

        public static bool Patch(MethodBase target, Type holder, string prefix, string postfix)
        {
            try
            {
                if (target == null) return false;
                harmony.Patch(target,
                    prefix == null ? null : new HarmonyMethod(holder, prefix),
                    postfix == null ? null : new HarmonyMethod(holder, postfix));
                PsLog.Trace("патч: " + target.DeclaringType.Name + "." + target.Name);
                return true;
            }
            catch (Exception e)
            {
                PsLog.Error("патч " + (target == null ? "?" : target.DeclaringType.Name + "." + target.Name) + ": " + e.Message);
                return false;
            }
        }

        /// <summary>Методы, объявленные именно в этом типе (без унаследованных), чтобы не патчить базу дважды.</summary>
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
            if (m == null) { PsLog.Error("не найден GameManager.Update"); return false; }
            return Patch(m, typeof(Hooks), null, "TickPostfix");
        }

        public static void TickPostfix()
        {
            try { Runtime.Tick(); } catch (Exception e) { PsLog.WarnOnce("tickpatch", e.ToString()); }
        }

        // ---------- шанс ----------

        private static readonly Random rng = new Random(Environment.TickCount ^ Guid.NewGuid().GetHashCode());

        /// <summary>true с вероятностью percent %.</summary>
        public static bool Chance(int percent)
        {
            if (percent <= 0) return false;
            lock (rng) return rng.NextDouble() * 100.0 < percent;
        }

        // ---------- «кто убил»: последний игрок, ударивший жертву ----------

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
