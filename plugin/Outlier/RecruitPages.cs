using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.22: the recruitment section (owner 22 Dec 22:28 "a complete recruitment overhaul", 22:44 "Build it as drawn"). Since
// the version after 0.55 two pages: Find Players with Compare, in the place of Targets and Scouting (owner 1 Jan 2027: "I can't
// understand why scouting and targets are two separate things", 16:31 "Build it as drawn"; the row Scouting of the side list), and
// Transfers (Deals in the code), each in the place of one of FM's pages, which stays a click away. After 0.58.1 a third one, Scout Reports, in
// the place of FM's (RecruitReports.cs). Squad Planner is FM's own again since
// 0.10.23 (owner 23 Dec 00:17: "This isn't the squad planner I'm familiar with"). RecruitRead reads what
// they say, the plan files say what goes where, ClubView draws it, ClubStage puts it in FM's page's place. Here: when.
//
//  * One reading serves both. It is made once the career has loaded and again after a Continue, in quiet moments, a
//    millisecond a frame: a page opens with everything on it. It is made again when something it says has changed in FM (a focus, the
//    shortlist, the leagues of the data list: RecruitWhen), before a page is opened; a tile that says something else is made again.
//  * The transfer offers and the budgets are read on their own, in a few frames (0.13, RecruitOffers).
//  * A page opened before there is a reading fills as FM answers.
//  * Scouting is one of FM's standing screens: FM keeps it, and so its page is kept too, and brought up to date out of sight.
//  * Where a page doesn't fit (RecruitDraw.Fits), for a national team, or on a fault, FM's is shown.
//
// Read only, but for what FM's own buttons do. [Views] Recruitment.
internal static partial class RecruitPages
{
    private const float Enough = 1.2f, HoldCap = 1.8f, FindCard = 1.5f, OldAfter = 10f;

    private sealed class Slot
    {
        public string Key = "", Panel = "", Back = "";
        public Func<Recruiting, float, float, Bx> Build;
        public bool Keep;
        public ClubStage Stage;
        public VisualElement Page, On, Left;        // FM's: waiting for ours, under ours, left as it is
        public float At, GoneAt = -1f, Look, DrawnAt;
        public bool Seen, Shown, Held;
        public int Built = -1, Spent;
    }

    private static readonly RecruitView V = new() { Cols = ColumnStore.Book };
    // Find Players, in the place of FM's recruitment page (the row Scouting of the side list); Scout Reports in the place of FM's scout reports
    private static readonly Slot Finder = New("find players", "RecruitmentScreen", "Back to Scouting", (f, w, h) => Found(f, w, h), true),
        Reports = New("scout reports", "RecruitmentPlayerRecommendationsCard", "Back to Scout Reports", (f, w, h) => Reported(f, w, h)),
        Deals = New("deals", "RecruitmentTransferActivityTool", "Back to Transfer Activity", (f, w, h) => DealsPlan.Build(f, V, w, h));
    private static readonly Slot[] Slots_ = { Finder, Reports, Deals };

    private static Slot New(string key, string panel, string back, Func<Recruiting, float, float, Bx> build, bool keep = false)
    {
        var s = new Slot { Key = key, Panel = panel, Back = back, Build = build, Keep = keep };
        s.Stage = new ClubStage("olr-recruit-" + key, "recruit", w => Clicked(s, w)) { Home = true };
        return s;
    }

    private static bool _broken;
    private static int _notes, _pages, _faults, _change;   // _change: something of ours to draw again (the choice, a figure)
    private static void Note(string s) { if (_notes++ < 40) Out.Line("recruit: " + s); }
    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On("Recruitment");

    // ---- FM opens a page ---------------------------------------------------------------------------------------------------------

    private static VisualElement _root, _menu, _report;      // FM's holder of all screens, and in it of the standing ones and the others

    // Fade's hook for every screen FM opens. True: held out of sight until Outlier's page is there.
    internal static bool Opened(VisualElement element)
    {
        if (!Wanted || element == null) return false;
        Root(element);
        var s = Named(element);
        return s != null && Notice(s, element, "announced");
    }

