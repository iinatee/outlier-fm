using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.14 (Nathan 22 Dec 01:20 on 0.10.12: "I think the entire opposition overview screen needs work, not just the added
// tile"; 01:36 he picked "Build it as drawn": screens/opposition/v1-overview-before-and-after.png). FM's own page, tidied:
//  * the grid: Upcoming Match 18 columns wide, Manager Information and Notable Players 9 (opposition.py, the bundle);
//  * "Both sides in the league" in Upcoming Match's empty right (OppLeague; taken out in 0.10.18);
//  * Upcoming Match's summary on one line under the rule (its heading on the left);
//  * Manager Information's two rows in the same four columns, the first 200 wide;
//  * Notable Players in three columns, each caption, icon and figure on one line;
//  * Fixture Schedule's rows with the competition's badge only (no name), so the clubs' names are whole.
// 0.10.15 (Nathan 22 Dec 18:51 on 0.10.14: "Bugged"; his picture): FM's columns carry an inline "flex: 1 0 0", whose
// basis 0 beat the widths given here, so "Preferred Formation", "Top Goalscorer" and "Most Assists" had no width and ran
// one letter a line: fixed columns now get their basis and least width too. The club's cell in a fixture row grew
// (flex-grow), and Unity then gives a growing cell's contents the row's own height (6 units): the names lost their top
// half; the cell is given a width instead. FM answers a league table only with the table type its own cards give
// (binding variable leaguetabletype 0): "Both sides" asked without it and got nothing. Each changed part is looked at
// once FM has laid it out: one that came out with no width or height has FM's own look put back, with a line in the log.
// All of it checked with FM's layout engine on FM's templates: Fm Skin/tools/page-sim/tiles (opp_check.py).
// 0.10.18 (Nathan 22 Dec 20:31 on 0.10.16: "Jittery load. I don't like the unused block in the middle of the screen";
// 20:42 "Build it as drawn": screens/opposition/v2-overview-before-and-after.png): Upcoming Match is its template's 12
// columns (opposition.py), so it has no empty right and "Both sides in the league" is gone (FM never gave it the league
// table anyway, and its block stood empty). The page FM opens is held until these parts are done (Fade.Await), and the
// fixtures' rows are done in the first frames they exist (they were looked at once a second: changed a second late).
// "How they might line up" down the right is OppShape's. Everything here is inline on FM's own elements or Outlier's own;
// nothing is moved out of FM's hierarchy. Each part is tried for 10 s after the page opens and gives up with one line
// (FM's own look kept there); a part that throws is off for the session ("opppage:" in the log). [Views] NextOpposition.
internal static class OppPage
{
    private static VisualElement _anchor, _grid;   // the Manager Information tile (OppShape.Wants) and its grid
    private static float _since, _next, _fixAt;
    private static int _notes, _fixHidden, _fixRows;
    private static bool _mgr, _notable, _summary, _listed;
    private static readonly HashSet<string> Broken = new();

    private static void Note(string s) { if (_notes++ < 30) Out.Line("opppage: " + s); }

    public static void Notice(VisualElement tile)
    {
        if (_anchor != null && _anchor.Pointer == tile.Pointer && _anchor.panel != null) return;
        BlackBox.Made("opppage");
        Drop();
        _anchor = tile;
        _since = Time.realtimeSinceStartup;
        _next = 0;
        // 0.10.18 (Nathan on 0.10.16: "Jittery load"): FM's page is held until its tiles are tidied (PartCap at most)
        var me = tile;
        Fade.Await(tile, () => _anchor == null || _anchor.Pointer != me.Pointer || Ready(Time.realtimeSinceStartup));
    }

    // the parts done, the fixtures' first rows among them (or none to do: 3 s at most)
    private static bool Ready(float now) => _mgr && _notable && _summary && Fixed(now);
    private static bool Fixed(float now) => _fixRows > 0 || Broken.Contains("fixtures") || now - _since > 3f;

    private static void Drop()
    {
        _anchor = _grid = null;
        _mgr = _notable = _summary = _listed = false;
        _fixHidden = _fixRows = 0; _fixAt = 0;
        Watches.Clear();
    }

    public static void Tick(float now)
    {
        if (_anchor == null) return;
        if (_anchor.panel == null) { Drop(); return; }
        if (now < _next) return;
        _next = now + 0.25f;
        _grid ??= _anchor.hierarchy.parent;
        if (_grid == null) return;
        bool late = now - _since > 10f;
        if (!_listed)
        {
            _listed = true;
            var names = new List<string>();
            for (int i = 0; i < _grid.hierarchy.childCount; i++) names.Add(_grid.hierarchy[i].name);
            Note("page's tiles: " + string.Join(", ", names));
        }
        var up = Tile("UpcomingMatch", "Upcoming");
        if (!_mgr) _mgr = Part("manager", () => Manager(_anchor), late);
        if (!_notable) _notable = Part("notable", () => { var t = Tile("NotablePlayers", "Notable"); return t != null && Notable(t); }, late);
        if (!_summary) _summary = Part("summary", () => up != null && Summary(up), late);
        // the fixtures' rows every frame until FM has made the first (0.10.16 did them once a second: they changed a second
        // after the page came), then 4 a second for the rows its list makes again as it scrolls
        if (now >= _fixAt) { _fixAt = now + (Fixed(now) ? 0.25f : 0f); Part("fixtures", () => { var t = Tile("FixtureSchedule", "Fixture"); if (t != null) Fixtures(t); return true; }, false); }
        try { CheckSizes(now); } catch (Exception e) { Note("sizes: not looked at: " + Hover.FirstLine(e.Message)); }
        // every frame while the page is being put together (FM's answers come a frame or two apart), then 4 a second
        if (!Ready(now) || Unchecked(now)) _next = now;
    }

    // a watched element not yet laid out (3 s at most: a row FM never shows stays unlooked-at)
    private static bool Unchecked(float now)
    {
        if (now - _since > 3f) return false;
        foreach (var l in Watches.Values) foreach (var w in l) if (!w.Ok) return true;
        return false;
    }

    // A part: done (true), not yet (false), or given up after 10 s (true, with a line). One that throws is off for the session.
    private static bool Part(string name, Func<bool> f, bool late)
    {
        if (Broken.Contains(name)) return true;
        try
        {
            if (f()) { if (name != "fixtures") BlackBox.Made("opppage"); return true; }   // the fixtures are looked at for as long as the page is open
            if (late) { Note($"{name}: FM's elements not found in 10 s: FM's own look kept"); return true; }
            return false;
        }
        catch (Exception e)
        {
            Broken.Add(name);
            Note($"{name}: off for this session: " + Hover.FirstLine(e.Message));
            return true;
        }
    }

    // A tile of the page by its name in the layout (opposition.py), else the first whose name holds the hint.
    private static VisualElement Tile(string name, string hint)
    {
        VisualElement byHint = null;
        for (int i = 0; i < _grid.hierarchy.childCount; i++)
        {
            var c = _grid.hierarchy[i];
            string n = c.name ?? "";
            if (n == name) return c;
            if (byHint == null && n.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0) byHint = c;
        }
        return byHint;
    }

    // ---- Manager Information: both rows in the same four columns --------------------------------------------------
    // TeamReportManagerInformationBlock: #Frame (column) > [#Frame row: manager, Reputation, Days In Tenure, Win %],
    // #layout-divider-solid-horizontal-2, [#Frame row: Preferred Formation, Playing Mentality, Pressing Style, Marking Style].
    internal const float FirstCol = 200f, ColGap = 12f;

    private static bool Manager(VisualElement tile)
    {
        var div = tile.Q("layout-divider-solid-horizontal-2", (string)null);
        var col = div?.hierarchy.parent;
        if (col == null) return false;
        int at = col.hierarchy.IndexOf(div);
        if (at < 1 || at + 1 >= col.hierarchy.childCount) return false;
        VisualElement a = col.hierarchy[at - 1], b = col.hierarchy[at + 1];
        if (a.hierarchy.childCount != 4 || b.hierarchy.childCount != 4)
        {
            Note($"manager: rows of {a.hierarchy.childCount} and {b.hierarchy.childCount}, not 4 and 4: FM's own look kept");
            return true;
        }
        col.style.alignSelf = Align.Stretch;
        Watch("manager", col, "frame", Unset.AlignSelf);
        Columns("manager", a, new[] { FirstCol }, ColGap);
        Columns("manager", b, new[] { FirstCol }, ColGap);
        Note("manager: both rows in four columns");
        return true;
    }

    // A row's children in columns: the first ones at the given widths, the rest sharing what is left equally.
    private static void Columns(string part, VisualElement row, float[] widths, float gap)
    {
        row.style.alignSelf = Align.Stretch;
        row.style.flexDirection = FlexDirection.Row;
        row.style.justifyContent = Justify.FlexStart;
        int n = row.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = row.hierarchy[i];
            c.style.marginLeft = 0;
            c.style.marginRight = i < n - 1 ? gap : 0;
            // FM's own columns carry an inline "flex: 1 0 0": a width alone loses to that basis 0 (0.10.14's fault)
            if (i < widths.Length) { c.style.width = widths[i]; c.style.flexBasis = widths[i]; c.style.minWidth = widths[i]; c.style.flexGrow = 0; c.style.flexShrink = 0; }
            else { c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0; }
            Watch(part, c, $"column {i + 1}", Unset.Columns);
        }
        Watch(part, row, "row", Unset.Row);
    }

    // ---- Notable Players: three equal columns, each caption, icon and figure on one line ------------------------------
    // TeamReportNotablePlayersBlock: #Frame row > three #Frame columns, each [#Frame (#PlayerN picture and name), caption,
    // #Frame (icon, figure)]. The column becomes a wrapping row: the picture and name take its first line, the caption,
    // icon and figure the second.
    private static bool Notable(VisualElement tile)
    {
        VisualElement p = tile.Q("Player1", (string)null) ?? tile.Q("Player2", (string)null) ?? tile.Q("Player3", (string)null);
        if (p == null) return false;
        VisualElement row = null;
        for (var a = p; a != null && a.Pointer != tile.Pointer; a = a.hierarchy.parent)
        {
            var r = a.hierarchy.parent;
            if (r == null || r.hierarchy.childCount != 3) continue;
            bool ok = true;
            for (int i = 0; i < 3 && ok; i++) ok = r.hierarchy[i].hierarchy.childCount == 3;
            if (ok) { row = r; break; }
        }
        if (row == null) { Note("notable: FM's three columns not found: FM's own look kept"); return true; }
        row.hierarchy.parent.style.alignSelf = Align.Stretch;
        Watch("notable", row.hierarchy.parent, "frame", Unset.AlignSelf);
        Columns("notable", row, new[] { 182f, 182f }, 10f);   // 0.10.23: the third, with the longest caption, has the rest (three equal ones wrapped it and pushed its player up)
        for (int i = 0; i < 3; i++)
        {
            var c = row.hierarchy[i];
            c.style.flexDirection = FlexDirection.Row;
            c.style.flexWrap = Wrap.Wrap;
            c.style.alignItems = Align.Center;
            c.style.alignContent = Align.FlexStart;
            c.style.alignSelf = Align.FlexStart;   // 0.10.23: the three men level, whatever their icons' heights
            Watch("notable", c, $"column {i + 1}", Unset.Wrapping);
            c.hierarchy[0].style.width = Length.Percent(100);
            Watch("notable", c.hierarchy[0], $"column {i + 1}'s player", Unset.Width);
            var cap = c.hierarchy[1];
            cap.style.marginRight = 6;
            cap.style.flexShrink = 0;
            Watch("notable", cap, $"column {i + 1}'s caption", Unset.Caption);
        }
        Note("notable: three columns, caption and figure on one line");
        return true;
    }

    // ---- Upcoming Match's summary: its heading on the left of the line ------------------------------------------------
    private static bool Summary(VisualElement up)
    {
        var sf = (up.Q("UpcommingMatch", (string)null) ?? up).Q("MatchSummaryFrame", (string)null);
        if (sf == null || sf.hierarchy.childCount < 1) return false;
        var f = sf.hierarchy[0];
        if (f.hierarchy.childCount != 2) { Note($"summary: {f.hierarchy.childCount} parts, not 2: FM's own look kept"); return true; }
        sf.style.alignItems = Align.Stretch;
        f.style.flexDirection = FlexDirection.Row;
        f.style.alignItems = Align.FlexStart;
        var head = f.hierarchy[0];
        head.style.marginRight = 14; head.style.flexShrink = 0;
        var text = f.hierarchy[1];
        text.style.flexGrow = 1; text.style.flexShrink = 1; text.style.minWidth = 0;
        Note("summary: on one line");
        return true;
    }

    // ---- Fixture Schedule: the competition's badge only -------------------------------------------------------------
    // FixtureRowWide: #Container > [#FixtureDate (inline width 100), #CompRemapper (inline 200; CompCell: badge,
    // #primary-text), #BindableSwitchElement_IsClub (inline 160; the club), #FixtureVenueShort, #ResultSwitch]; the row
    // shrinks them all together to the tile. The competition's cell becomes as wide as its badge and the club's is given
    // what that frees, so it shrinks with the row as FM's own does. Not flex-grow: Unity gives a growing cell's contents
    // the row's own height (6 units) and the names were cut (0.10.14). Rows are made again as the list scrolls: each
    // second, rows not yet changed are.
    private const float CompW = 26f;   // the competition's badge (16) and FM's gap after it

    private static float Inline(StyleLength s, float otherwise) => s.keyword == StyleKeyword.Undefined && s.value.unit == LengthUnit.Pixel && s.value.value > 0 ? s.value.value : otherwise;

    private static void Fixtures(VisualElement tile)
    {
        var comps = UQueryExtensions.Query(tile).Name("CompRemapper").ToList();
        int n = comps?.Count ?? 0, done = 0;
        for (int i = 0; i < n; i++)
        {
            var r = comps[i];
            if (r.ClassListContains(FixDone)) continue;
            var t = r.Q("primary-text", (string)null);
            var row = r.hierarchy.parent;
            var club = row?.Q("BindableSwitchElement_IsClub", (string)null);
            if (t == null || club == null || club.hierarchy.parent != row) continue;   // FixtureRowWide's cells only
            float cw = Inline(r.style.width, 200f), kw = Inline(club.style.width, 160f);
            t.style.display = DisplayStyle.None;
            r.style.width = CompW; r.style.flexBasis = CompW; r.style.flexShrink = 0;
            club.style.width = kw + cw - CompW;
            r.AddToClassList(FixDone);
            Watch("fixtures", t, "competition's name", Unset.Display);
            Watch("fixtures", r, "competition's cell", Unset.CompCell);
            Watch("fixtures", club, "club's cell", Unset.Width);
            // the name's letters: 0.10.14's grown cell left its text 4.6 units high
            var name = club.Q("ClubLink", (string)null)?.Q("primary-text", (string)null);
            if (name != null) Watch("fixtures", name, "club's name", null, 8f);
            done++;
        }
        if (done > 0)
        {
            _fixHidden += done;
            if (_fixRows == 0) Note($"fixtures: the competition's badge only on {done} rows");
            _fixRows = n;
        }
    }

    // ---- FM's own look back where a change came out with no width or height ---------------------------------------
    // Each element a part changes is watched with what to unset. Once FM has laid the page out (the element's width is a
    // number), one that is shown with a width or height under 1 unit puts the whole part back to FM's own look, and the
    // part is off for the page (and the session: the same templates would come out the same).
    private const string FixDone = "olr-opp-fx";
    private enum Unset { None, Columns, Row, AlignSelf, Wrapping, Width, Caption, Display, CompCell }
    private sealed class Watched { public VisualElement El; public string What; public Unset How; public float MinH = 1f, BadAt; public bool Ok; }
    private static readonly Dictionary<string, List<Watched>> Watches = new();

    private static void Watch(string part, VisualElement el, string what, Unset? how, float minH = 1f)
    {
        if (!Watches.TryGetValue(part, out var l)) Watches[part] = l = new List<Watched>();
        l.Add(new Watched { El = el, What = what, How = how ?? Unset.None, MinH = minH });
    }

    // Looked at only once FM has laid the element and its parent out with a size (Census can start a page before FM's
    // first layout), and a fault must still be there 0.15 s later (a grid that is still settling is not one).
    private static void CheckSizes(float now)
    {
        List<string> back = null;
        foreach (var kv in Watches)
        {
            foreach (var w in kv.Value)
            {
                if (w.Ok || w.El == null) continue;
                if (w.El.panel == null) { w.Ok = true; continue; }
                var L = w.El.layout;
                if (float.IsNaN(L.width) || float.IsNaN(L.height)) continue;   // not laid out yet
                var P = w.El.hierarchy.parent?.layout ?? default;
                if (float.IsNaN(P.width) || P.width < 1f || P.height < 1f) continue;
                if (!Shown(w.El)) continue;
                if (L.width >= 1f && L.height >= w.MinH) { w.Ok = true; w.BadAt = 0; continue; }
                if (w.BadAt <= 0f) { w.BadAt = now; continue; }
                if (now - w.BadAt < 0.15f) continue;
                (back ??= new List<string>()).Add(kv.Key);
                Note($"{kv.Key}: the {w.What} came out {L.width:0.#} x {L.height:0.#}: FM's own look put back");
                break;
            }
        }
        if (back == null) return;
        foreach (var part in back) { PutBack(part); Broken.Add(part); }
    }

    private static bool Shown(VisualElement e)
    {
        for (var a = e; a != null; a = a.hierarchy.parent)
            if (a.resolvedStyle.display == DisplayStyle.None) return false;
        return true;
    }

    private static void PutBack(string part)
    {
        if (!Watches.TryGetValue(part, out var l)) return;
        foreach (var w in l)
        {
            if (w.El == null) continue;
            try
            {
                var s = w.El.style;
                switch (w.How)
                {
                    case Unset.Columns:
                        s.width = StyleKeyword.Null; s.flexBasis = StyleKeyword.Null; s.minWidth = StyleKeyword.Null; s.flexGrow = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null;
                        s.marginLeft = StyleKeyword.Null; s.marginRight = StyleKeyword.Null; break;
                    case Unset.Row: s.alignSelf = StyleKeyword.Null; s.flexDirection = StyleKeyword.Null; s.justifyContent = StyleKeyword.Null; break;
                    case Unset.AlignSelf: s.alignSelf = StyleKeyword.Null; break;
                    case Unset.Wrapping: s.alignSelf = StyleKeyword.Null; s.flexDirection = StyleKeyword.Null; s.flexWrap = StyleKeyword.Null; s.alignItems = StyleKeyword.Null; s.alignContent = StyleKeyword.Null; break;
                    case Unset.Width: s.width = StyleKeyword.Null; break;
                    case Unset.Caption: s.marginRight = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; break;
                    case Unset.Display: s.display = StyleKeyword.Null; break;
                    case Unset.CompCell: s.width = StyleKeyword.Null; s.flexBasis = StyleKeyword.Null; s.flexShrink = StyleKeyword.Null; w.El.RemoveFromClassList(FixDone); break;
                }
            }
            catch { }
        }
        Watches.Remove(part);
    }
}
