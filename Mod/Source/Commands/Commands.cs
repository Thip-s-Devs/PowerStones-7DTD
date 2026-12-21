using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PowerStones.Generation;

namespace PowerStones
{
    public class ConsoleCmdStoneBag : PsCommand
    {
        protected override string Name { get { return "stonebag"; } }
        protected override string Help { get { return "stonebag [on|off|spawn] - 100% мешочек с камнем у убитых зомби (до выхода из мира)"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            string mode = args.Count > 0 ? args[0].ToLowerInvariant() : "on";
            if (mode == "off") { StoneState.BagForced = false; Out("stonebag выключен"); return; }
            if (mode != "on" && mode != "spawn") { Out(Help); return; }
            if (!Hooks.Ok("loot")) Out("ВНИМАНИЕ: хук лута не встал, камень в мешочек добавлен не будет");

            StoneState.BagForced = true;
            if (mode == "spawn")
            {
                Spawn(SenderPlayer(sender));
                Out("Мешочек создан рядом. stonebag остаётся включённым (stonebag off).");
                return;
            }
            Out(Hooks.Ok("bagdrop")
                ? "stonebag включён: убитые зомби оставляют мешочек, в нём будет камень"
                : "ВНИМАНИЕ: хук смерти зомби не встал; используй 'stonebag spawn'");
        }

        private static void Spawn(object p)
        {
            object id = Refl.Call(Refl.TypeByName("EntityClass"), "FromString", "EntityLootContainerRegular");
            UnityEngine.Vector3 pos = G.Position(p) + new UnityEngine.Vector3(1f, 1f, 1f);
            object bag = Refl.Call(Refl.TypeByName("EntityFactory"), "CreateEntity", id, pos);
            if (bag == null) throw new InvalidOperationException("EntityFactory.CreateEntity вернул null (EntityLootContainerRegular не найден?)");
            if (Refl.Call(G.World(), "SpawnEntityInWorld", bag) == null) { /* void */ }
        }
    }

    public class ConsoleCmdStoneGive : PsCommand
    {
        protected override string Name { get { return "stonegive"; } }
        protected override string Help { get { return "stonegive N [small|medium|large|unknown|pouch|potion] [1-5] - выдать N камней (N до 100)"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            int n, stars = 0;
            StoneSize? size = null;
            if (args.Count < 1 || args.Count > 3 || !int.TryParse(args[0], out n) || n < 1 || n > 100) { Out(Help); return; }
            if (args.Count == 2 && args[1].ToLowerInvariant() == "unknown")
            {
                ItemValue proto = ItemClass.GetItem("powerStoneUnknown", false);
                if (proto == null || proto.IsEmpty()) { Out("предмет powerStoneUnknown не найден (Config/items.xml не загрузился?)"); return; }
                Out("неизвестные камни x" + n + " - " + Give(sender, new ItemStack(proto.Clone(), n)));
                return;
            }
            if (args.Count == 2 && args[1].ToLowerInvariant() == "potion")
            {
                ItemValue pot = ItemClass.GetItem(StoneLuck.PotionItem, false);
                if (pot == null || pot.IsEmpty()) { Out("предмет " + StoneLuck.PotionItem + " не найден (Config/items.xml не загрузился?)"); return; }
                // по одному предмету (как мешочки): результат не зависит от того, как игра режет стопку
                int given = 0; string lastWhere = "";
                for (int i = 0; i < n; i++) { lastWhere = Give(sender, new ItemStack(pot.Clone(), 1)); given++; }
                Out("Зелье удачи x" + given + " - " + lastWhere);
                return;
            }
            if (args.Count == 2 && args[1].ToLowerInvariant() == "pouch")
            {
                ItemValue pouch = ItemClass.GetItem("powerStonePouch", false);
                if (pouch == null || pouch.IsEmpty()) { Out("предмет powerStonePouch не найден"); return; }
                for (int i = 0; i < n; i++) Out("мешочек - " + Give(sender, new ItemStack(pouch.Clone(), 1)));
                return;
            }
            if (args.Count > 1)
            {
                switch (args[1].ToLowerInvariant())
                {
                    case "small": size = StoneSize.Small; break;
                    case "medium": size = StoneSize.Medium; break;
                    case "large": size = StoneSize.Large; break;
                    default: Out(Help); return;
                }
            }
            if (args.Count > 2 && (size == null || !int.TryParse(args[2], out stars) || stars < 1 || stars > 5)) { Out(Help); return; }

            for (int i = 0; i < n; i++)
            {
                // случайный камень выдаётся с удачей игрока, но Soft Pity не меняется (commitPity=false)
                ItemStack s = size == null ? StoneItemFactory.CreateRandom(GenerationContext.ForPlayer(SenderPlayer(sender), GenSource.ConsoleGive, false))
                    : stars == 0 ? StoneItemFactory.Create(size.Value)
                    : StoneItemFactory.Create(size.Value, stars);
                string where = Give(sender, s);
                Out((i + 1) + ". " + Describe(s.itemValue) + "\n   - " + where);
            }
        }
    }

