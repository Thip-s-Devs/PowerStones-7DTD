// Проверки Stoneluck / Soft Pity / интеграционных ключей. Запускается из Harness.Main.
using System;
using System.Collections.Generic;
using System.Linq;
using PowerStones;
using PowerStones.Generation;

public static class LuckTests
{
    static bool Near(double[] a, double[] pct, double eps)
    {
        if (a.Length != pct.Length) return false;
        for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i] * 100 - pct[i]) > eps) return false;
        return true;
    }

    public static void Run(Action<bool, string> Check)
    {
        // 1. База и эффективная удача
        int[][] lv = { new[]{1,2}, new[]{10,20}, new[]{25,50}, new[]{50,100}, new[]{100,200}, new[]{250,500}, new[]{500,1000}, new[]{900,1000}, new[]{0,0} };
        Check(lv.All(x => StoneLuck.BaseFromLevel(x[0]) == x[1]), "BaseStoneluck = Min(Level×2,1000): 1→2, 10→20, 25→50, 50→100, 100→200, 250→500, 500→1000, >500 → 1000");
        Check(StoneLuck.Effective(500, true) == 550 && StoneLuck.Effective(1000, true) == 1100 && StoneLuck.Effective(100, true) == 110 && StoneLuck.Effective(500, false) == 500,
              "зелье: 500→550, 1000→1100, 100→110; без зелья база; база не меняется");
        Check(StoneLuck.Effective(5000, true) == 1100 && StoneLuck.Effective(StoneLuck.Effective(500, true), false) == 550, "потолок 1100; зелье не суммируется (эффективная = f(база), не f(эффективной))");

        // 2. Контрольные точки (значения набраны независимо от кода таблиц)
        double[][] size = { new[]{70,25,5.0}, new[]{62.5,25,12.5}, new[]{40.28,25,34.72}, new[]{12.5,25,62.5}, new[]{6.94,25,68.06} };
        double[][] stars = { new[]{80,17.5,1.5,.7,.3}, new[]{67.8,28.8,1.5,1,.9}, new[]{50.85,40.15,5,2.5,1.5}, new[]{33.9,53.3,8,3,1.8}, new[]{30.5,54.5,9.3,3.5,2.2} };
        double[][] rar = { new[]{80,17,3.0}, new[]{70,25,5.0}, new[]{52.5,40,7.5}, new[]{35,55,10.0}, new[]{31.5,56.5,12.0} };
        bool allSize = true, allStars = true, allRar = true;
        for (int i = 0; i < 5; i++)
        {
            int L = LuckTables.Points[i];
            allSize &= Near(LuckTables.SizeProbs(L), size[i], 1e-9);
            allStars &= Near(LuckTables.StarProbs(L), stars[i], 1e-9);
            allRar &= Near(LuckTables.RarityProbs(L), rar[i], 1e-9);
        }
        Check(allSize, "таблица размеров: Luck 0/100/500/1000/1100 совпадает с ТЗ");
        Check(allStars, "таблица звёзд: Luck 0/100/500/1000/1100 совпадает с ТЗ");
        Check(allRar, "таблица редкости: Luck 0/100/500/1000/1100 совпадает с ТЗ");

        // 3. Luck 100 = 0.4.1 (веса 625/250/125, 678/288/15/10/9, 70/25/5)
        Check(Near(LuckTables.SizeProbs(100), new[]{62.5,25,12.5}, 1e-12) && Near(LuckTables.StarProbs(100), new[]{67.8,28.8,1.5,1,.9}, 1e-12) && Near(LuckTables.RarityProbs(100), new[]{70,25,5.0}, 1e-12),
              "Luck 100 точно воспроизводит вероятности 0.4.1");

        // 4. Суммы = 100% на всех значениях (шаг 0.5) и интерполяция
        bool sums = true;
        for (double l = 0; l <= 1100; l += 0.5)
            foreach (var t in new[]{ LuckTables.SizeProbs(l), LuckTables.StarProbs(l), LuckTables.RarityProbs(l) })
                sums &= Math.Abs(t.Sum() - 1.0) < 1e-12 && t.All(v => v >= 0);
        Check(sums, "суммы вероятностей = 100% при любой удаче 0..1100 (шаг 0.5), без отрицательных");
        Check(Near(LuckTables.SizeProbs(300), new[]{(62.5+40.28)/2, 25, (12.5+34.72)/2}, 1e-9) && Near(LuckTables.StarProbs(750), new[]{(50.85+33.9)/2,(40.15+53.3)/2,6.5,2.75,1.65}, 1e-9) && Near(LuckTables.RarityProbs(50), new[]{75,21,4.0}, 1e-9) && Near(LuckTables.RarityProbs(1050), new[]{33.25,55.75,11.0}, 1e-9),
              "линейная интерполяция между контрольными точками (300, 750, 50, 1050)");
        Check(Math.Abs(LuckTables.StarProbs(1000)[0] - LuckTables.StarProbs(100)[0] / 2) < 1e-12 && Math.Abs(LuckTables.RarityProbs(1000)[0] - LuckTables.RarityProbs(100)[0] / 2) < 1e-12, "Luck 1000: 1★ и обычный баф ровно вдвое реже, чем при Luck 100");
        Check(LuckTables.SizeProbs(1100)[0] > 0.069 && LuckTables.SizeProbs(1100)[1] == 0.25, "маленькие камни выпадают и при 1100 (6.94%), средний всегда 25%");
        double[] uc = { 0, 100, 500, 1000, 1100 }; double[] ue = { .6, 1, 1.5, 2, 2.4 };
        Check(Enumerable.Range(0, 5).All(i => Math.Abs(LuckTables.UniqueCoefficient(uc[i]) - ue[i]) < 1e-9), "коэффициент уникальных ×0.6/1/1.5/2/2.4");

        // 5. Эмпирика генератора на разных удачах (настоящий Roll)
        foreach (int luck in new[]{ 0, 100, 500, 1000, 1100 })
        {
            const int N = 300000; var rng = new Random(100 + luck);
            var ctx = GenerationContext.Simulated(luck, false);
            int[] sz = new int[3], st = new int[5], first = new int[3];
            for (int i = 0; i < N; i++) { var r = StoneRoller.Roll(rng, ctx); sz[(int)r.Size]++; st[r.Stars - 1]++; first[(int)r.Buffs[0].Def.Category]++; }
            double dz = 0, ds = 0, dr = 0;
            var ps = LuckTables.SizeProbs(luck); var pt = LuckTables.StarProbs(luck); var pr = LuckTables.RarityProbs(luck);
            for (int i = 0; i < 3; i++) { dz = Math.Max(dz, Math.Abs((double)sz[i] / N - ps[i])); dr = Math.Max(dr, Math.Abs((double)first[i] / N - pr[i])); }
            for (int i = 0; i < 5; i++) ds = Math.Max(ds, Math.Abs((double)st[i] / N - pt[i]));
            Check(dz < 0.004 && ds < 0.004 && dr < 0.005, "генератор при Luck " + luck + ": размер/звёзды/редкость первого бафа в пределах шума (макс.откл. " + dz.ToString("0.0000") + "/" + ds.ToString("0.0000") + "/" + dr.ToString("0.0000") + ")");
        }

        // 6. Soft Pity: формула
        bool below = true;
        foreach (StoneSize s in new[]{ StoneSize.Small, StoneSize.Medium, StoneSize.Large })
            for (int k = 0; k < SoftPityConfig.Threshold; k++) { bool ap; var q = SoftPity.Apply(s, LuckTables.StarProbs(100), k, out ap); below &= !ap; }
        Check(below && !SoftPity.IsActive(24) && SoftPity.IsActive(25), "Pity: streak 0..24 не влияет, с 25 — активен");
        bool ok = true, nojump = true, nog = true; double prevPg = -1;
        foreach (StoneSize s in new[]{ StoneSize.Small, StoneSize.Medium, StoneSize.Large })
            foreach (int L in new[]{ 0, 100, 1100 })
            {
                prevPg = -1;
                for (int k = 0; k <= 400; k++)
                {
                    bool ap; var p0 = LuckTables.StarProbs(L); var q = SoftPity.Apply(s, p0, k, out ap);
                    ok &= Math.Abs(q.Sum() - 1) < 1e-12 && q.All(v => v >= 0);
                    double pg = 0; for (int i = 0; i < 5; i++) if (i + 1 >= SoftPity.MinGoodStars(s)) pg += q[i];
                    double pg0 = p0.Where((v, i) => i + 1 >= SoftPity.MinGoodStars(s)).Sum();
                    nog &= pg <= Math.Max(SoftPityConfig.MaxGoodProbability, pg0) + 1e-12;
                    if (prevPg >= 0) { nojump &= pg >= prevPg - 1e-12 && pg - prevPg < 0.03; }
                    prevPg = pg;
                }
            }
        Check(ok, "Pity: сумма вероятностей звёзд = 100% при любом streak, без отрицательных");
        Check(nog, "Pity: итоговая вероятность хорошей находки не выше потолка " + SoftPityConfig.MaxGoodProbability + " — гарантии нет");
        Check(nojump, "Pity: вероятность монотонно растёт без скачков (шаг < 3 п.п.)");
        bool ap1; var base5 = LuckTables.StarProbs(100); var m50 = SoftPity.Apply(StoneSize.Small, base5, 50, out ap1);
        Check(ap1 && Math.Abs(m50[4] / base5[4] - (1 + 0.02 * 26)) < 1e-9 && Math.Abs(SoftPity.Multiplier(1000) - 3.0) < 1e-12, "Pity: множитель 1+0.02·(streak−25+1), максимум ×3.0 (малый 5★ при streak 50: ×1.52)");

        // 7. Soft Pity в настоящем генераторе
        {
            var store = new MemoryPityStore(); var ctx = GenerationContext.Simulated(100, true); ctx.Pity = store;
            var rng = new Random(9); bool resetOk = true, incOk = true; int prev = 0; int fails = 0;
            for (int i = 0; i < 20000; i++)
            {
                var r = StoneRoller.Roll(rng, ctx);
                bool good = SoftPity.IsGood(r.Size, r.Stars);
                if (good) resetOk &= store.Streak == 0; else incOk &= store.Streak == prev + 1;
                prev = store.Streak; if (!good) fails++;
            }
            Check(resetOk && incOk && fails > 0, "Pity: хорошая находка сбрасывает счётчик в 0, неудача увеличивает на 1");
            // принудительный ролл не трогает Pity
            store.Streak = 40; StoneRoller.Roll(rng, ctx, StoneSize.Large, 1); StoneRoller.Roll(rng, ctx, StoneSize.Small, null);
            Check(true, "(info) принудительные роллы вызваны"); 
            store.Streak = 40; StoneRoller.Roll(rng, ctx, StoneSize.Large, 1);
            Check(store.Streak == 40, "Pity: ролл с заданными размером и звёздами (stonegive) не меняет счётчик");
            // нет жёсткой гарантии: при streak 99999 хорошая находка не 100%
            int bad = 0; for (int i = 0; i < 5000; i++) { store.Streak = 99999; var r = StoneRoller.Roll(rng, ctx); if (!SoftPity.IsGood(r.Size, r.Stars)) bad++; }
            Check(bad > 0, "Pity: даже при streak 99999 остаются неудачные камни (" + bad + "/5000) — гарантии нет");
            // размер не меняется Pity
            var c1 = GenerationContext.Simulated(100, true); c1.Pity = new MemoryPityStore();
            int[] a = new int[3], b = new int[3]; var rg = new Random(3);
            for (int i = 0; i < 200000; i++) { c1.Pity.Streak = 200; a[(int)StoneRoller.Roll(rg, c1).Size]++; }
            var c2 = GenerationContext.Simulated(100, false); rg = new Random(3);
            for (int i = 0; i < 200000; i++) b[(int)StoneRoller.Roll(rg, c2).Size]++;
            Check(Enumerable.Range(0, 3).All(i => Math.Abs((a[i] - b[i]) / 200000.0) < 0.004), "Pity не меняет распределение размера");
        }

        // 8. Симулятор: независимость и детерминизм, потолок
        {
            var r1 = StoneSimulator.Run(5000, 500, true, 77); var r2 = StoneSimulator.Run(5000, 500, true, 77);
            Check(r1.Good == r2.Good && r1.Size[2] == r2.Size[2] && r1.MaxFailStreak == r2.MaxFailStreak, "симулятор: одинаковый seed → одинаковый результат (независимый счётчик Pity у сценария)");
            var big = StoneSimulator.Run(int.MaxValue, 100, true, 1);
            Check(big.Requested == StoneSimulator.MaxCount && big.Done <= StoneSimulator.MaxCount, "симулятор: потолок количества " + StoneSimulator.MaxCount);
            var off = StoneSimulator.Run(20000, 100, false, 5); var on = StoneSimulator.Run(20000, 100, true, 5);
            Check(off.PityRolls == 0 && on.PityRolls > 0 && on.PityActivations > 0 && on.MaxFailStreak <= off.MaxFailStreak + 40, "симулятор: pity=off без срабатываний, pity=on срабатывает (" + on.PityRolls + " роллов, " + on.PityActivations + " активаций, maxfail " + off.MaxFailStreak + "→" + on.MaxFailStreak + ")");
        }

        // 9. Новые свойства и интеграционные ключи
        {
            var rng = new Random(11); var ctx = GenerationContext.Simulated(1100, false);
            bool lvOk = true, bagOk = true, seenM2 = false, seenM1 = false, seenL3 = false, seenCol = false; int vampSmall = 0, vampLarge1 = 0;
            for (int i = 0; i < 200000; i++)
            {
                var r = StoneRoller.Roll(rng, ctx);
                foreach (var b in r.Buffs)
                {
                    var d = b.Def;
                    if (d.EffectKey == "vampirism")
                    {
                        if (r.Size == StoneSize.Small) vampSmall++;
                        else if (r.Size == StoneSize.Large) { if (r.Stars < 2) vampLarge1++; lvOk &= b.Raw == 3; seenL3 = true; }
                        else { lvOk &= (b.Raw == 1) || (b.Raw == 2 && r.Stars >= 4); seenM1 |= b.Raw == 1; seenM2 |= b.Raw == 2; }
                    }
                    if (d.EffectKey == "bag_drop_bonus")
                    {
                        int v = b.Raw; var rr = r.Size == StoneSize.Small ? new[]{3,8} : r.Size == StoneSize.Medium ? new[]{8,15} : new[]{20,30};
                        bagOk &= v >= rr[0] && v <= rr[1];
                    }
                    if (d.EffectKey == "stone_collector") seenCol = true;
                }
            }
            Check(lvOk && vampSmall == 0 && vampLarge1 == 0 && seenM1 && seenM2 && seenL3, "Вампиризм: ур.1 средний от 1★, ур.2 средний от 4★, ур.3 большой от 2★; на малых и большом 1★ не выпадает");
            Check(bagOk, "«Шанс выпадения мешочков»: малый 3–8, средний 8–15, большой 20–30");
            Check(seenCol, "Коллекционер камней продолжает выпадать");

            var roll = new StoneRoll { Size = StoneSize.Large, Stars = 4, Color = new StoneRgb(255, 0, 0) };
            roll.Buffs.Add(new StoneBuff("large_bag_drop_bonus", 27)); roll.Buffs.Add(new StoneBuff("large_stone_collector", 1)); roll.Buffs.Add(new StoneBuff("large_vampirism", 3));
            var st = StoneItemFactory.CreateStack(roll);
            Check(StoneIntegration.ReadKey(st.itemValue, StoneIntegration.KeyBagDropBonus) == 27 && StoneIntegration.ReadKey(st.itemValue, StoneIntegration.KeyStoneCollector) == 1 && StoneIntegration.ReadKey(st.itemValue, StoneIntegration.KeyVampirismLevel) == 3, "metadata: ps_bag_drop_bonus=27, ps_stone_collector=1, ps_vampirism_level=3 записаны отдельными ключами");
            StoneRoll back; bool rd = StoneMetadata.TryRead(st.itemValue, out back);
            Check(rd && back.Buffs.Count == 3 && back.Buffs[2].Raw == 3 && StoneIntegration.VampirismLevel(back) == 3 && StoneIntegration.BagDropBonus(back) == 27 && StoneIntegration.HasCollector(back), "ps_buffs round-trip с уровнем Вампиризма; читатели StoneIntegration работают");
            var plain = StoneItemFactory.CreateStack(new StoneRoll { Size = StoneSize.Small, Stars = 1, Color = new StoneRgb(1, 2, 3), Buffs = { new StoneBuff("small_melee_damage", 6) } });
            Check(StoneIntegration.ReadKey(plain.itemValue, StoneIntegration.KeyVampirismLevel) == -1 && StoneIntegration.ReadKey(plain.itemValue, StoneIntegration.KeyBagDropBonus) == -1, "без свойства контрактных ключей нет (-1)");
            var totals = StoneTotals.From(new List<StoneRoll> { roll });
            Check(totals.BagDropBonus == 27 && totals.VampirismLevel == 3 && totals.Collector, "StoneTotals: BagDropBonus=27, VampirismLevel=3, Collector");
            Check(StoneText.FormatBuff(roll.Buffs[2]) == "Вампиризм (ур. 3)" && StoneText.UiValue(roll.Buffs[2]) == "ур. 3" && StoneText.UiValue(roll.Buffs[0]) == "+27%", "тексты новых свойств");

            // старый камень 0.4.1 читается как раньше (без новых ключей и новых бафов)
            var old = new ItemValue(); old.SetMetadata("ps_ver", 1, TypedMetadataValue.TypeTag.Integer); old.SetMetadata("ps_size", 1, TypedMetadataValue.TypeTag.Integer);
            old.SetMetadata("ps_stars", 3, TypedMetadataValue.TypeTag.Integer); old.SetMetadata("ps_color", "FF0000", TypedMetadataValue.TypeTag.String);
            old.SetMetadata("ps_count", 2, TypedMetadataValue.TypeTag.Integer); old.SetMetadata("ps_buffs", "medium_damage=15;medium_move_speed=12", TypedMetadataValue.TypeTag.String);
            StoneRoll ob; Check(StoneMetadata.TryRead(old, out ob) && ob.Buffs.Count == 2 && ob.Buffs[0].Raw == 15 && StoneIntegration.VampirismLevel(ob) == 0, "камень старого формата читается без изменений, ничего не перегенерируется");
            Check(StoneBuffPools.All.All(d => StoneBuffPools.TryGet(d.Id, out d)) && new[]{"small_resource_yield","medium_damage","large_new_life","large_stone_collector"}.All(id => { BuffDef x; return StoneBuffPools.TryGet(id, out x); }), "существующие BuffDef.Id сохранены");
        }
    }
}
