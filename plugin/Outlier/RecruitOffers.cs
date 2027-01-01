using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;

namespace Outlier;

// Every transfer offer, in and out, for the transfer activity screen (owner 23 Dec 2026 04:51 "one place where I can easily access,
// manage and negotiate all incoming and outgoing transfer offers"), with the budgets as they are and as they would be.
//
// Read on its own since 0.13. It was a part of the one big reading of all the recruitment pages (3,126 asks), so that Deals waited for
// every target's figures and was seconds behind what had been done to an offer. An offer takes some 40 asks, its player 20: a handful
// of them is read in a few frames.
//  * Read once the career has loaded and after a Continue, in quiet moments, so that the screen opens with all of it.
//  * Read again when FM's count of offers or a budget moves (RecruitPages.Watch), and when the screen is opened.
//  * While the screen is open FM's answers are still listened to. What an answer of ours does to an offer FM only says to asks made after it: then
//    the offers are read again, until FM shows it (Replies.Look).
// Drawn again only where something it says has changed (OfferRule.Says). Read only: the answers are FM's own buttons (FmButton).
internal static class RecruitOffers
{
    private const float GiveUp = 1.6f, Stay = 8f, Between = 0.5f, Fresh_ = 1f;
    private const string Of = "TransferActivity.";
    // FM's lists of what is in an offer, in the order they are shown; the ones of a loan make it a loan
    private static readonly (string Path, bool Loan)[] Lists =
    {
        ("TransferFeesTooltipList", false), ("LoanToBuyFeesTooltipList", true), ("LoanFutureFeesTooltipList", true), ("LoanOptionsTooltipList", true),
        ("TransferClausesTooltipList", false), ("LoanClausesTooltipList", true), ("LoanFutureClausesTooltipList", true),
    };

    private sealed class Reading
    {
        public readonly ClubAsk A = new("recruit offers");
        public readonly List<OfferRule.Raw> All = new();
        public readonly Dictionary<(int, int), Prospect> Who = new();
        public readonly Dictionary<bool, List<TypedValue>> Listed = new();
        public ClubAsk.Place Place;
        public readonly Purse Purse = new();
        public readonly Named Us = new() { Kind = 1 };
        public readonly List<string> Kinds = new();                // FM's numbers for a kind, a state and a way, for the log
        public float From, At; public int Seen; public bool None, Day;      // Day: the first of a new day
    }

    private static Reading _next, _live;                           // under way; the one shown, while it is still listened to
    private static List<Dealing> _deals;                           // null: not read yet
    private static Purse _purse;
    private static string _says = "";
    private static float _readAt = -100f, _wantAt = -1f, _seenAt = -100f;
    private static float _retryAt;
    private static bool _stale, _seen, _again, _moved;             // _moved: something is known to have changed since it was read
    private static int _notes, _voids, _faults;

    internal static int Version { get; private set; }              // what the pages say of the offers has changed
    internal static bool In => _deals != null;
    // Shown as it is, what is known would be of yesterday, or from before something was done to an offer
    internal static bool Behind => _deals == null || _stale || _moved;
    // An answer is given to one of FM's own offers. While they are being read again it isn't certain that each button still has the one it
    // is drawn beside, so a press waits for that moment (FmButton, HeldPress)
    internal static bool Unsure => Behind || _next != null;
    private sealed class Mine : AnswerDesk
    {
        internal override bool Unsure => RecruitOffers.Unsure;
        internal override string Says(FmAct act) => RecruitOffers.Says(act);
        internal override bool Current(FmAct act) => RecruitOffers.Current(act);
        internal override void Heard(FmAct act) => RecruitOffers.Heard(act);
        internal override bool Pressed(float now, FmAct act, bool can, bool going, int held) => RecruitOffers.Pressed(now, act, can, going, held);
    }
    internal static readonly AnswerDesk Desk = new Mine();
    internal static AnswerLock Lock => Desk.Lock;
    internal static HeldPress Held => Desk.Held;
    private static readonly Replies Given = new();                 // what was answered, and the offers' places on the open page
    private static string _rows = "";
    private static float _from = -100f;                            // when the reading the offers are of was begun

