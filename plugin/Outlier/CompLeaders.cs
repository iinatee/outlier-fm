using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    // 0.10.13 (Nathan 21 Dec 23:56 on 0.10.12, "Nice, stuttery load"; his log: the block seen 0.27 s after the page
    // opened, the panel made in one 4.1 ms frame 0.25 s later, then each leader's picture popping in on its own over the
    // next second): the ranking is made once a league read, a measure a frame, as soon as any competition block is seen
    // (so it is ready before FM names the competition); the panel's elements are made a few rows a frame within Idle's
    // budget, out of sight but laid out (so the leaders' pictures are already being fetched); and it fades in once,
    // whole, when every leader's picture is in or PicWait after it was made. A later rebuild (a new league read, the
    // room changing) is made hidden beside the one on screen and swapped in when done.
    private const float PicWait = 1.0f;
    private static string _wantSig;                 // what the content being made (or on screen) is for
    private static VisualElement _making;           // content being made, out of sight until done
    private static readonly Queue<Action> Steps = new();
    private static readonly List<VisualElement> Pics = new();   // the leaders' pictures still to come in, first showing only
    private static readonly List<string> Made = new();          // for the log line
    private static float _madeAt = -1f;
    private static int _madePlayers;
    // the ranking: each measure's top TipTop, made once a league read (Reads), kept across visits
    private static int _rankedReads = -1, _rankingReads = -1, _rankAt, _rankedPlayers;
    private static List<LeagueLeaders.Player> _pool;
    private static readonly Dictionary<string, (int Mi, List<LeagueLeaders.Player> Top)> Ranked = new();
    private static readonly HashSet<string> MissingSaid = new();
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
        _wantSig = null; _making = null; Steps.Clear(); Pics.Clear(); Made.Clear(); _madeAt = -1f;
    }

    public static void Tick(float now)
    {
        if (_block == null) return;
        try
        {
            if (_block.panel == null) { Drop(); return; }
            if (now < _next) return;
            _next = now + (!_shown && _state >= 0 && now - _since < 2f ? 0.03f : 0.25f);   // 0.10.15: often while the page is new
            if (_state == -2) return;
            if (_root != null && _root.panel == null) { var b = _block; var c = _col; Drop(); _block = b; _col = c; _since = now; return; }
            bool ours = Ours(now);
            // 0.10.13: the ranking, in frames of its own, while FM is still naming the competition
            bool ranking = RankStep(now);
            if (!ours)
            {
                Hide();
                if (ranking) _next = now;
                else if (_state == 1 && _compName == null) _next = now + 0.05f;   // FM's answer is a frame or two away
                return;
            }
            if (!Place()) return;
            if (Build(now) || ranking) _next = now;   // being made, or waiting for its pictures: looked at again next frame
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
        // 0.10.13: laid out but out of sight until made whole (visibility, not display: a hidden element is never laid
        // out, so its pictures would not be fetched; an invisible one is not picked, so no tip shows meanwhile)
        s.visibility = Visibility.Hidden;
        _body = null;
        _col.hierarchy.Add(_root);
    }

    // ---- drawing -------------------------------------------------------------------------------------------------------

    // The ranking, a step a frame (Idle's budget): the league's players with a figure, then one measure a step. True
    // while it is under way (Tick comes back next frame).
    private static bool RankStep(float now)
    {
        if (!League.Ready || _rankedReads == League.Reads) return false;
        if (!Idle.Take(now, out long until)) return true;
        if (_rankingReads != League.Reads || _pool == null)
        {
            _rankingReads = League.Reads; _rankAt = 0; Ranked.Clear();
            int minI0 = League.Measures.Length + 1;
            _pool = new List<LeagueLeaders.Player>();
            foreach (var list in League.ByTeam.Values)
                foreach (var k in list)
                    if (k?.Values != null && k.Values.Length > minI0)
                        _pool.Add(new LeagueLeaders.Player { Name = k.Name ?? "", Team = k.Team ?? "", Values = k.Values, Tag = k });
            return true;
        }
        int minI = League.Measures.Length + 1, n = LeagueLeaders.WithBall.Length + LeagueLeaders.WithoutBall.Length;
        do
        {
            var key = _rankAt < LeagueLeaders.WithBall.Length ? LeagueLeaders.WithBall[_rankAt].Key : LeagueLeaders.WithoutBall[_rankAt - LeagueLeaders.WithBall.Length].Key;
            int mi = Array.FindIndex(League.Measures, m => m.Key == key);
            if (mi >= 0) Ranked[key] = (mi, LeagueLeaders.Top(_pool, mi, minI, League.MinMinutes, TipTop));
            _rankAt++;
        } while (_rankAt < n && Stopwatch.GetTimestamp() < until);
        if (_rankAt < n) return true;
        _rankedPlayers = _pool.Count;
        _pool = null;
        _rankedReads = League.Reads;
        return true;
    }

    // The same ranking for the competition's page as Outlier draws it whole (CompSite): the best at each measure, once the league has been read
    // and ranked; null until then.
    internal static List<(string Label, float Value, League.Known Who)> Firsts(bool withBall, float now)
    {
        if (!League.Ready) return null;
        RankStep(now);
        if (_rankedReads != League.Reads) return null;
        var o = new List<(string, float, League.Known)>();
        foreach (var (label, key) in withBall ? LeagueLeaders.WithBall : LeagueLeaders.WithoutBall)
            if (Ranked.TryGetValue(key, out var r) && r.Top.Count > 0 && r.Top[0].Tag is League.Known k) o.Add((label, r.Top[0].Values[r.Mi], k));
        return o;
    }

    // The five best at each measure, by its key (ContinueCard); null until the league has been ranked
    internal static List<(string Key, List<(League.Known Who, float Value)> Rows)> Tops(float now)
    {
        if (!League.Ready) return null;
        RankStep(now);
        if (_rankedReads != League.Reads) return null;
        var o = new List<(string, List<(League.Known, float)>)>();
        foreach (var (_, key) in LeagueLeaders.WithBall.Concat(LeagueLeaders.WithoutBall))
            if (Ranked.TryGetValue(key, out var r)) o.Add((key, r.Top.Take(5).Where(p => p.Tag is League.Known).Select(p => ((League.Known)p.Tag, p.Values[r.Mi])).ToList()));
        return o;
    }

    // True while the panel is being made or waits for its pictures.
    private static bool Build(float now)
    {
        float tableW = (_rect.width - ColGap) / 2f;
        string sig = $"{League.Reads}|{_rows}|{Mathf.RoundToInt(tableW)}|{ClubTint.Version}|{Squad.Players.Count}";
        if (sig != _wantSig)
        {
            Abandon();   // half-made for what was wanted before: let go
            _wantSig = sig;
        }
        if (sig == _builtSig) return false;
        if (_rankedReads != League.Reads) return true;   // RankStep is on it
        if (_making == null)
        {
            if (!Idle.Take(now, out _)) return true;
            return Begin(tableW);
        }
        if (Steps.Count > 0)
        {
            if (!Idle.Take(now, out long until)) return true;
            do Steps.Dequeue()(); while (Steps.Count > 0 && Stopwatch.GetTimestamp() < until);
            if (Steps.Count == 0) _madeAt = now;
            return true;
        }
        // made: the first showing waits for the leaders' pictures (being fetched as it is laid out) up to PicWait
        if (!_shown && !PicsIn() && now - _madeAt < PicWait) return true;
        Show(now);
        return false;
    }

    private static void Abandon()
    {
        Steps.Clear(); Pics.Clear(); Made.Clear();
        if (_making != null) { try { _making.RemoveFromHierarchy(); } catch { } _making = null; }
    }

    // The content's steps: caption, the two tables' headings, then a row a step. Nothing when no one has the minutes.
    private static bool Begin(float tableW)
    {
        var ball = Boards(LeagueLeaders.WithBall);
        var off = Boards(LeagueLeaders.WithoutBall);
        if (ball.Concat(off).All(x => x.Top.Count == 0))
        {
            // early in a season no one has the minutes: FM's page as it is
            if (_body != null) { try { _body.RemoveFromHierarchy(); } catch { } _body = null; }
            _root.style.visibility = Visibility.Hidden; _shown = false;
            _builtSig = _wantSig;
            if (!_emptySaid) { _emptySaid = true; Note($"no player of {_rankedPlayers} has {League.MinMinutes}+ minutes and a figure yet: nothing shown"); }
            return false;
        }
        var own = new HashSet<string>(Squad.Players.Select(p => p.Name).Where(n => !string.IsNullOrEmpty(n)));
        float nameW = tableW - MeasW - ValW - Who - 8f;
        var c = new VisualElement();
        c.style.flexGrow = 1;
        if (_shown) c.style.display = DisplayStyle.None;   // the panel on screen stays as it is until this one is whole
        _root.Add(c);
        _making = c;
        _madePlayers = _rankedPlayers;
        Pics.Clear(); Made.Clear();
        VisualElement left = null, right = null;
        Steps.Enqueue(() => Caption(c));
        Steps.Enqueue(() =>
        {
            var cols = KeyFindings.Row(c);
            cols.style.flexShrink = 0;
            left = Col(cols); left.style.marginRight = ColGap;
            right = Col(cols);
            Head(left, "IN POSSESSION");
            Head(right, "OUT OF POSSESSION");
        });
        foreach (var b in ball) { var b0 = b; Steps.Enqueue(() => BoardRow(left, b0, own, nameW)); }
        foreach (var b in off) { var b0 = b; Steps.Enqueue(() => BoardRow(right, b0, own, nameW)); }
        return true;
    }

    private static bool PicsIn()
    {
        // a picture is in once Faces has put the image in (its stand-in head and shoulders are two children)
        foreach (var p in Pics) { try { if (p.panel != null && p.hierarchy.childCount > 0) return false; } catch { } }
        return true;
    }

    private static void Show(float now)
    {
        var old = _body;
        _body = _making; _making = null;
        _builtSig = _wantSig;
        if (old != null) { try { old.RemoveFromHierarchy(); } catch { } }
        _body.style.display = StyleKeyword.Null;
        int waiting = 0;
        foreach (var p in Pics) { try { if (p.panel != null && p.hierarchy.childCount > 0) waiting++; } catch { } }
        string pics = Pics.Count == 0 ? "" : waiting == 0 ? $"; {Pics.Count} pictures in" : $"; {Pics.Count - waiting} of {Pics.Count} pictures in after {PicWait:0.0} s";
        if (!_shown)
        {
            _shown = true;
            _root.style.visibility = StyleKeyword.Null;
            Fade.Reveal(_root, 0.2f);
            Note($"shown {(now - _since) * 1000f:0} ms after the block was seen{pics}");
        }
        Pics.Clear();
        Note($"built from {_madePlayers} players, {_rows} rows a table: {string.Join(", ", Made)}");
        Made.Clear();
    }

    // A table's rows: the first _rows measures the league read has, each with its top TipTop (from the ranking).
    private static List<(string Label, int Mi, List<LeagueLeaders.Player> Top)> Boards((string Label, string Key)[] defs)
    {
        var r = new List<(string, int, List<LeagueLeaders.Player>)>();
        foreach (var (label, key) in defs)
        {
            if (r.Count >= _rows) break;
            if (!Ranked.TryGetValue(key, out var x)) { if (MissingSaid.Add(key)) Note($"no measure '{key}' in the league read: row left out"); continue; }
            r.Add((label, x.Mi, x.Top));
        }
        return r;
    }

    private static void Caption(VisualElement c)
    {
        var cap = KeyFindings.Row(c);
        cap.style.height = CapH; cap.style.alignItems = Align.Center; cap.style.marginBottom = CapGap; cap.style.flexShrink = 0;
        var t = Lbl(cap, "LEAGUE LEADERS PER 90", 11.5f, Muted, true);
        t.style.letterSpacing = 1.1f; t.style.flexGrow = 1;
        Lbl(cap, $"Players with {League.MinMinutes}+ minutes \u00b7 hover a row for the top {TipTop}", 11, Muted);
    }

    private static VisualElement Col(VisualElement parent)
    {
        var c = new VisualElement();
        c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 200;
        parent.Add(c);
        return c;
    }

    private static void Head(VisualElement parent, string title)
    {
        var head = KeyFindings.Row(parent);
        head.style.height = HeadH; head.style.alignItems = Align.Center; head.style.flexShrink = 0;
        head.style.borderBottomWidth = 1; head.style.borderBottomColor = Line;
        HeadCell(head, title, 0, false);
        HeadCell(head, "/90", ValW, true);
    }

    private static void BoardRow(VisualElement parent, (string Label, int Mi, List<LeagueLeaders.Player> Top) b, HashSet<string> own, float nameW)
    {
        var (label, mi, top) = b;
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
            Made.Add($"{label} {lead.Name} {LeagueLeaders.Rate(lead.Values[mi])}");
        }
        var ic = icon;
        // the row's tip, but not over the icon (FM's player card is there)
        Tip.Add(r, (lp, __) =>
        {
            if (ic != null && ic.worldBound.Contains(r.LocalToWorld(lp))) return null;
            return BoardTip(label, mi, top);
        });
    }

    private static VisualElement Icon(VisualElement cell, League.Known k, string label, int mi, List<LeagueLeaders.Player> top)
    {
        Il2CppSystem.Object obj = null;
        try { obj = k?.Src?.Get(); } catch { }
        VisualElement h = null;
        int before = cell.hierarchy.childCount;
        if (obj != null) h = PlayerIcon.For(cell, obj, () => BoardTip(label, mi, top), Face, Faces.Id(null, k.Name));
        // the picture Faces put first in the cell: the first showing waits for it (PicsIn)
        if (!_shown && cell.hierarchy.childCount > before)
        {
            var f = cell.hierarchy[before];
            if (f != null && f.name == "olr-face") Pics.Add(f);
        }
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
