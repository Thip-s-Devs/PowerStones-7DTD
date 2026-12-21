// Проверки Вампиризма вне игры: настоящая логика мода (Vampirism, VampirismPatch.Prefix/Postfix, AttackClassifier,
// Armor.Scan, ItemMeta) + ФЕЙКОВЫЕ игровые объекты. Имена игровых полей/методов в фейках — предположения, а не
// проверка настоящей Assembly-CSharp.dll: см. INTEGRATION_REPORT.txt, раздел «Что осталось проверить».
using System;
using System.Collections.Generic;
using PowerStones;
using PowerStones.Generation;

namespace VampTestFakes
{
    public class EntityAlive
    {
        public int entityId; public int Health = 100; public int MaxHp = 100; public bool isEntityRemote;
        public int GetMaxHealth() { return MaxHp; }
        public void AddHealth(int v) { Health = Math.Min(MaxHp, Health + v); }
    }
    public class EntityPlayer : EntityAlive { public string EntityName = "P"; public FakeInv inventory = new FakeInv(); public FakeEquip equipment = new FakeEquip(); }
    public class EntityZombie : EntityAlive { }
    public class EntityTurret : EntityAlive { }
    public class FakeInv { public FakeItemClass holdingItem; }
    public class FakeItemClass { public string Name; public object[] Actions; public string GetItemName() { return Name; } }
    public class ItemActionMelee { }
    public class ItemActionRanged { }
    public class ItemActionDynamite { }
    public class FakeEquip
    {
        public List<ItemValue> Slots = new List<ItemValue>();
        public int GetSlotCount() { return Slots.Count; }
        public ItemValue GetSlotItem(int i) { return Slots[i]; }
    }
    public class DamageSourceEntity
    {
        public int attacker; public string sourceType; public string damageType; public object AttackingItem; public bool isIndirect;
        public int getEntityId() { return attacker; }
    }
}

public static class VampirismTests
{
    static int fails;
    static void Check(bool ok, string msg) { Console.WriteLine((ok ? "OK   " : "FAIL ") + "[Vampirism] " + msg); if (!ok) fails++; }

    static double T;
    static int frame = 1000;
    static readonly Dictionary<int, object> world = new Dictionary<int, object>();
    static int nextId = 1;

    static readonly VampTestFakes.FakeItemClass Knife = new VampTestFakes.FakeItemClass { Name = "meleeWpnKnifeT1", Actions = new object[] { new VampTestFakes.ItemActionMelee() } };
    static readonly VampTestFakes.FakeItemClass Pistol = new VampTestFakes.FakeItemClass { Name = "gunHandgunT1Pistol", Actions = new object[] { new VampTestFakes.ItemActionRanged() } };
    static readonly VampTestFakes.FakeItemClass Grenade = new VampTestFakes.FakeItemClass { Name = "thrownGrenade", Actions = new object[] { new VampTestFakes.ItemActionDynamite() } };
    static readonly VampTestFakes.FakeItemClass Launcher = new VampTestFakes.FakeItemClass { Name = "gunExplosivesT3RocketLauncher", Actions = new object[] { new VampTestFakes.ItemActionRanged() } };

    static VampTestFakes.EntityPlayer Player(params int[] levels)
    {
        var p = new VampTestFakes.EntityPlayer { entityId = nextId++, Health = 1 };
        p.inventory.holdingItem = Knife;
        world[p.entityId] = p;
        // Настоящая экипировка: броня с камнями, уровень читается из metadata через Armor.Scan (профиль кэшируется ≤0,75 с)
        ItemValue[] mods = new ItemValue[levels.Length];
        for (int i = 0; i < levels.Length; i++) mods[i] = Stone(levels[i]);
        p.equipment.Slots.Add(new ItemValue { type = 1, Modifications = mods });
        return p;
    }

    static ItemValue Stone(int lvl)
    {
        ItemValue iv = StoneItemFactory.Create(StoneSize.Medium, 3).itemValue;
        // случайный камень может сам оказаться «Вампиризмом»: уровень задаём всегда, 0 = без Вампиризма (тест не должен мигать)
        ItemMeta.SetInt(iv, VampirismMath.MetadataKey, lvl);
        return iv;
    }

