// Тик локального игрока: надетая броня → камни → CVar → XML-бафф. Дёшево: 2 Гц, запись CVar только при изменении.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using PowerStones.Generation;

namespace PowerStones
{
    public static class Runtime
    {
        public const double TickInterval = 0.5;      // сек реального времени
        private static readonly Stopwatch clock = Stopwatch.StartNew();

        /// <summary>Реальное время (не игровое): не зависит от времени суток и паузы игровых часов.</summary>
        public static double Now { get { return clock.Elapsed.TotalSeconds; } }

        private static object player;
        private static double nextTick;
        private static readonly Dictionary<string, float> cvarCache = new Dictionary<string, float>();
        private static int lastLevel = -1;
        private static bool lastHadSp;

        /// <summary>Суммарные эффекты камней локального игрока (обновляется тиком). Читают патчи урона/патронов.</summary>
        public static StoneTotals Local = StoneTotals.Empty;
        public static int TickCount;
        public static int SkillPointsGranted;

        /// <summary>Быстрый опрос служебных предметов «Открыть мешочек» / «Выпить зелье»: 20 раз в секунду, чтобы служебный предмет не мелькал.</summary>
        public const double FastInterval = 0.05;
        private static double nextFast;

        public static void Tick()
        {
            double now = Now;
            if (now >= nextFast)
            {
                nextFast = now + FastInterval;
                try
                {
                    object fp = G.PrimaryPlayer();
                    if (fp != null && !G.IsDead(fp)) PlaceholderSweep.RunServices(fp);
                }
                catch (Exception e) { PsLog.WarnOnce("fasttick", e.ToString()); }
            }
            if (now < nextTick) return;
            nextTick = now + TickInterval;

            object p = G.PrimaryPlayer();
            if (p == null) { if (player != null) ResetSession(); return; }
            if (!ReferenceEquals(p, player)) { ResetSession(); player = p; }
            if (G.IsDead(p)) return;

            TickCount++;
            try
            {
                List<EquippedStone> stones = Armor.Scan(p);
                Vampirism.OnEquipmentScanned(p, stones);
                foreach (EquippedStone s in stones)
                    if (s.ArmorBroken) Armor.Eject(p, s);

                List<StoneRoll> rolls = new List<StoneRoll>();
                foreach (EquippedStone s in stones) if (!s.ArmorBroken) rolls.Add(s.Roll);
                StoneTotals t = rolls.Count == 0 ? StoneTotals.Empty : StoneTotals.From(rolls);

                if (!t.SameAs(Local)) PsLog.Trace("камни на броне: " + t);
                Local = t;

                SyncStats(p, t);
                PlaceholderSweep.Run(p);
                StudyFeedback.Tick(p);
                TrackLevel(p, t);
                NewLife.Housekeeping(p);
                LuckService.Tick(p);
            }
            catch (Exception e) { PsLog.WarnOnce("tick", e.ToString()); }
        }

        private static void ResetSession()
        {
            player = null;
            Local = StoneTotals.Empty;
            cvarCache.Clear();
            lastLevel = -1;
            lastHadSp = false;
            NewLife.ResetSession();
            StudyFeedback.Reset();
            LuckService.Reset();
            Vampirism.ResetSession();
        }

        // ---------------- CVar + бафф ----------------

        public static bool SetCVar(object p, string name, float value)
        {
            object buffs = Refl.Get(p, "Buffs");
            object r;
            return buffs != null && Refl.TryCall(buffs, "SetCustomVar", out r, name, value);
        }

        public static float GetCVar(object p, string name)
        {
            object buffs = Refl.Get(p, "Buffs");
            object r;
            return buffs != null && Refl.TryCall(buffs, "GetCustomVar", out r, name) ? Refl.ToFloat(r) : 0f;
        }

        private static void WriteCVar(object p, string name, float value)
        {
            float cached;
            if (!cvarCache.TryGetValue(name, out cached))
            {
                // первый раз за сессию: сверяемся с тем, что лежит в сейве игрока (мог остаться мусор)
                cached = GetCVar(p, name);
                cvarCache[name] = cached;
            }
            if (Math.Abs(cached - value) < 0.0001f) return;
            if (SetCVar(p, name, value)) cvarCache[name] = value;
        }

