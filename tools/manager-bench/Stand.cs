// Stand-ins for what ManagerPage.cs uses of Unity, FM and the rest of the plugin, no more than it calls.
//  * FM answers asks in the order they were sent, a frame or more later, and never one that lacks a name it needs (Fake.Needs, from
//    Fm Skin/tools/fm-names/reference-contexts.txt). Fake.Quiet: it doesn't find the names, as after the Continue of 23 Dec 2026.
//  * ManagerDraw only writes down what it is given to draw.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public static class Time { public static float realtimeSinceStartup; }
    public static class Mathf { public static float Max(float a, float b) => Math.Max(a, b); }
    public struct Color { public float r, g, b, a; }
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } }
    public struct Rect
    {
        public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; }
        public float xMax => x + width; public float yMax => y + height; public static Rect MinMaxRect(float a, float b, float c, float d) => new(a, b, c - a, d - b);
    }
    public enum ScaleMode { ScaleToFit }
}
namespace UnityEngine.UIElements
{
    public enum Visibility { Visible, Hidden } public enum DisplayStyle { Flex, None } public enum Position { Relative, Absolute } public enum PickingMode { Position, Ignore } public enum StyleKeyword { Null, Auto }
    public sealed class Style { public object position, left, right, top, bottom, width, height, visibility, display, marginRight, flexGrow, flexShrink, flexBasis, minWidth, fontSize, color; }
    public sealed class Panel { public VisualElement visualTree; }
    public class VisualElement : Il2CppSystem.Object
    {
        public string name = ""; public readonly Style style = new(); public Rect layout, worldBound; public PickingMode pickingMode; public bool Shown = true; internal VisualElement Up; internal readonly List<VisualElement> Kids = new(); public Panel On;
        public Panel panel { get { for (var e = this; e != null; e = e.Up) if (e.On != null) return e.On; return null; } }
        public bool areAncestorsAndSelfDisplayed { get { for (var e = this; e != null; e = e.Up) if (!e.Shown) return false; return panel != null; } }
        public Tree hierarchy => new(this);
        public void Add(VisualElement e) => hierarchy.Add(e);
        public readonly HashSet<string> Classes = new(); public void RemoveFromClassList(string c) => Classes.Remove(c);
        public void RemoveFromHierarchy() { Up?.Kids.Remove(this); Up = null; }
        public VisualElement Q(string n, string cls) => name == n ? this : Kids.Select(k => k.Q(n, cls)).FirstOrDefault(x => x != null);
        public readonly struct Tree
        {
            private readonly VisualElement _e; public Tree(VisualElement e) { _e = e; }
            public VisualElement parent => _e.Up; public int childCount => _e.Kids.Count; public VisualElement this[int i] => _e.Kids[i];
            public void Add(VisualElement e) => Insert(_e.Kids.Count, e); public void Insert(int i, VisualElement e) { e.RemoveFromHierarchy(); e.Up = _e; _e.Kids.Insert(i, e); }
        }
    }
    public class TextElement : VisualElement { public string text = ""; }
    public class VisualTreeAsset { public VisualElement Instantiate() => new(); }
}
namespace Il2CppSystem
{
    public class Object { private static int _n; public readonly IntPtr Pointer = ++_n; public T TryCast<T>() where T : class => this as T; public T Unbox<T>() => default; }
    namespace Collections { public interface IList { Il2CppSystem.Object this[int i] { get; } int Count { get; } } }
}
namespace SI.Core
{
    public class TypedValue
    {
        public object V; public TypedValue(object v = null) { V = v; }
        public Il2CppSystem.Object Get() => V as Il2CppSystem.Object; public string AsString() => Convert.ToString(V, System.Globalization.CultureInfo.InvariantCulture);
        public static TypedValue Create<T>(T v) => new(v);
    }
}
namespace SI.Bindable
{
    using SI.Core; using UnityEngine.UIElements;
    public class Bindings
    {
        public struct Key { public Dictionary<string, TypedValue> Names; public bool IsValid() => Names != null; }
        public delegate void ValueChangedCallback(Key k, TypedValue v);
        public Key FindContext(ref Key k, ref string name) => !Outlier.Fake.Quiet && k.Names != null && k.Names.TryGetValue(name, out var v) && v != null ? k : default;
        public Key Create(ref string s) => default; public void Set(ref Key k, ref string n, TypedValue v) { }
    }
    public interface IBindingRoot { void Bind(ref Bindings.Key k); void Unbind(bool b); }
    public static class BindingUtils { public static Bindings.Key GetViewKey(VisualElement e) => default; public static (VisualElement Item1, IBindingRoot Item2) GetOrWrapInBindingRoot(VisualElement e) => (e, null); }
    public static class BindableWidgetUtils { public static object GetDynamicReference(TypedValue v) => null; }
    public class SIImage : VisualElement { public UnityEngine.ScaleMode scaleMode; public void ClearImage() { } public void SetImage(string a, object b) { } }
}
namespace FM.Graphics { public static class GraphicsUtils { public enum ResourceType { Nation } } }
namespace FM.UI { public static class DatabaseObjectImageHelpers { public static string ConvertDynamicReferenceToAddressableID(object o, FM.Graphics.GraphicsUtils.ResourceType t, string a, bool b, out int c) { c = 0; return ""; } } }
namespace Outlier
{
    using SI.Bindable; using SI.Core; using UnityEngine; using UnityEngine.UIElements;