    public class ConsoleCmdStoneStats : PsCommand
    {
        protected override string Name { get { return "stonestats"; } }
        protected override string Help { get { return "stonestats [N] - N сухих роллов (по умолчанию 1000, до 100000): размеры × звёзды"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            int n = 1000;
            foreach (string a in args)
            {
                if (!int.TryParse(a, out n) || n < 1 || n > 100000) { Out(Help); return; }    // режим «collector» удалён: Коллекционер не влияет на размер и звёзды
            }

            Random rng = new Random();
            int[,] table = new int[3, 5];
            int[] cat = new int[3];
            int[] buffCount = new int[16];
            int badCount = 0, repeated = 0;
            Dictionary<string, int> perBuff = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                StoneRoll r = StoneRoller.Roll(rng, null, null);
                table[(int)r.Size, r.Stars - 1]++;
                if (r.Buffs.Count != StoneRoller.BuffCount(r.Size, r.Stars)) badCount++;
                HashSet<string> seen = new HashSet<string>();
                foreach (StoneBuff b in r.Buffs)
                {
                    BuffDef d = b.Def;
                    cat[(int)d.Category]++;
                    int c; perBuff.TryGetValue(b.Id, out c); perBuff[b.Id] = c + 1;
                    if (!seen.Add(b.Id)) repeated++;
                }
            }

            double k = 1000.0 / n;
            Out("stonestats: " + n + " роллов, нарушений таблицы §3.1: " + badCount);
            Out("размер  |    1★     2★     3★     4★     5★ | всего     % | 3★+");
            int[] totals = new int[3];
            for (int s = 0; s < 3; s++)
            {
                int total = 0; string row = "";
                for (int c = 0; c < 5; c++) { total += table[s, c]; row += table[s, c].ToString().PadLeft(7); }
                totals[s] = total;
                Out(((StoneSize)s).ToString().PadRight(8) + "|" + row + " |" + total.ToString().PadLeft(6) +
                    (100.0 * total / n).ToString("F1").PadLeft(6) + " |" + (table[s, 2] + table[s, 3] + table[s, 4]).ToString().PadLeft(4));
            }
            int stars3 = table[2, 2] + table[2, 3] + table[2, 4];
            Out("На 1000: large=" + (totals[2] * k).ToString("F0") + " (ориент. 100–150), medium=" + (totals[1] * k).ToString("F0") +
                " (200–300), small=" + (totals[0] * k).ToString("F0") + "; large 3★+=" + (stars3 * k).ToString("F1") +
                " (3–5), large 5★=" + (table[2, 4] * k).ToString("F2") + " (1–2)");
            Out("Категории бафов: обычные " + cat[0] + ", редкие " + cat[1] + ", очень редкие " + cat[2] +
                "; повторов обычного баффа на камне: " + repeated);
            Out("Редкие строки сильно прыгают на 1000; для оценки баланса берите stonestats 100000.");
        }
    }

