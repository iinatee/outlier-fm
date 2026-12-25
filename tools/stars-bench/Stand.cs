// Stand-ins for what TacticStars.cs uses of Unity, FM and the rest of the plugin: only what it calls, and only as far as the checks need it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } }
    public struct Rect { public float x, y, width, height; public Rect(float a, float b, float w, float h) { x = a; y = b; width = w; height = h; } public Vector2 center => new(x + width / 2, y + height / 2); }
    public struct Color { public float a; public static Color clear => new() { a = 0 }; }
    public static class Time { public static float realtimeSinceStartup; }
}
namespace UnityEngine.UIElements
{
    public enum StyleKeyword { Null } public enum DisplayStyle { Flex, None } public enum Visibility { Visible, Hidden } public enum Position { Relative, Absolute } public enum FlexDirection { Column, Row } public enum Align { Auto, Center }
    public enum PickingMode { Position, Ignore }
    public struct StyleColor { public Color? C; public StyleColor(StyleKeyword k) { C = null; } public static implicit operator StyleColor(Color c) => new() { C = c }; }
    public class IStyle { public StyleColor color; public float? fontSize, height, top, left; public Position position; public FlexDirection flexDirection; public Align alignItems; }
    public class Hier { readonly VisualElement _e; public Hier(VisualElement e) { _e = e; } public VisualElement parent => _e.Up; public int childCount => _e.Kids.Count; public VisualElement this[int i] => _e.Kids[i]; }
    public struct Rs { public DisplayStyle display; public Visibility visibility; }
    public struct Found<T> { public IEnumerable<T> All; public List<T> ToList() => All.ToList(); }
    public class VisualElement
    {
        static int _next = 1; readonly int _no = _next++;
        public string name = ""; public VisualElement Up; public readonly List<VisualElement> Kids = new(); public readonly HashSet<string> Classes = new(); public readonly IStyle style = new(); public PickingMode pickingMode;
        public bool Shown = true, Here = true, IsPage; public float W = 30, H = 16;      // Shown: display; Here: visible
        public IntPtr Pointer => (IntPtr)_no; public Hier hierarchy => new(this); public object panel { get { var e = this; while (e.Up != null) e = e.Up; return e.IsPage ? e : null; } }
        public void Add(VisualElement k) { k.RemoveFromHierarchy(); k.Up = this; Kids.Add(k); } public void RemoveFromHierarchy() { Up?.Kids.Remove(this); Up = null; }
        public T With<T>(T k) where T : VisualElement { Add(k); return k; }
        public void AddToClassList(string c) => Classes.Add(c);
        public IEnumerable<VisualElement> All() { yield return this; foreach (var k in Kids) foreach (var x in k.All()) yield return x; }
        public VisualElement Q(string n, string c) => All().Skip(1).FirstOrDefault(e => e.name == n); public Found<T> Query<T>(string n, string c) where T : VisualElement => new() { All = All().Skip(1).Where(e => e.name == n).OfType<T>() };
        public T TryCast<T>() where T : class => this as T;
        public bool areAncestorsAndSelfDisplayed { get { for (var e = this; e != null; e = e.Up) if (!e.Shown) return false; return true; } }
        public Rs resolvedStyle { get { bool v = true; for (var e = this; e != null; e = e.Up) v &= e.Here; return new() { display = Shown ? DisplayStyle.Flex : DisplayStyle.None, visibility = v ? Visibility.Visible : Visibility.Hidden }; } }
        public Rect layout => panel != null && areAncestorsAndSelfDisplayed ? new(0, 0, W, H) : new(0, 0, float.NaN, float.NaN); public Rect worldBound => layout; public Vector2 WorldToLocal(Vector2 p) => p;
    }
    public class TextElement : VisualElement { public string text = ""; }
}
namespace SI.Bindable
{
    using UnityEngine.UIElements;
    public class Bindings { public struct Key { } }
    // FM makes the parts of these when they are first shown, not with the element (ConditionalVisualElement.CloneChildren)
    public class SIVisible : VisualElement { public Action<VisualElement> Make; public SIVisible() { Shown = false; } public void Show(bool on) { if (on && Make != null) { Make(this); Make = null; } Shown = on; } }
    public class BindableSwitchElement : VisualElement
    {
        public Func<VisualElement>[] Make; readonly VisualElement[] _made = new VisualElement[2];
        public void Turn(int i) { if (_made[i] == null) Add(_made[i] = Make[i]()); for (int k = 0; k < 2; k++) if (_made[k] != null) _made[k].Shown = k == i; Outlier.TacticStars.Turned(this, i); }
    }
}
namespace SI.Core { public class TypedValue { public object V; public static TypedValue Create(int i) => new() { V = (double)i }; public static TypedValue CreateCopyFrom(TypedValue v) => new() { V = v.V }; public override bool Equals(object o) => o is TypedValue t && Equals(V, t.V); public override int GetHashCode() => 0; } }
namespace FM.UI { public class FMStarRatingTemp : UnityEngine.UIElements.VisualElement { public bool m_minValueReady, m_maxValueReady; public int m_maxValue = -1; } }