    // A standing screen of FM's is not announced: a switch in it is turned as it is filled, before it is drawn
    internal static void Turned(VisualElement sw, int index)
    {
        if (!Wanted || Finder.Page != null || Finder.Seen) return;
        if (index < 0 || index >= sw.hierarchy.childCount || sw.hierarchy[index].name is not ("FM" or "FMC")) return;
        int up = 0;
        for (var e = sw.hierarchy.parent; e != null && up < 12; e = e.hierarchy.parent, up++)
            if (e.name == Finder.Panel) { Root(e); Notice(Finder, e, "filled"); return; }
    }

    private static void Root(VisualElement e)
    {
        if (_root?.panel != null) return;
        for (; e != null; e = e.hierarchy.parent)
            if (e.name == "MainUIDocument-container") { _root = e; _menu = _report = null; return; }
    }

    private static Slot Named(VisualElement e)
    {
        string n = e.name;
        if (string.IsNullOrEmpty(n) || !n.StartsWith("Recruitment", StringComparison.Ordinal)) return null;
        foreach (var s in Slots_) if (s.Panel == n) return s;
        return null;
    }

    private static bool Notice(Slot s, VisualElement panel, string how)
    {
        if (s.Left != null && s.Left.Pointer == panel.Pointer) return false;
        if (s.On != null && s.On.Pointer == panel.Pointer) return false;          // Live sees it come back
        if (s.Page != null && s.Page.Pointer == panel.Pointer) return s.Held;
        if (s.On != null) Drop(s);
        s.Page = panel; s.At = Time.realtimeSinceStartup; s.Shown = false; s.Left = null;
        s.Held = Fade.Hold(panel, () => _broken || s.Shown || s.Page == null && !s.Stage.On, HoldCap, 0.14f);
        if (_pages < 8) Note($"{s.Key}: FM's page {how}{(s.Held ? "" : ", in view")}");
        return s.Held;
    }

    // Those neither hook told of. A page FM only brings back is seen here: ten times a second, and every frame while FM is changing
    // pages (0.13: up to 0.1 s of "slow to load" was this)
    private static float _pollAt, _movedUntil = -1f;
    internal static void Moved() => _movedUntil = Time.realtimeSinceStartup + 0.6f;
    private static void Poll(float now)
    {
        if (now < _pollAt && now >= _movedUntil) return;
        _pollAt = now + 0.1f;
        if (_root?.panel == null) return;
        _menu ??= _root.Q("MenuBody", (string)null); _report ??= _root.Q("ReportBody", (string)null);
        foreach (var body in new[] { _menu, _report })
            for (int i = (body?.hierarchy.childCount ?? 0) - 1; i >= 0; i--)
            {
                var e = body.hierarchy[i];
                if (Named(e) is { } s && s.Page == null && (s.On == null || s.On.Pointer != e.Pointer) && ClubStage.Showing(e)) Notice(s, e, "seen");
            }
    }

    // Fade: this page of FM's lies under one of ours, all of it, and ours is drawn
    internal static bool Fills(VisualElement page) { foreach (var s in Slots_) if (s.Shown && s.On != null && s.On.Pointer == page.Pointer && s.Stage.On && !s.Stage.Away) return true; return false; }

    private static void Drop(Slot s)
    {
        s.Stage.Leave(); s.Stage.Home = true;
        s.On = s.Page = null; s.GoneAt = -1f; s.Seen = s.Shown = false; s.Built = -1; s.Spent = 0;
    }

    private static void ToFm(Slot s, string why)
    {
        var p = s.Page ?? s.On;
        Drop(s);
        s.Left = p;
        Note($"{s.Key}: {why}");
    }

