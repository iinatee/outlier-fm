using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.22: the recruitment section (owner 22 Dec 22:28 "a complete recruitment overhaul", 22:44 "Build it as drawn"): Targets,
// Scouting and Transfers (Deals in the code), each in the place of one of FM's pages, which stays a click away. Squad Planner is FM's own again since
// 0.10.23 (owner 23 Dec 00:17: "This isn't the squad planner I'm familiar with"). RecruitRead reads what
// they say, the plan files say what goes where, ClubView draws it, ClubStage puts it in FM's page's place. Here: when.
//
//  * One reading serves all three. It is made once the career has loaded and again after a Continue, in quiet moments, a
//    millisecond a frame: a page opens with everything on it. It is made again when something it says has changed in FM (a focus, the
//    shortlist, the leagues of the data list: RecruitWhen), before a page is opened; a tile that says something else is made again.
//  * The transfer offers and the budgets are read on their own, in a few frames (0.13, RecruitOffers).
//  * A page opened before there is a reading fills as FM answers.
//  * Targets is one of FM's standing screens: FM keeps it, and so its page is kept too, and brought up to date out of sight.
//  * Where a page doesn't fit (RecruitDraw.Fits), for a national team, or on a fault, FM's is shown.
//
// Read only. [Views] Recruitment.
internal static class RecruitPages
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
    private static readonly Slot Targets = New("targets", "RecruitmentScreen", "Back to Targets", (f, w, h) => TargetsPlan.Build(f, V, w, h), true),
        Scouting = New("scouting", "RecruitmentPlayerRecommendationsCard", "Back to Scouting", (f, w, h) => ScoutingPlan.Build(f, V, w, h)),
        Deals = New("deals", "RecruitmentTransferActivityTool", "Back to Transfer Activity", (f, w, h) => DealsPlan.Build(f, V, w, h));
    private static readonly Slot[] Slots_ = { Targets, Scouting, Deals };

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
        if (!Wanted || Targets.Page != null || Targets.Seen) return;
        if (index < 0 || index >= sw.hierarchy.childCount || sw.hierarchy[index].name is not ("FM" or "FMC")) return;
        int up = 0;
        for (var e = sw.hierarchy.parent; e != null && up < 12; e = e.hierarchy.parent, up++)
            if (e.name == Targets.Panel) { Root(e); Notice(Targets, e, "filled"); return; }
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
        if (_tabNext != null && (now > _tabUntil || Rail.PressTab(_tabNext, -1))) _tabNext = null;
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
        V.Pos = V.Sel = V.Offer = V.Show = ""; V.From = By.None; V.Against = 0; V.ByStars = false; V.Sort = V.SortOf = ""; V.Pick.Open = V.PickOf.Open = false; Cols.NewSave();
        RecruitOffers.NewSave(); When.Clear(); _nobody = new Recruiting();
    }
    internal static void Stale() { _stale = true; _staleAt = Time.realtimeSinceStartup; Figs.Clear(); RecruitOffers.Stale(); }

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
            Chosen(now);
            Columns(now);
        }
        catch (Exception e) { Fail(at, e); }
    }

    // FM's page is there: is it ours to fill, and does it fit
    private static void Place(Slot s, float now)
    {
        float since = now - s.At;
        if (s.Page.panel == null) { if (since > 2f) Drop(s); return; }
        var card = s.Page.Q("Card-frame", (string)null);
        if (card == null) { if (since > FindCard) ToFm(s, "FM's page is not made as expected: left as it is"); return; }
        if (!ClubStage.Room(card, RecruitDraw.MinW, RecruitDraw.MinH, out float w, out float h, out float k)) { if (since > 3f) Drop(s); return; }
        if (!RecruitDraw.Fits(w, h)) { ToFm(s, $"the page is {w:0} x {h:0}, Outlier's needs {RecruitDraw.MinW:0} x {RecruitDraw.MinH:0}: FM's shown"); return; }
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
                if (_own != null && RecruitWhen.Aged(now, _readAt) && _wantAt < 0) _wantAt = now + 0.6f;
            }
            else if (!seen && s.Seen) { s.GoneAt = now; s.Stage.Return(); if (V.Pick.Open || V.PickOf.Open) { V.Pick.Open = V.PickOf.Open = false; _change++; } }
            s.Seen = seen;
            if (!seen && !s.Keep && s.GoneAt >= 0 && now - s.GoneAt > 20f) { Drop(s); return; }
            if (seen && !s.Stage.Away && ClubStage.Room(s.Stage.Card, RecruitDraw.MinW, RecruitDraw.MinH, out float w, out float h, out float k) && s.Stage.Other(w, h, k, 2))
            {
                if (!RecruitDraw.Fits(w, h)) { ToFm(s, $"the page became {w:0} x {h:0}: FM's shown"); return; }
                s.Stage.W = w; s.Stage.H = h; s.Stage.K = k; s.Built = -1;
            }
        }
        if (s.Stage.Away || s == Deals && FmButton.Going(now)) return;
        var r = _own ?? _next;
        int stamp = HashCode.Combine(r?.From ?? 0f, r?.Stamp ?? 0, _change, RecruitOffers.Version, s != Deals ? Cols.Version : 0);
        if (!s.Seen && now >= _rushUntil && (_own == null || s.Built == stamp && s.Shown && !s.Stage.View.Busy || !Idle.Take(now, out _))) return;      // out of sight: kept up to date in quiet frames
        if (!s.Shown && Awaits(s, r, now - s.At)) return;
        if (s.Built != stamp && (!s.Shown || !s.Stage.View.Busy) && (s.Built == -1 || r == _own || now - s.DrawnAt > 0.25f))
        {
            long t0 = Stopwatch.GetTimestamp();
            s.Stage.View.Show(s.Build(r?.F ?? _nobody, s.Stage.W, s.Stage.H));
            s.Built = stamp == -1 ? 0 : stamp; s.DrawnAt = now;
            s.Spent += Us(t0);
        }
        long t1 = Stopwatch.GetTimestamp();
        bool done = s.Stage.View.Pump(!s.Shown || now < _rushUntil ? 12 : s.Seen ? 2.5 : 0.8);
        if (!s.Shown) s.Spent += Us(t1);
        if (!done || s.Shown) return;
        s.Shown = true; _faults = 0;
        if (_pages++ < 12)
            Note($"{s.Key} shown {(now - s.At) * 1000:0} ms after FM's page ({(_own != null ? "read ahead" : r != null ? "while it is read" : "nothing read yet")}, {s.Stage.View.Made} elements in {s.Spent / 1000f:0.0} ms, {s.Stage.W:0} x {s.Stage.H:0}{(s.Held ? "" : ", in view")})");
        static int Us(long from) => (int)((Stopwatch.GetTimestamp() - from) * 1_000_000 / Stopwatch.Frequency);
    }
    private static Recruiting _nobody = new();         // for as long as there is no reading
    private static float _rushUntil;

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
        _own?.End(); _next?.End(); _watch?.End(); _sel?.End(); Fm.Release(SelLeague); RecruitOffers.End();
        _own = _next = null; _watch = _sel = null; _selP = null; _fig = null;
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
        // a page of the list's players that is open, and waited for
        bool waited = open && (_own == null || (Up(Targets) || Up(Scouting)) && Better);
        if (_next == null)
        {
            if (now < _retryAt || !Due(now, open)) return;
            // a page that is open is read for at once; else a quiet moment is waited for
            if (open && !waited && !Calm.MayRead("recruit") && !(_urgent && !_stale && now - _wantAt > 1.5f)) return;
            if (!(open ? ClubOurs.Now(now) : ClubOurs.Ready(now, "recruit")) || ClubOurs.Team == null || ClubOurs.Human == null) return;
            _next = new RecruitRead(now);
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
        bool some = false;
        foreach (var p in r.F.Found) if (!p.HasData && Figs.TryGetValue(p.Id, out var g)) { g.To(p); some = true; }
        if (some) RecruitRule.Share(r.F);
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

    // ---- the columns of the lists on Targets and Scouting that FM has to be asked for (ColumnRead)

    private static readonly ColumnRead Cols = new();
    private static ClubAsk.Place _colsAt;
    private static object _colsOf;
    private static string _colsPos = "";
    private static List<(string, string, TypedValue)> _colsRows = new();
    private static void Columns(float now)
    {
        var f = _own?.F;
        V.Of = Cols.Of; V.Known = Cols.Known;
        var s = Targets.Seen && !Targets.Stage.Away ? Targets : Scouting.Seen && !Scouting.Stage.Away ? Scouting : null;
        var cols = f == null || s == null ? null : V.Cols.Shown(s == Targets ? TargetsPlan.OfTargets : ScoutingPlan.OfReports).Where(TargetsPlan.Asked).ToList();
        if (cols == null || cols.Count == 0) { if (Cols.Busy) Cols.End(); return; }
        var n = f.Of(V.Pos) ?? f.Needs.FirstOrDefault();
        if (n == null) return;
        string pos = s == Targets ? n.At.Key : "";
        if (!ReferenceEquals(_colsOf, f) || _colsPos != pos)
        {
            if (!ReferenceEquals(_colsOf, f)) _colsAt = null;
            _colsOf = f; _colsPos = pos;
            _colsRows = (s == Targets ? n.Targets.Concat(n.Own) : ScoutingPlan.Listed(f)).Where(p => p.Id != "").Select(p => (p.Id, p.P.Name, p.P.Ref is Il2CppSystem.Object o ? Fm.AsTyped(o) : null)).ToList();
        }
        Cols.Want(_colsRows, f, cols, _colsAt ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), now, Idle.ForPage(3));
    }

    // ---- the player chosen on Targets ----------------------------------------------------------------------------------------------------

    private static ClubAsk _sel;
    private static Prospect _selP;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> SelLeague = new();
    private static OtherLeagues.Whose _whose;
    private static float[] _fig;                       // figures being read; null: none are
    private static float _figAt;
    private static int _selSeen;
    private static readonly Dictionary<string, Fig> Figs = new();

    // The figures of a player of a league that isn't in the data list: read once he or she is chosen, kept until the next Continue
    private sealed class Fig
    {
        public int Score, Peers; public int[] Pct, W; public float[] Vals; public string League = "", Group = ""; public double Mins;
        public void To(Prospect p) { p.Score = Score; p.Peers = Peers; p.Pct = Pct; p.W = W; p.Vals = Vals; p.League = League; p.Group = Group; p.Mins = Mins; p.NoData = ""; }
    }

    private static void Chosen(float now)
    {
        var f = _own?.F;
        if (f == null || !Targets.Seen || Targets.Stage.Away) return;
        var p = V.Sel == "" ? null : f.Found.Find(x => x.Id == V.Sel);
        if (!ReferenceEquals(p, _selP))
        {
            _sel?.End(); _sel = null; Fm.Release(SelLeague); _fig = null; _whose = null; _selP = p; _selSeen = 0;
            if (p?.P.Ref is not Il2CppSystem.Object o || Fm.AsTyped(o) is not { } src) return;
            _sel = new ClubAsk("recruit chosen") { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true) };
            RecruitRead.Live(_sel, src, p);
            if (!p.HasData && p.NoData == "" && League.Ready)
            {
                var row = _fig = new float[League.Fields.Length]; _figAt = now;
                Array.Fill(row, float.NaN);
                League.Asks(row, (at, what) => _sel.Ask(src, what, v => { float x = (float)ClubAsk.Number(v); row[at] = float.IsNaN(x) ? float.NegativeInfinity : x; }, false));
                _whose = OtherLeagues.Ask(src, SelLeague);
                p.NoData = "Reading\u2026"; _change++;
            }
            _sel.Pump(Idle.ForPage(3));
            return;
        }
        if (_sel == null) return;
        if (!_sel.Empty) { _sel.Pump(Idle.ForPage(2)); return; }
        if (_fig != null) Figure(p, now);
        else if (_sel.Version != _selSeen) _change++;
        _selSeen = _sel.Version;
    }

    private static void Figure(Prospect p, float now)
    {
        int nm = League.Measures.Length;
        void None(string why) { p.NoData = why; _fig = null; _change++; }
        if (!ScoreRule.Had(_fig) && now - _figAt < 4f) return;
        if (float.IsNaN(_fig[nm]) || float.IsNaN(_fig[nm + 1])) { None("No match figures"); return; }
        var v = League.Trusted(_fig);
        var t = Hover.Template(v);
        float mins = v[nm + 1];
        if (t == null || !(mins >= League.MinMinutes)) { None(mins > 0 ? "Too few minutes" : "No match figures"); return; }
        var pool = OtherLeagues.For(_whose, t);
        if (pool == null) { if (now - _figAt > 12f) None("No figures for the league"); return; }
        if (League.Score(t, v, null, pool) is not { } s) { None("No match figures"); return; }
        var g = Figs[p.Id] = new Fig
        {
            Score = s.score, Peers = pool.Count(t.Short), W = t.W, Vals = v, League = pool.League, Group = t.Short, Mins = mins,
            Pct = Enumerable.Range(0, nm).Select(i => League.Pct(t, i, v[i], pool) ?? -1).ToArray(),
        };
        g.To(p);
        _fig = null; _change++;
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
                    if (!(of switch { "Players" => Rail.Press("OlrPlayersButton"), "Targets" => Rail.Press("RecruitmentButton"), "History" => Rail.PressTab("Transfer History", 1), _ => false })) Note($"no way to {of} in the page list");
                    return;
                case "act":                                               // FM makes no button for it here: its own page then
                    bool range = of == RecruitDraw.Do.Range.ToString(Sheet.Inv);
                    if (Rail.PressTab(_tabNext = range ? "Scouting Range" : "Recruitment Focus", -1)) { _tabNext = null; return; }
                    _tabUntil = Time.realtimeSinceStartup + 2f;
                    if (!Rail.Press("OlrScoutingButton")) { _tabNext = null; Note("no way to Scouting in the page list"); }
                    return;
                case "pos": case "need": Position(of); break;
                case "sel": V.Sel = of; V.Against = 0; break;
                case "judge":
                    var who = f?.Found.Find(p => p.Id == of);
                    if (who == null) return;
                    Position(f.NeedOf(who)?.At.Key ?? ""); V.Sel = of;
                    break;
                case "sort": if (s == Scouting) V.SortOf = of; else V.Sort = of; break;
                case "cols":
                    if (s == Deals || s == Scouting && f == null) return;
                    var list = s == Scouting ? ScoutingPlan.OfReports : TargetsPlan.OfTargets;
                    int was = V.Cols.Version;
                    if (!ColumnMenu.Press(of, V.Cols, list, s == Scouting ? V.PickOf : V.Pick, x => s == Scouting ? ScoutingPlan.ColumnAt(f, V, s.Stage.W, x) : TargetsPlan.ColumnAt(V, s.Stage.W, x))) return;
                    if (V.Cols.Version != was) ColumnStore.Save(list);
                    break;
                case "from": V.From = int.TryParse(of, out int by) ? (By)by : By.None; break;
                case "next": V.Against++; break;
                case "by": V.ByStars = of == "stars"; break;
                case "offer": if (V.Offer == of) return; V.Offer = of; break;
                case "show": if (V.Show == of) return; V.Show = of; break;
                default: return;
            }
            _change++;
            if (verb is "need" or "judge")
            {
                _rushUntil = Time.realtimeSinceStartup + 0.6f;          // made before FM shows it
                if (!Rail.Press("RecruitmentButton")) Note("no way to Targets in the page list");
            }
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    private static string _tabNext;                         // a tab of a main page FM is still opening
    private static float _tabUntil;

    private static void Position(string key) { V.Pos = key; V.Sel = ""; V.From = By.None; V.Against = 0; }

    internal static Recruiting Ours => _own?.F ?? _nobody;      // for the list's tooltips (RailRead)
}
