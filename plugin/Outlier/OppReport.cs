using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// For the build after 0.11 (Nathan 23 Dec 03:22, on 0.11: "Opposition report could be cleaner"; 03:44 "Build it as drawn": Fm Skin/
// screens/opposition/v5-report-cleaner.png): a team report's Overview as one page of Outlier's, the club overview's look. ReportPlan says
// what goes where, ClubView draws it; here is what FM is asked and when, and FM's page behind it.
//
//  * The page stands in the scroll view of FM's tiles (its viewport), as large as that is at any time, and FM's tiles are out of sight
//    under it, still filling: the shirt's picture, the wheel's figures and the links to the news are taken from them.
//  * The eleven and the shapes are OppShape's, read as in 0.11 (Quiet).
//  * FM's page is held until this one is drawn (Fade.Await; its cap at most). It is drawn once all is in, or FirstAt after the page came
//    with what there is; a tile that says more later is made again in its place. "None" is said only once FM has answered.
//  * A report read before in this session is drawn from that at once, and read again behind.
//  * Too little room (16:9), no team, or a fault: FM's tiles, tidied as in 0.11 (OppShape's column, OppPage).
// Read only. [Views] OppositionReport. Log: "oppreport:".
internal static class OppReport
{
    private const string Part = "oppreport";
    private const float FirstAt = 0.24f, TeamBy = 2.5f, RoomBy = 1.5f, Cap = 2f, ShirtBy = 1.5f, WheelAsk = 0.6f, Settling = 0.5f, Every = 0.3f, Gone = 20f, Pause = 0.12f, WheelBy = 6f, Stale = 0.4f;
    private const int Stories = 8, Kept = 4;

    private sealed class Reading
    {
        public readonly ReportFacts F = new();
        public readonly ClubAsk A = new(Part) { Stays = true };
        public TypedValue Team;
        public float From;
        public bool Final;                      // FM has said what it will (F.Settled)
        public int Shape = -1;                  // OppShape's words taken over
        public readonly List<(string Text, string Hint)> Notes = new();
        public readonly List<Game> Games = new();
        public Game Met;
        public bool HomeDone, AwayDone, WheelAsked, WheelIn;
        public List<TypedValue> Points;
        public string Days = "";
        public float TilesFrom, WheelNext;      // FM's tiles are about this team from then on; when their chart is looked for next
        // FM said nothing at all about them: not "none", but no answer
        public bool Void => !F.Team.Is || Games.Count == 0 && !F.Boss.Is && F.Men.Count == 0;
        public void End() => A.End();
    }

    private static VisualElement _tile, _left, _grid, _view, _host;   // FM's tile the page is known by; one left to FM; the tiles' holder, the viewport, Outlier's page
    private static ClubView _page;
    private static Reading _r, _next;                // drawn from; read behind it
    private static readonly Dictionary<string, Reading> Seen = new(StringComparer.Ordinal);
    private static readonly List<string> Order = new();
    private static TypedValue _team, _ours;
    private static float _w, _h, _k = 1, _since, _look, _drawnAt, _goneAt = -1f, _shirtFrom;
    private static int _built = -1, _faults, _notes, _pages;
    private static bool _broken, _shown, _oursAsked, _shirtSeen, _switched;

    private static void Note(string s) { if (_notes++ < 24) Out.Line($"{Part}: {s}"); }

    // ---- FM's page ---------------------------------------------------------------------------------------------------------------------

    // The page's own tile, from the census. True: the page is Outlier's; false: FM's tiles, for OppShape and OppPage to see to.
    public static bool Notice(VisualElement tile)
    {
        if (_broken || !Settings.On("OppositionReport") || Settings.PartOff(Part) || Settings.PartOff("oppshape")) return false;
        if (_left != null && _left.Pointer == tile.Pointer && _left.panel != null) return false;
        if (OppShape.Broken) return false;
        if (_tile != null && _tile.Pointer == tile.Pointer) return true;
        Drop();
        _left = null;
        _tile = tile; _since = Time.realtimeSinceStartup; _look = 0;
        var me = tile;
        Fade.Await(tile, () => _broken || _shown || _tile == null || _tile.Pointer != me.Pointer);
        return true;
    }

