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
    private static uint _hv;
    private static float _hvAt;

    private sealed class State
    {
        public VisualElement Grid, Bar, Host;
        public string Tab = "";
        public readonly List<string> Order = new();
        public readonly Dictionary<string, string> CatOf = new();   // normalised title -> category
        public int Asked, Got;
        public bool Read, Failed, Logged, Own, Shown, Restored;
        public string Sig;
        public VisualElement Pw;
        public Rect Placed;
        public float AskedAt;
        public List<(VisualElement Item, string Title)> SecItems;   // 0.7.81: the tiles the sections were last worked out from
        public int SecCats = -1;                                      // 0.7.81: and how many of FM's group names were known then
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
        // 0.7.59 (B54: sections up to 29.9 ms a frame): the grid search and the tile read run only when FM has
        // changed the screen's elements (or every 3 s); in between only the picker's own light step runs.
        if (!Ui.Changed(Ui.HierVer(sw), ref _hv, now, ref _hvAt, 3f))
        {
            foreach (var st0 in States.Values)
            {
                if (st0.Failed || st0.Grid.panel == null) continue;
                try { if (st0.Read) Picker.Run(st0.Grid, st0.Tab, now); else Run(st0, now); } catch { }
            }
            return;
        }
        for (int i = 0; i < sw.hierarchy.childCount; i++)
        {
            var g = sw.hierarchy[i];
            if (g == null || g.resolvedStyle.display == DisplayStyle.None) continue;
            VisualElement gs = null;
            // 0.7.36 (D07): a cached grid is kept only while it is attached AND under an analytics tab; a page with
            // no analytics grid yet is looked at again every 4 s (FM builds the remembered tab's grid late, and the
            // first GridSelector in the page can be a different one).
            if (GridOf.TryGetValue(g.Pointer, out var c) && (c.Grid != null && c.Grid.panel != null || now - c.At < 4f)) gs = c.Grid;
            else { gs = FindGrid(g, sw); GridOf[g.Pointer] = (gs, now); }
            if (gs == null) continue;
            string tab = TabOf(gs, sw);
            if (tab == null) { GridOf.Remove(g.Pointer); if (!_unnamedNoted) { _unnamedNoted = true; Out.Line($"sections: a grid under an unnamed page (not an analytics tab); skipped (#{gs.name}, page #{g.name})"); } continue; }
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
        // 0.7.78 (code sweep 18 Dec): the page and tile caches go too (they held every old Data Hub page for the session)
        GridOf.Clear();
        ItemCache.Clear();
        Shown.Clear();
    }

    // The page's analytics grid: a visible GridSelector under (or named) PlayerAnalytics / TeamAnalysis.
    // 0.7.36 (D07): before, the first visible GridSelector was taken and cached, so a page whose first grid was
    // another one never got its picker until the page was rebuilt.
    private static VisualElement FindGrid(VisualElement root, VisualElement sw)
    {
        foreach (var e in Walk(root, 0, 34))
            if (e.TryCast<GridSelector>() != null && e.resolvedStyle.display != DisplayStyle.None && TabOf(e, sw) != null) return e;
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
            else
            {
                // 0.7.68 (Nathan 15 Dec 20:08 "The selection visuals are also glitchy to load"): the picker no longer
                // waits for FM's groups. FM never answers that ask, so every visit held the picker 4 s after its copy
                // (0.7.67 run: copy 20:02:19.8, bound 24.1), FM's button showing until the band popped in. The tiles
                // are read here too, so the band's ticks follow the page from the start.
                Items(st.Grid);
                Picker.Run(st.Grid, st.Tab, now);
                return;
            }
        }
        var items = Items(st.Grid);
        if (items.Count == 0)
        {
            if (TileRows.IsClear(st.Tab)) Picker.Run(st.Grid, st.Tab, now);     // 0.17: none selected: the list is what brings one back
            return;
        }
        // 0.7.81: worked out again only for another walk of the tiles or more of FM's group names (every 3 s it was done
        // again for the same tiles: a new string per title)
        if (!ReferenceEquals(items, st.SecItems) || st.CatOf.Count != st.SecCats)
        {
            st.SecItems = items;
            st.SecCats = st.CatOf.Count;
            TileRows.Seen(st.Grid, items);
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
            st.Own = own;
        }
        // 00:24 "Breaks - and isn't what I wanted": no more hiding tiles (picking a section emptied the grid).
        // Undo anything an earlier build hid, then run the inline visuals picker in that strip instead.
        if (!st.Restored) { st.Restored = true; ShowAll(items); st.Bar?.RemoveFromHierarchy(); st.Bar = null; }
        Picker.Run(st.Grid, st.Tab, now);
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
    // 0.7.81 (0.7.80 run: a still Player Analytics page made 10-11 MB of garbage a minute here): a walk that found every tile
    // with its title is kept while FM has added or removed no element on screen (the panel's hierarchy version, Hv, read
    // when it walked); a walk with a title still empty is done again after 2 s as before (FM fills titles over a few frames).
    private static readonly Dictionary<IntPtr, (List<(VisualElement, string)> L, List<TextElement> T, int Tiles, float At, uint Hv)> ItemCache = new();
    private static List<(VisualElement Item, string Title)> Items(VisualElement gs)
    {
        float now = Time.unscaledTime;
        if (ItemCache.TryGetValue(gs.Pointer, out var c) && c.L.Count > 0
            && (now - c.At < 2f || c.L.Count == c.Tiles && c.Hv != 0 && c.Hv == Ui.HierVer(gs))
            && c.L.All(x => x.Item1.panel != null)) return c.L;
        var texts = new List<TextElement>();
        uint hv = Ui.HierVer(gs);
        var l = ItemsWalk(gs, texts, out int tiles);
        ItemCache[gs.Pointer] = (l, texts, tiles, now, hv);
        return l;
    }

    // 0.7.68: the titles FM's tiles show now (normalised), read from the title texts the last walk found, so a tile
    // FM reuses for another visual is read as what it shows. Null when unknown: no walk yet, no tiles, a tile gone,
    // a tile without its title element or with its title still empty (FM fills a new grid over a few frames; a part
    // of the grid is never taken for all of it). The picker then keeps what it shows.
    // 0.7.81: the set read last is given again while nothing at all has changed on screen since (the panel's version counts
    // every text, style, layout and hierarchy change) and the title texts are the same walk's: Picker asks every 0.3 s for
    // each analytics page, and each read made a few strings per tile. Callers only read the set.
    private static readonly Dictionary<IntPtr, (List<TextElement> T, uint Ver, HashSet<string> Set)> Shown = new();
    internal static HashSet<string> ShownTitles(VisualElement grid)
    {
        if (grid == null || !ItemCache.TryGetValue(grid.Pointer, out var c) || c.T == null || c.T.Count == 0 || c.T.Count < c.Tiles) return null;
        uint ver = Ui.Ver(grid);
        if (ver != 0 && Shown.TryGetValue(grid.Pointer, out var was) && ReferenceEquals(was.T, c.T) && was.Ver == ver) return was.Set;
        var set = new HashSet<string>();
        foreach (var te in c.T)
        {
            try
            {
                if (te.panel == null) return null;
                var t = Fm.Text(te.text ?? "").Replace("★", "").Trim();
                if (t.Length == 0) return null;
                set.Add(Norm(t));
            }
            catch { return null; }
        }
        if (ver != 0) Shown[grid.Pointer] = (c.T, ver, set);
        return set;
    }

    // After a visual is switched on or off: the tiles are walked again on FM's next change of the page.
    internal static void Forget(VisualElement grid) { if (grid != null) { ItemCache.Remove(grid.Pointer); Shown.Remove(grid.Pointer); } }

    // 0.17: graphs were put on the page or taken off it without FM making anything: walked again at the next look.
    internal static void Look(VisualElement grid) { Forget(grid); _hv = 0; _hvAt = 0f; }

    internal static string NormTitle(string s) => Norm(s);

    private static List<(VisualElement Item, string Title)> ItemsWalk(VisualElement gs, List<TextElement> texts, out int tileCount)
    {
        tileCount = 0;
        var tiles = new List<VisualElement>();
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((gs, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 30 || (e.name ?? "").StartsWith("olr-")) continue;
            if (e.name == "layout-tile-base-container") { tiles.Add(e); continue; }
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--)
            {
                var c = e.hierarchy[i];
                if (d == 0 && TileRows.Parked(gs, c)) continue;   // 0.17: a graph switched off waits beside the page
                stack.Push((c, d + 1));
            }
        }
        var list = new List<(VisualElement, string)>();
        tileCount = tiles.Count;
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
                if (te != null) { title = Fm.Text(te.text ?? "").Replace("★", "").Trim(); texts?.Add(te); break; }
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
            Fade.Reveal(st.Grid, 0.16f, 0.3f);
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
