using System.Collections;
// Проверки модуля мешочков вне игры. Сборка (из корня мода):
//   mcs -main:PouchHarness -out:pouch.exe Tools/Tests/GameStubs.cs Tools/Tests/PouchHarness.cs Source/Generation/*.cs Source/Runtime/*.cs Source/Patches/*.cs Source/Commands/*.cs
// В игре эти проверки НЕ выполняются: тут только математика, выдача по слотам и чтение metadata на заглушках.
using System;
using System.Collections.Generic;
using System.Linq;
using PowerStones;
using PowerStones.Generation;

public static class PouchHarness
{
    static int fails;
    static void Check(bool ok, string msg) { Console.WriteLine((ok ? "OK   " : "FAIL ") + msg); if (!ok) fails++; }
    static bool Near(double a, double b, double eps) { return Math.Abs(a - b) <= eps; }

    static EquippedStone Stone(string uid, int bag, bool collectorMeta, bool collectorBuff, bool broken)
    {
        ItemValue iv = new ItemValue();
        if (uid != null) ItemMeta.SetString(iv, StoneMetadata.KeyUid, uid);
        if (bag > 0) ItemMeta.SetInt(iv, PouchBonuses.KeyBagDropBonus, bag);
        if (collectorMeta) ItemMeta.SetInt(iv, PouchBonuses.KeyStoneCollector, 1);
        StoneRoll roll = new StoneRoll { Size = StoneSize.Large, Stars = 3 };
        if (collectorBuff) roll.Buffs.Add(new StoneBuff("large_stone_collector", 1));
        return new EquippedStone { Mod = iv, Roll = roll, ArmorBroken = broken };
    }

