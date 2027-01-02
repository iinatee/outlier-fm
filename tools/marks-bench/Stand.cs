// Stand-ins for what Marks.cs uses of Unity, FM and the rest of the plugin: only what it calls, and only as far as the checks need it.
// Layout here is a plain stack (every element of Marks.cs has its height set); how it really lies is checked with FM's engine from the JSON.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y; public Vector2(float a, float b) { x = a; y = b; }
        public static Vector2 operator -(Vector2 a, Vector2 b) => new(a.x - b.x, a.y - b.y);
        public float sqrMagnitude => x * x + y * y;
    }
    public struct Vector3 { public float x, y, z; }
    public struct Rect
    {
        public float x, y, width, height; public Rect(float a, float b, float w, float h) { x = a; y = b; width = w; height = h; }
        public float xMin => x; public float yMin => y; public float xMax => x + width; public float yMax => y + height; public Vector2 center => new(x + width / 2, y + height / 2);
        public bool Contains(Vector2 p) => p.x >= xMin && p.x < xMax && p.y >= yMin && p.y < yMax;
    }
    public struct Color
    {
        public float r, g, b, a; public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new(1, 1, 1);
        public override string ToString() => FormattableString.Invariant($"rgba({r * 255:0},{g * 255:0},{b * 255:0},{a:0.###})");
    }
    public enum FontStyle { Normal, Bold }
    public enum TextAnchor { MiddleLeft, MiddleCenter, MiddleRight }
    public enum KeyCode { None, Return, KeypadEnter, Escape }
    public static class Time { public static float realtimeSinceStartup; }
    public class Object { }
    public static class Resources { public static object[] Has = Array.Empty<object>(); public static T[] FindObjectsOfTypeAll<T>() => Has.OfType<T>().ToArray(); }
}
namespace UnityEngine.InputSystem { public class Keyboard { public static Keyboard current = new(); public Key escapeKey = new(); public class Key { public bool wasPressedThisFrame, isPressed; } } public class Mouse { public static Mouse current = new(); public Button leftButton = new(); public class Button { public bool isPressed; } } }