    public class ConsoleCmdStoneInfo : PsCommand
    {
        protected override string Name { get { return "stoneinfo"; } }
        protected override string Help { get { return "stoneinfo - камень в руках; если в руках нет - все камни в рюкзаке/на поясе/в броне"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            object p = LocalPlayer(sender);
            if (p == null) { Out("stoneinfo работает только в одиночной игре и на хосте"); return; }

            ItemValue held = Refl.Get(Refl.Get(p, "inventory"), "holdingItemItemValue") as ItemValue;
            if (held != null && StoneMetadata.IsStone(held))
            {
                Out("в руках: " + Describe(held));
                foreach (string k in StoneMetadata.AllKeys) Out("   " + k + " = " + (ItemMeta.GetString(held, k) ?? "<нет>"));
                return;
            }

            int found = 0, bases = 0;
            foreach (string holder in new[] { "inventory", "bag" })
            {
                object h = Refl.Get(p, holder);
                List<ItemStack> stacks = StacksOf(h);
                Out("просмотрено в " + holder + " (" + (h == null ? "НЕТ ОБЪЕКТА" : h.GetType().Name) + ", источник: " + StacksSource + "): " + stacks.Count + " стеков");
                foreach (ItemStack s in stacks)
                {
                    if (StoneMetadata.IsStone(s.itemValue)) { found++; Out(holder + ": " + Describe(s.itemValue)); }
                    else if (StoneState.IsStoneBase(s.itemValue)) bases++;
                }
            }
            if (bases > 0) Out("НЕ роллованных заготовок камня (без metadata): " + bases + " — хук лута их не заменил, включите stonedebug on и откройте мешочек");
            foreach (EquippedStone e in Armor.Scan(p))
            { found++; Out("в броне (слот " + e.Slot + (e.ArmorBroken ? ", броня сломана" : "") + "): " + Describe(e.Mod)); }
            if (found == 0) Out("Камней не найдено (stonegive 3 — выдать).");
        }
    }

    public class ConsoleCmdStoneFx : PsCommand
    {
        protected override string Name { get { return "stonefx"; } }
        protected override string Help { get { return "stonefx - что сейчас применено от камней в броне, CVar, хуки, счётчики"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            object p = LocalPlayer(sender);
            if (p == null) { Out("stonefx работает только в одиночной игре и на хосте"); return; }
            Out("Хуки: " + Hooks.StatusLine());
            Out("Тиков: " + Runtime.TickCount + ", эффекты: " + (Runtime.Local.Any ? Runtime.Local.ToString() : "нет камней в броне"));
            foreach (EquippedStone e in Armor.Scan(p))
                Out("  слот " + e.Slot + (e.ArmorBroken ? " (сломана)" : "") + ": " + StoneText.DisplayName(e.Roll));
            foreach (string line in Armor.Dump(p)) Out(line);
            StringBuilder sb = new StringBuilder();
            foreach (string ch in StatChannels.All)
            {
                int v = 0;
                for (int b = 0; b < StatChannels.Bits; b++) if (Runtime.GetCVar(p, StatChannels.CVar(ch, b)) > 0.5f) v += 1 << b;
                if (v != 0) sb.Append(ch).Append('=').Append(v).Append(' ');
            }
            Out("CVar игрока (собрано из битов): " + (sb.Length == 0 ? "все нули" : sb.ToString()));
            object buffs = Refl.Get(p, "Buffs");
            Out("бафф статов: " + Refl.CallBool(buffs, "HasBuff", StatChannels.StatsBuff) +
                ", дебаф КД «Новой жизни»: " + Refl.CallBool(buffs, "HasBuff", StatChannels.NewLifeCooldownBuff) +
                " (осталось " + NewLife.RemainingSeconds.ToString("F0") + " с реального времени)");
            Out("Счётчики: уклонений " + DamagePatch.DodgeCount + ", критов " + DamagePatch.CritCount +
                ", патронов сохранено " + AmmoPatch.SavedCount + ", «Новая жизнь» " + NewLife.Triggered +
                ", очков навыка выдано " + Runtime.SkillPointsGranted);
        }
    }

    public class ConsoleCmdStudyFeedback : PsCommand
    {
        protected override string Name { get { return "ps_test_study_feedback"; } }
        protected override string Help { get { return "ps_test_study_feedback - звук и сообщение изучения камня, инвентарь не меняется"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            if (LocalPlayer(sender) == null) { Out("работает только у игрока в игре"); return; }
            StudyFeedback.Request();
            Out("отклик изучения запрошен: закройте консоль");
        }
    }