    // A record of FM's: what it says at each path. A path whose value is null is answered with nothing; one that isn't there is too.
    internal sealed class FmRec : Il2CppSystem.Object { public readonly Dictionary<string, object> At = new(); public FmRec(params (string, object)[] at) { foreach (var (p, v) in at) At[p] = v; } }
    internal sealed class RowList : Il2CppSystem.Object, Il2CppSystem.Collections.IList { private readonly List<Il2CppSystem.Object> _l; public RowList(IEnumerable<Il2CppSystem.Object> l) { _l = l.ToList(); } public Il2CppSystem.Object this[int i] => _l[i]; public int Count => _l.Count; }

    internal static class Fake
    {
        public static bool Quiet, Dead, NoEleven;     // Quiet: names beside an ask aren't found; Dead: nothing is answered at all; NoEleven: no best eleven is
        public static FmRec You, YourTeam;
        public static int Asked, Slow = 1;  // Slow: frames until an answer
        private static int _frame;
        private static readonly Queue<(int At, Action Do)> Out_ = new();
        public static readonly List<(string Path, bool Named)> Open = new();   // unanswered for want of a name

        // the last part of a path decides, or its first; a name in brackets isn't in FM's list, but was seen to stay away with the others
        private static readonly Dictionary<string, string[]> Needs = new()
        {
            ["JobType"] = new[] { "club" }, ["JobString"] = new[] { "team", "human" }, ["ShortTermPlanListCount"] = new[] { "human", "team" }, ["LongTermPlanListCount"] = new[] { "human", "team" },
            ["AttributesCoaching"] = new[] { "human", "jobtype" }, ["AttributesCoachingMental"] = new[] { "human", "jobtype" }, ["AttributesCoachingKnowledge"] = new[] { "human", "jobtype" }, ["AttributesScouting"] = new[] { "human", "jobtype" }, ["AttributesMedical"] = new[] { "human", "jobtype" },
            ["NumberOfPlayersBought"] = new[] { "human" }, ["NumberOfPlayersSold"] = new[] { "human" }, ["NumberOfPlayersReleased"] = new[] { "human" },
            ["CareerMilestones.MilestoneList"] = new[] { "milestoneid" }, ["HumanRelationshipPeopleCombinedList"] = new[] { "type" }, ["Division.CurrentStage.LeagueTable"] = new[] { "team", "leaguetabletype" },
            ["AllTimeBestXI.AllTimeBestXITeam"] = new[] { "year" }, ["AllTimeBestXI.AllTimeBestXISeasonList"] = new[] { "year" },
        };
        private static readonly HashSet<string> Gender = "TotalTransferFeesIn TotalTransferFeesOut HighestFeeSpent HighestFeeReceived TotalAgentFees HighestNationalityRanking HighestNationRanking HighestContinentRanking HighestWorldRanking NumberOfClubsManaged NumberOfNationsManaged TotalGamesPlayed TotalGamesWon TotalGamesDrawn TotalGamesLost TotalGoalsFor TotalGoalsAgainst ClubTotalLeagueWins TotalCupsWins ClubTotalNoPromotions ClubTotalNoRelegations LongestTimeAtClub ClubManagedLongestPeriod".Split(' ').ToHashSet();

