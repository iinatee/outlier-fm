using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// For the build after 0.14 (owner 23 Dec 14:26, "Build as drawn": Fm Skin/screens/competitions/tables-v1): Competition > Stages, any league's
// or cup's. CompTablePlan says what goes where, ClubView draws it. Here: what is asked of FM, and when.
//
//  * FM's own page stays. Its tile with the table (#StagesBlock) is made as wide as drawn, the tiles beside it are put out of sight, and the
//    room they had has Outlier's two lists. FM's four drop-downs are FM's own and stay where they are.
//  * Under them stands Outlier's table in the place of FM's, where what is chosen there is a table: FM's own view number 0 to 3 (overall, home,
//    away...) of a stage of FM's kind 2 with 40 teams at the most. Rounds of ties, the cup's tree, groups, FM's xG table, its last matches and its
//    prediction stay FM's, in the same tile: FM's part comes back at once, whatever is chosen.
//  * What is chosen is heard from FM's own names for it (selectedstage, selectedstageview), as FM's table hears it.
//  * Expected goals and possession: FM's team statistics of that very stage, by FM's number for it (what its Stats page asks with). They stand
//    only on the whole table of this season, and only if FM's teams are the table's: else the columns are left out.
// Read only. [Views] LeagueTables. Log: "comptable:".
internal static class CompTable
{
    private const string Part = "comptable", Block = "BindingExpect_StagesBlock";
    private const float HoldCap = 1.2f, FirstAt = 0.2f, DataBy = 0.6f, StageBy = 1.2f, Cap = 2f, Gone = 20f, Pause = 0.12f, Every = 0.25f;
    private const int Kept = 6, Days = 4, CupDays = 8, Enough = 90, Round = -1;      // Round: FM's number of the view that is a cup's round of ties

    // A table: one stage in one view
    private sealed class Reading
    {
        public readonly TableFacts T = new();
        public readonly ClubAsk A = new(Part);
        public TypedValue Stage, Comp; public int View, Type = -1, Index = -3;    // Index: FM's number of the stage for its statistics; -3 not known yet, -2 there is none
        public float From; public bool Final, This, Rows;
        public string Name = "";
        public readonly List<(string Name, int Index)[]> Stages = new();
        public readonly Dictionary<CompRow, string> Forms = new();
        public readonly Dictionary<int, List<(Named Who, double Value)>> Figures = new();
        public readonly HashSet<int> FiguresIn = new(), Added = new();
        public readonly List<CompSite.Tie> Ties = new(); public string Entry = ""; public bool Enters;   // of a round of ties (view -1)
        public bool Cup => View == Round;
        public ClubAsk.Place At; public readonly List<ClubAsk.Place> More = new();
        public void End() => A.End();
    }
    // The matches beside it: the competition's own, whatever is chosen
    private sealed class Matches
    {
        public readonly ClubAsk A = new(Part);
        public TypedValue Comp; public float From; public bool Final;
        public readonly List<List<CompGame>> Lists = new(); public bool In;
        public readonly List<ClubAsk.Place> At = new();
        public bool Far; public readonly List<Action> On = new(); public readonly List<string> Said = new();   // Far: a cup's rounds are weeks apart; On: where the days stopped
    }

    private static readonly ClubWatch Watch = new("ElementBindingRoot", "comp", Block, Ours);
    private static VisualElement _block, _card, _tile, _grid, _head, _body, _under, _side, _left, _inner;
    private static ClubView _table, _lists;
    private static readonly List<(VisualElement E, StyleEnum<DisplayStyle> Was)> Hidden = new();
    private static readonly List<Action> Back = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Heard = new();
    private static readonly List<Reading> Seen = new();
    private static Reading _r, _next;
    private static Matches _m, _mNext;
    private static TypedValue _stage, _comp; private static double _view = double.NaN, _year = double.NaN, _thisYear = double.NaN; private static bool _nations, _changed;
    private static string _yearSaid = "", _firstYear = "";
    private static bool _broken, _held, _ours, _shown, _stale, _mine;     // _mine: Outlier's table stands in FM's place
    private static float _openedAt, _look, _goneAt = -1f, _drawnAt, _changedAt, _w, _h, _k = 1;
    private static int _built = -1, _builtM = -1, _faults, _notes, _pages, _moved, _said;

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    internal static bool Wants(string name) => name == Block;
    private static bool Wanted => !_broken && Settings.On("LeagueTables") && !Settings.PartOff(Part) && !MatchMode.Live;

    // FM's block of a competition's Stages page: a tile of FM's grid, on a page of its own
    private static bool Ours(VisualElement block) => TileOf(block) != null && ClubStage.CardOf(block) != null && Card(block);
    private static bool Card(VisualElement e) { int up = 0; for (; e != null && up++ < 40; e = e.hierarchy.parent) if (e.ClassListContains("stages-card")) return true; return false; }
    private static VisualElement TileOf(VisualElement block)
    {
        int up = 0;
        for (var e = block; e != null && up++ < 24; e = e.hierarchy.parent) if (e.hierarchy.parent?.name == "GridLayoutElementContent") return e;
        return null;
    }

