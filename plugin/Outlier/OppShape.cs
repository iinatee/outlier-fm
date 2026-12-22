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

// 0.10.5 (WTS idea 18, Nathan 21 Dec 22:08 "All five, in the doc's order"): a team report's Overview (the next opposition's
// above all) leaves the right of its lowest row of tiles empty at 21:9. Outlier puts "How they line up" there: the team's
// shapes this season with the ball (share of minutes as a bar, starts, clear-cut chances created a 90) and without it
// (clear-cut chances against them a 90), the shape with the most chances on each side marked, and two or three lines in
// plain words (OppPlan.Points since 0.10.13). FM's own Formation Analysis tab holds the whole of it (Formations.cs).
// Read only: Team.ExpectedFormations.FormationsUsed.InPossessionFormations / OutPossessionFormations, the lists that tab
// shows under "Formations Used" (its "Clear Cut Chances For" / "Against"). Shown only where the space is at least MinW
// wide; a fault takes it away for the session. [Views] NextOpposition.
// 0.10.13 (Nathan 21 Dec 23:56 on 0.10.12, "Not bad. Could be improved I think"; his shot of FC Groningen): the bold top
// row cut its name ("4-4-2 Diamond Nar..."), the lower third of the panel stood empty, and the sentences under the tables
// wrapped inside a formation name ("least in 4-\n2-3-1 DM AM Wide"). Now the figures' columns are narrower so the
// names have the room (and a name that still would not fit is set a size smaller), up to four shapes a side, and the
// summary is a block of its own at the foot of the panel under a rule: one short point a line (OppPlan.Points), each with
// its key on the left, never wrapped.
// 0.10.14 (Nathan's pick 22 Dec 01:36, "Build it as drawn": the whole Overview tidied, screens/opposition/v1-overview-
// before-and-after.png): a size larger throughout as drawn (title 14, headings 11 and 12, rows and summary 13), the figures'
// columns sized for their headings at 11 (FM's bold capitals 0.62 em plus the spacing: STARTS 44 in 50, CCC /90 51 in 56,
// CCC AGST /90 88 in 94; at 21:9 the name cells are 160 and 172), the top row bold where bold fits at 13 (else white at 13: OppPlan.NameFit), the
// summary's key column 150 wide and each point at 13 where it fits (12, 11 else), and room for a fourth shape whenever no
// table needs its "+N more" line.
internal static class OppShape
{
    private const string TileName = "TeamReportManagerInformation";   // a tile only the team report's Overview has
    public static bool Wants(string nm) => nm == TileName;
    private const float MinW = 520f;

    private sealed class Row
    {
        public TypedValue Src;
        public readonly OppPlan.Shape S = new();
        public int Got;
    }
    private const int Asks = 4;

    private static VisualElement _tile, _grid, _host, _root;
    private static TypedValue _team;
    private static int _notes, _gotVer, _builtVer = -1, _state;   // 0 nothing asked, 1 lists asked, 2 rows asked, -1 no room yet, -2 no team: nothing more until the tile goes
    private static float _next, _askedAt, _builtAt, _since;
    private static readonly Still Quiet = new();
    private static bool _broken, _shown, _hidden;
    private static Rect _rect;
    private static readonly List<Row> With = new(), Without = new();
    private static readonly Queue<Row> ToAsk = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static int _listsIn;

    private static void Note(string s) { if (_notes++ < 20) Out.Line("oppshape: " + s); }

    public static void Notice(VisualElement tile)
    {
        if (_broken) return;
        if (_tile != null && _tile.Pointer == tile.Pointer && _tile.panel != null) return;
        Drop();
        _tile = tile;
        _since = Time.realtimeSinceStartup;
        _next = 0;
    }

    private static void Drop()
    {
        Fm.Release(Handles);
        With.Clear(); Without.Clear(); ToAsk.Clear();
        try { _root?.RemoveFromHierarchy(); } catch { }
        _tile = _grid = _host = _root = null; _team = null;
        _state = 0; _listsIn = 0; _builtVer = -1; _rect = default; _shown = false; _hidden = false; Quiet.Clear();
    }