        public static void Ask(TypedValue of, string path, Bindings.Key scope, Action<TypedValue> to)
        {
            Asked++;
            if (Dead) return;
            var rec = of.V as FmRec;
            // a role's own job and name are its own, and need nothing
            var needs = rec != null && rec.At.ContainsKey("(row)") ? null : Needs.TryGetValue(path, out var n) ? n : Gender.Contains(path) ? new[] { "gender" } : null;
            if (needs != null && (Quiet || NoEleven && path.StartsWith("AllTimeBestXI") || needs.Any(x => scope.Names == null || !scope.Names.TryGetValue(x, out var v) || v == null))) { Open.Add((path, true)); return; }
            object value = rec != null && rec.At.TryGetValue(path, out var o) ? o : null;
            if (value is Func<object> f) value = f();
            if (value is Func<TypedValue, object> g) value = g(scope.Names != null && scope.Names.TryGetValue("jobtype", out var job) ? job : null);
            Out_.Enqueue((_frame + Slow, () => to(new TypedValue(value))));
        }
        public static void Frame() { _frame++; while (Out_.Count > 0 && Out_.Peek().At <= _frame) Out_.Dequeue().Do(); }
    }

    internal static class Fm
    {
        public static readonly Bindings B = new(); public static string Span(string s) => s; public static Bindings.Key Child(Bindings.Key k, string s) => default; public static string Text(string s) => s;
        public static TypedValue Person;   // whom the page is of
        public static void Once(string path, Action<TypedValue> to) => Fake.Ask(new(new FmRec(("game.GameCurrentManager", Fake.You), ("game.GameCurrentManager.Club.MainTeam", Fake.YourTeam), ("game.GameStartDate", "1/7/2026"), ("game.CurrentGameDate", "12/10/2033"))), path, default, to);
        public static TypedValue Rewrap(TypedValue v) => v == null ? null : new(v.V); public static TypedValue AsTyped(Il2CppSystem.Object o) => new(o);
        public static double? Num(TypedValue v) => v?.V switch { null => null, double d => d, int i => i, bool b => b ? 1 : 0, _ => double.NaN };
        public static Il2CppSystem.Collections.IList AsList(TypedValue v) => v?.V as Il2CppSystem.Collections.IList; public static int N(Il2CppSystem.Collections.IList l) => l.Count;
        public static TypedValue Context(VisualElement e, string name, out string found, bool through) { found = ""; return Person; }
        public static Bindings.Key Place(Action<string, Exception> threw, params (string Name, TypedValue Value)[] names) { var k = new Bindings.Key { Names = new(StringComparer.OrdinalIgnoreCase) }; foreach (var (n, v) in names) if (v != null) k.Names[n] = v; return k; }
        public static (Bindings.Key, Bindings.ValueChangedCallback) Request(TypedValue of, string path, Action<TypedValue> to, Bindings.Key scope = default) { Fake.Ask(of, path, scope, to); return default; }
        public static void Release(List<(Bindings.Key, Bindings.ValueChangedCallback)> l) => l.Clear();
    }
    internal static class ClubAsk { internal sealed class Place { public Bindings.Key Key; } internal static Place PlaceOf(TypedValue club, TypedValue team, TypedValue year) => new() { Key = Fm.Place(null, ("club", club), ("team", team), ("year", year)) }; }

