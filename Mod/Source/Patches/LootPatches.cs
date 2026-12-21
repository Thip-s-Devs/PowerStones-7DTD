// Мешочки зомби: замена заготовки камнем с полным роллом, бонусы «Коллекционера», режим stonebag.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PowerStones.Generation;

namespace PowerStones
{
    public static class StoneState
    {
        // stonebag живёт только в пределах мира, где его включили, и не сохраняется.
        private static object bagWorld;
        public static bool BagForced
        {
            get { return bagWorld != null && ReferenceEquals(bagWorld, G.World()); }
            set { bagWorld = value ? G.World() : null; }
        }

        public static string ItemName(ItemValue v)
        {
            if (v == null || v.IsEmpty()) return null;
            object cls = Refl.Get(v, "ItemClass");
            if (cls == null) return null;
            object n;
            if (Refl.TryCall(cls, "GetItemName", out n) && n is string) return (string)n;
            return Refl.Get(cls, "Name") as string;
        }

        private static HashSet<int> stoneTypes;

        /// <summary>Заготовка = предмет одного из трёх камней без metadata. Сравниваем по type (id предмета), а не по имени:
        /// GetItemName() может вернуть локализованное название.</summary>
        public static bool IsStoneBase(ItemValue v)
        {
            if (v == null || v.IsEmpty()) return false;
            if (stoneTypes == null)
            {
                HashSet<int> set = new HashSet<int>();
                foreach (string n in new[] { StoneConfig.ItemNameSmall, StoneConfig.ItemNameMedium, StoneConfig.ItemNameLarge })
                {
                    ItemValue b = ItemClass.GetItem(n, false);
                    if (b != null && !b.IsEmpty()) set.Add(Refl.ToInt(Refl.Get(b, "type"), -1));
                }
                if (set.Count == 0) return IsStoneId(ItemName(v));
                stoneTypes = set;
            }
            return stoneTypes.Contains(Refl.ToInt(Refl.Get(v, "type"), -2));
        }

        public static bool IsStoneId(string name)
        {
            return name != null && (name == StoneConfig.ItemNameSmall || name == StoneConfig.ItemNameMedium || name == StoneConfig.ItemNameLarge);
        }
    }

    public static class LootPatch
    {
        public class LootState
        {
            public object Container;
            public string List;
            public bool FirstOpen;
            public object Opener;
            public object BagArg;      // аргумент типа Bag у LootBagOpened(Bag, Entity, Int32): возможный источник слотов мешка
        }

        public static bool Install(Harmony h)
        {
            Type t = Refl.TypeByName("LootManager");
            if (t == null) { PsLog.Error("не найден LootManager"); return false; }
            bool any = false;
            // ВСЕ перегрузки: для мешочков зомби и для контейнеров мира может вызываться разная
            // Контейнеры мира открываются через LootContainerOpened, а мешки зомби по справочнику 7dtd_kit (00_ATLAS §8.6) —
            // через LootManager.LootBagOpened (вызов из Entity). Патчим оба имени; разбор аргументов в Prefix общий и по рефлексии.
            foreach (MethodInfo m in t.GetMethods(Refl.Any | BindingFlags.DeclaredOnly))
            {
                if (m.Name != "LootContainerOpened" && m.Name != "LootBagOpened") continue;
                string sig = "";
                foreach (ParameterInfo p in m.GetParameters()) sig += p.ParameterType.Name + " ";
                if (Hooks.Patch(m, typeof(LootPatch), "Prefix", "Postfix")) { any = true; PsLog.Info("лут-патч: LootManager." + m.Name + "(" + sig.Trim() + ")"); }
            }
            if (!any) PsLog.Error("не найден LootManager.LootContainerOpened");
            return any;
        }