    public static int Main()
    {
        // 1-2. Бафф шанса мешочков
        double[] raw = { 0, 30, 50, 60, 90, 120, 150 };
        double[] eff = { 0, 30, 50, 55, 70, 85, 100 };
        for (int i = 0; i < raw.Length; i++) Check(Near(PouchMath.EffectiveBagBonus(raw[i]), eff[i], 1e-9), "эффективный бонус " + raw[i] + " -> " + eff[i]);
        Check(PouchMath.EffectiveBagBonus(-5) == 0 && PouchMath.EffectiveBagBonus(double.NaN) == 0, "отрицательный/NaN бонус = 0");
        Check(Near(PouchMath.EffectiveBagBonus(1000), 50 + 950 / 2.0, 1e-9), "нет жёсткого потолка бонуса (1000 -> 525)");
        Check(Near(PouchMath.FinalChance(5, PouchMath.EffectiveBagBonus(4 * 30), 100), 9.25, 1e-9), "4 больших камня +30%: 5% -> 9.25% (относительно, не 5+85)");
        Check(Near(PouchMath.FinalChance(5, PouchMath.EffectiveBagBonus(60), 100), 7.75, 1e-9), "пример из лога ТЗ: 60 -> 55 -> 7.75%");
        Check(PouchMath.FinalChance(0.05, 0, 1.0) == 0.05, "бонус 0: базовый шанс не меняется");
        Check(PouchMath.FinalChance(0.9, 100, 1.0) == 1.0, "итоговая вероятность не выше 100%");
        Check(PouchMath.FinalChance(1.5, 50, 1.0) == 1.5 && PouchMath.FinalChance(0.0, 80, 1.0) == 0.0, "база выше предела/нулевая не ухудшается и не растёт из нуля");
        // несколько камней
        List<EquippedStone> four = new List<EquippedStone>();
        for (int i = 0; i < 4; i++) four.Add(Stone("u" + i, 30, false, false, false));
        PouchModifiers m4 = PouchBonuses.FromStones(four);
        Check(Near(m4.RawBagBonus, 120, 1e-9) && Near(m4.EffectiveBagBonus, 85, 1e-9), "четыре камня +30: сырой 120, эффективный 85");
        List<EquippedStone> mix = new List<EquippedStone> { Stone("a", 8, false, false, false), Stone("b", 15, false, false, false), Stone("c", 30, false, false, true) };
        Check(Near(PouchBonuses.FromStones(mix).RawBagBonus, 23, 1e-9), "несколько баффов суммируются, сломанная броня не считается (23)");

        // 3. Коллекционер: таблица и множитель 1.125
        double[][] tbl = { new[] { 0.0, 0, 100 }, new[] { 20.0, 5, 75 }, new[] { 30.0, 7.5, 62.5 }, new[] { 42.0, 10, 48 },
                           new[] { 47.25, 11.25, 41.5 }, new[] { 53.15625, 12.65625, 34.1875 } };
        for (int n = 0; n < tbl.Length; n++)
        {
            CollectorOdds o = PouchMath.ZombieOdds(n);
            Check(Near(o.PlusOne, tbl[n][0], 1e-9) && Near(o.PlusTwo, tbl[n][1], 1e-9) && Near(o.None, tbl[n][2], 1e-9),
                  "Коллекционеров " + n + ": +1=" + o.PlusOne + " +2=" + o.PlusTwo + " нет=" + o.None);
        }
        bool sane = true;
        for (int n = 0; n <= 200; n++)
        {
            CollectorOdds o = PouchMath.ZombieOdds(n);
            if (o.PlusOne < 0 || o.PlusTwo < 0 || o.None < -1e-12 || !Near(o.PlusOne + o.PlusTwo + o.None, 100, 1e-9)) sane = false;
        }
        Check(sane, "для 0..200 Коллекционеров вероятности неотрицательны, сумма 100");
        CollectorOdds big = PouchMath.ZombieOdds(12);
        Check(big.None == 0 && Near(big.PlusOne / big.PlusTwo, 42.0 / 10.0, 1e-9), "при переполнении ветви нормируются пропорционально (12)");
        Check(PouchMath.ZombieOdds(-3).None == 100, "отрицательное число Коллекционеров = 0");

        // 4,8. Один результат за открытие, частоты
        Random rng = new Random(12345);
        const int N = 400000;
        int c1 = 0, c2 = 0, c0 = 0; bool badRes = false;
        for (int i = 0; i < N; i++)
        {
            double roll; ZombieBonus b = PouchMath.RollZombieBonus(rng, 2, out roll);
            int v = (int)b; if (v < 0 || v > 2) badRes = true;
            if (v == 1) c1++; else if (v == 2) c2++; else c0++;
        }
        Check(!badRes && c0 + c1 + c2 == N, "одно открытие = ровно один исход (0/+1/+2)");
        Check(Near(100.0 * c1 / N, 30, 0.4) && Near(100.0 * c2 / N, 7.5, 0.3), "частоты при 2 Коллекционерах ~30% / ~7.5%: " + (100.0 * c1 / N) + " / " + (100.0 * c2 / N));
        double r0; Check(PouchMath.RollZombieBonus(rng, 0, out r0) == ZombieBonus.None, "0 Коллекционеров: бонуса нет");

        // 10-11. Крафтовый мешочек
        for (int c = 0; c <= 4; c++)
        {
            int[] seen = new int[20]; int min = 99, max = 0;
            for (int i = 0; i < 200000; i++) { int k = PouchMath.CraftCount(rng, c); seen[k]++; min = Math.Min(min, k); max = Math.Max(max, k); }
            bool uniform = true; int values = 5 + c - 2 + 1;
            for (int k = 2; k <= 5 + c; k++) if (!Near(seen[k] * 1.0 / 200000, 1.0 / values, 0.01)) uniform = false;
            Check(min == 2 && max == 5 + c && uniform, "крафт-мешочек, Коллекционеров " + c + ": " + min + ".." + max + ", равномерно=" + uniform);
        }

        // Чтение камней: Коллекционер, дубли
        List<EquippedStone> coll = new List<EquippedStone>
        {
            Stone("a", 0, true, false, false), Stone("b", 0, false, true, false), Stone("c", 0, true, true, false),   // метка и баф на одном камне = один
            Stone("c", 0, true, true, false),                                                                          // тот же экземпляр второй раз
            Stone("d", 0, true, false, true)                                                                           // сломанная броня
        };
        Check(PouchBonuses.FromStones(coll).CollectorCount == 3, "Коллекционеров 3: один камень = один, дубль и сломанная броня не считаются");

        // 12-13. Выдача: сохранность предметов
        Func<ItemValue, bool> same = v => v != null && v.type == 7;
        Func<ItemValue> proto = () => new ItemValue { type = 7 };
        Random pr = new Random(99);
        bool conserve = true;
        for (int t = 0; t < 20000; t++)
        {
            int size = pr.Next(1, 8), limit = 100;
            ItemStack[] slots = new ItemStack[size];
            int before = 0;
            for (int i = 0; i < size; i++)
            {
                int kind = pr.Next(4);
                if (kind == 0) slots[i] = new ItemStack(new ItemValue { type = 0 }, 0);
                else if (kind == 1) { int cnt = pr.Next(1, 101); slots[i] = new ItemStack(proto(), cnt); before += cnt; }
                else { slots[i] = new ItemStack(new ItemValue { type = 3 }, 5); }
            }
            int extra = pr.Next(1, 4);
            int left = PouchGrant.AddToSlots(slots, proto(), same, extra, limit);
            int after = slots.Where(s => s != null && !s.IsEmpty() && same(s.itemValue)).Sum(s => s.count);
            if (after - before + left != extra || slots.Any(s => s.count > limit)) conserve = false;
            int added, dropped; bool playerFull = pr.Next(2) == 0; int dropOk = pr.Next(2);
            int lost = PouchGrant.GiveUnits(proto(), left, st => !playerFull, st => dropOk == 1, out added, out dropped);
            if (added + dropped + lost != left || (dropOk == 1 && lost != 0)) conserve = false;
        }
        Check(conserve, "выдача: выдано+брошено+потеряно = запрошено, стопки ≤ лимита, без дублей (20000 случайных контейнеров)");
        ItemStack[] full = { new ItemStack(new ItemValue { type = 3 }, 1), new ItemStack(proto(), 100) };
        Check(PouchGrant.AddToSlots(full, proto(), same, 2, 100) == 2, "полный контейнер: ничего не помещается, остаток вернулся вызывающему");
        ItemStack[] stackable = { new ItemStack(proto(), 4), new ItemStack(new ItemValue { type = 0 }, 0) };
        Check(PouchGrant.AddToSlots(stackable, proto(), same, 2, 100) == 0 && stackable[0].count == 6 && stackable[1].IsEmpty(), "доп. камни стакаются с существующими неизвестными");

        // 14. Симуляция
        PouchSimResult sim = PouchSim.Run(100000, 2, 5, new Random(5));
        Check(sim.PlusOne + sim.PlusTwo + sim.NoBonus == sim.Openings, "симуляция: исходы суммируются в число открытий");
        Check(sim.CraftCounts.Sum() == sim.Openings && sim.CraftCounts[0] == 0 && sim.CraftCounts[1] == 0 && sim.CraftCounts.Length == 8, "симуляция: крафт 2..7");
        List<string> text = PouchSim.Format(PouchSim.Run(1000, 0, 5, new Random(1)));
        Check(!text.Any(s => s.StartsWith("+1:") || s.StartsWith("+2:") || s.StartsWith("6:")) && text.Any(s => s.StartsWith("5:")), "0 Коллекционеров: строки +1, +2 и 6.. скрыты");
        foreach (string s in PouchSim.Format(PouchSim.Run(10000, 2, 5, new Random(3)))) Console.WriteLine("   | " + s);

        CorrectionTests();

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED");
        return fails == 0 ? 0 : 1;
    }