    // A fault costs the page it came on
    private static void Fail(Slot s, Exception e)
    {
        _broken = ++_faults > ClubStage.MaxFaults;
        try
        {
            if (s != null) ToFm(s, "left to FM");
            if (_broken) Off(); else if (s == null) { _next?.End(); _next = null; _retryAt = Time.realtimeSinceStartup + 30f; }
        }
        catch { }
        Out.Line($"recruit: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
    }
    private static void Off() { Cols.End(); foreach (var s in Slots_) Drop(s); EndReads(); }

    internal static void NewSave()
    {
        try { Off(); } catch { }
        foreach (var s in Slots_) s.Left = null;
        _root = _menu = _report = null; _stale = false; _voids = 0; _retryAt = 0f; _wantAt = _leagueAt = -1f; _urgent = false;
        V.Pos = V.Sel = V.Offer = V.Show = ""; V.Pick.Open = false; V.Find.NewSave(); Cols.NewSave(); _chosenOf = null; _asked = null; _resort = false;
        RecruitOffers.NewSave(); RecruitScores.NewSave(); FindRead.NewSave(); NoDecision(); When.Clear(); _nobody = new Recruiting();
    }
    internal static void Stale() { _stale = true; _staleAt = Time.realtimeSinceStartup; RecruitOffers.Stale(); }

    // ---- each frame --------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) return;
        Slot at = null;
        try
        {
            if (!Settings.On("Recruitment")) { if (_own != null || _next != null || Slots_.Any(s => s.On != null)) Off(); return; }
            Poll(now);
            Reads(now);
            foreach (var s in Slots_) { at = s; if (s.Page != null) Place(s, now); if (s.Stage.On) Live(s, now); }
            at = null;
            var f = _own?.F; bool shown = Shown(); ToTab(now);
            Asked(f); Chosen(f, now, shown); Decisions(f, now); Shortlists(now, shown); Counted(f);
            Scores(f, now, shown);
            V.Find.Rep.Stamp = _change;
            if (FindRead.Step(f, V, now, shown, HashCode.Combine(_change, RecruitStore.Version))) _change++;
            Columns(f, now, shown);
        }
        catch (Exception e) { Fail(at, e); }
    }

    // The least room a page needs: Find Players by itself is drawn for a 16:9 screen too, its other two parts are made smaller there
    private static (float W, float H) Least(Slot s) => s == Deals ? (RecruitDraw.MinW, RecruitDraw.MinH) : FindPlan.Least(s == Reports ? "reports" : V.Find.Tab);
    // FM's page is there: is it ours to fill, and does it fit
    private static void Place(Slot s, float now)
    {
        float since = now - s.At;
        if (s.Page.panel == null) { if (since > 2f) Drop(s); return; }
        var card = s.Page.Q("Card-frame", (string)null);
        if (card == null) { if (since > FindCard) ToFm(s, "FM's page is not made as expected: left as it is"); return; }
        var (lw, lh) = Least(s);
        if (!ClubStage.Room(card, lw, lh, out float w, out float h, out float k)) { if (since > 3f) Drop(s); return; }
        if (w < lw || h < lh) { ToFm(s, $"the page is {w:0} x {h:0}, Outlier's needs {lw:0} x {lh:0}: FM's shown"); return; }
        if (!ClubOurs.Now(now) && ClubOurs.Club == null) { if (since > Enough) ToFm(s, "you manage no club: FM's shown"); return; }
        var team = Fm.Rewrap(Fm.Context(card, "team", out _));
        if (team?.Get() != null && ClubOurs.Team != null && !ClubOurs.IsTeam(team)) { ToFm(s, "another team's: FM's shown"); return; }
        var page = s.Page;
        if (!s.Stage.Mount(page, card, w, h, k)) { ToFm(s, "FM's page is empty: left as it is"); return; }
        s.On = page; s.Page = null; s.Built = -1; s.Seen = false; s.GoneAt = -1f; s.Look = 0f; s.Spent = 0;
    }

