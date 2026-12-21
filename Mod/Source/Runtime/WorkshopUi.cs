using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine.Scripting;
using PowerStones.Generation;

namespace PowerStones
{
    [Preserve]
    public class XUiC_PowerStonesWorkshopWindowGroup : XUiC_WorkstationWindowGroup
    {
        private static bool selectedUpgrade = true;
        private bool listeningToWorkstation;
        private bool workstationDestroyed;
        private bool closeQueuedAfterDestroy;
        private int lastShardCount = -1;
        private float bindingRefreshTimer;
        private string lastInputSignature = "";
        private string statusMessage = "";
        [XuiBindComponent("btnUpgrade", false)] private XUiC_SimpleButton btnUpgrade;
        [XuiBindComponent("btnReroll", false)] private XUiC_SimpleButton btnReroll;
        [XuiBindComponent("btnConfirm", false)] private XUiC_SimpleButton btnConfirm;
        [XuiBindComponent("workshopInput", false)] private XUiC_WorkstationInputGrid workshopInput;
        [XuiBindComponent("lock0", false)] private XUiC_SimpleButton lock0;
        [XuiBindComponent("lock1", false)] private XUiC_SimpleButton lock1;
        [XuiBindComponent("lock2", false)] private XUiC_SimpleButton lock2;
        [XuiBindComponent("lock3", false)] private XUiC_SimpleButton lock3;
        [XuiBindComponent("lock4", false)] private XUiC_SimpleButton lock4;
        [XuiBindComponent("lock5", false)] private XUiC_SimpleButton lock5;

        // This screen has no vanilla recipe list. The crafting group initializer assumes
        // that list exists, so initialize the XUi tree directly for the custom workstation.
        public override void Init()
        {
            if (ViewComponent != null) ViewComponent.InitView();
            foreach (XUiController child in Children)
            {
                child.AutoBindComponents();
                child.Init();
                child.AutoBindEvents();
            }
            if (workshopInput == null) workshopInput = GetChildByType<XUiC_WorkstationInputGrid>();
            if (btnUpgrade == null) btnUpgrade = GetChildById("btnUpgrade") as XUiC_SimpleButton;
            if (btnReroll == null) btnReroll = GetChildById("btnReroll") as XUiC_SimpleButton;
            SetModeButtonStates();
        }

        // Do not call XUiC_WorkstationWindowGroup.Update: its base implementation
        // assumes a vanilla crafting queue, which this dedicated UI intentionally lacks.
        public override void Update(float dt)
        {
            if (ViewComponent != null && IsOpen && ViewComponent.IsVisible) ViewComponent.Update(dt);
            foreach (XUiController child in Children)
                if (IsOpen || child.AlwaysUpdate) child.Update(dt);
            if (IsOpen)
            {
                bindingRefreshTimer += dt;
                if (bindingRefreshTimer >= 0.2f)
                {
                    bindingRefreshTimer = 0f;
                    int currentShardCount = ShardCount();
                    string currentInputSignature = InputSignature();
                    if (currentShardCount != lastShardCount || currentInputSignature != lastInputSignature)
                    {
                        lastShardCount = currentShardCount;
                        lastInputSignature = currentInputSignature;
                        SetAllChildrenDirty();
                        RefreshBindings();
                    }
                }
            }
        }

