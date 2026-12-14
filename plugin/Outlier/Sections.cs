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
        public bool Read, Failed, Logged, Own, Shown;
        public string Sig;
        public VisualElement Pw;
        public Rect Placed;
        public float AskedAt;
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    }

    private static readonly Dictionary<IntPtr, State> States = new();
    private static readonly Dictionary<string, string> Chosen = new();   // tab -> category ("" = all)
    private static readonly List<object> Keep = new();
    private static float _next;
    private static readonly Dictionary<IntPtr, (VisualElement Grid, float At)> GridOf = new();
    private static int _notes;   // 0.7.22: the cap is 60 (0.7.21's ten went on "unnamed page" lines, so nothing after was logged)
    private static bool _unnamedNoted;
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
            VisualElement gs = null;
            if (GridOf.TryGetValue(g.Pointer, out var c) && (c.Grid != null && c.Grid.panel != null || now - c.At < 2f)) gs = c.Grid;
            else { gs = FindGrid(g); GridOf[g.Pointer] = (gs, now); }
            if (gs == null) continue;
            string tab = TabOf(gs, sw);
            if (tab == null) { if (!_unnamedNoted) { _unnamedNoted = true; Out.Line("sections: a grid under an unnamed page (not an analytics tab); skipped"); } continue; }
            if (!States.TryGetValue(gs.Pointer, out var st)) { st = new State { Grid = gs, Tab = tab }; States[gs.Pointer] = st; if (_notes++ < 60) Out.Line($"sections: {tab} analytics grid found"); }
            try { Run(st, now); }
            catch (Exception e) { st.Failed = true; if (_notes++ < 60) Out.Line("sections: " + e.Message); }
        }
    }

    private static string TabOf(VisualElement gs, VisualElement sw)
    {
        for (var a = gs; a != null && a.Pointer != sw.Pointer; a = a.hierarchy.parent)
        {
            var n = a.name ?? "";
            if (n.Contains("PlayerAnalytics")) return "player";
            if (n.Contains("TeamAnalysis") || n.Contains("TeamAnalytics")) return "team";
        }
        return null;
    }

    // FM's Choose Visuals category of a tile (by its title) in an analytics grid, if known.
    internal static string CategoryFor(VisualElement grid, string title)
    {
        if (grid == null || !States.TryGetValue(grid.Pointer, out var st)) return null;
        if (st.Own) return KwCat(title);
        return st.CatOf.TryGetValue(Norm(title), out var c) ? c : null;
    }

    internal static IReadOnlyList<string> Categories(VisualElement grid) =>
        grid != null && States.TryGetValue(grid.Pointer, out var st) ? (st.Own ? KwOrder : st.Order) : (IReadOnlyList<string>)Array.Empty<string>();

    private static void Drop()
    {
        foreach (var st in States.Values) { try { st.Bar?.RemoveFromHierarchy(); Fm.Release(st.Handles); } catch { } }
        States.Clear();
    }

    private static VisualElement FindGrid(VisualElement root)
    {
        foreach (var e in Walk(root, 0, 34)) if (e.TryCast<GridSelector>() != null && e.resolvedStyle.display != DisplayStyle.None) return e;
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
                if (_notes++ < 60) Out.Line($"sections: {st.Tab} analytics groups: " + string.Join(", ", st.Order.Select(c => $"{c} ({st.CatOf.Count(kv => kv.Value == c)})")));
                if (st.Order.Count == 0 && _notes++ < 60) Out.Line($"sections: {st.Tab}: FM gave no visual groups; using Outlier's own sections");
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
        // FM's own groups when they cover most tiles; otherwise Outlier's sections by the tile's subject.
        bool own = matched * 2 < items.Count;
        if (own)
        {
            for (int i = 0; i < items.Count; i++) cats[i] = KwCat(items[i].Title);
            if (!st.Logged) { st.Logged = true; if (_notes++ < 60) Out.Line($"sections: {st.Tab}: {matched} of {items.Count} tiles match FM's groups; using Outlier's sections: " + string.Join(", ", KwOrder.Select(c => $"{c} {cats.Count(x => x == c)}").Where(x => !x.EndsWith(" 0"))) + $" (titles: {string.Join(" | ", items.Take(6).Select(x => x.Title))})"); }
        }
        IReadOnlyList<string> order = own ? KwOrder : st.Order;
        st.Own = own;
        if (!Chosen.TryGetValue(st.Tab, out var pick))
        {
            pick = All;   // 0.7.22: open on every tile; a section is one click away
            Chosen[st.Tab] = pick;
        }
        if (pick != All && !cats.Contains(pick)) { pick = All; Chosen[st.Tab] = All; }

        // The bar (rebuilt only when the counts or the choice change).
        var counts = order.Select(c => (c, cats.Count(x => x == c))).Where(x => x.Item2 > 0).ToList();
        string sig = pick + "|" + string.Join(",", counts.Select(x => x.c + x.Item2)) + "|" + items.Count;
        if (st.Bar == null || st.Bar.panel == null || sig != st.Sig)
        {
            st.Sig = sig;
            if (!BuildBar(st, counts, items.Count, pick)) return;
        }
        Place(st);
        if (!st.Shown && st.Bar != null)
        {
            var wb = st.Bar.worldBound;
            if (!float.IsNaN(wb.width) && wb.width > 1) { st.Shown = true; if (_notes++ < 60) Out.Line($"sections: {st.Tab} bar on screen at {wb} ({st.Bar.childCount - 1} chips, {(st.Own ? "Outlier's" : "FM's")} groups), Choose Visuals at {(st.Pw != null ? st.Pw.worldBound.ToString() : "?")}"); }
        }
        // Show the chosen section only (every tick: FM may rebuild its tiles).
        for (int i = 0; i < items.Count; i++)
        {
            bool show = pick == All || cats[i] == pick || cats[i] == null;
            var el = items[i].Item;
            if (show) { if (el.style.display.keyword != StyleKeyword.Null) el.style.display = new StyleEnum<DisplayStyle>(StyleKeyword.Null); }
            else if (el.style.display.value != DisplayStyle.None || el.style.display.keyword != StyleKeyword.Undefined) el.style.display = DisplayStyle.None;
        }
        if (pick != _layoutNoted && now - _pickAt > 0.6f)
        {
            _layoutNoted = pick;
            var shown = items.Where((x, i) => pick == All || cats[i] == pick || cats[i] == null).Select(x => x.Item.worldBound).ToList();
            if (_notes++ < 60) Out.Line($"sections: {st.Tab} showing '{(pick == All ? "all" : pick)}': {shown.Count} tiles at " + string.Join(" ", shown.Take(12).Select(r => $"({r.x:0},{r.y:0})")));
        }
    }
    private static string _layoutNoted;
    private static float _pickAt;

    private static void ShowAll(List<(VisualElement Item, string Title)> items)
    {
        foreach (var (el, _) in items) if (el.style.display.keyword != StyleKeyword.Null) el.style.display = new StyleEnum<DisplayStyle>(StyleKeyword.Null);
    }

    private static void Ask(State st, float now)
    {
        st.AskedAt = now;
        var team = Fm.Context(st.Grid, "team", out var where);
        if (team == null) { st.Failed = true; if (_notes++ < 60) Out.Line("sections: no team above the analytics grid"); return; }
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
    // The grid's tiles (0.7.24): FM's "layout-tile-base-container" elements under the grid (an element NAME),
    // each lifted to its cell: the ancestor whose parent holds all the tiles. 0.7.23 took the element with
    // the most children three levels down as the cell holder and found no titles at all (00:09 log).
    private static readonly Dictionary<IntPtr, (List<(VisualElement, string)> L, float At)> ItemCache = new();
    private static List<(VisualElement Item, string Title)> Items(VisualElement gs)
    {
        float now = Time.unscaledTime;
        if (ItemCache.TryGetValue(gs.Pointer, out var c) && now - c.At < 2f && c.L.Count > 0 && c.L.All(x => x.Item1.panel != null)) return c.L;
        var l = ItemsWalk(gs);
        ItemCache[gs.Pointer] = (l, now);
        return l;
    }

    private static List<(VisualElement Item, string Title)> ItemsWalk(VisualElement gs)
    {
        var tiles = new List<VisualElement>();
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((gs, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 30 || (e.name ?? "").StartsWith("olr-")) continue;
            if (e.name == "layout-tile-base-container") { tiles.Add(e); continue; }
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push((e.hierarchy[i], d + 1));
        }
        var list = new List<(VisualElement, string)>();
        if (tiles.Count == 0) { if (!_noTilesNoted) { _noTilesNoted = true; Out.Line("sections: no layout-tile-base-container under the analytics grid yet"); } return list; }
        // The lowest element holding every tile.
        var lca = tiles[0].hierarchy.parent;
        foreach (var t in tiles.Skip(1)) while (lca != null && !IsAncestor(lca, t)) lca = lca.hierarchy.parent;
        foreach (var t in tiles)
        {
            var item = t;
            if (lca != null && tiles.Count > 1) while (item.hierarchy.parent != null && item.hierarchy.parent.Pointer != lca.Pointer) item = item.hierarchy.parent;
            string title = null;
            foreach (var e in Walk(t, 0, 20))
            {
                if (e.name != "title-text") continue;
                var te = e.TryCast<TextElement>();
                if (te != null) { title = Fm.Text(te.text ?? "").Replace("★", "").Trim(); break; }
            }
            if (!string.IsNullOrEmpty(title)) list.Add((item, title));
        }
        if (!_itemsNoted && list.Count > 0)
        {
            _itemsNoted = true;
            Out.Line($"sections: {tiles.Count} tiles, {list.Count} titled, cells under #{lca?.name} ({lca?.GetIl2CppType().Name}): {string.Join(" | ", list.Take(8).Select(x => x.Item2))}");
        }
        return list;
    }
    private static bool _noTilesNoted, _itemsNoted;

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
                foreach (var e in Walk(c, 0, 10))
                    if (e.TryCast<SIFloatingPopupWidget>() != null || IsChooseVisuals(e)) { host = a; row = c; break; }
                if (host != null) break;
            }
        }
        if (host == null || row == null) { if (_notes++ < 60) Out.Line("sections: no Choose Visuals strip found"); st.Failed = true; return false; }
        st.Host = host;
        st.Pw = null;
        foreach (var e in Walk(row, 0, 10)) if (e.TryCast<SIFloatingPopupWidget>() != null) { st.Pw = e; break; }
        if (st.Pw == null) foreach (var e in Walk(row, 0, 10)) if (IsChooseVisuals(e)) { st.Pw = e.hierarchy.parent ?? e; break; }
        st.Bar?.RemoveFromHierarchy();
        var bar = new VisualElement { name = "olr-sections" };
        st.Bar = bar;
        var s = bar.style;
        s.position = Position.Absolute;
        s.flexDirection = FlexDirection.Row;
        s.alignItems = Align.Center;
        s.justifyContent = Justify.FlexEnd;
        s.flexWrap = Wrap.NoWrap;
        host.hierarchy.Add(bar);
        Place(st);
        Tip.Font(st.Grid, bar);

        var cap = KeyFindings.Lbl(bar, "CATEGORY", 11, KeyFindings.Muted, true);
        cap.style.letterSpacing = 1.2f;
        cap.style.marginRight = 10;
        Chip(bar, st, $"All  {total}", All, pick == All);
        foreach (var (cat, n) in counts) Chip(bar, st, $"{cat}  {n}", cat, pick == cat);
        if (_notes++ < 60) Out.Line($"sections: {st.Tab} bar in #{host.name}: " + string.Join(", ", counts.Select(x => $"{x.Cat} {x.N}")) + $"; showing {(pick == All ? "all" : pick)}");
        return true;
    }

    // Right-aligned in the strip, ending just left of FM's Choose Visuals button (FM's own All / Goalkeepers /
    // Defenders... chips keep the left of the strip on Player Analytics).
    private static bool IsChooseVisuals(VisualElement e)
    {
        var t = e.TryCast<TextElement>();
        return t != null && (t.text ?? "").IndexOf("Choose Visuals", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void Place(State st)
    {
        var bar = st.Bar; var host = st.Host;
        if (bar == null || host == null) return;
        var hb = host.worldBound;
        float k = host.layout.width > 1 ? hb.width / host.layout.width : 1f;
        if (k <= 0 || float.IsNaN(k)) k = 1f;
        Rect r;
        if (st.Pw != null && st.Pw.panel != null && st.Pw.worldBound.width > 1)
        {
            var pb = st.Pw.worldBound;
            r = new Rect(0, (pb.y - hb.y) / k, (hb.xMax - pb.xMin) / k + 10f, pb.height / k);
        }
        else r = new Rect(0, 0, 260, 34);
        if (Mathf.Abs(r.y - st.Placed.y) < 0.5f && Mathf.Abs(r.width - st.Placed.width) < 0.5f && Mathf.Abs(r.height - st.Placed.height) < 0.5f) return;
        st.Placed = r;
        bar.style.top = r.y;
        bar.style.height = Mathf.Max(26, r.height);
        bar.style.right = r.width;
        bar.style.left = StyleKeyword.Auto;
    }

    private static void Chip(VisualElement bar, State st, string text, string cat, bool on)
    {
        var b = KeyFindings.ChipButton(bar, text, on, () =>
        {
            Chosen[st.Tab] = cat;
            st.Sig = null;
            _pickAt = Time.unscaledTime;
            _next = 0;
            Fade.In(st.Grid, 0.16f, 0.3f);
        }, Keep);
        b.style.height = 26;
        b.style.fontSize = 12.5f;
        b.style.paddingLeft = 12; b.style.paddingRight = 12;
        b.style.marginLeft = 6;
        b.style.flexShrink = 0;
    }

    // Outlier's own sections, by the words in a tile's title (FM's titles: "GOAL OUTPUT", "AERIAL",
    // "SET PIECE DEFENSIVE EFFICIENCY", "PRESSING INTENSITY", "CROSSING", ...). Order matters: set pieces first.
    private static readonly string[] KwOrder = { "Attacking", "Possession", "Defending", "Set Pieces", "Goalkeeping", "General" };
    private static readonly (string Cat, System.Text.RegularExpressions.Regex Re)[] Kw =
    {
        ("Set Pieces", new System.Text.RegularExpressions.Regex(@"set\s*piece|corner|free\s*kick|throw|penalt", System.Text.RegularExpressions.RegexOptions.IgnoreCase)),
        ("Goalkeeping", new System.Text.RegularExpressions.Regex(@"goalkeep|keeper|save|sweep", System.Text.RegularExpressions.RegexOptions.IgnoreCase)),
        ("Defending", new System.Text.RegularExpressions.Regex(@"defen|tackl|press|aerial|header|heading|block|clear|intercept|conced|against|duel|recover", System.Text.RegularExpressions.RegexOptions.IgnoreCase)),
        ("Attacking", new System.Text.RegularExpressions.Regex(@"goal|shot|shoot|attack|chance|cross|creat|xg|finish|output|dribbl|assist|threat|box", System.Text.RegularExpressions.RegexOptions.IgnoreCase)),
        ("Possession", new System.Text.RegularExpressions.Regex(@"pass|possess|progress|build|ball|distribut|carry|tempo", System.Text.RegularExpressions.RegexOptions.IgnoreCase)),
    };
    private static string KwCat(string title)
    {
        foreach (var (cat, re) in Kw) if (re.IsMatch(title ?? "")) return cat;
        return "General";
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