        private static void SyncStats(object p, StoneTotals t)
        {
            foreach (string ch in StatChannels.All)
            {
                int v = t.Get(ch);
                for (int bit = 0; bit < StatChannels.Bits; bit++)
                    WriteCVar(p, StatChannels.CVar(ch, bit), ((v >> bit) & 1));
            }

            object buffs = Refl.Get(p, "Buffs");
            if (buffs == null) { PsLog.WarnOnce("buffs", "у игрока нет Buffs"); return; }
            bool has = Refl.CallBool(buffs, "HasBuff", StatChannels.StatsBuff);
            bool needs = t.Any;
            object r;
            if (needs && !has)
            {
                if (!Refl.TryCall(buffs, "AddBuff", out r, StatChannels.StatsBuff))
                    PsLog.WarnOnce("addbuff", "EntityBuffs.AddBuff не найден — статы камней не применятся");
                else PsLog.Trace("бафф " + StatChannels.StatsBuff + " добавлен");
            }
            else if (!needs && has)
            {
                Refl.TryCall(buffs, "RemoveBuff", out r, StatChannels.StatsBuff);
                PsLog.Trace("бафф " + StatChannels.StatsBuff + " снят");
            }
        }

        // ---------------- +1 очко навыка за уровень (ТЗ §9.1) ----------------

        private static void TrackLevel(object p, StoneTotals t)
        {
            object prog = Refl.Get(p, "Progression");
            if (prog == null) return;
            int level = Refl.ToInt(Refl.Get(prog, "Level"), -1);
            if (level < 0) return;

            // Начисляем только за уровни, взятые, пока камень уже был надет на прошлом тике:
            // то, что было до появления эффекта, не начисляется задним числом.
            if (lastLevel >= 0 && lastHadSp && t.ExtraSkillPoint && level > lastLevel)
            {
                int grant = level - lastLevel;
                int sp = Refl.ToInt(Refl.Get(prog, "SkillPoints"));
                if (Refl.TrySet(prog, "SkillPoints", sp + grant))
                {
                    Refl.TrySet(prog, "bProgressionStatsChanged", true);
                    SkillPointsGranted += grant;
                    PsLog.Info("уровень " + lastLevel + " → " + level + ": +" + grant + " очко навыка (камень)");
                }
                else PsLog.WarnOnce("skillpoints", "не удалось записать Progression.SkillPoints");
            }
            lastLevel = level;
            lastHadSp = t.ExtraSkillPoint;
        }
    }

    /// <summary>Звук и подсказка после изучения камня. Всё делает XML-бафф; видит и слышит только сам игрок.</summary>
    public static class StudyFeedback
    {
        public const string BuffName = "buffPowerStoneStudied";
        private static bool pending;

        public static void Request() { pending = true; }
        public static void Reset() { pending = false; }

        /// <summary>Если прошлый бафф ещё висит, сначала снимаем его и добавляем на следующем тике.</summary>
        public static void Tick(object p)
        {
            if (!pending) return;
            object buffs = Refl.Get(p, "Buffs");
            if (buffs == null) return;
            object r;
            if (Refl.CallBool(buffs, "HasBuff", BuffName)) { Refl.TryCall(buffs, "RemoveBuff", out r, BuffName); return; }
            pending = false;
            if (!Refl.TryCall(buffs, "AddBuff", out r, BuffName))
                PsLog.WarnOnce("study.buff", "не удалось добавить " + BuffName);
        }
    }

    /// <summary>«Новая жизнь» (ТЗ §9.2): отмена смерти, 35% макс. HP, КД 200 с реального времени + видимый дебаф.</summary>
    public static class NewLife
    {
        public const float HealthFraction = 0.35f;
        public const double CooldownSeconds = 200.0;
        public const double GraceSeconds = 1.0;     // §15.13: смертельные удары в этом окне после срабатывания тоже гасятся

