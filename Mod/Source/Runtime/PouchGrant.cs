// Выдача дополнительных неизвестных камней без потерь и дублей + поиск массива предметов у контейнера лута.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace PowerStones
{
    /// <summary>
    /// Поиск массива ItemStack у контейнера лута. В игре из лога: контейнер приходит как TEFeatureStorage, и поля «items» у него нет
    /// («у контейнера (TEFeatureStorage) нет items типа ItemStack[]»), поэтому ищем любой член типа ItemStack[] / List&lt;ItemStack&gt;,
    /// сначала у самого объекта, затем во вложенных полях (глубина 2). Найденный путь пишется в лог один раз.
    /// </summary>
    public static class LootItems
    {
        private const int MaxDepth = 2;

        public static IList Find(object container, out string path)
        {
            path = null;
            if (container == null) return null;
            IList direct = AsStacks(Refl.Get(container, "items"));
            if (direct != null) { path = "items"; return direct; }
            List<object> visited = new List<object>();
            return Search(container, 0, "", visited, out path);
        }

        private static IList Search(object obj, int depth, string prefix, List<object> visited, out string path)
        {
            path = null;
            if (obj == null) return null;
            foreach (object v in visited) if (ReferenceEquals(v, obj)) return null;
            visited.Add(obj);

            Type type = obj.GetType();
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(Refl.Any | BindingFlags.DeclaredOnly))
                {
                    if (f.IsStatic || !IsStackList(f.FieldType)) continue;
                    IList l = AsStacks(SafeGet(f, obj));
                    if (l != null) { path = prefix + f.Name; return l; }
                }
                foreach (PropertyInfo p in t.GetProperties(Refl.Any | BindingFlags.DeclaredOnly))
                {
                    if (p.GetIndexParameters().Length != 0 || !p.CanRead || !IsStackList(p.PropertyType)) continue;
                    IList l = AsStacks(SafeGet(p, obj));
                    if (l != null) { path = prefix + p.Name; return l; }
                }
            }
            if (depth >= MaxDepth) return null;
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(Refl.Any | BindingFlags.DeclaredOnly))
                {
                    if (f.IsStatic || !IsGameReference(f.FieldType) || IsForbidden(f.FieldType)) continue;
                    object child = SafeGet(f, obj);
                    if (child == null) continue;
                    IList l = Search(child, depth + 1, prefix + f.Name + ".", visited, out path);
                    if (l != null) return l;
                }
            }
            return null;
        }

        private static bool IsStackList(Type t)
        {
            if (t == typeof(ItemStack[])) return true;
            return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) && t.GetGenericArguments()[0] == typeof(ItemStack);
        }

        /// <summary>
        /// Не заходим в World, GameManager и сущности: из лога игры поиск слотов у EntityLootContainer ушёл по пути
        /// world.m_LocalPlayerEntity.itemsOnEnterGame — это вещи самого игрока, а не мешка.
        /// </summary>
        private static bool IsForbidden(Type t)
        {
            for (Type x = t; x != null && x != typeof(object); x = x.BaseType)
                if (x.Name == "World" || x.Name == "GameManager" || x.Name == "Entity" || x.Name == "ChunkCluster" || x.Name == "XUi") return true;
            return false;
        }

        private static bool IsGameReference(Type t)
        {
            if (t.IsPrimitive || t.IsEnum || t.IsValueType || t.IsArray || t == typeof(string)) return false;
            string ns = t.Namespace ?? "";
            return !(ns.StartsWith("System") || ns.StartsWith("UnityEngine") || ns.StartsWith("HarmonyLib"));
        }

        private static object SafeGet(MemberInfo m, object target)
        {
            try
            {
                FieldInfo f = m as FieldInfo;
                if (f != null) return f.GetValue(target);
                return ((PropertyInfo)m).GetValue(target, null);
            }
            catch (Exception) { return null; }
        }

        public static IList AsStacks(object o)
        {
            ItemStack[] a = o as ItemStack[];
            if (a != null) return a;
            IList l = o as IList;
            if (l != null && l.GetType().IsGenericType && l.GetType().GetGenericArguments()[0] == typeof(ItemStack)) return l;
            return null;
        }

        /// <summary>Перечень членов контейнера для диагностики (один раз в лог, когда массив не найден).</summary>
        public static string Describe(object container)
        {
            StringBuilder sb = new StringBuilder();
            int n = 0;
            for (Type t = container.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(Refl.Any | BindingFlags.DeclaredOnly))
                    if (n++ < 40) sb.Append(t.Name).Append('.').Append(f.Name).Append(':').Append(f.FieldType.Name).Append("; ");
                foreach (PropertyInfo p in t.GetProperties(Refl.Any | BindingFlags.DeclaredOnly))
                    if (n++ < 40) sb.Append(t.Name).Append('.').Append(p.Name).Append(':').Append(p.PropertyType.Name).Append("; ");
            }
            return container.GetType().Name + " { " + sb + "}";
        }

        /// <summary>«Контейнер уже открывали» (bTouched). Запасные имена на случай переименования.</summary>
        public static bool TryTouched(object container, out bool touched)
        {
            touched = false;
            foreach (string n in new[] { "bTouched", "IsTouched", "isTouched", "touched", "Touched" })
            {
                object v;
                if (Refl.TryGet(container, n, out v) && v is bool) { touched = (bool)v; return true; }
            }
            return false;
        }
    }

    /// <summary>
    /// Мультиплеер: награду выдаёт ТОЛЬКО сторона, про которую достоверно известно, что она серверная
    /// (выделенный сервер, хост или одиночная игра: ConnectionManager.Instance.IsServer == true).
    /// Если определить сторону не удалось, выдачи НЕТ (раньше возвращалось true — клиент и сервер могли выдать награду оба).
    /// Невозможность определить сторону пишется в лог как ошибка при первой проверке и видна в Describe().
    /// </summary>
    public static class PouchAuthority
    {
        /// <summary>Источник ответа: true/false — сторона определена, null — определить не удалось. Подменяется в тестах.</summary>
        public static Func<bool?> ServerProbe = ReflectionProbe;

        private static string lastDescription = "не проверялась";
        public static string Describe() { return lastDescription; }

        private static bool? ReflectionProbe()
        {
            object cm = Refl.Get(Refl.TypeByName("ConnectionManager"), "Instance");
            object isServer;
            if (cm != null && Refl.TryGet(cm, "IsServer", out isServer) && isServer is bool) return (bool)isServer;
            return null;
        }

        public static bool IsAuthoritative()
        {
            bool? v;
            try { v = ServerProbe(); }
            catch (Exception e) { v = null; PsLog.WarnOnce("pouch.authority.ex", "PouchAuthority: " + e.Message); }
            if (v.HasValue)
            {
                string d = v.Value ? "серверная сторона (IsServer=true): награды выдаются здесь" : "клиент (IsServer=false): награды не выдаются, их выдаёт сервер";
                if (d != lastDescription) { lastDescription = d; PsLog.Info("PouchAuthority: " + d); }
                return v.Value;
            }
            lastDescription = "НЕ ОПРЕДЕЛЕНА (ConnectionManager.Instance.IsServer недоступен): награды не выдаются";
            PsLog.WarnOnce("pouch.authority", "PouchAuthority: не удалось определить серверную сторону (ConnectionManager.Instance.IsServer) — " +
                           "бонус Коллекционера для мешочков зомби НЕ выдаётся, чтобы не выдать награду дважды (клиент + сервер). Проверьте имя API в вашей версии игры.");
            return false;
        }
    }

    /// <summary>Выдача неизвестных камней. Инвариант: выдано + брошено + потеряно = запрошено, «потеряно» должно быть 0.</summary>
    public static class PouchGrant
    {
        public const int DefaultStackLimit = 100;      // Stacknumber у powerStoneUnknown (Config/items.xml)

        public static int StackLimit(ItemValue v)
        {
            try
            {
                object sn = Refl.Get(Refl.Get(v, "ItemClass"), "Stacknumber");
                object val = Refl.Get(sn, "Value") ?? sn;
                int n = Refl.ToInt(val, 0);
                if (n > 0) return n;
            }
            catch (Exception) { }
            return DefaultStackLimit;
        }

        /// <summary>
        /// Кладёт n единиц в слоты: сначала на неполные стопки того же предмета (стак с уже лежащими камнями),
        /// затем в пустые слоты. Возвращает, сколько НЕ поместилось.
        /// </summary>
        public static int AddToSlots(IList slots, ItemValue proto, Func<ItemValue, bool> isSame, int n, int stackLimit)
        {
            int left = n;
            if (slots == null || left <= 0) return left;
            for (int i = 0; i < slots.Count && left > 0; i++)
            {
                ItemStack s = slots[i] as ItemStack;
                if (s == null || s.IsEmpty() || !isSame(s.itemValue)) continue;
                int room = stackLimit - s.count;
                if (room <= 0) continue;
                int add = Math.Min(room, left);
                s.count += add;
                left -= add;
            }
            for (int i = 0; i < slots.Count && left > 0; i++)
            {
                ItemStack s = slots[i] as ItemStack;
                if (s != null && !s.IsEmpty()) continue;
                int add = Math.Min(stackLimit, left);
                slots[i] = new ItemStack(proto.Clone(), add);
                left -= add;
            }
            return left;
        }

        /// <summary>Опустошает слот на месте: ItemValue.None и count 0 (ItemStack.IsEmpty() после этого true).</summary>
        public static void ClearStack(ItemStack s)
        {
            object none = Refl.Get(Refl.TypeByName("ItemValue"), "None");
            ItemValue nv = none as ItemValue;
            if (nv != null) Refl.TrySet(s, "itemValue", nv.Clone());
            s.count = 0;
        }

        /// <summary>Убирает до n единиц предмета из ячеек (с конца). Возвращает, сколько убрано.</summary>
        public static int RemoveFromSlots(IList slots, Func<ItemValue, bool> isSame, int n)
        {
            if (slots == null || n <= 0) return 0;
            int left = n;
            for (int i = slots.Count - 1; i >= 0 && left > 0; i--)
            {
                ItemStack s = slots[i] as ItemStack;
                if (s == null || s.IsEmpty() || !isSame(s.itemValue)) continue;
                int take = Math.Min(left, s.count);
                s.count -= take; left -= take;
                if (s.count <= 0) ClearStack(s);
            }
            return n - left;
        }

        /// <summary>
        /// Сливает все стопки одного предмета в первую (после загрузки лута один и тот же предмет может лежать в разных ячейках).
        /// Возвращает общее количество; changed=true, если слияние что-то изменило.
        /// </summary>
        public static int Consolidate(IList slots, Func<ItemValue, bool> isSame, int stackLimit, out bool changed)
        {
            changed = false;
            if (slots == null) return 0;
            ItemStack first = null; int total = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                ItemStack s = slots[i] as ItemStack;
                if (s == null || s.IsEmpty() || !isSame(s.itemValue)) continue;
                total += s.count;
                if (first == null) { first = s; continue; }
                int room = stackLimit - first.count;
                int move = Math.Min(room, s.count);
                if (move <= 0) continue;
                first.count += move; s.count -= move; changed = true;
                if (s.count <= 0) ClearStack(s);
            }
            return total;
        }

        /// <summary>
        /// Выдаёт n единиц игроку по одной (однозначная семантика AddItem); что не влезло — одной стопкой под ноги.
        /// Возвращает потерянное количество (должно быть 0).
        /// </summary>
        public static int GiveUnits(ItemValue proto, int n, Func<ItemStack, bool> tryAdd, Func<ItemStack, bool> tryDrop, out int added, out int dropped)
        {
            added = 0; dropped = 0;
            int left = n;
            while (left > 0 && tryAdd != null && tryAdd(new ItemStack(proto.Clone(), 1))) { added++; left--; }
            if (left > 0 && tryDrop != null && tryDrop(new ItemStack(proto.Clone(), left))) { dropped = left; left = 0; }
            return left;
        }

        /// <summary>Игровая выдача: локальному игроку — в рюкзак/пояс; удалённому клиенту (с сервера) или при полном инвентаре — под ноги.</summary>
        public static int GiveToPlayer(object player, ItemValue proto, int n, out int added, out int dropped)
        {
            bool local = G.IsLocalPlayer(player);
            return GiveUnits(proto, n,
                st => local && TryAdd(player, st),
                st => Armor.DropAtFeet(player, st),
                out added, out dropped);
        }

        private static bool TryAdd(object player, ItemStack stack) { return TryAddVerified(player, stack); }

        /// <summary>Сколько предметов этого типа лежит в хранилище (рюкзак/пояс). -1 — посчитать нельзя.</summary>
        public static int CountOf(object holder, int itemType)
        {
            if (holder == null) return -1;
            int n = 0;
            Action<ItemStack> count = s => { if (s != null && !s.IsEmpty() && s.itemValue.type == itemType) n += s.count; };
            object r;
            return Refl.TryCall(holder, "PerformActionOnSlots", out r, count) ? n : -1;
        }

        /// <summary>
        /// Кладёт стопку в рюкзак/пояс и подтверждает результат ПОДСЧЁТОМ предметов до и после — а не возвращаемым значением AddItem,
        /// чьи тип и смысл зависят от версии игры. Если посчитать нельзя, успехом считается только явный bool true;
        /// «ничего не вернулось» или значение другого типа успехом НЕ считается (тогда вызывающий выбросит предмет под ноги).
        /// </summary>
        public static bool TryAddVerified(object player, ItemStack stack)
        {
            if (stack == null || stack.IsEmpty()) return false;
            int type = stack.itemValue.type, want = stack.count;
            foreach (string holder in new[] { "bag", "inventory" })
            {
                object h = Refl.Get(player, holder);
                if (h == null) continue;
                int before = CountOf(h, type);
                object r;
                if (!Refl.TryCall(h, "AddItem", out r, stack)) continue;
                int after = CountOf(h, type);
                if (before >= 0 && after >= 0)
                {
                    if (after - before >= want) return true;
                    if (after > before) PsLog.Error("выдача: " + holder + ".AddItem принял только " + (after - before) + " из " + want + " — остаток будет брошен под ноги");
                    continue;
                }
                if (r is bool) { if ((bool)r) return true; continue; }
                PsLog.WarnOnce("grant.unconfirmed", "выдача: " + holder + ".AddItem вернул " + (r == null ? "null" : r.GetType().Name) +
                               ", а подсчёт предметов недоступен — успех не подтверждён, предмет будет брошен под ноги");
            }
            return false;
        }
    }
}