        // __args вместо имён параметров: тип контейнера менялся между версиями.
        public static void Prefix(object[] __args, out LootState __state)
        {
            __state = null;
            try
            {
                LootState st = null;
                object opener = null;
                if (PsLog.Debug)
                {
                    string types = "";
                    foreach (object a in __args) types += (a == null ? "null" : a.GetType().Name) + " ";
                    PsLog.Trace("LootContainerOpened аргументы: " + types);
                }
                // Целое число (id открывшего) идёт ПОСЛЕДНИМ аргументом LootBagOpened(Bag, Entity, Int32), поэтому игрока
                // определяем до разбора контейнера — иначе в логе всегда «открыл игрок=False».
                object bagArg = null;
                foreach (object arg in __args)
                {
                    if (arg is int && opener == null)
                    {
                        object e = G.Entity((int)arg);
                        if (G.IsPlayer(e)) opener = e;
                    }
                    else if (arg != null && bagArg == null && arg.GetType().Name == "Bag") bagArg = arg;
                }
                // Два прохода: сначала аргумент с именем списка (мешок-сущность), и только если такого нет — любой с ItemStack[] items.
                for (int pass = 0; pass < 2 && st == null; pass++)
                foreach (object arg in __args)
                {
                    if (arg is int) continue;
                    object list;
                    if (st != null || arg == null || arg is int) continue;
                    // контейнер = аргумент с lootListName ИЛИ хотя бы с ItemStack[] items
                    if (!ReadListName(arg, out list))
                    {
                        if (pass == 0 || !(Refl.Get(arg, "items") is ItemStack[])) continue;
                        list = "?";
                    }
                    bool touched;
                    bool known = LootItems.TryTouched(arg, out touched);
                    bool firstOpen = known && !touched;
                    if (!known && Refl.IsA(arg, "Entity"))
                    {
                        // Мешок зомби — сущность (EntityLootContainer), признака bTouched у неё нет (подтверждено логом игры), а
                        // LootBagOpened вызывается при КАЖДОМ открытии. «Первое открытие» = первый раз, когда мы видим эту сущность
                        // в текущем сеансе игры; повторные открытия того же мешка ничего не добавляют (иначе принудительный камень
                        // stonebag и прочее набирались по камню за каждое открытие).
                        firstOpen = FirstSight(arg);
                        PsLog.WarnOnce("loot.touched.entity", "лут: у " + arg.GetType().Name + " нет bTouched — «первое открытие» определяется один раз на сущность за сеанс");
                    }
                    else if (!known) PsLog.WarnOnce("loot.touched", "у контейнера нет признака «уже открывали» (bTouched) — бонус Коллекционера для этого контейнера не сработает");
                    st = new LootState { Container = arg, List = Convert.ToString(list), FirstOpen = firstOpen, BagArg = bagArg };
                    PsLog.Trace("открытие '" + st.List + "', первое=" + st.FirstOpen);
                    ZombiePouch.NoteOpen(st.List, arg.GetType().Name, st.FirstOpen, opener != null);
                }
                if (st == null) { PsLog.Trace("открытие: среди аргументов нет контейнера с lootListName"); return; }
                st.Opener = opener ?? G.PrimaryPlayer();
                __state = st;
            }
            catch (Exception e) { PsLog.Error("LootPrefix: " + e); }
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> seenEntities =
            new System.Runtime.CompilerServices.ConditionalWeakTable<object, object>();

        /// <summary>true только при первом обращении к этому объекту; дальше false (слабые ссылки: мешок удалён — запись исчезает).</summary>
        public static bool FirstSight(object entity)
        {
            lock (seenEntities)
            {
                object ignored;
                if (seenEntities.TryGetValue(entity, out ignored)) return false;
                seenEntities.Add(entity, entity);
                return true;
            }
        }

        /// <summary>Имя списка лута у контейнера/мешка: основное поле и запасные имена (мешок-сущность может хранить его иначе).</summary>
        public static bool ReadListName(object arg, out object list)
        {
            foreach (string n in new[] { "lootListName", "LootListName", "lootListOnDeath", "LootListOnDeath", "lootList" })
            {
                object v;
                if (Refl.TryGet(arg, n, out v) && v is string && !string.IsNullOrEmpty((string)v)) { list = v; return true; }
            }
            list = null;
            return false;
        }

        /// <summary>Bag из аргументов — это рюкзак/пояс самого игрока? Тогда в нём нельзя искать «слоты мешка».</summary>
        private static bool IsPlayersOwn(object player, object bag)
        {
            if (player == null) return false;
            return ReferenceEquals(Refl.Get(player, "bag"), bag) || ReferenceEquals(Refl.Get(player, "inventory"), bag);
        }

        public static void Postfix(LootState __state)
        {
            if (__state == null) { PsLog.Trace("LootContainerOpened: контейнер среди аргументов не опознан"); return; }
            try { Fill(__state); }
            catch (Exception e) { PsLog.Error("генерация в мешочке: " + e); }
        }

        private static readonly HashSet<string> reported = new HashSet<string>();

        private static void Fill(LootState state)
        {
            string how;
            IList items = LootItems.Find(state.Container, out how);
            string typeName = state.Container.GetType().Name;
            if (items == null && state.BagArg != null && !IsPlayersOwn(state.Opener, state.BagArg))
            {
                items = LootItems.Find(state.BagArg, out how);      // слоты мешка могут лежать в аргументе Bag
                if (items != null) how = "аргумент Bag: " + how;
            }
            if (items == null)
            {
                bool first;
                lock (reported) first = reported.Add("none." + typeName);
                if (first) PsLog.Error("у контейнера нет массива ItemStack: " + LootItems.Describe(state.Container));
                // бонус Коллекционера не требует слотов контейнера: при необходимости камни уйдут сразу игроку
                ZombiePouch.Apply(state.Container, null, state.List, state.FirstOpen, state.Opener);
                return;
            }
            lock (reported) { if (reported.Add("found." + typeName + "." + how)) PsLog.Info("слоты контейнера " + typeName + " найдены: " + how); }
            if (PsLog.Debug)
            {
                int n = 0, bases = 0;
                foreach (object o in items) { ItemStack x = o as ItemStack; if (x != null && !x.IsEmpty()) { n++; if (StoneState.IsStoneBase(x.itemValue)) bases++; } }
                PsLog.Trace("'" + state.List + "': предметов " + n + ", заготовок камня " + bases);
            }

            // Коллекционер больше НЕ влияет на размер и звёзды (за качество отвечает Stoneluck): заготовка роллится без него.
            bool changed = false, hasStone = false;
            for (int i = 0; i < items.Count; i++)
            {
                ItemStack s = items[i] as ItemStack;
                if (s == null || s.IsEmpty()) continue;
                if (StoneMetadata.IsStone(s.itemValue)) { hasStone = true; continue; }      // уже роллованный не трогаем
                if (!StoneState.IsStoneBase(s.itemValue)) continue;                         // не наша заготовка

                // Коллекционер не влияет на размер/звёзды (решение модуля 2); качество задают Stoneluck и Soft Pity.
                items[i] = StoneItemFactory.CreateRandom(state.Opener != null
                    ? GenerationContext.ForPlayer(state.Opener, GenSource.LootContainer)
                    : GenerationContext.Legacy());
                changed = hasStone = true;
                PsLog.Trace("слот " + i + ": заготовка заменена: " + StoneMetadata.Snapshot(((ItemStack)items[i]).itemValue));
            }

            bool isBag = ZombiePouch.IsZombieBagList(state.List);
            bool hasUnknown = false;
            for (int i = 0; i < items.Count && !hasUnknown; i++)
            { ItemStack x = items[i] as ItemStack; if (x != null && !x.IsEmpty() && ActionPatch.IsItem(x.itemValue, ActionPatch.UnknownItem)) hasUnknown = true; }
            if (!hasStone && !hasUnknown && isBag && StoneState.BagForced && state.FirstOpen)
            {
                int slot = -1;
                for (int i = 0; i < items.Count; i++) { ItemStack x = items[i] as ItemStack; if (x == null || x.IsEmpty()) { slot = i; break; } }
                if (slot < 0) slot = items.Count - 1;
                if (slot >= 0)
                {
                    ItemValue unknown = ItemClass.GetItem("powerStoneUnknown", false);
                    if (unknown == null || unknown.IsEmpty()) return;
                    items[slot] = new ItemStack(unknown.Clone(), 1);
                    changed = true;
                    PsLog.Trace("stonebag: камень добавлен в слот " + slot);
                }
            }

            // «Коллекционер камней»: +1 / +2 неизвестных камня к базовому содержимому мешочка зомби (после stonebag, чтобы стакаться с ним).
            changed |= ZombiePouch.Apply(state.Container, items, state.List, state.FirstOpen, state.Opener);

            if (!changed) { PsLog.Trace(state.List + ": без изменений"); return; }
            object ignored;
            Refl.TryCall(state.Container, "SetModified", out ignored);
        }
    }

