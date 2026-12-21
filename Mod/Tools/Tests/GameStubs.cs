// Заглушки API игры/Unity/Harmony ТОЛЬКО для проверки компиляции и логики вне игры. В мод не входят.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    public static class Debug { public static void Log(object m) { } public static void LogWarning(object m) { } public static void LogError(object m) { } }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return new Vector3(0, 0, 0); } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); } }
    public struct Color { public float r, g, b, a; public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1, 1, 1, 1); } } }
    public static class Time { public static int frameCount = 1; }
}
namespace HarmonyLib
{
    public class HarmonyMethod { public HarmonyMethod(Type t, string n) { } }
    public class Harmony { public Harmony(string id) { } public void Patch(MethodBase m, HarmonyMethod pre, HarmonyMethod post) { } }
    public static class AccessTools
    {
        public static MethodBase Method(Type t, string n) { return t.GetMethod(n, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); }
        public static FieldInfo Field(Type t, string n) { return t.GetField(n, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); }
    }
}
public class Mod { public string Path = "."; }
public interface IModApi { void InitMod(Mod m); }
public class CommandSenderInfo { public object RemoteClientInfo; }
public abstract class ConsoleCmdAbstract
{
    public abstract string[] getCommands(); public abstract string getDescription(); public virtual string getHelp() { return ""; }
    public abstract void Execute(List<string> p, CommandSenderInfo s);
}
public class TypedMetadataValue { public enum TypeTag { None, Integer, Float, String, Bool } public TypeTag Tag; public object Value; }
public class ItemClass
{
    public string Name = "x"; public string GetItemName() { return Name; }
    public static ItemValue GetItem(string name, bool ci) { return name.StartsWith("powerStone") || name == "modArmorPlatingBasic" ? new ItemValue() : new ItemValue { type = 0 }; }
}
public class ItemValue
{
    public static ItemValue None = new ItemValue { type = 0 };
    public int type = 1; public ushort Quality { get; set; }
    public ItemValue[] Modifications = new ItemValue[0];
    public ItemClass ItemClass { get { return new ItemClass(); } }
    public Dictionary<string, TypedMetadataValue> Metadata;
    public bool IsEmpty() { return type == 0; }
    public ItemValue Clone() { var c = (ItemValue)MemberwiseClone(); if (Metadata != null) c.Metadata = new Dictionary<string, TypedMetadataValue>(Metadata); return c; }
    public void SetMetadata(string key, object value, TypedMetadataValue.TypeTag tag)
    { if (Metadata == null) Metadata = new Dictionary<string, TypedMetadataValue>(); Metadata[key] = new TypedMetadataValue { Tag = tag, Value = value }; }
    public object GetMetadata(string key) { TypedMetadataValue v; return Metadata != null && Metadata.TryGetValue(key, out v) ? v.Value : null; }
    public bool HasMetadata(string key, TypedMetadataValue.TypeTag tag = TypedMetadataValue.TypeTag.None)
    { TypedMetadataValue v; return Metadata != null && Metadata.TryGetValue(key, out v) && (tag == TypedMetadataValue.TypeTag.None || v.Tag == tag); }
}
public class ItemStack { public ItemValue itemValue { get; set; } public int count; public ItemStack(ItemValue v, int c) { itemValue = v; count = c; } public bool IsEmpty() { return itemValue == null || itemValue.IsEmpty(); } }

// ---- заглушки UI (сигнатуры сверены по 7dtd_kit) ----
public class XUi { }
public class XUiController { public XUi xui; }
public class XUiC_ItemStack : XUiController
{
    public enum StackLocationTypes { Backpack, ToolBelt }
    public ItemStack ItemStack { get; set; }
    public StackLocationTypes StackLocation { get; set; }
}
public class BaseItemActionEntry
{
    public enum GamepadShortCut { DPadUp, DPadLeft, DPadRight, DPadDown, None, Max }
    public string ActionName { get; set; }
    public string IconName { get; set; }
    public XUiController ItemController { get; set; }
    public BaseItemActionEntry(XUiController c, string actionName, string spriteName, GamepadShortCut shortcut = GamepadShortCut.None, string soundName = "", string disabledSoundName = "") { ItemController = c; }
    public virtual void OnActivated() { }
}
public class ItemActionEntryUse : BaseItemActionEntry { public ItemActionEntryUse() : base(null, "", "") { } }
public class XUiC_ItemActionList : XUiController { public void AddActionListEntry(BaseItemActionEntry e) { } }
public class Recipe { public int itemValueType, count; public float craftingTime; public bool IsScrap; public System.Collections.Generic.List<ItemStack> ingredients = new System.Collections.Generic.List<ItemStack>(); }
public static class Localization { public static string Get(string k, bool ci = false, string lang = null) { return k; } }
public class EntityPlayerLocal { }
public class GameManager { public static GameManager Instance = new GameManager(); public object World = new object(); public static void ShowTooltip(EntityPlayerLocal p, string text, bool now = false, bool pin = false, float timeout = 0f) { } }
