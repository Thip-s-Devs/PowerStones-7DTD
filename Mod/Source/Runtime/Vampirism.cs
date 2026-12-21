// Вампиризм: лечение игрока от ФАКТИЧЕСКИ отнятого здоровья цели. Здесь — расчёт, кулдаун, кэш экипировки и лог.
// Никакого доступа к игре кроме чтения metadata камня и записи в PsLog: перехват урона — Patches/VampirismPatch.cs.
// Механика событийная: ни тика, ни таймера на врага. Всё состояние — два маленьких словаря по entityId игрока.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PowerStones.Generation;

namespace PowerStones
{
    public enum AttackKind { None = 0, Melee = 1, Ranged = 2 }

    /// <summary>Итог классификации удара: подходит ли он под Вампиризм и как именно (ближний/дальний).</summary>
    public struct AttackClass
    {
        public AttackKind Kind;
        public string Reason;      // для отказа — причина (для лога)
        public string Info;        // сырые значения источника урона (для Debug)

        public bool Allowed { get { return Kind != AttackKind.None; } }
        public static AttackClass Allow(AttackKind kind, string info) { AttackClass a; a.Kind = kind; a.Reason = null; a.Info = info; return a; }
        public static AttackClass Deny(string reason, string info) { AttackClass a; a.Kind = AttackKind.None; a.Reason = reason; a.Info = info; return a; }
    }

    public enum VampirismOutcome { NoHpLoss, NotEquipped, Cooldown, Denied, Healed }

    public struct VampirismResult
    {
        public VampirismOutcome Outcome;
        public AttackKind Kind;
        public int Lost;             // ActualHealthLost
        public int MilliPercent;     // итоговый %, в тысячных долях процента (7500 = 7,5%)
        public int Calculated;       // Floor(Lost * % / 100)
        public int Applied;          // реально добавлено HP
        public bool CooldownStarted;
    }

    /// <summary>Применяет лечение игроку и возвращает, сколько HP реально добавлено (учитывает недостающее здоровье).</summary>
    public delegate int HealApplier(int attackerId, int heal);

    /// <summary>Таблицы и формулы. Проценты хранятся в ТЫСЯЧНЫХ долях процента, чтобы 1,25% было целым числом.</summary>
    public static class VampirismMath
    {
        public const string MetadataKey = "ps_vampirism_level";   // Integer 1..3 (контракт с генератором камней)
        public const int MinLevel = 1, MaxLevel = 3;

        private static readonly int[] MeleeMilli  = { 0, 3000, 5000, 7500 };    // I 3%, II 5%, III 7,5%
        private static readonly int[] RangedMilli = { 0, 1250, 2500, 5000 };    // I 1,25%, II 2,5%, III 5%

        public static bool ValidLevel(int level) { return level >= MinLevel && level <= MaxLevel; }

        public static int Nominal(int level, AttackKind kind)
        {
            if (!ValidLevel(level)) return 0;
            if (kind == AttackKind.Melee) return MeleeMilli[level];
            if (kind == AttackKind.Ranged) return RangedMilli[level];
            return 0;
        }

        /// <summary>
        /// Окончательное правило владельца: действует ТОЛЬКО самый высокий уровень Вампиризма. Дополнительные камни
        /// (в том числе того же уровня) лечение не усиливают, проценты не складываются.
        /// levelsDesc — уровни по убыванию; максимум берётся явно, не по позиции, чтобы порядок массива не влиял на результат.
        /// additionalMilli оставлен в сигнатуре ради совместимости вызовов и всегда 0.
        /// </summary>
        public static int Effective(int[] levelsDesc, AttackKind kind, out int primaryMilli, out int additionalMilli)
        {
            primaryMilli = 0; additionalMilli = 0;
            if (levelsDesc == null || levelsDesc.Length == 0) return 0;
            int best = 0;
            for (int i = 0; i < levelsDesc.Length; i++)
                if (ValidLevel(levelsDesc[i]) && levelsDesc[i] > best) best = levelsDesc[i];
            primaryMilli = Nominal(best, kind);
            return primaryMilli;
        }

        /// <summary>Heal = Floor(lost × percent / 100). Строго вниз, без накопления остатков.</summary>
        public static int Heal(int lost, int milliPercent)
        {
            if (lost <= 0 || milliPercent <= 0) return 0;
            return (int)((long)lost * milliPercent / 100000L);
        }