    /// <summary>
    /// Шанс мешочка при смерти зомби. stonebag (100 %) и бафф «Шанс выпадения мешочков»: относительный множитель
    /// 1 + эффективный бонус / 100 к уже существующему шансу lootDropProb (сам базовый шанс не меняется).
    /// Старое «Коллекционер ×1.25» удалено: Коллекционер на шанс самого мешочка не влияет.
    /// </summary>
    public static class BagDropPatch
    {
        public sealed class BagState
        {
            public int Id;
            public float Orig;
            public bool Changed;
        }

        // Защита от двойного применения: dropItemOnDeath может вызываться через несколько пропатченных перегрузок.
        // Запись старше StaleSeconds считается брошенной (исключение внутри оригинального метода — Postfix не выполняется).
        private static readonly Dictionary<int, double> active = new Dictionary<int, double>();
        private const double StaleSeconds = 5.0;
        private static string lastLogged;

        private static bool Enter(int id)
        {
            lock (active)
            {
                double t;
                if (active.TryGetValue(id, out t) && Runtime.Now - t < StaleSeconds) return false;
                active[id] = Runtime.Now;
                return true;
            }
        }

        private static void Exit(int id) { lock (active) active.Remove(id); }

        public static bool Install(Harmony h)
        {
            Type alive = Refl.TypeByName("EntityAlive");
            if (alive == null || AccessTools.Field(alive, "lootDropProb") == null)
            { PsLog.Error("EntityAlive.lootDropProb не найден — stonebag и «Шанс выпадения мешочков» недоступны"); return false; }

            bool any = false;
            foreach (MethodInfo m in Hooks.Declared("EntityAlive", "dropItemOnDeath", "DropItemOnDeath"))
                any |= Hooks.Patch(m, typeof(BagDropPatch), "Prefix", "Postfix");
            if (!any) PsLog.Error("не найден EntityAlive.dropItemOnDeath — используйте 'stonebag spawn'");
            return any;
        }