    public static void NewSave()
    {
        Drop();
        Seen.Clear(); Order.Clear(); _left = null;
    }

    private static void Drop()
    {
        _r?.End(); _next?.End();     // the facts of the kept ones stay
        _r = _next = null;
        try { _page?.Dispose(); } catch { }
        try { _host?.RemoveFromHierarchy(); } catch { }
        ShowTiles(true);
        OppShape.Rest();
        _tile = _grid = _view = _host = null; _page = null; _team = _ours = null;
        _w = _h = 0; _built = -1; _goneAt = -1f; _shown = _oursAsked = _shirtSeen = _switched = false;
    }

    private static void ShowTiles(bool on)
    {
        if (_grid == null) return;
        try { _grid.style.display = on ? StyleKeyword.Null : DisplayStyle.None; } catch { }
    }

    // FM's tiles, tidied as before this page
    private static void Leave(string why)
    {
        var t = _tile;
        Drop();
        _left = t;
        Note(why);
        if (t?.panel == null || !Settings.On("NextOpposition")) return;
        OppShape.Notice(t); OppPage.Notice(t);
    }

    public static void Tick(float now)
    {
        if (_broken || _tile == null) return;
        try { Live(now); }
        catch (Exception e)
        {
            // a fault costs the page it came on; the third in a row, this page for the session
            _broken = ++_faults >= ClubStage.MaxFaults;
            string said = $"{(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}";
            if (_r?.F.Team.Is == true) { Seen.Remove(_r.F.Team.Name); Order.Remove(_r.F.Team.Name); }   // what was read may be what it fell over
            try { Leave(said); } catch { }
        }
    }

    private static void Live(float now)
    {
        if (_tile.panel == null)
        {
            // FM may bring the same page back: it stands as it was for a while
            if (_goneAt < 0) _goneAt = now;
            else if (now - _goneAt > Gone) Drop();
            return;
        }
        if (_goneAt >= 0)
        {
            _goneAt = -1f; _look = 0; _since = now;
            if (_page != null && _r != null) Again(now, true);
        }
        if (_page == null && !Mount(now)) return;
        if (now >= _look)
        {
            _look = now - _since < Settling ? now : now + Every;
            if (!Room(now)) return;
            Whose();
        }
        if (_r == null) { if (now - _since > TeamBy) Leave($"no team behind the page ({(_team == null ? "none" : "no answer")}, {(_ours == null ? "nor" : "but")} the one the report is for): FM's tiles shown"); else Begin(now); return; }
        var on = _next ?? _r;
        if (!on.A.Empty) on.A.Pump(Idle.ForPage());
        if (OppShape.Failed) { Leave("the expected eleven could not be read: FM's tiles shown"); return; }
        Follow(on, now);
        if (on == _r && now - _r.From > TeamBy && _r.Void) { Leave($"FM said nothing about this team: its tiles shown (not answered: {_r.A.Missing})"); return; }
        if (_next is { Final: true })
        {
            // no answers this time: what is drawn stays
            if (_next.Void) _next.End();
            else { _r.End(); _r = _next; Keep(_r); _built = -1; }
            _next = null;
        }
        Paint(now);
    }