    // An answer has gone to FM (can: its button could be pressed; going: FM has it in line). True: the page says so from now on. What FM says
    // of the offer next is for the log
    internal static bool Pressed(float now, FmAct act, bool can, bool going, int held = -1)
    {
        Lock.Pressed(act.Offer, now);
        _notes = Math.Min(_notes, 8);
        Note($"{act.Text} pressed ({act.Key}{(can ? "" : ", which FM doesn't allow")}{(going ? "" : ", nothing in FM's line for it")}{(held < 0 ? "" : $", held for {held} ms")})");
        var d = can ? _deals?.Find(x => x.Id == act.Offer) : null;
        if (d == null || RecruitDraw.ReplyBy(act.Cell, d) is not (> Reply.None and var r)) return false;
        Given.Press(d, r, now, going);
        Again(now);
        return true;
    }
    // What an offer says, for a press that has to wait. Talks can be opened whatever it says; null: there is no such offer
    internal static string Says(FmAct act) => Says(act.Offer, act.Cell);
    private static string Says(string offer, string cell) => _deals?.Find(d => d.Id == offer && !d.Left) is { } d ? cell == RecruitDraw.Cell.Open ? "" : OfferRule.Same(d) : null;
    // The button is for the offer as it was read last, not for the one before a reading that is about to be drawn
    internal static bool Current(FmAct act) => _deals?.Find(d => d.Id == act.Offer) is { } d && $"{d.Id} {d.Ref}".Trim() == act.Key;
    internal static void Heard(FmAct act) { _notes = Math.Min(_notes, 8); Note($"{act.Text} pressed ({act.Key}) while {(Unsure ? "the offers are read" : "FM's button isn't ready")}: held"); }
    // Those that wait, against what FM says now
    private static void Waiting(float now, bool seen)
    {
        if (!Held.Any) return;
        if (!seen) { Held.Clear(); return; }
        foreach (string id in Held.Offers)
        {
            string cell = Held.Cell(id); var d = _deals?.Find(x => x.Id == id);
            bool? can = cell switch { RecruitDraw.Cell.Accept => d?.CanAccept, RecruitDraw.Cell.Stall => d?.CanStall, RecruitDraw.Cell.End => d?.CanEnd, _ => d?.CanTalk };
            if (Held.Check(id, Says(id, cell), can, !Unsure, now) is { Length: > 0 } why) Note($"the press held for {id} is let go: {why}");
        }
    }
    // The offers as FM gave them last, with what has been done to them since
    private static void Again(float now) { if (_deals != null) Say(_deals.Where(d => !d.Left).ToList(), _purse, _from, now); }
    private static string Allows(Dealing d) { static string Y(bool? b) => b == null ? "?" : b.Value ? "yes" : "no"; return $"state {d.Code}{(d.Answer ? ", to answer" : "")}; can be accepted {Y(d.CanAccept)}, stalled {Y(d.CanStall)}, ended {Y(d.CanEnd)}"; }

    private static void Note(string s) { if (_notes++ < 12) Out.Line("offers: " + s); }

    internal static void NewSave() { End(); _deals = null; _purse = null; _says = ""; _readAt = -100f; _wantAt = -1f; _retryAt = 0f; _voids = 0; _stale = _seen = _again = _moved = false; Given.Clear(); Held.Clear(); Version++; }
    internal static void End() { _next?.A.End(); _live?.A.End(); _next = _live = null; }
    internal static void Stale() { _stale = true; Given.Day(UnityEngine.Time.realtimeSinceStartup); Held.Clear(); }
    internal static void Failed(float now, string why) { End(); _retryAt = ++_faults > ClubStage.MaxFaults ? float.MaxValue : now + 10f * _faults; Note($"a fault: {why}"); }
    internal static void Changed(float at) { _moved = true; Want(at); }
    private static void Want(float at) { if (_wantAt < 0 || at < _wantAt) _wantAt = at; }

