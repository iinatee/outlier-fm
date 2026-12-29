using System;
using Il2CppInterop.Runtime;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Staff > Staff Recruitment > offers, in the place of FM's page (owner 28 Dec 2026 04:31: "Staff should be grouped by department and allow you to see if you have
// enough/too many offers out"; 04:40 "Build it as drawn"). StaffOffersPlan draws it, StaffOffersRule has what follows from what; here it is read and put in place.
//
//  * The places are FM's own: Team.StaffCoachingSubGroup, StaffRecruitmentSubGroup and StaffMedicalSubGroup each list their jobs with how many there are, how many
//    there may be and who they are. The offers are those of FM's page (TransferActivityStaffListIn and Out).
//  * Read when the page opens or comes back, when FM's count of offers or the wages move, and after a press. What is shown stays until the new answers are whole,
//    and is only drawn again where something is another.
//  * Nothing is said to be none that FM hasn't answered: where it says nothing in time, its own page is shown.
//  * The answers are FM's own buttons (FmButton): Change and Withdraw by their number on the person, Accept, Negotiate and Reject as FM's cells on the offer.
// [Views] StaffOffers. Log: "staffoffers:".
internal static class StaffOffers
{
    private const string Part = "staffoffers", Panel = "StaffTransferActivityCard", Of = "TransferActivity.";
    private const float HoldCap = 1.8f, Enough = 1.2f, GiveUp = 1.6f, Never = 5f, FindCard = 1.5f, Fresh = 1f;
    private static readonly string[] Groups = { "StaffCoachingSubGroup", "StaffRecruitmentSubGroup", "StaffMedicalSubGroup" };

    private sealed class Reading
    {
        public readonly ClubAsk A = new(Part) { Stays = true };
        public readonly StaffOffersFacts F = new();
        public readonly List<(StaffMan Man, bool Into)> Offers = new();                  // as FM lists them
        public readonly Named[] Sides = { new() { Kind = 1 }, new() { Kind = 1 } };
        public readonly HashSet<int> Depts = new(); public readonly HashSet<bool> Listed = new();
        public readonly Dictionary<StaffMan, List<(string Job, string Type)[]>> Types = new();
        public readonly HashSet<StaffMan> Clubs = new();                    // whose club FM has said, or that there is none
        public string Left = "", Sum = ""; public double Count = double.NaN; public float From;
        public ClubAsk.Place Place;
        // FM has named every offer's person and job, and every group of jobs
        public bool Whole => Depts.Count == Groups.Length && (Listed.Count == 2 || Count == 0) && F.Depts.All(d => d.Jobs.Count > 0 && d.Jobs.All(j => j.Name != "" && j.Limit != int.MinValue && j.Now.Count(m => m.P.Is) >= Math.Min(j.Count, j.Now.Count)))
            && Offers.All(o => o.Man.P.Is && o.Man.Job != "" && o.Man.D.Status != "" && (!o.Into || Clubs.Contains(o.Man)));
        public void End() => A.End();
    }