    // ================= Корректирующий патч: идентификация мешочка, авторитетность, выдача без потерь и дублей =================

    static PouchFakes.EntityPlayer Opener(int collectors, bool local)
    {
        PouchFakes.EntityPlayer p = local ? new PouchFakes.EntityPlayerLocal() : new PouchFakes.EntityPlayer();
        p.entityId = ++nextEntity;
        ItemValue[] mods = new ItemValue[collectors];
        for (int i = 0; i < collectors; i++)
        {
            mods[i] = StoneItemFactory.Create(StoneSize.Large, 3).itemValue;
            ItemMeta.SetInt(mods[i], PouchBonuses.KeyStoneCollector, 1);
        }
        p.equipment.Slots.Add(new ItemValue { type = 1, Modifications = mods });
        return p;
    }
    static int nextEntity = 100;

    static int UnknownIn(ItemStack[] slots) { int n = 0; foreach (ItemStack x in slots) if (x != null && !x.IsEmpty() && ActionPatch.IsItem(x.itemValue, ActionPatch.UnknownItem)) n += x.count; return n; }

    static void CorrectionTests()
    {
        Func<bool?> defaultProbe = PouchAuthority.ServerProbe;   // настоящая проверка через рефлексию, до подмен в тестах
        // ---- мешок-сущность открывают несколько раз: принудительный камень и награда не набираются при каждом открытии ----
        {
            Check(LootPatch.FirstSight(new object()) && true, "FirstSight: новый объект — первый раз");
            object same = new object(); bool a = LootPatch.FirstSight(same), b = LootPatch.FirstSight(same), c = LootPatch.FirstSight(same);
            Check(a && !b && !c, "FirstSight: тот же объект — true только один раз");
            StoneState.BagForced = true;
            try
            {
                var ent = new PouchFakes.LootEntity(); ent.own = new ItemStack[4];
                for (int k = 0; k < 4; k++) ent.own[k] = new ItemStack(new ItemValue { type = 0 }, 0);
                var bagArg = new PouchFakes.BagWithItems();
                for (int k = 0; k < 4; k++)
                { LootPatch.LootState st; LootPatch.Prefix(new object[] { bagArg, ent, 1 }, out st); LootPatch.Postfix(st); }
                int unknownTotal = 0, cells = 0;
                foreach (ItemStack x in ent.own) if (x != null && !x.IsEmpty() && ActionPatch.IsItem(x.itemValue, ActionPatch.UnknownItem)) { unknownTotal += x.count; cells++; }
                Check(unknownTotal == 1 && cells == 1, "stonebag: мешок открыт 4 раза подряд — в нём ровно 1 принудительный камень в 1 ячейке (получено " + unknownTotal + " в " + cells + ")");
                // базовый камень из loot.xml уже есть: принудительный не добавляется
                var ent2 = new PouchFakes.LootEntity(); ent2.own = new ItemStack[4];
                for (int k = 0; k < 4; k++) ent2.own[k] = new ItemStack(new ItemValue { type = 0 }, 0);
                ent2.own[2] = new ItemStack(new ItemValue { type = 1 }, 1);
                LootPatch.LootState st2; LootPatch.Prefix(new object[] { bagArg, ent2, 1 }, out st2); LootPatch.Postfix(st2);
                int t2 = 0; foreach (ItemStack x in ent2.own) if (x != null && !x.IsEmpty()) t2 += x.count;
                Check(t2 == 1, "в мешке уже есть базовый неизвестный камень: stonebag второй не добавляет");
            }
            finally { StoneState.BagForced = false; }
        }

        // ---- мешок зомби: всегда 1 неизвестный камень (+1/+2 от Коллекционеров), одна ячейка ----
        PouchAuthority.ServerProbe = () => true;
        {
            Func<int, ItemStack[]> mk = n => { var a = new ItemStack[6]; for (int k = 0; k < 6; k++) a[k] = new ItemStack(new ItemValue { type = 0 }, 0); return a; };
            Func<ItemStack[], int[]> count = sl => { int cells = 0, total = 0; foreach (ItemStack x in sl) if (x != null && !x.IsEmpty()) { cells++; total += x.count; } return new[] { cells, total }; };

            // чистая арифметика плана
            Check(PouchMath.ZombieStoneDelta(0, 0, 1) == 1 && PouchMath.ZombieStoneDelta(1, 0, 1) == 0 && PouchMath.ZombieStoneDelta(2, 0, 1) == -1 &&
                  PouchMath.ZombieStoneDelta(1, 2, 1) == 2 && PouchMath.ZombieStoneDelta(0, 1, 1) == 2 && PouchMath.ZombieStoneDelta(5, 1, -1) == 1,
                  "ZombieStoneDelta: нет камня +1, уже 1 → 0, лишний убирается, бонус добавляется, -1 = не трогать базу");
            Check(PouchMath.ZombieTotalStones(ZombieBonus.None) == 1 && PouchMath.ZombieTotalStones(ZombieBonus.PlusOne) == 2 && PouchMath.ZombieTotalStones(ZombieBonus.PlusTwo) == 3,
                  "итог в мешке зомби: 1 / 2 / 3 камня");

            // слияние: две ячейки по 1 → одна ячейка 2, вторая пуста
            { var sl = mk(0); sl[1] = new ItemStack(new ItemValue { type = 1 }, 1); sl[4] = new ItemStack(new ItemValue { type = 1 }, 1);
              bool ch; int tot = PouchGrant.Consolidate(sl, v => ActionPatch.IsItem(v, ActionPatch.UnknownItem), 100, out ch);
              Check(tot == 2 && ch && sl[1].count == 2 && sl[4].IsEmpty(), "две ячейки по 1 неизвестному камню → одна ячейка 2, вторая пуста"); }
            { var sl = mk(0); sl[0] = new ItemStack(new ItemValue { type = 1 }, 5); sl[3] = new ItemStack(new ItemValue { type = 1 }, 2);
              int removed = PouchGrant.RemoveFromSlots(sl, v => ActionPatch.IsItem(v, ActionPatch.UnknownItem), 6);
              Check(removed == 6 && sl[3].IsEmpty() && sl[0].count == 1, "RemoveFromSlots убирает с конца и очищает пустые ячейки"); }

            // без Коллекционеров: пустой мешок → ровно 1 камень
            { var op = Opener(0, true); var sl = mk(0); bool ch = ZombiePouch.Apply(new object(), sl, "zPackReg", true, op); var c = count(sl);
              Check(ch && c[0] == 1 && c[1] == 1, "без Коллекционера: в пустом мешке ровно 1 камень (ячеек " + c[0] + ", камней " + c[1] + ")"); }
            // без Коллекционеров: два базовых → остаётся 1
            { var op = Opener(0, true); var sl = mk(0); sl[0] = new ItemStack(new ItemValue { type = 1 }, 1); sl[3] = new ItemStack(new ItemValue { type = 1 }, 1);
              ZombiePouch.Apply(new object(), sl, "zPackReg", true, op); var c = count(sl);
              Check(c[0] == 1 && c[1] == 1, "без Коллекционера: два базовых камня → остаётся 1 (ячеек " + c[0] + ", камней " + c[1] + ")"); }
            // без Коллекционеров: уже 1 → без изменений
            { var op = Opener(0, true); var sl = mk(0); sl[2] = new ItemStack(new ItemValue { type = 1 }, 1);
              ZombiePouch.Apply(new object(), sl, "zPackReg", true, op); var c = count(sl);
              Check(c[0] == 1 && c[1] == 1, "без Коллекционера: в мешке уже 1 камень — остаётся 1"); }
            // без Коллекционеров: 2000 мешков, всегда 1
            { bool always1 = true; for (int i = 0; i < 2000; i++) { var op = Opener(0, true); var sl = mk(0); ZombiePouch.Apply(new object(), sl, "zPackStrong", true, op); var c = count(sl); if (c[0] != 1 || c[1] != 1) always1 = false; }
              Check(always1, "без Коллекционера во всех 2000 мешков ровно 1 камень"); }

            // с Коллекционерами: частоты 1/2/3 камня по таблице (1, 2 и 3 Коллекционера)
            foreach (int cc in new[] { 1, 2, 3 })
            {
                var odds = PouchMath.ZombieOdds(cc); int[] h = new int[4]; bool oneCell = true; const int M = 30000;
                for (int i = 0; i < M; i++)
                { var op = Opener(cc, true); var sl = mk(0); sl[2] = (i % 2 == 0) ? new ItemStack(new ItemValue { type = 1 }, 1) : sl[2];
                  ZombiePouch.Apply(new object(), sl, "zPackReg", true, op); var c = count(sl); if (c[0] != 1) oneCell = false; h[Math.Min(c[1], 3)]++; }
                Check(oneCell && h[0] == 0 && Near(100.0 * h[1] / M, odds.None, 1.0) && Near(100.0 * h[2] / M, odds.PlusOne, 1.0) && Near(100.0 * h[3] / M, odds.PlusTwo, 0.6),
                      "Коллекционеров " + cc + ": в мешке 1/2/3 камня = " + (100.0 * h[1] / M).ToString("0.#") + "/" + (100.0 * h[2] / M).ToString("0.#") + "/" + (100.0 * h[3] / M).ToString("0.#") +
                      " % (ожид. " + odds.None + "/" + odds.PlusOne + "/" + odds.PlusTwo + "), одна ячейка");
            }
            // много Коллекционеров: максимум 3, минимум 2 (бонус всегда выпадает), одна ячейка
            { int[] hh = new int[5]; bool oneCellMany = true;
              for (int i = 0; i < 1000; i++) { var op = Opener(40, true); var sl = mk(0); ZombiePouch.Apply(new object(), sl, "zPackReg", true, op); var c = count(sl); if (c[0] != 1) oneCellMany = false; hh[Math.Min(c[1], 4)]++; }
              Check(oneCellMany && hh[0] == 0 && hh[1] == 0 && hh[2] > 0 && hh[3] > 0 && hh[4] == 0, "40 Коллекционеров: 2 или 3 камня (" + hh[2] + "/" + hh[3] + "), больше 3 не бывает, одна ячейка"); }
            // базовых уже 3, бонус 0..2: приводится к 1 + бонус
            { bool ok3 = true; for (int i = 0; i < 300; i++) { var op = Opener(1, true); var sl = mk(0); sl[0] = new ItemStack(new ItemValue { type = 1 }, 3);
                ZombiePouch.Apply(new object(), sl, "zPackReg", true, op); var c = count(sl); if (c[0] != 1 || c[1] < 1 || c[1] > 3) ok3 = false; }
              Check(ok3, "в мешке 3 базовых камня: приводится к 1 + бонус (1..3), одна ячейка"); }
        }

        // ---- зелье: уведомление «получен предмет» о служебном предмете подавляется, о прочих — нет ----
        Check(PotionPopupPatch.Prefix(new object[] { new ItemStack(new ItemValue { type = 1 }, 1), true }) == false &&
              PotionPopupPatch.Prefix(new object[] { new ItemStack(new ItemValue { type = 3 }, 1) }) == true &&
              PotionPopupPatch.Prefix(new object[] { "x", 5 }) == true && PotionPopupPatch.Prefix(null) == true,
              "PotionPopupPatch: служебный предмет зелья не показывается справа, остальные предметы и мусорные аргументы — показываются");

        // ---- зелье: служебный предмет убирается, бафф выдаётся ----
        {
            var player = new PouchFakes.PotionPlayer(); var bag = new PouchFakes.BagVoid(5); player.bag = bag;
            bag.Slots.Add(new ItemStack(new ItemValue { type = 1 }, 1));
            var m = typeof(PouchHarness).Assembly.GetType("PowerStones.Runtime.Runtime") ?? typeof(StoneState).Assembly.GetType("PowerStones.Runtime");
            System.Reflection.MethodInfo dm = null;
            foreach (Type t in typeof(StoneState).Assembly.GetTypes()) { var mi = t.GetMethod("DrinkPotions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); if (mi != null) dm = mi; }
            Check(dm != null, "DrinkPotions найден");
            if (dm != null)
            {
                dm.Invoke(null, new object[] { player, bag, "bag" });
                Check(player.Buffs.Added.Count == 1 && player.Buffs.Added[0] == "buffPowerStoneLuckPotion" && bag.Slots[0].IsEmpty(), "служебный предмет зелья убран, бафф buffPowerStoneLuckPotion выдан");
                var p2 = new PouchFakes.PotionPlayer { Fail = true }; var bag2 = new PouchFakes.BagVoid(5); bag2.Slots.Add(new ItemStack(new ItemValue { type = 1 }, 1));
                dm.Invoke(null, new object[] { p2, bag2, "bag" });
                Check(!bag2.Slots[0].IsEmpty(), "бафф выдать не удалось: служебный предмет остаётся (зелье не пропадает)");
            }
        }

        // ---- поиск слотов мешка: не заходить в World/сущности (в игре путь шёл в вещи игрока) ----
        { var ent = new PouchFakes.LootEntity(); string how;
          ent.world = new PouchFakes.World { m_LocalPlayerEntity = new PouchFakes.PlayerHolder() };
          Check(LootItems.Find(ent, out how) == null, "слоты мешка-сущности: поиск не уходит через world в предметы игрока (раньше: world.m_LocalPlayerEntity.itemsOnEnterGame)");
          ent.own = new ItemStack[2];
          IList got = LootItems.Find(ent, out how);
          Check(got != null && ReferenceEquals(got, ent.own), "собственный массив мешка по-прежнему находится (" + how + ")");
          var bagArg = new PouchFakes.BagWithItems();
          IList got2 = LootItems.Find(bagArg, out how);
          Check(got2 != null && ReferenceEquals(got2, bagArg.items), "массив из аргумента Bag находится"); }

        // ---- UI-привязки удачи (логика привязки; сама строка в XML окна — отдельно) ----
        { LuckService.UiLuckLine = "Удача камней: 100"; LuckService.UiPotionLine = "Эффективная удача: 110";
          string v = "x"; bool r = false; LuckUi.BindingPostfix(ref v, "psstoneluck", ref r);
          string v2 = "x"; bool r2 = false; LuckUi.BindingPostfix(ref v2, "psstonepotion", ref r2);
          string v3 = "keep"; bool r3 = false; LuckUi.BindingPostfix(ref v3, "playerlevel_vanilla", ref r3);
          string v4 = null; bool r4 = false; LuckUi.BindingPostfix(ref v4, null, ref r4);
          LuckService.UiLuckTitle = "Удача камней"; LuckService.UiLuckValue = "100"; LuckService.UiPotionTitle = ""; LuckService.UiPotionValue = "";
          string t1 = "", t2 = "", t3 = "x", t4 = "x"; bool q1 = false, q2 = false, q3 = false, q4 = false;
          LuckUi.BindingPostfix(ref t1, "psstonelucktitle", ref q1); LuckUi.BindingPostfix(ref t2, "psstoneluckvalue", ref q2);
          LuckUi.BindingPostfix(ref t3, "psstonepotiontitle", ref q3); LuckUi.BindingPostfix(ref t4, "psstonepotionvalue", ref q4);
          Check(q1 && t1 == "Удача камней" && q2 && t2 == "100" && q3 && t3 == "" && q4 && t4 == "", "строки таблицы статистики: «Удача камней | 100», вторая строка пуста без зелья");
          LuckService.UiPotionTitle = "Эффективная удача"; LuckService.UiPotionValue = "110";
          string u1 = ""; bool w1 = false, w2 = false; string u2 = ""; LuckUi.BindingPostfix(ref u1, "psstonepotiontitle", ref w1); LuckUi.BindingPostfix(ref u2, "psstonepotionvalue", ref w2);
          Check(w1 && u1 == "Эффективная удача" && w2 && u2 == "110", "с зельем: «Эффективная удача | 110»");
          Check(r && v == "Удача камней: 100" && r2 && v2 == "Эффективная удача: 110" && !r3 && v3 == "keep" && !r4, "привязки {psstoneluck}/{psstonepotion} отдают строки; чужие и null не трогаются, исключений нет"); }

        // ---- идентификация мешочка зомби ----
        string[] yes = { "zPackReg", "groupZpackReg", "groupZpackBoss", "zPackNurse", "groupZpackPlague", "zPack", " zPackReg " };
        string[] no = { null, "", "?", "powerStonePouch", "powerStonePouchOpened", "powerStoneUnknown", "zPackets", "mypackZpack", "supplyDrop", "zombieLoot", "lootzPackReg", "ZPACK", "groupZombie" };
        bool idOk = true;
        foreach (string y in yes) if (!ZombiePouch.IsZombieBagList(y)) { idOk = false; Console.WriteLine("   нет совпадения: '" + y + "'"); }
        foreach (string n in no) if (ZombiePouch.IsZombieBagList(n)) { idOk = false; Console.WriteLine("   ложное совпадение: '" + n + "'"); }
        Check(idOk, "идентификация мешочка: zPack*/groupZpack* — да; powerStonePouch*, powerStoneUnknown, подстрока в середине, пусто/«?» — нет");

        // ---- авторитетность ----
        Func<bool?> original = defaultProbe;
        PouchAuthority.ServerProbe = () => null;
        Check(PouchAuthority.IsAuthoritative() == false, "сторона не определена → НЕ авторитетна (раньше возвращалось true)");
        PouchAuthority.ServerProbe = () => { throw new InvalidOperationException("boom"); };
        Check(PouchAuthority.IsAuthoritative() == false, "исключение при определении стороны → НЕ авторитетна");
        PouchAuthority.ServerProbe = () => false;
        Check(PouchAuthority.IsAuthoritative() == false, "клиент (IsServer=false) → награды не выдаёт");
        PouchAuthority.ServerProbe = () => true;
        Check(PouchAuthority.IsAuthoritative() == true, "сервер/хост/одиночная (IsServer=true) → выдаёт");
        PouchAuthority.ServerProbe = original;
        ConnectionManager.Instance = null;
        Check(PouchAuthority.IsAuthoritative() == false, "рефлексия: ConnectionManager.Instance == null → НЕ авторитетна");
        ConnectionManager.Instance = new ConnectionManager { IsServer = true };
        Check(PouchAuthority.IsAuthoritative() == true, "рефлексия: ConnectionManager.Instance.IsServer=true → авторитетна");
        ConnectionManager.Instance = new ConnectionManager { IsServer = false };
        Check(PouchAuthority.IsAuthoritative() == false, "рефлексия: ConnectionManager.Instance.IsServer=false → не авторитетна");
        PouchAuthority.ServerProbe = () => true;

        // ---- подтверждение AddItem подсчётом ----
        ItemStack one = new ItemStack(new ItemValue { type = 7 }, 1);
        var bagVoid = new PouchFakes.BagVoid(1); var h1 = new PouchFakes.Holder { bag = bagVoid };
        Check(PouchGrant.TryAddVerified(h1, one) && bagVoid.Count(7) == 1, "AddItem вернул void, предмет реально добавлен: успех подтверждён подсчётом");
        var bagVoidFull = new PouchFakes.BagVoid(0); var h2 = new PouchFakes.Holder { bag = bagVoidFull };
        Check(!PouchGrant.TryAddVerified(h2, one) && bagVoidFull.Count(7) == 0, "AddItem вернул void, места нет: «ничего не вернулось» НЕ считается успехом");
        var bagLie = new PouchFakes.BagBoolLie(); var h3 = new PouchFakes.Holder { bag = bagLie };
        Check(!PouchGrant.TryAddVerified(h3, one), "AddItem вернул true, но предмет не появился: по подсчёту это НЕ успех");
        var bagBlind = new PouchFakes.BagNoCount(true); var h4 = new PouchFakes.Holder { bag = bagBlind };
        Check(PouchGrant.TryAddVerified(h4, one), "подсчёт недоступен, AddItem вернул явный true → успех");
        var bagBlindVoid = new PouchFakes.BagNoCount(null); var h5 = new PouchFakes.Holder { bag = bagBlindVoid };
        Check(!PouchGrant.TryAddVerified(h5, one), "подсчёт недоступен и AddItem ничего не вернул → успех не подтверждён");
        var h6 = new PouchFakes.Holder { bag = new PouchFakes.BagVoid(0), inventory = new PouchFakes.BagVoid(1) };
        Check(PouchGrant.TryAddVerified(h6, one) && ((PouchFakes.BagVoid)h6.inventory).Count(7) == 1 && ((PouchFakes.BagVoid)h6.bag).Count(7) == 0, "рюкзак полон → пояс принимает; один предмет ровно в одном месте");

        // ---- мешочек зомби целиком (настоящий ZombiePouch.Apply на фейках) ----
        const int N = 30000;
        int[] hist = new int[4]; bool exclusive = true;
        for (int i = 0; i < N; i++)
        {
            var op = Opener(3, true); object cont = new object();
            ItemStack[] slots = { new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0) };
            ZombiePouch.Apply(cont, slots, "zPackReg", true, op);
            int got = UnknownIn(slots); if (got > 3 || got < 1) exclusive = false; else hist[got]++;
        }
        Check(exclusive && hist[0] == 0, "результаты +1 и +2 взаимоисключающие: в мешке всегда 1, 2 или 3 камня (1 базовый + 0/1/2), не больше 3");
        Check(Near(100.0 * hist[1] / N, 48, 1.2) && Near(100.0 * hist[2] / N, 42, 1.2) && Near(100.0 * hist[3] / N, 10, 0.8), "3 Коллекционера через настоящий Apply: 1/2/3 камня ≈48/42/10%: " + (100.0 * hist[1] / N).ToString("0.0") + " / " + (100.0 * hist[2] / N).ToString("0.0") + " / " + (100.0 * hist[3] / N).ToString("0.0"));
        int[] h0 = new int[4];
        for (int i = 0; i < 3000; i++) { var op = Opener(0, true); ItemStack[] sl = { new ItemStack(new ItemValue { type = 0 }, 0) }; ZombiePouch.Apply(new object(), sl, "zPackReg", true, op); h0[UnknownIn(sl)]++; }
        Check(h0[1] == 3000, "0 Коллекционеров: в мешке всегда ровно 1 камень (3000 мешков)");

        // нет повторной выдачи: тот же контейнер второй раз
        { var op = Opener(40, true); object cont = new object();
          ItemStack[] sl = { new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0) };
          ZombiePouch.Apply(cont, sl, "zPackReg", true, op); int first = UnknownIn(sl);
          bool again = ZombiePouch.Apply(cont, sl, "zPackReg", true, op); ZombiePouch.Apply(cont, sl, "zPackReg", true, op);
          Check(first > 0 && !again && UnknownIn(sl) == first, "один контейнер — одна награда: повторные вызовы (несколько перегрузок хука) ничего не добавляют (40 Коллекционеров, награда гарантирована: " + first + ")"); }

        // не тот список / не первое открытие / не игрок / не сервер
        { var op = Opener(40, true); int total = 0;
          foreach (string list in new[] { "powerStonePouch", "powerStonePouchOpened", "supplyDrop", "?", null })
          { ItemStack[] sl = { new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0) }; ZombiePouch.Apply(new object(), sl, list, true, op); total += UnknownIn(sl); }
          Check(total == 0, "крафтовый «Мешочек с камнями», чужие списки и «?»: Коллекционер зомби-мешочка не применяется");
          ItemStack[] s2 = { new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0) };
          ZombiePouch.Apply(new object(), s2, "zPackReg", false, op);
          Check(UnknownIn(s2) == 0, "не первое открытие контейнера: награды нет");
          ZombiePouch.Apply(new object(), s2, "zPackReg", true, new object());
          Check(UnknownIn(s2) == 0, "открывает не игрок: награды нет");
          foreach (Func<bool?> probe in new Func<bool?>[] { () => false, () => null })
          { PouchAuthority.ServerProbe = probe; ItemStack[] s3 = { new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0), new ItemStack(new ItemValue { type = 0 }, 0) };
            ZombiePouch.Apply(new object(), s3, "zPackReg", true, op); total += UnknownIn(s3); }
          PouchAuthority.ServerProbe = () => true;
          Check(total == 0, "клиент и «сторона не определена»: награда не выдаётся (нет двойной выдачи клиент+сервер)"); }

        // полный контейнер и полный инвентарь: ни потери без следа, ни дубля
        { var bagFull = new PouchFakes.BagVoid(0);
          var op = Opener(40, true); op.bag = bagFull;
          ItemStack[] full = { new ItemStack(new ItemValue { type = 3 }, 5), new ItemStack(new ItemValue { type = 3 }, 5) };
          int lostBefore = ZombiePouch.ExtraStonesGranted;
          ZombiePouch.Apply(new object(), full, "zPackReg", true, op);
          Check(UnknownIn(full) == 0 && bagFull.Count(1) == 0, "контейнер и рюкзак полны: камни не появились «из воздуха» ни там ни там (дроп недоступен на заглушках → ошибка в логе, учёт не врёт)");
          Check(ZombiePouch.ExtraStonesGranted == lostBefore, "потерянная выдача НЕ записана как выданная");
          var bagRoom = new PouchFakes.BagVoid(10);
          var op2 = Opener(40, true); op2.bag = bagRoom;
          ItemStack[] full2 = { new ItemStack(new ItemValue { type = 3 }, 5) };
          ZombiePouch.Apply(new object(), full2, "zPackReg", true, op2);
          Check(UnknownIn(full2) == 0 && bagRoom.Count(1) > 0, "контейнер полон, в рюкзаке есть место: камни ушли в рюкзак ровно один раз (" + bagRoom.Count(1) + ")"); }

        // слоты контейнера не найдены → выдача игроку
        { var bagRoom = new PouchFakes.BagVoid(10); var op = Opener(40, true); op.bag = bagRoom;
          ZombiePouch.Apply(new object(), null, "zPackReg", true, op);
          Check(bagRoom.Count(1) > 0, "слотов контейнера нет: награда сразу игроку, один раз (" + bagRoom.Count(1) + ")"); }

        // удалённый клиент (сервер выдаёт): в рюкзак «чужого» игрока сервер не пишет — только под ноги
        { var bagRoom = new PouchFakes.BagVoid(10); var op = Opener(40, false); op.bag = bagRoom;
          ZombiePouch.Apply(new object(), null, "zPackReg", true, op);
          Check(bagRoom.Count(1) == 0, "не локальный игрок: AddItem сервера не вызывается (дроп под ноги), дубля в рюкзаке нет"); }
    }

}