    public static void Tick(float now)
    {
        if (_tile == null) return;
        try
        {
            if (_tile.panel == null) { Drop(); return; }
            if (_state == -2) return;
            if (ToAsk.Count > 0 && Idle.Take(now, out long until))
            {
                bool first = true;
                while (ToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until)) { first = false; Ask(ToAsk.Dequeue()); }
                if (ToAsk.Count == 0) { _askedAt = now; _next = 0; }
            }
            if (now < _next) return;
            // every frame until it is built (FM's answers come a frame or two apart: Nathan 22 Dec, "instant"), then 4 a second
            _next = now + (_builtVer < 0 && _state >= 0 ? 0f : 0.25f);
            if (_root != null && _root.panel == null) { var t = _tile; Drop(); _tile = t; return; }
            if (!Place()) return;
            Read(now);
        }
        catch (Exception e)
        {
            _broken = true;
            try { _root?.RemoveFromHierarchy(); } catch { }
            Fm.Release(Handles);
            _tile = null;
            Out.Line("oppshape: off for this session: " + Hover.FirstLine(e.Message));
        }
    }

    // The space right of the lowest row of tiles; the panel kept on it (FM's grid lays out after the screen opens and
    // again at a resize).
    private static bool Place()
    {
        _grid ??= _tile.hierarchy.parent;
        if (_grid == null) return false;
        _host ??= _grid.hierarchy.parent;
        if (_host == null) return false;
        var gl = _grid.layout;
        if (float.IsNaN(gl.width) || gl.width < 100) return false;
        var tiles = new List<(float X, float Y, float W, float H)>();
        for (int i = 0; i < _grid.hierarchy.childCount; i++)
        {
            var c = _grid.hierarchy[i];
            if (c.resolvedStyle.display == DisplayStyle.None) continue;
            var r = c.layout;
            if (float.IsNaN(r.width) || r.width < 20 || r.height < 20) continue;
            tiles.Add((r.x, r.y, r.width, r.height));
        }
        var free = OppPlan.FreeRight(tiles, gl.width, MinW);
        if (free == null)
        {
            if (_root != null && _shown && !_hidden) { _hidden = true; _root.style.display = DisplayStyle.None; }
            if (Time.realtimeSinceStartup - _since > 3f && _state == 0 && _notes < 20)
            {
                Note($"no room right of the lowest row ({tiles.Count} tiles, grid {gl.width:0} wide): nothing shown");
                _state = -1;   // said once; the grid is looked at again on every tick in case it changes
            }
            return false;
        }
        if (_state == -1) _state = 0;
        var (x, y, w, h) = free.Value;
        var rect = new Rect(gl.x + x, gl.y + y, w, h);
        if (_root == null) Mount();
        if (_hidden) { _hidden = false; _root.style.display = DisplayStyle.Flex; }
        if (rect != _rect)
        {
            _rect = rect;
            _root.style.left = rect.x; _root.style.top = rect.y; _root.style.width = rect.width; _root.style.height = rect.height;
            Note($"placed at {rect.x:0},{rect.y:0} {rect.width:0}x{rect.height:0} right of the lowest row ({tiles.Count} tiles)");
        }
        return true;
    }

    private static VisualElement _body;

    private static void Mount()
    {
        _root = new VisualElement { name = "olr-opp-shape" };
        var s = _root.style;
        s.position = Position.Absolute;
        s.backgroundColor = Base;
        Border(_root, 1f, LineStrong);   // it sits among FM's outlined tiles
        Radius(_root, 6);
        s.paddingLeft = PadX; s.paddingRight = PadX; s.paddingTop = 12; s.paddingBottom = 12;
        s.overflow = Overflow.Hidden;
        s.display = DisplayStyle.None;   // until built
        _body = new VisualElement();
        _body.style.flexGrow = 1;
        _root.Add(_body);
        _host.hierarchy.Add(_root);
    }

    private static void Read(float now)
    {
        if (_state == 0)
        {
            _team = Fm.Context(_tile, "team", out var where, true);
            if (_team == null)
            {
                if (now - _since > 5f) { Note("no team above the tile: nothing shown"); _state = -2; if (_root != null) _root.style.display = DisplayStyle.None; }
                return;
            }
            _state = 1;
            Handles.Add(Fm.Request(_team, "Name", v => { try { Note("team " + Fm.Text(v?.AsString() ?? "")); } catch { } }));
            ListOf("ExpectedFormations.FormationsUsed.InPossessionFormations", With);
            ListOf("ExpectedFormations.FormationsUsed.OutPossessionFormations", Without);
            _askedAt = now;
            Note($"team from {where}: formation lists asked");
            return;
        }
        if (_state == 1)
        {
            if (_listsIn < 2 && now - _askedAt < 3f) return;
            _state = 2;
            _askedAt = ToAsk.Count == 0 ? now : float.PositiveInfinity;
            Note($"lists in: {_listsIn} of 2; {With.Count} shapes with the ball, {Without.Count} without");
            return;
        }
        if (ToAsk.Count > 0) return;
        bool all = With.Concat(Without).All(r => r.Got >= Asks);
        // all in, or nothing more has come for a few frames (a figure FM never answers no longer holds it 3 s), or 3 s
        if (!all && now - _askedAt < 3f && !(_gotVer > 0 && Quiet.Look(_gotVer, now))) return;
        if (_builtVer == _gotVer) return;
        if (_builtVer >= 0 && now - _builtAt < 2f) return;
        _builtVer = _gotVer; _builtAt = now;
        Build();
    }

    private static void ListOf(string path, List<Row> into)
    {
        bool done = false, got = false;
        Handles.Add(Fm.Request(_team, path, v =>
        {
            if (got) return;
            if (!done) { done = true; _listsIn++; }
            if (v == null) return;
            got = true; _gotVer++;
            var l = Fm.AsList(v);
            int n = Fm.N(l);
            for (int i = 0; i < Math.Min(n, 16); i++)
            {
                var row = Fm.AsTyped(l[i]);
                if (row == null) continue;
                var r = new Row { Src = row };
                into.Add(r);
                ToAsk.Enqueue(r);
            }
        }));
    }

    private static void Ask(Row r)
    {
        void Q(string path, Action<TypedValue> sink)
        {
            bool done = false;
            bool got = false;   // a value after a first null answer is still taken (as Contracts.Req)
            Handles.Add(Fm.Request(r.Src, path, v => { if (got) return; if (!done) { done = true; r.Got++; } if (v == null) return; got = true; _gotVer++; try { sink(v); } catch { } }));
        }
        float F(TypedValue v) { var x = Fm.Num(v); return x == null || double.IsInfinity(x.Value) ? float.NaN : (float)x.Value; }
        Q("FormationType", v => { var t = Fm.Text(v?.AsString() ?? ""); if (t != "" && !t.StartsWith("FM.") && !t.StartsWith("SI.")) r.S.Name = t; });
        Q("FormationUsedMinutes", v => r.S.Min = F(v));
        Q("FormationStarted", v => r.S.Starts = F(v));
        Q("ChancesCreated", v => r.S.Ccc = F(v));
    }

    // ---- drawing -------------------------------------------------------------------------------------------------------

    // sizes in UI units: padding, the gap between the two tables, the figures' columns, the summary's key column
    private const float PadX = 14f, Gap = 18f, MinCol = 72f, StartsCol = 50f, CccCol = 56f, AgstCol = 94f, BarW = 24f, KeyW = 150f;
    // heights in UI units for the rows that fit (Build): the panel's padding, the caption (14 bold) and its margin, a
    // table's title (12) and headings row, a shape's row, the "+N more" line, the spacer, the summary's rule and a point
    private const float PadH = 24f, CapH = 34f, HeadH = 44f, RowH = 26f, MoreH = 19f, SpacerH = 8f, RuleH = 8f, PointH = 21f;

    private static void Build()
    {
        var with = OppPlan.Order(With.Select(r => r.S));
        var without = OppPlan.Order(Without.Select(r => r.S));
        _body.Clear();
        _body.style.flexDirection = FlexDirection.Column;
        float colW = (_rect.width - 2 * PadX - Gap) / 2f;

        var cap = KeyFindings.Row(_body);
        cap.style.alignItems = Align.Center; cap.style.marginBottom = 10; cap.style.flexShrink = 0;
        var t = Lbl(cap, "HOW THEY LINE UP", 14, Soft, true);
        t.style.letterSpacing = 1.2f; t.style.flexGrow = 1;
        Lbl(cap, "This season, from FM's Formation Analysis", 12, Muted);

        var cols = KeyFindings.Row(_body);
        cols.style.flexShrink = 0;
        var left = Col(cols); left.style.marginRight = Gap;
        var right = Col(cols);
        var sizes = new List<string>();
        var points = OppPlan.Points(with, without);
        // shapes a table: up to 4, fewer where the panel is lower, never under 2; the "+N more" line's room is kept only
        // when a table has more shapes than fit. On a panel too low for two shapes a table and every point, the last
        // points go (the panel hides what overflows it: checked in tools/page-sim/tiles, opp_check.py shape-short)
        float Rest() => _rect.height - PadH - CapH - HeadH - SpacerH - RuleH - PointH * points.Count;
        while (points.Count > 1 && Rest() - MoreH < 2 * RowH) points.RemoveAt(points.Count - 1);
        float rest = Rest();
        int shown = Math.Clamp((int)(rest / RowH), 2, MaxShown);
        if (Math.Max(with.Count, without.Count) > shown) shown = Math.Clamp((int)((rest - MoreH) / RowH), 2, MaxShown);
        Table(left, "WITH THE BALL", with, true, colW - MinCol - StartsCol - CccCol, sizes, shown);
        Table(right, "WITHOUT THE BALL", without, false, colW - MinCol - AgstCol, sizes, shown);

        // the summary at the panel's foot, under a rule: one point a line, its key on the left
        var spacer = new VisualElement();
        spacer.style.flexGrow = 1; spacer.style.minHeight = 8;
        _body.Add(spacer);
        var sum = new VisualElement();
        sum.style.flexShrink = 0;
        sum.style.borderTopWidth = 1; sum.style.borderTopColor = Line;
        sum.style.paddingTop = 7;
        _body.Add(sum);
        float sumW = _rect.width - 2 * PadX - KeyW - 4f;
        foreach (var (key, text) in points)
        {
            var r = KeyFindings.Row(sum);
            r.style.height = PointH; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
            r.pickingMode = PickingMode.Position;
            var k = Lbl(Cell(r, KeyW, false), key.ToUpperInvariant(), 11, Muted, true);
            k.style.letterSpacing = 0.6f;
            float ts = OppPlan.TextSize(text, sumW, false, OppPlan.RowText, 12f, 11f);
            if (ts < OppPlan.RowText) sizes.Add($"'{key}' at {ts:0}");
            var v = Lbl(Cell(r, 0, false), text, ts, Soft);
            Fill(v);   // one line: never wrapped inside a name (the tip has it whole, should a narrower screen cut it)
            string k0 = key, t0 = text;
            Tip.Add(r, (_, __) => new Tip.Info { Title = k0, Accent = Hex(0x9DB9DA), Note = t0 });
        }
        if (!_shown) { _shown = true; _root.style.display = DisplayStyle.Flex; Fade.Reveal(_root, 0.16f); }
        Note($"built: with the ball {string.Join(", ", with.Select(x => $"{x.Name} {x.Min:0}' {x.Starts:0} st {x.Ccc:0} ccc"))}; without {string.Join(", ", without.Select(x => $"{x.Name} {x.Min:0}' {x.Ccc:0} ccc"))}; "
            + $"name cells {colW - MinCol - StartsCol - CccCol:0} / {colW - MinCol - AgstCol:0} wide{(sizes.Count > 0 ? ", set smaller: " + string.Join(", ", sizes) : "")}; up to {shown} shapes a side; {points.Count} points; panel {_rect.width:0}x{_rect.height:0}");
    }

    private static VisualElement Col(VisualElement parent)
    {
        var c = new VisualElement();
        c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 200;
        parent.Add(c);
        return c;
    }

    private const int MaxShown = 4;

    private static void Table(VisualElement parent, string title, List<OppPlan.Shape> shapes, bool ball, float nameW, List<string> sizes, int shown)
    {
        float cccW = ball ? CccCol : AgstCol;
        var h = Lbl(parent, title, 12, Muted, true);
        h.style.letterSpacing = 0.8f; h.style.marginBottom = 4;
        var head = KeyFindings.Row(parent);
        head.style.height = 20; head.style.alignItems = Align.Center;
        head.style.borderBottomWidth = 1; head.style.borderBottomColor = Line;
        HeadCell(head, "FORMATION", 0, false);
        HeadCell(head, "MINUTES", MinCol, true);
        if (ball) HeadCell(head, "STARTS", StartsCol, true);
        HeadCell(head, ball ? "CCC /90" : "CCC AGST /90", cccW, true);
        if (shapes.Count == 0) { Lbl(parent, "None yet this season", OppPlan.RowText, Muted).style.marginTop = 6; return; }
        // the rated shape with the most chances a 90 (made with the ball, let in without it) in bold
        var rated = shapes.Where(s => s.Rated).ToList();
        var mark = rated.Count >= 2 ? OppPlan.Most(rated) : null;
        foreach (var s in shapes.Take(shown))
        {
            var r = KeyFindings.Row(parent);
            r.style.height = RowH; r.style.alignItems = Align.Center;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = RowLine;
            r.pickingMode = PickingMode.Position;
            bool top = s == shapes[0];
            var nc = Cell(r, 0, false);
            var (size, bold) = OppPlan.NameFit(s.Name, nameW - 4f, top);
            if (size < OppPlan.RowText) sizes.Add($"{s.Name} at {size:0}");
            Fill(Lbl(nc, s.Name, size, Text, bold));
            var mc = Cell(r, MinCol, true);
            var bar = Slots.Bar(mc, s.Share, top ? Hex(0x9DB9DA) : Hex(0x5D7088), 6, Track);
            bar.style.width = BarW; bar.style.marginRight = 6; bar.style.flexShrink = 0;
            var pl = Lbl(mc, Math.Round(s.Share * 100).ToString("0", CultureInfo.InvariantCulture) + "%", OppPlan.RowText, Text, top);
            pl.style.width = 40; pl.style.unityTextAlign = TextAnchor.MiddleRight;
            if (ball) Lbl(Cell(r, StartsCol, true), float.IsNaN(s.Starts) ? "-" : s.Starts.ToString("0", CultureInfo.InvariantCulture), OppPlan.RowText, Text, top);
            bool marked = mark != null && s == mark;
            Lbl(Cell(r, cccW, true), s.Rated ? OppPlan.Rate(s.Per90) : "-", OppPlan.RowText, Text, marked || top);
            var shape = s;
            Tip.Add(r, (_, __) => ShapeTip(shape, ball, marked));
        }
        if (shapes.Count > shown) Lbl(parent, $"+{shapes.Count - shown} more in Formation Analysis", 12, Muted).style.marginTop = 4;
    }

    private static void HeadCell(VisualElement row, string text, float w, bool right)
    {
        var c = Cell(row, w, right);
        var l = Lbl(c, text, 11, Muted, true);
        l.style.letterSpacing = 0.5f;
    }

    private static VisualElement Cell(VisualElement row, float w, bool right)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row; c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.overflow = Overflow.Hidden;
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 60; }
        c.pickingMode = PickingMode.Ignore;
        row.Add(c);
        return c;
    }

    private static Tip.Info ShapeTip(OppPlan.Shape s, bool ball, bool marked)
    {
        var i = new Tip.Info { Title = s.Name + (ball ? " with the ball" : " without the ball"), Accent = Hex(0x9DB9DA) };
        i.Row("Their minutes in it", float.IsNaN(s.Min) ? "-" : s.Min.ToString("0", CultureInfo.InvariantCulture) + $"  ({Math.Round(s.Share * 100):0}%)");
        if (ball && !float.IsNaN(s.Starts)) i.Row("Matches started in it", s.Starts.ToString("0", CultureInfo.InvariantCulture));
        i.Row(ball ? "Clear-cut chances made" : "Clear-cut chances against them", float.IsNaN(s.Ccc) ? "-" : s.Ccc.ToString("0", CultureInfo.InvariantCulture));
        i.Row("A 90", s.Rated ? OppPlan.Rate(s.Per90) : $"under {OppPlan.MinMinutes:0} minutes: not rated");
        if (marked) i.Row(ball ? "Most chances made a 90" : "Most chances let in a 90", "of their shapes with 90+ minutes");
        return i;
    }
}