        // Звук подбирается из списка по реальному наличию в Audio.Manager.audioData. Имя из ТЗ («журнал в книжном
        // контейнере») в референсе не приведено — при желании подставьте своё первым в списке.
        public static readonly string[] SoundCandidates =
            { "quest_objective_complete", "quest_complete", "quest_started", "ui_trader_purchase" };

        private static double readyAt;
        private static double graceUntil;
        public static int Triggered;

        // Таймер КД НЕ сбрасывается при смене объекта игрока (респавн, перезаход): он измеряется реальным временем.
        // Блокировку после перезапуска игры держит сам дебаф, который сохраняется в сейве.
        public static void ResetSession() { graceUntil = 0; }

        public static double RemainingSeconds { get { return Math.Max(0.0, readyAt - Runtime.Now); } }

        public static bool OnCooldown(object p)
        {
            if (Runtime.Now < readyAt) return true;
            object buffs = Refl.Get(p, "Buffs");
            // после перезахода readyAt = 0, но дебаф сохранился в сейве — он тоже блокирует эффект
            return buffs != null && Refl.CallBool(buffs, "HasBuff", StatChannels.NewLifeCooldownBuff);
        }

        /// <summary>true — смерть предотвращена (вызывающий отменяет Kill / урон).</summary>
        public static bool TryActivate(object p)
        {
            double now = Runtime.Now;
            if (now < graceUntil) { EnsureAlive(p); return true; }
            if (OnCooldown(p)) return false;

            int max = MaxHealth(p);
            if (max <= 0) { PsLog.WarnOnce("newlife.maxhp", "не удалось узнать максимальное здоровье — «Новая жизнь» отключена"); return false; }
            if (!SetHealth(p, Math.Max(1, (int)Math.Round(max * HealthFraction)))) return false;

            readyAt = now + CooldownSeconds;
            graceUntil = now + GraceSeconds;
            Triggered++;

            object buffs = Refl.Get(p, "Buffs");
            object r;
            if (buffs == null || !Refl.TryCall(buffs, "AddBuff", out r, StatChannels.NewLifeCooldownBuff))
                PsLog.WarnOnce("newlife.cdbuff", "не удалось добавить видимый дебаф перезарядки");
            PlaySound(p);
            PsLog.Info("«Новая жизнь»: смерть предотвращена, HP " + Math.Round(max * HealthFraction) + "/" + max + ", КД " + CooldownSeconds + " с");
            return true;
        }

        public static void Housekeeping(object p)
        {
            if (readyAt <= 0 || Runtime.Now < readyAt) return;
            object buffs = Refl.Get(p, "Buffs");
            if (buffs != null && Refl.CallBool(buffs, "HasBuff", StatChannels.NewLifeCooldownBuff))
            {
                object r;
                Refl.TryCall(buffs, "RemoveBuff", out r, StatChannels.NewLifeCooldownBuff);   // ровно 200 с реального времени
            }
            readyAt = 0;
        }

        private static int MaxHealth(object p)
        {
            object r;
            if (Refl.TryCall(p, "GetMaxHealth", out r) && r != null) return Refl.ToInt(r);
            object health = Refl.Get(Refl.Get(p, "Stats"), "Health");
            return Refl.ToInt(Refl.Get(health, "Max"));
        }

        private static bool SetHealth(object p, int value)
        {
            if (Refl.TrySet(p, "Health", value)) return true;
            object health = Refl.Get(Refl.Get(p, "Stats"), "Health");
            if (health != null && Refl.TrySet(health, "Value", (float)value)) return true;
            PsLog.WarnOnce("newlife.sethp", "не удалось записать здоровье — «Новая жизнь» не сработала");
            return false;
        }

        private static void EnsureAlive(object p)
        {
            if (Refl.ToInt(Refl.Get(p, "Health")) <= 0) SetHealth(p, 1);
        }

