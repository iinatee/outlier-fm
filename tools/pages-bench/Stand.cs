// Stand-ins for what MarkPages.cs uses of FM and the rest of the plugin, no more than it calls. How FM behaves here is read from its
// code (27.2.1), not guessed:
//  * PanelHistoryNode.Setup: m_panelID is filled only for a page FM has no reference to; every full page has one, so it is null.
//  * PanelManager.TryGetPanel(number): the topmost open page of that number. Panel.Identifier is the history's own.
//  * Bindings.FindNodeWithName: the name on the key itself, else on what it hangs under; an invalid key when there is none.
//  * Bindings.Get: throws for a key that isn't there, null where nothing has been answered.
//  * BindingRootCore.ValidateParameters: a page opened without a name it needs is drawn with nothing in it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine { }
namespace UnityEngine.AddressableAssets { public class AssetReferenceT<T> { public string AssetGUID; public AssetReferenceT(string g) { AssetGUID = g; } } }
namespace Il2CppSystem { public class Object { public T TryCast<T>() where T : class => this as T; } public class Text : Object { public string S; } }
namespace SI.Core
{
    public static class ManualSingleton<T> where T : class, new() { public static T Instance = new(); }
    public class TypedValue
    {
        public object V; public TypedValue(object v = null) { V = v; }
        public bool IsNull => V == null; public Type DataType => V?.GetType() ?? typeof(object);
        public Il2CppSystem.Object Get() => V as Il2CppSystem.Object; public string AsString() => Convert.ToString(V, System.Globalization.CultureInfo.InvariantCulture);
        public static TypedValue Create<T>(T v) => new(v);
    }
}
namespace SI.Bindable
{
    using SI.Core; using UnityEngine.AddressableAssets;
    public enum RebindMethod { None }
    public class PanelDescription { public List<string> parameters = new(); }
    public class PanelID { public uint m_id; public PanelDescription m_panelDescription = new(); }
    public class Panel { public uint Number, Identifier; public Bindings.Key Key; }
    public class PanelManager
    {
        public readonly List<Panel> Open = new(); public readonly List<(string Guid, Bindings.Key Key)> Built = new();
        public bool TryGetPanel(uint n, out Panel p) { p = Open.LastOrDefault(x => x.Number == n); return p != null; }
        public bool TryGetOpenPanel(PanelID id, out Panel p) => TryGetPanel(id.m_id, out p);
        public Builder Build(AssetReferenceT<PanelID> r, Bindings.Key k, object a, object b, object c, RebindMethod m) => new() { Do = () => Built.Add((r.AssetGUID, k)) };
        public class Builder { public Action Do; public void OpenAsync() => Do(); }
    }
    public class Bindings
    {
        public enum NodeFlags { None } public enum SetFlags { Default }
        internal sealed class Node { public Node Up; public string Name; public object V; public Dictionary<string, Node> Kids = new(StringComparer.OrdinalIgnoreCase); }
        public struct Key { internal Node N; public bool IsValid() => N != null; }
        public static readonly Key RootKey = new() { N = new() };
        public Key FindNodeWithName(ref Key k, ref string name) { for (var n = k.N; n != null; n = n.Up) if (n.Kids.TryGetValue(name, out var x)) return new() { N = x }; return default; }
        public TypedValue Get(ref Key k) => k.N == null ? throw new Exception("no such node") : (k.N.V is Key to ? to.N.V : k.N.V) as TypedValue;
        public void Set(ref Key k, ref string name, TypedValue v, NodeFlags f, SetFlags s) => k.N.Kids[name] = new Node { Up = k.N, Name = name, V = v };
        internal static Key Child(Key k, string name, object v = null) { var n = new Node { Up = k.N, Name = name, V = v }; k.N.Kids[name] = n; return new() { N = n }; }
        public delegate void ValueChangedCallback(Key k, TypedValue v);
    }
    public static class BindingUtils { static int _n; public static Bindings.Key CreateUniqueChild(Bindings b, Bindings.Key k, string name, Bindings.NodeFlags f) => Bindings.Child(k, name + _n++); }
    public class Ref { public string AssetGUID; }
    public class BookmarkInfo { public Ref MainPanelIDRef, PanelIDRef; }
}
namespace FM.UI
{
    using SI.Bindable; using SI.Core;
    public class Layer { public string Name; }
    public class PanelHistoryNode
    {
        public uint PanelID, Identifier; public Layer Layer = new() { Name = "ReportBody" }; public PanelID m_panelID; public List<Argument> Arguments = new(); public string Label = "";
        public class Argument { public string Name; public TypedValue Value; public ushort Parent = 0xFFFF; public Bindings.Key AbsoluteAlias; }
    }
    public class PanelHistoryManager { public List<PanelHistoryNode> m_history = new(); public string ComposeRowLabel(ref PanelHistoryNode n) => n.Label; }
    public class DatabaseRecordReference : Il2CppSystem.Object { public int Type, Index; public DatabaseRecordReference(int t, int i) { Type = t; Index = i; } }
    public class PersonReference : DatabaseRecordReference { public PersonReference(int i) : base(1, i) { } }
    public class ClubReference : DatabaseRecordReference { public ClubReference(int i) : base(3, i) { } }
    public class ContinentReference : DatabaseRecordReference { public ContinentReference(int i) : base(5, i) { } }
    public class NationalTeamContainerReference : DatabaseRecordReference { public NationalTeamContainerReference(int i) : base(9, i) { } }
    public class NationReference : DatabaseRecordReference { public NationReference(int i) : base(10, i) { } }
    public class TeamReference : DatabaseRecordReference { public TeamReference(int i) : base(24, i) { } }
    public class CompReference : DatabaseRecordReference { public CompReference(int i) : base(25, i) { } }
    public class OpenBookmarkEvent { public Ref BookmarkPanelID, MainTabPanelID; }
    public class GameWorldTabsAndBookmarksModule { public void OnOpenBookmarkEvent(OpenBookmarkEvent e) { } }
}
namespace Outlier
{
    using SI.Bindable; using SI.Core; using FM.UI;
    internal static class Out { public static readonly List<string> Lines = new(); public static void Line(string s) => Lines.Add(s); }
    internal static class Settings { public static string FirstLine(string s) => s.Split('\n')[0]; }
    internal static class League { public static bool BeforeCareer; }
    internal static class MatchLoadFade { public static bool Loading; }
    internal static class ClubAsk
    {
        public static int RecordKind(TypedValue v) => v?.V is DatabaseRecordReference r ? r.Type : -1; public static string Str(TypedValue v) => v?.V as string;
        public static bool Yes(TypedValue v) => v.V is true; public static double Number(TypedValue v) => Convert.ToDouble(v.V);
    }
    internal static class Fm
    {
        public static readonly Bindings B = new(); public static string Span(string s) => s; public static string Text(string s) => s;
        public static readonly Dictionary<string, TypedValue> Game = new();                    // what the game answers at a path
        public static Func<DatabaseRecordReference, string> Unique = r => $"u{r.Type}-{r.Index}";      // and for a record's unique number
        public static void Once(string path, Action<TypedValue> to) { if (Game.TryGetValue(path, out var v)) to(v); }
        public static TypedValue Rewrap(TypedValue v) => v == null ? null : new(v.V); public static TypedValue AsTyped(Il2CppSystem.Object o) => new(o);
        public static (Bindings.Key, Bindings.ValueChangedCallback) Request(TypedValue of, string path, Action<TypedValue> to) { if (path == "UniqueId" && of.V is DatabaseRecordReference r) to(new(Unique(r))); return default; }
        public static void Release(List<(Bindings.Key, Bindings.ValueChangedCallback)> l) { }
        static long _n; public static Bindings.Key Child(Bindings.Key parent, string name, Bindings.NodeFlags f = Bindings.NodeFlags.None) => Bindings.Child(parent, name + ++_n);
    }
}