    internal static class Out { public static readonly List<string> Lines = new(); public static void Line(string s) => Lines.Add($"[{Time.realtimeSinceStartup:0.00}] {s}"); public static void AddPrivate(string[] s) { } }
    internal static class Settings { public static bool On(string s) => true; }
    internal static class Hover { public static string FirstLine(string s) => s.Split('\n')[0]; }
    internal static class League { public static bool BeforeCareer, Ready = true; }
    internal static class MatchMode { public static bool Live; }
    internal static class Calm { public static bool MayRead(string who) => true; public static bool MayRead(string who, float quiet) => true; }
    internal static class Idle { private static long Soon => System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency; public static long ForPage() => Soon; public static bool Take(float now, out long until) { until = Soon; return true; } }
    internal static class Fade { public static void Hold(VisualElement e, Func<bool> until, float cap, float t) { } public static void In(VisualElement e, float t) { } }
    internal static class BlackBox { public static void Made(string s) { } }
    internal static class SaveCheck { public static void Manager(TypedValue v) { } }
    internal static class Slots { public static void Click(VisualElement e, Action a, List<object> keep) { } }
    internal static class ClubView { public static void Sized(VisualElement e, float k) { } public static void Light(List<object> keep, VisualElement e, Color c, Color? rest = null) { } }
    internal static class PlayerIcon { public static VisualTreeAsset LoadTemplate(string s, List<object> keep) => null; }
    internal static class Faces { public static void Add(VisualElement at, float size, Func<string> id, Func<Il2CppSystem.Object> of) { } public static void Crest(VisualElement at, float size, string raw, string name, Func<Il2CppSystem.Object> of) { } public static string Id(string raw, string name) => name; }
    internal static class KeyFindings { internal static Color Hex(uint c, float a = 1) => default; internal static TextElement NameLink(VisualElement at, string raw, string text, float size, Color col, bool bold, uint ink) => new(); }

    internal static class ManagerDraw
    {
        internal const float BoxH = 158, Portrait = 148, Edges = 14, ListW = 476, PadX = 12, PadY = 10, HeadH = 30;
        internal interface IExtras { void Badge(VisualElement at, float size, object tag); TextElement Name(VisualElement at, object tag, string text, float size, Color col, bool bold); void Known(VisualElement at, object tag); uint Attribute(double v); void Flag(VisualElement at); void Click(VisualElement at, Action what, Color? rest = null); void Press(VisualElement at, Action what); void Later(VisualElement at, Action make); }
        internal sealed class HeadFacts { public string Name = "", Role = "", Nation = "", Born = "", Reputation = "", Caps = ""; public object Club; public string League = "", Place = "", Points = "", Diff = "", Played = ""; public bool Career, CanSwitch; public Action Switch; public float ActionsX, ActionsY, ActionsW = 112; }
        public static int Fills; public static HeadFacts Head_; public static ManagerPlan.Facts HeadOf;
        public static readonly Dictionary<VisualElement, List<ManagerPlan.Bit>> On = new();
        internal static VisualElement Panel(VisualElement l, float a, float b, float c) { var p = new VisualElement(); l.Add(p); return p; }
        internal static void Fill(VisualElement at, List<ManagerPlan.Bit> col, bool own, IExtras ex, float w, float h) { Fills++; On[at] = col; }
        public static VisualElement List; public static Action<string> Pick; public static Action Shut; public static List<string> Offered = new();   // the list of roles, while it is open
        internal static VisualElement Choose(VisualElement layer, float left, float top, ManagerPlan.Facts f, IExtras x, Action<string> pick, Action close) { List = new VisualElement(); layer.Add(List); Pick = pick; Shut = close; Offered = ManagerPlan.RoleList(f).SelectMany(c => c).SelectMany(k => k.Roles).Select(r => r.Name).ToList(); return List; }
        internal static void Header(VisualElement layer, (float X, float W)[] x, float top, ManagerPlan.Facts f, HeadFacts h, IExtras ex) { Head_ = h; HeadOf = f; }
    }
}
