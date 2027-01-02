using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Recruitment > Squad Planner in the place of FM's (owner 1 Jan 2027: "Can the squad planner UI be overhauled to be more fluid and intuitive also? It could be more fun and beneficial to use I feel.";
// "Build it as drawn"). PlannerRead reads FM's plans, PlannerPlan says what goes where, ClubView draws it, PlannerWrite passes on what was changed. Here: when, the mouse, and what moves.
//
//  * A player is carried with the mouse from any place to any other: each place says how good they would be there, and a line shows where they go. A press chooses them.
//  * Who changed places goes there, from where they stood.
//  * Nothing stays open with FM: each part is let go once it is read, and all of it as the page is left ("planner page: left").
//  * Where the page doesn't fit, for another team, during a match, without a plan of FM's or on a fault, FM's own is shown.
//
// [Views] SquadPlannerPage.
internal static class PlannerPages
{
    private const float Enough = 1.1f, HoldCap = 1.6f, FindCard = 1.5f, NoPlan = 6f, Far = 8f, Glide = 0.34f; private const string Panel = "RecruitmentSquadPlannerReport", Key = "SquadPlannerPage";
    internal static readonly PlannerView V = new() { Cols = ColumnStore.Book };
    private static readonly ClubStage Stage = new("olr-squad-planner", "planner", Clicked) { Home = true };
    private static VisualElement _page, _on, _left, _root, _report, _menu; private static float _at, _goneAt = -1f, _lookAt, _drawnAt, _pressed = -1f, _pollAt, _movedUntil = -1f, _tacticAt, _pickedAt = -100f; private static bool _broken, _seen, _shown, _held, _openedHere; private static int _built = -1, _change, _faults, _notes, _pages, _spent; private static readonly List<object> Kept = new();
    private static void Note(string s) { if (_notes++ < 60) Out.Line("planner page: " + s); }
    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On(Key);

    // ---- FM opens the page --------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static bool Opened(VisualElement e) { if (!Wanted || e == null) return false; if (_root?.panel == null) for (var a = e; a != null; a = a.hierarchy.parent) if (a.name == "MainUIDocument-container") { _root = a; _menu = _report = null; break; } return e.name == Panel && Notice(e, "announced"); }
    private static bool Notice(VisualElement panel, string how)
    {
        if (_left != null && _left.Pointer == panel.Pointer || _on != null && _on.Pointer == panel.Pointer) return false; if (_page != null && _page.Pointer == panel.Pointer) return _held; if (_on != null) Drop();
        _page = panel; _at = Time.realtimeSinceStartup; _shown = false; _left = null; _held = Fade.Hold(panel, () => _broken || _shown || _page == null && !Stage.On, HoldCap, 0.14f); if (_pages < 12) Note($"FM's page {how}{(_held ? "" : ", in view")}"); return _held;
    }
    internal static void Moved() => _movedUntil = Time.realtimeSinceStartup + 0.6f;
    private static void Poll(float now)
    {
        if (now < _pollAt && now >= _movedUntil) return; _pollAt = now + 0.1f; if (_root?.panel == null || _page != null) return; _menu ??= _root.Q("MenuBody", (string)null); _report ??= _root.Q("ReportBody", (string)null);
        foreach (var body in new[] { _menu, _report }) for (int i = (body?.hierarchy.childCount ?? 0) - 1; i >= 0; i--) { var e = body.hierarchy[i]; if (e.name == Panel && (_on == null || _on.Pointer != e.Pointer) && ClubStage.Showing(e)) Notice(e, "seen"); }
    }
    internal static bool Fills(VisualElement page) => _shown && _on != null && _on.Pointer == page.Pointer && Stage.On && !Stage.Away;
    private static bool Up => _page != null || _seen && !Stage.Away;