    // Outlier's page is on FM's
    private static void Live(Slot s, float now)
    {
        if (now >= s.Look || now < _movedUntil)
        {
            s.Look = now + 0.1f;
            bool seen = ClubStage.Showing(s.Stage.Card);
            if (seen && !s.Seen)
            {
                if (s.GoneAt >= 0) { s.At = now; s.GoneAt = -1f; }           // back
                if (s != Deals) { V.Find.Front = s == Reports; V.Pick.Open = false; V.Find.Open = V.Find.Rep.Open = ""; if (s == Reports) V.Find.Rep.Round++; _listsAt = -1f; _change++; }
                if (_own != null && RecruitWhen.Aged(now, _readAt) && _wantAt < 0) _wantAt = now + 0.6f;
            }
            else if (!seen && s.Seen) { s.GoneAt = now; s.Stage.Return(); if (s != Deals && (V.Pick.Open || V.Find.Open != "" || V.Find.Rep.Open != "")) { V.Pick.Open = false; V.Find.Open = V.Find.Rep.Open = ""; _change++; } }
            s.Seen = seen;
            if (!seen && !s.Keep && s.GoneAt >= 0 && now - s.GoneAt > 20f) { Drop(s); return; }
            var (lw, lh) = Least(s);
            if (seen && !s.Stage.Away && ClubStage.Room(s.Stage.Card, lw, lh, out float w, out float h, out float k) && s.Stage.Other(w, h, k, 2))
            {
                if (w < lw || h < lh) { ToFm(s, $"the page became {w:0} x {h:0}: FM's shown"); return; }
                s.Stage.W = w; s.Stage.H = h; s.Stage.K = k; s.Built = -1;
            }
        }
        if (s.Stage.Away || FmButton.Going(now)) return;          // (a button of FM's that was pressed is never taken away before FM has sent it on)
        var r = _own ?? _next;
        int stamp = HashCode.Combine(r?.From ?? 0f, r?.Stamp ?? 0, _change, RecruitOffers.Version, s != Deals ? HashCode.Combine(Cols.Version, RecruitStore.Version, RecruitStore.Waiting) : 0);
        if (!s.Seen && (_own == null || s.Built == stamp && s.Shown && !s.Stage.View.Busy || !Idle.Take(now, out _))) return;      // out of sight: kept up to date in quiet frames
        if (!s.Shown && Awaits(s, r, now - s.At)) return;
        if (s.Built != stamp && (!s.Shown || !s.Stage.View.Busy) && (s.Built == -1 || r == _own || now - s.DrawnAt > 0.25f))
        {
            long t0 = Stopwatch.GetTimestamp();
            s.Stage.View.Show(s.Build(r?.F ?? _nobody, s.Stage.W, s.Stage.H));
            s.Built = stamp == -1 ? 0 : stamp; s.DrawnAt = now;
            s.Spent += Us(t0);
        }
        long t1 = Stopwatch.GetTimestamp();
        bool done = s.Stage.View.Pump(!s.Shown ? 12 : s.Seen ? 2.5 : 0.8);
        if (!s.Shown) s.Spent += Us(t1);
        if (!done || s.Shown) return;
        s.Shown = true; _faults = 0;
        if (_pages++ < 12)
            Note($"{s.Key} shown {(now - s.At) * 1000:0} ms after FM's page ({(_own != null ? "read ahead" : r != null ? "while it is read" : "nothing read yet")}, {s.Stage.View.Made} elements in {s.Spent / 1000f:0.0} ms, {s.Stage.W:0} x {s.Stage.H:0}{(s.Held ? "" : ", in view")})");
        static int Us(long from) => (int)((Stopwatch.GetTimestamp() - from) * 1_000_000 / Stopwatch.Frequency);
    }
    private static Recruiting _nobody = new();         // for as long as there is no reading

    // A page that would be drawn, and then again a moment later with what FM is about to say, is kept back for that moment
    private static bool Awaits(Slot s, RecruitRead r, float since)
    {
        if (_own == null && !(r?.F.OwnIn ?? false) && since < Enough) return true;
        if (s == Deals) return RecruitOffers.Behind && since < (RecruitOffers.In ? 0.5f : Enough);
        return _own != null && Better && since < 0.9f;
    }