        public static void Prefix(object __instance, out BagState __state)
        {
            __state = null;
            try
            {
                if (!G.IsZombie(__instance)) return;
                FieldInfo f = AccessTools.Field(__instance.GetType(), "lootDropProb");
                if (f == null) return;
                int id = G.EntityId(__instance);
                if (!Enter(id)) { PsLog.Trace("мешочек: повторный вызов dropItemOnDeath для сущности " + id + " — множитель второй раз не применяется"); return; }

                BagState st = new BagState { Id = id, Orig = (float)Convert.ChangeType(f.GetValue(__instance), typeof(float)) };
                __state = st;

                if (StoneState.BagForced)
                {
                    f.SetValue(__instance, Convert.ChangeType(1f, f.FieldType));
                    st.Changed = true;
                    PsLog.Trace("stonebag: " + __instance.GetType().Name + " LootDropProb " + st.Orig + " -> 1");
                    return;
                }

                if (st.Orig <= 0f) return;
                object killer = Hooks.KillerOf(__instance);
                if (killer == null) return;                                    // бонус только если зомби добил игрок

                PouchModifiers mods = PouchBonuses.Read(killer);
                double eff = mods.EffectiveBagBonus;
                if (eff <= 0.0) return;                                        // нет бафа — шанс не трогаем вовсе
                double final = PouchMath.FinalChance(st.Orig, eff, 1.0);
                if (final == st.Orig) return;
                f.SetValue(__instance, Convert.ChangeType(final, f.FieldType));
                st.Changed = true;

                string player = PouchLog.PlayerName(killer);
                string key = player + "|" + PouchLog.N(mods.RawBagBonus) + "|" + PouchLog.N(final);
                if (key != lastLogged)     // обычный лог — только при смене параметров, чтобы не спамить на каждом зомби
                {
                    lastLogged = key;
                    PsLog.Info("«Шанс выпадения мешочков»: игрок " + player + ", сумма +" + PouchLog.N(mods.RawBagBonus) + "%, эффективно +" +
                               PouchLog.N(eff) + "%, шанс мешочка " + PouchLog.N(st.Orig * 100.0) + "% -> " + PouchLog.N(final * 100.0) + "%");
                }
                PouchLog.DebugBlock("Pouch",
                    "Player=" + player + "\n" +
                    "PouchType=Zombie\n" +
                    "CollectorCount=" + mods.CollectorCount + "\n" +
                    "BaseBagDropChance=" + PouchLog.N(st.Orig * 100.0) + "\n" +
                    "RawBagBonus=" + PouchLog.N(mods.RawBagBonus) + "\n" +
                    "EffectiveBagBonus=" + PouchLog.N(eff) + "\n" +
                    "FinalBagDropChance=" + PouchLog.N(final * 100.0));
            }
            catch (Exception e) { PsLog.WarnOnce("bagdrop", e.ToString()); }
        }

        public static void Postfix(object __instance, BagState __state)
        {
            if (__state == null) return;
            try
            {
                if (__state.Changed)
                {
                    FieldInfo f = AccessTools.Field(__instance.GetType(), "lootDropProb");
                    f.SetValue(__instance, Convert.ChangeType(__state.Orig, f.FieldType));
                }
            }
            catch (Exception e) { PsLog.WarnOnce("bagdrop.restore", e.Message); }
            finally { Exit(__state.Id); }
        }
    }
}
