// What Rail.cs uses of Unity, FM and the rest of the plugin beyond ../marks-bench/Stand.cs: only what it calls, and only as far as the checks need it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace HarmonyLib
{
    public class Harmony { public void Patch(MethodInfo m, HarmonyMethod postfix = null) { } }
    public class HarmonyMethod { public HarmonyMethod(Type t, string n) { } }
    public static class AccessTools { public static MethodInfo Method(Type t, string n) => t.GetMethod(n); }
}
namespace UnityEngine.UIElements
{
    public enum Visibility { Visible, Hidden }
    public struct StyleLength { public object V; public StyleLength(float f) { V = f; } public StyleLength(StyleKeyword k) { V = k; } }
    public partial struct SV
    {
        public static implicit operator SV(StyleLength l) => new() { V = l.V }; public static implicit operator SV(Visibility e) => new() { V = e };
        public static bool operator ==(SV a, DisplayStyle b) => a.V is DisplayStyle d ? d == b : b == DisplayStyle.Flex; public static bool operator !=(SV a, DisplayStyle b) => !(a == b);
        public static bool operator ==(SV a, Visibility b) => a.V is Visibility d ? d == b : b == Visibility.Visible; public static bool operator !=(SV a, Visibility b) => !(a == b);
        public override bool Equals(object o) => o is SV s && Equals(V, s.V); public override int GetHashCode() => V?.GetHashCode() ?? 0;
    }
    public partial class IStyle
    {
        public SV visibility { get => G(); set => S(value); }
        public SV borderTopLeftRadius { set => S(value); } public SV borderTopRightRadius { set => S(value); } public SV borderBottomLeftRadius { set => S(value); } public SV borderBottomRightRadius { set => S(value); }
    }
    public class ClickEvent : EventBase { }
    public partial class VisualElement
    {
        public void EnableInClassList(string c, bool on) { if (on) Classes.Add(c); else Classes.Remove(c); }
        public Vector2 LocalToWorld(Vector2 p) => new(p.x + Box.x, p.y + Box.y);
        public Found Query(string n, string c) => new() { All = All().Where(e => (n == null || e.name == n) && (c == null || e.Classes.Contains(c))).ToList() };
        public class Found { public List<VisualElement> All; public void ForEach(Il2CppSystem.Action<VisualElement> a) { foreach (var e in All) a.A(e); } }
    }
}
namespace Il2CppSystem { public class Action<T> { public System.Action<T> A; public static implicit operator Action<T>(System.Action<T> a) => new() { A = a }; } }
namespace SI.Core { public static class GameSubsystems { public static T Get<T>() where T : new() => new(); } }
namespace FM.UI
{
    using UnityEngine.UIElements;
    public enum HumanJobState { None, National, Club }
    public class PrimaryNavigationOverrideStore { public bool TryGetOverride() => false; }
    public class PanelHistoryNode { public string Label; }
    public class PanelHistoryManager
    {
        public struct Node { public string Label; } public class Nodes { public readonly List<Node> L = new(); public int Count => L.Count; public Node this[int i] => L[i]; } public Nodes m_history = new();
        public void OnHistoryIndexChanged(int i) { } public string ComposeRowLabel(ref Node n) => n.Label; public void ReturnToPanel(int i) { }
    }
    public class SIButton : VisualElement { public void Submit() { } }
    public class SIDropdown : VisualElement { public object LeftClickEvents; }
    public class UIEventQueue { public void QueueEvents(object e) { } }
}
namespace Outlier
{
    using UnityEngine; using UnityEngine.UIElements;
    internal static class BarTabs { public static bool On => false; public static void Frame() { } public static void Fit() { } public static void NewBar() { } }
    internal static class TabLists { public static bool Stale => false; public static void Look(FM.UI.GameWorldTabsAndBookmarksModule m, float now) { } }
    internal static class Menus { public static void Turned() { } public static int Mail = 3; public static string Beside(MenuFacts.Fact f) => f == MenuFacts.Fact.Unread ? Mail == 0 ? "" : Mail.ToString() : "some " + f; }
    internal static class Mail { public static void Turned() { } }
    internal static class RecruitPages { public static void Moved() { } }
    internal static class RailRead { static readonly RailFacts F = new(); public static RailFacts Now() => F; public static void Moved() { } public static void Tick(float now) { } }
    internal static class Tip
    {
        internal sealed class Info { public RailCard Card; public Vector2 Beside; }
        public static void Hot(VisualElement e, Color a, Color b, Color c, Color d) { } public static void Font(VisualElement a, VisualElement b) { }
        public static void Gone(VisualElement e) { } public static void Again() { } public static void Add(VisualElement e, VisualElement s, Func<Vector2, Rect, Info> hit, bool kept = false) { }
    }
}