    // Outlier's page over FM's tiles, once FM has laid them out
    private static bool Mount(float now)
    {
        var grid = _tile.hierarchy.parent;
        VisualElement view = null;
        for (var e = grid; e != null && view == null; e = e.hierarchy.parent)
        {
            // from here up FM changes between the page's tabs: a page put there could stay over another
            string type = e.GetIl2CppType().Name;
            if (type.Contains("Switch") || type.Contains("MultiGrid")) break;
            if (e.name == "unity-content-viewport") view = e;
        }
        if (view == null || !ClubStage.Room(view, ReportPlan.MinW, ReportPlan.MinH, out float w, out float h, out float k))
        {
            if (now - _since > RoomBy) Leave("FM's page is not made as expected: its tiles shown");
            return false;
        }
        if (!ReportPlan.Fits(w, h))
        {
            // a page still settling is not a small one
            if (now - _since > 0.1f) Leave($"the page is {w:0} x {h:0}, Outlier's needs {ReportPlan.MinW:0} x {ReportPlan.MinH:0}: FM's tiles shown");
            return false;
        }
        BlackBox.Made("oppreport");
        _grid = grid; _view = view; _w = w; _h = h; _k = k;
        _host = new VisualElement { name = "olr-opp-report" };
        var s = _host.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.width = w * k; s.height = h * k;
        s.overflow = Overflow.Hidden;
        s.backgroundColor = Hex(Olr.Deep);
        _page = new ClubView("olr-opp-report-view", Part, Clicked) { Small = k };
        _host.Add(_page.Root); ThemeUi.Page(_host);
        ClubStage.Into(view, _host);
        ShowTiles(false);
        return true;
    }

    // False: the page was left to FM
    private static bool Room(float now)
    {
        if (!ClubStage.Room(_view, ReportPlan.MinW, ReportPlan.MinH, out float w, out float h, out float k) || Math.Abs(w - _w) <= 0.5f && Math.Abs(h - _h) <= 0.5f && Math.Abs(k - _k) <= 0.002f) return true;
        if (!ReportPlan.Fits(w, h)) { Leave($"the page became {w:0} x {h:0}: FM's tiles shown"); return false; }
        _w = w; _h = h; _k = k; _page.Small = k;
        _host.style.width = w * k; _host.style.height = h * k;
        _built = -1;
        return true;
    }

    // Another team on the same page: begun again
    private static void Whose()
    {
        if (_team == null || Fm.Context(_tile, "team", out _, true) is not { } t || t.Get() == null) return;
        bool same; try { same = t.Equals(_team); } catch { same = true; }
        if (same) return;
        _r?.End(); _next?.End();
        _r = _next = null; _team = null; _switched = true; _since = Time.realtimeSinceStartup; _built = -1;
    }

    // ---- a reading ----------------------------------------------------------------------------------------------------------------------

    private static void Begin(float now)
    {
        if (_team == null) { if (Fm.Context(_tile, "team", out _, true) is { } t && t.Get() != null) _team = Fm.Rewrap(t); }
        if (_team == null) return;
        // the team the report is for: the page's, else the manager's
        _ours ??= Fm.Context(_tile, "teamrequestingreport", out _, true) is { } o && o.Get() != null ? Fm.Rewrap(o) : null;
        bool who = ClubOurs.Who(now);
        if (_ours == null && !_oursAsked) { _oursAsked = true; Fm.Once("game.GameCurrentManager.team", v => { try { if (v?.Get() != null) _ours ??= Fm.Rewrap(v); } catch { } }); }
        if (!who || _ours == null && now - _since < 0.25f) return;
        // read before in this session: drawn from that at once, and read again behind it
        string known = null;
        foreach (var (name, r) in Seen) { try { if (r.Team.Equals(_team)) { known = name; break; } } catch { } }
        if (known != null) { _r = Seen[known]; Note($"{known}: drawn from this session's reading"); Again(now, false); }
        else { OppShape.Read(_tile, true, true); _r = Start(now); }
        Whole(_r);
        _shirtFrom = now; _built = -1;
    }

    // Everything once more, behind what is drawn. back: FM brought the page back, and its tiles may be about another team now
    private static void Again(float now, bool back)
    {
        if (back) { Whose(); if (_r == null) return; }
        OppShape.Read(_tile, true, false);
        _next?.End();
        _next = Start(now);
    }

    private static void Keep(Reading r)
    {
        if (!r.F.Team.Is) return;
        string n = r.F.Team.Name;
        Seen[n] = r; Order.Remove(n); Order.Add(n);
        while (Order.Count > Kept) { Seen.Remove(Order[0]); Order.RemoveAt(0); }
    }