    private static readonly ClubStage Stage = new("olr-staff-offers", "staffoffers", Clicked) { Home = true };
    private static VisualElement _page, _on, _left;              // FM's: waiting for ours, under ours, left as it is
    private static Reading _next, _own;                          // under way; the one shown
    private static ClubAsk _watch;                               // what tells that something has moved
    private static string _said = "", _chosen = "";
    private static float _at, _look, _goneAt = -1f, _readAt = -100f, _drawnAt;
    private static readonly List<float> _again = new();          // when it is to be read again
    private static bool _broken, _held, _shown, _seen, _stale, _bareAsk;
    private static int _faults, _notes, _change, _built = -1, _pages, _voids, _icons;

    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On("StaffOffers") && !Settings.PartOff(Part);
    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }

    private static readonly Replies Given = new();               // what was answered, and the offers' places while the page is open
    // Each button stands beside the offer it was drawn for: a press waits while they are read again
    private sealed class Mine : AnswerDesk
    {
        internal override bool Unsure => _next != null || _own == null || _stale;
        internal override string Says(FmAct act) => By(act.Offer) is { } d ? act.Cell == RecruitDraw.Cell.Open ? "" : OfferRule.Same(d) : null;
        internal override bool Current(FmAct act) => By(act.Offer) is { } d && $"{d.Id} {d.Ref}".Trim() == act.Key;
        internal override void Heard(FmAct act) => Note($"{act.Text} pressed ({act.Key}) while {(Unsure ? "the offers are read" : "FM's button isn't ready")}: held");
        internal override bool Pressed(float now, FmAct act, bool can, bool going, int held) => StaffOffers.Pressed(now, act, can, going, held);
        // The presses that wait, against what FM says now
        internal void Waiting(float now)
        {
            if (!Held.Any) return;
            if (!_seen) { Held.Clear(); return; }
            foreach (string id in Held.Offers)
            {
                var d = By(id); string cell = Held.Cell(id); bool? can = cell == RecruitDraw.Cell.Accept ? d?.CanAccept : cell == RecruitDraw.Cell.Open ? d?.CanTalk : cell == RecruitDraw.Cell.End ? d?.CanEnd : null;
                if (Held.Check(id, d == null ? null : cell == RecruitDraw.Cell.Open ? "" : OfferRule.Same(d), can, !Unsure, now) is { Length: > 0 } why) Note($"the press held for {id} is let go: {why}");
            }
        }
    }
    private static readonly Mine Desk = new();
    private static readonly StaffOffersPlan.Look Look = new() { Card = Card, Bare = m => StaffCard.Bare("o:" + m.Key), Desk = Desk };
    private static Dealing By(string offer) => _own?.F.Offers.Concat(_own.F.Leaving.Select(l => l.Man)).FirstOrDefault(m => m.D.Id == offer)?.D;

    // ---- where it is -----------------------------------------------------------------------------------------------------------------------------

    // Fade's hook for every page FM opens. True: held out of sight until ours is there
    internal static bool Opened(VisualElement e)
    {
        if (e == null) return false;
        Root(e);
        return e.name == Panel && Wanted && Notice(e, "announced");
    }

    // FM's holder of all screens, and in it of the standing ones and the others: a page FM only brings back is announced by nothing, so it is looked for
    // ten times a second, as the recruitment pages are (RecruitPages.Poll)
    private static VisualElement _root, _menu, _report;
    private static float _pollAt;
    private static void Root(VisualElement e)
    {
        if (_root?.panel != null) return;
        for (; e != null; e = e.hierarchy.parent) if (e.name == "MainUIDocument-container") { _root = e; _menu = _report = null; return; }
    }
    private static void Poll(float now)
    {
        if (now < _pollAt) return;
        _pollAt = now + 0.1f;
        if (_root?.panel == null || !Wanted) return;
        _menu ??= _root.Q("MenuBody", (string)null); _report ??= _root.Q("ReportBody", (string)null);
        foreach (var body in new[] { _report, _menu })
            for (int i = (body?.hierarchy.childCount ?? 0) - 1; i >= 0; i--)
                if (body.hierarchy[i] is { } e && e.name == Panel && ClubStage.Showing(e)) { if (_page == null && (_on == null || _on.Pointer != e.Pointer)) Notice(e, "seen"); return; }
    }

    private static bool Notice(VisualElement e, string how)
    {
        if (_left != null && _left.Pointer == e.Pointer) return false;
        if (_on != null && _on.Pointer == e.Pointer) return true;               // ours is on it: no watch is to hold it, and it needs no fade
        if (_page != null && _page.Pointer == e.Pointer) return _held;
        Drop();
        _page = e; _at = Time.realtimeSinceStartup; _left = null;
        Want(_at, true);
        _held = Fade.Hold(e, () => _broken || _shown || _page == null && !Stage.On, HoldCap, 0.14f);
        if (_pages < 12) Note($"FM's page {how}{(_held ? "" : ", in view")}");
        return _held;
    }

    private static void Drop()
    {
        Stage.Leave(); Stage.Home = true;
        _page = _on = null; _goneAt = -1f; _shown = _seen = false; _built = -1; _look = 0f;
        _next?.End(); _own?.End(); _watch?.End(); _next = _own = null; _watch = null; _said = ""; _again.Clear(); _stale = false; _voids = 0; Given.Leave(Time.realtimeSinceStartup); Desk.Held.Clear(); Asks.Clear(); _question = null;
        StaffCard.Leave();
    }

    private static void ToFm(string why) { var p = _page ?? _on; Drop(); _left = p; Note(why); }

    internal static void NewSave() { try { Drop(); } catch { } _left = null; _chosen = ""; _readAt = -100f; Given.Clear(); _root = _menu = _report = null; }
    internal static void Stale() { Given.Day(Time.realtimeSinceStartup); Desk.Held.Clear(); if (_page != null || _on != null) { _stale = true; Want(Time.realtimeSinceStartup, false); } }

    internal static void Tick(float now)
    {
        StaffBid.Tick(now);
        if (_broken) return;
        try
        {
            if (_page == null) Poll(now);
            if (_page == null && !Stage.On) return;
            if (!Wanted) { Drop(); return; }
            Read(now);
            if (_page != null) Place(now);
            Desk.Waiting(now); Questioned(now);
            if (Stage.On) Live(now);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            Out.Line($"{Part}: {(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
            try { ToFm("FM's page shown"); } catch { }
        }
    }

    private static void Place(float now)
    {
        float since = now - _at;
        if (_page.panel == null) { if (since > 2f) Drop(); return; }
        var card = _page.Q("Card-frame", (string)null);
        if (card == null) { if (since > FindCard) ToFm("FM's page is not made as expected: left as it is"); return; }
        if (!ClubStage.Room(card, StaffOffersPlan.MinW, StaffOffersPlan.MinH, out float w, out float h, out float k)) { if (since > 3f) Drop(); return; }
        if (!RecruitDraw.Fits(w, h)) { ToFm($"the page is {w:0} x {h:0}, Outlier's needs {StaffOffersPlan.MinW:0} x {StaffOffersPlan.MinH:0}: FM's shown"); return; }
        if (!ClubOurs.Now(now) && ClubOurs.Club == null) { if (since > Enough) ToFm("you manage no club: FM's shown"); return; }
        var club = Fm.Rewrap(Fm.Context(card, "club", out _));
        if (club?.Get() != null && ClubOurs.Club != null && ClubAsk.Differ(club, ClubOurs.Club)) { ToFm("another club's: FM's shown"); return; }
        var page = _page;
        if (!Stage.Mount(page, card, w, h, k)) { ToFm("FM's page is empty: left as it is"); return; }
        _on = page; _page = null; Meant(card);
    }

    // Opened by "Bid" beside someone: that person is the one shown, if an offer is theirs (else the first, as ever: StaffOffersRule.Order)
    private static void Meant(VisualElement card)
    {
        var who = Fm.Context(card, StaffBid.Person, out _); if (who == null) return;
        string key = KeyOf(Fm.Rewrap(who)); if (key == "" || key == _chosen) return;
        _chosen = key; if (_own == null) return;
        _own.F.Chosen = key; StaffOffersRule.Order(_own.F); _chosen = _own.F.Chosen; _change++;
    }

    private static void Live(float now)
    {
        if (now >= _look)
        {
            _look = now + 0.1f;
            bool seen = ClubStage.Showing(Stage.Card);
            // back from FM's window for the offer, or from another page
            if (seen && !_seen) { if (_goneAt >= 0) { _goneAt = -1f; if (now - _readAt > Fresh) Want(now, false); } }
            else if (!seen && _seen) { _goneAt = now; Stage.Return(); }
            _seen = seen;
            if (!seen && (_goneAt >= 0 ? now - _goneAt : now - _at) > 20f) { Drop(); return; }
            if (seen && !Stage.Away && ClubStage.Room(Stage.Card, StaffOffersPlan.MinW, StaffOffersPlan.MinH, out float w, out float h, out float k) && Stage.Other(w, h, k, 2))
            {
                if (!RecruitDraw.Fits(w, h)) { ToFm($"the page became {w:0} x {h:0}: FM's shown"); return; }
                Stage.W = w; Stage.H = h; Stage.K = k; _built = -1;
            }
        }
        if (Stage.Away || !_seen || FmButton.Going(now)) return;               // (an answer FM has in line goes with its button)
        if (_own == null)
        {
            float since = now - _at;
            if (since > Never) { ToFm($"FM said too little of the staff in {Never:0} s ({_next?.A.Missing ?? "nothing asked"}): its page shown"); return; }
            if (since < Enough) return;                                    // held for as long
        }
        if (_built != _change && !Stage.View.Busy)
        {
            var f = _own?.F ?? new StaffOffersFacts { ClubRef = ClubOurs.Club?.Get() };
            Stage.View.Show(StaffOffersPlan.Build(f, Look, Stage.W, Stage.H)); _built = _change; _drawnAt = now;
        }
        bool done = Stage.View.Pump(_shown ? 2.5 : 12);
        if (StaffCard.Pump(_ => "", now)) _icons = 1; else if (_icons == 1) { _icons = 0; if (_own?.F is { } g && g.Jobs.SelectMany(j => j.Offers.Concat(j.Now)).Any(m => StaffCard.Bare("o:" + m.Key))) _change++; }
        if (!done || _shown) return;
        _shown = true; _faults = 0;
        if (_pages++ < 12) Note($"shown {(now - _at) * 1000:0} ms after FM's page ({(_own != null ? "read" : "while it is read")}, {Stage.View.Made} elements, {Stage.W:0} x {Stage.H:0}{(Stage.K < 1 ? $", drawn at {Stage.K:0.00}" : "")}{(_held ? "" : ", in view")})");
    }

    // ---- the reading -------------------------------------------------------------------------------------------------------------------------------

    private static void Want(float at, bool anew) { if (anew) _again.Clear(); if (!_again.Exists(t => Math.Abs(t - at) < 0.1f)) _again.Add(at); }

    private static void Read(float now)
    {
        if (_next == null && Given.Look(now)) Want(now + Replies.Rest, false);       // (the asks for the offers were let go when they were in: Take)
        if (_next == null && _again.Exists(t => now >= t) && ClubOurs.Now(now) && ClubOurs.Team != null && ClubOurs.Human != null) { _again.RemoveAll(t => now >= t); _next = Begin(now); }
        if (_watch is { Empty: false }) _watch.Pump(Idle.ForPage(1));
        if (_next is not { } r) return;
        r.A.Pump(Idle.ForPage(_shown ? 2 : 6));
        if (r.A.Settled(now, r.Whole, GiveUp)) Take(r, now);
    }

    private static Reading Begin(float now)
    {
        var r = new Reading { From = now }; var a = r.A; var club = ClubOurs.Club; var team = ClubOurs.Team;
        r.Place = ClubAsk.PlaceOf(club, team, null, true, null, ("isplayerrecruitment", TypedValue.Create(false)), ("boolean", TypedValue.Create(true)));
        a.At = r.Place; r.F.ClubRef = club.Get();
        a.Text(club, "RemainingWageBudgetWithText", s => r.Left = s);
        a.Text(club, Of + "StaffInWagesValueString", s => r.Sum = s); a.Text(club, Of + "StaffInCompensationValueString", s => r.F.Cost = s);
        a.Num(club, Of + "TransferOffersStaffCountAll", n => r.Count = n);
        for (int i = 0; i < Groups.Length; i++)
        {
            int at = i; var d = new StaffDept { Name = StaffOffersRule.Names[i] }; r.F.Depts.Add(d);
            a.List(team, Groups[i] + ".StaffSubGroupJobsData", rows => { if (!r.Depts.Add(at)) return; foreach (var row in rows) Job(r, d, row); }, most: 30);
        }
        // With names beside the ask and without: of the two kinds one went quiet for minutes after a Continue (RecruitOffers.Begin)
        foreach (bool into in new[] { true, false })
        {
            bool way = into; var bare = new ClubAsk.Place(); string path = Of + (way ? "TransferActivityStaffListIn" : "TransferActivityStaffListOut");
            a.List(club, path, rows => Rows(r, way, rows, r.Place), true, r.Place, 60);
            a.List(club, path, rows => { if (!r.Listed.Contains(way)) { _bareAsk = true; Rows(r, way, rows, bare); } }, false, bare, 60);
        }
        return r;
    }

    private static string KeyOf(TypedValue v) => ClubAsk.Record(v) is { Kind: >= 0 } n ? $"{n.Kind}/{n.No}" : "";
    // FM's number of a job, or its word for it
    private static string TypeOf(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? ClubAsk.Str(v) : n.ToString("0", Sheet.Inv); }

    private static void Job(Reading r, StaffDept d, TypedValue row)
    {
        var a = r.A; var j = new StaffJob(); d.Jobs.Add(j);
        a.Text(row, "JobString", s => j.Name = s); a.Ask(row, "JobType", v => j.Type = TypeOf(v));
        a.Num(row, "Count", n => j.Count = (int)n); a.Num(row, "MaxValue", n => { j.Limit = (int)n; j.Places = n < 0 || n >= StaffOffersRule.NoLimit ? -1 : (int)n; });
        a.List(row, "PersonList", rows =>
        {
            if (j.Now.Count > 0) return;
            foreach (var p in rows)
            {
                if (p.Get() == null) continue;                              // an empty place
                var m = new StaffMan { Key = KeyOf(p), Tag = p.Get() }; j.Now.Add(m); Person(r, m, p);
                a.Text(p, "JobString", s => m.Job = s); a.Text(p, "FullContract.Wage.DisplayValue", s => m.Wage = s); a.Text(p, "FullContract.EndDateShortText", s => m.Until = s);
            }
        }, most: 60);
    }

    private static void Person(Reading r, StaffMan m, TypedValue p)
    {
        r.A.Named(p, "", m.P, also: null);
        r.A.Text(p, "Name", s => { if (s != "") Out.AddPrivate(new[] { s }); }, false);
    }

    // One of FM's two lists: people, each with the offers for them
    private static void Rows(Reading r, bool into, List<TypedValue> rows, ClubAsk.Place at)
    {
        if (!r.Listed.Add(into)) return;
        foreach (var row in rows)
        {
            string job = ""; var mine = new List<StaffMan>();
            r.A.Text(row, "JobString", s => { job = s; foreach (var m in mine) if (m.Job == "") m.Job = s; }, at: at);
            r.A.List(row, "TransferOffers", l => { if (mine.Count > 0) return; foreach (var o in l) { var m = Offer(r, o, into, at); mine.Add(m); if (m.Job == "") m.Job = job; } }, at: at, most: 20);
        }
    }

    private static StaffMan Offer(Reading r, TypedValue o, bool into, ClubAsk.Place at)
    {
        var a = r.A; a.At = at;        // (a person is asked from the place that has the names: r.Place)
        var d = new Dealing { In = into, Tag = o.Get() }; var m = new StaffMan { D = d }; r.Offers.Add((m, into));
        var its = ClubAsk.Record(o); d.Ref = its.Kind >= 0 ? $"{its.Kind}/{its.No}" : (d.Tag as Il2CppSystem.Object)?.Pointer.ToString() ?? "";
        a.Ask(o, "UniqueId", v => { double n = ClubAsk.Number(v); d.Id = double.IsNaN(n) ? ClubAsk.Str(v) : n.ToString("0", Sheet.Inv); });
        a.Text(o, "JobString", s => { if (s != "") m.Job = s; }); a.Text(o, "Wage", s => m.Wage = s);
        a.Text(o, "TotalTransferCost", s => d.Fee = d.Fee == "" ? s : d.Fee); a.Words(o, "TransferActivityTableFeeString1", s => { if (s != "") d.Fee = s; });
        a.Num(o, "TransferOfferStatus", n => d.Code = (int)n); a.Words(o, "TransferOfferStatusString", s => d.Status = s);
        a.Ask(o, "OfferRequiresResponse", v => d.Answer = ClubAsk.Yes(v));
        a.Ask(o, "CanAcceptOffer", v => d.CanAccept = ClubAsk.Yes(v)); a.Ask(o, "CanStallOffer", v => d.CanStall = ClubAsk.Yes(v)); a.Ask(o, "CanRejectCancelWithdrawOffer", v => d.CanEnd = ClubAsk.Yes(v));
        bool offer = false, contract = false;
        a.Ask(o, "LinkToOffer", v => { offer = ClubAsk.Yes(v); d.CanTalk = offer || contract; }); a.Ask(o, "LinkToContract", v => { contract = ClubAsk.Yes(v); d.CanTalk = offer || contract; });
        if (!into) a.Named(o, "BuyingClub", d.Club, 1);
        a.Ask(o, "Person", v =>
        {
            a.At = r.Place;
            if (v.Get() is not { } man || m.Tag != null) return;
            var p = Fm.Rewrap(v); m.Tag = man; m.Key = KeyOf(v); m.P.Ref = man;
            Person(r, m, p);
            a.Text(p, "Age", s => m.Age = s);
            if (into) { a.Named(p, "Club", m.Club, 1, false); a.Ask(p, "Club", _ => r.Clubs.Add(m)); } else m.Club = new Named();
            a.Num(p, "NonPlayerDisplayableReputation", n => { if (StaffCardPlan.Standing(n) is > 0 and var id) try { m.Standing = Dump.Plain(Fm.Text(new SI.Translation.TranslationID { GameID = id }.GetTranslatedString() ?? "")); } catch { } });
            if (!into) return;
            // FM's own list of jobs with its number for each, for an offer whose job is no group's name
            var types = r.Types[m] = new();
            foreach (string kind in new[] { "Managerial", "Coaching", "Scouting", "Medical" })
                a.List(p, $"StaffRoles.{kind}StaffRoles", rows => { foreach (var row in rows) { var q = new[] { ("", "") }; types.Add(q); a.Text(row, "JobString", s => q[0].Item1 = s, false); a.Ask(row, "JobType", t => q[0].Item2 = TypeOf(t), false); } }, false, most: 14);
        });
        a.At = r.Place;
        return m;
    }

    // All of it is in, or as much as FM says
    private static void Take(Reading r, float now)
    {
        _next = null;
        var f = r.F; bool known = r.Listed.Count == 2 || r.Count == 0, places = f.Jobs.Any(j => j.Name != "" && j.Known);
        if (!known || !places)
        {
            // nothing said is not "no offers": asked again, and what is shown stays
            string missing = r.A.Missing; r.End();
            if (++_voids <= 3) { Note($"FM said nothing of the {(known ? "places" : "offers")} ({missing}): asked again"); Want(now + 0.4f * _voids, false); }
            else if (_own != null) { _stale = false; _voids = 0; }
            return;
        }
        _voids = 0; _readAt = now; _stale = false;
        foreach (var d in f.Depts) { d.Jobs.RemoveAll(j => j.Name == ""); foreach (var j in d.Jobs) j.Now.RemoveAll(m => !m.P.Is); }       // (FM's list has a row for each empty place)
        // an offer once, whichever of FM's lists it stands in; whose person it is says which way it goes
        var had = new HashSet<string>(); var how = new List<string>();
        foreach (var (m, into) in r.Offers)
        {
            if (!m.P.Is) { how.Add("one FM gave no name for"); continue; }
            if (m.Key == "") m.Key = m.P.Name;
            if (!had.Add(m.D.Id != "" ? "#" + m.D.Id : $"{m.Key}|{into}")) continue;
            if (into)
            {
                var j = StaffOffersRule.Place(m, f.Depts, r.Types.TryGetValue(m, out var t) ? t.Select(q => q[0]) : null);
                how.Add($"{m.Job} to {(j.Known ? j.Name : "no group")}, state {m.D.Code}{(j.Has(m) ? ", counted by FM already" : "")}{(m.Over ? ", over" : "")}");
            }
            else { var j = f.Jobs.FirstOrDefault(q => q.Has(m)) ?? StaffOffersRule.Group(m.Job, f.Depts); f.Leaving.Add((m, j)); how.Add($"{m.Job} may leave {j?.Name ?? "no group"}, state {m.D.Code}{(m.Over ? ", over" : "")}"); }
        }
        // what was answered here, until FM says what came of it
        var deals = f.Offers.Concat(f.Leaving.Select(l => l.Man)).Select(m => { if (m.D.Id == "") m.D.Id = m.Key; return m.D; }).ToList();
        Given.Settle(deals, null, r.From, true);
        foreach (var (id, came) in Given.Came) Note($"{id} after {came}");
        Given.Came.Clear();
        f.Wages = r.Left; f.After = StaffOffersRule.After(r.Left, r.Sum, f.Offers.Where(o => !o.Over).Select(o => o.Wage)); f.Read = true; f.Chosen = _chosen;
        StaffOffersRule.Order(f); _chosen = f.Chosen;
        string said = StaffOffersRule.Said(f); bool first = _own == null, same = said == _said;
        if (same && !first) { r.End(); return; }                            // the one shown stays, and its buttons with it
        if (!first && StaffOffersRule.Rows(f) != StaffOffersRule.Rows(_own.F)) Desk.Lock.Moved(now);
        _own?.End(); _own = r; _said = said; _change++;
        Note($"{r.Offers.Count} offers in FM's lists{(_bareAsk ? " (asked bare)" : "")}, count {r.Count:0}, in {(now - r.From) * 1000:0} ms, {r.A.Count} asks; {string.Join("; ", how)}{(r.A.AllIn ? "" : "; not answered: " + r.A.Missing)}");
        if (first || _notes < 20) Note("places: " + string.Join("; ", f.Depts.Select(d => d.Name + " " + string.Join(", ", d.Jobs.Where(j => j.Type != "" || j.Known).Select(j => $"{j.Name} ({j.Type}) {j.Count}/{j.Limit} with {j.Now.Count} people{string.Concat(j.Now.Select(m => m.Job).Where(s => s != "" && s != j.Name).GroupBy(s => s).Select(g => $", {g.Count()} {g.Key}"))}")))));
        r.A.End();                                                          // what moves is asked for again (_watch)
        if (_watch == null) Watch();
    }

    private static void Watch()
    {
        var w = _watch = new ClubAsk(Part + " watch") { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null) };
        foreach (string path in new[] { Of + "TransferOffersStaffCountAll", Of + "StaffAllWagesValueString", Of + "StaffAllCompensationValueString", "RemainingWageBudgetWithText" })
        {
            string was = null;
            w.Ask(ClubOurs.Club, path, v => { string s = v.AsString() ?? ""; if (was != null && was != s) Want(Time.realtimeSinceStartup + 0.15f, false); was = s; }, false);
        }
    }

    // A press has gone to FM. True: the page says from now on that it is answered. What FM makes of it is read a moment later, and once more when it has had its time
    private static bool Pressed(float now, FmAct act, bool can, bool going, int held)
    {
        Desk.Lock.Pressed(act.Offer, now);
        Note($"{act.Text} {(held < 0 ? "pressed" : $"goes to FM after {held} ms held")} ({act.Key}{(can ? "" : ", which FM doesn't allow")}{(going ? "" : ", nothing in FM's line for it")})");
        Want(now + 0.3f, false); Want(now + 1.5f, false);
        var d = can ? By(act.Offer) : null;
        if (d == null) return false;
        Asks.Press(act.Offer, now); _reply = act.Cell == "" ? Reply.Ended : RecruitDraw.ReplyBy(act.Cell, d);
        // FM asks before it withdraws: nothing is said to be withdrawn until that is answered. The answers to other clubs go at once, as in Transfer Offers
        if (act.Cell == "" || _reply == Reply.None) return false;
        Say(d, _reply, now, going);
        return true;
    }
    private static void Say(Dealing d, Reply r, float now, bool sent = true)
    {
        if (r == Reply.None) Given.Undo(d.Id); else Given.Press(d, r, now, sent);
        d.Reply = r; _said = StaffOffersRule.Said(_own.F); _change++;
    }

    // ---- FM's own question ---------------------------------------------------------------------------------------------------------------------------

    private static readonly FmQuestion Asks = new();
    private static Reply _reply;                                 // what the press comes to if FM is told Yes
    private static VisualElement _question;
    private static readonly List<object> Ears = new();
    private const string Mark = "olr-heard";                     // Yes is listened for in this window

    // Fade's hook for FM's window of questions
    internal static void Question(VisualElement panel)
    {
        float now = Time.realtimeSinceStartup;
        if (_broken || !Asks.Opened(now)) return;
        _question = panel;
        Note($"FM asks about {Asks.Offer}");
        // an answer FM asks about after all isn't given yet
        if (By(Asks.Offer) is { } d && d.Reply != Reply.None) Say(d, Reply.None, now);
        if (panel.ClassListContains(Mark)) return;                          // told by the window itself: FM can make a new one at the address of the last
        void Hear<T>() where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> on = e => { try { for (var a = e.target?.TryCast<VisualElement>(); a != null; a = a.hierarchy.parent) if (a.name == "si-visible-primary") { Asks.Yes(); return; } } catch { } };
            var h = DelegateSupport.ConvertDelegate<EventCallback<T>>(on); Ears.Add(on); Ears.Add(h);
            panel.RegisterCallback(h, TrickleDown.TrickleDown);
        }
        Hear<ClickEvent>(); Hear<NavigationSubmitEvent>(); panel.AddToClassList(Mark);
    }

    private static void Questioned(float now)
    {
        if (Asks.Offer is not { } offer) return;
        var end = Asks.Look(_question != null && ClubStage.Showing(_question), now);
        if (end == FmQuestion.End.None) return;
        Asks.Clear(); _question = null;
        Note($"FM's question about {offer} is gone: {(end == FmQuestion.End.Yes ? "Yes" : "not Yes, all as it was")}");
        if (end == FmQuestion.End.Yes && _reply != Reply.None && By(offer) is { } d) Say(d, _reply, now);
        Want(now + 0.3f, false); Want(now + 1.5f, false);
    }

    // ---- the page's own ------------------------------------------------------------------------------------------------------------------------------

    private static Bx Card(StaffMan m) => StaffCard.Of("o:" + m.Key, m.P, m.Job, Time.realtimeSinceStartup);

    private static void Clicked(string what)
    {
        try
        {
            if (what == "fm") { Stage.ToFm("Back to Staff Offers"); return; }
            if (what == "go:search") { if (!Rail.PressTab("Staff Recruitment", 2)) Note("no way to Staff Recruitment in the tabs"); return; }
            if (!what.StartsWith("staff:", StringComparison.Ordinal) || _own == null) return;
            string key = what.Substring(6); if (key == _chosen) return;
            _chosen = _own.F.Chosen = key; _change++;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }
}