public class ConnectionManager { public static ConnectionManager Instance { get; set; } public bool IsServer { get; set; } }

namespace PouchFakes
{
    public class Entity { public World world; }
    public class World { public Entity m_LocalPlayerEntity; }
    public class PlayerHolder : Entity { public ItemStack[] itemsOnEnterGame = new ItemStack[3]; }
    public class LootEntity : Entity { public ItemStack[] own; public string lootListName = "zPackReg"; }
    public class BagWithItems { public ItemStack[] items = new ItemStack[4]; }
    public class FakeEquip
    {
        public List<ItemValue> Slots = new List<ItemValue>();
        public int GetSlotCount() { return Slots.Count; }
        public ItemValue GetSlotItem(int i) { return Slots[i]; }
    }
    public class EntityPlayer { public int entityId; public FakeEquip equipment = new FakeEquip(); public object bag; public object inventory; public string EntityName = "T"; }
    public class EntityPlayerLocal : EntityPlayer { }
    public class PotionBuffs { public System.Collections.Generic.List<string> Added = new System.Collections.Generic.List<string>(); public bool Fail; public void AddBuff(string n) { if (Fail) throw new InvalidOperationException("no"); Added.Add(n); } }
    public class PotionPlayer { public PotionBuffs Buffs = new PotionBuffs(); public object bag; public bool Fail { set { Buffs.Fail = value; } } }
    public class Holder { public object bag; public object inventory; }