    // Each frame. seen: the screen is open, or being opened
    internal static void Step(float now, bool seen) { Turn(now, seen); Waiting(now, seen); }
    private static void Turn(float now, bool seen)
    {
        if (seen && !_seen && _next == null && now - _readAt > Fresh_) Want(now);
        bool opened = seen && !_seen;
        _seen = seen;
        if (seen) _seenAt = now;
        if (opened) { Given.Leave(now); Again(now); Lock.Moved(-100f); }      // nobody has seen the places they had before
        // what is still being asked for would come again as it was
        if (_next == null && Given.Look(now)) { _live?.A.End(); _live = null; Want(now + Replies.Rest); }
        if (_next == null && Due(now, seen)) Begin(now);
        if (_next is { } r)
        {
            long until = 0;
            if (seen) until = Idle.ForPage(4);
            if (seen || Idle.Take(now, out until)) r.A.Pump(until);
            bool named = r.None || r.Listed.Count == 2 && r.All.TrueForAll(o => o.D.P.Known);
            if (r.A.Settled(now, named, GiveUp)) Take(r, now);
        }
        if (_live is not { } l) return;
        if (!l.A.Empty) l.A.Pump(Idle.ForPage(1));
        if (_again) { _again = false; _alarm = true; Changed(Math.Max(now, l.From + Between)); }
        if (l.A.Version != l.Seen) Say(l, now);
        if (now - _seenAt > 1f && (l.A.AllIn || now - l.At > Stay)) { l.A.End(); _live = null; }
    }

    private static bool Due(float now, bool seen)
    {
        if (now < _retryAt || _deals != null && !_stale && !(_wantAt >= 0 && now >= _wantAt)) return false;
        return (seen ? ClubOurs.Now(now) : ClubOurs.Ready(now, "recruit offers")) && ClubOurs.Team != null && ClubOurs.Human != null;
    }

    private static void Begin(float now)
    {
        bool day = _stale;
        _wantAt = -1f; _moved |= _stale; _stale = false;
        var r = _next = new Reading { From = now, Day = day }; var a = r.A; var club = ClubOurs.Club; var p = r.Purse;
        // FM needs no names beside an ask for an offer. Those that have them are asked too, and count where the bare ones aren't answered:
        // of the two kinds one went quiet for minutes after a Continue in the owner's game (0.12.0, 04:49:56). A player's facts need them
        r.Place = ClubAsk.PlaceOf(club, ClubOurs.Team, null, true, null, ("isplayerrecruitment", TypedValue.Create(true)), ("boolean", TypedValue.Create(true)));
        a.Named(club, "", r.Us, 1);
        RecruitRead.Cash(a, club, "TransferBudget", d => p.Transfer = d);
        RecruitRead.Wage(a, p, club, "RemainingWageBudgetWithText", "RemainingWageBudget", d => p.Wages = d);
        a.Num(club, "TransferIncomePercent", n => p.KeepsPercent = n > 0 && n <= 1 ? n * 100 : n);
        a.Num(club, Of + "TransferOffersPlayerCountAll", n => r.None = n == 0);
        foreach (bool into in new[] { true, false })
        {
            bool way = into;
            string path = Of + (way ? "TransferActivityPlayerListIn" : "TransferActivityPlayerListOut");
            a.List(club, path, rows => Rows(r, way, rows, null), most: 60);
            a.List(club, path, rows => Rows(r, way, rows, r.Place), false, r.Place, 60);
        }
        RecruitRead.Wage(a, p, club, Of + "PendingRemainingWageBudgetWithText", Of + "PendingRemainingWageBudget", d => p.WagesAfter = d);
    }

    // One of FM's two lists: players, each with the offers for them. A list that comes again with others in it is read afresh
    private static void Rows(Reading r, bool into, List<TypedValue> rows, ClubAsk.Place at)
    {
        if (r.Listed.TryGetValue(into, out var was)) { if (!Alike(was, rows)) _again = true; return; }
        r.Listed[into] = rows;
        r.A.At = at;
        for (int i = 0; i < rows.Count; i++)
        {
            List<TypedValue> had = null;
            r.A.List(rows[i], "TransferOffers", l =>
            {
                if (had != null) { if (!Alike(had, l)) _again = true; return; }
                had = l;
                foreach (var o in l) Offer(r, o, into);
            }, most: 20);
        }
    }
    // The same ones in the same order. Where FM's own numbers for them don't tell, and reading again has shown nothing new three times
    // over, only their number counts
    private static int _alarms;
    private static bool _alarm;
    private static bool Alike(List<TypedValue> a, List<TypedValue> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
        {
            var (x, y) = (ClubAsk.Record(a[i]), ClubAsk.Record(b[i]));
            if (x.Kind >= 0 && y.Kind >= 0) { if (x != y) return false; continue; }
            if (_alarms < 3) try { if (!a[i].Equals(b[i])) return false; } catch { return false; }
        }
        return true;
    }