        public override void OnOpen()
        {
            workstationDestroyed = false;
            closeQueuedAfterDestroy = false;
            // This group embeds its own BackpackWindow instead of opening the
            // vanilla backpack group, so set its initial selection directly.
            XUiC_BackpackWindow.defaultSelectedElement = "content";
            // The vanilla non-paging window header normally enables this flag.
            // This custom group has no such header, so without it the global
            // drag window returns held items to the backpack every frame.
            if (xui != null && xui.DragAndDropWindow != null)
                xui.DragAndDropWindow.InMenu = true;
            if (WorkstationData != null)
            {
                WorkstationData.SetUserAccessing(true);
                if (!listeningToWorkstation)
                {
                    WorkstationData.TileEntity.InputChanged += WorkshopInputChanged;
                    WorkstationData.TileEntity.Destroyed += WorkshopTileDestroyed;
                    listeningToWorkstation = true;
                }
                if (GameManager.Instance != null && GameManager.Instance.World != null)
                    WorkstationData.TileEntity.UpdateTick(GameManager.Instance.World);
            }
            if (ViewComponent != null)
            {
                ViewComponent.OnOpen();
                ViewComponent.IsVisible = true;
            }
            foreach (XUiController child in Children) child.OnOpen();
            SetModeButtonStates();
            // The input grid resolves its TileEntity in its own OnOpen. Refresh
            // only after that binding so reopening another station cannot leave
            // this slot attached to the previously viewed workstation.
            if (WorkstationData != null && workshopInput != null)
                workshopInput.SetSlots(WorkstationData.GetInputStacks());
            lastShardCount = ShardCount();
            lastInputSignature = InputSignature();
            statusMessage = "";
            RefreshBindings();
        }

        public override void OnClose()
        {
            if (WorkstationData != null)
            {
                if (!workstationDestroyed) WorkstationData.SetUserAccessing(false);
                if (listeningToWorkstation)
                {
                    WorkstationData.TileEntity.InputChanged -= WorkshopInputChanged;
                    WorkstationData.TileEntity.Destroyed -= WorkshopTileDestroyed;
                    listeningToWorkstation = false;
                }
            }
            foreach (XUiController child in Children) child.OnClose();
            if (ViewComponent != null) ViewComponent.OnClose();
            if (xui != null && xui.DragAndDropWindow != null)
                xui.DragAndDropWindow.InMenu = false;
            LockManager.Instance?.UnlockRequestLocal();
            if (xui != null && xui.CalloutWindow != null)
                xui.CalloutWindow.ClearCallouts(XUiC_GamepadCalloutWindow.CalloutType.MenuShortcuts);
        }

        private void SetModeButtonStates()
        {
            if (btnUpgrade != null && btnUpgrade.Button != null) btnUpgrade.Button.Selected = selectedUpgrade;
            if (btnReroll != null && btnReroll.Button != null) btnReroll.Button.Selected = !selectedUpgrade;
        }

        private void WorkshopTileDestroyed(ITileEntity tileEntity)
        {
            if (WorkstationData == null || WorkstationData.TileEntity != tileEntity) return;
            workstationDestroyed = true;
            if (closeQueuedAfterDestroy) return;
            closeQueuedAfterDestroy = true;
            // Closing the window inside TileEntity.Destroyed mutates XUI while the
            // tile entity is still dispatching its event. Defer it one frame.
            ThreadManager.RunTaskAfterFrames(() =>
            {
                if (xui != null && xui.playerUI != null && windowGroup != null && windowGroup.isShowing)
                    xui.playerUI.windowManager.Close(windowGroup);
            });
        }

        private void WorkshopInputChanged()
        {
            if (workstationDestroyed) return;
            if (WorkstationData != null && workshopInput != null)
                workshopInput.SetSlots(WorkstationData.GetInputStacks());
            lastShardCount = ShardCount();
            lastInputSignature = InputSignature();
            SetAllChildrenDirty();
            RefreshBindings();
        }

        [XuiBindEvent("OnPressed", "btnUpgrade")]
        private void UpgradePressed(XUiController sender, int mouseButton) { selectedUpgrade = true; SetModeButtonStates(); statusMessage = ""; SetAllChildrenDirty(); RefreshBindings(); }

        [XuiBindEvent("OnPressed", "lock0")] private void Lock0Pressed(XUiController sender, int mouseButton) { ToggleLock(0); }
        [XuiBindEvent("OnPressed", "lock1")] private void Lock1Pressed(XUiController sender, int mouseButton) { ToggleLock(1); }
        [XuiBindEvent("OnPressed", "lock2")] private void Lock2Pressed(XUiController sender, int mouseButton) { ToggleLock(2); }
        [XuiBindEvent("OnPressed", "lock3")] private void Lock3Pressed(XUiController sender, int mouseButton) { ToggleLock(3); }
        [XuiBindEvent("OnPressed", "lock4")] private void Lock4Pressed(XUiController sender, int mouseButton) { ToggleLock(4); }
        [XuiBindEvent("OnPressed", "lock5")] private void Lock5Pressed(XUiController sender, int mouseButton) { ToggleLock(5); }