    private static Reading Start(float now)
    {
        var r = new Reading { Team = _team, From = now, TilesFrom = _switched ? now + Stale : now };
        var f = r.F; var a = r.A; var t = _team;
        a.At = ClubAsk.PlaceOf(null, t, null, true, null, ("teamrequestingreport", _ours), ("previousamount", TypedValue.Create(6)), ("futureamount", TypedValue.Create(12)), ("number", TypedValue.Create(Stories)));
        f.Team.Ref = t.Get();
        a.Named(t, "", f.Team);
        if (_ours != null)
        {
            a.Named(_ours, "", f.Us);
            a.Ask(_ours, "IsContextTeamNextOpponent", v => f.Next = ClubAsk.Yes(v));
            a.Text(_ours, "NextMatchDaysText", s => r.Days = s);
            // the last between us
            a.Ask(t, "PreviousMeetings.LastFixture", v =>
            {
                if (v.Get() == null) return;
                r.Met = Row(r, Fm.Rewrap(v));
            });
        }
        a.Text(t, "NextOppositionThreatLevelAssessment", s => f.Threat = s);
        a.List(t, "FixtureList", rows => { r.Games.Clear(); foreach (var row in rows) r.Games.Add(Row(r, row)); }, most: 24);
        a.List(t, "NextFixture.TeamNews", rows =>
        {
            r.Notes.Clear(); f.Absent.Clear();
            foreach (var row in rows)
            {
                int at = r.Notes.Count;
                r.Notes.Add(("", ""));
                a.Words(row, "Text", s => { if (at < r.Notes.Count) r.Notes[at] = (s, r.Notes[at].Hint); });
                a.Words(row, "Hint", s => { if (at < r.Notes.Count) r.Notes[at] = (r.Notes[at].Text, s); }, false);
            }
        }, most: 20);
        foreach (bool home in new[] { true, false })
        {
            uint? back = null, fore = null;
            void Set()
            {
                if (back is not { } b || fore is not { } g) return;
                var was = home ? f.Home : f.Away;
                var k = new Kit { Back = b, Fore = g, Pic = was?.Pic, Dye = was?.Dye };
                if (home) f.Home = k; else f.Away = k;
            }
            string kit = home ? "KitHome" : "KitAway";
            a.Ask(t, kit + ".BackgroundColour", v => { back = ClubAsk.Colour(v); Set(); });
            a.Ask(t, kit + ".ForegroundColour", v => { fore = ClubAsk.Colour(v); Set(); });
        }
        a.Named(t, "Manager", f.Boss);
        a.Text(t, "Manager.Nation.Name", s => f.Nation = s);
        a.Num(t, "Manager.ManagerReputation", n => f.Fame = DealRule.Stars.Halves(n, n));
        a.Text(t, "Manager.ContextTeamGamesWonRatioString", s => (f.Won, f.Managed) = ReportPlan.Ratio(s));
        a.Text(t, "Manager.PreferredMentality", s => f.Mentality = s);
        a.Text(t, "Manager.PreferredPressing", s => f.Pressing = s);
        a.Text(t, "Manager.PreferredMarking", s => f.Marking = s);
        a.Words(t, General + "PerformanceSummaryExtended", s => f.Summary = s);
        if (ClubOurs.Human != null) a.List(ClubOurs.Human, "HumanTeamStories", rows =>
        {
            f.Stories.Clear();
            foreach (var row in rows)
            {
                var s = new Story();
                f.Stories.Add(s);
                a.Words(row, "NewsTitleString", x => s.Title = x);
                a.Text(row, "NewsItemAgeRoundedString", x => s.Age = x, false);
            }
        }, most: Stories);
        return r;
    }
    private const string General = "KeyFindingsVisuals.GeneralPerformanceVisual.";