        public static string Roman(int level)
        {
            switch (level) { case 1: return "I"; case 2: return "II"; case 3: return "III"; default: return "?" + level; }
        }

        public static string Percent(int milli)
        {
            return (milli / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Уровни Вампиризма надетых камней (отсортированы по убыванию, только допустимые 1..3).</summary>
    public sealed class VampirismProfile
    {
        public static readonly VampirismProfile Empty = new VampirismProfile(null);

        public readonly int[] Levels;
        public readonly string Signature;

        public VampirismProfile(IEnumerable<int> raw)
        {
            List<int> list = new List<int>();
            if (raw != null)
                foreach (int l in raw)
                {
                    if (l <= 0) continue;
                    if (!VampirismMath.ValidLevel(l)) { PsLog.WarnOnce("vamp.level." + l, "Вампиризм: недопустимый уровень в metadata (" + l + ") — камень проигнорирован"); continue; }
                    list.Add(l);
                }
            list.Sort(delegate (int a, int b) { return b.CompareTo(a); });
            Levels = list.ToArray();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Levels.Length; i++) { if (i > 0) sb.Append(','); sb.Append(VampirismMath.Roman(Levels[i])); }
            Signature = sb.ToString();
        }

        public bool Any { get { return Levels.Length > 0; } }
        public int Primary { get { return Levels.Length > 0 ? Levels[0] : 0; } }

        public int Milli(AttackKind kind)
        {
            int p, a; return VampirismMath.Effective(Levels, kind, out p, out a);
        }
    }

    public static class Vampirism
    {
        public const double CooldownSeconds = 0.5;       // общий для игрока, ТЗ §7
        public const double MaxProfileAge = 0.75;        // сек: не чаще одного пересчёта экипировки на игрока без тика
        private const double HealLogEvery = 5.0;         // обычный лог лечения — не чаще раза в 5 с на игрока

        /// <summary>Источник времени. Реальное время проекта (Runtime.Now): не зависит от паузы/суток; в тестах подменяется.</summary>
        public static Func<double> Clock = delegate { return Runtime.Now; };
        /// <summary>Применение лечения. Назначает VampirismPatch; в тестах подменяется.</summary>
        public static HealApplier Healer;

        public static int Triggers, ZeroHeals, CooldownIgnored, DeniedHits;
        public static long HealedTotal;

        private sealed class ProfileEntry { public VampirismProfile Profile; public double At; public string Name; }
        private sealed class LogState { public double Last = -1e9; public int Suppressed; public int SuppressedHp; }

        private static readonly Dictionary<int, double> cooldownUntil = new Dictionary<int, double>();
        private static readonly Dictionary<int, ProfileEntry> profiles = new Dictionary<int, ProfileEntry>();
        private static readonly Dictionary<int, LogState> healLog = new Dictionary<int, LogState>();
        private static readonly object gate = new object();

        // ---------------- metadata ----------------

        /// <summary>Уровень Вампиризма камня из metadata (0 — нет). Читает тем же ItemMeta, что и остальной мод.</summary>
        public static int ReadLevel(ItemValue stone)
        {
            try { return ItemMeta.GetInt(stone, VampirismMath.MetadataKey, 0); }
            catch (Exception e) { PsLog.WarnOnce("vamp.meta", "Вампиризм: не удалось прочитать " + VampirismMath.MetadataKey + ": " + e.Message); return 0; }
        }

        // ---------------- экипировка ----------------

        /// <summary>
        /// Необязательная точка подключения: вызывать из Runtime.Tick сразу после Armor.Scan(p) для локального игрока.
        /// Тогда пересчёт при ударе не нужен (профиль уже свежий).
        /// </summary>
        public static void OnEquipmentScanned(object player, IList<EquippedStone> stones)
        {
            try
            {
                List<int> levels = new List<int>();
                if (stones != null)
                    for (int i = 0; i < stones.Count; i++)
                        if (!stones[i].ArmorBroken) { int l = ReadLevel(stones[i].Mod); if (l > 0) levels.Add(l); }
                UpdateEquipment(G.EntityId(player), PlayerName(player), levels);
            }
            catch (Exception e) { PsLog.WarnOnce("vamp.scanned", "Вампиризм: " + e.Message); }
        }

        public static string PlayerName(object player)
        {
            object n = Refl.GetFirst(player, "EntityName", "PlayerDisplayName", "entityName");
            return n == null ? "id" + G.EntityId(player) : Convert.ToString(n, CultureInfo.InvariantCulture);
        }

        public static VampirismProfile UpdateEquipment(int playerId, string name, IEnumerable<int> levels)
        {
            VampirismProfile np = new VampirismProfile(levels);
            string oldSig = "";
            lock (gate)
            {
                ProfileEntry e;
                if (profiles.TryGetValue(playerId, out e)) { oldSig = e.Profile.Signature; e.Profile = np; e.At = Clock(); e.Name = name; }
                else profiles[playerId] = new ProfileEntry { Profile = np, At = Clock(), Name = name };
                if (profiles.Count > 64) PruneLocked(Clock());
            }
            if (oldSig != np.Signature)
            {
                int pr, ad; int total = VampirismMath.Effective(np.Levels, AttackKind.Melee, out pr, out ad);
                int rp, ra; int totalR = VampirismMath.Effective(np.Levels, AttackKind.Ranged, out rp, out ra);
                PsLog.Info("Вампиризм: экипировка игрока " + name + " — " + (np.Any ? "[" + np.Signature + "], основной " + VampirismMath.Roman(np.Primary) +
                    ", ближний " + VampirismMath.Percent(total) + "%, дальний " + VampirismMath.Percent(totalR) + "%" : "камней с Вампиризмом нет"));
            }
            return np;
        }

        /// <summary>Свежий профиль из кэша; если он старше MaxProfileAge (или не известен) — один пересчёт через scan.</summary>
        public static VampirismProfile ProfileFor(int playerId, string name, Func<IList<int>> scan)
        {
            double now = Clock();
            lock (gate)
            {
                ProfileEntry e;
                if (profiles.TryGetValue(playerId, out e) && now - e.At < MaxProfileAge) return e.Profile;
            }
            if (scan == null) return VampirismProfile.Empty;
            return UpdateEquipment(playerId, name, scan());
        }

        // ---------------- обработка удара ----------------

        /// <summary>
        /// Один подходящий удар игрока по цели. before/after — здоровье цели до и после фактического применения урона.
        /// Порядок: фактическая потеря HP → есть Вампиризм → кулдаун → тип атаки → лечение → старт кулдауна.
        /// </summary>
        public static VampirismResult Process(int attackerId, string name, int before, int after,
                                              Func<IList<int>> scanLevels, Func<AttackClass> classify)
        {
            VampirismResult r = new VampirismResult();

            // ActualHealthLost: не больше здоровья цели ДО удара, смерть учитывает только оставшееся здоровье
            int hpAfter = Math.Max(after, 0);
            int lost = before - hpAfter;
            if (lost > before) lost = before;
            if (before <= 0 || lost <= 0)
            {
                r.Outcome = VampirismOutcome.NoHpLoss;
                if (PsLog.Debug) PsLog.Trace("[Vampirism] Player=" + name + " удар без фактического уменьшения HP цели (до=" + before + ", после=" + after + ")");
                return r;
            }
            r.Lost = lost;

            VampirismProfile profile = ProfileFor(attackerId, name, scanLevels);
            if (!profile.Any) { r.Outcome = VampirismOutcome.NotEquipped; return r; }

            double now = Clock();
            lock (gate)
            {
                double until;
                if (cooldownUntil.TryGetValue(attackerId, out until) && now < until)
                {
                    CooldownIgnored++;
                    r.Outcome = VampirismOutcome.Cooldown;
                    if (PsLog.Debug) PsLog.Trace("[Vampirism] Player=" + name + " попадание внутри кулдауна проигнорировано: осталось " +
                        (until - now).ToString("0.000", CultureInfo.InvariantCulture) + " с из " + CooldownSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
                        " (отнято " + lost + " HP, не копится, таймер не продлён)");
                    return r;
                }
            }

            AttackClass cls = classify();
            if (!cls.Allowed)
            {
                DeniedHits++;
                r.Outcome = VampirismOutcome.Denied;
                if (PsLog.Debug) PsLog.Trace("[Vampirism] Player=" + name + " удар не подходит: " + cls.Reason + " | " + cls.Info);
                return r;
            }
            r.Kind = cls.Kind;

            int primary, additional;
            r.MilliPercent = VampirismMath.Effective(profile.Levels, cls.Kind, out primary, out additional);
            r.Calculated = VampirismMath.Heal(lost, r.MilliPercent);

            int applied = 0;
            if (r.Calculated > 0 && Healer != null)
            {
                try { applied = Math.Max(0, Healer(attackerId, r.Calculated)); }
                catch (Exception e) { PsLog.WarnOnce("vamp.heal", "Вампиризм: ошибка применения лечения: " + e); }
            }
            r.Applied = applied;

            // Кулдаун стартует от КАЖДОГО подходящего удара с реальной потерей HP — даже при 0 лечения и полном здоровье.
            lock (gate)
            {
                cooldownUntil[attackerId] = now + CooldownSeconds;
                if (cooldownUntil.Count > 64) PruneLocked(now);
            }
            r.CooldownStarted = true;
            r.Outcome = VampirismOutcome.Healed;

            Triggers++;
            if (applied == 0) ZeroHeals++;
            HealedTotal += applied;
            LogHit(attackerId, name, profile, cls, before, after, lost, primary, additional, r, now);
            return r;
        }

        private static void LogHit(int id, string name, VampirismProfile profile, AttackClass cls, int before, int after,
                                   int lost, int primary, int additional, VampirismResult r, double now)
        {
            if (PsLog.Debug)
            {
                PsLog.Trace("[Vampirism]\nPlayer=" + name +
                    "\nWeaponType=" + cls.Kind +
                    "\nVampirismLevels=" + profile.Signature +
                    "\nPrimaryLevel=" + VampirismMath.Roman(profile.Primary) +
                    "\nPrimaryPercent=" + VampirismMath.Percent(primary) +
                    "\nAdditionalPercent=" + VampirismMath.Percent(additional) +
                    "\nFinalPercent=" + VampirismMath.Percent(r.MilliPercent) +
                    "\nTargetHealthBefore=" + before +
                    "\nTargetHealthAfter=" + after +
                    "\nActualHealthLost=" + lost +
                    "\nCalculatedHeal=" + r.Calculated +
                    "\nAppliedHeal=" + r.Applied +
                    "\nCooldownStarted=" + r.CooldownStarted +
                    "\nCooldownSeconds=" + CooldownSeconds.ToString("0.0", CultureInfo.InvariantCulture) +
                    "\nSource: " + cls.Info);
            }
            if (r.Applied <= 0) return;

            // Обычный лог: факт лечения, но не чаще раза в HealLogEvery на игрока (бой не должен засорять файл)
            LogState st;
            lock (gate) { if (!healLog.TryGetValue(id, out st)) { st = new LogState(); healLog[id] = st; } }
            if (now - st.Last >= HealLogEvery)
            {
                PsLog.Info("Вампиризм: " + name + " +" + r.Applied + " HP (" + (cls.Kind == AttackKind.Melee ? "ближний" : "дальний") + " бой, " +
                    VampirismMath.Percent(r.MilliPercent) + "% от " + lost + " HP)" +
                    (st.Suppressed > 0 ? "; ещё " + st.Suppressed + " срабатываний (+" + st.SuppressedHp + " HP) с прошлой записи" : ""));
                st.Last = now; st.Suppressed = 0; st.SuppressedHp = 0;
            }
            else { st.Suppressed++; st.SuppressedHp += r.Applied; }
        }

        // ---------------- очистка ----------------

        private static void PruneLocked(double now)
        {
            List<int> dead = new List<int>();
            foreach (KeyValuePair<int, double> kv in cooldownUntil) if (kv.Value < now - 30.0) dead.Add(kv.Key);
            foreach (int id in dead) cooldownUntil.Remove(id);
            dead.Clear();
            foreach (KeyValuePair<int, ProfileEntry> kv in profiles) if (now - kv.Value.At > 120.0) dead.Add(kv.Key);
            foreach (int id in dead) { profiles.Remove(id); healLog.Remove(id); }
        }

        /// <summary>Игрок вышел/сущность удалена: забываем его кулдаун, профиль и счётчик лога.</summary>
        public static void ForgetPlayer(int playerId)
        {
            lock (gate) { cooldownUntil.Remove(playerId); profiles.Remove(playerId); healLog.Remove(playerId); }
        }

        public static void ResetSession()
        {
            lock (gate) { cooldownUntil.Clear(); profiles.Clear(); healLog.Clear(); }
        }

        public static int TrackedPlayers { get { lock (gate) return Math.Max(cooldownUntil.Count, profiles.Count); } }
    }
}