        private static void PlaySound(object p)
        {
            try
            {
                Type manager = Refl.TypeByName("Audio.Manager");
                if (manager == null) { PsLog.WarnOnce("sound.mgr", "Audio.Manager не найден — без звука"); return; }
                System.Collections.IDictionary data = Refl.Get(manager, "audioData") as System.Collections.IDictionary;
                string pick = null;
                foreach (string c in SoundCandidates)
                    if (data == null || data.Contains(c)) { pick = c; break; }
                if (pick == null) { PsLog.WarnOnce("sound.none", "ни один из звуков " + string.Join(",", SoundCandidates) + " не найден в audioData"); return; }
                object r;
                if (!Refl.TryCall(manager, "BroadcastPlay", out r, p, pick))
                    Refl.TryCall(manager, "PlayInsidePlayerHead", out r, pick);
                PsLog.Trace("звук «Новой жизни»: " + pick);
            }
            catch (Exception e) { PsLog.WarnOnce("sound", e.Message); }
        }
    }
}

namespace PowerStones
{
    /// <summary>
    /// Страховка к хуку лута: заготовка камня (предмет без metadata), оказавшаяся в рюкзаке или на поясе игрока,
    /// превращается в камень с полным роллом. Работает, даже если LootContainerOpened не вызывается для мешочков.
    /// В окне лута заготовка видна белой, пока её не взяли; после подбора перекрашивается за ≤0,5 с.
    /// </summary>
    public static class PlaceholderSweep
    {
        public static int Replaced;

        /// <summary>Служебные предметы действий (открыть мешочек, выпить зелье). Вызывается часто (Runtime.FastInterval).</summary>
        public static void RunServices(object p)
        {
            foreach (string holder in new[] { "bag", "inventory" })
            {
                object h = Refl.Get(p, holder);
                if (h == null) continue;
                OpenPouches(p, h, holder);
                DrinkPotions(p, h, holder);
            }
        }

        public static void Run(object p)
        {
            foreach (string holder in new[] { "bag", "inventory" })
            {
                object h = Refl.Get(p, holder);
                if (h == null) continue;
                List<ItemStack> hit = null;
                Action<ItemStack> act = s =>
                {
                    if (s == null || s.IsEmpty() || !StoneState.IsStoneBase(s.itemValue) || StoneMetadata.IsStone(s.itemValue)) return;
                    if (hit == null) hit = new List<ItemStack>();
                    hit.Add(s);
                };
                object r;
                if (!Refl.TryCall(h, "PerformActionOnSlots", out r, act) || hit == null) continue;

                foreach (ItemStack s in hit)
                {
                    // Коллекционер больше не влияет на размер и звёзды (модуль 2): удача и Soft Pity — через контекст игрока
                    // Счётчик Soft Pity считается во ВРЕМЕННОЙ копии и записывается игроку только после успешной замены предмета:
                    // иначе при неудачной записи заготовка осталась бы в рюкзаке и на следующем тике (0,5 с) была бы посчитана повторно.
                    GenerationContext gctx = GenerationContext.ForPlayer(p, GenSource.UnknownStoneStudy, false);
                    ItemStack fresh = StoneItemFactory.CreateRandom(gctx);
                    if (Refl.TrySet(s, "itemValue", fresh.itemValue))
                    {
                        if (gctx.Pity != null) LuckService.PityOf(p).Streak = gctx.Pity.Streak;
                        Replaced++;
                        StudyFeedback.Request();
                        StudyXp.Grant(p);       // 500 опыта за изучение (один раз на каждую заготовку, которую мы заменили)
                        StoneRoll rolled = ReadRoll(fresh.itemValue);
                        PsLog.Info("заготовка в " + holder + " превращена в камень: " + (rolled == null ? "?" : StoneText.DisplayName(rolled)));
                    }
                    else PsLog.WarnOnce("sweep.set", "не удалось записать ItemStack.itemValue — заготовка осталась белой");
                }
                Refl.TryCall(h, holder == "bag" ? "onBackpackChanged" : "CallOnToolbeltChangedInternal", out r);
            }
        }

