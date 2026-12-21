// Чтение камней, установленных в надетую броню, и возврат камня при поломке брони.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using PowerStones.Generation;

namespace PowerStones
{
    public sealed class EquippedStone
    {
        public int Slot;            // индекс слота экипировки
        public object Armor;        // ItemValue брони
        public int ModIndex;        // индекс в Armor.Modifications
        public ItemValue Mod;       // ItemValue камня
        public StoneRoll Roll;
        public bool ArmorBroken;
    }

    public static class Armor
    {
        // ---------------- надетые предметы ----------------

        public static string SlotsStrategy = "-";

        /// <summary>ItemValue всех слотов экипировки игрока (индекс = слот; пустые тоже).</summary>
        public static List<object> EquipmentSlots(object player)
        {
            List<object> list = new List<object>();
            object eq = Refl.Get(player, "equipment");
            if (eq == null) { SlotsStrategy = "нет поля equipment"; PsLog.WarnOnce("equipment", "у игрока не найдено поле equipment"); return list; }

            // 1) GetSlotCount()/SlotCount + GetSlotItem(i)
            object count;
            bool haveCount = Refl.TryCall(eq, "GetSlotCount", out count) && count is int;
            if (!haveCount) { count = Refl.Get(eq, "SlotCount") ?? Refl.Get(eq, "Count") ?? Refl.Get(eq, "Length"); haveCount = count is int; }
            if (haveCount)
            {
                int n = (int)count;
                object probe;
                if (Refl.TryCall(eq, "GetSlotItem", out probe, 0))
                {
                    for (int i = 0; i < n; i++) { object item; Refl.TryCall(eq, "GetSlotItem", out item, i); list.Add(item); }
                    SlotsStrategy = "GetSlotItem x" + n;
                    return list;
                }
            }
            // 2) методы, возвращающие набор ItemValue
            foreach (string m in new[] { "GetItems", "GetSlots", "GetEquipment" })
            {
                object r;
                if (Refl.TryCall(eq, m, out r) && r is IEnumerable)
                {
                    foreach (object o in (IEnumerable)r) list.Add(o);
                    SlotsStrategy = m + "()";
                    return list;
                }
            }
            // 3) поле/свойство ItemValue[] или List<ItemValue>
            for (Type t = eq.GetType(); t != null; t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(Refl.Any | BindingFlags.DeclaredOnly))
                    if (f.FieldType == typeof(ItemValue[]) || f.FieldType == typeof(List<ItemValue>))
                    {
                        IEnumerable arr = f.GetValue(eq) as IEnumerable;
                        if (arr != null) { foreach (object v in arr) list.Add(v); SlotsStrategy = "поле " + f.Name; return list; }
                    }
                foreach (PropertyInfo pr in t.GetProperties(Refl.Any | BindingFlags.DeclaredOnly))
                    if (pr.GetIndexParameters().Length == 0 && (pr.PropertyType == typeof(ItemValue[]) || pr.PropertyType == typeof(List<ItemValue>)))
                    {
                        IEnumerable arr = pr.GetValue(eq, null) as IEnumerable;
                        if (arr != null) { foreach (object v in arr) list.Add(v); SlotsStrategy = "свойство " + pr.Name; return list; }
                    }
            }
            SlotsStrategy = "НЕ НАЙДЕНО (тип " + eq.GetType().Name + ")";
            PsLog.WarnOnce("equipment.slots", "не удалось прочитать слоты экипировки, тип " + eq.GetType().Name + " — выполните 'stonetype " + eq.GetType().Name + "'");
            return list;
        }

        /// <summary>Подробный дамп для stonefx: слоты, броня, моды, наличие metadata камня.</summary>
        public static List<string> Dump(object player)
        {
            List<string> lines = new List<string>();
            List<object> slots = EquipmentSlots(player);
            lines.Add("экипировка: стратегия «" + SlotsStrategy + "», слотов " + slots.Count);
            for (int s = 0; s < slots.Count; s++)
            {
                object armor = slots[s];
                if (IsEmpty(armor)) continue;
                string name = StoneState.ItemName(armor as ItemValue) ?? "?";
                List<ItemValue> mods = ModsOf(armor);
                string info = "  слот " + s + ": " + name + ", слотов модов " + mods.Count;
                for (int m = 0; m < mods.Count; m++)
                {
                    ItemValue mod = mods[m];
                    if (mod == null || mod.IsEmpty()) continue;
                    info += "\n      мод[" + m + "] " + (StoneState.ItemName(mod) ?? "?") + ", metadata камня: " + StoneMetadata.IsStone(mod) + ", база камня: " + StoneState.IsStoneBase(mod);
                }
                lines.Add(info + (IsBroken(armor) ? "  [сломана]" : ""));
            }
            return lines;
        }

        /// <summary>Моды брони. В этой версии: ModificationCount + GetModification(i); запасной путь — поле modifications / Modifications.</summary>
        public static List<ItemValue> ModsOf(object armor)
        {
            List<ItemValue> list = new List<ItemValue>();
            if (armor == null) return list;
            object cnt = Refl.Get(armor, "ModificationCount");
            object probe;
            if (cnt is int && (int)cnt > 0 && Refl.TryCall(armor, "GetModification", out probe, 0))
            {
                int n = (int)cnt;
                for (int i = 0; i < n; i++) { object m; Refl.TryCall(armor, "GetModification", out m, i); list.Add(m as ItemValue); }
                return list;
            }
            IList arr = Refl.GetFirst(armor, "modifications", "Modifications") as IList;
            if (arr != null) foreach (object o in arr) list.Add(o as ItemValue);
            return list;
        }