    private static void Offer(Reading r, TypedValue o, bool into)
    {
        var a = r.A; var x = new OfferRule.Raw(Lists.Length) { ListedIn = into }; var d = x.D;
        r.All.Add(x);
        d.Tag = o.Get();
        var its = ClubAsk.Record(o);
        d.Ref = its.Kind >= 0 ? $"{its.Kind}/{its.No}" : (d.Tag as Il2CppSystem.Object)?.Pointer.ToString() ?? "";
        string kind = "", state = "", way = "";
        a.Ask(o, "UniqueId", v => { double n = ClubAsk.Number(v); d.Id = double.IsNaN(n) ? ClubAsk.Str(v) : n.ToString("0", Sheet.Inv); });
        a.Named(o, "BuyingClub", x.Buyer, 1, also: v => x.WeBuy = Ours(v));
        a.Named(o, "SellingClub", x.Seller, 1, also: v => x.WeSell = Ours(v));
        a.Ask(o, "Person", v =>
        {
            if (v.Get() is not { } man || d.P.Tag != null) return;
            var src = Fm.Rewrap(v); var no = ClubAsk.Record(v);
            if (no.Kind >= 0 && r.Who.TryGetValue(no, out var known)) { d.P = known; return; }
            if (no.Kind >= 0) r.Who[no] = d.P;
            var p = d.P; bool own = !OfferRule.Into(x, r.Us);
            p.Tag = p.P.Ref = man; p.Ours = own;
            a.Text(src, "Name", s => { if (s == "") return; p.P.Name = s; Out.AddPrivate(new[] { s }); });
            a.Ask(src, "Name", n => { p.P.Raw = n.AsString() ?? ""; p.Id = Faces.Id(p.P.Raw, ClubRead.Said(Fm.Text(p.P.Raw))) ?? ""; });
            var how = a.At; a.At = r.Place;
            RecruitRead.Facts(a, src, p, own, false, s => RecruitRead.Sign(r.Purse, s));
            if (!own) RecruitRead.Clubs(a, src, p);
            a.At = how;
        });
        a.Num(o, "TransferOfferStatus", n => { d.Code = (int)n; state = d.Code.ToString(Sheet.Inv); });
        a.Ask(o, "OfferRequiresResponse", v => d.Answer = ClubAsk.Yes(v));
        a.Words(o, "TransferActivityTableFeeString1", s => d.Fee = s);
        a.Words(o, "TransferActivityTableFeeString2", s => d.FeeMore = s);
        a.Words(o, "TransferOfferStatusString", s => d.Status = s);
        a.Text(o, "TransferOfferTypeString", s => d.Kind = s);
        a.Words(o, "TransferActivityTableDurationString", s => d.Length = s);
        a.Num(o, "TransferOfferType", n => kind = n.ToString("0", Sheet.Inv));
        a.Num(o, "ActiveTransferDirection", n => { way = n.ToString("0", Sheet.Inv); r.Kinds.Add($"type {kind} state {state} way {way} in {(into ? "in" : "out")} ({d.Ref})"); });
        a.Num(o, "TotalTransferCost", n => x.Total = n);
        a.Num(o, "WagePercentagePlaying", n => x.Share = n);
        // an amount by the week, month or year only: a bare number could be of any of them
        a.Text(o, "Wage", s => { var (_, sum, per) = ContractPlan.ParseMoney(s); if (ContractPlan.PerYear(per) > 0) x.Wage = sum; });
        a.Ask(o, "CanAcceptOffer", v => d.CanAccept = ClubAsk.Yes(v));
        a.Ask(o, "CanStallOffer", v => d.CanStall = ClubAsk.Yes(v));
        a.Ask(o, "CanRejectCancelWithdrawOffer", v => d.CanEnd = ClubAsk.Yes(v));
        bool offer = false, contract = false;
        a.Ask(o, "LinkToOffer", v => { offer = ClubAsk.Yes(v); d.CanTalk = offer || contract; });
        a.Ask(o, "LinkToContract", v => { contract = ClubAsk.Yes(v); d.CanTalk = offer || contract; });
        for (int i = 0; i < Lists.Length; i++)
        {
            var to = x.Lists[i];
            a.List(o, Lists[i].Path, rows =>
            {
                to.Clear();
                foreach (var row in rows)
                {
                    int at = to.Count; to.Add(("", ""));
                    a.Words(row, "PropertyValue", s => { if (at < to.Count) to[at] = (s, to[at].Much); });
                    a.Words(row, "DisplayValue", s => { if (at < to.Count) to[at] = (to[at].What, s); });
                }
            }, most: 40);
        }
    }
    private static bool? Ours(TypedValue club)
    {
        if (ClubOurs.Is(club)) return true;
        var (a, b) = (ClubAsk.Record(club), ClubAsk.Record(ClubOurs.Club));
        return a.Kind < 0 || b.Kind < 0 || a.Kind != b.Kind ? null : a == b;
    }

