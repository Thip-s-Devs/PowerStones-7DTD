// Опыт за изучение камня: фиксированная награда игроку в момент, когда неизвестный камень превращается в готовый (PlaceholderSweep.Run).
// Вызывается только на стороне владельца игрока (его инвентарь). Игровой метод Progression.AddLevelExp вызывается через рефлексию,
// параметры подбираются по именам, поэтому разные версии сигнатуры (cvar, тип опыта, useBonus, notifyUI) не мешают.
using System;
using System.Reflection;

namespace PowerStones
{
    public static class StudyXp
    {
        /// <summary>Награда за одно изучение.</summary>
        public const int Amount = 500;

        /// <summary>
        /// false (по умолчанию): ровно Amount опыта, без множителей «Получаемый опыт» (баф камней / настройки игры).
        /// true: передать в игру useBonus = true, тогда награда масштабируется бонусами к опыту.
        /// </summary>
        public const bool UseBonus = false;

        public static int Granted;          // сколько раз выдано (для stonedebug / отчёта)

        public static bool Grant(object player) { return Grant(player, Amount); }

        public static bool Grant(object player, int amount)
        {
            if (player == null || amount <= 0) return false;
            try
            {
                object prog = Refl.Get(player, "Progression");
                if (prog == null) { PsLog.WarnOnce("studyxp.prog", "у игрока нет Progression — опыт за изучение не выдан"); return false; }

                foreach (MethodInfo m in prog.GetType().GetMethods(Refl.Any))
                {
                    if (m.Name != "AddLevelExp" || m.IsStatic) continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 0 || !IsNumber(ps[0].ParameterType)) continue;

                    object[] args = new object[ps.Length];
                    args[0] = Convert.ChangeType(amount, ps[0].ParameterType, System.Globalization.CultureInfo.InvariantCulture);
                    for (int i = 1; i < ps.Length; i++)
                    {
                        string n = (ps[i].Name ?? "").ToLowerInvariant();
                        if (ps[i].ParameterType == typeof(bool))
                            args[i] = n.Contains("bonus") ? UseBonus : (n.Contains("notify") || n.Contains("ui") ? true : DefaultOf(ps[i]));
                        else args[i] = DefaultOf(ps[i]);      // cvar-имя и тип опыта: значения по умолчанию игры (общий опыт)
                    }
                    m.Invoke(prog, args);
                    Granted++;
                    PsLog.Info("изучение камня: выдано " + amount + " опыта");
                    return true;
                }
                PsLog.WarnOnce("studyxp.method", "Progression.AddLevelExp не найден — опыт за изучение не выдан");
            }
            catch (Exception e)
            {
                Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                PsLog.WarnOnce("studyxp.call", "не удалось выдать опыт за изучение: " + inner.Message);
            }
            return false;
        }

        private static bool IsNumber(Type t) { return t == typeof(int) || t == typeof(float) || t == typeof(long) || t == typeof(double) || t == typeof(uint); }

        private static object DefaultOf(ParameterInfo p)
        {
            if (p.IsOptional && !(p.DefaultValue is DBNull) && p.DefaultValue != Type.Missing)
                return p.ParameterType.IsEnum && p.DefaultValue != null && !p.ParameterType.IsInstanceOfType(p.DefaultValue)
                    ? Enum.ToObject(p.ParameterType, p.DefaultValue) : p.DefaultValue;
            return p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null;
        }
    }
}
