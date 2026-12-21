// Вампиризм: перехват DamageEntity, измерение ФАКТИЧЕСКОЙ потери HP цели (до/после), классификация удара, лечение.
// Подключение: одна строка в Hooks.Install — Register("vampirism", VampirismPatch.Install(harmony)); (см. INTEGRATION_REPORT.txt).
// Общий DamagePatch (уклонение/крит) не затрагивается: здесь собственный префикс+постфикс на те же методы.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;

namespace PowerStones
{
    public static class VampirismPatch
    {
        private static int strengthIdx = -1;
        private static int sourceIdx = -1;

        /// <summary>Поиск сущности по id. Подменяется в тестах.</summary>
        public static Func<int, object> EntityLookup = delegate (int id) { return G.Entity(id); };
        /// <summary>PvP: лечить ли при ударе по другому игроку. По ТЗ цель — «противник», поэтому выключено.</summary>
        public static bool AllowPlayerTargets = false;

        // Состояние текущего (внешнего) вызова DamageEntity. Override'ы вызывают друг друга (Local → Player → Alive),
        // один удар = один внешний вызов: вложенные узнаём по жертве + объекту DamageSource + кадру.
        [ThreadStatic] private static int depth;
        [ThreadStatic] private static object curVictim;
        [ThreadStatic] private static object curSource;
        [ThreadStatic] private static int curFrame;
        [ThreadStatic] private static bool tracked;
        [ThreadStatic] private static int curAttackerId;
        [ThreadStatic] private static int curHpBefore;

        // Область взрыва: пока выполняется взрыв в этом кадре, урон от него Вампиризмом не считается.
        [ThreadStatic] private static int explosionDepth;
        [ThreadStatic] private static int explosionFrame;

        private static readonly string[] NonTargetTypes = { "EntityTurret", "EntityVehicle", "EntityDrone", "EntityTrader" };

        /// <summary>Только для проверок вне игры: индексы аргументов DamageEntity (в игре их определяет Install).</summary>
        public static void ConfigureForTests(int strengthIndex, int sourceIndex) { strengthIdx = strengthIndex; sourceIdx = sourceIndex; }

        public static bool Install(Harmony h)
        {
            bool any = false;
            foreach (string typeName in new[] { "EntityAlive", "EntityPlayer", "EntityPlayerLocal" })
            {
                foreach (MethodInfo m in Hooks.Declared(typeName, "DamageEntity"))
                {
                    ParameterInfo[] ps = m.GetParameters();
                    int si = -1, di = -1;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        string pn = ps[i].Name.ToLowerInvariant();
                        if (ps[i].ParameterType == typeof(int) && si < 0 && (pn.Contains("strength") || pn.Contains("damage"))) si = i;
                        if (ps[i].ParameterType.Name == "DamageSource" && di < 0) di = i;
                    }
                    if (si < 0)
                        for (int i = 0; i < ps.Length && si < 0; i++) if (ps[i].ParameterType == typeof(int)) si = i;
                    if (si < 0 || di < 0) { PsLog.Warn("Вампиризм: DamageEntity — не опознал параметры " + m); continue; }
                    strengthIdx = si; sourceIdx = di;
                    any |= Hooks.Patch(m, typeof(VampirismPatch), "Prefix", "Postfix");
                }
            }

            // Область взрыва (необязательно): если методы не найдены, остаётся защита по типу источника и предмету.
            bool boom = false;
            foreach (MethodInfo m in Hooks.Declared("GameManager", "ExplosionServer"))
                boom |= Hooks.Patch(m, typeof(VampirismPatch), "ExplosionPrefix", "ExplosionPostfix");
            foreach (MethodInfo m in Hooks.Declared("Explosion", "AttackEntites", "AttackEntities"))
                boom |= Hooks.Patch(m, typeof(VampirismPatch), "ExplosionPrefix", "ExplosionPostfix");
            if (!boom) PsLog.Warn("Вампиризм: хуки взрыва не найдены — взрывы отсекаются только по типу источника и предмету");

            // Очистка при выходе игрока (необязательно): иначе записи удалит ленивая чистка по возрасту.
            foreach (MethodInfo m in Hooks.Declared("EntityPlayer", "OnEntityUnload"))
                Hooks.Patch(m, typeof(VampirismPatch), null, "UnloadPostfix");