        /// <summary>
        /// Открытый крафтовый «Мешочек с камнями» оставляет один служебный предмет; он превращается в неизвестные камни в том же слоте,
        /// поэтому дополнительное место не нужно и выдача не может потеряться или задвоиться.
        /// Количество: равномерно от 2 до 5 + число надетых Коллекционеров (каждый поднимает только максимум).
        /// Бонус +1/+2 мешочка зомби сюда НЕ применяется. Излишек сверх стопки (на практике недостижим) уходит игроку/под ноги.
        /// </summary>
        private static void OpenPouches(object player, object h, string holder)
        {
            List<ItemStack> hit = new List<ItemStack>();
            Action<ItemStack> find = s => { if (s != null && !s.IsEmpty() && ActionPatch.IsItem(s.itemValue, "powerStonePouchOpened")) hit.Add(s); };
            object r;
            if (!Refl.TryCall(h, "PerformActionOnSlots", out r, find) || hit.Count == 0) return;
            ItemValue unknown = ItemClass.GetItem(ActionPatch.UnknownItem, false);
            if (unknown == null || unknown.IsEmpty()) return;
            int limit = PouchGrant.StackLimit(unknown);
            foreach (ItemStack s in hit)
            {
                // каждый мешочек стопки — отдельный бросок (Stacknumber мешочка = 1, но цикл безопасен)
                int n = 0, collectors = 0;
                for (int i = 0; i < s.count; i++) n += CraftPouch.Roll(pouchRng, player, out collectors);
                int inSlot = Math.Min(n, limit);
                if (!Refl.TrySet(s, "itemValue", unknown.Clone()))
                {
                    PsLog.Error("мешочек: не удалось заменить служебный предмет, бросок " + n + " отменён (предмет остался в слоте)");
                    CraftPouch.LogResult(player, collectors, n, "Failed:SetItemValue");
                    continue;
                }
                s.count = inSlot;
                string result = "Success";
                if (n > inSlot)
                {
                    int added, dropped;
                    int lost = PouchGrant.GiveToPlayer(player, unknown, n - inSlot, out added, out dropped);
                    result = lost == 0 ? "SuccessOverflow(inventory=" + added + ",dropped=" + dropped + ")" : "LOST:" + lost;
                    if (lost > 0) PsLog.Error("мешочек: потеряно неизвестных камней " + lost);
                }
                CraftPouch.LogResult(player, collectors, n, result);
            }
            Refl.TryCall(h, holder == "bag" ? "onBackpackChanged" : "CallOnToolbeltChangedInternal", out r);
        }

        /// <summary>
        /// «Выпить» зелье удачи (OpenBundle) оставляет служебный предмет powerStoneLuckPotionUsed. Он убирается, а игрок получает бафф.
        /// Если бафф выдать не удалось, служебный предмет остаётся в слоте (зелье не пропадает) и ошибка пишется один раз.
        /// Повторный AddBuff при stack_type=replace только обновляет таймер.
        /// </summary>
        private static void DrinkPotions(object player, object h, string holder)
        {
            List<ItemStack> hit = new List<ItemStack>();
            Action<ItemStack> find = s => { if (s != null && !s.IsEmpty() && ActionPatch.IsItem(s.itemValue, ActionPatch.PotionUsedItem)) hit.Add(s); };
            object r;
            if (!Refl.TryCall(h, "PerformActionOnSlots", out r, find) || hit.Count == 0) return;
            object buffs = Refl.Get(player, "Buffs");
            foreach (ItemStack s in hit)
            {
                if (buffs == null || !Refl.TryCall(buffs, "AddBuff", out r, StoneLuck.PotionBuff))
                {
                    PsLog.WarnOnce("potion.addbuff", "зелье удачи: EntityBuffs.AddBuff(" + StoneLuck.PotionBuff + ") не удался — служебный предмет оставлен в слоте");
                    continue;
                }
                PouchGrant.ClearStack(s);
                PsLog.Info("зелье удачи выпито: бафф " + StoneLuck.PotionBuff + " выдан");
            }
            Refl.TryCall(h, holder == "bag" ? "onBackpackChanged" : "CallOnToolbeltChangedInternal", out r);
        }

        private static readonly Random pouchRng = new Random();

        /// <summary>Совместимость со старым тестом: бросок без Коллекционеров = 2..5.</summary>
        public static int PouchCount(Random rng) { return PouchMath.CraftCount(rng, 0); }

        private static StoneRoll ReadRoll(ItemValue iv)
        {
            StoneRoll roll; StoneMetadata.TryRead(iv, out roll); return roll;
        }
    }
}