        [XuiBindEvent("OnPressed", "btnReroll")]
        private void RerollPressed(XUiController sender, int mouseButton) { selectedUpgrade = false; SetModeButtonStates(); statusMessage = ""; SetAllChildrenDirty(); RefreshBindings(); }

        [XuiBindEvent("OnPressed", "btnConfirm")]
        private void ConfirmPressed(XUiController sender, int mouseButton) { Run(selectedUpgrade); }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            ItemStack stone = GetStoneStack();
            StoneRoll roll;
            if (stone.IsEmpty() || !StoneMetadata.TryRead(stone.itemValue, out roll))
            {
                if (bindingName == "shards") { value = ShardCount().ToString(); return true; }
                if (bindingName == "reroll_available" || bindingName == "confirm_enabled" || bindingName.EndsWith("_visible", StringComparison.Ordinal)) { value = "false"; return true; }
                if (bindingName == "stars_text") { value = "☆☆☆☆☆"; return true; }
                if (bindingName == "stone_name") { value = "Нет камня"; return true; }
                if (bindingName.StartsWith("buff", StringComparison.Ordinal)) { value = ""; return true; }
                if (bindingName == "upgrade_cost" || bindingName == "reroll_cost") { value = "—"; return true; }
                if (bindingName == "buffs") { value = "Перетащите камень в слот станции."; return true; }
                if (bindingName == "cost") { value = "—"; return true; }
                if (bindingName == "status_message") { value = statusMessage; return true; }
                if (bindingName == "operation_text") { value = "Выберите камень в слоте станции"; return true; }
                if (bindingName == "operation_mode") { value = selectedUpgrade ? "Улучшение камня" : "Перекрутка баффов"; return true; }
                if (bindingName == "operation_details") { value = "Выберите камень в слоте станции"; return true; }
                if (bindingName == "luck") { value = SafeLuck().ToString(); return true; }
                return base.GetBindingValueInternal(ref value, bindingName);
            }
            switch (bindingName)
            {
                case "shards": value = ShardCount().ToString(); return true;
                case "stars_text": value = new string('★', roll.Stars) + new string('☆', Math.Max(0, 5 - roll.Stars)); return true;
                case "stone_name": value = StoneSizeName(roll); return true;
                case "reroll_selected": value = (!selectedUpgrade).ToString().ToLowerInvariant(); return true;
                case "upgrade_selected": value = selectedUpgrade.ToString().ToLowerInvariant(); return true;
                case "buffs": value = FormatBuffs(roll, stone.itemValue); return true;
                case "buff0": value = FormatBuff(roll, stone.itemValue, 0); return true;
                case "buff1": value = FormatBuff(roll, stone.itemValue, 1); return true;
                case "buff2": value = FormatBuff(roll, stone.itemValue, 2); return true;
                case "buff3": value = FormatBuff(roll, stone.itemValue, 3); return true;
                case "buff4": value = FormatBuff(roll, stone.itemValue, 4); return true;
                case "buff5": value = FormatBuff(roll, stone.itemValue, 5); return true;
                case "buff0_visible": value = (roll.Buffs.Count > 0).ToString().ToLowerInvariant(); return true;
                case "buff1_visible": value = (roll.Buffs.Count > 1).ToString().ToLowerInvariant(); return true;
                case "buff2_visible": value = (roll.Buffs.Count > 2).ToString().ToLowerInvariant(); return true;
                case "buff3_visible": value = (roll.Buffs.Count > 3).ToString().ToLowerInvariant(); return true;
                case "buff4_visible": value = (roll.Buffs.Count > 4).ToString().ToLowerInvariant(); return true;
                case "buff5_visible": value = (roll.Buffs.Count > 5).ToString().ToLowerInvariant(); return true;
                case "reroll_available": value = CanReroll(roll, stone.itemValue).ToString().ToLowerInvariant(); return true;
                case "cost": { int cost = CurrentCost(roll, stone.itemValue, selectedUpgrade); value = cost < 0 ? "—" : cost.ToString(); return true; }
                case "confirm_enabled": { int cost = CurrentCost(roll, stone.itemValue, selectedUpgrade); value = (cost >= 0 && ShardCount() >= cost).ToString().ToLowerInvariant(); return true; }
                case "status_message": value = statusMessage; return true;
                case "operation_text": value = OperationText(roll, stone.itemValue); return true;
                case "operation_mode": value = selectedUpgrade ? "Улучшение камня" : "Перекрутка баффов"; return true;
                case "operation_details": value = OperationDetails(roll, stone.itemValue); return true;
                case "luck": value = SafeLuck().ToString(); return true;
                default: return base.GetBindingValueInternal(ref value, bindingName);
            }
        }

