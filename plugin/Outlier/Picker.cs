using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Data Hub Team / Player Analytics: an inline visuals picker in the strip above the grid, replacing FM's
// "Choose Visuals" pop-up (Nathan 14 Dec 00:24: "I want that space to be used to replace the 'Choose
// visuals', offering a more intuitive way to select the desired visuals").
// It is FM's own picker, not a copy: FM's pop-up content template (DataHubAnalyticsPopupWidget) is
// instantiated in the strip and bound with the same three parameters FM's button passes it
// (IsTeamVisuals, pinTargetHandlerPlayer, pinTargetHandlerTeam), so every switch is FM's own and pins or
// unpins a visual exactly as the pop-up does. Outlier lays it out: one chip per FM category with
// "shown / available", and a panel under the strip with that category's switches in a wrapping row.
// FM's button is hidden only once the picker has its categories; if anything fails, FM's button stays.
internal static class Picker
{
    private const string Guid = "0f635d6d2047db842988c048b2ac0cff";   // DataHubAnalyticsPopupWidget
    private static VisualTreeAsset _vta;
    private static bool _loadFailed;
    private static readonly List<object> Keep = new();
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 50) Out.Line("picker: " + s); }

    private sealed class P
    {
        public VisualElement Grid, Host, Btn, BtnWrap, Strip, Chips, Panel, Content;
        public IBindingRoot Root;
        public bool Bound, Failed, HidBtn;
        public float BoundAt, Next;
        public List<VisualElement> Groups;
        public List<string> Names = new();
        public int Open = -1;
        public string Sig;
        public Rect Placed;
    }

    private static readonly Dictionary<IntPtr, P> ByGrid = new();

    public static void Run(VisualElement grid, string tab, float now)
    {
        if (_loadFailed || grid == null) return;
        if (!ByGrid.TryGetValue(grid.Pointer, out var p))
        {
            foreach (var k in ByGrid.Where(kv => kv.Value.Grid.panel == null).Select(kv => kv.Key).ToList()) ByGrid.Remove(k);
            p = new P { Grid = grid };
            ByGrid[grid.Pointer] = p;
        }
        if (p.Failed || now < p.Next) return;
        p.Next = now + 0.3f;
        try { Step(p, tab, now); }
        catch (Exception e) { p.Failed = true; Note($"{tab}: {e.GetType().Name}: {e.Message}"); Restore(p); }
    }

    private static void Step(P p, string tab, float now)
    {
        if (p.Btn == null || p.Btn.panel == null)
        {
            if (!FindButton(p)) { if (!p.Failed && now > 0) { p.Failed = true; Note($"{tab}: FM's Choose Visuals button not found; picker not built"); } return; }
        }
        if (p.Strip == null || p.Strip.panel == null)
        {
            if (_vta == null && !Load()) return;
            Build(p);
            Note($"{tab}: picker built in #{p.Host.name}");
        }
        Place(p);
        if (!p.Bound)
        {
            if (p.Content.panel == null) return;
            var team = Fm.Context(p.Btn, "pinTargetHandlerTeam", out var wt);
            var player = Fm.Context(p.Btn, "pinTargetHandlerPlayer", out var wp);
            var isTeam = Fm.Context(p.Btn, "IsTeamVisuals", out _);
            Bindings.Key view = default;
            try { view = BindingUtils.GetViewKey(p.Panel); } catch { }
            Bindings.Key key;
            if (view.IsValid()) key = BindingUtils.CreateUniqueChild(Fm.B, view, Fm.Span("olrvisuals"));
            else { var span = Fm.Span("olrvisuals" + tab); key = Fm.B.Create(ref span); }
            void Set(string n, TypedValue v) { if (v == null) return; var sp = Fm.Span(n); Fm.B.Set(ref key, ref sp, v); }
            Set("IsTeamVisuals", isTeam);
            Set("pinTargetHandlerTeam", team);
            Set("pinTargetHandlerPlayer", player);
            if (p.Root != null) p.Root.Bind(ref key);
            p.Bound = true;
            p.BoundAt = now;
            Note($"{tab}: bound FM's picker (team handler {(team != null ? "from " + wt : "none")}, player handler {(player != null ? "from " + wp : "none")}, IsTeamVisuals {(isTeam != null ? Fm.Describe(isTeam) : "none")})");
            return;
        }
        if (p.Groups == null || p.Groups.Count == 0 || p.Groups.Any(g => g.panel == null))
        {
            p.Groups = new List<VisualElement>();
            foreach (var e in Walk(p.Content, 0, 24)) if (e.TryCast<SICheckBoxGroup>() != null && e.resolvedStyle.display != DisplayStyle.None) p.Groups.Add(e);
            if (p.Groups.Count == 0)
            {
                if (now - p.BoundAt > 5f) { p.Failed = true; Note($"{tab}: FM's picker gave no categories in 5 s; FM's button kept"); Restore(p); }
                return;
            }
            p.Names = p.Groups.Select(GroupName).ToList();
            Note($"{tab}: {p.Groups.Count} categories: " + string.Join(", ", p.Groups.Select((g, i) => $"{p.Names[i]} {Count(g).on}/{Count(g).all}")));
            foreach (var g in p.Groups) Flatten(g);
        }
        if (!p.HidBtn && p.Groups.Count > 0)
        {
            p.HidBtn = true;
            p.BtnWrap.style.display = DisplayStyle.None;
            Note($"{tab}: FM's Choose Visuals button hidden; the strip replaces it");
        }
        Chips(p);
        ShowOpen(p);
    }

    // ---- finding FM's button and loading its content ---------------------------------------------

    private static bool FindButton(P p)
    {
        int up = 0;
        for (var a = p.Grid.hierarchy.parent; a != null && up < 8; a = a.hierarchy.parent, up++)
        {
            for (int i = 0; i < a.hierarchy.childCount; i++)
            {
                var c = a.hierarchy[i];
                if (c == null || IsAncestor(c, p.Grid) || (c.name ?? "").StartsWith("olr-")) continue;
                foreach (var e in Walk(c, 0, 10))
                    if (e.TryCast<SIFloatingPopupWidget>() != null)
                    {
                        p.Host = a; p.Btn = e;
                        // The button's own wrapper (FM's SIVisible on CanCustomiseAnalyticsVisuals): hidden as a whole.
                        p.BtnWrap = e.hierarchy.parent ?? e;
                        return true;
                    }
            }
        }
        return false;
    }

    private static bool Load()
    {
        System.Reflection.MethodInfo load = null;
        foreach (var m in typeof(SI.Core.VisualTreeAssetExtensions).GetMethods())
        {
            if (m.Name != "LoadVisualTreeAsset") continue;
            var ps = m.GetParameters();
            if (ps.Length == 2 && ps[0].ParameterType == typeof(string)) { load = m; break; }
        }
        if (load == null) { _loadFailed = true; Note("no LoadVisualTreeAsset(string, out handle)"); return false; }
        var args = new object[] { Guid, null };
        _vta = load.Invoke(null, args) as VisualTreeAsset;
        Keep.Add(args[1]);
        if (_vta == null) { _loadFailed = true; Note("FM's visuals picker template did not load"); return false; }
        Note("FM's visuals picker template loaded");
        return true;
    }

    // ---- building ----------------------------------------------------------------------------------

    private static void Build(P p)
    {
        p.Strip?.RemoveFromHierarchy();
        p.Panel?.RemoveFromHierarchy();
        var strip = new VisualElement { name = "olr-visuals" };
        var s = strip.style;
        s.position = Position.Absolute;
        s.flexDirection = FlexDirection.Row;
        s.alignItems = Align.Center;
        p.Host.hierarchy.Add(strip);
        Tip.Font(p.Grid, strip);
        var cap = KeyFindings.Lbl(strip, "VISUALS", 11, KeyFindings.Muted, true);
        cap.style.letterSpacing = 1.2f;
        cap.style.marginRight = 10;
        p.Chips = new VisualElement();
        p.Chips.style.flexDirection = FlexDirection.Row;
        p.Chips.style.alignItems = Align.Center;
        p.Chips.style.flexGrow = 1;
        p.Chips.pickingMode = PickingMode.Ignore;
        strip.Add(p.Chips);
        var hint = KeyFindings.Lbl(strip, "Pick a category, then switch visuals on or off", 11.5f, KeyFindings.Muted);
        hint.style.marginLeft = 12;
        p.Strip = strip;

        // The panel: FM's picker content, laid out by Outlier. Kept on the panel (bound and alive) but
        // moved off-screen while closed, so FM's lists keep their rows.
        var panel = new VisualElement { name = "olr-visuals-panel" };
        var ps = panel.style;
        ps.position = Position.Absolute;
        ps.backgroundColor = KeyFindings.Hex(0x141B24, 0.98f);
        KeyFindings.Border(panel, 1, KeyFindings.Hex(0x33404F));
        KeyFindings.Radius(panel, 6);
        ps.paddingLeft = 14; ps.paddingRight = 14; ps.paddingTop = 10; ps.paddingBottom = 12;
        p.Host.hierarchy.Add(panel);
        p.Panel = panel;

        var tree = _vta.Instantiate();
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
        p.Content = wrapped.Item1 ?? tree;
        p.Root = wrapped.Item2;
        panel.Add(p.Content);
        p.Bound = false;
        p.Groups = null;
        p.Open = -1;
        p.Sig = null;
        Close(p);
    }

    private static void Place(P p)
    {
        var hb = p.Host.worldBound;
        var bb = p.Btn.worldBound;
        var gb = p.Grid.worldBound;
        if (float.IsNaN(hb.width) || hb.width < 10) return;
        if (float.IsNaN(bb.width) || bb.width < 1) bb = p.Placed;   // button hidden: keep the last place
        float k = p.Host.layout.width > 1 ? hb.width / p.Host.layout.width : 1f;
        var r = new Rect((gb.xMin - hb.xMin) / k, (bb.yMin - hb.yMin) / k, (hb.xMax - gb.xMin) / k - 12f, Mathf.Max(30f, bb.height / k));
        if (bb.width >= 1) p.Placed = bb;
        p.Strip.style.left = r.x; p.Strip.style.top = r.y; p.Strip.style.width = r.width; p.Strip.style.height = r.height;
        if (p.Open >= 0)
        {
            p.Panel.style.left = r.x; p.Panel.style.top = r.y + r.height + 6f;
            p.Panel.style.width = Mathf.Min(r.width, 1600f);
        }
    }

    private static void Close(P p)
    {
        p.Open = -1;
        p.Panel.style.left = -30000; p.Panel.style.top = 0; p.Panel.style.width = 1200;
        p.Panel.style.opacity = 0f;
        p.Panel.pickingMode = PickingMode.Ignore;
    }

    private static void ShowOpen(P p)
    {
        if (p.Open < 0 || p.Groups == null) return;
        for (int i = 0; i < p.Groups.Count; i++)
        {
            var want = i == p.Open ? DisplayStyle.Flex : DisplayStyle.None;
            if (p.Groups[i].style.display.value != want || p.Groups[i].style.display.keyword == StyleKeyword.Undefined && want == DisplayStyle.None) p.Groups[i].style.display = want;
        }
        p.Panel.style.opacity = 1f;
    }

    // One chip per category: "Attacking  4/6". The open one is highlighted; click again to close.
    private static void Chips(P p)
    {
        var counts = p.Groups.Select(Count).ToList();
        string sig = p.Open + "|" + string.Join(",", counts.Select(c => c.on + "/" + c.all));
        if (sig == p.Sig) return;
        p.Sig = sig;
        p.Chips.Clear();
        for (int i = 0; i < p.Groups.Count; i++)
        {
            int gi = i;
            var b = KeyFindings.ChipButton(p.Chips, $"{p.Names[i]}   {counts[i].on}/{counts[i].all}", p.Open == i, () =>
            {
                if (p.Open == gi) Close(p);
                else { p.Open = gi; Place(p); }
                p.Sig = null;
                p.Next = 0;
            }, Keep);
            b.style.height = 26; b.style.fontSize = 12.5f; b.style.paddingLeft = 12; b.style.paddingRight = 12; b.style.marginLeft = 6;
            b.AddToClassList("HasSIClickable");
        }
    }

    // FM's group as Outlier lays it out: header row (FM's own category switch + name), its switches in a
    // wrapping row of fixed-width cells, list always open.
    private static void Flatten(VisualElement g)
    {
        g.style.flexDirection = FlexDirection.Column;
        foreach (var e in Walk(g, 0, 6))
        {
            if (e.Pointer == g.Pointer) continue;
            var cnt = 0;
            for (int i = 0; i < e.hierarchy.childCount; i++) if (e.hierarchy[i]?.TryCast<SICheckBox>() != null || Walk(e.hierarchy[i], 0, 3).Any(x => x.TryCast<SICheckBox>() != null)) cnt++;
            if (cnt >= 2)
            {
                // The list of switches.
                e.style.display = DisplayStyle.Flex;
                e.style.flexDirection = FlexDirection.Row;
                e.style.flexWrap = Wrap.Wrap;
                e.style.marginTop = 8;
                for (int i = 0; i < e.hierarchy.childCount; i++)
                {
                    var c = e.hierarchy[i];
                    if (c == null) continue;
                    c.style.width = 300; c.style.flexShrink = 0; c.style.marginRight = 10; c.style.marginBottom = 4;
                    c.style.paddingLeft = 8; c.style.paddingRight = 8; c.style.paddingTop = 3; c.style.paddingBottom = 3;
                    c.style.backgroundColor = KeyFindings.Hex(0x1A222D);
                    KeyFindings.Radius(c, 4);
                }
                break;
            }
        }
    }

    private static (int on, int all) Count(VisualElement g)
    {
        int on = 0, all = 0;
        foreach (var e in Walk(g, 0, 14))
        {
            var cb = e.TryCast<SICheckBox>();
            if (cb == null) continue;
            all++;
            try { if (cb.value) on++; } catch { }
        }
        return (on, all);
    }

    private static string GroupName(VisualElement g)
    {
        foreach (var e in Walk(g, 0, 8))
        {
            var t = e.TryCast<TextElement>();
            if (t == null || e.TryCast<SICheckBox>() != null) continue;
            var s = Fm.Text(t.text ?? "").Trim();
            if (s.Length > 1) return s;
        }
        return "Visuals";
    }

    private static void Restore(P p)
    {
        try { p.Strip?.RemoveFromHierarchy(); p.Panel?.RemoveFromHierarchy(); } catch { }
        try { if (p.BtnWrap != null) p.BtnWrap.style.display = StyleKeyword.Null; } catch { }
    }

    private static bool IsAncestor(VisualElement a, VisualElement of)
    {
        for (var e = of; e != null; e = e.hierarchy.parent) if (e.Pointer == a.Pointer) return true;
        return false;
    }

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth, int max)
    {
        if (e == null || depth > max) yield break;
        yield return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1, max)) yield return c;
    }
}
