using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.9 (WTS idea 19, Nathan 21 Dec 22:08 "All five, in the doc's order"; his 23:09 shot of Competitions > Eredivisie >
// Overview at 21:9): under the league table on a competition's Overview the column stays empty, about 580 x 140 units
// below the table's box. FM's own Player Stats beside it give totals (goals, assists, average rating, Player of the
// Match, clean sheets); Outlier puts the league's per-90 leaders there: two tables side by side, with the ball (xG, xA,
// key passes, progressive passes, dribbles) and without it (tackles, interceptions, possession won, pressures, headers
// won), the leader and their figure a 90, among players with League.MinMinutes or more. Hover a row: the top five with
// their teams. As many rows as the space holds (LeagueLeaders.RowsFit), none below two; no box, a light rule above
// (Nathan 21 Dec: dividers without a tiled look). The figures are Outlier's league read (League.ByTeam), so it shows only
// on the Overview of the league that read is of (the managed club's division); any other competition keeps FM's page.
// The anchor is FM's #CompetitionResultsAndTableBlock in #LeagueTable of #ActiveNoParent (CompetitionSiteBlock: a
// league with no parent league). A fault takes it away for the session. [Views] LeagueLeaders.
internal static class CompLeaders
{
    private const string BlockName = "CompetitionResultsAndTableBlock";
    public static bool Wants(string nm) => nm == BlockName;
    private const string BoxClass = "background-color-global-lift-surface-soft";   // the league table's box (CompetitionsLeagueTableStagesTile_4x7_Template)

    // sizes in UI units: the space above the panel, the rule and the padding under it, caption, headings, rows
    private const float Above = 10f, Rule = 1f, PadTop = 6f, CapH = 16f, CapGap = 4f, HeadH = 18f, RowH = 20f, Below = 2f;
    private const float FixedH = Rule + PadTop + CapH + CapGap + HeadH;
    private const float MinW = 480f, ColGap = 24f, MeasW = 88f, ValW = 40f, PerChar = 6.6f;
    private const int MaxRows = 5, MinRows = 2, TipTop = 5;
    // 0.10.8 (Nathan 21 Dec 22:59, "the small player image shown on the player row"): picture and hover icon before the
    // name; the tight size, as the rows are 20 high
    private const float Face = FaceSize.Tiny;
    private static readonly float Who = FaceSize.RowRoom(Face);

    private static VisualElement _block, _col, _box, _root, _body;
    private static TypedValue _comp;
    private static string _compName, _checkedSig;   // FM's name for the page's competition (null until it answers); what was last compared
    private static int _notes, _changeNotes, _state, _gen, _rows;   // _state: 0 to ask, 1 asked, -2 no competition (nothing more until the block goes)
    private static bool _ours, _broken, _shown, _hidden, _waitSaid, _roomSaid, _emptySaid;
    private static float _next, _since, _askedAt, _recheckAt;
    private static Rect _rect;
    private static string _builtSig;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();

    private static void Note(string s) { if (_notes++ < 20) Out.Line("compleaders: " + s); }

    // From the census walk: FM's league table block, taken only where it sits in the Overview's #LeagueTable column.
    public static void Notice(VisualElement block)
    {
        if (_broken) return;
        if (_block != null && _block.Pointer == block.Pointer && _block.panel != null) return;
        var col = block.hierarchy.parent;
        if (col == null || col.name != "LeagueTable") return;
        var row = col.hierarchy.parent;
        if (row == null || row.name != "ActiveNoParent") return;
        Drop();
        _block = block; _col = col;
        _since = Time.realtimeSinceStartup;
        _next = 0;
    }

    private static void Drop()
    {
        Fm.Release(Handles);
        try { _root?.RemoveFromHierarchy(); } catch { }
        _block = _col = _box = _root = _body = null;
        _comp = null; _compName = _checkedSig = null; _gen++;
        _state = 0; _rows = 0; _ours = false;
        _shown = _hidden = _waitSaid = _roomSaid = _emptySaid = false;
        _rect = default; _builtSig = null;
    }

    public static void Tick(float now)
    {
        if (_block == null) return;
        try
        {
            if (_block.panel == null) { Drop(); return; }
            if (now < _next) return;
            _next = now + 0.25f;
            if (_state == -2) return;
            if (_root != null && _root.panel == null) { var b = _block; var c = _col; Drop(); _block = b; _col = c; _since = now; return; }
            if (!Ours(now)) { Hide(); return; }
            if (!Place()) return;
            Build(now);
        }
        catch (Exception e)
        {
            _broken = true;
            try { _root?.RemoveFromHierarchy(); } catch { }
            Fm.Release(Handles);
            _block = null;
            Out.Line("compleaders: off for this session: " + Hover.FirstLine(e.Message));
        }
    }

    private static void Hide()
    {
        if (_root != null && _shown && !_hidden) { _hidden = true; _root.style.display = DisplayStyle.None; }
    }

    // The page's competition, asked once and looked at again every 2 s (FM may show another competition in the same
    // block): true while it is the league Outlier read.
    private static bool Ours(float now)
    {
        if (_state == 0)
        {
            var comp = Fm.Context(_col, "comp", out var where, true);
            if (comp == null)
            {
                if (now - _since > 5f) { Note("no competition above the league table: nothing shown"); _state = -2; }
                return false;
            }
            Listen(comp, now);
            _state = 1;
            Note($"competition from {where}: its name asked");
            return false;
        }
        if (now >= _recheckAt)
        {
            _recheckAt = now + 2f;
            var c = Fm.Context(_col, "comp", out _, true);
            if (c != null && !Same(c, _comp))
            {
                if (_changeNotes++ < 3) Note("the page's competition changed: its name asked again");
                Listen(c, now);
            }
        }
        if (_compName == null)
        {
            if (now - _askedAt > 5f) { Note("FM gave no name for the page's competition: nothing shown"); _state = -2; }
            return false;
        }
        if (!League.Ready || string.IsNullOrEmpty(League.Competition))
        {
            if (!_waitSaid && now - _since > 3f) { _waitSaid = true; Note($"{_compName}: waiting for Outlier's league read"); }
            return false;
        }
        string sig = _compName + "\n" + League.Competition;
        if (sig != _checkedSig)
        {
            _checkedSig = sig;
            _ours = LeagueLeaders.SameCompetition(_compName, League.Competition);
            Note(_ours ? $"{_compName}: the league Outlier read, leaders shown where there is room"
                       : $"{_compName} is not the league Outlier read ({League.Competition}): FM's page as it is");
        }
        return _ours;
    }

    // The competition's name, every answer taken (one can come as null first); an answer for a competition no longer
    // listened to is dropped.
    private static void Listen(TypedValue comp, float now)
    {
        Fm.Release(Handles);
        _comp = comp; _askedAt = now; _recheckAt = now + 2f;
        int gen = ++_gen;
        Handles.Add(Fm.Request(comp, "Name", v =>
        {
            if (v == null || gen != _gen) return;
            try { string n = Fm.Text(v.AsString() ?? ""); if (n != "") _compName = n; } catch { }
        }));
    }

    private static bool Same(TypedValue a, TypedValue b)
    {
        if (a == null || b == null) return false;
        try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; }
    }

    // ---- placing -------------------------------------------------------------------------------------------------------

    // The space under the league table's box, down to the foot of FM's column; the panel kept on it (FM lays the page out
    // after it opens, and again at a resize or when the table changes).
    private static bool Place()
    {
        if (_box == null || _box.panel == null) _box = FindBox(_block);
        if (_box == null)
        {
            if (!_roomSaid && Time.realtimeSinceStartup - _since > 3f) { _roomSaid = true; Note("no league table box under the block: nothing shown"); }
            Hide();
            return false;
        }
        Rect cb = _col.worldBound, bb = _box.worldBound;
        if (float.IsNaN(cb.height) || float.IsNaN(bb.height) || bb.width < 100f) return false;
        float top = bb.yMax + Above, height = cb.yMax - top - Below, width = bb.width;
        int rows = LeagueLeaders.RowsFit(height, FixedH, RowH, MaxRows);
        if (width < MinW || rows < MinRows)
        {
            if (!_roomSaid) { _roomSaid = true; Note($"no room under the table ({width:0} x {height:0}, {rows} rows): nothing shown"); }
            Hide();
            return false;
        }
        var lp = _col.WorldToLocal(new Vector2(bb.xMin, top));
        var rect = new Rect(lp.x, lp.y, width, height);
        if (_root == null) Mount();
        if (_hidden) { _hidden = false; _root.style.display = DisplayStyle.Flex; }
        if (rect != _rect)
        {
            _rect = rect;
            _root.style.left = rect.x; _root.style.top = rect.y; _root.style.width = rect.width; _root.style.height = rect.height;
            Note($"placed at {rect.x:0},{rect.y:0} {rect.width:0}x{rect.height:0} under the table, {rows} rows");
        }
        _rows = rows;
        return true;
    }

    private static VisualElement FindBox(VisualElement from)
    {
        var q = new Queue<(VisualElement E, int D)>();
        q.Enqueue((from, 0));
        while (q.Count > 0)
        {
            var (e, d) = q.Dequeue();
            if (e != from && e.ClassListContains(BoxClass) && e.resolvedStyle.display != DisplayStyle.None) return e;
            if (d >= 10) continue;
            for (int i = 0; i < e.hierarchy.childCount; i++) { var c = e.hierarchy[i]; if (c != null) q.Enqueue((c, d + 1)); }
        }
        return null;
    }

    private static void Mount()
    {
        _root = new VisualElement { name = "olr-comp-leaders" };
        var s = _root.style;
        s.position = Position.Absolute;
        s.borderTopWidth = Rule; s.borderTopColor = Line;   // a light rule, no box
        s.paddingTop = PadTop;
        s.overflow = Overflow.Hidden;
        s.display = DisplayStyle.None;   // until built
        _body = new VisualElement();
        _body.style.flexGrow = 1;
        _root.Add(_body);
        _col.hierarchy.Add(_root);
    }

    // ---- drawing -------------------------------------------------------------------------------------------------------

    private static void Build(float now)
    {
        float tableW = (_rect.width - ColGap) / 2f;
        string sig = $"{League.Reads}|{_rows}|{Mathf.RoundToInt(tableW)}|{ClubTint.Version}|{Squad.Players.Count}";
        if (sig == _builtSig) return;
        if (!Idle.Take(now, out _)) return;   // built in a frame with room for it (Idle: none while FM is busy)
        _builtSig = sig;

        int nm = League.Measures.Length, minI = nm + 1;
        var players = new List<LeagueLeaders.Player>();
        foreach (var list in League.ByTeam.Values)
            foreach (var k in list)
                if (k?.Values != null && k.Values.Length > minI)
                    players.Add(new LeagueLeaders.Player { Name = k.Name ?? "", Team = k.Team ?? "", Values = k.Values, Tag = k });
        var ball = Boards(LeagueLeaders.WithBall, players, minI);
        var off = Boards(LeagueLeaders.WithoutBall, players, minI);
        if (ball.Concat(off).All(x => x.Top.Count == 0))
        {
            // early in a season no one has the minutes: FM's page as it is
            if (_root != null) { _root.style.display = DisplayStyle.None; _shown = false; }
            if (!_emptySaid) { _emptySaid = true; Note($"no player of {players.Count} has {League.MinMinutes}+ minutes and a figure yet: nothing shown"); }
            return;
        }
        var own = new HashSet<string>(Squad.Players.Select(p => p.Name).Where(n => !string.IsNullOrEmpty(n)));
        float nameW = tableW - MeasW - ValW - Who - 8f;

        _body.Clear();
        var cap = KeyFindings.Row(_body);
        cap.style.height = CapH; cap.style.alignItems = Align.Center; cap.style.marginBottom = CapGap; cap.style.flexShrink = 0;
        var t = Lbl(cap, "LEAGUE LEADERS PER 90", 11.5f, Muted, true);
        t.style.letterSpacing = 1.1f; t.style.flexGrow = 1;
        Lbl(cap, $"Players with {League.MinMinutes}+ minutes \u00b7 hover a row for the top {TipTop}", 11, Muted);

        var cols = KeyFindings.Row(_body);
        cols.style.flexShrink = 0;
        var left = Col(cols); left.style.marginRight = ColGap;
        var right = Col(cols);
        var shown = new List<string>();
        Table(left, "WITH THE BALL", ball, own, nameW, shown);
        Table(right, "WITHOUT THE BALL", off, own, nameW, shown);

        if (!_shown) { _shown = true; _root.style.display = DisplayStyle.Flex; Fade.Reveal(_root, 0.16f); }
        Note($"built from {players.Count} players, {_rows} rows a table: {string.Join(", ", shown)}");
    }

    // A table's rows: the first _rows measures the league read has, each with its top TipTop.
    private static List<(string Label, int Mi, List<LeagueLeaders.Player> Top)> Boards((string Label, string Key)[] defs,
        List<LeagueLeaders.Player> players, int minI)
    {
        var r = new List<(string, int, List<LeagueLeaders.Player>)>();
        foreach (var (label, key) in defs)
        {
            if (r.Count >= _rows) break;
            int mi = Array.FindIndex(League.Measures, m => m.Key == key);
            if (mi < 0) { Note($"no measure '{key}' in the league read: row left out"); continue; }
            r.Add((label, mi, LeagueLeaders.Top(players, mi, minI, League.MinMinutes, TipTop)));
        }
        return r;
    }

    private static VisualElement Col(VisualElement parent)
    {
        var c = new VisualElement();
        c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 200;
        parent.Add(c);
        return c;
    }

    private static void Table(VisualElement parent, string title, List<(string Label, int Mi, List<LeagueLeaders.Player> Top)> boards,
        HashSet<string> own, float nameW, List<string> shown)
    {
        var head = KeyFindings.Row(parent);
        head.style.height = HeadH; head.style.alignItems = Align.Center; head.style.flexShrink = 0;
        head.style.borderBottomWidth = 1; head.style.borderBottomColor = Line;
        HeadCell(head, title, 0, false);
        HeadCell(head, "/90", ValW, true);
        foreach (var (label, mi, top) in boards)
        {
            var r = KeyFindings.Row(parent);
            r.style.height = RowH; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = RowLine;
            r.pickingMode = PickingMode.Position;
            Lbl(Cell(r, MeasW, false), label, 12, Soft);
            var lc = Cell(r, 0, false);
            VisualElement icon = null;
            if (top.Count == 0)
            {
                Lbl(lc, "No one yet", 12, Muted);
                Lbl(Cell(r, ValW, true), "-", 12.5f, Muted);
            }
            else
            {
                var lead = top[0];
                icon = Icon(lc, lead.Tag as League.Known, label, mi, top);
                bool mine = own.Contains(lead.Name);   // the managed club's player: in its colour, as Outlier marks ours
                Fill(Lbl(lc, LeagueLeaders.Fit(lead.Name, nameW, PerChar), 12.5f, mine ? ClubTint.Ours.Ink : Text));
                Lbl(Cell(r, ValW, true), LeagueLeaders.Rate(lead.Values[mi]), 12.5f, Text, true);
                shown.Add($"{label} {lead.Name} {LeagueLeaders.Rate(lead.Values[mi])}");
            }
            var l0 = label; var t0 = top; var m0 = mi; var ic = icon;
            // the row's tip, but not over the icon (FM's player card is there)
            Tip.Add(r, (lp, __) =>
            {
                if (ic != null && ic.worldBound.Contains(r.LocalToWorld(lp))) return null;
                return BoardTip(l0, m0, t0);
            });
        }
    }

    private static VisualElement Icon(VisualElement cell, League.Known k, string label, int mi, List<LeagueLeaders.Player> top)
    {
        Il2CppSystem.Object obj = null;
        try { obj = k?.Src?.Get(); } catch { }
        VisualElement h = null;
        if (obj != null) h = PlayerIcon.For(cell, obj, () => BoardTip(label, mi, top), Face, Faces.Id(null, k.Name));
        if (h != null) return h;
        var gap = new VisualElement();   // no FM player: the names still line up
        gap.style.width = Who; gap.style.flexShrink = 0;
        cell.Add(gap);
        return null;
    }

    private static void HeadCell(VisualElement row, string text, float w, bool right)
    {
        var c = Cell(row, w, right);
        var l = Lbl(c, text, 10, Muted, true);
        l.style.letterSpacing = 0.6f;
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

    private static Tip.Info BoardTip(string label, int mi, List<LeagueLeaders.Player> top)
    {
        var i = new Tip.Info { Title = label + " a 90 \u00b7 league leaders", Accent = Hex(0x9DB9DA) };
        int minI = League.Measures.Length + 1;
        for (int k = 0; k < top.Count; k++)
        {
            var p = top[k];
            string team = string.IsNullOrEmpty(p.Team) ? "" : $" ({p.Team})";
            string mins = $"{(int)p.Values[minI]}'";
            i.Row($"{k + 1}. {p.Name}{team}", $"{LeagueLeaders.Rate(p.Values[mi])}  \u00b7  {mins}");
        }
        if (top.Count == 0) i.Row("No one yet", $"under {League.MinMinutes} minutes or no figure");
        i.Note = $"FM's figures a 90 minutes, players with {League.MinMinutes}+ minutes, from Outlier's read of the {League.Competition}";
        return i;
    }
}