        private void ToggleLock(int index)
        {
            ItemStack stack = GetStoneStack(); StoneRoll roll;
            if (stack.IsEmpty() || !StoneMetadata.TryRead(stack.itemValue, out roll) || index >= roll.Buffs.Count) return;
            bool[] locks = ReadLocks(stack.itemValue, roll.Buffs.Count); locks[index] = !locks[index];
            ItemMeta.SetString(stack.itemValue, "ps_locked", EncodeLocks(locks));
            WorkstationData.SetInputInSlot(0, stack); TileEntity_InputChanged(); SetAllChildrenDirty();
            if (workshopInput != null) workshopInput.SetSlots(WorkstationData.GetInputStacks());
            lastInputSignature = InputSignature();
            lastShardCount = ShardCount();
            statusMessage = "";
            RefreshBindings();
        }

        private void Run(bool upgrade)
        {
            try
            {
                ItemStack stack = GetStoneStack();
                StoneRoll current;
                if (stack.IsEmpty() || stack.count != 1 || !StoneMetadata.TryRead(stack.itemValue, out current))
                    throw new InvalidOperationException("Положите один готовый камень в верхний слот станции.");
                bool[] locks = ReadLocks(stack.itemValue, current.Buffs.Count);
                if (!upgrade && !CanReroll(current, stack.itemValue))
                    throw new InvalidOperationException("Снимите замок хотя бы с одного баффа.");
                int cost = upgrade ? StoneWorkshop.UpgradeCost(current.Size, current.Stars) : StoneWorkshop.RerollCost(current.Size, current.Stars, CountLocks(locks));
                if (cost < 0) throw new InvalidOperationException(upgrade ? "Улучшение недоступно." : "Перекрутка недоступна.");
                ItemValue shard = ItemClass.GetItem("powerStoneShard", false);
                if (shard == null || xui.PlayerInventory.GetItemCount(shard) < cost)
                    throw new InvalidOperationException("Недостаточно осколков камней.");
                LuckSnapshot luck = LuckService.Read(xui.playerUI.entityPlayer);
                StoneRoll changed = upgrade ? StoneWorkshop.Upgrade(current, luck.Effective) : StoneWorkshop.Reroll(current, locks, luck.Effective);
                StoneMetadata.Write(stack.itemValue, changed, true);
                if (!upgrade) ItemMeta.SetString(stack.itemValue, "ps_locked", EncodeLocks(locks));
                StoneMetadata.Forget(stack.itemValue);
                xui.PlayerInventory.RemoveItem(new ItemStack(shard, cost));
                WorkstationData.SetInputInSlot(0, stack);
                TileEntity_InputChanged();
                if (workshopInput != null) workshopInput.SetSlots(WorkstationData.GetInputStacks());
                SetAllChildrenDirty();
                statusMessage = "Изменения камня сохранены.";
                SetAllChildrenDirty();
                lastInputSignature = InputSignature();
                lastShardCount = ShardCount();
                RefreshBindings();
            }
            catch (Exception e) { statusMessage = e.Message; SetAllChildrenDirty(); RefreshBindings(); PsLog.Info("Мастерская камней: " + e.Message); }
        }