namespace UnityEngine.UIElements
{
    public enum StyleKeyword { Undefined, Null, Auto, None, Initial }
    public enum DisplayStyle { Flex, None } public enum Position { Relative, Absolute } public enum FlexDirection { Column, Row } public enum Align { Auto, Center, Stretch, FlexStart } public enum Justify { FlexStart, Center, SpaceBetween }
    public enum Overflow { Visible, Hidden } public enum WhiteSpace { Normal, NoWrap } public enum TextOverflow { Clip, Ellipsis } public enum PickingMode { Position, Ignore } public enum TrickleDown { NoTrickleDown, TrickleDown }
    public enum LineCap { Butt, Round } public enum LineJoin { Miter, Round } public enum ScrollViewMode { Vertical } public enum ContextType { Player }
    public struct StyleColor { public object V; public StyleColor(Color c) { V = c; } public StyleColor(StyleKeyword k) { V = k; } }
    public partial struct SV
    {
        public object V;
        public static implicit operator SV(float f) => new() { V = f }; public static implicit operator SV(StyleKeyword k) => new() { V = k }; public static implicit operator SV(Color c) => new() { V = c }; public static implicit operator SV(StyleColor c) => new() { V = c.V };
        public static implicit operator SV(DisplayStyle e) => new() { V = e }; public static implicit operator SV(Position e) => new() { V = e }; public static implicit operator SV(FlexDirection e) => new() { V = e }; public static implicit operator SV(Align e) => new() { V = e };
        public static implicit operator SV(Justify e) => new() { V = e }; public static implicit operator SV(Overflow e) => new() { V = e }; public static implicit operator SV(WhiteSpace e) => new() { V = e }; public static implicit operator SV(TextOverflow e) => new() { V = e };
        public static implicit operator SV(FontStyle e) => new() { V = e }; public static implicit operator SV(TextAnchor e) => new() { V = e };
    }
    public partial class IStyle
    {
        public readonly Dictionary<string, object> P = new();
        SV G([System.Runtime.CompilerServices.CallerMemberName] string n = "") => new() { V = P.TryGetValue(n, out var v) ? v : null };
        void S(SV v, [System.Runtime.CompilerServices.CallerMemberName] string n = "") { if (v.V is StyleKeyword.Null) P.Remove(n); else P[n] = v.V; }
        public float F(string n, float or = 0) => P.TryGetValue(n, out var v) && v is float f ? f : or;
        public bool Has(string n, object v) => P.TryGetValue(n, out var x) && Equals(x, v);
        public SV width { get => G(); set => S(value); } public SV height { get => G(); set => S(value); } public SV minHeight { get => G(); set => S(value); } public SV minWidth { get => G(); set => S(value); }
        public SV left { get => G(); set => S(value); } public SV right { get => G(); set => S(value); } public SV top { get => G(); set => S(value); } public SV bottom { get => G(); set => S(value); }
        public SV marginLeft { get => G(); set => S(value); } public SV marginRight { get => G(); set => S(value); } public SV marginTop { get => G(); set => S(value); } public SV marginBottom { get => G(); set => S(value); }
        public SV paddingLeft { get => G(); set => S(value); } public SV paddingRight { get => G(); set => S(value); } public SV paddingTop { get => G(); set => S(value); } public SV paddingBottom { get => G(); set => S(value); }
        public SV borderLeftWidth { get => G(); set => S(value); } public SV borderRightWidth { get => G(); set => S(value); } public SV borderTopWidth { get => G(); set => S(value); } public SV borderBottomWidth { get => G(); set => S(value); }
        public SV borderLeftColor { get => G(); set => S(value); } public SV borderTopColor { get => G(); set => S(value); } public SV borderRadius { get => G(); set => S(value); } public SV borderColor { get => G(); set => S(value); }
        public SV flexGrow { get => G(); set => S(value); } public SV flexShrink { get => G(); set => S(value); } public SV flexBasis { get => G(); set => S(value); } public SV flexDirection { get => G(); set => S(value); }
        public SV alignItems { get => G(); set => S(value); } public SV alignSelf { get => G(); set => S(value); } public SV justifyContent { get => G(); set => S(value); } public SV position { get => G(); set => S(value); } public SV display { get => G(); set => S(value); }
        public SV overflow { get => G(); set => S(value); } public SV whiteSpace { get => G(); set => S(value); } public SV textOverflow { get => G(); set => S(value); } public SV unityTextAlign { get => G(); set => S(value); } public SV unityFontStyleAndWeight { get => G(); set => S(value); }
        public SV color { get => G(); set => S(value); } public SV backgroundColor { get => G(); set => S(value); } public SV fontSize { get => G(); set => S(value); } public SV opacity { get => G(); set => S(value); }
    }
    public class IPanel { public VisualElement visualTree; public FocusController focusController = new(); }
    public class FocusController { public VisualElement focusedElement; }
    public class EventBase { public bool Stopped; public void StopPropagation() => Stopped = true; }
    public class PointerDownEvent : EventBase { public int button; public Vector3 position; }
    public class KeyDownEvent : EventBase { public KeyCode keyCode; }
#if RAIL
    public class EventCallback<T> { public Action<T> A; public static implicit operator EventCallback<T>(Action<T> a) => new() { A = a }; }      // as in the plugin: FM's own class, made from ours
#else
    public delegate void EventCallback<T>(T e);
#endif
    public static class PointerDeviceState { public static Vector2 At; public static Vector3 GetPointerPosition(int i, ContextType t) => new() { x = At.x, y = At.y }; }
    public class Painter2D
    {
        public readonly List<string> Out = new(); string _d = "";
        public Color strokeColor, fillColor; public float lineWidth; public LineCap lineCap; public LineJoin lineJoin;
        static string N(float f) => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        public void BeginPath() => _d = ""; public void MoveTo(Vector2 p) => _d += $"M{N(p.x)} {N(p.y)}"; public void LineTo(Vector2 p) => _d += $"L{N(p.x)} {N(p.y)}"; public void ClosePath() => _d += "Z";
        public void Stroke() => Out.Add($"<path d='{_d}' fill='none' stroke='{strokeColor}' stroke-width='{N(lineWidth)}' stroke-linecap='round' stroke-linejoin='round'/>"); public void Fill() => Out.Add($"<path d='{_d}' fill='{fillColor}'/>");
    }
    public class Hier
    {
        readonly VisualElement _e; public Hier(VisualElement e) { _e = e; }
        public VisualElement parent => _e.Up; public int childCount => _e.Kids.Count; public VisualElement this[int i] => _e.Kids[i];
        public void Add(VisualElement k) => Insert(_e.Kids.Count, k); public void Insert(int i, VisualElement k) { k.RemoveFromHierarchy(); k.Up = _e; _e.Kids.Insert(Math.Min(i, _e.Kids.Count), k); }
    }
    public partial class VisualElement
    {
        public string name = ""; public VisualElement Up; public readonly List<VisualElement> Kids = new(); public readonly IStyle style = new(); public PickingMode pickingMode; public readonly HashSet<string> Classes = new();
        public Action<Painter2D, Rect> Draw; public readonly List<object> Calls = new(); public Sched schedule = new();
        public virtual VisualElement contentContainer => this; public Hier hierarchy => new(this); public IPanel panel { get { for (var e = this; e != null; e = e.Up) if (e.OwnPanel != null) return e.OwnPanel; return null; } } public IPanel OwnPanel;
        public void Add(VisualElement k) => contentContainer.hierarchy.Add(k); public void Clear() { foreach (var k in Kids.ToList()) k.RemoveFromHierarchy(); }
        public void RemoveFromHierarchy() { Up?.Kids.Remove(this); Up = null; }
        public void AddToClassList(string c) => Classes.Add(c); public bool ClassListContains(string c) => Classes.Contains(c);
        public IEnumerable<VisualElement> All() { yield return this; foreach (var k in Kids) foreach (var x in k.All()) yield return x; }
        public VisualElement Q(string n, string c) => All().FirstOrDefault(e => (n == null || e.name == n) && (c == null || e.Classes.Contains(c)));
        public bool Contains(VisualElement o) { for (var e = o; e != null; e = e.Up) if (e == this) return true; return false; }
        public void RegisterCallback<T>(EventCallback<T> c, TrickleDown t = TrickleDown.NoTrickleDown) => Calls.Add(c);
        public IntPtr Pointer => (IntPtr)System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
        public void Focus() { if (Steals) return; panel.focusController.focusedElement = this; } public static bool Steals;
        public T TryCast<T>() where T : class => this as T;
        public Rs resolvedStyle => new() { fontSize = style.F("fontSize", 12), display = style.Has("display", DisplayStyle.None) ? DisplayStyle.None : DisplayStyle.Flex }; public struct Rs { public float fontSize; public DisplayStyle display; }
        // a stack: every height is set; the rest fills
        public Rect Box; public Rect layout => new(Box.x - (Up?.Box.x ?? 0), Box.y - (Up?.Box.y ?? 0), Box.width, Box.height); public Rect worldBound => Shown ? Box : new Rect(0, 0, 0, 0);
        public bool Shown { get { for (var e = this; e != null; e = e.Up) if (e.style.Has("display", DisplayStyle.None)) return false; return panel != null; } }
        public Vector2 WorldToLocal(Vector2 p) => new(p.x - Box.x, p.y - Box.y);
        public virtual float Own(float w) => style.P.TryGetValue("height", out var h) && h is float f ? f : Kids.Where(k => !k.style.Has("position", Position.Absolute) && !k.style.Has("display", DisplayStyle.None)).Sum(k => k.Own(w) + k.style.F("marginTop") + k.style.F("marginBottom")) + style.F("paddingTop") + style.F("paddingBottom");
        public virtual void Lay(Rect r)
        {
            Box = r; float y = r.y + style.F("paddingTop"); bool row = style.Has("flexDirection", FlexDirection.Row);
            foreach (var k in Kids)
            {
                var s = k.style; if (s.Has("display", DisplayStyle.None)) continue;
                if (s.Has("position", Position.Absolute)) { float l = s.F("left"), w = s.F("width", r.width - l - s.F("right")), h = s.F("height", k.Own(r.width)); if (h <= 0) h = r.height - s.F("top") - s.F("bottom"); k.Lay(new Rect(r.x + l, s.P.ContainsKey("top") || !s.P.ContainsKey("bottom") ? r.y + s.F("top") : r.yMax - s.F("bottom") - h, w, h)); continue; }
                if (row) { k.Lay(new Rect(r.x, r.y, s.F("width", r.width), r.height)); continue; }
                y += s.F("marginTop"); float hh = s.F("flexGrow") > 0 && !(s.P.TryGetValue("height", out var q) && q is float) ? r.yMax - y : k.Own(r.width); k.Lay(new Rect(r.x, y, r.width, hh)); y += hh + s.F("marginBottom");
            }
        }
        public enum MeasureMode { Undefined }
    }
    public class Sched { public static readonly List<Action> Later = new(); public void Execute(Il2CppSystem.Action a) => Later.Add(a.A); }
    public class TextElement : VisualElement
    {
        public string text = "";
        // a little wider than FM's font on average; the true widths are checked with FM's own font
        public Vector2 MeasureTextSize(string t, float w, MeasureMode a, float h, MeasureMode b) => new(t.Length * 0.548f * style.F("fontSize", 12), 0);
    }
    public class Label : TextElement { public Label(string t = "") { text = t; } }
    public class TextField : VisualElement { public int maxLength; public string text = ""; public bool All_; public void SetValueWithoutNotify(string s) => text = s; public void SelectAll() => All_ = true; }
    public class Scroller : VisualElement { public float highValue; }
    public class ScrollView : VisualElement
    {
        readonly VisualElement _in; public readonly Scroller verticalScroller = new(); public float mouseWheelScrollSize; Vector2 _at;
        public ScrollView(ScrollViewMode m) { _in = new VisualElement { name = "unity-content-container" }; hierarchy.Add(_in); hierarchy.Add(verticalScroller); verticalScroller.style.position = Position.Absolute; verticalScroller.style.width = 6; }
        public override VisualElement contentContainer => _in;
        public Vector2 scrollOffset { get => _at; set { _at = new(0, Math.Max(0, Math.Min(value.y, Math.Max(0, _in.Box.height - Box.height)))); Lay(Box); } }
        public override void Lay(Rect r)
        {
            Box = r; float h = _in.Own(r.width); if (_at.y > Math.Max(0, h - r.height)) _at.y = Math.Max(0, h - r.height);
            _in.Lay(new Rect(r.x, r.y - _at.y, r.width, h)); bool on = h > r.height + 0.5f; verticalScroller.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; verticalScroller.Box = new Rect(r.xMax - 10, r.y, 6, r.height);
        }
    }
}
namespace Il2CppSystem { public class Action { public System.Action A; public static implicit operator Action(System.Action a) => new() { A = a }; } }
namespace Il2CppInterop.Runtime { public static class DelegateSupport { 
#if RAIL
        public static T ConvertDelegate<T>(Delegate d) => (T)typeof(T).GetMethod("op_Implicit").Invoke(null, new object[] { d });
#else
        public static T ConvertDelegate<T>(Delegate d) where T : Delegate => (T)Delegate.CreateDelegate(typeof(T), d.Target, d.Method);
#endif
    } }