    // All of it is in, or as much as FM says
    private static void Take(Reading r, float now)
    {
        _next = null; _readAt = r.At = now;
        if (!r.None && r.Listed.Count == 0)
        {
            // FM says nothing for a few seconds after a save is loaded over another. That is not "no offers": asked again
            r.A.End();
            _moved = _deals != null; _wantAt = now; _retryAt = now + Math.Min(30f, 2f * ++_voids);
            if (_voids <= 3) Note("FM said nothing about the offers: asked again");
            return;
        }
        _voids = _faults = 0; _moved = _wantAt >= 0;                         // changed again while it was read
        _live?.A.End(); _live = r;
        bool first = _deals == null; int was = Version;
        if (r.Day) Given.Leave(r.From);                                         // what is new today stands where it belongs, not last
        Say(r, now);
        if (_alarm && ++_alarms == 3) Note("FM's lists come again with nothing new in them: only how many there are is gone by");
        if (Version != was) _alarms = 0;
        _alarm = false;
        if (first || Version != was)
            Note($"{r.All.Count} in FM's lists, {_deals.Count} once each ({_deals.Count(d => d.In)} in, {_deals.Count(d => !d.In)} out, {_deals.Count(d => d.Answer)} to answer, {_deals.Count(d => d.CanEnd == true)} can be ended) in {(now - r.From) * 1000:0} ms, {r.A.Count} asks; {string.Join("; ", r.Kinds.Distinct().Take(6))}; not answered: {r.A.Missing}");
        foreach (var d in _deals)
        {
            var p = d.P; var c = d.Club;
            Faces.Fetch(p.P.Raw, p.P.Name, () => p.P.Ref as Il2CppSystem.Object, false);
            if (c.Is) Faces.Fetch(c.Raw, c.Name, () => c.Ref as Il2CppSystem.Object, true, kind: Faces.Of.Club);
        }
    }

    private static void Say(Reading r, float now)
    {
        r.Seen = r.A.Version;
        Say(OfferRule.From(r.All, r.Us, r.Purse, i => Lists[i].Loan), r.Purse, r.From, now);
    }
    private static void Say(List<Dealing> l, Purse p, float from, float now)
    {
        l = Given.Settle(l, _deals, from, _seen);
        foreach (var (id, how) in Given.Came) { _notes = Math.Min(_notes, 10); Note($"{id} after {how}{(l.Find(d => d.Id == id) is { Left: false } d ? $" ({Allows(d)})" : "")}"); }
        Given.Came.Clear();
        string rows = OfferRule.Rows(l), says = rows + OfferRule.Says(l, p);
        bool same = _deals != null && says == _says;
        if (_deals != null && rows != _rows) Lock.Moved(now);
        _deals = l; _purse = p; _from = from; _says = says; _rows = rows;
        if (!same) Version++;
    }

    // What is known, to a reading the pages are drawn from
    internal static void Put(Recruiting f)
    {
        if (f == null || _deals == null) return;
        f.Deals.Clear(); f.Deals.AddRange(_deals);
        f.DealsIn = true;
        OfferRule.Money(_purse, f.Purse);
        foreach (var d in _deals) OfferRule.Join(d.P, d.In ? f.Found : f.Own);
        if (f.OwnIn) RecruitRule.Weigh(f);           // one who is sold leaves a place open
    }
}
