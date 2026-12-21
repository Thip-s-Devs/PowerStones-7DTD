using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PowerStones.Generation;

namespace PowerStones
{
    /// <summary>Точки расширения для модулей 2 и 3: добавить строки в вывод команды stoneluck.</summary>
    public static class LuckCommandExtras
    {
        /// <summary>Модуль 2 добавляет сюда строку про бафф мешочков и Коллекционера: Func(игрок) → строка или null.</summary>
        public static readonly List<Func<object, string>> Lines = new List<Func<object, string>>();
    }

    public static class LuckFmt
    {
        public static string P(double fraction)
        {
            return (fraction * 100.0).ToString("0.##", CultureInfo.InvariantCulture);
        }
        public static string Row(double[] p)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < p.Length; i++) sb.Append(i > 0 ? "/" : "").Append(P(p[i]));
            return sb.ToString();
        }
        public static string N(int count, int total)
        {
            return count + " (" + (total == 0 ? "0" : (100.0 * count / total).ToString("0.##", CultureInfo.InvariantCulture)) + "%)";
        }
    }

    public class ConsoleCmdStoneLuck : PsCommand
    {
        protected override string Name { get { return "stoneluck"; } }
        protected override string Help { get { return "stoneluck - удача камней: уровень, база, зелье, таблицы вероятностей, Soft Pity"; } }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            object p = null;
            try { p = SenderPlayer(sender); } catch (Exception) { }
            LuckSnapshot s = p == null ? new LuckSnapshot { Effective = StoneLuck.LegacyLuck, BaseLuck = StoneLuck.LegacyLuck } : LuckService.Read(p);
            int streak = p == null ? 0 : LuckService.PityOf(p).Streak;
            double luck = s.Effective;

            Out("POWERSTONES | LVL:" + s.Level + " | BASE:" + s.BaseLuck + " | POTION:" + (s.Potion ? "ON" : "OFF") + " | EFFECTIVE:" + s.Effective);
            Out("LUCK | SIZE S/M/L | STARS 1/2/3/4/5 | BUFF C/R/VR");
            foreach (int pt in LuckTables.Points) Out(Row(pt.ToString(), pt));
            Out(Row("NOW" + s.Effective, luck));
            Out("UNIQUE: x" + LuckTables.UniqueCoefficient(luck).ToString("0.##", CultureInfo.InvariantCulture) +
                " (уникальные идут через общий пул редкости, доп. множителя нет)");
            double mult = SoftPity.Multiplier(streak);
            Out("PITY: " + streak + "/" + SoftPityConfig.Threshold + " | ACTIVE: " + (SoftPity.IsActive(streak) ? "YES" : "NO") +
                " | MULT: x" + mult.ToString("0.##", CultureInfo.InvariantCulture) + " (max x" + SoftPityConfig.MaxMultiplier.ToString("0.##", CultureInfo.InvariantCulture) + ")");
            foreach (Func<object, string> f in LuckCommandExtras.Lines)
            {
                try { string line = f(p); if (!string.IsNullOrEmpty(line)) Out(line); }
                catch (Exception e) { PsLog.WarnOnce("luck.extra", e.Message); }
            }
        }

        private static string Row(string label, double luck)
        {
            return label.PadRight(5) + "| " + LuckFmt.Row(LuckTables.SizeProbs(luck)) + " | " + LuckFmt.Row(LuckTables.StarProbs(luck)) + " | " + LuckFmt.Row(LuckTables.RarityProbs(luck));
        }
    }

    /// <summary>Разбор и вывод симуляции: stonetest N [luck|compare] [pity=on|off] [seed=N]. Реальные данные игрока не трогает.</summary>
    public static class StoneTestSim
    {
        public static readonly string Usage = "stonetest <N 1-" + StoneSimulator.MaxCount + "> [luck 0-1100 | compare] [pity=on|off] [seed=N]";

        public static void Run(List<string> args, object player)
        {
            int n;
            if (!int.TryParse(args[0], out n) || n < 1) { PsCommand.Out(Usage); return; }
            int? luck = null; bool compare = false, pity = true; int seed = Environment.TickCount;
            for (int i = 1; i < args.Count; i++)
            {
                string a = args[i].ToLowerInvariant(); int v;
                if (a == "compare") compare = true;
                else if (a == "pity=off") pity = false;
                else if (a == "pity=on") pity = true;
                else if (a.StartsWith("seed=") && int.TryParse(a.Substring(5), out v)) seed = v;
                else if (int.TryParse(a, out v) && v >= 0 && v <= StoneLuck.MaxEffective) luck = v;
                else { PsCommand.Out("неверный аргумент '" + args[i] + "'. " + Usage); return; }
            }
            bool capped = n > StoneSimulator.MaxCount;
            n = Math.Min(n, StoneSimulator.MaxCount);
            if (capped) PsCommand.Out("число камней ограничено до " + StoneSimulator.MaxCount + " на сценарий");

            if (!luck.HasValue && !compare)
            {
                luck = player == null ? StoneLuck.LegacyLuck : LuckService.Read(player).Effective;
            }
            PsCommand.Out("STONETEST (симуляция, без предметов; Pity игрока не меняется) N=" + n + " PITY=" + (pity ? "ON" : "OFF") + " seed=" + seed);
            if (compare) Compare(n, pity, seed); else Single(StoneSimulator.Run(n, luck.Value, pity, seed));
        }

        private static void Single(SimResult r)
        {
            int t = r.Done;
            PsCommand.Out("LUCK=" + r.Luck + " done=" + r.Done + (r.Truncated ? " (ПРЕРВАНО по времени)" : "") + " " + r.Ms.ToString("0") + "ms");
            PsCommand.Out("SIZE S/M/L: " + LuckFmt.N(r.Size[0], t) + " / " + LuckFmt.N(r.Size[1], t) + " / " + LuckFmt.N(r.Size[2], t));
            StringBuilder st = new StringBuilder("STARS 1-5: ");
            for (int i = 0; i < 5; i++) st.Append(i > 0 ? " / " : "").Append(LuckFmt.N(r.Stars[i], t));
            PsCommand.Out(st.ToString());
            int b = r.Buffs;
            PsCommand.Out("BUFF C/R/VR: " + LuckFmt.N(r.Rarity[0], b) + " / " + LuckFmt.N(r.Rarity[1], b) + " / " + LuckFmt.N(r.Rarity[2], b));
            StringBuilder u = new StringBuilder("UNIQUE: камней " + LuckFmt.N(r.StonesWithUnique, t) + ", всего " + r.UniqueTotal);
            List<string> keys = new List<string>(r.Uniques.Keys); keys.Sort();
            foreach (string k in keys) u.Append(' ').Append(k).Append('=').Append(r.Uniques[k]);
            PsCommand.Out(u.ToString());
            PsCommand.Out("GOOD: " + LuckFmt.N(r.Good, t) + " | PITY " + (r.PityOn ? "ON" : "OFF") + ": роллов с усилением " + r.PityRolls +
                          ", активаций " + r.PityActivations + ", сбросов из активной зоны " + r.PityResets + " | MAXFAIL: " + r.MaxFailStreak);
            string[] names = { "S", "M", "L" };
            for (int s = 0; s < 3; s++)
            {
                StringBuilder sb = new StringBuilder("STARS% " + names[s] + " (" + r.Size[s] + "): ");
                for (int i = 0; i < 5; i++) sb.Append(i > 0 ? "/" : "").Append(r.Size[s] == 0 ? "-" : (100.0 * r.StarsBySize[s, i] / r.Size[s]).ToString("0.#", CultureInfo.InvariantCulture));
                PsCommand.Out(sb.ToString());
            }
        }

        private static void Compare(int n, bool pity, int seed)
        {
            PsCommand.Out("LUCK | SIZE% S/M/L | STARS% 1/2/3/4/5 | BUFF% C/R/VR | UNIQ% | GOOD% | PITY act/res | MAXFAIL");
            foreach (int luck in LuckTables.Points)
            {
                SimResult r = StoneSimulator.Run(n, luck, pity, seed);
                int t = r.Done, b = Math.Max(1, r.Buffs);
                Func<int, int, string> pc = (c, d) => (100.0 * c / Math.Max(1, d)).ToString("0.#", CultureInfo.InvariantCulture);
                PsCommand.Out(luck.ToString().PadRight(5) + "| " + pc(r.Size[0], t) + "/" + pc(r.Size[1], t) + "/" + pc(r.Size[2], t) +
                    " | " + pc(r.Stars[0], t) + "/" + pc(r.Stars[1], t) + "/" + pc(r.Stars[2], t) + "/" + pc(r.Stars[3], t) + "/" + pc(r.Stars[4], t) +
                    " | " + pc(r.Rarity[0], b) + "/" + pc(r.Rarity[1], b) + "/" + pc(r.Rarity[2], b) +
                    " | " + pc(r.StonesWithUnique, t) + " | " + pc(r.Good, t) + " | " + r.PityActivations + "/" + r.PityResets + " | " + r.MaxFailStreak + (r.Truncated ? " (обрыв)" : ""));
            }
        }
    }
}
