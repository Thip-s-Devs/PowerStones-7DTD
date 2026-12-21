using System;
using System.Collections.Generic;
using System.Linq;
using PowerStones;
using PowerStones.Generation;

public static class Harness
{
    static int fails;
    static void Check(bool ok, string msg) { Console.WriteLine((ok ? "OK   " : "FAIL ") + msg); if (!ok) fails++; }

    public static int Main()
    {
        string err; Check(StoneConfig.SelfCheck(out err), "StoneConfig.SelfCheck " + err);
        Check(StoneBuffPools.ForSize(StoneSize.Small).Count == 12, "small pool = 12 (10 + бонус мешочков + Удача)");
        Check(StoneBuffPools.ForSize(StoneSize.Medium).Count == 14, "medium pool = 14 (11 + мешочки + Вампиризм + Удача)");
        Check(StoneBuffPools.ForSize(StoneSize.Large).Count == 16, "large pool = 16 (13 + мешочки + Вампиризм + Удача)");

        var rng = new Random(777);
        const int N = 1000000;
        var size = new int[3]; var stars = new int[5];
        int large3 = 0, large5 = 0, wrongCount = 0, singleRepeat = 0, maxBelow3 = 0, badRange = 0, badColor = 0, unknownCh = 0;
        for (int i = 0; i < N; i++)
        {
            var r = StoneRoller.Roll(rng);
            size[(int)r.Size]++; stars[r.Stars - 1]++;
            if (r.Size == StoneSize.Large && r.Stars >= 3) large3++;
            if (r.Size == StoneSize.Large && r.Stars == 5) large5++;
            if (r.Buffs.Count != StoneRoller.BuffCount(r.Size, r.Stars)) wrongCount++;
            foreach (var g in r.Buffs.GroupBy(b => b.Id)) if (g.Count() > 1 && g.First().Def.IsSingle) singleRepeat++;
            foreach (var b in r.Buffs)
            {
                var d = b.Def; int mag = Math.Abs(b.Raw);
                if (d.Pool != r.Size) badRange++;
                if (!d.IsSingle)
                {
                    if (Math.Sign(b.Raw) != d.Sign || mag < d.MinMag || mag > d.MaxMag) badRange++;
                    if (r.Stars < 3 && mag == d.MaxMag) maxBelow3++;
                }
                var t = StoneTotals.From(new List<StoneRoll> { r });
                if (i < 20000 && t.StoneCount != 1) unknownCh++;
            }
            int mx = Math.Max(r.Color.R, Math.Max(r.Color.G, r.Color.B)), mn = Math.Min(r.Color.R, Math.Min(r.Color.G, r.Color.B));
            if (mx < 215 || (mx - mn) < 0.69 * mx) badColor++;
        }
        double k = 1000.0 / N;
        Console.WriteLine("на 1000: small {0:F0} medium {1:F0} large {2:F0}; stars {3:F1}/{4:F1}/{5:F2}/{6:F2}/{7:F2}; large3+ {8:F2} large5 {9:F2}",
            size[0]*k, size[1]*k, size[2]*k, stars[0]*k, stars[1]*k, stars[2]*k, stars[3]*k, stars[4]*k, large3*k, large5*k);
        Check(size[2]*k > 100 && size[2]*k < 150, "large 100-150");
        Check(size[1]*k > 200 && size[1]*k < 300, "medium 200-300");
        Check(large3*k >= 3 && large3*k <= 5, "large 3+★ in 3..5");
        Check(large5*k >= 1 && large5*k <= 2, "large 5★ in 1..2");
        Check(stars[0] > stars[1] && stars[1] > stars[2] && stars[2] > stars[3] && stars[3] > stars[4], "чем больше звёзд — тем реже");
        Check(wrongCount == 0, "число бафов по таблице §3.1");
        Check(singleRepeat == 0, "единичные не повторяются");
        Check(maxBelow3 == 0, "максимум диапазона недоступен при <3★");
        Check(badRange == 0, "значения в диапазоне, знак, пул");
        Check(badColor == 0, "цвет яркий");

        // Старый Коллекционер (множители ×1.3 к размеру/звёздам и ×1.25 к шансу мешочка) удалён целиком: проверяем, что его больше нет
        {
            System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
            bool gone = typeof(StoneConfig).GetField("CollectorBagDropMult", all) == null && typeof(StoneConfig).GetField("CollectorRollMult", all) == null
                && typeof(StoneConfig).GetField("CollectorMinStars", all) == null
                && typeof(StoneRoller).GetMethod("SizeWithCollector", all) == null && typeof(StoneRoller).GetMethod("StarsWithCollector", all) == null
                && typeof(GenerationContext).GetField("Collector", all) == null;
            Check(gone, "старый Коллекционер удалён: констант ×1.25/×1.30/4★, методов SizeWithCollector/StarsWithCollector и GenerationContext.Collector нет");
            // размер и звёзды зависят только от удачи: распределение RollSize/RollStars при Luck 100 = таблица 0.4.1 (625/250/125 на 1000; 678/288/15/10/9)
            int cm = 0, cl = 0, c4 = 0, n2 = 400000; var rng2 = new Random(5);
            for (int i = 0; i < n2; i++) { var sz = StoneRoller.RollSize(rng2); if (sz == StoneSize.Medium) cm++; if (sz == StoneSize.Large) cl++; if (StoneRoller.RollStars(rng2) >= 4) c4++; }
            Check(Math.Abs((double)cm / n2 - 0.25) < 0.004 && Math.Abs((double)cl / n2 - 0.125) < 0.004 && Math.Abs((double)c4 / n2 - 0.019) < 0.0015, "без Коллекционера: medium 25%, large 12.5%, 4★+ 1.9% (множителей нет)");
        }

        // Правило ТЗ §3: medium 5★ слабее large 1★ по совпадающим эффектам (минимум large1★ >= максимум medium)
        int ruleBad = 0;
        foreach (var m in StoneBuffPools.ForSize(StoneSize.Medium))
            foreach (var l in StoneBuffPools.ForSize(StoneSize.Large))
                if (l.EffectKey == m.EffectKey && !m.IsSingle)
                {
                    int lo, hi; StoneRoller.ValueWindow(l, 1, out lo, out hi);
                    int largeMin1 = l.MinMag + lo * l.Step; if (largeMin1 < m.MaxMag) { ruleBad++; Console.WriteLine("  правило: " + m.EffectKey + " large1★min " + largeMin1 + " < medium max " + m.MaxMag); }
                }
        Check(ruleBad == 0, "medium 5★ не сильнее large 1★ (по значению совпадающих эффектов)");

        // metadata round-trip + Totals + имя + тинт
        int rt = 0;
        for (int i = 0; i < 20000; i++)
        {
            var roll = StoneRoller.Roll(rng);
            var st = StoneItemFactory.CreateStack(roll);
            StoneRoll back;
            if (!StoneMetadata.TryRead(st.itemValue, out back)) { rt++; continue; }
            if (back.Size != roll.Size || back.Stars != roll.Stars || back.Color.ToHex() != roll.Color.ToHex() || back.Buffs.Count != roll.Buffs.Count) { rt++; continue; }
            for (int b = 0; b < roll.Buffs.Count; b++) if (back.Buffs[b].Id != roll.Buffs[b].Id || back.Buffs[b].Raw != roll.Buffs[b].Raw) rt++;
            UnityEngine.Color c; if (!StoneItemFactory.TryGetTint(st.itemValue, out c)) rt++;
            if (StoneItemFactory.GetDisplayName(st.itemValue) != StoneText.DisplayName(roll)) rt++;
        }
        Check(rt == 0, "metadata round-trip 20000 камней");
        Console.WriteLine(StoneText.DisplayName(StoneSize.Small, 3) + " | " + StoneText.DisplayName(StoneSize.Large, 1));

        // Totals
        var fixedRoll = new StoneRoll { Size = StoneSize.Large, Stars = 5, Color = new StoneRgb(255,0,0) };
        fixedRoll.Buffs.Add(new StoneBuff("large_food_water_drain", -20));
        fixedRoll.Buffs.Add(new StoneBuff("large_head_damage", 60));
        fixedRoll.Buffs.Add(new StoneBuff("large_head_damage", 58));
        fixedRoll.Buffs.Add(new StoneBuff("large_dodge_chance", 15));
        fixedRoll.Buffs.Add(new StoneBuff("large_new_life", 1));
        var tt = StoneTotals.From(new List<StoneRoll> { fixedRoll });
        Check(tt.Get("food_drain") == 20 && tt.Get("water_drain") == 20 && tt.Get("head_damage") == 118 && tt.Dodge == 15 && tt.NewLife && !tt.Collector, "Totals: " + tt);
        var many = new List<StoneRoll>(); for (int i = 0; i < 6; i++) many.Add(fixedRoll);
        var tm = StoneTotals.From(many);
        Check(tm.Get("food_drain") == 90 && tm.Dodge == 75, "Totals clamp (6 камней): " + tm);
        // битые данные
        var bad = new ItemValue(); StoneRoll tmp;
        Check(!StoneMetadata.TryRead(bad, out tmp), "пустой предмет не камень");
        bad.SetMetadata("ps_ver", 1, TypedMetadataValue.TypeTag.Integer); bad.SetMetadata("ps_size", 9, TypedMetadataValue.TypeTag.Integer);
        Check(!StoneMetadata.TryRead(bad, out tmp), "битый size → false без исключения");

        var pr = new Random(1); var seenN = new HashSet<int>();
        for (int i = 0; i < 2000; i++) seenN.Add(PlaceholderSweep.PouchCount(pr));
        Check(seenN.Count == 4 && seenN.Min() == 2 && seenN.Max() == 5, "мешочек даёт 2..5");
        Check(Disassembler.ShardsFor(StoneSize.Small) == 1 && Disassembler.ShardsFor(StoneSize.Medium) == 2 && Disassembler.ShardsFor(StoneSize.Large) == 3, "осколки 1/2/3");

        var stone = StoneItemFactory.Create(StoneSize.Large, 5).itemValue;
        var rec = new Recipe { IsScrap = true, count = 1, craftingTime = 99f };
        rec.ingredients.Add(new ItemStack(stone, 3));
        Check(Disassembler.Rewrite(rec) && rec.count == 3 && rec.craftingTime == 5f && rec.ingredients[0].count == 1 && rec.ingredients[0].itemValue == stone, "Scrap камня: 3 осколка, 5 с");
        rec.IsScrap = false; Check(!Disassembler.Rewrite(rec), "обычный крафт не трогаем");

        // ---- Карточка описания: категории, цвета, формат строк ----
        int unmapped = 0, longLabel = 0;
        foreach (var d in StoneBuffPools.All)
        {
            StoneText.BuffGroup g0;
            if (!StoneText.TryGroupOf(d.EffectKey, out g0)) { unmapped++; Console.WriteLine("  без категории: " + d.EffectKey); }
            if (StoneText.UiLabel(d).Length > 28) { longLabel++; Console.WriteLine("  длинное название: " + StoneText.UiLabel(d)); }
        }
        Check(unmapped == 0, "у каждого эффекта пулов есть категория цвета");
        Check(longLabel == 0, "названия в карточке ≤ 28 символов (влезают в строку)");
        Check(StoneText.ColorCombat == "E05252" && StoneText.ColorDefense == "4389D5" && StoneText.ColorSurvival == "42A875" &&
              StoneText.ColorGathering == "D99A42" && StoneText.ColorProgress == "B078D8" && StoneText.ColorUtility == "42BFC3" &&
              StoneText.ColorCollection == "D6B94F" && StoneText.ColorStars == "D6B94F" && StoneText.ColorValue == "FFFFFF" && StoneText.ColorDivider == "202020", "цвета категорий (утверждённая палитра), звёзд, значения и линии");
        int maxB = 0; foreach (var row in StoneConfig.BuffCountTable) foreach (int n in row) maxB = Math.Max(maxB, n);
        Check(maxB <= StoneText.CardRows, "строк карточки хватает на максимум бафов (" + maxB + " ≤ " + StoneText.CardRows + ")");
        Func<string, StoneText.BuffGroup> grp = key => { StoneText.BuffGroup g1; StoneText.TryGroupOf(key, out g1); return g1; };
        Check(grp("melee_damage") == StoneText.BuffGroup.Combat && grp("head_damage") == StoneText.BuffGroup.Combat && grp("crit_chance") == StoneText.BuffGroup.Combat, "категория: боевые");
        Check(grp("max_health") == StoneText.BuffGroup.Defense && grp("new_life") == StoneText.BuffGroup.Defense && grp("dodge_chance") == StoneText.BuffGroup.Defense, "категория: защита");
        Check(grp("health_regen") == StoneText.BuffGroup.Survival && grp("food_water_drain") == StoneText.BuffGroup.Survival && grp("stamina_drain") == StoneText.BuffGroup.Survival, "категория: выживание");
        Check(grp("resource_yield") == StoneText.BuffGroup.Gathering && grp("block_damage") == StoneText.BuffGroup.Gathering && grp("tool_durability_drain") == StoneText.BuffGroup.Gathering, "категория: сбор ресурсов");
        Check(grp("experience") == StoneText.BuffGroup.Progress && grp("extra_skill_point") == StoneText.BuffGroup.Progress && grp("loot_stage") == StoneText.BuffGroup.Progress, "категория: развитие");
        Check(grp("run_speed") == StoneText.BuffGroup.Utility && grp("reload_speed") == StoneText.BuffGroup.Utility && grp("ammo_save_chance") == StoneText.BuffGroup.Utility && grp("trade_efficiency") == StoneText.BuffGroup.Utility, "категория: утилитарные");
        Check(grp("stone_collector") == StoneText.BuffGroup.Collection, "категория: коллекционирование");

        Check(StoneText.StarsRow(1) == "\u2605" && StoneText.StarsRow(2) == "\u2605\u2605" && StoneText.StarsRow(3) == "\u2605\u2605\u2605" && StoneText.StarsRow(5) == "\u2605\u2605\u2605\u2605\u2605", "звёзды: 2 звезды = две полные ★, без пустых ☆");
        Check(StoneText.StarsRow(99).Length == 5 && StoneText.StarsRow(0).Length == 1 && !StoneText.StarsRow(2).Contains("\u2606"), "звёзды: границы 1..5, пустых ☆ нет");
        Check(StoneText.StarsRowFull(2) == "\u2605\u2605\u2606\u2606\u2606" && StoneText.StarsRowFull(5) == "\u2605\u2605\u2605\u2605\u2605" && StoneText.StarsRowFull(1) == "\u2605\u2606\u2606\u2606\u2606" && StoneText.StarsRowFull(99).Length == 5, "описание: звёзды с пустыми, всегда 5 символов");
        Check(StoneText.CardTitle(StoneSize.Small) == "Маленький камень" && StoneText.CardTitle(StoneSize.Medium) == "Средний камень" && StoneText.CardTitle(StoneSize.Large) == "Большой камень", "название: только размер, без «силы» и звёзд");

        // примеры из макета владельца
        var s1 = new StoneBuff("small_melee_damage", 8); var s2 = new StoneBuff("small_head_damage", 5);
        var s3 = new StoneBuff("large_run_speed", 20); var s4 = new StoneBuff("large_stone_collector", 1);
        Check(StoneText.RowName(s1) == "[E05252]Урон ближнего боя[-]" && StoneText.RowValue(s1) == "[FFFFFF]+8%[-]", "строка: урон ближнего боя +8% (красный / белый)");
        Check(StoneText.RowName(s2) == "[E05252]Урон в голову[-]" && StoneText.RowValue(s2) == "[FFFFFF]+5%[-]", "строка: урон в голову +5%");
        Check(StoneText.RowName(s3) == "[42BFC3]Скорость бега[-]" && StoneText.RowValue(s3) == "[FFFFFF]+20%[-]", "строка: скорость бега +20% (бирюзовый)");
        Check(StoneText.RowName(s4) == "[D6B94F]Коллекционер камней[-]" && StoneText.RowValue(s4) == "[FFFFFF]+1[-]", "строка: коллекционер камней +1 (золотой)");
        Check(StoneText.UiValue(new StoneBuff("small_food_drain", -10)) == "-10%", "снижение: -10%");
        Check(StoneText.UiValue(new StoneBuff("medium_health_regen", 8)) == "+0.8 HP/с", "регенерация: +0.8 HP/с (значение не изменено)");
        Check(StoneText.UiValue(new StoneBuff("large_new_life", 1)) == "+1" && StoneText.UiLabel(new StoneBuff("large_new_life", 1).Def) == "Новая жизнь", "«Новая жизнь» без пояснений в скобках");

        var sample = new StoneRoll { Size = StoneSize.Small, Stars = 3, Color = new StoneRgb(255, 0, 0) };
        sample.Buffs.Add(s1); sample.Buffs.Add(s2);
        string tip = StoneText.TooltipText(sample);
        Check(tip == "[FFFFFF]Маленький камень ([-][D6B94F]\u2605\u2605\u2605[-][FFFFFF])[-]\n" + StoneText.BuffLinesColored(sample, "") && tip.Split('\n').Length == 3 && !tip.Contains("\u2606") && !tip.Contains("силы") && !tip.Contains("•"),
              "подсказка: звёзды только в названии «Маленький камень (★★★)», без ☆, без отдельной строки звёзд, затем по строке на баф");
        string desc = StoneText.DescriptionText(sample);
        string[] dl = desc.Split('\n');
        Check(dl.Length == 5 && dl[0] == "[FFFFFF]Маленький камень[-]" && dl[1] == "[D6B94F]\u2605\u2605\u2605\u2606\u2606[-]" && dl[2] == StoneText.DividerLine() && dl[3] == StoneText.RowName(s1) + "  " + StoneText.RowValue(s1) && dl[4] == StoneText.RowName(s2) + "  " + StoneText.RowValue(s2),
              "описание: название, ★★★☆☆ (с пустыми), тёмная линия, затем по строке на баф");
        Check(dl[2].StartsWith("[202020]\u2014") && dl[2].EndsWith("[-]") && dl[2].Length == "[202020][-]".Length + StoneText.DividerLength, "линия: цвет #202020, длина = DividerLength символов тире");
        int oldLen = StoneText.DividerLength;
        StoneText.DividerLength = 1; Check(StoneText.DividerLine().Length == "[202020][-]".Length + 5, "линия: минимум 5 символов");
        StoneText.DividerLength = 999; Check(StoneText.DividerLine().Length == "[202020][-]".Length + 120, "линия: максимум 120 символов");
        StoneText.DividerLength = oldLen;

        // старый формат для консоли/лога не менялся
        Check(StoneText.FormatBuff(s1) == "Урон в ближнем бою +8%" && StoneText.DisplayName(StoneSize.Small, 3).StartsWith("Маленький камень ("), "stoneinfo/лог: формат не изменён");


        fails += VampirismTests.Run();
        LuckTests.Run((ok, m) => Check(ok, m));
        LuckBuffTests.Run((ok, m) => Check(ok, m));

        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILS");
        return fails;
    }
}
