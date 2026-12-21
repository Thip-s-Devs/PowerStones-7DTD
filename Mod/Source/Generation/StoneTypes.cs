using System;
using System.Collections.Generic;

namespace PowerStones.Generation
{
    /// <summary>Размер камня. Числовое значение пишется в metadata (ps_size) — не менять порядок.</summary>
    public enum StoneSize
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    /// <summary>Категория редкости бафа внутри пула (ТЗ §4.2).</summary>
    public enum BuffCategory
    {
        Ordinary = 0,
        Rare = 1,
        VeryRare = 2
    }

    /// <summary>Как интерпретировать <see cref="StoneBuff.Raw"/>.</summary>
    public enum BuffKind
    {
        /// <summary>Проценты (и шансы в %) — целые п.п., Raw = значение в п.п. со знаком.</summary>
        Percent = 0,
        /// <summary>HP/сек, Raw = десятые доли (Scale = 10).</summary>
        HpPerSecond = 1,
        /// <summary>Единичный баф без диапазона, Raw всегда = 1 («присутствует»).</summary>
        Fixed = 2,
        /// <summary>Уникальное свойство с уровнем (Вампиризм): Raw = уровень 1..3, на камне не повторяется.</summary>
        Level = 3
    }

    /// <summary>Статическое описание бафа в пуле (диапазон, категория, шаг).</summary>
    public sealed class BuffDef
    {
        public readonly string Id;          // уникальный ASCII id, пишется в metadata
        public readonly string EffectKey;   // общий ключ эффекта для слоя эффектов (одинаков у разных размеров)
        public readonly StoneSize Pool;
        public readonly BuffCategory Category;
        public readonly BuffKind Kind;
        public readonly int Sign;           // +1 бонус, -1 снижение (Raw хранится со знаком)
        public readonly int MinMag;         // нижняя граница модуля, в единицах Raw/Scale
        public readonly int MaxMag;         // верхняя граница модуля («сильнее» = больше модуль)
        public readonly int Step;           // шаг в единицах Raw
        public readonly int Scale;          // Value = Raw / Scale
        public readonly int MinStars;       // баф может выпасть только на камне с таким числом звёзд и выше

        public BuffDef(string id, string effectKey, StoneSize pool, BuffCategory category,
                       BuffKind kind, int sign, int minMag, int maxMag, int step, int scale, int minStars = 1)
        {
            MinStars = minStars;
            Id = id; EffectKey = effectKey; Pool = pool; Category = category; Kind = kind;
            Sign = sign; MinMag = minMag; MaxMag = maxMag; Step = step; Scale = scale;
        }

        /// <summary>Единичный баф: фиксированный эффект, не повторяется на камне.</summary>
        public bool IsSingle { get { return Kind == BuffKind.Fixed || Kind == BuffKind.Level; } }

        /// <summary>Уникальное свойство (единичный баф): не растёт от размера/звёзд, не повторяется.</summary>
        public bool IsUnique { get { return IsSingle; } }

        /// <summary>Сколько различных значений в диапазоне (1 для единичных).</summary>
        public int ValueCount
        {
            get { return IsSingle ? 1 : ((MaxMag - MinMag) / Step) + 1; }
        }

        /// <summary>Raw → человеческое значение (7 → 7 %, 6 → 0.6 HP/сек).</summary>
        public double ToValue(int raw) { return (double)raw / Scale; }
    }

    /// <summary>Выпавший баф на конкретном камне.</summary>
    public struct StoneBuff
    {
        public string Id;
        /// <summary>Значение в единицах <see cref="BuffDef.Scale"/>, со знаком (снижения — отрицательные).</summary>
        public int Raw;

        public StoneBuff(string id, int raw) { Id = id; Raw = raw; }

        public BuffDef Def
        {
            get { BuffDef d; return StoneBuffPools.TryGet(Id, out d) ? d : null; }
        }

        public double Value
        {
            get { BuffDef d = Def; return d == null ? 0.0 : d.ToValue(Raw); }
        }
    }

    /// <summary>Яркий RGB-цвет камня (0–255).</summary>
    public struct StoneRgb
    {
        public byte R, G, B;
        public StoneRgb(byte r, byte g, byte b) { R = r; G = g; B = b; }

        public string ToHex()
        {
            return R.ToString("X2") + G.ToString("X2") + B.ToString("X2");
        }

        public static bool TryParseHex(string hex, out StoneRgb rgb)
        {
            rgb = default(StoneRgb);
            if (hex == null || hex.Length != 6) return false;
            int v;
            if (!int.TryParse(hex, System.Globalization.NumberStyles.AllowHexSpecifier,
                              System.Globalization.CultureInfo.InvariantCulture, out v)) return false;
            rgb = new StoneRgb((byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
            return true;
        }
    }

    /// <summary>Полный результат ролла камня. Это то, что пишется в metadata ItemValue.</summary>
    public sealed class StoneRoll
    {
        public StoneSize Size;
        public int Stars;                       // 1..5
        public StoneRgb Color;
        public List<StoneBuff> Buffs = new List<StoneBuff>();
        /// <summary>Только для логов/тестов; в metadata не пишется.</summary>
        [NonSerialized] public GenerationTrace Trace;
    }
}