            Vampirism.Healer = ApplyHeal;
            if (any) PsLog.Info("Вампиризм: инициализирован (metadata " + VampirismMath.MetadataKey + ", кулдаун " +
                Vampirism.CooldownSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " с, ближний 3/5/7,5%, дальний 1,25/2,5/5%, хуки взрыва: " + boom + ")");
            else PsLog.Error("Вампиризм: DamageEntity не найден — Вампиризм отключён");
            return any;
        }

        // ---------------- Harmony ----------------

        public static void Prefix(object __instance, object[] __args)
        {
            try
            {
                int frame = UnityEngine.Time.frameCount;
                object src = sourceIdx >= 0 && __args != null && __args.Length > sourceIdx ? __args[sourceIdx] : null;

                if (depth > 0 && ReferenceEquals(curVictim, __instance) && ReferenceEquals(curSource, src) && curFrame == frame)
                { depth++; return; }                         // вложенный вызов того же удара

                // новый внешний удар (если прошлый не закрылся из-за исключения — состояние считается устаревшим)
                depth = 1; curVictim = __instance; curSource = src; curFrame = frame; tracked = false;

                if (strengthIdx < 0 || __args == null || __args.Length <= strengthIdx) return;
                if (Refl.ToInt(__args[strengthIdx]) <= 0) return;

                int aid = AttackerId(src);
                if (aid < 0 || aid == G.EntityId(__instance)) return;
                object attacker = EntityLookup(aid);
                if (!G.IsPlayer(attacker)) return;
                if (!IsAuthoritative(__instance)) return;     // только сторона, где цель «живая» (сервер/хост/одиночная игра)
                if (!IsValidTarget(__instance)) return;

                int hp = ReadHealth(__instance);
                if (hp < 0) { PsLog.WarnOnce("vamp.hp.read", "Вампиризм: не удалось прочитать здоровье цели (Health / Stats.Health.Value)"); return; }
                curAttackerId = aid; curHpBefore = hp; tracked = true;
            }
            catch (Exception e) { PsLog.WarnOnce("vamp.prefix", e.ToString()); }
        }

        public static void Postfix(object __instance, object[] __args)
        {
            try
            {
                if (depth <= 0) return;
                depth--;
                if (depth > 0) return;                        // ещё внутри цепочки override'ов
                if (!tracked) return;
                tracked = false;

                object victim = curVictim, src = curSource;
                if (!ReferenceEquals(victim, __instance)) return;
                int aid = curAttackerId, before = curHpBefore;
                object attacker = EntityLookup(aid);
                if (attacker == null) { PsLog.WarnOnce("vamp.attacker", "Вампиризм: атакующий игрок не найден по entityId=" + aid); return; }

                int after = ReadHealth(victim);
                if (after < 0) after = 0;                     // сущность могла быть удалена смертью — считаем остаток нулевым
                int frameExplosion = explosionDepth > 0 && explosionFrame == UnityEngine.Time.frameCount ? 1 : 0;

                Vampirism.Process(aid, Vampirism.PlayerName(attacker), before, after,
                    delegate { return ScanLevels(attacker); },
                    delegate { return AttackClassifier.Classify(src, attacker, frameExplosion != 0); });
            }
            catch (Exception e) { PsLog.WarnOnce("vamp.postfix", e.ToString()); }
        }

        public static void ExplosionPrefix()
        {
            int f = UnityEngine.Time.frameCount;
            if (explosionFrame != f) explosionDepth = 0;
            explosionFrame = f; explosionDepth++;
        }

        public static void ExplosionPostfix() { if (explosionDepth > 0) explosionDepth--; }

        public static void UnloadPostfix(object __instance)
        {
            try { Vampirism.ForgetPlayer(G.EntityId(__instance)); } catch (Exception) { }
        }

        // ---------------- помощники ----------------

        private static int AttackerId(object damageSource)
        {
            if (damageSource == null) return -1;
            object r;
            foreach (string m in new[] { "getEntityId", "GetEntityId" })
                if (Refl.TryCall(damageSource, m, out r) && r is int) return (int)r;
            object v = Refl.GetFirst(damageSource, "ownerEntityId", "entityId", "m_EntityId");
            return v is int ? (int)v : -1;
        }