        private ItemStack GetStoneStack()
        {
            if (workstationDestroyed || WorkstationData == null) return ItemStack.Empty;
            ItemStack[] inputs;
            try { inputs = WorkstationData.GetInputStacks(); }
            catch (Exception e) { PsLog.WarnOnce("workshop.input.read", e.Message); return ItemStack.Empty; }
            return inputs != null && inputs.Length > 0 ? inputs[0] : ItemStack.Empty;
        }

        private int ShardCount()
        {
            try { ItemValue shard = ItemClass.GetItem("powerStoneShard", false); return shard == null ? 0 : xui.PlayerInventory.GetItemCount(shard); }
            catch { return 0; }
        }

        private string InputSignature()
        {
            ItemStack stack = GetStoneStack();
            if (stack.IsEmpty()) return "empty";
            StoneRoll roll;
            if (!StoneMetadata.TryRead(stack.itemValue, out roll)) return stack.itemValue.type + ":" + stack.count + ":invalid";
            string signature = stack.itemValue.type + ":" + stack.count + ":" + roll.Size + ":" + roll.Stars + ":" + (ItemMeta.GetString(stack.itemValue, "ps_locked") ?? "");
            for (int i = 0; i < roll.Buffs.Count; i++) signature += ":" + roll.Buffs[i].Id + "=" + roll.Buffs[i].Raw;
            return signature;
        }

        private int SafeLuck()
        {
            try { return xui == null || xui.playerUI == null || xui.playerUI.entityPlayer == null ? 0 : LuckService.Read(xui.playerUI.entityPlayer).Effective; }
            catch { return 0; }
        }

        private static string StoneSizeName(StoneRoll roll)
        {
            string size = roll.Size.ToString();
            if (string.Equals(size, "Small", StringComparison.OrdinalIgnoreCase)) return "Маленький камень";
            if (string.Equals(size, "Medium", StringComparison.OrdinalIgnoreCase)) return "Средний камень";
            if (string.Equals(size, "Large", StringComparison.OrdinalIgnoreCase)) return "Большой камень";
            return StoneText.DisplayName(roll);
        }

        private static bool[] ReadLocks(ItemValue item, int count)
        {
            string encoded = ItemMeta.GetString(item, "ps_locked") ?? "";
            bool[] result = new bool[count];
            for (int i = 0; i < count && i < encoded.Length; i++) result[i] = encoded[i] == '1';
            return result;
        }

        private static string EncodeLocks(bool[] locks)
        {
            char[] chars = new char[locks.Length];
            for (int i = 0; i < locks.Length; i++) chars[i] = locks[i] ? '1' : '0';
            return new string(chars);
        }

        private static int CountLocks(bool[] locks)
        {
            int count = 0; for (int i = 0; i < locks.Length; i++) if (locks[i]) count++; return count;
        }

        private static int CurrentCost(StoneRoll roll, ItemValue item, bool upgrade)
        {
            bool[] locks = ReadLocks(item, roll.Buffs.Count);
            int lockedCount = CountLocks(locks);
            int reroll = lockedCount >= roll.Buffs.Count ? -1 : StoneWorkshop.RerollCost(roll.Size, roll.Stars, lockedCount);
            int upgradeCost = StoneWorkshop.UpgradeCost(roll.Size, roll.Stars);
            return upgrade ? upgradeCost : reroll;
        }

        private static bool CanReroll(StoneRoll roll, ItemValue item)
        {
            if (roll == null || roll.Buffs == null || roll.Buffs.Count == 0) return false;
            return CountLocks(ReadLocks(item, roll.Buffs.Count)) < roll.Buffs.Count;
        }

        private string OperationText(StoneRoll roll, ItemValue item)
        {
            return OperationDetails(roll, item);
        }