namespace Outlier
{
    using SI.Bindable; using SI.Core; using UnityEngine.UIElements;
    internal static class Out { public static string Dir = System.IO.Directory.CreateTempSubdirectory("stars").FullName; public static readonly List<string> Lines = new(); public static void Line(string s) { Lines.Add(s); if (Environment.GetEnvironmentVariable("SAY") != null) Console.WriteLine(s); } }
    internal static class Settings { public static string FirstLine(string s) => s.Split('\n')[0]; }
    internal static class Idle { public static long ForPage(double ms) => 0; }
    internal static class ClubOurs { public static TypedValue Team = new() { V = "our team" }, Human; }
    internal static class ClubAsk { public class Place { public bool Ours; public List<TypedValue> Held = new(); public Dictionary<string, TypedValue> Key; } public static (int Kind, int No) Record(TypedValue v) => v?.V is string s ? (1, s.Aggregate(7, (h, c) => (h * 31 + c) & 0xffffff)) : (-1, -1); public static double Number(TypedValue v) => v?.V is double d ? d : double.NaN; }
    internal static class DealView { public static VisualElement Stars(VisualElement p, DealRule.Stars s) => p.With(new VisualElement { name = "ours " + s.Key }); }
    internal static class Fm
    {
        public static readonly Dictionary<VisualElement, Dictionary<string, object>> At = new();
        public static TypedValue Context(VisualElement e, string name, out string where, bool remappers) { where = null; for (var a = e; a != null; a = a.hierarchy.parent) if (At.TryGetValue(a, out var d) && d.TryGetValue(name, out var v)) return new() { V = v }; return null; }
        public static TypedValue Rewrap(TypedValue v) => v == null ? null : new() { V = v.V };
        public static Dictionary<string, TypedValue> Place(Action<string, Exception> _, params (string N, TypedValue V)[] names) => names.Where(x => x.V != null).ToDictionary(x => x.N, x => x.V);
    }
    // The plugin's own MatchBeat keeps the time. FM answers in the next frame, and says nothing at all where it has no figure
    internal sealed class Pulse
    {
        public bool Silent; public int Version; readonly MatchBeat _beat; readonly ClubAsk.Place _at; bool _over; readonly List<(int Frame, Action Do)> _due = new();
        public static int Live, Reads, Frame; public int Rounds => _beat.Rounds; public void Hurry() => _beat.Hurry();
        public Pulse(string part, string what, float every, ClubAsk.Place at) { _beat = new MatchBeat(every, Frame); _at = at; Live++; }
        public void End() { if (_over) return; Live--; _over = true; _beat.End(); }
        void Ask(TypedValue from, string path, Action<TypedValue> sink, ClubAsk.Place at)
        {
            MatchBeat.Figure f = null;
            f = _beat.Add(path, () => { Reads++; _due.Add((Frame + 1, () => { if (!_over && Game.Answer(from.V, path, (at ?? _at).Key) is { } v && _beat.Heard(f, v is object[] l ? "list " + l.GetHashCode() : v.ToString())) sink(new() { V = v }); })); }, () => { });
        }
        public void Num(TypedValue f, string p, Action<double> s, ClubAsk.Place at = null) => Ask(f, p, v => s(ClubAsk.Number(v)), at); public void Any(TypedValue f, string p, Action<TypedValue> s, ClubAsk.Place at = null) => Ask(f, p, s, at); public void Record(TypedValue f, string p, Action<TypedValue> s, ClubAsk.Place at = null) => Ask(f, p, s, at);
        public void Text(TypedValue f, string p, Action<string> s, ClubAsk.Place at = null) => Ask(f, p, v => s((string)v.V), at); public void List(TypedValue f, string p, Action<List<TypedValue>> s, ClubAsk.Place at = null, int most = 200) => Ask(f, p, v => s(((object[])v.V).Select(x => new TypedValue { V = x }).ToList()), at);
        public void Tick(float now, long until, long mark, string a, bool b)
        {
            if (_over) return;
            foreach (var d in _due.Where(d => d.Frame <= Frame).ToList()) { _due.Remove(d); d.Do(); if (_over) return; }
            if (_beat.Tick(now, Frame, mark, true, () => true) && _beat.Last.Count > 0) Version++;
        }
    }
}