    // Fade's hook for every screen FM opens. True: held out of sight until the table is there.
    public static bool Opened(VisualElement element)
    {
        if (element == null || !Wanted) return false;
        _held = _ours = false;
        if (Watch.Opened(element, el => { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); }) is { } p) { _ours = true; Notice(p); }
        return _held;
    }
    private static bool Ready() => _broken || _shown || (_ours ? _block == null : !Watch.Waiting);

    public static void Notice(VisualElement block)
    {
        if (block == null || !Wanted || _left != null && _left.Pointer == block.Pointer && _left.panel != null || _block != null && _block.Pointer == block.Pointer) return;
        if (!Ours(block)) return;
        Drop();
        _block = block; _left = null; _openedAt = Time.realtimeSinceStartup; _shown = false;
    }

    // ---- FM's page and back ----------------------------------------------------------------------------------------------------------------------

    private static void Drop()
    {
        Look_.Pick.Open = _again = false;
        PageStay.Loses(_card);
        foreach (var b in Back) try { b(); } catch { }
        Back.Clear();
        foreach (var (e, was) in Hidden) try { e.style.display = was; } catch { }
        Hidden.Clear();
        try { _table?.Dispose(); } catch { }
        try { _lists?.Dispose(); } catch { }
        foreach (var e in new[] { _under, _side }) try { e?.RemoveFromHierarchy(); } catch { }
        if (Heard.Count > 0) Fm.Release(Heard);
        _next?.End(); _r?.End(); _m?.A.End(); _mNext?.A.End();
        _next = _r = null; _m = _mNext = null; _table = _lists = null;
        _block = _card = _tile = _grid = _head = _body = _under = _side = _inner = null;
        _stage = _comp = null; _view = _year = _thisYear = double.NaN; _nations = _changed = _mine = _shown = _stale = false; _yearSaid = _firstYear = "";
        _goneAt = -1f; _built = _builtM = -1; _moved = _heard = _starts = 0; _tw = _th = 0;
    }
    private static void LeaveToFm(string why) { var b = _block; Drop(); _left = b; Note(why); }
    public static void NewSave() { Drop(); Watch.Drop(); Seen.Clear(); _left = null; }
    public static void Stale() { _stale = true; }

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { _ours = true; Notice(p); }
            if (_block == null) return;
            if (_under == null) Mount(now);
            if (_under != null) { Live(now); MatchLink.Look(now); }
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            string said = $"{(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}";
            if (_r != null) Seen.Remove(_r);
            try { LeaveToFm(said); } catch { }
        }
    }

    // Where an element stands in one it is in, by FM's layout
    private static Vector2 In(VisualElement e, VisualElement top)
    {
        var at = Vector2.zero;
        for (; e != null && e.Pointer != top.Pointer; e = e.hierarchy.parent) at += e.layout.position;
        return at;
    }

    private static void Mount(float now)
    {
        if (_block.panel == null) { if (now - _openedAt > 2f) Drop(); return; }
        _card = ClubStage.CardOf(_block); _tile = TileOf(_block); _grid = _tile?.hierarchy.parent;
        if (_card == null || _grid == null) { LeaveToFm("FM's page is not made as expected: left as it is"); return; }
        if (!ClubStage.Room(_card, CompTablePlan.MinW, CompTablePlan.MinH, out _w, out _h, out _k)) { if (now - _openedAt > 3f) LeaveToFm("FM's page has no size: left as it is"); return; }
        if (!CompTablePlan.Fits(_w, _h)) { if (now - _openedAt > 0.1f) LeaveToFm($"the page is {_w:0} x {_h:0}, Outlier's needs {CompTablePlan.MinW:0} x {CompTablePlan.MinH:0}: FM's shown"); return; }
        var body = _block.Q("BodyState", (string)null); _head = body?.Q("header", (string)null)?.hierarchy.parent;
        if (_head == null || body.hierarchy.childCount != 2 || _head.hierarchy.parent?.Pointer != body.Pointer)
        {
            // FM makes this side of its switch only for a competition with stages
            if (now - _openedAt > StageBy) LeaveToFm("FM shows no stages here: its page left as it is");
            return;
        }
        if (!ClubOurs.Who(now)) return;
        _body = body.hierarchy[1];
        _inner = null;
        for (var e = _block; e != null && e.Pointer != _tile.Pointer; e = e.hierarchy.parent) if (e.hierarchy.parent?.Pointer == _tile.Pointer) _inner = e;
        if (_body.Pointer == _head.Pointer) { LeaveToFm("FM's drop-downs stand under its table: left as it is"); return; }
        BlackBox.Made("comptable");
        // FM's frame round the table and its drop-downs, in the colour of Outlier's
        var ground = body.style.backgroundColor;
        Back.Add(() => body.style.backgroundColor = ground);
        body.style.backgroundColor = Hex(Sheet.Tile);
        Wide();
        _under = Host("olr-comptable", body); _table = new ClubView("olr-comptable-view", "comptable", Clicked) { Small = _k }; _under.Add(_table.Root);
        _side = Host("olr-comptable-side", _card); _lists = new ClubView("olr-comptable-lists", Part, Clicked) { Small = _k }; _side.Add(_lists.Root);
        _under.style.display = DisplayStyle.None;
        Place();
        if (_block == null) return;   // left to FM: too little room
        Listen();
    }
    private static VisualElement Host(string name, VisualElement into)
    {
        var e = new VisualElement { name = name };
        e.style.position = Position.Absolute;
        ClubStage.Into(into, e);
        return e;
    }

    // FM's tile takes the width and height drawn. FM writes a tile's place on it, and does so again when the page changes: looked at as long as
    // the page is open (Place)
    private static void Wide()
    {
        var s = _tile.style;
        var (left, top, width, height, minW, minH, maxW, maxH, right, bottom) = (s.left, s.top, s.width, s.height, s.minWidth, s.minHeight, s.maxWidth, s.maxHeight, s.right, s.bottom);
        Back.Add(() => { s.left = left; s.top = top; s.width = width; s.height = height; s.minWidth = minW; s.minHeight = minH; s.maxWidth = maxW; s.maxHeight = maxH; s.right = right; s.bottom = bottom; });
        // what the tile holds has its size written on it as well (dump s41-stfx, 14 Dec)
        if (_inner != null)
        {
            var e = _inner; var (iw, ih) = (e.style.width, e.style.height);
            Back.Add(() => { e.style.width = iw; e.style.height = ih; });
        }
        // the grid is only as wide as its own columns (20 on a cup's page): its tile must not be cut there
        var over = _grid.style.overflow; var grid = _grid;
        Back.Add(() => grid.style.overflow = over);
        _grid.style.overflow = Overflow.Visible;
    }

    private static bool Place()
    {
        for (int i = 0; i < _grid.hierarchy.childCount; i++)
        {
            var c = _grid.hierarchy[i];
            if (c.Pointer == _tile.Pointer || c.style.display.keyword == StyleKeyword.Undefined && c.style.display.value == DisplayStyle.None) continue;
            Hidden.Add((c, c.style.display));
            c.style.display = DisplayStyle.None;
        }
        var want = Small(CompTablePlan.Tile(_w, _h)); var side = Small(CompTablePlan.Beside(_w, _h));      // on the screen
        // what FM's page scrolls in may begin lower than the card, and nothing over its edge is drawn
        float x = want.X, y = want.Y, end = want.Y + want.H, to = want.X + want.W;
        for (var e = _grid.hierarchy.parent; e != null && e.Pointer != _card.Pointer; e = e.hierarchy.parent)
            if (e.TryCast<ScrollView>()?.contentViewport is { } port)
            {
                var p = In(port, _card);
                if (float.IsNaN(p.x) || port.layout.width < 100) return false;
                x = Math.Max(x, p.x); y = Math.Max(y, p.y); end = Math.Min(end, p.y + port.layout.height); to = Math.Min(to, p.x + port.layout.width);
                break;
            }
        if (end - y < (CompTablePlan.MinH - 40) * _k || to - x < CompTablePlan.MinW * 0.6f * _k) { LeaveToFm($"FM's page has room for {to - x:0} x {end - y:0} only: FM's shown"); return false; }
        var g = In(_grid, _card); var now = _tile.layout; var at = g + now.position; var held = _inner?.layout ?? now;
        if (Math.Abs(at.x - x) > 1 || Math.Abs(at.y - y) > 1 || Math.Abs(now.width - (to - x)) > 1 || Math.Abs(now.height - (end - y)) > 1 || Math.Abs(held.width - now.width) > 1 || Math.Abs(held.height - now.height) > 1)
        {
            if (++_moved > 60) { LeaveToFm("FM keeps putting its tile back: its page left as it is"); return false; }
            if (_moved == 1 && _pages < 4) Note($"FM's tile was at {at.x:0},{at.y:0} {now.width:0} x {now.height:0}, now {x:0},{y:0} {to - x:0} x {end - y:0}");
            var s = _tile.style;
            s.left = x - g.x; s.top = y - g.y; s.width = to - x; s.height = end - y; s.right = StyleKeyword.Auto; s.bottom = StyleKeyword.Auto;
            s.minWidth = to - x; s.maxWidth = to - x; s.minHeight = end - y; s.maxHeight = end - y;
            if (_inner != null) { _inner.style.width = to - x; _inner.style.height = end - y; }
        }
        var o = _side.style;
        o.left = side.X; o.top = y; o.width = side.W; o.height = end - y;
        _sideW = side.W; _sideH = end - y;
        return true;
    }
    private static float _sideW, _sideH, _tw, _th;             // on the screen
    private static (float X, float Y, float W, float H) Small((float X, float Y, float W, float H) q) => (q.X * _k, q.Y * _k, q.W * _k, q.H * _k);

    // The room under FM's drop-downs
    private static bool Room()
    {
        var frame = _head.hierarchy.parent.contentRect; float top = _head.layout.yMax;
        if (float.IsNaN(top) || float.IsNaN(frame.width) || frame.width < 1000 * _k || top < 20) return false;
        top = Math.Clamp((float)Math.Ceiling(top), 44, 90);
        float w = frame.width, h = frame.height - top;
        if (Math.Abs(w - _tw) < 0.5f && Math.Abs(h - _th) < 0.5f) return true;
        _tw = w; _th = h; _built = -1;
        var s = _under.style;
        s.left = 0; s.top = top; s.width = w; s.height = h;
        return true;
    }

    // ---- what is chosen in FM's drop-downs ---------------------------------------------------------------------------------------------------------

    private static int _heard, _starts; private static float _heardAt, _startAt;
    private static void New() { _changed = true; _changedAt = Time.realtimeSinceStartup; }
    private static void Listen()
    {
        _heard++; _heardAt = Time.realtimeSinceStartup;
        var scope = BindingUtils.GetViewKey(_head);
        if (!scope.IsValid()) { LeaveToFm("FM's drop-downs have no names to hear them by: its page left as it is"); return; }
        void On(string path, Action<TypedValue> sink)
        {
            try { Heard.Add(Fm.Within(scope, path, v => { if (_block != null) sink(v); })); }
            catch (Exception e) { Note($"{path} can't be heard: {Hover.FirstLine(e.Message)}"); }
        }
        On("comp", v => { if (v?.Get() == null || _comp != null && Same(_comp, v)) return; _comp = Fm.Rewrap(v); _firstYear = ""; New(); });
        On("selectedstage", v => { if (v?.Get() == null) { _stage = null; New(); return; } if (_stage != null && Same(_stage, v)) return; _stage = Fm.Rewrap(v); New(); });
        On("selectedstageview.PropertyValue", v => { double n = ClubAsk.Number(v); if (n.Equals(_view)) return; _view = n; New(); });
        On("selectedyear_dvp.PropertyValue", v => { double n = ClubAsk.Number(v); if (n.Equals(_year)) return; _year = n; New(); });
        On("selectedyear_dvp.DisplayValue", v => { string s = ClubAsk.Str(v); if (s == _yearSaid) return; _yearSaid = s; if (_firstYear == "") _firstYear = s; New(); });
        On("comp.CurrentYear", v => { double n = ClubAsk.Number(v); if (n.Equals(_thisYear)) return; _thisYear = n; New(); });
        On("comp.ShowTeamsNationsInStage", v => { bool b = ClubAsk.Yes(v); if (b == _nations) return; _nations = b; foreach (var r in new[] { _r, _next }) if (r != null) { r.T.Nations = b; r.A.Version++; } });
    }

    private static bool Same(TypedValue a, TypedValue b)
    {
        var (kind, no) = ClubAsk.Record(a);
        if (kind >= 0 && no >= 0 && ClubAsk.Record(b) is { Kind: >= 0 } other && other != (kind, no)) return false;
        try { return a.Equals(b); } catch { return false; }
    }

    // This season's? By FM's number of the year; where it gives none, what the page opened with
    private static bool ThisSeason => _year > 1900 && _thisYear > 1900 ? _year == _thisYear : _yearSaid == _firstYear;

    private static void Live(float now)
    {
        if (_card.panel == null)
        {
            if (_goneAt < 0) _goneAt = now; else if (now - _goneAt > Gone) Drop();
            return;
        }
        if (_block.panel == null || _tile.hierarchy.parent == null) { Drop(); return; }
        if (_goneAt >= 0) { _goneAt = -1f; _look = 0; _stale = true; }
        if (now >= _look || _moved > 0 && !_shown)
        {
            _look = now + Every;
            if (ClubStage.Room(_card, CompTablePlan.MinW, CompTablePlan.MinH, out float w, out float h, out float k) && (Math.Abs(w - _w) > 0.5f || Math.Abs(h - _h) > 0.5f || Math.Abs(k - _k) > 0.002f))
            {
                if (!CompTablePlan.Fits(w, h)) { LeaveToFm($"the page became {w:0} x {h:0}: FM's shown"); return; }
                if (k != _k) { _k = k; _table.Small = _lists.Small = k; _built = -1; }
                _w = w; _h = h; _moved = 0; _builtM = -1;
            }
            if (!Place()) return;
        }
        bool room = Room();
        if (_comp != null && (_m == null || !Same(_m.Comp, _comp))) { _m?.A.End(); _mNext?.A.End(); _mNext = null; _m = Ask(_comp, now); _builtM = -1; }
        if (_changed && now - _changedAt >= 0.02f) { _changed = false; Choose(now); if (_block == null) return; }
        if (_stale && ClubStage.Showing(_card) && (_r == null || _r.Final) && _next == null && _m is { Final: true } && _mNext == null)
        {
            _stale = false;
            if (_r != null) _next = Start(_r.Stage, _r.View, _r.This, now);
            _mNext = Ask(_comp, now);
        }
        long until = Idle.ForPage(4);
        var on = _next ?? _r;
        if (on != null && !on.A.Empty && (_shown || on == _r)) on.A.Pump(until);
        var m = _mNext ?? _m;
        if (m != null && !m.A.Empty && (on == null || on.A.Empty)) m.A.Pump(until);
        if (on != null) Follow(on, now);
        if (m != null) Follow(m, now);
        if (_next is { Final: true })
        {
            if (Can(_next)) { if (_r != _next) _r?.End(); _r = _next; Keep(_r); _built = -1; } else _next.End();
            _next = null;
        }
        if (_mNext is { Final: true }) { if (_mNext.In) { _m.A.End(); _m = _mNext; _builtM = -1; } else _mNext.A.End(); _mNext = null; }
        // not all of FM's names may stand yet as its page opens: heard again
        if (_heard < 3 && (_stage == null || double.IsNaN(_view)) && now - _heardAt > 0.12f * _heard)
        {
            if (_stage == null && Fm.Context(_head, "selectedstage", out _, true) is { } s && s.Get() != null) { _stage = Fm.Rewrap(s); New(); }
            Fm.Release(Heard); Listen();
            if (_block == null) return;
            if (_heard == 3 && _pages < 6) Note($"FM's names heard late: stage {(_stage == null ? "none" : "there")}, view {_view}");
        }
        if (room) { Paint(now); return; }
        if (!_shown && now - _openedAt > StageBy + 0.5f) LeaveToFm($"FM's tile did not take the room ({_tile.layout.width:0} x {_tile.layout.height:0}, its frame {_head.hierarchy.parent.contentRect.width:0} wide): its page left as it is");
    }

    private static bool Can(Reading r) => r.Cup ? r.Type is 0 or -1 && r.Rows && CompTiesPlan.Can(r.T.F) : r.Type == 2 && r.Rows && CompSitePlanNamed(r.T.F) && CompTablePlan.Can(r.T.F);
    private static bool CompSitePlanNamed(CompFacts f) => f.Table.Count(q => q.Team.Is) > 1;

    // The table of what is chosen, or FM's own part
    private static void Choose(float now)
    {
        _next?.End(); _next = null;
        _r?.End(); _r = null; Look_.Pick.Open = false;
        if (now - _startAt > 5f) { _starts = 0; _startAt = now; }
        if (++_starts > 40) { LeaveToFm("FM's choice does not come to rest: its page left as it is"); return; }
        if (_stage == null || double.IsNaN(_view) || _view < Round || _view > 3) return;
        int view = (int)_view;
        var known = Seen.FirstOrDefault(q => q.View == view && Same(q.Stage, _stage) && q.This == ThisSeason);
        if (known != null) { _r = known; _r.T.Nations = _nations; _next = Start(_stage, view, ThisSeason, now); }
        else _r = Start(_stage, view, ThisSeason, now);
        _built = -1;
    }
    private static void Keep(Reading r)
    {
        Seen.RemoveAll(x => x == r || x.View == r.View && Same(x.Stage, r.Stage)); Seen.Add(r);
        while (Seen.Count > Kept) Seen.RemoveAt(0);
    }

    // ---- what is asked -----------------------------------------------------------------------------------------------------------------------------------

    private static readonly int[] Types = { 54, 55, 28 };      // FM's numbers: expected goals, against, average possession (0.14's log)

    private static ClubAsk.Place PlaceOf(TypedValue comp, params (string, TypedValue)[] more) =>
        ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, more.Append(("comp", comp)).Append(("competition", comp)).ToArray());

    private static Reading Start(TypedValue stage, int view, bool season, float now)
    {
        var r = new Reading { Stage = stage, Comp = _comp, View = view, This = season, From = now };
        var a = r.A; var f = r.T.F;
        a.At = r.At = PlaceOf(_comp, ("leaguetabletype", TypedValue.Create(view)));
        r.T.Nations = _nations; r.T.Form = season;
        if (ClubOurs.Team != null) a.Named(ClubOurs.Team, "", f.Us);
        a.Text(stage, "Name", s => r.Name = s);
        a.Num(stage, "StageType", n => r.Type = (int)n);
        if (r.Cup)
        {
            r.Index = -2;
            a.Text(stage, "StageName", s => { if (r.Name == "") r.Name = s; }, false);
            CompSite.Read(a, stage, "CupTies", r.Ties, () => r.Rows = true);
            a.Ask(_comp, "TeamEntryInfo.PropertyValue", v => r.Enters = ClubAsk.Yes(v), false);
            a.Words(_comp, "TeamEntryInfo.DisplayValue", s => r.Entry = s, false);
            return r;
        }
        a.List(stage, "LeagueTable", rows =>
        {
            r.Rows = true; f.Table.Clear(); r.Forms.Clear();
            if (rows.Count > CompTablePlan.Most) return;
            foreach (var row in rows)
            {
                var q = CompSite.Row(a, row);
                f.Table.Add(q);
                a.Text(row, "LeagueFate", s => q.Fate = s.Length <= 3 && s != "0" ? s : "", false);
                a.Ask(row, "Team.Nation", v => q.Nation.Ref = v.Get(), false);
                a.Text(row, "Team.Nation.ThreeLetterName", s => q.Code = q.Nation.Name = q.Nation.Raw = s, false);
                if (season) a.Ask(row, "Team.RecentFormValues", v => { if (Results(v) is { } s) r.Forms[q] = s; });
            }
        }, most: CompTablePlan.Most + 1);
        a.List(stage, "LeagueTableColorGroups", rows =>
        {
            f.Zones.Clear();
            foreach (var row in rows) { var z = new CompZone(); f.Zones.Add(z); a.Num(row, "LeagueTableColorGroupId", v => z.Id = (int)v); a.Text(row, "ShortName", x => z.Name = x); }
        }, most: 12);
        if (view != 0 || !season) { r.Index = -2; return r; }
        a.List(_comp, "CreatedStagesWithStats", rows =>
        {
            var all = new (string Name, int Index)[rows.Count];
            for (int i = 0; i < all.Length; i++)
            {
                int k = i; all[k] = ("", -9);
                a.Text(rows[k], "Name", s => all[k].Name = s); a.Num(rows[k], "StageIndex", n => all[k].Index = (int)n);
            }
            r.Stages.Clear(); r.Stages.Add(all);
        }, most: 40);
        return r;
    }

    // FM's list of a team's results in this competition: 0 lost, 1 and 2 drawn, 3 won
    private static string Results(TypedValue v)
    {
        var l = Fm.AsList(v);
        if (l == null) return null;
        string all = "";
        for (int i = 0, n = Math.Min(Fm.N(l), 40); i < n; i++)
        {
            char c = '?';
            try { c = OppLeague.Result(l[i].ToString()); } catch { }
            if (c == '?') try { if (Fm.Num(Fm.AsTyped(l[i])) is { } x) c = OppLeague.Result((int)Math.Round(x)); } catch { }
            if (c == '?') try { c = OppLeague.Result(l[i].Unbox<int>()); } catch { }
            if (c != '?') all += c;
        }
        return all;
    }

    private static void Figures(Reading r, IEnumerable<int> types)
    {
        foreach (int type in types)
        {
            var at = PlaceOf(r.Comp, ("type", TypedValue.Create(type)), ("stage", TypedValue.Create(r.Index)));
            r.More.Add(at);
            r.A.List(r.Comp, "TeamStats.Teams", rows =>
            {
                r.FiguresIn.Add(type);
                var l = r.Figures[type] = new();
                foreach (var row in rows)
                {
                    var who = new Named(); int k = l.Count;
                    l.Add((who, double.NaN));
                    r.A.Text(row, "Team.Name", s => who.Name = s, true, at);
                    r.A.Text(row, "StatValue.DisplayValue", s => l[k] = (who, CompTablePlan.Figure(s)), true, at);
                }
            }, true, at, 80);
        }
    }

    private static Matches Ask(TypedValue comp, float now)
    {
        var m = new Matches { Comp = comp, From = now };
        var no = ("isforcedscreen", TypedValue.Create(false));
        var plain = PlaceOf(comp, no);
        m.At.Add(plain); m.A.At = plain;
        void Games(string path, ClubAsk.Place at)
        {
            var into = new List<CompGame>(); m.Lists.Add(into);
            m.A.List(comp, path, rows => { m.In = true; into.Clear(); foreach (var row in rows) into.Add(CompSite.Match(m.A, row)); }, true, at, 24);
        }
        Games("PreviousFixtures", plain); Games("CurrentFixtures", plain);
        // FM gives a day at a time: from its latest and its next on, day by day as its own arrows do, as long as the days are of one round
        void Follow(string first, string step, bool list, bool back)
        {
            void Day(TypedValue date, int n, int from)
            {
                int day = CompTablePlan.Days(ClubRead.Day(ClubAsk.Str(date)));
                m.Said.Add(CompSitePlan.Date(ClubRead.Day(ClubAsk.Str(date))));
                if (day == 0 || day == from) return;
                if (from != 0 && !m.Far && Math.Abs(day - from) > CompTablePlan.Apart) { if (back) m.On.Add(() => Day(date, n, 0)); return; }
                var at = PlaceOf(comp, no, ("date", date));
                m.At.Add(at);
                if (list) Games("Fixtures", at);
                list = true;
                if (n >= (m.Far ? CupDays : Days)) { if (!m.Far) m.On.Add(() => Step(n)); return; }
                if (m.Lists.Sum(l => l.Count) >= Enough) return;
                Step(n);
                void Step(int n)
                {
                bool once = false;
                m.A.Ask(comp, step + ".PropertyValue", v => { if (once || v.Get() == null && ClubAsk.Str(v) == "") return; once = true; Day(Fm.Rewrap(v) ?? v, n + 1, day); }, true, at);
                }
            }
            bool begun = false;
            m.A.Ask(comp, first + ".PropertyValue", v => { if (begun || ClubAsk.Str(v) == "") return; begun = true; Day(Fm.Rewrap(v) ?? v, 0, 0); }, true, plain);
        }
        Follow("CurrentFixturesDate", "FixturesNextDateFromSelectedDate", false, false);
        Follow("PreviousFixturesDate", "FixturesPreviousDateFromSelectedDate", false, true);
        return m;
    }

    // A cup's page has the rounds before this one beside it: on from where the days stopped
    private static void Further(Matches m)
    {
        if (m == null || m.Far) return;
        m.Far = true;
        if (m.On.Count == 0) return;
        m.Final = false; m.From = Time.realtimeSinceStartup;
        foreach (var on in m.On.ToArray()) on();
        m.On.Clear();
    }

    // ---- what follows from the answers ---------------------------------------------------------------------------------------------------------------------

    private static void Follow(Reading r, float now)
    {
        if (r.Index == -3 && (r.Stages.Count > 0 && r.Stages[0].All(s => s.Index != -9) && (r.Name != "" || r.Stages[0].Length < 3) || now - r.From > DataBy / 2 && r.Stages.Count == 0))
        {
            // no list of stages, no way to tell whose figures they are, except in a league that is all one
            r.Index = r.Stages.Count == 0 ? -2 : CompTablePlan.StageFor(r.Name, r.Stages[0]);
            r.A.Version++;
            if (r.Index >= -1) Figures(r, Types);
        }
        // of a column the player has added: asked when it is in the table
        if (!r.Cup && r.Index >= -1 && ColumnStore.Book.Own(CompTablePlan.OfTable)) foreach (var (key, type) in CompTablePlan.Asked) if (r.Added.Add(type)) { if (ColumnStore.Book.Has(CompTablePlan.OfTable, key)) Figures(r, new[] { type }); else r.Added.Remove(type); }
        if (r.Final) return;
        if (!(r.Rows && r.Type >= 0 && r.Index != -3) && now - r.From < StageBy) return;
        if (!r.A.Settled(now, r.Rows && (r.Cup ? r.Ties.Any(q => q.T.Home.Is) : CompSitePlanNamed(r.T.F)), Cap)) return;
        if (r.Cup) Whole(r);
        r.Final = r.T.F.Settled = true; r.A.Version++;
        if (r == _r && Can(r)) Keep(r);
        if (r.Cup) { if (_said++ < 12) Note($"'{r.Name}' of kind {r.Type}, a round of ties: all in after {(now - r.From) * 1000:0} ms ({r.A.Count} asks; {r.Ties.Count} ties, {r.Ties.Count(q => q.Day != "")} with a day of their own, {r.Ties.Count(q => q.T.Day != "")} with one in all, {r.Ties.Count(q => q.T.Over)} over; you: '{r.Entry}'; not answered: {r.A.Missing})"); return; }
        if (_said++ < 12)
            Note($"'{r.Name}' of kind {r.Type}, view {r.View}{(r.This ? "" : ", another season")}: all in after {(now - r.From) * 1000:0} ms ({r.A.Count} asks; {r.T.F.Table.Count} teams{(r.T.Nations ? " with nations" : "")}, zones {string.Join(", ", r.T.F.Zones.Select(z => z.Id + " " + z.Name))}; "
                + $"figures of stage {r.Index} of {(r.Stages.Count == 0 ? "none named" : string.Join(", ", r.Stages[0].Select(s => s.Index + " " + s.Name)))}: {string.Join(", ", r.Figures.Select(q => q.Key + " " + q.Value.Count + " teams"))}, {(Has(r) ? "shown" : "left out")}; "
                + $"first form '{(r.T.F.Table.Count > 0 && r.Forms.TryGetValue(r.T.F.Table[0], out var s0) ? s0 : "")}'; year {_year} of {_thisYear} '{_yearSaid}'; not answered: {r.A.Missing})");
    }
    private static void Follow(Matches m, float now)
    {
        if (m.Final || !m.A.Settled(now, m.In, Cap)) return;
        m.Final = true; m.A.Version++;
        if (_pages < 6) Note($"matches: all in after {(now - m.From) * 1000:0} ms ({m.A.Count} asks; {string.Join(" + ", m.Lists.Select(l => l.Count))} by FM's days {string.Join(", ", m.Said)}; not answered: {m.A.Missing})");
    }

    // Has FM the figures of this table's teams, and of no others?
    private static bool Has(Reading r) => Types.All(t => Has(r, t));
    private static bool Has(Reading r, int t) => r.Figures.TryGetValue(t, out var l) && CompTablePlan.SameTeams(r.T.F.Table.Where(q => q.Team.Is).Select(q => q.Team.Name), l.Where(q => q.Who.Is).Select(q => q.Who.Name));

    private static void Whole(Reading r)
    {
        var t = r.T; var f = t.F;
        f.Games.Clear();
        if (_m != null) f.Games.AddRange(CompSitePlan.Once(_m.Lists.SelectMany(l => l)));
        if (r.Cup)
        {
            var round = new CompRound { In = r.Rows };
            foreach (var q in r.Ties) if (CompSite.Whole(q, f)) round.Ties.Add(q.T);
            round.Name = r.Name != "" ? r.Name : CompSitePlan.Called(round.Ties, f.Games) is { Length: > 0 } called ? called : "This round";
            f.Rounds.Clear(); f.Rounds.Add(round);
            f.Yours = r.Enters && r.This ? CompSitePlan.Entry(r.Entry) : "";
            return;
        }
        if (r.Final) f.Table.RemoveAll(q => !q.Team.Is);
        if (f.Table.All(q => q.Pos > 0)) f.Table.Sort((x, y) => x.Pos.CompareTo(y.Pos));
        t.Data = r.Index >= -1 && (Has(r) || !r.Final && r.FiguresIn.Count < Types.Length);
        static int N(string s) => int.TryParse(s, out int n) ? n : 0;
        foreach (var q in f.Table)
        {
            q.Ours = f.IsUs(q.Team);
            if (r.Forms.TryGetValue(q, out var all)) q.Form = r.View == 0 ? CompTablePlan.Last(all, N(q.Won), N(q.Drawn), N(q.Lost)) : all.Length > 5 ? all.Substring(all.Length - 5) : all;
            double Of(int type) => r.Figures.TryGetValue(type, out var l) ? l.FirstOrDefault(x => x.Who.Name == q.Team.Name) is { Who: not null } hit ? hit.Value : double.NaN : double.NaN;
            q.Xg = Of(54); q.Xga = Of(55); q.Ball = Of(28);
            double More(int type) => Has(r, type) ? Of(type) : double.NaN; q.Clean = More(41); q.Yellow = More(24); q.Red = More(25);
        }
        t.Near = !t.Data && r.This && r.View == 0 && CompTablePlan.Nears(f);
        t.NoFigures = r.Index == -2; t.NoMatches = !r.This || r.View != 0;
        t.Form = r.This && (!r.Final || r.Forms.Count > 0);
    }

    // ---- on screen -----------------------------------------------------------------------------------------------------------------------------------------

    private static readonly TableLook Look_ = new(); private static bool _again;      // the columns, and the table to be drawn for them
    private static void Clicked(string what)
    {
        if (what.StartsWith("cols:", StringComparison.Ordinal))
        {
            try
            {
                if (_r == null || _r.Cup) return; var book = Look_.Cols = ColumnStore.Book; int was = book.Version;
                if (!ColumnMenu.Press(what.Substring(5), book, CompTablePlan.OfTable, Look_.Pick, x => CompTablePlan.ColumnAt(_r.T, Look_, _tw / _k, x))) return;
                if (book.Version != was) ColumnStore.Save(CompTablePlan.OfTable); _again = true;
            }
            catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
            return;
        }
        if (MatchLink.Clicked(what, _under)) return;
        if (what == "go:fixtures") try { if (!Rail.PressTab("Fixtures", 2)) Note("FM's Fixtures tab not found"); } catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    private static readonly TableFacts Games = new();
    private static void Paint(float now)
    {
        // the lists: with all of a round in, or what there is once the table is there
        bool cup = _r is { Cup: true } && Can(_r);
        if (_r is { Cup: true, This: true }) Further(_m);
        int lists0 = _m == null ? -1 : _m.A.Version * 2 + (cup ? 1 : 0);
        if (_m != null && _builtM != lists0 && !_lists.Busy && !_changed && (_m.Final && !(_r is { Cup: true, Final: false } && !cup) || now - _m.From > DataBy))
        {
            _builtM = lists0;
            Games.Fixtures = Rail.HasTab("Fixtures", 2);
            Games.F.GamesIn = _m.In; Games.F.Games.Clear(); Games.F.Games.AddRange(CompSitePlan.Once(_m.Lists.SelectMany(l => l)));
            Games.F.Rounds.Clear();
            if (cup) Games.F.Rounds.AddRange(_r.T.F.Rounds);
            if (_r != null) Games.F.Us = _r.T.F.Us;
            _lists.Show(cup ? CompTiesPlan.Results(Games, _sideW / _k, _sideH / _k) : CompTablePlan.Lists(Games, _sideW / _k, _sideH / _k));
        }
        bool lists = _lists.Pump(_shown ? 1 : 3) && _builtM >= 0;
        // FM's own part: what is chosen is no table of Outlier's, or it is not known in time
        bool fm = _r == null ? !_changed && (_stage != null && !double.IsNaN(_view) || now - _openedAt > 0.7f) : _r.Type >= 0 && _r.Type != (_r.Cup ? 0 : 2) || _r.Rows && (_r.Cup ? _r.Ties.Count : _r.T.F.Table.Count) == 0 && _r.A.AllIn || _r.Final && !Can(_r) || !Can(_r) && now - _r.From > StageBy;
        if (_r is { Cup: true } && !fm && _built < 0) Whole(_r);
        if (fm) { Turn(false); Done(now, lists, "FM's own view"); return; }
        if (_r == null || !Can(_r)) return;
        bool first = _built < 0 && !_r.Final;
        if (first && (now - _r.From < FirstAt || _r.Index == -3 || _r.Index >= -1 && !Has(_r)) && now - _r.From < DataBy) return;
        // last and next match stand in the table, a tie's day comes from the matches: drawn again when those are in
        if (first && _m is { Final: false } && now - _r.From < DataBy && (_r.Cup || !_r.T.Data)) return;
        int drawn = _r.A.Version * 1000 + (_m?.A.Version ?? 0) % 1000;
        if (_again && !_table.Busy || _built != drawn && !_table.Busy && (_built < 0 || now - _drawnAt >= Pause))
        {
            _again = false; Look_.Cols = ColumnStore.Book; _built = drawn; _drawnAt = now;
            Whole(_r);
            _table.Show(_r.Cup ? CompTiesPlan.Ties(_r.T, _tw / _k, _th / _k) : CompTablePlan.Table(_r.T, _tw / _k, _th / _k, Look_));
        }
        if (!_table.Pump(_shown && _mine ? 2 : 5) || _built < 0) return;
        Turn(true);
        Done(now, lists, _r.Cup ? $"{_r.Ties.Count} ties" : $"{_r.T.F.Table.Count} teams{(_r.T.Near ? ", last and next matches" : "")}");
    }

    private static void Turn(bool mine)
    {
        if (_mine == mine) return;
        _mine = mine;
        var was = _body.style.display;
        _body.style.display = mine ? DisplayStyle.None : StyleKeyword.Null;
        if (mine) { var b = _body; Back.Add(() => b.style.display = StyleKeyword.Null); }
        _under.style.display = mine ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private static void Done(float now, bool lists, string what)
    {
        if (_shown || !lists && now - _openedAt < DataBy + 0.2f) return;
        _shown = true; _faults = 0;
        if (_pages++ < 10) Note($"shown {(now - _openedAt) * 1000:0} ms after FM's page: {what}, {_tw:0} x {_th:0}, {_table.Made + _lists.Made} elements{(_held ? "" : ", in view")}, FM's tile placed {_moved} times");
    }
}