        /// <summary>
        /// Урон применяет сторона, у которой цель не «удалённая» (isEntityRemote == false): сервер, хост, одиночная игра.
        /// Клиентское значение урона не используется: на клиенте здоровье чужой цели не меняется, и лечения не будет.
        /// </summary>
        public static bool IsAuthoritative(object victim)
        {
            object remote = Refl.Get(victim, "isEntityRemote");
            if (remote is bool) return !(bool)remote;
            object cm = Refl.Get(Refl.TypeByName("ConnectionManager"), "Instance");
            object isServer = Refl.Get(cm, "IsServer");
            if (isServer is bool) return (bool)isServer;
            PsLog.WarnOnce("vamp.authority", "Вампиризм: не удалось определить, серверная ли это сторона (isEntityRemote / ConnectionManager.IsServer) — лечение отключено");
            return false;
        }

        public static bool IsValidTarget(object victim)
        {
            if (victim == null) return false;
            if (G.IsPlayer(victim) && !AllowPlayerTargets) return false;
            foreach (string t in NonTargetTypes) if (Refl.IsA(victim, t)) return false;
            return true;
        }

        public static int ReadHealth(object entity)
        {
            object v = Refl.Get(entity, "Health");
            if (v != null) return Refl.ToInt(v, -1);
            object hv = Refl.Get(Refl.Get(Refl.Get(entity, "Stats"), "Health"), "Value");
            return hv == null ? -1 : (int)Math.Floor(Refl.ToFloat(hv, -1f));
        }

        private static int MaxHealth(object entity)
        {
            object r;
            if (Refl.TryCall(entity, "GetMaxHealth", out r) && r != null) return Refl.ToInt(r);
            return Refl.ToInt(Refl.Get(Refl.Get(Refl.Get(entity, "Stats"), "Health"), "Max"));
        }

        private static IList<int> ScanLevels(object attacker)
        {
            List<int> levels = new List<int>();
            foreach (EquippedStone s in Armor.Scan(attacker))
            {
                if (s.ArmorBroken) continue;
                int l = Vampirism.ReadLevel(s.Mod);
                if (l > 0) levels.Add(l);
            }
            return levels;
        }

