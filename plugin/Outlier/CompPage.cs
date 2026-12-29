using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Portal > Competitions (owner 22 Dec 2026 01:36: "Stop this happening with the competition overview loading", his shot: five
// coloured columns with crests and nothing else). FM took 1.2 to 1.8 s to fill the page in every log since 0.7.80, Outlier
// 11 to 41 ms of it. FM's game core answers in the order it is asked, so one slow figure in the page's first asks held up the
// names, tables and players of all the columns. By elimination that is a column's Objective line
// (Competition.TeamsBoardExpectationsInCompString): the other figures are on pages that fill in 0.1 s, except the Status line,
// which is timed beside it here ("comppage: read ahead" in the log says which it was).
//
//  * Objectives: the page no longer asks for them (rework.py competitions_objective leaves a place, olr-cmp-objective).
//    Outlier asks one at a time while nothing else is going on, once the career has loaded, and writes them in as the page
//    opens. After a Continue they are asked again the next time the page is open, once it is filled.
//  * The columns are held out of sight until they are all filled, then fade in once (Fade.Hold, HoldCap at the longest).
//    [Views] CompetitionsPage switches this off; the objectives are written in either way.
//
// 0.10.15 (owner 22 Dec 18:51: this page is "Good", the others "should all be instant"; his log: names and tables full after
// 78 ms, shown after 459): FM binds the page's tables before it announces the page, so none were counted and the page sat out
// the wait for one that stands still half filled. They are kept from before now (Early). An objective FM gives no answer to
// is asked for twice, not for ever.
//
// Read only.
internal static class CompPage
{
    private const string Panel = "CompetitionsOverviewTool", Grid = "MultiGridLayout", Place = "olr-cmp-objective", Name = "CompName";
    private const string Objective = "TeamsBoardExpectationsInCompString", Status = "TeamsProgressInComp.DisplayValue";
    private const float HoldCap = 2.5f, WaitAfter = 0.6f, AskCap = 6f;

    // ---- the page on show
    private static VisualElement _panel, _grid, _heldEl, _wait;   // FM's page, its columns, what is held out of sight, the words shown meanwhile
    private static PageFill _fill;
    private static float _openedAt, _next, _shownAt;
    private static bool _shown, _held;
    private static readonly List<TextElement> Names = new();
    private static readonly List<TableFill> Lists = new();
    private static readonly List<Spot> Spots = new();
    private static bool _broken;
    private static int _pages, _notes;

    private sealed class Spot { public VisualElement El; public Label Text; public Aim Of; }

    // ---- one competition's objective for a team
    private sealed class Aim { public TypedValue Comp, Team; public string Text; public bool Stale; public int Tries; }
    private static readonly List<Aim> Aims = new();

    // ---- the ask in hand (one at a time: each keeps FM's core busy)
    private static int _ask;              // counts the asks, so a late answer to a dropped one is known
    private static bool _asking;
    private static Aim _asked;
    private const int MaxTries = 2;
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> _last = new();   // the ask under way
    private static float _askedAt;

    // ---- reading ahead
    private static TypedValue _team;
    private static bool _teamAsked, _ahead;
    private static float _teamAt, _statusMs = -1f;
    private static readonly List<float> Took = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();

    private static void Note(string s) { if (_notes++ < 20) Out.Line("comppage: " + s); }

    // Fade's hook for every screen FM opens
    public static void Opened(VisualElement element)
    {
        if (_broken || element == null) return;
        var p = Named(element, 0);
        if (p == null) return;
        if (Settings.On("CompetitionsPage")) BlackBox.Made("comppage");
        Leave();
        _panel = p;
        _fill = new PageFill();
        _openedAt = Time.realtimeSinceStartup;
        _next = 0; _shown = _held = false;
        Find();
        while (Early.Count > 0)
        {
            var (l, at) = Early.Dequeue();
            if (_openedAt - at < 1f) try { Bound(l); } catch { }
        }
    }

    private static VisualElement Named(VisualElement e, int depth)
    {
        if (e.name == Panel) return e;
        if (depth >= 3) return null;
        for (int i = 0; i < e.hierarchy.childCount && i < 6; i++) if (Named(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }

    // ScreenTime's hook for every table FM fills: the page's are kept, to know when they are full
    public static void Bound(StreamedListView l)
    {
        if (_panel == null || _shown)
        {
            // the page's own may come before the page is announced
            Early.Enqueue((l, Time.realtimeSinceStartup));
            if (Early.Count > 40) Early.Dequeue();
            return;
        }
        if (Lists.Count >= 40) return;
        foreach (var t in Lists) if (t.T.Pointer == l.Pointer) return;
        int up = 0;
        for (VisualElement a = l; a != null && up < 80; a = a.hierarchy.parent, up++)
            if (a.Pointer == _panel.Pointer) { Lists.Add(new TableFill(l)); return; }
    }

    private static readonly Queue<(StreamedListView L, float At)> Early = new();

    // a Continue: the board may think otherwise now
    public static void Stale() { foreach (var a in Aims) { a.Stale = true; a.Tries = 0; } }

    public static void NewSave()
    {
        Leave();
        Aims.Clear(); Took.Clear(); Fm.Release(Handles);
        _team = null; _teamAsked = _ahead = _asking = false; _statusMs = -1f; _ask++;
    }

    private static void Leave()
    {
        try { _wait?.RemoveFromHierarchy(); } catch { }
        _panel = _grid = _heldEl = _wait = null;
        Names.Clear(); Lists.Clear(); Spots.Clear();
    }

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (_asking && now - _askedAt > AskCap) { _asking = false; _ask++; if (_asked != null) _asked.Tries++; Note("FM gave no answer to an objective in time"); }
            if (_panel != null) Page(now);
            if (_panel == null) Ahead(now);
        }
        catch (Exception e)
        {
            _broken = true;   // a held grid shows at once: Fade asks Ready, which says yes
            Leave();
            Out.Line("comppage: off for this session: " + Hover.FirstLine(e.ToString()));
        }
    }

    private static bool Ready() => _broken || _shown || _panel == null;

    // the grid is there a moment after the page opens; it is held from its first frame
    private static void Find()
    {
        _grid = _panel.Q(Grid, (string)null);
        if (_grid == null || !Settings.On("CompetitionsPage")) return;
        // an element FM has given an opacity of its own can't be held: then the one around it
        int up = 0;
        for (var e = _grid; e != null && up < 6; e = e.hierarchy.parent, up++)
        {
            if (Fade.Hold(e, Ready, HoldCap, 0.16f)) { _heldEl = e; _held = true; return; }
            if (e.Pointer == _panel.Pointer) break;
        }
        Note("the columns could not be held: they fill in view");
    }

    private static void Page(float now)
    {
        // FM may announce a page a moment before it is on the screen
        if (_panel.panel == null) { if (now - _openedAt > 1f) Leave(); return; }
        if (_grid == null) { Find(); if (_grid == null) { if (now - _openedAt > 6f) Leave(); return; } }
        if (now >= _next)
        {
            _next = _shown ? now + 0.25f : now;
            if (!_shown || now - _shownAt < 8f) Places();
            if (!_shown) Look(now);
        }
        if (_shown) AskForPage(now);
    }

    private static void Look(float now)
    {
        if (Names.Count == 0)
        {
            var all = _grid.Query<VisualElement>(Name, (string)null).ToList();
            for (int i = 0; i < all.Count; i++) if (all[i].TryCast<TextElement>() is { } t) Names.Add(t);
        }
        int columns = 0, named = 0, lists = 0, full = 0, rows = 0, bare = 0;
        foreach (var t in Names)
        {
            if (!On(t)) continue;
            columns++;
            if (!string.IsNullOrWhiteSpace(t.text)) named++;
        }
        if (columns > 0 && named == columns)
        {
            long until = TableFill.Budget(0.6);
            foreach (var l in Lists)
            {
                if (!On(l.T)) continue;
                bool built = l.Count(until);
                if (!built || l.Whole && l.Rows == 0) { bare++; continue; }          // none, or none yet
                lists++;
                rows += l.WithText;
                if (l.Whole && l.Rows > 0 && l.WithText >= l.Rows) full++;
            }
        }
        bool go = _fill.Look(columns, named, lists, full, rows, now, bare);
        if (go || now - _openedAt > HoldCap)
        {
            _shown = true; _shownAt = now;
            _wait?.RemoveFromHierarchy(); _wait = null;
            if (_pages++ < 8)
                Note($"{(_held ? "shown" : "filled (not held)")} after {(now - _openedAt) * 1000:0} ms{(go ? "" : ", at the cap")}: {named} of {columns} names by {(_fill.NamedAt < 0 ? -1 : (_fill.NamedAt - _openedAt) * 1000):0} ms, {full} of {lists} lists ({bare} without a row), {rows} rows; objectives ready {Spots.Count(s => s.Of?.Text != null)} of {Spots.Count}");
        }
        else if (_held && _wait == null && now - _openedAt > WaitAfter && _heldEl.hierarchy.parent is { } box)
        {
            // a long wait says so, instead of an empty screen
            _wait = new VisualElement { name = "olr-cmp-wait", pickingMode = PickingMode.Ignore };
            var s = _wait.style;
            s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = 0; s.bottom = 0;
            s.alignItems = Align.Center; s.justifyContent = Justify.Center;
            Loader.Into(_wait, 245f, true);
            KeyFindings.Lbl(_wait, "Loading competitions", 14, new Color(0.62f, 0.73f, 0.85f)).style.marginTop = 16;
            box.Add(_wait);
            Fade.In(_wait, 0.2f);
        }
    }

    // laid out with a size: FM keeps layouts for other screen shapes without one
    private static bool On(VisualElement e) { var r = e.worldBound; return r.width > 1 && r.height > 1; }

    // ---- the Objective lines ------------------------------------------------------------------------------------------------

    private static void Places()
    {
        if (Spots.Count == 0)
        {
            var all = _grid.Query<VisualElement>(Place, (string)null).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var st = all[i].style;
                st.flexShrink = 1; st.minWidth = 0; st.marginLeft = 8;   // a long objective ends in dots, the label stays whole
                Spots.Add(new Spot { El = all[i] });
            }
        }
        foreach (var s in Spots)
        {
            if (s.Of == null)
            {
                var comp = Fm.Context(s.El, "comp", out _, true);
                if (comp?.Get() == null) continue;
                var team = Fm.Context(s.El, "team", out _, true);
                if (team?.Get() == null) continue;
                s.Of = AimFor(comp, team);
            }
            Write(s);
        }
    }

    private static void Write(Spot s)
    {
        string text = s.Of?.Text;
        if (text == null || s.Text != null && s.Text.text == text) return;
        if (s.Text == null)
        {
            // FM's own classes for this line's text (body-sm, 12 px), as the Status line under it
            s.Text = KeyFindings.Lbl(s.El, text, 12, new Color(0.89f, 0.91f, 0.93f));
            s.Text.AddToClassList("sitext");
            s.Text.AddToClassList("content-no-wrap");
            s.Text.AddToClassList("content-ellipsis");
            if (_shown) Fade.In(s.Text, 0.14f);
        }
        else s.Text.text = text;
    }

    private static Aim AimFor(TypedValue comp, TypedValue team)
    {
        foreach (var a in Aims) if (a.Comp.Equals(comp) && a.Team.Equals(team)) return a;
        // the values are FM's to use again: ours hold the same competition and team
        var made = new Aim { Comp = Fm.Rewrap(comp), Team = Fm.Rewrap(team) };
        if (Aims.Count >= 60) Aims.RemoveAt(0);
        Aims.Add(made);
        return made;
    }

    private static void AskForPage(float now)
    {
        if (_asking) return;
        var next = Spots.FirstOrDefault(s => s.Of is { Text: null, Tries: < MaxTries } && On(s.El)) ?? (Calm.Busy ? null : Spots.FirstOrDefault(s => s.Of is { Stale: true, Tries: < MaxTries } && On(s.El)));
        if (next != null) Ask(next.Of, Objective, now);
    }

    private static void Ask(Aim a, string path, float now)
    {
        int me = ++_ask;
        _asking = true; _askedAt = now; _asked = a;
        bool page = _panel != null;
        Fm.Release(_last);
        _last.Add(Fm.Request(a.Comp, path, v =>
        {
            if (me != _ask || !_asking) return;
            _asking = false;
            float ms = (Time.realtimeSinceStartup - _askedAt) * 1000;
            if (path == Status) { _statusMs = ms; return; }
            string s = "";
            try { s = Fm.Text(v?.AsString() ?? "") ?? ""; } catch { }
            a.Text = s; a.Stale = false;
            if (!page) Took.Add(ms);
            else if (_notes < 12) Note($"an objective asked for with the page open: {ms:0} ms");
        }, Fm.Place(null, ("team", a.Team))));
    }

    // ---- ahead of the page --------------------------------------------------------------------------------------------------

    // Our club's competitions, once a career: when it has loaded, no screen has opened for a few seconds and no other read
    // is under way.
    private static void Ahead(float now)
    {
        if (_ahead || _asking || now < _next) return;
        _next = now + 0.05f;
        if (League.BeforeCareer || MatchMode.Live || Fm.InFlight > 3 && !_teamAsked || !Calm.MayRead("objectives", 5f)) return;
        if (!_teamAsked)
        {
            _teamAsked = true; _teamAt = now;
            Fm.Once("game.GameCurrentManagerClubTeam", v =>
            {
                _team = Fm.Rewrap(v);
                if (_team?.Get() == null) return;
                for (int i = 1; i <= 8; i++)
                    Handles.Add(Fm.Request(_team, "CurrentComp" + i, c => { var comp = Fm.Rewrap(c); if (comp?.Get() != null) AimFor(comp, _team); }));
            });
            return;
        }
        if (now - _teamAt < 0.7f) return;
        if (Aims.FirstOrDefault(a => a.Text == null && a.Tries < MaxTries) is { } next) { Ask(next, Objective, now); return; }
        if (Aims.Count == 0) { _ahead = now - _teamAt > 30f; return; }
        // one Status line for comparison: it is the other figure only this page asks for
        if (_statusMs < 0) { _statusMs = 0; Ask(Aims.FirstOrDefault(a => a.Text != null) ?? Aims[0], Status, now); return; }
        _ahead = true;
        Fm.Release(Handles);
        Note($"read ahead: {Took.Count} objectives, one at a time: {string.Join(", ", Took.Select(m => m.ToString("0")))} ms, {Aims.Count(a => a.Text == null)} FM gives no answer to; a status {_statusMs:0} ms");
    }
}