    public class ConsoleCmdStoneCard : PsCommand
    {
        protected override string Name { get { return "stonecard"; } }
        protected override string Help { get { return "stonecard [line N] - тест: описание и подсказка камней (как в игре), подписи кнопок; line N - длина тёмной линии в описании (5-120) без пересборки"; } }

        private static readonly Regex colorCodes = new Regex(@"\[[0-9A-Fa-f]{6}\]|\[-\]", RegexOptions.Compiled);

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            if (args.Count >= 1 && args[0].ToLowerInvariant() == "line")
            {
                int n;
                if (args.Count < 2 || !int.TryParse(args[1], out n)) { Out("stonecard line N: сейчас " + StoneText.DividerLength + " символов (линия до 120). Закройте и откройте окно камня, чтобы увидеть."); return; }
                StoneText.DividerLength = Math.Max(5, Math.Min(120, n));
                Out("длина линии в описании: " + StoneText.DividerLength + " (только до перезапуска игры; постоянное значение - StoneText.DividerLength). Закройте и откройте окно камня.");
                return;
            }

            object p = LocalPlayer(sender);
            if (p == null) { Out("stonecard работает только в одиночной игре и на хосте"); return; }

            // Если ключа нет в Localization, игра вернёт сам ключ — так видно, что Localization.csv мода не загружен.
            Out("подпись мешочка (powerStoneActionOpenPouch): '" + Localization.Get("powerStoneActionOpenPouch") + "'");
            Out("подпись неизвестного камня (powerStoneActionStudy): '" + Localization.Get("powerStoneActionStudy") + "'");
            Out("ванильная подпись Open (lblContextActionOpen), у остальных предметов: '" + Localization.Get("lblContextActionOpen") + "'");
            Out("хуки: " + Hooks.StatusLine() + "; stonedebug=" + (PsLog.Debug ? "on" : "off") + "; длина линии=" + StoneText.DividerLength);

            int shown = 0;
            ItemValue held = Refl.Get(Refl.Get(p, "inventory"), "holdingItemItemValue") as ItemValue;
            if (held != null && StoneMetadata.IsStone(held)) { Card("в руках", held); shown++; }
            foreach (string holder in new[] { "inventory", "bag" })
            {
                foreach (ItemStack s in StacksOf(Refl.Get(p, holder)))
                {
                    if (!StoneMetadata.IsStone(s.itemValue)) continue;
                    if (shown >= 10) { Out("... показаны первые 10 камней"); return; }
                    Card(holder, s.itemValue); shown++;
                }
            }
            if (shown == 0) Out("Камней нет (stonegive 3 - выдать). Подсказка: stonedebug on, затем откройте окно камня - строки «DEBUG описание:», «DEBUG подсказка:» и «DEBUG кнопка действия:» появятся в логе мода.");
        }

        private static string Plain(string text) { return colorCodes.Replace(text, "").Replace("\n", " | "); }

        private static int Count(string text, char c) { int n = 0; foreach (char x in text) if (x == c) n++; return n; }

        private static void Card(string where, ItemValue iv)
        {
            StoneRoll roll;
            if (!StoneMetadata.TryRead(iv, out roll)) { Out(where + ": (нет данных камня)"); return; }
            string desc = StoneText.DescriptionText(roll), tip = StoneText.TooltipText(roll);
            int dFull = Count(desc, '\u2605'), dEmpty = Count(desc, '\u2606'), tFull = Count(tip, '\u2605'), tEmpty = Count(tip, '\u2606');
            bool descOk = dFull == roll.Stars && dEmpty == StoneConfig.MaxStars - roll.Stars;
            bool tipOk = tFull == roll.Stars && tEmpty == 0 && tip.IndexOf('\n') > 0 && tip.Substring(0, tip.IndexOf('\n')).IndexOf('\u2605') >= 0;
            Out(where + " описание: " + Plain(desc));
            Out("    звёзд в метаданных=" + roll.Stars + ": в описании ★=" + dFull + " ☆=" + dEmpty + (descOk ? " (ОК)" : " (ОШИБКА)") + ", бафов=" + roll.Buffs.Count);
            Out(where + " подсказка: " + Plain(tip));
            Out("    в подсказке ★=" + tFull + " ☆=" + tEmpty + ", звёзды только в первой строке" + (tipOk ? " (ОК)" : " (ОШИБКА)"));
        }
    }