    private static void Close(string why)
    {
        int most = _mostOpen, now = PlannerWrite.OpenNow + PlannerRead.End(); PlannerWrite.Left(); if (Cols.Busy) Cols.End(); if (_openedHere) { Note($"left ({why}): {PlannerRead.Asks} asks made, {most} open at most at once, {now} still open were let go, none left; {Fm.Open} open in all of Outlier"); _closedAt = Time.realtimeSinceStartup; } _openedHere = false; _mostOpen = 0;
    }
    private static int _mostOpen; private static float _closedAt = -1f;
    private static void Drop() { Lifted(); Close("taken down"); Stage.Leave(); Stage.Home = true; _on = _page = null; _goneAt = -1f; _seen = _shown = false; _built = -1; _spent = 0; Lent.Over(Kept); Going.Clear(); _stood.Clear(); }
    private static void ToFm(string why) { var p = _page ?? _on; Drop(); _left = p; Shut(); Note(why); }
    private static void Shut() { V.Menu = ""; V.Pick.Open = false; }
    private static void Fail(Exception e) { _broken = ++_faults > ClubStage.MaxFaults; try { ToFm("left to FM"); } catch { } Out.Line($"planner page: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
    internal static void NewSave() { try { Drop(); } catch { } _left = _root = _menu = _report = null; PlannerRead.NewSave(); PlannerWrite.NewSave(); Cols.NewSave(); _rowsOf = null; _rows = new(); _from = null; Shut(); V.Man = V.Drag = V.Said = ""; V.Seat = -1; V.Season = V.Tray = V.Side = 0; _change++; }
    internal static void Stale() { PlannerRead.Stale(); PlannerWrite.Others(); Shut(); _change++; }

    // ---- each frame --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (!Settings.On(Key)) { if (_on != null || _page != null) Drop(); return; } if (MatchMode.Live) { if (_openedHere) Close("a match"); return; } Poll(now); if (_closedAt > 0 && now - _closedAt > 2f) { _closedAt = -1f; if (_pages < 20) Note($"2 s after it was left: {Fm.Open} open in all of Outlier"); }
            // while days go by nothing is asked: what was read is of yesterday then anyway
            if (ProcTime.Up) { if (_openedHere) Close("a Continue"); }
            else if (Up)
            {
                _openedHere = true; if (ClubOurs.Now(now) || ClubOurs.Team != null && ClubOurs.Club != null)
                {
                    if (now > _tacticAt) { _tacticAt = now + 0.5f; Theirs(now); } PlannerRead.Want(V, now, double.IsNaN(_tactic) ? -1 : (int)_tactic, _change);
                    long until = Idle.ForPage(_shown ? 3 : 8); PlannerRead.Step(now, until); PlannerWrite.Step(now, until); Columns(now); _mostOpen = Math.Max(_mostOpen, PlannerRead.OpenNow + PlannerWrite.OpenNow);
                }
            }
            else if (_openedHere) Close("the page");
            if (_page != null) Place(now); if (Stage.On) Live(now); Glides();
        }
        catch (Exception e) { Fail(e); }
    }
    private static double _tactic = double.NaN; private static int _told;
    // Which tactic FM's page is at. Ours follows it until it has been seen here, and while FM's own page is used; from then on it is FM's page that is put to ours: it comes back with the tactic in
    // use each time (0.58.2: the plan looked lost)
    private static void Theirs(float now)
    {
        _tactic = double.NaN; if (now - _pickedAt < 2f || PlannerWrite.Busy) return; double t = Number("tacticindex"); var f = PlannerRead.F; if (Stage.Away || !PlannerRead.Kept) { _tactic = t; if (_shown && !Stage.Away && f.PlansIn && now - _at > 1.5f) PlannerRead.Kept = true; return; }
        if (!double.IsNaN(t) && t != f.Tactic && _shown && _told < 3) { _told++; Tell(f.Tactic); }
    }
    private static bool Tell(int no)
    {
        if (PlannerRead.F.Tactics.Find(t => t.No == no).Row is not TypedValue row || Stage.Card == null || Fm.Context(Stage.Card, "tacticdropdownselected", out _, true) == null || !Fm.Found.IsValid()) return false; var key = Fm.Found; Fm.B.Set(ref key, row, Bindings.SetFlags.Default); return true;
    }
    // What FM's own page says it looks at
    private static double Number(string name) { var card = Stage.Card ?? _page?.Q("Card-frame", (string)null); return card == null ? double.NaN : Fm.Context(card, name, out _, true) is { } v ? ClubAsk.Number(v) : double.NaN; }

