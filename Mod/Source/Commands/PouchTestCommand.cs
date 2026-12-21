// stonepouchtest <открытий> [Коллекционеров] [базовый шанс камня в мешочке зомби, %] [seed]
// Только симуляция: настоящих предметов не создаёт, инвентарь/экипировку/счётчики не трогает. Команда подхватывается игрой
// автоматически (как и остальные ConsoleCmd* этого мода): регистрировать её в общем регистраторе не нужно.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerStones
{
    public class ConsoleCmdStonePouchTest : PsCommand
    {
        public const int MaxOpenings = 10000000;
        public const int MaxCollectors = 1000;

        protected override string Name { get { return "stonepouchtest"; } }
        protected override string Help
        {
            get { return "stonepouchtest <открытий> [Коллекционеров] [базовый шанс камня в мешочке зомби %, по умолчанию 5] [seed] - симуляция мешочка с зомби и крафтового мешочка (предметы и состояние не меняются)"; }
        }

        protected override void Run(List<string> args, CommandSenderInfo sender)
        {
            int openings;
            if (args.Count < 1 || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out openings) || openings < 1 || openings > MaxOpenings)
            { Out(Help); return; }

            int collectors = 0;
            string source;
            if (args.Count > 1)
            {
                if (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out collectors) || collectors < 0 || collectors > MaxCollectors)
                { Out("число Коллекционеров: целое от 0 до " + MaxCollectors); return; }
                source = "argument";
            }
            else
            {
                object player = null;
                try { player = SenderPlayer(sender); } catch (Exception) { }
                if (player == null) { Out("нет игрока для подсчёта надетых Коллекционеров: укажите число явно, например 'stonepouchtest 10000 2'"); return; }
                collectors = PouchBonuses.Read(player).CollectorCount;         // только чтение экипировки
                source = "equipped";
            }

            double baseChance = PouchSim.DefaultBaseStoneChancePercent;
            if (args.Count > 2 && (!double.TryParse(args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out baseChance) || baseChance < 0.0 || baseChance > 100.0))
            { Out("базовый шанс камня: число от 0 до 100"); return; }

            int seed = Environment.TickCount ^ Guid.NewGuid().GetHashCode();
            if (args.Count > 3 && !int.TryParse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out seed)) { Out("seed: целое число"); return; }

            PouchSimResult r = PouchSim.Run(openings, collectors, baseChance, new Random(seed));   // собственный RNG
            foreach (string line in PouchSim.Format(r)) Out(line);
            Out("");
            Out("COLLECTORS SOURCE: " + source + " | SEED: " + seed + " | SIMULATION ONLY: no items, inventory, equipment or counters were changed");
        }
    }
}
