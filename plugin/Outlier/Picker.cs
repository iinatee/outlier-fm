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
        public VisualElement Grid, Host, Btn, BtnWrap, Strip, Chips, Panel, Content, Stash, List;
        public Label Title;
        public IBindingRoot Root;
        public bool Bound, Failed, HidBtn, EmptyNoted, OnScreen;
        public int Hides;
        public float RowEnd;
        public float BoundAt, Next, WaitFrom;
        public List<VisualElement> Groups;
        public List<string> Names = new();
        public int Open = -1;
        public string Sig, ListSig;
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
        Consts();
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
            // Team Analytics passes these through a BindingRemapper (pinTargetHandlerTeam -> "team",
            // pinTargetHandlerPlayer -> const.NullRef), which holds no key of its own: read "team" there.
            bool teamTab = tab == "team";
            var team = Fm.Context(p.Btn, "pinTargetHandlerTeam", out var wt);
            if (team == null) { team = Fm.Context(p.Btn, "team", out wt); if (team != null) wt += " as 'team'"; }
            var player = teamTab ? null : Fm.Context(p.Btn, "pinTargetHandlerPlayer", out var wp0);
            string wp = teamTab ? "" : "button";
            if (!teamTab && player == null) { player = Fm.Context(p.Btn, "player", out wp); }
            var isTeam = Fm.Context(p.Btn, "IsTeamVisuals", out _) ?? (teamTab ? _true : _false);
            if (teamTab && team == null || !teamTab && player == null)
            {
                // Wait: FM binds the block a frame or two later. Give up after 5 s and leave FM's button.
                if (p.WaitFrom <= 0) p.WaitFrom = now;
                if (now - p.WaitFrom > 5f) { p.Failed = true; Note($"{tab}: no {(teamTab ? "team" : "player")} handler found near FM's button in 5 s; FM's button kept"); Restore(p); }
                return;
            }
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
        }
        if (p.OnScreen) foreach (var e in Walk(p.Stash, 0, 40)) if (e.pickingMode != PickingMode.Ignore) e.pickingMode = PickingMode.Ignore;
        var counts = p.Groups.Select(Count).ToList();
        if (counts.All(c => c.all == 0))
        {
            // FM's switches haven't appeared: keep FM's button and the old chips off until they do.
            // (0.7.30's "in place, invisible" second try is gone: the dumps showed FM had built every
            // switch off-screen already; the names were missed, not the switches. See RowName.)
            if (now - p.BoundAt > 4f && !p.EmptyNoted)
            {
                p.EmptyNoted = true;
                // 0.7.63: no automatic stash dump (55 ms in one frame in B59; both are in workflow/dumps already)
                Note($"{tab}: categories found but no switches in them after 4 s; FM's button kept.");
            }
            p.Strip.style.display = DisplayStyle.None;
            return;
        }
        p.Strip.style.display = DisplayStyle.Flex;
        bool hidden = false;
        try { hidden = p.Btn.resolvedStyle.visibility == Visibility.Hidden; } catch { }
        if (!hidden)
        {
            p.Btn.style.visibility = Visibility.Hidden;
            var before = p.Btn.worldBound;
            if (p.Hides++ < 3) Note($"{tab}: FM's Choose Visuals button made invisible ({p.Btn.GetType().Name} {before.width:0}x{before.height:0} at {before.x:0},{before.y:0}){(p.Hides > 1 ? ", again: FM had shown it" : "")}; the strip replaces it");
        }
        Chips(p);
        ShowOpen(p);
    }

    // const.True / const.False as FM values, for IsTeamVisuals when the block doesn't pass it.
    private static TypedValue _true, _false;
    private static bool _askedConsts;
    private static void Consts()
    {
        if (_askedConsts) return;
        _askedConsts = true;
        Fm.Once("const.True", v => _true = v);
        Fm.Once("const.False", v => _false = v);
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
                        p.BtnWrap = e;
                        // 0.7.30: no longer hidden by display (FM's SIVisible put it back; on Team the wrapper was the
                        // whole 2198 px row). The button itself is made invisible every step instead (Hide).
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
        p.Stash?.RemoveFromHierarchy();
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
        p.Strip = strip;

        // FM's picker content lives off-screen (bound and alive, so its switches stay FM's own); Outlier's
        // dropdown shows the open category's visuals and flips FM's switches with FM's SimulateCheckboxClick.
        var stash = new VisualElement { name = "olr-visuals-fm" };
        stash.style.position = Position.Absolute;
        stash.style.left = -30000; stash.style.top = 0; stash.style.width = 1200; stash.style.height = 2400;   // 0.7.30: a 0-high stash gave FM's lists no room, so no switches (0/0)
        stash.pickingMode = PickingMode.Ignore;
        p.Host.hierarchy.Add(stash);
        p.Stash = stash;
        var tree = _vta.Instantiate();
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
        p.Content = wrapped.Item1 ?? tree;
        p.Root = wrapped.Item2;
        stash.Add(p.Content);

        var panel = new VisualElement { name = "olr-visuals-panel" };
        var ps = panel.style;
        ps.position = Position.Absolute;
        ps.backgroundColor = KeyFindings.Hex(0x121922);          // opaque
        KeyFindings.Border(panel, 1, KeyFindings.Hex(0x3E4C5E));
        KeyFindings.Radius(panel, 6);
        ps.paddingLeft = 16; ps.paddingRight = 16; ps.paddingTop = 12; ps.paddingBottom = 14;
        p.Host.hierarchy.Add(panel);
        Tip.Font(p.Grid, panel);
        p.Panel = panel;
        var head = new VisualElement();
        head.style.flexDirection = FlexDirection.Row; head.style.alignItems = Align.Center; head.style.marginBottom = 10;
        panel.Add(head);
        p.Title = KeyFindings.Lbl(head, "", 12.5f, KeyFindings.Text, true);
        p.Title.style.flexGrow = 1;
        var done = KeyFindings.ChipButton(head, "Done", false, () => { Close(p); p.Sig = null; p.Next = 0; }, Keep);
        done.style.height = 24; done.style.paddingLeft = 14; done.style.paddingRight = 14;
        done.AddToClassList("HasSIClickable");
        p.List = new VisualElement();
        p.List.style.flexDirection = FlexDirection.Row; p.List.style.flexWrap = Wrap.Wrap;
        panel.Add(p.List);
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
        // 0.7.30 (A1214-D01/D05): FM's own controls in the same row (Player Analytics' All / Goalkeepers /
        // Defenders / Midfielders / Attackers filter) keep their place; the strip starts 16 px after them.
        float start = Mathf.Max(gb.xMin, RowEnd(p, bb, gb) + 16f * k);
        var r = new Rect((start - hb.xMin) / k, (bb.yMin - hb.yMin) / k, (hb.xMax - start) / k - 12f, Mathf.Max(30f, bb.height / k));
        if (bb.width >= 1) p.Placed = bb;
        p.Strip.style.left = r.x; p.Strip.style.top = r.y; p.Strip.style.width = r.width; p.Strip.style.height = r.height;
        if (p.Open >= 0)
        {
            p.Panel.style.left = r.x; p.Panel.style.top = r.y + r.height + 6f;
            p.Panel.style.width = Mathf.Min(r.width, 1580f);
        }
    }

    // The right edge of FM's visible controls in the button's row, left of the button (not the grid, not
    // ours, not the button). -inf when there are none (Team Analytics).
    private static float RowEnd(P p, Rect bb, Rect gb)
    {
        float end = float.NegativeInfinity;
        var stack = new Stack<VisualElement>();
        stack.Push(p.Host);
        int n = 0;
        while (stack.Count > 0 && n++ < 4000)
        {
            var e = stack.Pop();
            if (e == null) continue;
            if (e.Pointer == p.Grid.Pointer || e.Pointer == p.Btn.Pointer || (e.name ?? "").StartsWith("olr-")) continue;
            DisplayStyle d; Visibility v;
            try { d = e.resolvedStyle.display; v = e.resolvedStyle.visibility; } catch { continue; }
            if (d == DisplayStyle.None) continue;
            var w = e.worldBound;
            if (float.IsNaN(w.width)) continue;
            bool leaf = e.hierarchy.childCount == 0 || e.TryCast<TextElement>() != null;
            if (leaf && v != Visibility.Hidden && w.width > 2 && w.height > 6 && w.height < bb.height * 1.8f
                && w.yMax > bb.yMin + 2 && w.yMin < bb.yMax - 2 && w.xMax < bb.xMin - 4 && w.xMin >= gb.xMin - 40)
            {
                if (w.xMax > end) end = w.xMax;
                continue;
            }
            // Only descend into elements that reach the row band.
            if (w.yMax < bb.yMin - 2 || w.yMin > bb.yMax + 2) { if (e.Pointer != p.Host.Pointer) continue; }
            for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push(e.hierarchy[i]);
        }
        if (end > float.NegativeInfinity && p.RowEnd != end)
        {
            p.RowEnd = end;
            Note($"FM's controls in the strip row end at x {end:0}; the strip starts after them");
        }
        return end;
    }

    private static void Close(P p)
    {
        p.Open = -1;
        p.Panel.style.display = DisplayStyle.None;
    }

    private static void ShowOpen(P p)
    {
        if (p.Open < 0 || p.Groups == null || p.Open >= p.Groups.Count) return;
        p.Panel.style.display = DisplayStyle.Flex;
        var boxes = Boxes(p.Groups[p.Open]);
        string sig = p.Open + ":" + string.Join(",", boxes.Select(b => Val(b.cb) ? "1" : "0"));
        if (p.ListSig == sig) return;
        p.ListSig = sig;
        p.List.Clear();
        int on = boxes.Count(b => Val(b.cb));
        p.Title.text = $"{p.Names[p.Open].ToUpperInvariant()}  \u00b7  {on} of {boxes.Count} shown";
        foreach (var (cb, name) in boxes)
        {
            var box = cb;
            bool v = Val(cb);
            var t = KeyFindings.ChipButton(p.List, (v ? "\u25A0  " : "\u25A1  ") + name, v, () =>
            {
                bool was = Val(box);
                try { box.SimulateCheckboxClick(); }
                catch (Exception e) { Note("toggle failed: " + e.Message); }
                // The switch sits in FM's collapsed (display: none) list. If FM's click didn't flip it,
                // set the value: Toggle.value raises the ChangeEvent that FM's binding listens to.
                if (Val(box) == was)
                {
                    try { box.value = !was; } catch (Exception e) { Note("toggle by value failed: " + e.Message); }
                    if (_toggles < 6) Note($"'{name}': SimulateCheckboxClick did not flip it; set value directly");
                }
                if (_toggles++ < 6) Note($"toggled '{name}': now {(Val(box) ? "on" : "off")}");
                p.ListSig = null; p.Sig = null; p.Next = 0;
            }, Keep);
            t.style.width = 300; t.style.height = 30; t.style.marginLeft = 0; t.style.marginRight = 8; t.style.marginBottom = 8;
            t.style.unityTextAlign = TextAnchor.MiddleLeft; t.style.paddingLeft = 12; t.style.fontSize = 12.5f;
            t.AddToClassList("HasSIClickable");
        }
    }
    private static int _toggles;

    private static bool Val(SICheckBox cb) { try { return cb.value; } catch { return false; } }

    // FM's visual switches in one category, with their names.
    private static List<(SICheckBox cb, string name)> Boxes(VisualElement g)
    {
        var list = new List<(SICheckBox, string)>();
        foreach (var e in Walk(g, 0, 14))
        {
            var cb = e.TryCast<SICheckBox>();
            if (cb == null) continue;
            string name = null;
            try { name = Fm.Text(cb.label ?? "").Trim(); } catch { }
            // A1214-D01 root cause (Reviewer, picker-stash dumps 01:29): FM's SICheckBox is label-less
            // (.unity-base-field--no-label) and has no text inside it. Its name is the SIText that is its
            // SIBLING in the row: BindingExpect .row-direction-normal > [SICheckBox, SIText "Goal Output"].
            // Searching only the checkbox's own subtree found no name, so every switch was skipped (0/0).
            if (string.IsNullOrEmpty(name)) name = RowName(cb, g);
            // No name test against the category: its header toggle is a .sicheckboxgroupparent VisualElement,
            // not an SICheckBox, and Team's "Scoring" and "Possession" categories each hold a visual of the
            // same name that the old `name == gname` test dropped.
            if (string.IsNullOrEmpty(name)) continue;
            list.Add((cb, name));
        }
        return list;
    }

    // The switch's name: first non-empty text in its own row (the checkbox's parent, then at most two more
    // levels up), never climbing to the category group itself and never reading inside another SICheckBox.
    private static string RowName(SICheckBox cb, VisualElement g)
    {
        var a = cb.hierarchy.parent;
        for (int up = 0; a != null && up < 3 && a.Pointer != g.Pointer; up++, a = a.hierarchy.parent)
        {
            int boxes = 0;
            foreach (var x in Walk(a, 0, 6)) if (x.TryCast<SICheckBox>() != null) boxes++;
            if (boxes > 1) break;                 // climbed past this switch's row into the list: stop
            foreach (var x in Walk(a, 0, 6))
            {
                var te = x.TryCast<TextElement>();
                if (te == null || string.IsNullOrWhiteSpace(te.text)) continue;
                var s = Fm.Text(te.text).Trim();
                if (s.Length > 0) return s;
            }
        }
        return null;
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
        var bx = Boxes(g);
        return (bx.Count(b => Val(b.cb)), bx.Count);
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
        try { p.Strip?.RemoveFromHierarchy(); p.Panel?.RemoveFromHierarchy(); p.Stash?.RemoveFromHierarchy(); } catch { }
        try { if (p.Btn != null) p.Btn.style.visibility = StyleKeyword.Null; } catch { }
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
