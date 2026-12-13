using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Team / Player Analytics by category (Nathan 13 Dec 22:49: "Change how choosing visuals work and use this
// space. I want different sections for each category.").
//
// FM puts every chosen visual in one mixed grid; its "Choose Visuals" checklist groups them (General,
// Defensive, Creating, Scoring, Possession, Goal Keeping). The groups come from FM's own data
// (team.VisualisationDropDownData: rows with ObservationsListCategory and ObservationsList, each item's
// name = ObservationData.GraphType, the same name the tile's title shows). A bar of section chips goes in
// the empty strip left of "Choose Visuals": "All" and one chip per category with how many of its visuals
// are on. Picking a section shows only that section's tiles (FM's grid reflows them; nothing is removed,
// FM's own checklist still decides which visuals exist). The choice is kept per tab for the session.
// If FM's groups can't be read, or most tiles don't match a group, no bar is shown (logged).
internal static class Sections
{
    private sealed class State
    {
        public VisualElement Grid, Bar, Host;
        public string Tab = "";
        public readonly List<string> Order = new();
        public readonly Dictionary<string, string> CatOf = new();   // normalised title -> category
        public int Asked, Got;
        public bool Read, Failed, Logged;
        public string Sig;
        public float AskedAt;
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    }

    private static readonly Dictionary<IntPtr, State> States = new();
    private static readonly Dictionary<string, string> Chosen = new();   // tab -> category ("" = all)
    private static readonly List<object> Keep = new();
    private static float _next;
    private static int _notes;
    private const string All = "";

    public static void Tick(float now)
    {
        if (now < _next) return;
        _next = now + 0.3f;
        var sw = Expand.DataHubSwitch;
        if (sw == null || sw.panel == null) { if (States.Count > 0) Drop(); return; }
        for (int i = 0; i < sw.hierarchy.childCount; i++)
        {
            var g = sw.hierarchy[i];
            if (g == null || g.resolvedStyle.display == DisplayStyle.None) continue;
            string tab = g.name.EndsWith("TeamAnalysis") ? "team" : g.name.EndsWith("PlayerAnalytics") ? "player" : null;
            if (tab == null) continue;
            var gs = FindGrid(g);
            if (gs == null) continue;
            if (!States.TryGetValue(gs.Pointer, out var st)) { st = new State { Grid = gs, Tab = tab }; States[gs.Pointer] = st; }
            try { Run(st, now); }
            catch (Exception e) { st.Failed = true; if (_notes++ < 10) Out.Line("sections: " + e.Message); }
        }
    }

    private static void Drop()
    {
        foreach (var st in States.Values) { try { st.Bar?.RemoveFromHierarchy(); Fm.Release(st.Handles); } catch { } }
        States.Clear();
    }

    private static VisualElement FindGrid(VisualElement root)
    {
        foreach (var e in Walk(root, 0, 14)) if (e.TryCast<GridSelector>() != null) return e;
        return null;
    }

    private static void Run(State st, float now)
    {
        if (st.Failed) return;
        if (!st.Read)
        {
            if (st.Asked == 0) Ask(st, now);
            else if (st.Got >= st.Asked || now - st.AskedAt > 4f)
            {
                st.Read = true;
                Fm.Release(st.Handles);
                if (_notes++ < 10) Out.Line($"sections: {st.Tab} analytics groups: " + string.Join(", ", st.Order.Select(c => $"{c} ({st.CatOf.Count(kv => kv.Value == c)})")));
                if (st.Order.Count == 0) { st.Failed = true; return; }
            }
            else return;
        }
        var items = Items(st.Grid);
        if (items.Count == 0) return;
        // Which section each tile is in, by its title.
        var cats = new List<string>();
        int matched = 0;
        foreach (var (item, title) in items)
        {
            string c = st.CatOf.TryGetValue(Norm(title), out var cc) ? cc : null;
            if (c != null) matched++;
            cats.Add(c);
        }
        if (matched * 2 < items.Count)
        {
            if (!st.Logged) { st.Logged = true; if (_notes++ < 10) Out.Line($"sections: {st.Tab}: only {matched} of {items.Count} tiles match FM's groups ({string.Join(" | ", items.Take(4).Select(x => x.Title))}); no section bar"); }
            ShowAll(items);
            st.Bar?.RemoveFromHierarchy();
            return;
        }
        if (!Chosen.TryGetValue(st.Tab, out var pick))
        {
            pick = st.Order.FirstOrDefault(c => cats.Contains(c)) ?? All;
            Chosen[st.Tab] = pick;
        }
        if (pick != All && !cats.Contains(pick)) { pick = All; Chosen[st.Tab] = All; }

        // The bar (rebuilt only when the counts or the choice change).
        var counts = st.Order.Select(c => (c, cats.Count(x => x == c))).Where(x => x.Item2 > 0).ToList();
        string sig = pick + "|" + string.Join(",", counts.Select(x => x.c + x.Item2)) + "|" + items.Count;
        if (st.Bar == null || st.Bar.panel == null || sig != st.Sig)
        {
            st.Sig = sig;
            if (!BuildBar(st, counts, items.Count, pick)) return;
        }
        // Show the chosen section only (every tick: FM may rebuild its tiles).
        for (int i = 0; i < items.Count; i++)
        {
            bool show = pick == All || cats[i] == pick || cats[i] == null;
            var el = items[i].Item;
            if (show) { if (el.style.display.keyword != StyleKeyword.Null) el.style.display = new StyleEnum<DisplayStyle>(StyleKeyword.Null); }
            else if (el.style.display.value != DisplayStyle.None || el.style.display.keyword != StyleKeyword.Undefined) el.style.display = DisplayStyle.None;
        }
    }

    private static void ShowAll(List<(VisualElement Item, string Title)> items)
    {
        foreach (var (el, _) in items) if (el.style.display.keyword != StyleKeyword.Null) el.style.display = new StyleEnum<DisplayStyle>(StyleKeyword.Null);
    }

    private static void Ask(State st, float now)
    {
        st.AskedAt = now;
        var team = Fm.Context(st.Grid, "team", out var where);
        if (team == null) { st.Failed = true; if (_notes++ < 10) Out.Line("sections: no team above the analytics grid"); return; }
        st.Asked++;
        st.Handles.Add(Fm.Request(team, "VisualisationDropDownData", v =>
        {
            st.Got++;
            var rows = Fm.AsList(v);
            int n = Fm.N(rows);
            for (int i = 0; i < n; i++)
            {
                var row = Fm.AsTyped(rows[i]);
                string cat = null;
                var titles = new List<string>();
                int pending = 2;
                void Done()
                {
                    if (--pending > 0 || string.IsNullOrEmpty(cat)) return;
                    if (!st.Order.Contains(cat)) st.Order.Add(cat);
                    foreach (var t in titles) st.CatOf[Norm(t)] = cat;
                }
                st.Asked += 2;
                st.Handles.Add(Fm.Request(row, "ObservationsListCategory", x => { st.Got++; cat = Fm.Text(x?.AsString() ?? ""); Done(); }));
                st.Handles.Add(Fm.Request(row, "ObservationsList", x =>
                {
                    st.Got++;
                    var list = Fm.AsList(x);
                    int m = Fm.N(list);
                    int left = m;
                    if (m == 0) { Done(); return; }
                    for (int j = 0; j < m; j++)
                    {
                        st.Asked++;
                        st.Handles.Add(Fm.Request(Fm.AsTyped(list[j]), "ObservationData.GraphType", y =>
                        {
                            st.Got++;
                            var t = Fm.Text(y?.AsString() ?? "");
                            if (t != "") titles.Add(t);
                            if (--left == 0) Done();
                        }));
                    }
                }));
            }
        }));
    }

    // The tiles in FM's grid: each item that holds a tile title, with that title.
    private static List<(VisualElement Item, string Title)> Items(VisualElement gs)
    {
        var list = new List<(VisualElement, string)>();
        // The item container: the element under the grid with the most children.
        VisualElement box = gs; int most = gs.hierarchy.childCount;
        foreach (var e in Walk(gs, 0, 3)) if (e.hierarchy.childCount > most) { most = e.hierarchy.childCount; box = e; }
        for (int i = 0; i < box.hierarchy.childCount; i++)
        {
            var item = box.hierarchy[i];
            if (item == null) continue;
            string title = null;
            foreach (var e in Walk(item, 0, 16))
            {
                if (e.name != "title-text") continue;
                var te = e.TryCast<TextElement>();
                if (te != null) { title = Fm.Text(te.text ?? ""); break; }
            }
            if (!string.IsNullOrEmpty(title)) list.Add((item, title));
        }
        return list;
    }

    private static bool BuildBar(State st, List<(string Cat, int N)> counts, int total, string pick)
    {
        // Where: the strip with FM's "Choose Visuals" button above the grid, to the button's left.
        VisualElement host = null, row = null;
        int up = 0;
        for (var a = st.Grid.hierarchy.parent; a != null && up < 8 && host == null; a = a.hierarchy.parent, up++)
        {
            for (int i = 0; i < a.hierarchy.childCount; i++)
            {
                var c = a.hierarchy[i];
                if (c == null || IsAncestor(c, st.Grid)) continue;
                foreach (var e in Walk(c, 0, 8))
                    if (e.TryCast<SIFloatingPopupWidget>() != null) { host = a; row = c; break; }
                if (host != null) break;
            }
        }
        if (host == null || row == null) { if (_notes++ < 10) Out.Line("sections: no Choose Visuals strip found"); st.Failed = true; return false; }
        st.Host = host;
        st.Bar?.RemoveFromHierarchy();
        var bar = new VisualElement { name = "olr-sections" };
        st.Bar = bar;
        var rl = row.layout;
        var s = bar.style;
        s.position = Position.Absolute;
        s.left = 0;
        s.top = float.IsNaN(rl.y) ? 0 : rl.y;
        s.height = float.IsNaN(rl.height) || rl.height < 24 ? 34 : rl.height;
        s.right = 260;
        s.flexDirection = FlexDirection.Row;
        s.alignItems = Align.Center;
        s.flexWrap = Wrap.NoWrap;
        host.hierarchy.Add(bar);
        Tip.Font(st.Grid, bar);

        var cap = KeyFindings.Lbl(bar, "SECTIONS", 11, KeyFindings.Muted, true);
        cap.style.letterSpacing = 1.2f;
        cap.style.marginRight = 10;
        Chip(bar, st, $"All  {total}", All, pick == All);
        foreach (var (cat, n) in counts) Chip(bar, st, $"{cat}  {n}", cat, pick == cat);
        if (_notes++ < 10) Out.Line($"sections: {st.Tab} bar in #{host.name}: " + string.Join(", ", counts.Select(x => $"{x.Cat} {x.N}")) + $"; showing {(pick == All ? "all" : pick)}");
        return true;
    }

    private static void Chip(VisualElement bar, State st, string text, string cat, bool on)
    {
        var b = KeyFindings.ChipButton(bar, text, on, () =>
        {
            Chosen[st.Tab] = cat;
            st.Sig = null;
            _next = 0;
            Fade.In(st.Grid, 0.16f, 0.3f);
        }, Keep);
        b.style.height = 26;
        b.style.fontSize = 12.5f;
        b.style.paddingLeft = 12; b.style.paddingRight = 12;
        b.style.marginLeft = 6;
        b.style.flexShrink = 0;
    }

    private static string Norm(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s ?? "") if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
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