    /// <summary>AddItem возвращает void; место есть, пока слотов меньше Cap. Считает предметы через PerformActionOnSlots.</summary>
    public class BagVoid
    {
        public List<ItemStack> Slots = new List<ItemStack>(); public int Cap;
        public BagVoid(int cap) { Cap = cap; }
        public void PerformActionOnSlots(Action<ItemStack> a) { foreach (ItemStack s in Slots) a(s); }
        public void AddItem(ItemStack st) { if (Slots.Count < Cap) Slots.Add(new ItemStack(st.itemValue.Clone(), st.count)); }
        public int Count(int type) { int n = 0; foreach (ItemStack s in Slots) if (!s.IsEmpty() && s.itemValue.type == type) n += s.count; return n; }
    }
    /// <summary>AddItem врёт: возвращает true, но ничего не кладёт.</summary>
    public class BagBoolLie
    {
        public void PerformActionOnSlots(Action<ItemStack> a) { }
        public bool AddItem(ItemStack st) { return true; }
    }
    /// <summary>Нет PerformActionOnSlots: посчитать нельзя. AddItem возвращает bool или (при null) void.</summary>
    public class BagNoCount
    {
        bool? ret; public BagNoCount(bool? r) { ret = r; }
        public bool AddItem(ItemStack st) { return ret == true; }
    }
}