    // ---- the reading -------------------------------------------------------------------------------------------------------------------

    private static RecruitRead _own, _next;            // shown; under way
    private static ClubAsk _watch;                     // what FM says of a few things, for as long as the reading is shown
    private static bool _stale;
    private static float _staleAt, _readAt = -100f, _wantAt = -1f, _retryAt, _figuresAt, _leagueAt = -1f;
    private static bool _urgent;                       // something changed in FM: read for at once
    private static int _voids, _offers = -1;
    private static readonly RecruitWhen When = new();

    private static void EndReads()
    {
        _own?.End(); _next?.End(); _watch?.End(); _sel?.End(); RecruitScores.End(); FindRead.End(); RecruitOffers.End();
        _own = _next = null; _watch = _sel = null; _selP = null;
    }

    private static void Reads(float now)
    {
        bool open = false;
        foreach (var s in Slots_) open |= Up(s);
        // a fault in one of the two readings leaves the other be
        try { RecruitOffers.Step(now, Up(Deals)); } catch (Exception e) { RecruitOffers.Failed(now, $"{Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
        if (_offers != RecruitOffers.Version) { _offers = RecruitOffers.Version; Offers(); }
        _own?.After(now);
        if (!RecruitStore.Broken) When.See(now, RecruitStore.Version, RecruitStore.Waiting);
        if (FmOrder.Abroad) return;             // (another shortlist is open in FM for a moment)
        // a page of the list's players that is open, and waited for
        bool waited = open && (_own == null || FindUp && Better);
        if (_next == null)
        {
            if (now < _retryAt || !Due(now, open)) return;
            // a page that is open is read for at once; else a quiet moment is waited for
            if (open && !waited && !Calm.MayRead("recruit") && !(_urgent && !_stale && now - _wantAt > 1.5f)) return;
            if (!(open ? ClubOurs.Now(now) : ClubOurs.Ready(now, "recruit")) || ClubOurs.Team == null || ClubOurs.Human == null) return;
            _next = new RecruitRead(now, V.Find);
            _wantAt = -1f; _urgent = false; _more = When.Behind; When.Read();
            Offers();
            _quick = waited;
        }
        _quick |= waited;
        _next.Step(now, open && _quick);
        if (_next.Complete) Take(now, open);
    }
    private static bool _quick, _more;                 // the reading under way is for a page that waits for it; it has what the data list has got since
    private static bool Better => _next != null ? _more : When.Behind && !RecruitStore.Waiting;      // than what is on the pages, in a moment
    private static bool Up(Slot s) => s.Page != null || s.Seen && !s.Stage.Away;
    private static bool Shown() => Finder.Seen && !Finder.Stage.Away || Reports.Seen && !Reports.Stage.Away;
    // For the leagues picked (RecruitStore): they are read ahead for this page too, and at a page's pace while it is open
    internal static bool FindUp => !_broken && (Up(Finder) || Up(Reports));
    internal static bool Leagues => Wanted && (V.Find.From & Src.Leagues) != 0;

    // The offers and the budgets, into whatever the pages are drawn from
    private static void Offers()
    {
        RecruitOffers.Put(_own?.F); RecruitOffers.Put(_next?.F); RecruitOffers.Put(_nobody);
    }

    private static bool Due(float now, bool open)
    {
        if (_own == null)
        {
            if (open || !League.Ready) return open;
            if (_leagueAt < 0) _leagueAt = now;
            return Squad.Players.Count > 0 || now - _leagueAt > 20f;         // our own figures are in it
        }
        if (_stale) return When.AfterDay(now, _staleAt, open, RecruitStore.Waiting);
        if (_wantAt >= 0 && now >= _wantAt) return true;
        if (When.Due(now, _readAt) || open && When.Behind && !RecruitStore.Waiting && now - _readAt > 1f) return true;
        // the league's figures came after it
        if (now < _figuresAt || now - _readAt < OldAfter) return false;
        _figuresAt = now + 1f;
        // (as Settle takes them: in a new season nobody has a figure or the minutes for one, then there is nothing to read again for. The log of 0.30.0 has it every 18 s in a new save)
        return _own.Late || !_own.F.Own.Exists(p => p.HasData) && Squad.Players.Exists(p => p.Score is >= 0 && p.Minutes >= League.MinMinutes);
    }

    private static void Take(float now, bool open)
    {
        var r = _next; _next = null; _readAt = now;
        if (r.F.Own.Count == 0)
        {
            // FM says nothing for a few seconds after a save is loaded over another: the reading is thrown away, and made again
            r.End();
            _retryAt = now + Math.Min(60f, 3f * ++_voids);
            if (_voids <= 3) ClubOurs.Void(now);
            if (_voids == 3 && _own == null) foreach (var s in Slots_) if (s.Page != null || s.On != null) ToFm(s, "FM said nothing about your players: its page shown");
            return;
        }
        _voids = 0;
        _own?.End();
        _own = r;
        if (_staleAt < r.From) _stale = false;
        bool more = FindRead.Fill(r.F);
        if (RecruitScores.Fill(r.F) || more) RecruitRule.Share(r.F);
        _resort = true;
        RecruitOffers.Put(r.F);
        _change++;
        Watch(now);
    }

    // What a button of FM's changes shows on the pages once FM has done it
    private static void Watch(float now)
    {
        _watch?.End();
        var w = _watch = new ClubAsk("recruit watch") { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true))) };
        foreach (var (from, path, offers) in new[]
        {
            (ClubOurs.Club, "TransferBudget", true), (ClubOurs.Club, "RemainingWageBudgetWithText", true), (ClubOurs.Club, "TransferActivity.TransferOffersPlayerCountAll", true),
            (ClubOurs.Club, "TransferActivity.TransferOffersRequireResponseCountAll", true), (ClubOurs.Club, "TransferActivity.PendingRemainingTransferBudget", true),
            (ClubOurs.Team, "Manager.ScoutingInfo.ScoutingBudget", false), (ClubOurs.Team, "Manager.ScoutingInfo.RecruitmentFocusesListCount", false),
            (ClubOurs.Team, "Manager.ScoutingCentreActions.ScoutingCentreFilteredPlayerCount", false), (ClubOurs.Human, "HumanShortlistPersonCount", false),
        })
        {
            string was = null;
            w.Ask(from, path, v =>
            {
                string s = v.AsString() ?? "";
                float at = Time.realtimeSinceStartup;
                if (was != null && was != s) { if (offers) RecruitOffers.Changed(at + 0.15f); else { _urgent = true; if (_wantAt < 0) _wantAt = Math.Max(at + 0.4f, _readAt + RecruitWhen.Between); } }
                was = s;
            }, false);
        }
        w.Pump(long.MaxValue);
    }

    // ---- Find Players ------------------------------------------------------------------------------------------------------------------

    private static Bx Found(Recruiting f, float w, float h)
    {
        var q = V.Find;
        if (q.Open == "leagues" || q.Leagues.Count == 0) { q.Leagues = RecruitStore.Broken ? new() : RecruitStore.Choices(); q.MostLeagues = LeaguePick.Most; }
        q.Picked.Clear(); if (!RecruitStore.Broken) foreach (string k in RecruitStore.Picked) q.Picked.Add(k);
        q.Busy = !RecruitStore.Broken && RecruitStore.Waiting;
        V.Of = Cols.Of; V.Known = Cols.Known; V.Many = Together;
        return FindPlan.Build(f, V, w, h);
    }

    // The list as the page has it, and who is beside it: worked out again only when something has changed
    private static List<Prospect> _list = new();
    private static Prospect _beside;
    private static object _listOf;
    private static int _listAt = -1;
    private static void Listed(Recruiting f)
    {
        if (ReferenceEquals(_listOf, f) && _listAt == _change) return;
        _listOf = f; _listAt = _change;
        if (V.Find.Front) { V.Find.Rep.Stamp = _change; var (_, left, at) = FindPlan.Looked(f, V); _list = left.Select(i => i.P).ToList(); _beside = at?.P; return; }
        var (_, l, sel) = FindPlan.Chosen(f, V);
        _list = l.Select(c => c.P).ToList(); _beside = sel?.P;
    }

    // ---- the columns of the list that FM has to be asked for (ColumnRead)

    private static readonly ColumnRead Cols = new();
    private static ClubAsk.Place _colsAt;
    private static object _colsOf;
    private static List<Prospect> _colsList;
    private static List<(string, string, TypedValue)> _colsRows = new();
    private static void Columns(Recruiting f, float now, bool shown)
    {
        bool listed = V.Find.Front ? V.Find.Rep.List : V.Find.Tab == "find" && V.Pos != "";
        var cols = f == null || !shown || !listed || f.Needs.Count == 0 ? null : V.Cols.Shown(V.Find.Front ? FindPlan.OfReports : FindPlan.ListOf(V.Find)).Where(RecruitCols.Asked).ToList();
        if (cols == null || cols.Count == 0) { if (Cols.Busy) Cols.End(); return; }
        Listed(f);
        if (!ReferenceEquals(_colsOf, f)) { _colsOf = f; _colsAt = null; _colsList = null; }
        if (!ReferenceEquals(_colsList, _list)) { _colsList = _list; _colsRows = _list.Where(p => p.Id != "").Select(p => (p.Id, p.P.Name, p.P.Ref is Il2CppSystem.Object o ? Fm.AsTyped(o) : null)).ToList(); }
        Cols.Want(_colsRows, f, cols, _colsAt ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), now, Idle.ForPage(3));
    }

    // ---- the player beside the list: what a button of FM's changes of him or her shows at once

    private static ClubAsk _sel;
    private static Prospect _selP;
    private static int _selSeen;

    private static void Chosen(Recruiting f, float now, bool shown)
    {
        if (FmButton.Going(now)) return;
        if (!shown) { Unchosen(); return; }                       // nothing of it stays open with FM once the page is left
        if (f == null || !f.Done || f.Needs.Count == 0) return;
        Listed(f);
        if (!ReferenceEquals(_beside, _chosenOf))
        {
            _sel?.End(); _sel = null; _chosenOf = _selP = _beside; _selSeen = 0;
            if (_selP?.P.Ref is not Il2CppSystem.Object o || Fm.AsTyped(o) is not { } src) return;
            _sel = new ClubAsk("recruit chosen") { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true) };
            RecruitRead.Live(_sel, src, _selP);
            _sel.Pump(Idle.ForPage(3));
            return;
        }
        if (_sel == null) return;
        if (!_sel.Empty) { _sel.Pump(Idle.ForPage(2)); return; }
        if (_sel.Version != _selSeen) _change++;
        _selSeen = _sel.Version;
    }
    private static Prospect _chosenOf;
    private static void Unchosen() { if (_sel == null && _chosenOf == null) return; _sel?.End(); _sel = null; _chosenOf = _selP = null; _selSeen = 0; FindPlan.Gone(V); }

    // The data scores of everyone found, whatever league they play in (RecruitScores). The order of the list doesn't change under the
    // mouse, nor while the page of one of its players is looked at: it is made anew once the page has been away for a while.
    private const float Forgotten = 20f;
    private static bool _resort;
    private static float _shownAt = -100f;
    private static void Scores(Recruiting f, float now, bool shown)
    {
        if (shown) _shownAt = now;
        if (RecruitScores.Step(f, now, shown, V.Find.Front ? V.Find.Rep.Sel : V.Sel, V.Find.Front ? "" : V.Pos)) { _change++; _resort = true; }
        if (!_resort || shown || f == null || now - _shownAt < Forgotten) return;
        _resort = false; V.Find.OrderOf = ""; _change++;
    }

    // ---- clicks --------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Slot s, string what)
    {
        try
        {
            int c = what.IndexOf(':');
            string verb = c < 0 ? what : what.Substring(0, c), of = c < 0 ? "" : what.Substring(c + 1);
            var f = (_own ?? _next)?.F;
            switch (verb)
            {
                case "fm": s.Stage.ToFm(s.Back); return;
                case "go":
                    if (!(of switch { "Players" => Rail.Press("OlrPlayersButton"), "Find" => Open("find"), "Reports" => Open("reports"), "History" => Rail.PressTab("Transfer History", 1), "Lists" => Rail.PressTab("Shortlist", 5), _ => false })) Note($"no way to {of} in the page list");
                    return;
                case "act":                                               // FM makes no button for it here: its own page then
                    if (!Rail.PressTab(of == RecruitDraw.Do.Range.ToString(Sheet.Inv) ? "Scouting Range" : "Recruitment Focus", -1)) Note("no way to FM's page for it in the tabs");
                    return;
                case "cols":
                    if (s == Deals || f == null) return;
                    int was = V.Cols.Version;
                    if (!FindPlan.Pressed(V, of, s.Stage.W, out var which)) return;
                    if (V.Cols.Version != was) ColumnStore.Save(which);
                    break;
                case "offer" when s == Deals: if (V.Offer == of) return; V.Offer = of; break;
                case "show" when s == Deals: if (V.Show == of) return; V.Show = of; break;      // (Find Players has lists of its own by that word: FindPress)
                default:
                    if (s == Deals || f == null) return;
                    var did = Press(s, f, verb, of);
                    if (did == FindPress.Did.None) return; s.Look = 0f;      // (another part of it may need another size)
                    if (did.HasFlag(FindPress.Did.Cols)) ColumnStore.Save(FindPlan.OfFind);
                    if (did.HasFlag(FindPress.Did.Keep)) try { Store?.Invoke(V.Find.Keep()); } catch { }
                    if (did.HasFlag(FindPress.Did.Turned)) FindRead.Keep(V.Find);
                    if (did.HasFlag(FindPress.Did.League)) RecruitStore.Pick(of);
                    if (did.HasFlag(FindPress.Did.Quick) && LeaguePick.Quicks(RecruitStore.Choices()).FirstOrDefault(k => k.Text == of) is { } quick) RecruitStore.Pick(LeaguePick.After(quick, RecruitStore.Picked, RecruitStore.Home), true);
                    break;
            }
            _change++;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // A way in from another page: this part of it, and nothing left open from the last visit
    internal static bool Open(string tab)
    {
        if (tab == "reports") return ToReports();
        if (!_broken && V.Find.Tab != tab) { V.Find.Tab = tab; V.Find.Open = ""; V.Pick.Open = false; _change++; }
        return Rail.Press("RecruitmentButton");
    }

    // The same for one place of the team, from a page that has one too: the players found for it. place: FM's number of it in the tactic (TeamSelectionIndex, 0 to 10; -1: not known), mask: FM's
    // bits for where it is, for when the tactic's own places haven't been read; later: somebody for the future. While the team is still being read it waits for that
    internal static bool Find(int place, int mask, bool later) { _asked = (place, mask, later); Asked(_own?.F); return Open("find"); }
    private static (int Place, int Mask, bool Later)? _asked;
    private static void Asked(Recruiting f)
    {
        if (_asked is not { } a || f == null || f.Needs.Count == 0) return; _asked = null; if (RecruitRule.PlaceOf(f, a.Place, a.Mask) is not { } n) { Note($"no place {a.Place} ({a.Mask}) in the team"); return; }
        FindPress.Do(V, "pos", n.Key); var q = V.Find; if (a.Later || q.Want == Want.Future) { q.Want = a.Later ? Want.Future : Want.Now; q.W = FindRule.Weights(q.Want); } _change++;
    }

    // What is chosen on Find Players, kept between sessions (Settings)
    internal static Action<string> Store;
    internal static void Kept(string s) => V.Find.Take(s);

    internal static Recruiting Ours => _own?.F ?? _nobody;      // for the list's tooltips (RailRead)
}