    private static Game Row(Reading r, TypedValue row)
    {
        var a = r.A;
        var g = new Game { Result = 2, One = new(), Two = new() };
        a.Named(row, "HomeTeam", g.One);
        a.Named(row, "AwayTeam", g.Two);
        a.Named(row, "Competition", g.Comp, 2);
        a.Ask(row, "FixtureDate", v => g.Day = ClubRead.Day(ClubAsk.Str(v)));
        a.Text(row, "KickoffTime", s => g.Time = s, false);
        a.Text(row, "Stadium.Name", s => g.Ground = s, false);
        a.Ask(row, "HasFinalResult", v => g.Over = ClubAsk.Yes(v));
        a.Num(row, "HomeScore", n => g.OneN = n, false);
        a.Num(row, "AwayScore", n => g.TwoN = n, false);
        a.Text(row, "MatchVenueShort", x => g.Neutral = x.StartsWith("N", StringComparison.OrdinalIgnoreCase), false);
        return g;
    }

    // What comes from elsewhere than its own asks: OppShape, and FM's tiles
    private static void Follow(Reading r, float now)
    {
        if (OppShape.Version != r.Shape && OppShape.Known) { r.Shape = OppShape.Version; OppShape.Give(r.F); r.A.Version++; }
        Shirts(r, now);
        Figures(r, now);
        if (!r.Final && OppShape.In && r.A.Settled(now, r.F.Team.Is, Cap)) { r.Final = r.F.Settled = true; r.A.Version++; if (r == _r) Keep(r); if (_pages < 8) Note($"{r.F.Team.Name}: all in after {(now - r.From) * 1000:0} ms ({r.A.Count} asks; not answered: {r.A.Missing})"); }
        Links(r, now);
    }

    // From the answers to what the page says
    private static void Whole(Reading r)
    {
        var f = r.F;
        bool Them(string n) => n == f.Team.Name;
        foreach (var g in r.Games) g.Side(Them);
        f.Games.Clear();
        f.Games.AddRange(r.Games.Where(g => g.Opp.Is).OrderBy(g => ClubRead.DayNumber(g.Day)));
        r.Met?.Side(Them);
        f.Days = f.Next ? r.Days : "";          // the days are to our next match
        f.Meeting = r.Met is { Over: true, Score: not "" } ? r.Met : null;
        f.Absent.Clear();
        foreach (var (text, hint) in r.Notes) if (ReportPlan.Read(text, hint) is { } a) f.Absent.Add(a);
        f.Stories.RemoveAll(s => f.Settled && s.Title == "");
        Wheel(r);
    }

    // ---- from FM's tiles -------------------------------------------------------------------------------------------------------------------

    private static VisualElement Tile(string hint)
    {
        for (int i = 0; _grid != null && i < _grid.hierarchy.childCount; i++) if (_grid.hierarchy[i] is { } c && (c.name ?? "").Contains(hint)) return c;
        return null;
    }

    // The shirts' own pictures: FM's Upcoming Match has named them (and the colours they are dyed in) for its own image
    private static void Shirts(Reading r, float now)
    {
        if (now < r.TilesFrom || now - r.From > ShirtBy) return;
        foreach (bool home in new[] { true, false })
        {
            if (home ? r.HomeDone : r.AwayDone) continue;
            var k = home ? r.F.Home : r.F.Away;
            if (k == null) continue;
            var img = Tile("Upcoming")?.Q(home ? "SIVisible_HomeKit" : "SIVisible_AwayKit", (string)null)?.Q("KitImage", (string)null)?.TryCast<SIImage>();
            string id = img?.m_imageAddressableID;
            if (string.IsNullOrEmpty(id) || Missing.Contains(id)) continue;
            static uint C(Color32 c) => (uint)(c.r << 16 | c.g << 8 | c.b);
            k = new Kit { Back = k.Back, Fore = k.Fore, Pic = id, Dye = img.m_shouldReplaceColours ? new[] { C(img.m_redReplacementColour), C(img.m_greenReplacementColour), C(img.m_blueReplacementColour) } : null };
            if (home) { r.F.Home = k; r.HomeDone = true; } else { r.F.Away = k; r.AwayDone = true; }
            r.A.Version++; _shirtSeen = false; _shirtFrom = now;
        }
    }

