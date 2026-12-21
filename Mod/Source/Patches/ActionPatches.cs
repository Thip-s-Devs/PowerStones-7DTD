// «Изучить» у неизвестного камня и результат ванильной разборки (Scrap) готового камня.
// Здесь нужны прямые типы игры: кнопка обязана наследоваться от BaseItemActionEntry.
using System;
using System.Reflection;
using HarmonyLib;
using PowerStones.Generation;

namespace PowerStones
{
    public static class ActionPatch
    {
        public const string UnknownItem = "powerStoneUnknown";
        public const string ShardItem = "powerStoneShard";
        public const string PouchItem = "powerStonePouch";
        public const string PotionItem = "powerStoneLuckPotion", PotionUsedItem = "powerStoneLuckPotionUsed";

        public static bool Install(Harmony h)
        {
            bool any = false;
            foreach (MethodInfo m in Hooks.Declared("XUiC_ItemActionList", "SetCraftingActionList"))
                any |= Hooks.Patch(m, typeof(ActionPatch), null, "ListPostfix");
            bool use = false;
            foreach (MethodInfo m in Hooks.Declared("ItemActionEntryUse", "OnActivated"))
                use |= Hooks.Patch(m, typeof(ActionPatch), "UsePrefix", null);
            bool scrap = false;
            foreach (MethodInfo m in Hooks.Declared("XUiC_CraftingQueue", "AddRecipeToCraft"))
                scrap |= Hooks.Patch(m, typeof(ActionPatch), "QueuePrefix", null);
            return any && use && scrap;
        }

        public static bool IsItem(ItemValue v, string name)
        {
            if (v == null || v.IsEmpty()) return false;
            ItemValue proto = ItemClass.GetItem(name, false);
            return proto != null && !proto.IsEmpty() && proto.type == v.type;
        }

        public static void ListPostfix(object __instance, object[] __args)
        {
            try
            {
                XUiC_ItemActionList list = __instance as XUiC_ItemActionList;
                XUiC_ItemStack slot = __args.Length > 1 ? __args[1] as XUiC_ItemStack : null;
                if (list == null || slot == null || slot.ItemStack == null || slot.ItemStack.IsEmpty()) return;
                ItemValue iv = slot.ItemStack.itemValue;

                // Подпись кнопки ванильного действия: «Изучить» у неизвестного камня, «Открыть» у мешочка
                // (ванильная русская подпись «Открыто» — это не глагол). Само действие остаётся ванильным.
                string labelKey = null, icon = null;
                if (IsItem(iv, UnknownItem)) { labelKey = "powerStoneActionStudy"; icon = "ui_game_symbol_book"; }
                else if (IsItem(iv, PouchItem)) { labelKey = "powerStoneActionOpenPouch"; }
                else if (IsItem(iv, PotionItem)) { labelKey = "powerStoneActionDrink"; }
                if (labelKey == null) return;

                System.Collections.IEnumerable entries = Refl.Get(list, "itemActionEntries") as System.Collections.IEnumerable;
                if (entries == null) { PsLog.WarnOnce("study.entries", "нет itemActionEntries"); return; }
                foreach (object e in entries)
                {
                    ItemActionEntryUse use = e as ItemActionEntryUse;
                    if (use == null) continue;
                    string was = use.ActionName;
                    use.ActionName = Localization.Get(labelKey);
                    if (icon != null) use.IconName = icon;
                    if (PsLog.Debug && ShouldTraceAction(labelKey)) PsLog.Trace("кнопка действия: ключ=" + labelKey + " было='" + was + "' стало='" + use.ActionName + "'");
                }
            }
            catch (Exception e) { PsLog.WarnOnce("actionlist", e.ToString()); }
        }

        // Окно предмета перерисовывает список действий очень часто: в журнал — не чаще раза в 5 с на ключ.
        private static readonly System.Collections.Generic.Dictionary<string, double> actionTraceAt = new System.Collections.Generic.Dictionary<string, double>();
        private static bool ShouldTraceAction(string key)
        {
            lock (actionTraceAt)
            {
                double t;
                if (actionTraceAt.TryGetValue(key, out t) && Runtime.Now - t < 5.0) return false;
                actionTraceAt[key] = Runtime.Now;
                return true;
            }
        }

        /// <summary>Изучение из стопки при полном рюкзаке выбросило бы заготовку на землю на 60 с — не даём начать.</summary>
        public static bool UsePrefix(object __instance)
        {
            try
            {
                ItemActionEntryUse entry = __instance as ItemActionEntryUse;
                XUiC_ItemStack slot = entry == null ? null : entry.ItemController as XUiC_ItemStack;
                if (slot == null || slot.ItemStack.count <= 1 || !IsItem(slot.ItemStack.itemValue, UnknownItem)) return true;
                object bag = Refl.Get(G.PrimaryPlayer(), "bag");
                bool free = false;
                Action<ItemStack> find = s => { if (s == null || s.IsEmpty()) free = true; };
                object r;
                if (bag == null || !Refl.TryCall(bag, "PerformActionOnSlots", out r, find) || free) return true;
                Notify("powerStoneNeedSlot");
                return false;
            }
            catch (Exception e) { PsLog.WarnOnce("usepatch", e.ToString()); return true; }
        }