        /// <summary>Добавляет не больше недостающего здоровья. Возвращает реально добавленное HP.</summary>
        public static int ApplyHeal(int attackerId, int heal)
        {
            object p = EntityLookup(attackerId);
            if (p == null || G.IsDead(p)) return 0;
            int cur = ReadHealth(p), max = MaxHealth(p);
            if (cur < 0 || max <= 0) { PsLog.WarnOnce("vamp.heal.hp", "Вампиризм: не удалось узнать здоровье игрока (cur=" + cur + ", max=" + max + ")"); return 0; }
            int missing = max - cur;
            if (missing <= 0) return 0;                       // полное здоровье: ничего не добавляем
            int amount = Math.Min(heal, missing);

            object remote = Refl.Get(p, "isEntityRemote");
            if (remote is bool && (bool)remote)
                PsLog.WarnOnce("vamp.heal.remote", "Вампиризм: лечение удалённого игрока на сервере — доставка изменения HP клиенту не проверена (нужен тест мультиплеера)");

            object ignored;
            if (!Refl.TryCall(p, "AddHealth", out ignored, amount)) Refl.TrySet(p, "Health", cur + amount);
            int now = ReadHealth(p);
            if (now - cur < amount && now - cur <= 0)         // AddHealth ничего не сделал — пишем напрямую
            {
                if (!Refl.TrySet(p, "Health", cur + amount)) { PsLog.WarnOnce("vamp.heal.set", "Вампиризм: не удалось изменить здоровье игрока"); return 0; }
                now = ReadHealth(p);
            }
            int applied = now - cur;
            if (applied < 0) applied = 0;
            if (applied > amount) applied = amount;
            return applied;
        }
    }

    /// <summary>
    /// Решает, подходит ли удар: прямой ближний или прямой не взрывной дальний. Всё, что неизвестно, — отказ.
    /// Читает DamageSource по именам (как остальной мод), поэтому неверное имя даёт отказ и строку в лог, а не падение.
    /// </summary>
    public static class AttackClassifier
    {
        // Запрещённые источники (ищутся в SourceType, DamageType и имени типа DamageSource, без учёта регистра)
        private static readonly string[] DeniedSource =
        {
            "explos", "blast", "fire", "heat", "burn", "flame", "bleed", "block", "trap", "turret", "vehicle", "collision",
            "radiat", "fall", "starv", "dehydr", "electr", "suffoc", "disease", "cold", "barbed", "environ", "internal"
        };
        // Запрещённые предметы (по имени): взрывчатка, метательное, ловушки, турели
        private static readonly string[] DeniedItem =
        {
            "grenade", "dynamite", "bomb", "molotov", "explosive", "rocket", "landmine", "claymore", "turret", "trap"
        };

        public static AttackClass Classify(object src, object attacker, bool explosionActive)
        {
            if (src == null) return AttackClass.Deny("нет DamageSource", "");
            string st = Str(First(src, new[] { "GetSourceType", "GetDamageSourceType" }, new[] { "sourceType", "SourceType" }));
            string dt = Str(First(src, new[] { "GetDamageType" }, new[] { "damageType", "DamageType" }));
            string tn = src.GetType().Name;

            object weapon = WeaponClass(src, attacker);
            string itemName = weapon == null ? "" : Str(First(weapon, new[] { "GetItemName" }, new[] { "Name", "name" }));
            string action = FirstActionName(weapon);
            string info = "SourceType=" + st + " DamageType=" + dt + " Source=" + tn + " Item=" + itemName + " Action=" + action;

            if (explosionActive) return AttackClass.Deny("урон внутри взрыва", info);

            foreach (string flag in new[] { "bIndirect", "isIndirect", "IsIndirect" })
            {
                object b = Refl.Get(src, flag);
                if (b is bool && (bool)b) return AttackClass.Deny("косвенный урон", info);
            }

            string token = Contains(st + " " + dt + " " + tn, DeniedSource);
            if (token != null) return AttackClass.Deny("запрещённый источник (" + token + ")", info);
            token = Contains(itemName, DeniedItem);
            if (token != null) return AttackClass.Deny("запрещённый предмет (" + token + ")", info);
            string la = action.ToLowerInvariant();
            if (la.Contains("dynamite") || la.Contains("throw")) return AttackClass.Deny("метательное/взрывное действие (" + action + ")", info);

            // тип удара: сначала по DamageSource, затем по действию оружия
            string ls = st.ToLowerInvariant();
            AttackKind kind = AttackKind.None;
            if (ls.Contains("melee")) kind = AttackKind.Melee;
            else if (ls.Contains("bullet") || ls.Contains("projectile") || ls.Contains("arrow") || ls.Contains("ranged")) kind = AttackKind.Ranged;
            else if (la.Contains("melee")) kind = AttackKind.Melee;
            else if (la.Contains("ranged") || la.Contains("launcher") || la.Contains("projectile") || la.Contains("catapult")) kind = AttackKind.Ranged;

            if (kind == AttackKind.None) return AttackClass.Deny("тип удара не опознан", info);
            return AttackClass.Allow(kind, info);
        }

        private static object WeaponClass(object src, object attacker)
        {
            object iv = Refl.GetFirst(src, "AttackingItem", "attackingItem");
            object ic = iv == null ? null : Refl.Get(iv, "ItemClass");
            if (ic != null) return ic;
            return Refl.Get(Refl.Get(attacker, "inventory"), "holdingItem");
        }

        private static string FirstActionName(object itemClass)
        {
            IEnumerable actions = Refl.Get(itemClass, "Actions") as IEnumerable;
            if (actions == null) return "";
            foreach (object a in actions) if (a != null) return a.GetType().Name;
            return "";
        }

        private static object First(object target, string[] methods, string[] members)
        {
            object r;
            foreach (string m in methods) if (Refl.TryCall(target, m, out r) && r != null) return r;
            foreach (string m in members) { r = Refl.Get(target, m); if (r != null) return r; }
            return null;
        }

        private static string Str(object o) { return o == null ? "" : Convert.ToString(o, CultureInfo.InvariantCulture); }

        private static string Contains(string text, string[] tokens)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string l = text.ToLowerInvariant();
            foreach (string t in tokens) if (l.Contains(t)) return t;
            return null;
        }
    }
}
