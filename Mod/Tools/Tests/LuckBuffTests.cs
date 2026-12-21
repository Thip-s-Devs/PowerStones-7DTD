// Проверки баффа камней «Удача», строки «Удача» в статистике (формула эффективной удачи) и опыта за изучение камня.
using System;
using System.Collections.Generic;
using System.Linq;
using PowerStones;
using PowerStones.Generation;

public enum FakeXpType { Other = 0, Kill = 1 }

public class FakeProgression
{
    public int Level = 38;
    public List<string> Calls = new List<string>();
    public bool Throw;
    public int AddLevelExp(int _exp, string _cvarXPName = "_xpOther", FakeXpType _xpType = FakeXpType.Other, bool useBonus = true, bool notifyUI = true)
    {
        if (Throw) throw new InvalidOperationException("boom");
        Calls.Add(_exp + "|" + _cvarXPName + "|" + _xpType + "|" + useBonus + "|" + notifyUI);
        return _exp;
    }
}
public class FakePlayerWithXp { public FakeProgression Progression = new FakeProgression(); }
public class FakePlayerNoXp { }

public static class LuckBuffTests
{
    public static void Run(Action<bool, string> Check)
    {
        // --- формула эффективной удачи ---
        Check(StoneLuck.Effective(76, true, 0) == 84 && StoneLuck.Effective(76, true) == 84, "удача 76 + зелье = 84 (как в логе игры), с нулевым бонусом камней формула прежняя");
        Check(StoneLuck.Effective(76, false, 0) == 76 && StoneLuck.Effective(500, true, 0) == 550 && StoneLuck.Effective(1000, true, 0) == 1100, "без бонуса камней результаты не изменились");
        Check(StoneLuck.Effective(100, false, 5) == 105 && StoneLuck.Effective(76, false, 20) == 91, "баффы камней: 100 +5% = 105; 76 +20% = 91");
        Check(StoneLuck.Effective(76, true, 20) == 99 && StoneLuck.Effective(100, true, 30) == 140, "зелье и баффы камней складываются: 76 +10% +20% = 99; 100 +10% +30% = 140");
        Check(StoneLuck.Effective(1000, false, 30) == 1100 && StoneLuck.Effective(1000, true, 30) == 1100 && StoneLuck.Effective(5000, false, 500) == 1100, "потолок эффективной удачи 1100 сохраняется");
        Check(StoneLuck.Effective(0, true, 50) == 0 && StoneLuck.Effective(100, false, -10) == 100, "уровень 0 даёт 0; отрицательный бонус игнорируется");

        // --- пул и значения ---
        Func<string, BuffDef> def = id => { BuffDef d; return StoneBuffPools.TryGet(id, out d) ? d : null; };
        BuffDef s = def("small_luck"), m = def("medium_luck"), l = def("large_luck");
        Check(s != null && m != null && l != null && s.EffectKey == "stone_luck" && m.EffectKey == "stone_luck" && l.EffectKey == "stone_luck", "в пулах есть small/medium/large «Удача» (effect stone_luck)");
        Check(s.MinMag == 3 && s.MaxMag == 7 && m.MinMag == 8 && m.MaxMag == 15 && l.MinMag == 15 && l.MaxMag == 30, "диапазоны: малый 3–7, средний 8–15, большой 15–30");
        Check(s.Category == BuffCategory.Rare && m.Category == BuffCategory.Rare && l.Category == BuffCategory.Rare && s.Sign == 1 && s.Kind == BuffKind.Percent, "редкость «Удачи» — Rare, процентный бонус");
        StoneText.BuffGroup g;
        Check(StoneText.TryGroupOf("stone_luck", out g) && g == StoneText.BuffGroup.Collection && StoneText.UiLabel(s) == "Удача", "название «Удача», категория «Коллекционирование»");
        Check(StoneText.FormatBuff(new StoneBuff("large_luck", 22)) == "Удача +22%" && StoneText.UiValue(new StoneBuff("small_luck", 5)) == "+5%", "формат строки: «Удача +22%»");

        // --- реальные роллы: значения в диапазоне, бафф встречается ---
        Random rng = new Random(777);
        bool inRange = true; int seen = 0; int[] seenBySize = new int[3];
        for (int i = 0; i < 60000; i++)
        {
            StoneRoll r = StoneRoller.Roll(rng);
            foreach (StoneBuff b in r.Buffs)
            {
                if (b.Def == null || b.Def.EffectKey != "stone_luck") continue;
                seen++; seenBySize[(int)r.Size]++;
                int lo = r.Size == StoneSize.Small ? 3 : r.Size == StoneSize.Medium ? 8 : 15, hi = r.Size == StoneSize.Small ? 7 : r.Size == StoneSize.Medium ? 15 : 30;
                if (b.Raw < lo || b.Raw > hi) inRange = false;
            }
        }
        Check(seen > 0 && seenBySize.All(x => x > 0) && inRange, "ролл: «Удача» выпадает на камнях всех размеров (" + seenBySize[0] + "/" + seenBySize[1] + "/" + seenBySize[2] + "), значения в диапазоне");

        // --- тоталы ---
        StoneRoll r1 = new StoneRoll { Size = StoneSize.Large, Stars = 3 }; r1.Buffs.Add(new StoneBuff("large_luck", 25));
        StoneRoll r2 = new StoneRoll { Size = StoneSize.Small, Stars = 1 }; r2.Buffs.Add(new StoneBuff("small_luck", 4));
        StoneTotals t = StoneTotals.From(new List<StoneRoll> { r1, r2 });
        Check(t.LuckBonus == 29 && !t.SameAs(StoneTotals.From(new List<StoneRoll> { r1 })) && t.ToString().Contains("luck=+29%"), "StoneTotals.LuckBonus суммирует баффы камней (25 + 4 = 29)");
        Check(StoneLuck.Effective(76, true, t.LuckBonus) == StoneLuck.Effective(76, true, 29) && StoneLuck.Effective(76, true, 29) == 106, "строка «Удача» для 76 с зельем и +29% камней = 106");

        // --- опыт за изучение ---
        FakePlayerWithXp p = new FakePlayerWithXp();
        bool ok = StudyXp.Grant(p);
        Check(ok && p.Progression.Calls.Count == 1 && p.Progression.Calls[0] == "500|_xpOther|Other|False|True", "изучение: AddLevelExp(500, без бонусов, с уведомлением) — " + (p.Progression.Calls.Count > 0 ? p.Progression.Calls[0] : "нет вызова"));
        Check(StudyXp.Amount == 500, "награда = 500 опыта");
        FakePlayerWithXp bad = new FakePlayerWithXp(); bad.Progression.Throw = true;
        bool noThrow = true, res = true; try { res = StudyXp.Grant(bad); } catch (Exception) { noThrow = false; }
        Check(noThrow && !res, "ошибка игрового метода не ломает изучение (опыт не выдан, исключения нет)");
        bool noThrow2 = true, res2 = true; try { res2 = StudyXp.Grant(new FakePlayerNoXp()) | StudyXp.Grant(null); } catch (Exception) { noThrow2 = false; }
        Check(noThrow2 && !res2, "нет Progression / нет игрока: тихий отказ");
    }
}
