// Логгер и безопасная рефлексия. Всё, что нельзя проверить без настоящей Assembly-CSharp.dll,
// обращается к игре ПО ИМЕНАМ: неверное имя даёт null/false и одну строку в лог, а не падение мода.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace PowerStones
{
    public static class PsLog
    {
        public static bool Debug;
        public static string FilePath;
        private static readonly HashSet<string> warned = new HashSet<string>();

        public static void Info(string msg)
        {
            string line = "[PowerStones] " + msg;
            UnityEngine.Debug.Log(line);
            if (FilePath == null) return;
            try { File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + line + Environment.NewLine); }
            catch (Exception) { FilePath = null; }
        }

        /// <summary>Многострочный debug-блок: "[PowerStones][DEBUG][tag]" + тело. Только при stonedebug on.</summary>
        public static void DebugBlock(string tag, string body)
        {
            if (!Debug) return;
            string line = "[PowerStones][DEBUG][" + tag + "]\n" + body;
            UnityEngine.Debug.Log(line);
            if (FilePath == null) return;
            try { File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + line.Replace("\n", Environment.NewLine) + Environment.NewLine); }
            catch (Exception) { FilePath = null; }
        }

        public static void Warn(string msg) { Info("ВНИМАНИЕ " + msg); }
        public static void Error(string msg) { Info("ОШИБКА " + msg); }
        public static void Trace(string msg) { if (Debug) Info("DEBUG " + msg); }

        /// <summary>Одно предупреждение на ключ за сессию (чтобы тик не засорял лог).</summary>
        public static void WarnOnce(string key, string msg)
        {
            lock (warned) { if (!warned.Add(key)) return; }
            Warn(key + ": " + msg);
        }
    }

    public static class Refl
    {
        public const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static |
                                        BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>();
        private static readonly Dictionary<string, MethodInfo[]> methodCache = new Dictionary<string, MethodInfo[]>();
        private static readonly Dictionary<string, MemberInfo> memberCache = new Dictionary<string, MemberInfo>();
        private static readonly MemberInfo NoMember = typeof(Refl).GetMethod("TypeByName");

        private static MethodInfo[] MethodsNamed(Type type, string name)
        {
            string key = type.FullName + "." + name;
            lock (methodCache)
            {
                MethodInfo[] list;
                if (methodCache.TryGetValue(key, out list)) return list;
                List<MethodInfo> l = new List<MethodInfo>();
                foreach (MethodInfo m in type.GetMethods(Any)) if (m.Name == name) l.Add(m);
                list = l.ToArray();
                methodCache[key] = list;
                return list;
            }
        }

        private static MemberInfo FindMember(Type type, string name)
        {
            string key = type.FullName + "#" + name;
            lock (memberCache)
            {
                MemberInfo mi;
                if (memberCache.TryGetValue(key, out mi)) return ReferenceEquals(mi, NoMember) ? null : mi;
                mi = null;
                for (Type t = type; t != null && mi == null; t = t.BaseType)
                {
                    PropertyInfo p = t.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                    if (p != null && p.GetIndexParameters().Length == 0 && p.CanRead) { mi = p; break; }
                    FieldInfo f = t.GetField(name, Any | BindingFlags.DeclaredOnly);
                    if (f != null) mi = f;
                }
                memberCache[key] = mi ?? NoMember;
                return mi;
            }
        }

        public static Type TypeByName(string name)
        {
            Type t;
            lock (typeCache)
            {
                if (typeCache.TryGetValue(name, out t)) return t;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { t = a.GetType(name, false); } catch (Exception) { t = null; }
                    if (t != null) break;
                }
                typeCache[name] = t;
                return t;
            }
        }

        // target: экземпляр или Type (для статики)
        public static bool TryGet(object target, string name, out object value)
        {
            value = null;
            if (target == null) return false;
            Type type = target as Type ?? target.GetType();
            object obj = target is Type ? null : target;
            MemberInfo mi = FindMember(type, name);
            if (mi == null) return false;
            try
            {
                PropertyInfo p = mi as PropertyInfo;
                value = p != null ? p.GetValue(obj, null) : ((FieldInfo)mi).GetValue(obj);
                return true;
            }
            catch (Exception) { return false; }
        }

        public static object Get(object target, string name)
        {
            object v; TryGet(target, name, out v); return v;
        }

        public static object GetFirst(object target, params string[] names)
        {
            foreach (string n in names)
            {
                object v;
                if (TryGet(target, n, out v) && v != null) return v;
            }
            return null;
        }

        public static bool TrySet(object target, string name, object value)
        {
            if (target == null) return false;
            Type type = target as Type ?? target.GetType();
            object obj = target is Type ? null : target;
            for (Type t = type; t != null; t = t.BaseType)
            {
                PropertyInfo p = t.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                if (p != null && p.CanWrite && p.GetIndexParameters().Length == 0)
                {
                    try { p.SetValue(obj, Coerce(value, p.PropertyType), null); return true; } catch (Exception) { return false; }
                }
                FieldInfo f = t.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null)
                {
                    try { f.SetValue(obj, Coerce(value, f.FieldType)); return true; } catch (Exception) { return false; }
                }
            }
            return false;
        }

        public static object Coerce(object value, Type target)
        {
            if (value == null) return target.IsValueType ? Activator.CreateInstance(target) : null;
            if (target.IsInstanceOfType(value)) return value;
            if (target.IsEnum && value is string) return Enum.Parse(target, (string)value);
            try { return Convert.ChangeType(value, target, System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception) { return value; }
        }

        private static bool Accepts(Type paramType, object arg)
        {
            if (arg == null) return !paramType.IsValueType;
            if (paramType.IsInstanceOfType(arg)) return true;
            // допускаем числовые преобразования int/float/double
            if (arg is IConvertible && (paramType.IsPrimitive || paramType == typeof(decimal)) && !(arg is string) && !(arg is bool) && paramType != typeof(bool))
                return true;
            return false;
        }

        /// <summary>
        /// Вызывает первый подходящий метод. Хвостовые необязательные параметры получают значения по умолчанию.
        /// target: экземпляр или Type (статический вызов).
        /// </summary>
        public static bool TryCall(object target, string name, out object result, params object[] args)
        {
            result = null;
            if (target == null) return false;
            Type type = target as Type ?? target.GetType();
            object obj = target is Type ? null : target;
            if (args == null) args = new object[0];

            foreach (MethodInfo m in MethodsNamed(type, name))
            {
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length < args.Length) continue;
                object[] full = new object[ps.Length];
                bool ok = true;
                for (int i = 0; i < ps.Length && ok; i++)
                {
                    if (i < args.Length)
                    {
                        Type pt = ps[i].ParameterType.IsByRef ? ps[i].ParameterType.GetElementType() : ps[i].ParameterType;
                        ok = Accepts(pt, args[i]);
                        if (ok) full[i] = Coerce(args[i], pt);
                    }
                    else if (ps[i].IsOptional) full[i] = ps[i].DefaultValue is DBNull || ps[i].DefaultValue == Type.Missing
                        ? (ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null)
                        : ps[i].DefaultValue;
                    else ok = false;
                }
                if (!ok) continue;
                if (!m.IsStatic && obj == null) continue;
                try { result = m.Invoke(m.IsStatic ? null : obj, full); return true; }
                catch (TargetInvocationException e)
                {
                    PsLog.WarnOnce("call." + type.Name + "." + name, (e.InnerException ?? e).Message);
                    return false;
                }
                catch (Exception e)
                {
                    PsLog.WarnOnce("call." + type.Name + "." + name, e.Message);
                    return false;
                }
            }
            return false;
        }

        public static object Call(object target, string name, params object[] args)
        {
            object r; TryCall(target, name, out r, args); return r;
        }

        public static bool CallBool(object target, string name, params object[] args)
        {
            object r;
            return TryCall(target, name, out r, args) && r is bool && (bool)r;
        }

        public static int ToInt(object v, int fallback = 0)
        {
            if (v == null) return fallback;
            try { return Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture); } catch (Exception) { return fallback; }
        }

        public static float ToFloat(object v, float fallback = 0f)
        {
            if (v == null) return fallback;
            try { return Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture); } catch (Exception) { return fallback; }
        }

        public static bool IsA(object o, string typeName)
        {
            if (o == null) return false;
            for (Type t = o.GetType(); t != null; t = t.BaseType) if (t.Name == typeName) return true;
            return false;
        }
    }

    /// <summary>Доступ к игровому миру/игроку по именам (минимум прямых зависимостей от DLL).</summary>
    public static class G
    {
        public static object GameManager()
        {
            return Refl.Get(Refl.TypeByName("GameManager"), "Instance");
        }

        public static object World()
        {
            return Refl.Get(GameManager(), "World");
        }

        public static object PrimaryPlayer()
        {
            object w = World();
            return w == null ? null : Refl.Call(w, "GetPrimaryPlayer");
        }

        public static object Entity(int id)
        {
            object w = World();
            return w == null ? null : Refl.Call(w, "GetEntity", id);
        }

        public static int EntityId(object entity)
        {
            return Refl.ToInt(Refl.Get(entity, "entityId"), -1);
        }

        public static UnityEngine.Vector3 Position(object entity)
        {
            object p = Refl.Get(entity, "position");
            return p is UnityEngine.Vector3 ? (UnityEngine.Vector3)p : UnityEngine.Vector3.zero;
        }

        public static bool IsPlayer(object entity) { return Refl.IsA(entity, "EntityPlayer"); }
        public static bool IsLocalPlayer(object entity) { return Refl.IsA(entity, "EntityPlayerLocal"); }
        public static bool IsZombie(object entity) { return Refl.IsA(entity, "EntityZombie"); }
        public static bool IsDead(object entity) { return Refl.CallBool(entity, "IsDead"); }
    }
}
