using System;
using UnityEngine;

namespace PowerStones.Generation
{
    /// <summary>
    /// Точка входа: создать готовый ItemStack камня. Камень создаётся сразу в финальном состоянии (ТЗ §10).
    /// Роллит сторона, открывающая мешочек / выполняющая команду; клиенты получают ItemValue уже с metadata
    /// и ничего не роллят, поэтому расхождений между игроками нет (ТЗ §12).
    /// </summary>
    public static class StoneItemFactory
    {
        public static ItemStack CreateRandom()
        {
            return CreateStack(StoneRoller.Roll());
        }

        /// <summary>Генерация через контекст Stoneluck (удача, Soft Pity). Пишет debug-лог и логи Pity.</summary>
        public static ItemStack CreateRandom(GenerationContext ctx)
        {
            StoneRoll roll = StoneRoller.Roll(null, ctx);
            LuckLog.AfterGenerate(roll, ctx);
            return CreateStack(roll);
        }

        public static ItemStack Create(StoneSize size)
        {
            return CreateStack(StoneRoller.Roll(null, size, null));
        }

        public static ItemStack Create(StoneSize size, int stars)
        {
            return CreateStack(StoneRoller.Roll(null, size, stars));
        }

        /// <summary>Бросает исключение, если нет ни базового предмета, ни запасного носителя.</summary>
        public static ItemStack CreateStack(StoneRoll roll)
        {
            if (roll == null) throw new ArgumentNullException("roll");

            string itemName = StoneConfig.ItemNameFor(roll.Size);
            ItemValue proto = ItemClass.GetItem(itemName, false);
            if (proto == null || proto.IsEmpty())
            {
                PsLog.WarnOnce("carrier", "предмет '" + itemName + "' не найден (items/XML не загрузился?), metadata едет на " + StoneConfig.TestCarrier);
                proto = ItemClass.GetItem(StoneConfig.TestCarrier, false);
            }
            if (proto == null || proto.IsEmpty())
                throw new InvalidOperationException("Нет ни " + itemName + ", ни " + StoneConfig.TestCarrier + " (мир загружен?)");

            ItemValue iv = proto.Clone();
            StoneMetadata.Write(iv, roll);
            if (StoneConfig.MirrorStarsToQuality) iv.Quality = (ushort)roll.Stars;
            return new ItemStack(iv, 1);
        }

        public static string GetDisplayName(ItemValue iv)
        {
            StoneRoll roll;
            return StoneMetadata.TryRead(iv, out roll) ? StoneText.DisplayName(roll) : null;
        }

        /// <summary>Цвет экземпляра для ItemClass.GetIconTint(ItemValue). false — тинта нет.</summary>
        public static bool TryGetTint(ItemValue iv, out Color tint)
        {
            tint = Color.white;
            string hex = iv == null ? null : ItemMeta.GetString(iv, StoneMetadata.KeyColor);
            StoneRgb rgb;
            if (!StoneRgb.TryParseHex(hex, out rgb)) return false;
            tint = new Color(rgb.R / 255f, rgb.G / 255f, rgb.B / 255f, 1f);
            return true;
        }
    }
}
