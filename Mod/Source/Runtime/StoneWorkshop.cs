using System;
using System.Collections.Generic;
using PowerStones.Generation;

namespace PowerStones
{
    /// <summary>Rules and atomic in-memory transformations used by the stone workshop.</summary>
    public static class StoneWorkshop
    {
        private static readonly int[,] UpgradeCosts =
        {
            { 3, 3, 4, 5 },
            { 4, 4, 5, 7 },
            { 7, 7, 10, 15 }
        };

        public static int UpgradeCost(StoneSize size, int currentStars)
        {
            if ((int)size < 0 || (int)size > 2 || currentStars < 1 || currentStars >= 5) return -1;
            return UpgradeCosts[(int)size, currentStars - 1];
        }

        public static int RerollCost(StoneSize size, int stars, int lockedCount)
        {
            if ((int)size < 0 || (int)size > 2 || stars < 1 || stars > 5 || lockedCount < 0) return -1;
            int per = (int)size + 1;
            return checked(stars * per + lockedCount * per);
        }

        public static StoneRoll Upgrade(StoneRoll current, double effectiveLuck, Random rng = null)
        {
            if (current == null) throw new ArgumentNullException("current");
            if (current.Stars >= StoneConfig.MaxStars) throw new InvalidOperationException("ÐšÐ°Ð¼ÐµÐ½ÑŒ ÑƒÐ¶Ðµ Ð¸Ð¼ÐµÐµÑ‚ 5 Ð·Ð²Ñ‘Ð·Ð´.");
            rng = rng ?? StoneRng.Shared;
            StoneRoll result = Clone(current);
            result.Stars++;
            int target = current.Buffs.Count + 1;
            HashSet<string> have = new HashSet<string>(StringComparer.Ordinal);
            foreach (StoneBuff buff in result.Buffs) if (buff.Def != null) have.Add(buff.Def.Id);
            StoneBuff? added = null;
            for (int attempt = 0; attempt < 128 && added == null; attempt++)
                foreach (StoneBuff candidate in StoneRoller.RollBuffs(rng, result.Size, result.Stars, LuckTables.RarityProbs(effectiveLuck)))
                    if (candidate.Def != null && !have.Contains(candidate.Def.Id)) { added = candidate; break; }
            if (added == null) throw new InvalidOperationException("ÐÐµ ÑƒÐ´Ð°Ð»Ð¾ÑÑŒ ÑÐ³ÐµÐ½ÐµÑ€Ð¸Ñ€Ð¾Ð²Ð°Ñ‚ÑŒ Ð½Ð¾Ð²Ñ‹Ð¹ Ð±Ð°Ñ„Ñ„.");
            result.Buffs.Add(added.Value);
            while (result.Buffs.Count > target) result.Buffs.RemoveAt(result.Buffs.Count - 1);
            return result;
        }

        public static StoneRoll Reroll(StoneRoll current, bool[] locked, double effectiveLuck, Random rng = null)
        {
            if (current == null) throw new ArgumentNullException("current");
            if (locked == null || locked.Length != current.Buffs.Count) throw new ArgumentException("ÐœÐ°ÑÑÐ¸Ð² Ð·Ð°Ð¼ÐºÐ¾Ð² Ð´Ð¾Ð»Ð¶ÐµÐ½ ÑÐ¾Ð¾Ñ‚Ð²ÐµÑ‚ÑÑ‚Ð²Ð¾Ð²Ð°Ñ‚ÑŒ Ð±Ð°Ñ„Ñ„Ð°Ð¼.", "locked");
            rng = rng ?? StoneRng.Shared;
            StoneRoll fresh = new StoneRoll { Size = current.Size, Stars = current.Stars, Color = current.Color, Buffs = new List<StoneBuff>() };
            HashSet<string> lockedIds = new HashSet<string>(StringComparer.Ordinal);
            int lockedCount = 0;
            for (int i = 0; i < locked.Length; i++) if (locked[i]) { lockedCount++; if (current.Buffs[i].Def != null) lockedIds.Add(current.Buffs[i].Def.Id); }
            if (lockedCount >= current.Buffs.Count) throw new InvalidOperationException("Ð Ð°Ð·Ð±Ð»Ð¾ÐºÐ¸Ñ€ÑƒÐ¹Ñ‚Ðµ Ñ…Ð¾Ñ‚Ñ Ð±Ñ‹ Ð¾Ð´Ð¸Ð½ Ð±Ð°Ñ„Ñ„.");
            int unlockedTarget = current.Buffs.Count - lockedCount;
            for (int attempt = 0; attempt < 128 && fresh.Buffs.Count < unlockedTarget; attempt++)
                foreach (StoneBuff candidate in StoneRoller.RollBuffs(rng, current.Size, current.Stars, LuckTables.RarityProbs(effectiveLuck)))
                    if (candidate.Def != null && !lockedIds.Contains(candidate.Def.Id) && fresh.Buffs.Count < unlockedTarget) fresh.Buffs.Add(candidate);
            foreach (int i in LockedIndices(locked)) fresh.Buffs.Insert(i, current.Buffs[i]);
            if (fresh.Buffs.Count != current.Buffs.Count) throw new InvalidOperationException("ÐŸÑƒÐ» Ð±Ð°Ñ„Ñ„Ð¾Ð² Ð½Ðµ Ð¿Ð¾Ð·Ð²Ð¾Ð»Ð¸Ð» ÑÐ¾Ñ…Ñ€Ð°Ð½Ð¸Ñ‚ÑŒ ÐºÐ¾Ð»Ð¸Ñ‡ÐµÑÑ‚Ð²Ð¾ Ð±Ð°Ñ„Ñ„Ð¾Ð².");
            return fresh;
        }

        private static IEnumerable<int> LockedIndices(bool[] locked)
        {
            for (int i = 0; i < locked.Length; i++) if (locked[i]) yield return i;
        }

        private static StoneRoll Clone(StoneRoll source)
        {
            return new StoneRoll { Size = source.Size, Stars = source.Stars, Color = source.Color, Buffs = new List<StoneBuff>(source.Buffs) };
        }
    }
}