    static VampTestFakes.EntityZombie Zombie(int hp)
    {
        var z = new VampTestFakes.EntityZombie { entityId = nextId++, Health = hp, MaxHp = 1000 };
        world[z.entityId] = z;
        return z;
    }

    static VampTestFakes.DamageSourceEntity Melee(VampTestFakes.EntityPlayer a) { return new VampTestFakes.DamageSourceEntity { attacker = a.entityId, sourceType = "Melee", damageType = "Bashing" }; }
    static VampTestFakes.DamageSourceEntity Bullet(VampTestFakes.EntityPlayer a) { return new VampTestFakes.DamageSourceEntity { attacker = a.entityId, sourceType = "Bullet", damageType = "Piercing" }; }

    // Один удар: Prefix → «игра» отнимает здоровье → Postfix. Возвращает, сколько HP получил атакующий.
    static int Hit(VampTestFakes.EntityPlayer a, VampTestFakes.EntityAlive victim, object src, int dmg, double at, VampTestFakes.EntityPlayer hpOf = null)
    {
        T = at; frame++; UnityEngine.Time.frameCount = frame;
        int before = a.Health;
        object[] args = { src, dmg, false, 1f };
        VampirismPatch.Prefix(victim, args);
        victim.Health -= dmg;                      // игра: здоровье может уйти ниже нуля
        VampirismPatch.Postfix(victim, args);
        return a.Health - before;
    }