    public class ConsoleCmdStoneDebug : PsCommand
    {
        protected override string Name { get { return "stonedebug"; } }
        protected override string Help { get { return "stonedebug on|off - подробный лог генерации, открытия мешочков и эффектов"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            string mode = args.Count > 0 ? args[0].ToLowerInvariant() : "";
            if (mode == "on") PsLog.Debug = true;
            else if (mode == "off") PsLog.Debug = false;
            else Out(Help);
            Out("stonedebug=" + (PsLog.Debug ? "on" : "off") + ", хуки: " + Hooks.StatusLine() + ", лог: " + PsLog.FilePath);
        }
    }

    public class ConsoleCmdStoneTest : PsCommand
    {
        protected override string Name { get { return "stonetest"; } }
        protected override string Help { get { return "stonetest - выдать камень и сверить metadata; stonetest verify - сверить после перезахода; " + StoneTestSim.Usage + " - симуляция"; } }

        private static string ExpectedFile
        {
            get { return Path.Combine(Path.GetDirectoryName(PsLog.FilePath ?? "x") ?? ".", "stonetest_expected.txt"); }
        }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            if (args.Count > 0 && char.IsDigit(args[0][0]))
            {
                object sp = null;
                try { sp = SenderPlayer(sender); } catch (Exception) { }
                StoneTestSim.Run(args, sp);      // симуляция: ничего не выдаёт и не меняет данные игрока
                return;
            }
            object p = LocalPlayer(sender);
            if (p == null) { Out("stonetest работает только в одиночной игре и на хосте"); return; }
            if (args.Count > 0 && args[0].ToLowerInvariant() == "verify") { Verify(p); return; }

            ItemStack stack = StoneItemFactory.CreateRandom();
            string expected = StoneMetadata.Snapshot(stack.itemValue);
            string uid = ItemMeta.GetString(stack.itemValue, StoneMetadata.KeyUid);
            if (uid == null || expected.Contains("<нет>")) { Out("FAIL: генератор записал не все ключи: " + expected); return; }

            RoundTrip(stack.itemValue, expected);
            string where = Give(sender, stack);
            File.WriteAllText(ExpectedFile, uid + "\n" + expected);
            Out("Камень выдан (" + where + "): " + StoneItemFactory.GetDisplayName(stack.itemValue));
            if (where != "в инвентаре") { Out("Подбери камень и выполни 'stonetest verify'."); return; }
            Verify(p);
            Out("Теперь сохрани игру, выйди в меню, зайди и выполни 'stonetest verify' — это проверка настоящего сейва.");
        }

        // Тот же бинарный формат, которым предмет пишется в сейв и в сеть.
        private static void RoundTrip(ItemValue v, string expected)
        {
            MemoryStream ms = new MemoryStream();
            BinaryWriter writer = new BinaryWriter(ms);
            object ignored;
            if (!Refl.TryCall(v, "Write", out ignored, writer)) { Out("SKIP сериализация: нет ItemValue.Write(BinaryWriter)"); return; }
            writer.Flush();
            ms.Position = 0;
            ItemValue copy = new ItemValue();
            if (!Refl.TryCall(copy, "Read", out ignored, new BinaryReader(ms))) { Out("SKIP сериализация: нет ItemValue.Read(BinaryReader)"); return; }
            string got = StoneMetadata.Snapshot(copy);
            Out(got == expected ? "PASS сериализация ItemValue (Write → Read)" : "FAIL сериализация:\n  было  " + expected + "\n  стало " + got);
        }

        private static void Verify(object p)
        {
            if (!File.Exists(ExpectedFile)) { Out("Сначала выполни stonetest"); return; }
            string[] saved = File.ReadAllText(ExpectedFile).Split('\n');
            List<ItemValue> candidates = new List<ItemValue>();
            foreach (string holder in new[] { "bag", "inventory" })
                foreach (ItemStack s in StacksOf(Refl.Get(p, holder))) candidates.Add(s.itemValue);
            foreach (EquippedStone e in Armor.Scan(p)) candidates.Add(e.Mod);

            foreach (ItemValue v in candidates)
            {
                if (ItemMeta.GetString(v, StoneMetadata.KeyUid) != saved[0]) continue;
                string got = StoneMetadata.Snapshot(v);
                Out(got == saved[1] ? "PASS инвентарь/броня: " + StoneItemFactory.GetDisplayName(v)
                                    : "FAIL инвентарь/броня:\n  было  " + saved[1] + "\n  стало " + got);
                return;
            }
            Out("FAIL: тестовый камень не найден в рюкзаке, на поясе и в броне");
        }
    }

