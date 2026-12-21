// Поведение «Коллекционера камней» при открытии мешочков + журнал мешочков.
//   ZombiePouch — мешочек, выпавший с зомби: всегда 1 неизвестный камень + одна проверка Коллекционера (+1 / +2 / без бонуса).
//   CraftPouch  — крафтовый «Мешочек с камнями» (powerStonePouch): равномерно 2..5 + Коллекционеры.
// Это две разные механики; общего кода между ними только PouchBonuses.Read (число Коллекционеров).
using System;
using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using PowerStones.Generation;

namespace PowerStones
{
    public static class PouchLog
    {
        public static string PlayerName(object p)
        {
            object n = Refl.GetFirst(p, "EntityName", "entityName", "PlayerName", "playerName");
            return n != null ? Convert.ToString(n) : "entity#" + G.EntityId(p);
        }

        public static string N(double v) { return Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture); }

        /// <summary>Блок debug-лога. Пишется только при «stonedebug on». Первая строка — как в ТЗ §9.</summary>
        public static void DebugBlock(string tag, string body)
        {
            if (!PsLog.Debug) return;
            PsLog.Info("[DEBUG][" + tag + "]\n" + body);
        }
    }

    public static class ZombiePouch
    {
        /// <summary>
        /// Идентификация мешочка зомби. В обработчик LootManager.LootContainerOpened приходит lootListName КОНТЕЙНЕРА (поле/свойство
        /// контейнера, читается в LootPatch.Prefix), а не имя группы из loot.xml: «groupZpackReg» — это lootgroup, внутри контейнера.
        /// Какое именно имя у контейнера мешочка в вашей версии игры, без игры установить нельзя, поэтому допустимы две формы, обе строго
        /// от начала имени и только с продолжением в стиле CamelCase («zPackReg», «groupZpackReg», «groupZpackBoss»):
        ///   [group]zPack  + (конец | заглавная буква | цифра | _)  + буквы/цифры/_
        /// «zPackets», «powerStonePouch», «powerStoneUnknown», пустое имя и «?» не подходят. Подстрока в середине имени не считается.
        /// Реальное имя при каждом новом списке пишется в лог (NoteOpen) — сверить в первом игровом тесте.
        /// </summary>
        private static readonly System.Text.RegularExpressions.Regex BagListPattern =
            new System.Text.RegularExpressions.Regex(@"^(?:[gG]roup)?[zZ][pP]ack(?:$|[A-Z0-9_][A-Za-z0-9_]*$)");

        public static bool IsZombieBagList(string list)
        {
            if (string.IsNullOrEmpty(list)) return false;
            return BagListPattern.IsMatch(list.Trim());
        }

        private static readonly System.Collections.Generic.HashSet<string> seenLists = new System.Collections.Generic.HashSet<string>();

        /// <summary>
        /// Диагностика: один раз на каждое различное имя списка пишет в лог ЧТО РЕАЛЬНО пришло при открытии контейнера и признан ли он
        /// мешочком зомби. Похожее на zpack имя, не принятое сопоставлением, пишется как ошибка (возможное несовпадение с loot.xml).
        /// </summary>
        public static void NoteOpen(string list, string containerType, bool firstOpen, bool opener)
        {
            try
            {
                string key = list ?? "<null>";
                lock (seenLists)
                {
                    if (seenLists.Count > 300) seenLists.Clear();
                    if (!seenLists.Add(key)) return;
                }
                bool zombie = IsZombieBagList(list);
                bool near = !zombie && list != null && list.IndexOf("zpack", StringComparison.OrdinalIgnoreCase) >= 0;
                string msg = "ЛУТ-ID: lootListName='" + list + "' контейнер=" + containerType + " мешочек зомби=" + (zombie ? "ДА" : "нет") +
                             " первое открытие=" + firstOpen + " открыл игрок=" + opener;
                if (near) PsLog.Error(msg + " — имя содержит 'zpack', но не принято сопоставлением: проверьте ZombiePouch.IsZombieBagList");
                else if (zombie) PsLog.Info(msg);
                else PsLog.Trace(msg);
            }
            catch (Exception) { }
        }

        // Один контейнер — одна проверка, даже если открытие пройдёт через несколько пропатченных перегрузок.
        private static readonly ConditionalWeakTable<object, object> processed = new ConditionalWeakTable<object, object>();
        private static readonly object marker = new object();

        private static bool MarkOnce(object container)
        {
            object dummy;
            if (processed.TryGetValue(container, out dummy)) return false;
            try { processed.Add(container, marker); } catch (ArgumentException) { return false; }
            return true;
        }

        public static int Rolls, PlusOneCount, PlusTwoCount, ExtraStonesGranted;

        /// <summary>
        /// Вызывается из LootPatch.Fill при ПЕРВОМ открытии контейнера со списком мешочка зомби. true — содержимое контейнера изменено.
        /// items — найденные слоты контейнера или null (тогда камни выдаются прямо игроку).
        /// </summary>
        /// <summary>
        /// Правило владельца: без Коллекционеров в мешочке зомби всегда ровно 1 неизвестный камень; с Коллекционерами к нему
        /// добавляется +1 (шанс по таблице) или +2 (шанс по таблице), то есть всего 1, 2 или 3. Все камни лежат в одной ячейке.
        /// Базовое содержимое из loot.xml приводится к 1 (нет камня — добавляется, лишние — убираются).
        /// Значение -1 отключает это (базовое содержимое не трогается, остаётся только вероятность из loot.xml).
        /// </summary>
        public const int BaseUnknownPerBag = PouchMath.ZombieBaseStones;

        public static bool Apply(object container, IList items, string list, bool firstOpen, object opener)
        {
            if (!firstOpen || !IsZombieBagList(list)) return false;
            PsLog.Info("мешочек зомби: первое открытие, список '" + list + "'");
            if (opener == null || !G.IsPlayer(opener)) { PsLog.Trace("мешочек зомби: открывает не игрок — бонус Коллекционера не проверяется"); return false; }
            if (!PouchAuthority.IsAuthoritative()) return false;
            if (!MarkOnce(container)) return false;

            PouchModifiers mods = PouchBonuses.Read(opener);
            double roll;
            ZombieBonus result = PouchMath.RollZombieBonus(StoneRng.Shared, mods.CollectorCount, out roll);
            int extra = (int)result;
            Rolls++;

            ItemValue unknown = ItemClass.GetItem(ActionPatch.UnknownItem, false);
            string where = "-";
            int lost = 0;
            bool containerChanged = false;
            bool unknownOk = unknown != null && !unknown.IsEmpty();

            // Неизвестные камни мешка — в ОДНОЙ ячейке; затем число камней приводится к 1 + бонус.
            int baseUnknown = 0;
            if (items != null && unknownOk)
            {
                bool merged;
                baseUnknown = PouchGrant.Consolidate(items, v => ActionPatch.IsItem(v, ActionPatch.UnknownItem), PouchGrant.StackLimit(unknown), out merged);
                containerChanged |= merged;
                if (merged) PsLog.Info("мешочек зомби: неизвестные камни объединены в одну ячейку (всего " + baseUnknown + ")");
            }
            int delta = items != null && unknownOk ? PouchMath.ZombieStoneDelta(baseUnknown, extra, BaseUnknownPerBag)
                                                   : Math.Max(0, extra);      // слотов нет: известен только бонус
            int toAdd = Math.Max(0, delta);
            if (delta < 0)
            {
                int removed = PouchGrant.RemoveFromSlots(items, v => ActionPatch.IsItem(v, ActionPatch.UnknownItem), -delta);
                containerChanged |= removed > 0;
                PsLog.Info("мешочек зомби: в мешке было " + baseUnknown + " неизвестных камней, оставлено " + (baseUnknown - removed) + " (правило: 1 + бонус)");
            }
            if (toAdd > 0)
            {
                if (!unknownOk)
                {
                    PsLog.Error("мешочек зомби: предмет " + ActionPatch.UnknownItem + " не найден, " + toAdd + " камней не выданы");
                    return false;
                }
                int limit = PouchGrant.StackLimit(unknown);
                int left = toAdd;
                if (items != null)
                {
                    left = PouchGrant.AddToSlots(items, unknown, v => ActionPatch.IsItem(v, ActionPatch.UnknownItem), toAdd, limit);
                    containerChanged |= left < toAdd;
                    where = left == 0 ? "контейнер" : (left < toAdd ? "контейнер+игрок" : "игрок (контейнер полон)");
                }
                else where = "игрок (слоты контейнера не найдены)";

                if (left > 0)
                {
                    int added, dropped;
                    lost = PouchGrant.GiveToPlayer(opener, unknown, left, out added, out dropped);
                    where += " [инвентарь " + added + ", под ноги " + dropped + "]";
                }
                if (lost > 0) PsLog.Error("мешочек зомби: ПОТЕРЯНО неизвестных камней " + lost + " (нет места и нет API дропа)");
            }
            if (extra == 1) PlusOneCount++; else if (extra == 2) PlusTwoCount++;
            ExtraStonesGranted += Math.Max(0, extra - lost);

            if (mods.CollectorCount > 0)
                PsLog.Info("мешочек зомби открыт: Коллекционеров " + mods.CollectorCount + ", результат " + result +
                           ", доп. неизвестных камней " + extra + ", в мешке всего " + PouchMath.ZombieTotalStones(result) + (toAdd > 0 ? " — " + where : ""));

            CollectorOdds o = PouchMath.ZombieOdds(mods.CollectorCount);
            PouchLog.DebugBlock("Pouch",
                "Player=" + PouchLog.PlayerName(opener) + "\n" +
                "PouchType=Zombie\n" +
                "ContainerList=" + list + "\n" +
                "CollectorCount=" + mods.CollectorCount + "\n" +
                "Odds(+1/+2/none)=" + PouchLog.N(o.PlusOne) + "/" + PouchLog.N(o.PlusTwo) + "/" + PouchLog.N(o.None) + "\n" +
                "CollectorRoll=" + PouchLog.N(roll) + "\n" +
                "Result=" + result + "\n" +
                "ExtraUnknownStones=" + extra + "\n" +
                "TotalUnknownStones=" + PouchMath.ZombieTotalStones(result) + " (было в мешке " + baseUnknown + ")\n" +
                "Placed=" + where);
            return containerChanged;
        }
    }

    public static class CraftPouch
    {
        public static int Opened, StonesGranted;

        /// <summary>Число камней из одного крафтового мешочка для игрока p (читает его Коллекционеров сейчас).</summary>
        public static int Roll(Random rng, object player, out int collectors)
        {
            collectors = PouchBonuses.Read(player).CollectorCount;
            Opened++;
            return PouchMath.CraftCount(rng, collectors);
        }

        public static void LogResult(object player, int collectors, int rolled, string inventoryResult)
        {
            StonesGranted += rolled;
            PsLog.Info("мешочек открыт: неизвестных камней " + rolled + (collectors > 0 ? " (Коллекционеров " + collectors + ", максимум " + PouchMath.CraftMax(collectors) + ")" : ""));
            PouchLog.DebugBlock("CraftPouch",
                "Player=" + PouchLog.PlayerName(player) + "\n" +
                "CollectorCount=" + collectors + "\n" +
                "Minimum=" + PouchMath.CraftMin + "\n" +
                "Maximum=" + PouchMath.CraftMax(collectors) + "\n" +
                "RolledCount=" + rolled + "\n" +
                "InventoryResult=" + inventoryResult);
        }
    }
}