    public static int Run()
    {
        fails = 0;
        world.Clear();
        Vampirism.ResetSession();
        Vampirism.Clock = delegate { return T; };
        VampirismPatch.EntityLookup = delegate (int id) { object o; return world.TryGetValue(id, out o) ? o : null; };
        VampirismPatch.ConfigureForTests(1, 0);
        VampirismPatch.Install(new HarmonyLib.Harmony("test"));      // в заглушках типов игры нет: должен вернуть false без исключений
        Vampirism.Healer = VampirismPatch.ApplyHeal;
        PsLog.Debug = false;

        // ---------- таблицы и формула ----------
        int[,] meleeTab = { { 1, 40, 1 }, { 2, 40, 2 }, { 3, 40, 3 }, { 1, 100, 3 }, { 2, 100, 5 }, { 3, 100, 7 }, { 3, 300, 22 } };
        int[,] rangedTab = { { 1, 40, 0 }, { 2, 40, 1 }, { 3, 40, 2 }, { 1, 100, 1 }, { 2, 100, 2 }, { 3, 100, 5 }, { 3, 300, 15 } };
        bool ok = true;
        for (int i = 0; i < meleeTab.GetLength(0); i++)
        {
            ok &= VampirismMath.Heal(meleeTab[i, 1], VampirismMath.Nominal(meleeTab[i, 0], AttackKind.Melee)) == meleeTab[i, 2];
            ok &= VampirismMath.Heal(rangedTab[i, 1], VampirismMath.Nominal(rangedTab[i, 0], AttackKind.Ranged)) == rangedTab[i, 2];
        }
        Check(ok, "таблица ТЗ §6: ближний и огнестрельный, 40/100/300 HP, I–III, округление вниз");
        int pm, am;
        // Правило «только самый высокий уровень»: дополнительные камни не усиливают лечение, проценты не складываются.
        int[] melee = { 0, 3000, 5000, 7500 }, ranged = { 0, 1250, 2500, 5000 };
        bool allCombos = true; int combos = 0;
        for (int x = 1; x <= 3; x++)
        {
            allCombos &= VampirismMath.Effective(new[] { x }, AttackKind.Melee, out pm, out am) == melee[x] && am == 0;
            allCombos &= VampirismMath.Effective(new[] { x }, AttackKind.Ranged, out pm, out am) == ranged[x] && am == 0;
            combos++;
            for (int y = 1; y <= x; y++)
            {
                int hi = Math.Max(x, y);
                allCombos &= VampirismMath.Effective(new[] { x, y }, AttackKind.Melee, out pm, out am) == melee[hi] && pm == melee[hi] && am == 0;
                allCombos &= VampirismMath.Effective(new[] { x, y }, AttackKind.Ranged, out pm, out am) == ranged[hi] && pm == ranged[hi] && am == 0;
                // порядок массива не важен
                allCombos &= VampirismMath.Effective(new[] { y, x }, AttackKind.Melee, out pm, out am) == melee[hi];
                allCombos &= VampirismMath.Effective(new[] { y, x }, AttackKind.Ranged, out pm, out am) == ranged[hi];
                combos++;
            }
        }
        Check(allCombos, "все сочетания уровней (" + combos + " наборов × ближний/огнестрел): итог = номинал максимального уровня, добавки 0");
        Check(VampirismMath.Effective(new[] { 3, 2 }, AttackKind.Melee, out pm, out am) == 7500 && am == 0, "III+II ближний = только III (7,5%)");
        Check(VampirismMath.Effective(new[] { 3, 3 }, AttackKind.Melee, out pm, out am) == 7500 && am == 0, "III+III ближний = только III (7,5%)");
        Check(VampirismMath.Effective(new[] { 2, 1 }, AttackKind.Melee, out pm, out am) == 5000, "II+I ближний = только II (5%)");
        Check(VampirismMath.Effective(new[] { 1, 1 }, AttackKind.Melee, out pm, out am) == 3000, "I+I ближний = только I (3%)");
        Check(VampirismMath.Effective(new[] { 3, 2 }, AttackKind.Ranged, out pm, out am) == 5000, "III+II огнестрельный = только III (5%)");
        Check(VampirismMath.Effective(new[] { 3, 3 }, AttackKind.Ranged, out pm, out am) == 5000, "III+III огнестрельный = только III (5%)");
        Check(VampirismMath.Effective(new[] { 2, 1 }, AttackKind.Ranged, out pm, out am) == 2500, "II+I огнестрельный = только II (2,5%)");
        Check(VampirismMath.Effective(new[] { 1, 1 }, AttackKind.Ranged, out pm, out am) == 1250, "I+I огнестрельный = только I (1,25%)");
        Check(VampirismMath.Effective(new[] { 1, 1, 1, 1, 1 }, AttackKind.Melee, out pm, out am) == 3000, "пять камней I: всё равно 3%");
        Check(VampirismMath.Effective(null, AttackKind.Melee, out pm, out am) == 0 && VampirismMath.Effective(new int[0], AttackKind.Ranged, out pm, out am) == 0, "нет камней = 0");
        Check(VampirismMath.Effective(new[] { 3 }, AttackKind.None, out pm, out am) == 0, "недопустимый тип атаки = 0");
        Check(VampirismMath.Heal(0, 7500) == 0 && VampirismMath.Heal(13, 3000) == 0 && VampirismMath.Heal(34, 3000) == 1, "<1 HP → 0; без округления к ближайшему (13×3%=0,39→0; 34×3%=1,02→1)");
        VampirismProfile mixed = new VampirismProfile(new[] { 1, 3, 2, 0, 9 });
        Check(mixed.Signature == "III,II,I" && mixed.Primary == 3, "профиль: сортировка по убыванию, уровни 0 и 9 отброшены");

        // ---------- 1. 300 урона по цели с 40 HP: лечение от 40 ----------
        T = 0; var a1 = Player(3); var z = Zombie(40);
        int got = Hit(a1, z, Melee(a1), 300, 0.0);
        Check(got == 3 && z.Health < 0, "300 урона по цели с 40 HP: лечение от 40 HP (III ближний = 3, а не 22)");

        // ---------- 6/7. ближний и дальний по таблицам ----------
        var a2 = Player(3); a2.inventory.holdingItem = Knife;
        Check(Hit(a2, Zombie(1000), Melee(a2), 100, 0.0) == 7, "удар ближнего боя: III по 100 HP = 7");
        var a3 = Player(3); a3.inventory.holdingItem = Pistol;
        Check(Hit(a3, Zombie(1000), Bullet(a3), 100, 0.0) == 5, "попадание огнестрела: III по 100 HP = 5");
        var a3b = Player(2); a3b.inventory.holdingItem = Pistol;
        Check(Hit(a3b, Zombie(1000), new VampTestFakes.DamageSourceEntity { attacker = a3b.entityId, sourceType = "Projectile", damageType = "Piercing" }, 100, 0.0) == 2, "лук/арбалет (Projectile) = дальний бой: II по 100 HP = 2");

        // ---------- 3/4/5. запрещённые источники ----------
        var a4 = Player(3); a4.inventory.holdingItem = Launcher;
        Check(Hit(a4, Zombie(1000), new VampTestFakes.DamageSourceEntity { attacker = a4.entityId, sourceType = "Explosion", damageType = "Piercing" }, 100, 0.0) == 0, "взрыв (SourceType=Explosion) не лечит");
        Check(Hit(a4, Zombie(1000), Bullet(a4), 100, 1.0) == 0, "ракетомёт (предмет *Explosives*Rocket*) не лечит даже при типе Bullet");
        a4.inventory.holdingItem = Grenade;
        Check(Hit(a4, Zombie(1000), Bullet(a4), 100, 2.0) == 0, "граната (действие Dynamite / предмет grenade) не лечит");
        a4.inventory.holdingItem = Pistol;
        Check(AttackClassifier.Classify(Bullet(a4), a4, true).Allowed == false, "урон внутри области взрыва не лечит, даже обычным оружием");
        foreach (string bad in new[] { "BlockDamage", "Fire", "Bleeding", "Radiation", "Falling", "Collision", "Trap", "Electrical", "Starve", "Dehydrate" })
            if (AttackClassifier.Classify(new VampTestFakes.DamageSourceEntity { attacker = 1, sourceType = bad, damageType = "Piercing" }, a4, false).Allowed) { Check(false, "источник " + bad + " должен быть запрещён"); }
        foreach (string bad in new[] { "Heat", "Bleeding", "BarbedWire", "Suffocation", "Cold" })
            if (AttackClassifier.Classify(new VampTestFakes.DamageSourceEntity { attacker = 1, sourceType = "Melee", damageType = bad }, a4, false).Allowed) { Check(false, "тип урона " + bad + " должен быть запрещён"); }
        Check(true, "горение/кровотечение/радиация/падение/столкновение/ловушка/электричество/голод/жажда/BarbedWire — запрещены (классификатор)");
        Check(!AttackClassifier.Classify(new VampTestFakes.DamageSourceEntity { attacker = 1, sourceType = "Undef", damageType = "Bashing" }, new VampTestFakes.EntityPlayer(), false).Allowed, "неопознанный тип удара без оружия — отказ (fail closed)");
        Check(!AttackClassifier.Classify(new VampTestFakes.DamageSourceEntity { attacker = 1, sourceType = "Bullet", damageType = "Piercing", isIndirect = true }, a4, false).Allowed, "косвенный урон — отказ");

        // турель/ловушка: атакующий не игрок; игрок-цель; турель-цель
        var turretAtk = new VampTestFakes.EntityTurret { entityId = nextId++ }; world[turretAtk.entityId] = turretAtk;
        var a5 = Player(3);
        int hpBefore = a5.Health;
        { T = 0; frame++; UnityEngine.Time.frameCount = frame; object[] ar = { new VampTestFakes.DamageSourceEntity { attacker = turretAtk.entityId, sourceType = "Bullet" }, 50, false, 1f };
          var zz = Zombie(500); VampirismPatch.Prefix(zz, ar); zz.Health -= 50; VampirismPatch.Postfix(zz, ar); }
        Check(a5.Health == hpBefore, "урон турели (атакующий — не игрок) не лечит игрока");
        Check(Hit(a5, new VampTestFakes.EntityTurret { entityId = nextId++, Health = 500 }, Melee(a5), 10, 5.0) == 0, "удар по турели/технике/торговцу как по цели не лечит");
        var pvp = new VampTestFakes.EntityPlayer { entityId = nextId++, Health = 100 }; world[pvp.entityId] = pvp;
        Check(Hit(a5, pvp, Melee(a5), 10, 6.0) == 0, "удар по другому игроку (PvP) не лечит (AllowPlayerTargets=false)");
        Check(Hit(a5, Zombie(500), Melee(a5), 0, 7.0) == 0 && Vampirism.TrackedPlayers >= 1, "урон 0 (отменён/уклонение) не лечит и не стартует кулдаун");
        Check(Hit(a5, Zombie(500), Melee(a5), 100, 7.1) == 7, "…и следующий удар сразу лечит (кулдауна не было)");

        // ---------- 6a. нет фактической потери HP ----------
        var a6 = Player(3);
        { T = 0; frame++; UnityEngine.Time.frameCount = frame; object[] ar = { Melee(a6), 80, false, 1f }; var zz = Zombie(500);
          VampirismPatch.Prefix(zz, ar); /* игра отменила урон: здоровье не изменилось */ VampirismPatch.Postfix(zz, ar); }
        Check(a6.Health == 1, "удар без фактического уменьшения HP (броня/неуязвимость) не лечит");
        Check(Hit(a6, Zombie(500), Melee(a6), 100, 0.05) == 7, "…и не стартует кулдаун: следующий удар лечит");

        // ---------- 7–14. кулдаун 0,5 с ----------
        var c = Player(3); var zc = Zombie(100000);
        Check(Hit(c, zc, Melee(c), 100, 0.00) == 7, "кулдаун: 0.00 — попадание лечит");
        Check(Hit(c, zc, Melee(c), 100, 0.10) == 0 && Hit(c, zc, Melee(c), 100, 0.20) == 0 && Hit(c, zc, Melee(c), 100, 0.40) == 0, "кулдаун: 0.10/0.20/0.40 игнорируются");
        Check(Hit(c, zc, Melee(c), 100, 0.50) == 7, "кулдаун: 0.50 закончился (таймер не продлён попаданиями 0.10–0.40), лечит");
        Check(Hit(c, zc, Melee(c), 100, 0.55) == 0, "кулдаун: после лечения в 0.50 удар в 0.55 снова внутри кулдауна");
        Check(Hit(c, zc, Melee(c), 100, 1.00) == 7, "кулдаун: 1.00 — следующее подходящее попадание лечит");
        // «0.00 … 0.55» из ТЗ
        var c2 = Player(3); var zc2 = Zombie(100000);
        int sum = Hit(c2, zc2, Melee(c2), 100, 10.00) + Hit(c2, zc2, Melee(c2), 100, 10.10) + Hit(c2, zc2, Melee(c2), 100, 10.20) + Hit(c2, zc2, Melee(c2), 100, 10.40) + Hit(c2, zc2, Melee(c2), 100, 10.55);
        Check(sum == 14, "кулдаун: пример ТЗ 0.00/0.10/0.20/0.40/0.55 → лечат только 0.00 и 0.55 (7+7)");
        // ничего не копится: 5 ударов по 100 внутри кулдауна — следующее лечение от ОДНОГО удара
        var c3 = Player(3); var zc3 = Zombie(100000);
        Hit(c3, zc3, Melee(c3), 100, 20.0); for (int i = 1; i <= 4; i++) Hit(c3, zc3, Melee(c3), 100, 20.0 + 0.1 * i);
        Check(Hit(c3, zc3, Melee(c3), 100, 20.6) == 7, "урон внутри кулдауна не накапливается: следующее лечение считается от одного удара (7, не 35)");
        // кулдаун общий: цели, оружие
        var c4 = Player(3);
        int total = Hit(c4, Zombie(1000), Melee(c4), 100, 30.0) + Hit(c4, Zombie(1000), Melee(c4), 100, 30.0) + Hit(c4, Zombie(1000), Melee(c4), 100, 30.01);
        Check(total == 7, "несколько целей почти одновременно: лечит первое, остальные в кулдауне, урон не суммируется");
        var c5 = Player(3); c5.inventory.holdingItem = Knife;
        int t1 = Hit(c5, Zombie(1000), Melee(c5), 100, 40.0);
        c5.inventory.holdingItem = Pistol;
        int t2 = Hit(c5, Zombie(1000), Bullet(c5), 100, 40.2);
        Check(t1 == 7 && t2 == 0, "кулдаун общий на оружие: ближний, затем огнестрел внутри 0,5 с — игнор");
        // два игрока независимы
        var d1 = Player(3); var d2 = Player(3);
        Check(Hit(d1, Zombie(1000), Melee(d1), 100, 50.0) == 7 && Hit(d2, Zombie(1000), Melee(d2), 100, 50.05) == 7, "кулдаун у каждого игрока свой (мультиплеер: два атакующих)");
        // кулдаун стартует и при нулевом лечении, и при полном здоровье
        var e1 = Player(1); e1.inventory.holdingItem = Pistol;     // I дальний 1,25% от 40 = 0
        int h0 = Hit(e1, Zombie(40), Bullet(e1), 40, 60.0);
        int cdBefore = Vampirism.CooldownIgnored;
        int h1 = Hit(e1, Zombie(1000), Bullet(e1), 400, 60.3);
        Check(h0 == 0 && h1 == 0 && Vampirism.CooldownIgnored == cdBefore + 1, "лечение округлилось до 0 — кулдаун всё равно стартовал");
        var e2 = Player(3); e2.Health = e2.MaxHp;
        Hit(e2, Zombie(1000), Melee(e2), 100, 70.0);
        e2.Health = 50; int hh = Hit(e2, Zombie(1000), Melee(e2), 100, 70.3);
        Check(e2.Health == 50 && hh == 0, "лечение при полном здоровье: кулдаун стартует, здоровье не растёт (удар в 70.3 в кулдауне)");
        var e3 = Player(3); e3.Health = e3.MaxHp;
        Check(Hit(e3, Zombie(1000), Melee(e3), 1000, 80.0) == 0 && e3.Health == 100, "максимальное HP: сверхлимитного здоровья нет");
        var e4 = Player(3); e4.Health = 98;
        Check(Hit(e4, Zombie(1000), Melee(e4), 300, 90.0) == 2 && e4.Health == 100, "лечение обрезается до недостающего HP (22 → 2)");

        // ---------- 15. несколько камней: через настоящий Armor.Scan и metadata ----------
        var m = new VampTestFakes.EntityPlayer { entityId = nextId++, Health = 1 }; world[m.entityId] = m;
        m.inventory.holdingItem = Knife;
        ItemValue armor = new ItemValue { type = 1, Modifications = new[] { Stone(3), Stone(2), Stone(0), Stone(3) } };
        m.equipment.Slots.Add(armor);
        T = 100.0;
        // III+III+II: действует только III = 7,5%; камень без Вампиризма игнорируется; 400 × 7,5% = 30
        int ms = Hit(m, Zombie(1000), Melee(m), 400, 100.0);
        Check(ms == 30, "III+III+II через Armor.Scan и metadata ps_vampirism_level: только III, 7,5% от 400 = 30 (получено " + ms + ")");
        // сквозные проверки: экипировано несколько камней — лечение равно одному старшему (HP цели 1000, урон 400)
        var m2 = Player(2, 1); Check(Hit(m2, Zombie(1000), Melee(m2), 400, 101.0) == 20, "II+I ближний, сквозная: 5% от 400 = 20 (не 21)");
        var m3 = Player(1, 1); Check(Hit(m3, Zombie(1000), Melee(m3), 400, 102.0) == 12, "I+I ближний, сквозная: 3% от 400 = 12");
        var m4 = Player(3, 2); m4.inventory.holdingItem = Pistol; Check(Hit(m4, Zombie(1000), Bullet(m4), 400, 103.0) == 20, "III+II огнестрел, сквозная: 5% от 400 = 20 (не 21)");
        var m5 = Player(3, 3); m5.inventory.holdingItem = Pistol; Check(Hit(m5, Zombie(1000), Bullet(m5), 400, 104.0) == 20, "III+III огнестрел, сквозная: 5% от 400 = 20 (не 22)");
        var m6 = Player(2, 1); m6.inventory.holdingItem = Pistol; Check(Hit(m6, Zombie(1000), Bullet(m6), 400, 105.0) == 10, "II+I огнестрел, сквозная: 2,5% от 400 = 10");
        // кулдаун при нескольких камнях: внутри 0,5 с игнор, после — снова лечит, без накопления
        var m7 = Player(3, 3, 2); var zm7 = Zombie(100000);
        int k0 = Hit(m7, zm7, Melee(m7), 400, 106.00), k1 = Hit(m7, zm7, Melee(m7), 400, 106.30), k2 = Hit(m7, zm7, Melee(m7), 400, 106.50);
        Check(k0 == 30 && k1 == 0 && k2 == 30, "несколько камней + кулдаун: лечит 106.00 и 106.50 (30+30), 106.30 игнор");
        Check(Vampirism.ReadLevel(Stone(0)) == 0 && Vampirism.ReadLevel(Stone(2)) == 2, "ReadLevel: нет ключа → 0, ключ → уровень");
        Vampirism.ResetSession();

        // ---------- 13/17. вложенные override'ы и клиентская сторона ----------
        var n = Player(3); var zn = Zombie(1000);
        { T = 120; frame++; UnityEngine.Time.frameCount = frame; object src = Melee(n); object[] ar = { src, 100, false, 1f };
          int b = n.Health;
          VampirismPatch.Prefix(zn, ar); VampirismPatch.Prefix(zn, ar); VampirismPatch.Prefix(zn, ar);   // Local → Player → Alive
          zn.Health -= 100;
          VampirismPatch.Postfix(zn, ar); VampirismPatch.Postfix(zn, ar); VampirismPatch.Postfix(zn, ar);
          Check(n.Health - b == 7, "цепочка override'ов одного удара даёт одно лечение, а не три"); }
        var cl = Player(3); var zr = Zombie(1000); zr.isEntityRemote = true;
        Check(Hit(cl, zr, Melee(cl), 100, 130.0) == 0, "клиентская сторона (цель isEntityRemote): лечения нет, доверия клиентскому урону нет");
        // «забытый» Postfix (исключение в игре) не ломает следующие удары
        var s = Player(3); var zs = Zombie(1000);
        { T = 140; frame++; UnityEngine.Time.frameCount = frame; object[] ar = { Melee(s), 100, false, 1f }; VampirismPatch.Prefix(zs, ar); /* Postfix не вызван */ }
        Check(Hit(s, Zombie(1000), Melee(s), 100, 140.1) == 7, "незакрытый вызов (исключение в игре) не блокирует следующие удары");
        // очистка
        var f = Player(3); Hit(f, Zombie(1000), Melee(f), 100, 150.0);
        Vampirism.ForgetPlayer(f.entityId);
        f.Health = 1; Vampirism.UpdateEquipment(f.entityId, "F", new[] { 3 });
        Check(Hit(f, Zombie(1000), Melee(f), 100, 150.1) == 7, "ForgetPlayer стирает кулдаун игрока (выход/удаление сущности)");
        int tracked = Vampirism.TrackedPlayers;
        for (int i = 0; i < 300; i++) { var p = Player(3); Hit(p, Zombie(1000), Melee(p), 100, 200.0 + i * 5.0); }
        Check(Vampirism.TrackedPlayers < 120, "словари не растут бесконечно (после 300 игроков записей " + Vampirism.TrackedPlayers + ")");

        // ---------- Debug-вывод не падает ----------
        PsLog.Debug = true;
        var dbg = Player(3, 2); Hit(dbg, Zombie(100), Melee(dbg), 100, 400.0); Hit(dbg, Zombie(100), Melee(dbg), 100, 400.1);
        Hit(dbg, Zombie(100), new VampTestFakes.DamageSourceEntity { attacker = dbg.entityId, sourceType = "Explosion" }, 100, 401.0);
        PsLog.Debug = false;
        Check(true, "Debug-режим: форматирование лога выполнено без исключений");

        Console.WriteLine(fails == 0 ? "VAMPIRISM ALL PASS" : "VAMPIRISM " + fails + " FAILS");
        return fails;
    }
}

#if VAMPIRISM_STANDALONE
public static class VampirismRunner { public static int Main() { return VampirismTests.Run(); } }
#endif