        public static void QueuePrefix(object[] __args)
        {
            try { if (__args.Length > 0) Disassembler.Rewrite(__args[0] as Recipe); }
            catch (Exception e) { PsLog.WarnOnce("scrap", e.ToString()); }
        }

        public static void Notify(string key)
        {
            EntityPlayerLocal p = G.PrimaryPlayer() as EntityPlayerLocal;
            if (p != null) GameManager.ShowTooltip(p, Localization.Get(key));
        }
    }

    /// <summary>
    /// «Выпить» зелье = OpenBundle со служебным предметом powerStoneLuckPotionUsed. Игра показывала справа (список полученных
    /// предметов) этот служебный предмет. Здесь уведомление о нём подавляется, чтобы зелье вело себя как обычный напиток:
    /// предмет исчез, появился бафф. Методы ищутся по имени типа/метода; что именно пропатчено, пишется в лог.
    /// </summary>
    public static class PotionPopupPatch
    {
        public static bool Install(Harmony h)
        {
            int n = 0;
            foreach (string typeName in new[] { "XUiC_CollectedItemList", "EntityPlayerLocal" })
            {
                Type t = Refl.TypeByName(typeName);
                if (t == null) continue;
                foreach (MethodInfo m in t.GetMethods(Refl.Any | BindingFlags.DeclaredOnly))
                {
                    if (m.IsAbstract || m.Name.IndexOf("Add", StringComparison.Ordinal) < 0) continue;
                    if (typeName == "EntityPlayerLocal" && m.Name.IndexOf("Harvest", StringComparison.OrdinalIgnoreCase) < 0 && m.Name.IndexOf("Collected", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    bool takesStack = false;
                    foreach (ParameterInfo p in m.GetParameters()) if (p.ParameterType == typeof(ItemStack)) takesStack = true;
                    if (!takesStack) continue;
                    if (Hooks.Patch(m, typeof(PotionPopupPatch), "Prefix", null)) { n++; PsLog.Info("UI-патч (уведомление о служебном предмете зелья): " + typeName + "." + m.Name); }
                }
            }
            if (n == 0) PsLog.Warn("уведомление «получен предмет» для служебного предмета зелья не подавлено (метод не найден): справа будет показан «Зелье удачи»");
            return n > 0;
        }

        /// <summary>false = не показывать уведомление, если среди аргументов служебный предмет зелья.</summary>
        public static bool Prefix(object[] __args)
        {
            try
            {
                if (__args == null) return true;
                foreach (object a in __args)
                {
                    ItemStack s = a as ItemStack;
                    if (s != null && !s.IsEmpty() && ActionPatch.IsItem(s.itemValue, ActionPatch.PotionUsedItem)) return false;
                }
            }
            catch (Exception e) { PsLog.WarnOnce("potion.popup", e.Message); }
            return true;
        }
    }

    public static class Disassembler
    {
        /// <summary>Маленький 1, средний 2, большой 3.</summary>
        public static int ShardsFor(StoneSize size) { return (int)size + 1; }

        public const float Seconds = 5f;

        /// <summary>
        /// Ванильный Scrap создаёт рецепт с камнем в ингредиентах. Меняем только результат и время: сама очередь,
        /// прогресс и отмена (возврат того же камня с metadata) остаются игровыми.
        /// </summary>
        public static bool Rewrite(Recipe recipe)
        {
            if (recipe == null || !recipe.IsScrap || recipe.ingredients.Count != 1) return false;
            ItemValue stone = recipe.ingredients[0].itemValue;
            StoneRoll roll;
            if (!StoneState.IsStoneBase(stone) || !StoneMetadata.TryRead(stone, out roll)) return false;
            ItemValue shard = ItemClass.GetItem(ActionPatch.ShardItem, false);
            if (shard == null || shard.IsEmpty()) { PsLog.WarnOnce("shard", "предмет осколка не найден"); return false; }
            recipe.itemValueType = shard.type;
            recipe.count = ShardsFor(roll.Size);
            recipe.craftingTime = Seconds;
            recipe.ingredients[0].count = 1; // при отмене возвращается ровно один камень
            PsLog.Info("разборка в очереди: " + StoneText.DisplayName(roll) + " -> осколков " + recipe.count);
            return true;
        }
    }
}