    public class ConsoleCmdStoneScan : PsCommand
    {
        protected override string Name { get { return "stonescan"; } }
        protected override string Help { get { return "stonescan <текст> - найти в Assembly-CSharp методы, в имени которых есть текст (для сверки имён API)"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            if (args.Count < 1) { Out(Help); return; }
            string q = args[0].ToLowerInvariant();
            string only = args.Count > 1 ? args[1].ToLowerInvariant() : null;   // необязательно: фильтр по имени типа
            int shown = 0;
            foreach (Type t in typeof(ItemValue).Assembly.GetTypes())
            {
                if (t.Name.StartsWith("ConsoleCmd") || t.Name.StartsWith("<")) continue;
                if (only != null && !t.Name.ToLowerInvariant().Contains(only)) continue;
                foreach (System.Reflection.MethodInfo m in t.GetMethods(Refl.Any | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    if (!m.Name.ToLowerInvariant().Contains(q)) continue;
                    StringBuilder ps = new StringBuilder();
                    foreach (System.Reflection.ParameterInfo p in m.GetParameters()) ps.Append(ps.Length > 0 ? ", " : "").Append(p.ParameterType.Name).Append(' ').Append(p.Name);
                    Out(t.Name + "." + m.Name + "(" + ps + ") -> " + m.ReturnType.Name + (m.IsStatic ? " [static]" : ""));
                    if (++shown >= 80) { Out("... показано 80, уточните запрос вторым аргументом (часть имени типа)"); return; }
                }
            }
            if (shown == 0) Out("ничего не найдено");
        }
    }

    public class ConsoleCmdStoneType : PsCommand
    {
        protected override string Name { get { return "stonetype"; } }
        protected override string Help { get { return "stonetype <ИмяТипа> - поля, свойства и методы типа игры (например Bag, Inventory)"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            if (args.Count < 1) { Out(Help); return; }
            Type t = Refl.TypeByName(args[0]);
            if (t == null) { Out("тип '" + args[0] + "' не найден"); return; }
            Out("тип " + t.FullName + " : " + (t.BaseType == null ? "-" : t.BaseType.Name));
            foreach (System.Reflection.ConstructorInfo c in t.GetConstructors(Refl.Any))
            {
                StringBuilder cs = new StringBuilder();
                foreach (System.Reflection.ParameterInfo pr in c.GetParameters()) cs.Append(cs.Length > 0 ? ", " : "").Append(pr.ParameterType.Name).Append(' ').Append(pr.Name);
                Out(" конструктор (" + cs + ")" + (c.IsPublic ? " public" : ""));
            }
            int n = 0;
            foreach (System.Reflection.FieldInfo f in t.GetFields(Refl.Any | System.Reflection.BindingFlags.DeclaredOnly))
                if (n++ < 60) Out("  поле " + f.FieldType.Name + " " + f.Name + (f.IsStatic ? " [static]" : ""));
            foreach (System.Reflection.PropertyInfo p in t.GetProperties(Refl.Any | System.Reflection.BindingFlags.DeclaredOnly))
                if (n++ < 60) Out("  свойство " + p.PropertyType.Name + " " + p.Name);
            foreach (System.Reflection.MethodInfo m in t.GetMethods(Refl.Any | System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName) continue;
                if (n++ >= 90) { Out("  ... обрезано"); return; }
                StringBuilder ps = new StringBuilder();
                foreach (System.Reflection.ParameterInfo pr in m.GetParameters()) ps.Append(ps.Length > 0 ? ", " : "").Append(pr.ParameterType.Name).Append(' ').Append(pr.Name);
                Out("  метод " + m.ReturnType.Name + " " + m.Name + "(" + ps + ")");
            }
        }
    }
}