        public static bool SetMod(object armor, int index, ItemValue mod)
        {
            object r;
            if (Refl.TryCall(armor, "SetModification", out r, index, mod)) return true;
            IList arr = Refl.GetFirst(armor, "modifications", "Modifications") as IList;
            if (arr == null || index >= arr.Count) return false;
            arr[index] = mod;
            return true;
        }

        public static bool IsEmpty(object itemValue)
        {
            return itemValue == null || Refl.CallBool(itemValue, "IsEmpty");
        }

        public static bool IsBroken(object armor)
        {
            float max = Refl.ToFloat(Refl.Get(armor, "MaxUseTimes"));
            return max > 0f && Refl.ToFloat(Refl.GetFirst(armor, "UseTimes", "useTimes")) >= max;
        }

        /// <summary>Все камни в надетой броне игрока (локального или удалённого: берётся из его экипировки).</summary>
        public static List<EquippedStone> Scan(object player)
        {
            List<EquippedStone> result = new List<EquippedStone>();
            List<object> slots = EquipmentSlots(player);
            for (int s = 0; s < slots.Count; s++)
            {
                object armor = slots[s];
                if (IsEmpty(armor)) continue;
                List<ItemValue> mods = ModsOf(armor);
                for (int m = 0; m < mods.Count; m++)
                {
                    ItemValue mod = mods[m];
                    if (mod == null || mod.IsEmpty() || !StoneMetadata.IsStone(mod)) continue;
                    StoneRoll roll;
                    if (!StoneMetadata.TryRead(mod, out roll)) continue;
                    result.Add(new EquippedStone
                    {
                        Slot = s, Armor = armor, ModIndex = m, Mod = mod, Roll = roll, ArmorBroken = IsBroken(armor)
                    });
                }
            }
            return result;
        }

        /// <summary>Суммарные эффекты камней в рабочей (не сломанной) броне.</summary>
        public static StoneTotals TotalsOf(object player)
        {
            try
            {
                List<StoneRoll> rolls = new List<StoneRoll>();
                foreach (EquippedStone s in Scan(player)) if (!s.ArmorBroken) rolls.Add(s.Roll);
                return rolls.Count == 0 ? StoneTotals.Empty : StoneTotals.From(rolls);
            }
            catch (Exception e)
            {
                PsLog.WarnOnce("armor.totals", e.ToString());
                return StoneTotals.Empty;
            }
        }

        // ---------------- поломка брони ----------------

        /// <summary>
        /// Достаёт камень из сломанной брони и возвращает игроку; полный инвентарь — камень падает на землю
        /// (принятый дефолт ТЗ §15.9). true — камень не потерян.
        /// </summary>
        public static bool Eject(object player, EquippedStone s)
        {
            try
            {
                object none = Refl.Get(Refl.TypeByName("ItemValue"), "None");
                ItemValue emptyMod = (none == null ? null : Refl.Call(none, "Clone")) as ItemValue;
                if (emptyMod == null || !SetMod(s.Armor, s.ModIndex, emptyMod)) return false;

                // дать экипировке и UI знать об изменении
                object eq = Refl.Get(player, "equipment");
                object ignored;
                Refl.TryCall(eq, "NotifyChanged", out ignored);
                if (!Refl.TryCall(eq, "SetSlotItem", out ignored, s.Slot, s.Armor, true))
                    Refl.TryCall(eq, "SetSlotItem", out ignored, s.Slot, s.Armor);

                bool kept = GiveToPlayer(player, s.Mod);
                PsLog.Info("броня сломана: камень " + StoneText.DisplayName(s.Roll) + (kept ? " возвращён игроку" : " потерян (нет API возврата/дропа)"));
                return kept;
            }
            catch (Exception e)
            {
                PsLog.WarnOnce("armor.eject", e.ToString());
                return false;
            }
        }

        public static bool GiveToPlayer(object player, ItemValue stone)
        {
            ItemStack stack = new ItemStack(stone, 1);
            if (PouchGrant.TryAddVerified(player, stack)) return true;     // успех подтверждён подсчётом, а не «AddItem ничего не вернул»
            return DropAtFeet(player, stack);
        }

        public static bool DropAtFeet(object player, ItemStack stack)
        {
            object gm = G.GameManager();
            UnityEngine.Vector3 pos = G.Position(player);
            object r;
            int id = G.EntityId(player);
            // ItemDropServer(ItemStack, Vector3 pos, Vector3 randomAdd, int entityId, float lifetime) — сигнатура по памяти
            if (Refl.TryCall(gm, "ItemDropServer", out r, stack, pos, UnityEngine.Vector3.zero, id, 3600f)) return true;
            if (Refl.TryCall(gm, "ItemDropServer", out r, stack, pos, UnityEngine.Vector3.zero, id)) return true;
            PsLog.WarnOnce("drop.api", "GameManager.ItemDropServer не найден — не удалось бросить камень");
            return false;
        }
    }
}