namespace BepInEx { public static class Paths { public static string ConfigPath; } }
namespace SI.Core { public static class ManualSingleton<T> where T : class, new() { public static T Instance = new(); } }
// FM has one hold for everybody and doesn't count
namespace SI.Input { public class InputManager { public static int Held; public bool IsExclusiveInputActive => Held > 0; public void OnExclusiveInputBegin() => Held = 1; public void OnExclusiveInputEnd() => Held = 0; } }
namespace SI.Bindable
{
    public class List_<T> : List<T> { public int _version; public IntPtr Pointer => (IntPtr)7; }
    public class BookmarksList { public List_<BookmarkInfo> m_bookmarks = new(); }
    public class Ref { public string AssetGUID; }
    public class BookmarkInfo { public uint PanelUID; public string BookmarkText; public Ref MainPanelIDRef = new(), PanelIDRef = new(); }
}
namespace FM.UI
{
    public class Held<T> { public T m_value; }
    public class GameWorldTabsAndBookmarksModule { public Held<SI.Bindable.BookmarksList> m_currentSelectedBookmarksList = new() { m_value = new() }, m_allBookmarksList = new() { m_value = new() }; }
#if !RAIL
    public class PanelHistoryManager { }
#endif
}
namespace Outlier
{
    using UnityEngine; using UnityEngine.UIElements;
    internal static class Out { public static readonly List<string> Lines = new(); public static void Line(string s) => Lines.Add(s); }
    internal static class Settings { public static bool Yes = true; public static readonly HashSet<string> Off = new(); public static bool On(string k) => Yes && !Off.Contains(k); public static bool PartOff(string p) => false; public static string FirstLine(string s) => s.Split('\n')[0]; }
    internal static class Fm { public static string Text(string s) => s; }
    internal sealed class ColPick { }
    internal sealed class Ticked { public void Clear() { } }      // Scout Reports (ReportRule): only named by the facts
    internal sealed class ReportView { public bool List; public void NewSave() { } }
    internal sealed class Listing { }
    internal static class ContinueCard { public static bool On; }
    internal static class Lent { public static void Over(List<object> keep) => keep.Clear(); }
    internal static class DayRule { public static string Score(Game g) => g.Score ?? ""; }
    internal static class ContinuePlan { public static void Story(Bx t, CompStory s, float x, float y, float w, float h, float pic) { } }
    internal static class PrefReturn { public static void Kept(object page) { } }
    // The mark that glides is off: every row draws its own
    internal static class Glide
    {
        public static bool On = false, Later = false, Pictured = false; public static readonly Mark Book = new();
        public sealed class Mark { public readonly GlideRule Rule = new(); public readonly VisualElement El = new(); public void Into(VisualElement v) { } public void Draw() { } }
        public static void Ahead(uint uid, bool sure) { } public static void Then(Action open) => open(); public static void Not() { }
    }
#if !RAIL      // tools/rail-bench has the plugin's own Rail.cs, and stand-ins of its own for what that touches
    internal static class RailRead { public static RailFacts Facts = new(); public static RailFacts Now() => Facts; }
    internal static class Rail { public static bool Beside = true, RowsUp = false; public static string PageName = "Squad"; }      // RowsUp: most checks here are about bookmarks of pages the list has too
    internal static class Tip
    {
        public static void Hot(VisualElement e, Color a, Color b, Color c, Color d) => e.Classes.Add("hot"); public static void Font(VisualElement a, VisualElement b) { }
    }
#endif
    internal static class Slots
    {
        public static void Click(VisualElement e, Action a, List<object> keep) { Action<PointerDownEvent> c = x => { if (x.button == 0) a(); }; keep.Add(c); e.RegisterCallback(Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(c)); }
    }
    internal static class KeyFindings
    {
        public static Color Hex(uint c, float a = 1) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, a);
        public static Label Lbl(VisualElement p, string t, float size, Color c, bool bold = false) { var l = new Label(t ?? ""); l.style.fontSize = size; l.style.color = c; if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold; l.pickingMode = PickingMode.Ignore; p.Add(l); return l; }
        public static void Radius(VisualElement e, float r) => e.style.borderRadius = r;
        public static void Border(VisualElement e, float w, Color c) { e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = w; e.style.borderColor = c; }
        public static void SlimScroll(ScrollView s) { s.contentContainer.style.paddingRight = 12; }
        public static void Paint(VisualElement e, Action<Painter2D, Rect> d, List<object> keep = null) { keep?.Add(d); e.Draw = d; }
    }
    internal static class MarkPages
    {
        internal sealed class Found { public MarkBook.Page Page; public string Why = "", Said = ""; public MarkBook.Page Next; }
        public static (uint Uid, bool Whole) Next(FM.UI.PanelHistoryManager h, int at) => (Open_?.Page?.Uid ?? 0, Open_?.Page is { OfOne: false });
        static readonly Dictionary<uint, PageTable.Row> _table = Table(); static Dictionary<uint, PageTable.Row> Table() { using var r = new System.IO.StreamReader(System.IO.Path.Combine(AppContext.BaseDirectory, "pages.txt")); return PageTable.Read(r); }
        public static uint Uid(string guid) => 0;
        public static PageTable.Need[] Needs(uint uid) => _table.TryGetValue(uid, out var row) ? row.Needs : null;
        public static string Career = "today"; public static Found Open_; public static readonly List<string> Did = new(); public static string Answer = ""; static bool _numbered; static Action<string> _done;
        public static void NewSave() { } public static void Refresh(float t) { } public static Found Now(FM.UI.PanelHistoryManager h, int at, string main) => Open_;
        public static void Number(Found f) => _numbered = true; public static bool Numbered() { bool b = _numbered; _numbered = false; return b; }
        public static void Open(MarkBook.Page p, Action<string> done, float now) { Did.Add("own " + p.Title); _done = done; }
        public static void Tick(float now) { var d = _done; _done = null; d?.Invoke(Answer); }
        public static void OpenFm(FM.UI.GameWorldTabsAndBookmarksModule m, SI.Bindable.BookmarkInfo b) => Did.Add("fm " + b.BookmarkText);
    }
    internal static class TrainingPlan { internal static void Arrow(Bx b, float x, float y, uint ink = 0) { } }      // (ClubBoard draws with it; no page of ours is drawn here)
}