    private static readonly HashSet<string> Missing = new();     // pictures that did not load

    // FM's picture of the shirt did not come: Outlier's own instead
    private static void Shirt(float now)
    {
        if (_shirtSeen || !_shown || now - _shirtFrom < ShirtBy) return;
        _shirtSeen = true;
        var i = _page.Root.Q(ClubView.ShirtName, (string)null)?.TryCast<SIImage>();
        if (i == null || i.image != null || i.sprite != null) return;
        foreach (var k in new[] { _r.F.Home, _r.F.Away }) if (k?.Pic != null) { Missing.Add(k.Pic); k.Pic = null; }
        Note("FM's picture of the shirt did not load: Outlier's drawn");
        _built = -1;
    }

    // The wheel's figures: as FM's tile drew them; a tile without its chart, FM's list of them
    private static void Figures(Reading r, float now)
    {
        if (r.WheelIn || now < r.TilesFrom || now < r.WheelNext || now - r.From > WheelBy) return;
        r.WheelNext = now + (_shown ? 0.1f : 0f);
        if (ClubScale.Hold(r.Team, now)) { r.WheelNext = now; return; }       // their league's clubs, for its scale
        if (Spokes(Tile("GeneralPerformance")) is { } l) { ClubScale.Put(l); r.WheelIn = true; r.F.Wheel.Clear(); r.F.Wheel.AddRange(l); r.A.Version++; return; }
        if (r.WheelAsked || now - r.From < WheelAsk) return;
        r.WheelAsked = true;
        r.A.List(r.Team, General + "DataPointList", rows => r.Points = rows, false, most: 16);
    }
    // The figures of the wheel FM drew in a tile; null: none there
    internal static List<Spoke> Spokes(VisualElement tile)
    {
        if (tile == null || Chart(tile, 0) is not { } ch || ch.m_dataSeriesList is not { Count: > 0 } series || series[0]?.DataPoints is not { Count: >= 3 } dps) return null;
        var l = new List<Spoke>();
        for (int i = 0; i < dps.Count; i++)
        {
            var d = dps[i];
            Record rec = null;
            try { rec = d?._DataRef_k__BackingField?.TryCast<Record>(); } catch { }
            if (Of(rec) is { } s) { s.Less |= d.IsNegativeField; l.Add(s); }
        }
        return l.Count >= 3 ? l : null;
    }
    private static void Wheel(Reading r)
    {
        if (r.WheelIn || r.Points == null) return;
        var l = new List<Spoke>();
        foreach (var p in r.Points) { Record rec = null; try { rec = p.Get()?.TryCast<Record>(); } catch { } if (Of(rec) is { } s) l.Add(s); }
        r.Points = null;
        if (l.Count < 3) return;
        ClubScale.Put(l); r.WheelIn = true; r.F.Wheel.Clear(); r.F.Wheel.AddRange(l);
    }
    private static FMSpiderChart Chart(VisualElement e, int depth)
    {
        if (e == null || depth > 30) return null;
        if (e.TryCast<FMSpiderChart>() is { } c) return c;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Chart(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }
    // the same of FM's row itself, and FM's short name for it (TeamFigures)
    internal static Spoke Of(TypedValue row) { try { return Of(row?.Get()?.TryCast<Record>()); } catch { return null; } }
    internal static string ShortOf(TypedValue row)
    {
        try { var rec = row?.Get()?.TryCast<Record>(); uint id = Charts.Id("StatNameLabelShort"); return rec != null && rec.ContainsKey(id) ? ClubRead.Said(ClubAsk.Str(rec[id])) : ""; }
        catch { return ""; }
    }
    private static Spoke Of(Record rec)
    {
        if (rec == null) return null;
        double N(string name) => Charts.Field(rec, null, name) ?? double.NaN;
        string T(string name) { try { uint id = Charts.Id(name); return rec.ContainsKey(id) ? ClubRead.Said(ClubAsk.Str(rec[id])) : ""; } catch { return ""; } }
        var s = new Spoke { Whole = T("StatNameLabel"), Value = N("SubjectStatValue"), Mean = N("ComparisonStatValue"), Low = N("MinStatValue"), High = N("MaxStatValue"), Less = N("IsNegativeVariableType") == 1 };
        s.Label = ReportPlan.Called(T("StatNameLabelShort"), s.Whole);
        return s.Label == "" || double.IsNaN(s.Value) ? null : s;
    }

    // FM's own ways to the news: its heading, and the stories its tile has a button for. Seen once, a click looks for it again.
    private static float _linksAt;
    private static void Links(Reading r, float now)
    {
        if (now < _linksAt || r.F.AllNews && r.F.Stories.All(s => s.Opens)) return;
        _linksAt = now + (now - r.From < 2f ? 0.2f : 2f);
        var tile = Tile("News");
        if (tile == null) return;
        if (!r.F.AllNews && Heading(tile) != null) { r.F.AllNews = true; r.A.Version++; }
        foreach (var s in r.F.Stories) if (!s.Opens && s.Title != "" && Button(tile, s.Title, 0) != null) { s.Opens = true; r.A.Version++; }
    }
    private static SIButton Heading(VisualElement tile) => tile.Q("title-link-button", (string)null)?.TryCast<SIButton>();
    internal static SIButton Button(VisualElement e, string title, int depth)
    {
        if (e == null || depth > 30) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Button(e.hierarchy[i], title, depth + 1) is { } hit) return hit;
        return e.TryCast<SIButton>() is { } b && Says(b, title, 0) ? b : null;
    }
    internal static bool Says(VisualElement e, string title, int depth)
    {
        if (depth > 12) return false;
        if (e.TryCast<TextElement>() is { } t && Plain(t.text) == title) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Says(e.hierarchy[i], title, depth + 1)) return true;
        return false;
    }
    internal static string Plain(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return ClubRead.Said(ManagerPlan.Prose(s.IndexOf('\x02') >= 0 ? s : Fm.Text(s)).Replace("\n", " "));
    }

    private static void Clicked(string what)
    {
        try
        {
            if (_r == null || Tile("News") is not { } tile || !what.StartsWith("news:")) return;
            SIButton b = null;
            if (int.TryParse(what.Substring(5), out int i) && i >= 0 && i < _r.F.Stories.Count) b = Button(tile, _r.F.Stories[i].Title, 0);
            b ??= Heading(tile);
            if (b == null) { Note("FM's link to the news not found"); return; }
            b.Submit();
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // ---- on screen ------------------------------------------------------------------------------------------------------------------------

    private static void Paint(float now)
    {
        // FM's first answers come over a few frames: nothing is drawn of them until they are in, or it is time
        if (_built < 0 && !_r.Final && now - _r.From < FirstAt) return;
        if (_built != _r.A.Version && !_page.Busy && (_built < 0 || now - _drawnAt >= Pause))
        {
            _built = _r.A.Version; _drawnAt = now;
            Whole(_r);
            _page.Show(ReportPlan.Build(_r.F, _w, _h));
        }
        bool done = _page.Pump(_shown ? 1.5 : 12);
        if (_shown) Shirt(now);
        if (!done || _shown) return;
        _shown = true; _faults = 0; _shirtFrom = now;
        if (_pages++ < 8) Note($"{_r.F.Team.Name}: shown {(now - _since) * 1000:0} ms after FM's page, {_w:0} x {_h:0}, {_page.Made} elements ({(_r.Final ? "all in" : "still open: " + _r.A.Missing)}; eleven {_r.F.Men.Count}, wheel {_r.F.Wheel.Count}, {_r.F.Games.Count} matches, {_r.F.Stories.Count} stories)");
    }
}