        private string OperationDetails(StoneRoll roll, ItemValue item)
        {
            if (selectedUpgrade)
                return roll.Stars >= StoneConfig.MaxStars ? "Максимум 5 звёзд" : roll.Stars + "★ → " + (roll.Stars + 1) + "★\nНовый случайный бафф: +1";
            return CanReroll(roll, item) ? "Заменяются незакреплённые баффы" : "Снимите хотя бы один замок";
        }

        private static string FormatBuff(StoneRoll roll, ItemValue item, int index)
        {
            if (index >= roll.Buffs.Count) return "";
            bool[] locks = ReadLocks(item, roll.Buffs.Count); StoneBuff buff = roll.Buffs[index]; BuffDef def = buff.Def;
            string text = def == null ? buff.Id + " " + buff.Raw : StoneText.RowName(buff) + " " + StoneText.RowValue(buff);
            return (locks[index] ? "[E8892F]ЗАМОК[-] · " : "") + text;
        }

        private static string FormatBuffs(StoneRoll roll, ItemValue item)
        {
            bool[] locks = ReadLocks(item, roll.Buffs.Count);
            List<string> lines = new List<string>();
            for (int i = 0; i < roll.Buffs.Count; i++)
            {
                lines.Add(FormatBuff(roll, item, i));
            }
            return string.Join("\n", lines.ToArray());
        }
    }


    [Preserve]
    public class XUiC_PowerStoneBackpack : XUiC_Backpack
    {
        public override void OnOpen()
        {
            base.OnOpen();
            ClearSelections();
        }

        public override void OnClose()
        {
            ClearSelections();
            base.OnClose();
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (xui == null || xui.playerUI == null || xui.playerUI.playerInput == null || ViewComponent == null ||
                !xui.playerUI.playerInput.GUIActions.LeftClick.WasReleased)
                return;

            for (int i = 0; itemControllers != null && i < itemControllers.Length; i++)
            {
                XUiC_ItemStack slot = itemControllers[i];
                if (slot == null || slot.ViewComponent == null || !slot.ViewComponent.UiTransformIsHovered) continue;
                if (slot.ItemStack == null || slot.ItemStack.IsEmpty()) ClearSelections();
                return;
            }
            if (ViewComponent.UiTransformIsHovered) ClearSelections();
        }

        private void ClearSelections()
        {
            if (itemControllers == null) return;
            for (int i = 0; i < itemControllers.Length; i++)
                if (itemControllers[i] != null) itemControllers[i].IsSelected = false;
        }
    }

    [Preserve]
    public class XUiC_PowerStoneInputGrid : XUiC_WorkstationInputGrid
    {
        public override void OnOpen()
        {
            base.OnOpen();
            ClearSelections();
        }

        public override void OnClose()
        {
            ClearSelections();
            base.OnClose();
        }

        private void ClearSelections()
        {
            XUiC_ItemStack[] stacks = GetItemStackControllers();
            for (int i = 0; stacks != null && i < stacks.Length; i++)
                if (stacks[i] != null) stacks[i].IsSelected = false;
        }

        private void ClearSelectionAfterEmptyClick()
        {
            if (xui == null || xui.playerUI == null || xui.playerUI.playerInput == null || ViewComponent == null ||
                !xui.playerUI.playerInput.GUIActions.LeftClick.WasReleased)
                return;
            XUiC_ItemStack[] stacks = GetItemStackControllers();
            for (int i = 0; stacks != null && i < stacks.Length; i++)
            {
                XUiC_ItemStack slot = stacks[i];
                if (slot == null || slot.ViewComponent == null || !slot.ViewComponent.UiTransformIsHovered) continue;
                if (slot.ItemStack == null || slot.ItemStack.IsEmpty()) ClearSelections();
                return;
            }
            if (ViewComponent.UiTransformIsHovered) ClearSelections();
        }

        public override bool AddItem(ItemClass itemClass, ItemStack itemStack)
        {
            if (itemClass == null || itemStack == null || itemStack.IsEmpty()) return false;
            string itemName = itemClass.GetItemName();
            if (itemName != StoneConfig.ItemNameSmall && itemName != StoneConfig.ItemNameMedium && itemName != StoneConfig.ItemNameLarge)
                return false;
            if (itemStack.count != 1) return false;
            ItemStack[] slots = GetSlots();
            if (slots == null || slots.Length == 0) return false;
            if (slots[0] == null || !slots[0].IsEmpty()) return false;
            return base.AddItem(itemClass, itemStack);
        }

        // WorkstationGrid has no drag-drop backend. Shift-click happens to work
        // through AddItem, but a normal mouse drag is discarded by the base grid.
        public override void dropItemToGrid(ItemStack dropStack)
        {
            if (dropStack == null || dropStack.IsEmpty() || dropStack.count < 1) return;
            ItemClass itemClass = dropStack.itemValue.ItemClass;
            if (itemClass == null) return;
            ItemStack oneStone = dropStack.Clone();
            oneStone.count = 1;
            if (AddItem(itemClass, oneStone))
                dropStack.count--;
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            HandleHeldItemDrop();
            ClearSelectionAfterEmptyClick();
        }

        private void HandleHeldItemDrop()
        {
            if (xui == null || xui.playerUI == null || xui.playerUI.playerInput == null || xui.DragAndDropWindow == null ||
                ViewComponent == null || !ViewComponent.IsVisible ||
                !ViewComponent.UiTransformIsHovered || !ViewComponent.EventOnPress ||
                !xui.playerUI.playerInput.GUIActions.LeftClick.WasReleased)
                return;

            ItemStack held = xui.DragAndDropWindow.CurrentStack;
            if (held == null || held.IsEmpty()) return;
            ItemStack drop = held.Clone();
            int countBeforeDrop = drop.count;
            dropItemToGrid(drop);
            int movedCount = countBeforeDrop - drop.count;
            if (movedCount <= 0) return;

            held.count -= movedCount;
            if (held.count <= 0) held = ItemStack.Empty;
            xui.DragAndDropWindow.SetCurrentStack(held, playPickupSound: false);
        }
    }

    [Preserve]
    public static class WorkshopUiPatch
    {
        public static bool Install(Harmony harmony)
        {
            try
            {
                MethodInfo target = typeof(XUiFromXml).GetMethod("parseController", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo prefix = typeof(WorkshopUiPatch).GetMethod("Prefix", BindingFlags.Static | BindingFlags.Public);
                if (target == null || prefix == null) return false;
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                MethodInfo acceptsMaterial = typeof(XUiC_WorkstationInputGrid).GetMethod("AcceptsMaterial", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo acceptsPrefix = typeof(WorkshopUiPatch).GetMethod("AcceptsMaterialPrefix", BindingFlags.Static | BindingFlags.Public);
                if (acceptsMaterial == null || acceptsPrefix == null) return false;
                harmony.Patch(acceptsMaterial, prefix: new HarmonyMethod(acceptsPrefix));
                MethodInfo swapItem = typeof(XUiC_ItemStack).GetMethod("SwapItem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo swapPrefix = typeof(WorkshopUiPatch).GetMethod("SwapItemPrefix", BindingFlags.Static | BindingFlags.Public);
                if (swapItem == null || swapPrefix == null) return false;
                harmony.Patch(swapItem, prefix: new HarmonyMethod(swapPrefix));
                MethodInfo replacedBy = typeof(TileEntityWorkstation).GetMethod("ReplacedBy", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
                    new Type[] { typeof(BlockValue), typeof(BlockValue), typeof(TileEntity) }, null);
                MethodInfo replacedPrefix = typeof(WorkshopUiPatch).GetMethod("WorkstationReplacedByPrefix", BindingFlags.Static | BindingFlags.Public);
                if (replacedBy == null || replacedPrefix == null) return false;
                harmony.Patch(replacedBy, prefix: new HarmonyMethod(replacedPrefix));
                return true;
            }
            catch (Exception e) { PsLog.Error("Workshop UI controller patch: " + e); return false; }
        }

        public static bool Prefix(System.Xml.Linq.XElement _node, XUi _xui, XUiWindowGroup _windowGroup, XUiController _parent, ref XUiController __result)
        {
            string controller = (string)_node.Attribute("controller");
            if (string.Equals(controller, "PowerStonesWorkshopWindowGroup", StringComparison.Ordinal))
            {
                XUiC_PowerStonesWorkshopWindowGroup custom = new XUiC_PowerStonesWorkshopWindowGroup();
                custom.xui = _xui; custom.WindowGroup = _windowGroup; custom.Parent = _parent;
                __result = custom;
                return false;
            }
            if (string.Equals(controller, "PowerStoneBackpack", StringComparison.Ordinal))
            {
                XUiC_PowerStoneBackpack custom = new XUiC_PowerStoneBackpack();
                custom.xui = _xui; custom.WindowGroup = _windowGroup; custom.Parent = _parent;
                __result = custom;
                return false;
            }
            if (string.Equals(controller, "PowerStoneInputGrid", StringComparison.Ordinal))
            {
                XUiC_PowerStoneInputGrid custom = new XUiC_PowerStoneInputGrid();
                custom.xui = _xui; custom.WindowGroup = _windowGroup; custom.Parent = _parent;
                __result = custom;
                return false;
            }
            return true;
        }

        public static bool WorkstationReplacedByPrefix(TileEntityWorkstation __instance)
        {
            try
            {
                if (__instance == null) return true;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                FieldInfo inputField = typeof(TileEntityWorkstation).GetField("input", flags);
                FieldInfo materialNamesField = typeof(TileEntityWorkstation).GetField("materialNames", flags);
                if (inputField == null) return true;

                ItemStack[] input = inputField.GetValue(__instance) as ItemStack[];
                string[] materialNames = materialNamesField == null ? null : materialNamesField.GetValue(__instance) as string[];
                int requiredLength = Math.Max(3, 3 + (materialNames == null ? 0 : materialNames.Length));
                if (input == null || input.Length < requiredLength)
                {
                    ItemStack[] expanded = new ItemStack[requiredLength];
                    if (input != null) Array.Copy(input, expanded, input.Length);
                    for (int i = 0; i < expanded.Length; i++)
                        if (expanded[i] == null) expanded[i] = ItemStack.Empty;
                    inputField.SetValue(__instance, expanded);
                    PsLog.WarnOnce("workstation.input.resize", "Исправлен размер массива входных слотов при разрушении верстака.");
                }
                else
                {
                    for (int i = 0; i < requiredLength; i++)
                        if (input[i] == null) input[i] = ItemStack.Empty;
                }
            }
            catch (Exception e) { PsLog.WarnOnce("workstation.replacedby.guard", e.Message); }
            return true;
        }

        public static bool SwapItemPrefix(XUiC_ItemStack __instance)
        {
            try
            {
                if (__instance == null || __instance.GetParentByType<XUiC_PowerStoneInputGrid>() == null) return true;
                ItemStack held = __instance.xui.DragAndDropWindow.CurrentStack;
                if (held == null || held.IsEmpty()) return true;
                if (held.count == 1 && IsStone(held.itemValue)) return true;
                GameManager.ShowTooltip(__instance.xui.playerUI.entityPlayer, "В мастерскую можно положить только один готовый камень.");
                return false;
            }
            catch (Exception e)
            {
                PsLog.WarnOnce("workshop.input.swap", e.Message);
                return true;
            }
        }

        private static bool IsStone(ItemValue value)
        {
            StoneRoll roll;
            return value != null && StoneMetadata.TryRead(value, out roll);
        }

        public static bool AcceptsMaterialPrefix(XUiC_WorkstationInputGrid __instance, ref bool __result)
        {
            if (__instance is XUiC_PowerStoneInputGrid)
            {
                __result = true;
                return false;
            }
            return true;
        }
    }
}