    private static readonly ColumnRead Cols = new(); private static object _rowsOf; private static List<(string, string, TypedValue)> _rows = new(); private static ClubAsk.Place _from; private static int _rowsFor, _rowsSeen;
    private static void Columns(float now)
    {
        var f = PlannerRead.F; if (V.Mode != "list" || !f.PlansIn || !f.MenIn) { if (Cols.Busy) Cols.End(); return; } V.Of = Cols.Of; V.Known = Cols.Known; var shown = V.Cols.Shown(PlannerPlan.List(V)); int stamp = HashCode.Combine(PlannerRead.Version, _change, PlannerWrite.Version); if (stamp == _rowsSeen && _rowsOf != null) { Cols.Want(_rows, _rowsOf, shown, _from, now, Idle.ForPage(3)); return; } _rowsSeen = stamp; var ids = PlannerPlan.Lines(f, V).Select(l => l.M.Id).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(); int of = HashCode.Combine(string.Join(",", ids).GetHashCode(), PlannerRead.When("men"));
        if (_rowsOf == null || of != _rowsFor) { _rowsFor = of; _rowsOf = new object(); _rows = ids.Select(f.Man).Where(m => m?.Src is TypedValue).Select(m => (m.Id, m.P.Name, (TypedValue)m.Src)).ToList(); _from = null; } Cols.Want(_rows, _rowsOf, shown, _from ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), now, Idle.ForPage(3));
    }

    private static void Place(float now)
    {
        float since = now - _at; if (_page.panel == null) { if (since > 2f) Drop(); return; } var card = _page.Q("Card-frame", (string)null); if (card == null) { if (since > FindCard) ToFm("FM's page is not made as expected: left as it is"); return; }
        if (!ClubStage.Room(card, PlannerPlan.MinW, PlannerPlan.MinH, out float w, out float h, out float k)) { if (since > 3f) Drop(); return; } if (w < PlannerPlan.MinW - 1 || h < PlannerPlan.MinH - 1) { ToFm($"the page is {w:0} x {h:0}, Outlier's needs {PlannerPlan.MinW:0} x {PlannerPlan.MinH:0}: FM's shown"); return; }
        if (!ClubOurs.Now(now) && ClubOurs.Club == null) { if (since > Enough) ToFm("you manage no club: FM's shown"); return; } var team = Fm.Rewrap(Fm.Context(card, "team", out _)); if (team?.Get() != null && ClubOurs.Team != null && !ClubOurs.IsTeam(team)) { ToFm("another team's: FM's shown"); return; }
        var page = _page; if (!Stage.Mount(page, card, w, h, k)) { ToFm("FM's page is empty: left as it is"); return; } _on = page; _page = null; _built = -1; _seen = false; _goneAt = -1f; _lookAt = 0f; _spent = 0; _told = 0; Back(now); Carries();
    }

    private static void Back(float now) { if (now - PlannerRead.When("base") > 3) PlannerRead.Again("base"); if (now - PlannerRead.When("plans") > 3) PlannerRead.Again("plans"); }
    private static void Live(float now)
    {
        if (now >= _lookAt || now < _movedUntil)
        {
            _lookAt = now + 0.1f; bool seen = ClubStage.Showing(Stage.Card); if (seen && !_seen && _goneAt >= 0) { _at = now; _goneAt = -1f; _told = 0; Back(now); if (now - PlannerRead.When("men") > 15) { PlannerRead.Again("men"); PlannerRead.Again("eleven"); PlannerRead.Again("short"); PlannerRead.Again("form"); } }
            else if (!seen && _seen) { _goneAt = now; if (Stage.Away) Stage.Return(); Shut(); Lifted(); _change++; } _seen = seen; if (!seen && _goneAt >= 0 && now - _goneAt > 20f) { Drop(); return; }
            if (seen && !Stage.Away && ClubStage.Room(Stage.Card, PlannerPlan.MinW, PlannerPlan.MinH, out float w, out float h, out float k) && Stage.Other(w, h, k, 2)) { if (w < PlannerPlan.MinW - 1 || h < PlannerPlan.MinH - 1) { ToFm($"the page became {w:0} x {h:0}: FM's shown"); return; } Stage.W = w; Stage.H = h; Stage.K = k; _built = -1; _stood.Clear(); }
            if (_away && !Stage.Away && seen) { _away = false; PlannerWrite.Failed = 0; PlannerRead.Again("plans"); }
        }
        if (Stage.Away || FmButton.Going(now) || !_seen) return; var f = PlannerRead.F; if (!f.PlansIn && now - Math.Max(_at, _pickedAt) > NoPlan && PlannerRead.Has("base")) { ToFm("FM gave no plan to show: its page"); return; }
        if (!_shown && now - _at < Enough && !(f.PlansIn && f.MenIn && !PlannerRead.Reading("stars") && PlannerRead.Has("stars"))) return;
        int stamp = HashCode.Combine(PlannerRead.Version, Cols.Version, _change, PlannerWrite.Version, PlannerWrite.Undos, PlannerWrite.Busy, Scale.Version, Display.Version); bool pressed = _built != -1 && _pressed > _drawnAt;
        if (_built != stamp && (!_shown || !Stage.View.Busy) && (_built == -1 || pressed || !PlannerRead.Busy && !Cols.Busy || now - _drawnAt > 0.25f))
        {
            long t0 = Stopwatch.GetTimestamp(); V.Undo = PlannerWrite.Undos; V.Sending = false; V.Said = PlannerWrite.Said; V.Theirs = PlannerWrite.Failed >= 2; var page = PlannerPlan.Build(f, V, Stage.W, Stage.H); _moving = _shown && now - _pressed < 0.6f ? V.Moves.ToList() : null; if (_moving == null) Stood(); Stage.View.Show(page); _built = stamp; _drawnAt = now; _spent += Us(t0);
        }
        long t1 = Stopwatch.GetTimestamp(); bool done = Stage.View.Pump(!_shown || pressed || _moving != null ? 12 : 2.5); if (_moving != null && done) { Glided(); } if (!_shown) _spent += Us(t1); if (!done || _shown) return; _shown = true; _faults = 0;
        if (_pages++ < 14) Note($"shown {(now - _at) * 1000:0} ms after FM's page ({Stage.View.Made} elements in {_spent / 1000f:0.0} ms, {Stage.W:0} x {Stage.H:0} at {Stage.K:0.00}{(_held ? "" : ", in view")}{(f.PlansIn ? "" : ", without the plans")})"); static int Us(long from) => (int)((Stopwatch.GetTimestamp() - from) * 1_000_000 / Stopwatch.Frequency);
    }
    private static bool _away;

    // ---- who changed places goes there --------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static List<(string Key, Bx B, float X, float Y)> _moving; private static readonly Dictionary<string, (float X, float Y)> _stood = new(); private static readonly List<(VisualElement E, float X, float Y, double From)> Going = new();
    private static IEnumerable<(string Key, Bx B, float X, float Y)> Each(List<(string Key, Bx B, float X, float Y)> all) { var n = new Dictionary<string, int>(); foreach (var m in all) { n.TryGetValue(m.Key, out int i); n[m.Key] = i + 1; yield return (i == 0 ? m.Key : m.Key + "#" + i, m.B, m.X, m.Y); } }      // (a player can be down for two places)
    private static void Stood() { _stood.Clear(); foreach (var m in Each(V.Moves)) _stood[m.Key] = (m.X, m.Y); }
    private static void Glided()
    {
        var all = Each(_moving).ToList(); _moving = null; double t = Beat.Clock; float k = Stage.K; foreach (var (key, b, x, y) in all)
        {
            if (b.Made is not VisualElement e || !_stood.TryGetValue(key, out var was)) continue; float dx = was.X - x, dy = was.Y - y; if (Math.Abs(dx) + Math.Abs(dy) < 3) continue; Going.Add((e, dx * k, dy * k, t)); Put(e, dx * k, dy * k);
        }
        _stood.Clear(); foreach (var (key, _, x, y) in all) _stood[key] = (x, y);
    }
    private static void Put(VisualElement e, float x, float y) => e.style.translate = new StyleTranslate(new Translate(new Length(x), new Length(y)));
    private static void Glides()
    {
        if (Going.Count == 0 || !Beat.Now) return; double t = Beat.Clock; for (int i = Going.Count - 1; i >= 0; i--) { var (e, x, y, from) = Going[i]; float a = (float)Math.Clamp((t - from) / Glide, 0, 1), left = (1 - a) * (1 - a) * (1 - a); try { if (a >= 1 || e.panel == null) { e.style.translate = StyleKeyword.Null; Going.RemoveAt(i); } else Put(e, x * left, y * left); } catch { Going.RemoveAt(i); } }
    }

    // ---- carrying a player ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Carry { public Vector2 At; public string Man = "", In = "", Later = ""; public int Season, Seat = -1; public VisualElement Tag, Line; public ClubView View; public PlannerPlan.Landing? To; public bool On; }
    private static Carry _carry;
    private static void Lifted()
    {
        var c = _carry; _carry = null; if (c == null) return; foreach (var e in new[] { c.Tag, c.Line }) try { e?.RemoveFromHierarchy(); } catch { } try { c.View?.Dispose(); } catch { } if (c.On) { V.Drag = V.DragFrom = ""; _change++; }
    }
    private static void Carries()
    {
        var host = Stage.Host; void Listen<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { if (Stage.Host == null || Stage.Host.Pointer != host.Pointer) return; try { what(e); } catch (Exception x) { Lifted(); Note("carrying: " + Hover.FirstLine(x.Message)); } }; host.RegisterCallback(Lent.Ear(safe, Kept), TrickleDown.TrickleDown);
        }
        host.pickingMode = PickingMode.Position;
        Listen<PointerDownEvent>(e => { Lifted(); if (e.button == 0 && V.Menu == "" && !V.Pick.Open) _carry = new Carry { At = e.position }; });
        Listen<PointerMoveEvent>(e => { if (_carry is { Man: not "" }) Carried(e.position, e.pressedButtons); });
        Listen<PointerUpEvent>(e =>
        {
            var c = _carry; if (c == null) return; bool on = c.On; Lifted(); _pressed = Time.realtimeSinceStartup; if (!on) { if (c.Later != "") Act(c.Later); return; } if (c.To is not { } to) return; Dropped(c, to);
        });
    }
    private static (float X, float Y) Point(Vector3 at) { var o = Stage.Host.worldBound; return ((at.x - o.x) / Stage.K, (at.y - o.y) / Stage.K); }
    // A press on a player: chosen as the mouse is let go, as the same press may carry them off
    private static void Holds(string what, string man, int season, int seat)
    {
        var c = _carry; if (c == null) { Act(what); return; } c.Later = what; c.Man = man; c.Season = season; c.Seat = seat; var (x, y) = Point(c.At); c.In = V.Spots.LastOrDefault(s => s.Kind is "card" or "cell" or "tray" or "side" or "others" && s.Has(x, y))?.Kind ?? ""; if (V.Mode == "list") c.Man = "";
    }

    private static void Carried(Vector3 at, int buttons)
    {
        var c = _carry; if ((buttons & 1) == 0) { Lifted(); return; } var host = Stage.Host; var o = host.worldBound; float k = Stage.K; var f = PlannerRead.F;
        if (!c.On)
        {
            if (((Vector2)at - c.At).magnitude < Far || f.Man(c.Man) is not { } m) return; c.On = true; Tip.Again(); V.Drag = c.Man; V.DragFrom = c.In + (c.In == "tray" ? -1 : c.Seat); V.DragSeason = c.Season; _change++; _pressed = Time.realtimeSinceStartup;
            var l = c.Line = new VisualElement { name = "olr-planner-line", pickingMode = PickingMode.Ignore }; ClubStage.Dress(l); l.style.position = Position.Absolute; l.style.height = 3; l.style.backgroundColor = Color.white; Radius(l, 1); l.style.display = DisplayStyle.None; host.hierarchy.Add(l);
            var page = PlannerPlan.Tag(m); var t = c.Tag = new VisualElement { name = "olr-planner-carried", pickingMode = PickingMode.Ignore }; ClubStage.Dress(t); t.style.position = Position.Absolute; t.style.width = page.W * k; t.style.height = page.H * k; t.style.rotate = new StyleRotate(new Rotate(new Angle(2f, AngleUnit.Degree)));
            c.View = new ClubView("olr-planner-carried-view", "planner", _ => { }) { Small = k }; t.Add(c.View.Root); host.hierarchy.Add(t); c.View.Show(page); for (int i = 0; i < 6 && !c.View.Pump(4); i++) { }
        }
        c.Tag.style.left = at.x - o.x + 10; c.Tag.style.top = at.y - o.y + 8; var (x, y) = Point(at); var to = PlannerPlan.Lands(V, x, y, c.Man); if (to is { } q0 && (q0.On.Kind == "tray" && c.In is "tray" or "others")) to = null; c.To = to; c.Tag.style.opacity = to == null ? 0.6f : 1f;
        if (to is { On.Kind: not "tray" } q) { var s = c.Line.style; s.left = q.X * k; s.top = q.Y * k; s.width = q.W * k; s.display = DisplayStyle.Flex; } else c.Line.style.display = DisplayStyle.None;
    }
    private static void Dropped(Carry c, PlannerPlan.Landing to)
    {
        var f = PlannerRead.F; PlanSeat Seat(int i) => i >= 0 && i < f.Seats.Count ? f.Seats[i] : null; var from = c.In is "card" or "cell" or "side" ? Seat(c.Seat) : null; if (to.On.Kind == "tray") { if (from != null) PlannerWrite.Want(PlannerRule.Put(f.Plans, c.Man, c.Season, from, c.Season, null, 0)); return; }
        if (Seat(to.On.Seat) is not { } into) return; if (to.On.Season != c.Season) from = null; PlannerWrite.Want(PlannerRule.Put(f.Plans, c.Man, c.Season, from, to.On.Season, into, to.K)); if (V.Mode == "pitch") V.Seat = to.On.Seat; V.Man = c.Man; _change++;
    }

    // ---- presses ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    // Where FM didn't take a change twice the way to its own page is offered beside the words; the page itself stays (owner 1 Jan 2027: "and then it reverts back to FM's own")
    private static void TheirPage() { Note("FM's own page chosen"); _away = true; Stage.ToFm("Back to Squad Planner"); }
    private static void Clicked(string what)
    {
        try
        {
            _pressed = Time.realtimeSinceStartup; var p = what.Split(':'); if (p[0] == "man" && p.Length > 3 && int.TryParse(p[1], out int s) && int.TryParse(p[2], out int i)) { Holds(what, what.Substring(p[0].Length + p[1].Length + p[2].Length + 3), s, i); return; } Act(what);
        }
        catch (Exception e) { Note($"{what.Split(':')[0]}: {Hover.FirstLine(e.Message)}"); }
    }
    private static void Act(string what)
    {
        int c = what.IndexOf(':'); string verb = c < 0 ? what : what.Substring(0, c), of = c < 0 ? "" : what.Substring(c + 1); var f = PlannerRead.F; int.TryParse(of, out int n); var seat = V.Seat >= 0 && V.Seat < f.Seats.Count ? f.Seats[V.Seat] : null; string menu = V.Menu; if (verb is not ("cols" or "stay")) V.Pick.Open = false;
        switch (verb)
        {
            case "stay": return; case "theirs": TheirPage(); break; case "season": V.Season = Math.Clamp(n, 0, PlannerRule.Seasons - 1); V.Tray = V.Side = 0; V.Menu = ""; if (V.From == "ask") PlannerRead.Again("asks"); break; case "mode": V.Mode = of; V.Menu = ""; break;
            case "menu": if (of == "stay") return; V.Menu = of == menu ? "" : of; break; case "undo": PlannerWrite.Undo(); break; case "filter": V.Filter = Math.Clamp(n, 0, PlannerRule.Filters.Length - 1); V.Menu = ""; break;
            case "tactic": V.Menu = ""; Tactic(n); break; case "copy": V.Menu = ""; PlannerWrite.Copy(V.Season, of == "both" ? Enumerable.Range(0, PlannerRule.Seasons) : new[] { n }); break; case "ask": PlannerWrite.Ask(V.Season, n, seat?.List ?? -1); break;
            case "seat": if (V.Seat != n) { V.Seat = n; V.Side = 0; } break; case "man": { var p = of.Split(':', 3); if (p.Length < 3) return; if (V.Mode == "pitch" && int.TryParse(p[1], out int i) && i >= 0 && i != V.Seat) { V.Seat = i; V.Side = 0; } else if (V.Mode == "all") { Act($"open:{p[1]}:{p[0]}:{p[2]}"); return; } V.Man = p[2]; break; }
            case "open": { var p = of.Split(':', 3); if (p.Length > 1 && int.TryParse(p[1], out int s)) V.Season = Math.Clamp(s, 0, PlannerRule.Seasons - 1); if (int.TryParse(p[0], out int i) && i >= 0) V.Seat = i; if (p.Length > 2) V.Man = p[2]; V.Side = 0; V.Mode = "pitch"; break; }
            case "tray": V.Tray = of == "-" ? Math.Max(0, V.Tray - 5) : n; break; case "side": V.Side = n; break; case "from": V.From = of; V.Menu = ""; if (of == "ask") PlannerRead.Again("asks"); break; case "list": V.Form = of == "form"; V.Sort = ""; break; case "sort": V.Sort = of; break;
            case "order": { int q = of.IndexOf(':'); if (q < 0 || seat == null || !int.TryParse(of.Substring(0, q), out int k)) break; string id = of.Substring(q + 1); V.Man = id; PlannerWrite.Want(PlannerRule.Put(f.Plans, id, V.Season, seat, V.Season, seat, k)); break; }
            case "add": if (seat != null) { V.Man = of; PlannerWrite.Want(PlannerRule.Put(f.Plans, of, V.Season, null, V.Season, seat, PlannerRule.Of(f, V.Season, seat).Count)); } break; case "drop": if (seat != null) PlannerWrite.Want(PlannerRule.Put(f.Plans, of, V.Season, seat, V.Season, null, 0)); break;
            case "find": if (n >= 0 && n < f.Seats.Count) { V.Seat = n; Find(f.Seats[n]); } break;
            case "cols": { var list = PlannerPlan.List(V); int was = V.Cols.Version; if (!ColumnMenu.Press(of, V.Cols, list, V.Pick, x => PlannerPlan.ColumnAt(V, Stage.W, x))) return; V.Menu = ""; if (V.Cols.Version != was) ColumnStore.Save(list); break; }
        }
        _change++;
    }

    // Find Players for a place: which of the eleven, its position, and for a later season somebody for the future
    private static void Find(PlanSeat s)
    {
        var (place, mask) = PlannerRule.Stands(PlannerRead.F, s);
        if (!RecruitPages.Find(place, mask, V.Season > 0)) Note("no way to Find Players");
    }

    // Another tactic: FM's own page under ours is told, as its drop-down tells it, and all is read for it
    private static void Tactic(int no)
    {
        var f = PlannerRead.F; if (no == f.Tactic || !f.Tactics.Exists(t => t.No == no)) return; if (!Tell(no)) Note("FM's page has no tactic to change: only ours is at another");
        _pickedAt = Time.realtimeSinceStartup; _tactic = double.NaN; _told = 0; PlannerWrite.Others(); PlannerRead.Keep(no); f.PlansIn = false; f.Lists.Clear(); f.Seats.Clear(); f.Stars.Clear(); f.Plans = PlannerRule.None(0); V.Seat = -1; Note($"tactic {no} chosen");
    }
}
