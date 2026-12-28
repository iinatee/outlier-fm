using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Outlier;

// 0.13, the transfer activity screen (owner 23 Dec 2026 04:50 "Why is the same player listed both in and out?", 05:14 "Build it as
// redrawn"): what follows from what FM says of its offers, free of Unity and FM types (OfferRuleTests). RecruitOffers.cs asks FM.
internal static class OfferRule
{
    // An offer as FM gives it, before it is known which way it goes
    internal sealed class Raw
    {
        public readonly Dealing D = new();
        public readonly Named Buyer = new() { Kind = 1 }, Seller = new() { Kind = 1 };
        public bool? WeBuy, WeSell;                                // by FM's own records of the clubs; null: not answered
        public bool ListedIn;                                      // which of FM's two lists it stood in
        public double Share = double.NaN, Total = double.NaN, Wage = double.NaN;   // Share: of the wage, on a loan, in percent; Total: FM's sum of all the fees
        public readonly List<(string What, string Much)>[] Lists;  // FM's lists of fees and clauses, in the order they are shown
        public Raw(int lists) { Lists = new List<(string, string)>[lists]; for (int i = 0; i < lists; i++) Lists[i] = new(); }
    }

    // Which way it goes is a matter of whose player it is, not of the list it was found in: FM gave the owner's bid in both
    internal static bool Into(Raw r, Named us)
    {
        bool? buy = r.WeBuy ?? Named(r.Buyer, us), sell = r.WeSell ?? Named(r.Seller, us);
        return buy == true && sell != true || !(sell == true && buy != true) && r.ListedIn;
    }
    private static bool? Named(Named c, Named us) => c.Is && us.Is ? c.Name == us.Name : null;

    // The offers as the page has them: each once, those with a player FM named, the wages and the terms worked out
    internal static List<Dealing> From(IEnumerable<Raw> all, Named us, Purse purse, Func<int, bool> loanList)
    {
        var l = new List<Dealing>(); var seen = new HashSet<string>();
        foreach (var r in all)
        {
            var d = r.D;
            d.In = Into(r, us);
            d.Club = d.In ? r.Seller : r.Buyer;
            if (!d.P.Known) continue;
            string who = d.P.Id != "" ? d.P.Id : d.P.P.Name;
            if (!seen.Add(d.Id != "" ? "#" + d.Id : $"{who}|{d.Club.Name}|{d.In}")) continue;
            if (d.Id == "") d.Id = $"{who}|{d.Club.Name}";
            d.Loan = d.Kind.Contains("loan", StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < r.Lists.Length; i++) if (loanList(i) && r.Lists[i].Any(q => q.What != "")) d.Loan = true;
            double fee = ContractPlan.ParseMoney(d.Fee).Value;
            d.Sum = !double.IsNaN(fee) && !d.Fee.Contains('%') ? fee : r.Total;
            d.Wage = r.Wage;
            if (d.Loan && double.IsNaN(d.Wage) && !double.IsNaN(r.Share) && !double.IsNaN(d.P.Wage)) d.Wage = d.P.Wage * Math.Clamp(r.Share <= 1 ? r.Share : r.Share / 100, 0, 1);
            Terms(d, r.Lists);
            l.Add(d);
        }
        Wages(l, purse);
        return l;
    }

    // Everything in the offer, the fee first, nothing twice
    private static void Terms(Dealing d, List<(string What, string Much)>[] lists)
    {
        d.Terms.Clear();
        string Bare(string s) => new(s.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (d.Fee != "") d.Terms.Add(("Fee", d.Fee));
        bool fee = false;
        foreach (var l in lists)
            foreach (var (what, much) in l)
            {
                if (what == "" || d.Terms.Contains((what, much))) continue;
                // the first that says what the fee says is the fee
                if (!fee && d.Fee != "" && Bare(much) == Bare(d.Fee)) { fee = true; continue; }
                var said = Clause(what, much == "" ? "Yes" : much);
                if (!d.Terms.Contains(said)) d.Terms.Add(said);
            }
    }

    // FM says a clause twice, in its name and in its value: "After League Appearances", "\u00a32,400,000 after 20 league appearances" (the owner's pictures of
    // 28 Dec, on 0.48.2: the two didn't fit beside each other). Said once: what has to happen, and the amount. What doesn't read like that stays as FM has it
    private static readonly Regex Paid = new(@"^(?<sum>[^\d\s]{0,4}\s?\d[\d.,]*\s?(?:%|K|M|BN|B)?)\s+(?<rest>\p{L}.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex Parts = new(@"^over (?<n>\d+) instal?lments?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex Apart = new(@"\((?<n>\d+) monthly\)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    internal static (string What, string Much) Clause(string what, string much)
    {
        var m = Paid.Match(much.Trim());
        if (!m.Success) return (what, Brief(much));
        string sum = Brief(m.Groups["sum"].Value), rest = m.Groups["rest"].Value.Trim();
        var parts = Parts.Match(rest);
        if (parts.Success)
        {
            string n = parts.Groups["n"].Value; var apart = Apart.Match(what);
            return ((n == "1" ? "1 instalment" : n + " instalments") + (!apart.Success ? "" : apart.Groups["n"].Value == "1" ? ", every month" : $", every {apart.Groups["n"].Value} months"), sum);
        }
        // every word of the name is in the value too
        static IEnumerable<string> Words(string s) => Regex.Matches(s.ToLowerInvariant(), @"\p{L}+").Select(x => x.Value.TrimEnd('s'));
        var there = Words(rest).ToHashSet();
        return Words(what).All(w => w is "minimum" or "after" or "percentage" or "of" or "the" || there.Contains(w)) ? (char.ToUpperInvariant(rest[0]) + rest.Substring(1), sum) : (what, $"{sum} {rest}");
    }

    // "\u00a32,400,000": "\u00a32.4M", as FM writes it elsewhere. Only where nothing of it is lost
    private static string Brief(string sum) => OfferFigures.Money(sum, out double v, out string unit) && unit == "" && !sum.Contains('%') && OfferFigures.Exact(v, OfferFigures.Sign(sum)) is var s
        && OfferFigures.Money(s, out double back, out _) && Math.Abs(back - v) < 0.5 ? s : sum;

    // With one offer alive, what FM says the wages come to is what this one does to them (the owner's picture: £127K left, £111K after,
    // for a player paid £8K where he is now: FM counts what he is likely to ask for). Not where that is less than the player is paid, or that isn't
// known: then FM's sum is of something else (0.48.1: £98.2K left, £95.6K after, whether a player on £220K came or went)
    private static void Wages(List<Dealing> l, Purse p)
    {
        var alive = l.Where(d => !RecruitRule.Where(d).Over).ToList();
        if (alive.Count != 1 || double.IsNaN(p.Wages) || double.IsNaN(p.WagesAfter)) return;
        double by = alive[0].In ? p.Wages - p.WagesAfter : p.WagesAfter - p.Wages;
        if (by > 0 && by >= (double.IsNaN(alive[0].Wage) ? alive[0].P.Wage : alive[0].Wage)) alive[0].Wage = by;
    }

    // All that is drawn of them, as one text: read again and the same, nothing is drawn again
    internal static string Says(IEnumerable<Dealing> l, Purse p)
    {
        var s = new StringBuilder();
        void A(object x) => s.Append(x).Append('|');
        foreach (var d in l)
        {
            A(d.Id); A(d.Ref); A(d.In); A(d.Answer); A(d.Code); A(d.Reply); A(d.Left); A(d.Fee); A(d.FeeMore); A(d.Kind); A(d.Status); A(d.Length); A(d.Loan); A(d.Sum); A(d.Wage); A(d.Club.Name);
            A(d.CanAccept); A(d.CanStall); A(d.CanEnd); A(d.CanTalk);
            foreach (var q in d.Terms) { A(q.What); A(q.Much); }
            var w = d.P;
            A(w.P.Name); A(w.Mask); A(w.Words); A(w.Age); A(w.WageText); A(w.ValueText); A(w.End); A(w.Suitors); A(w.Club.Name); A(w.Grade); A(w.Days); A(w.Now.Value); A(w.Could.Value); A(w.Injured); A(w.Listed); A(w.Scouted);
            foreach (var c in w.Clubs) A(c.Name);
            s.Append('\n');
        }
        A(p.Transfer); A(p.Wages); A(p.WagesAfter); A(p.Sign); A(p.Per); A(p.KeepsPercent);
        return s.ToString();
    }

    // Everything an offer asks and gives: two that say the same here are the same offer to answer
    internal static string Same(Dealing d) => $"{d.In}|{d.Code}|{d.Answer}|{d.Loan}|{d.Fee}|{d.FeeMore}|{d.Length}|" + string.Join("|", d.Terms.Select(t => t.What + "=" + t.Much));

    // Which offer stands where on the page
    internal static string Rows(IEnumerable<Dealing> l) => string.Join("\n", RecruitRule.ByPlayer(l).Select(b => b.Key + ": " + string.Join(", ", b.Offers.Select(d => d.Id)))) + "\n";

    // The money, from one reading to the pages'
    internal static void Money(Purse from, Purse to)
    {
        if (!double.IsNaN(from.Transfer)) to.Transfer = from.Transfer;
        if (!double.IsNaN(from.Wages)) to.Wages = from.Wages;
        if (!double.IsNaN(from.KeepsPercent)) to.KeepsPercent = from.KeepsPercent;
        if (to.Sign == "") to.Sign = from.Sign;
        if (to.Per == "") to.Per = from.Per;
        to.WagesAfter = from.WagesAfter;
    }

    // What the big reading knows of a player besides: the data's figures, and the stars where the offer's own asks gave none
    internal static void Join(Prospect p, IEnumerable<Prospect> known)
    {
        foreach (var o in known)
        {
            if (ReferenceEquals(o, p) || !RecruitRule.Same(o, p)) continue;
            if (o.HasData || !p.HasData) { p.Score = o.Score; p.Peers = o.Peers; p.Pct = o.Pct; p.W = o.W; p.League = o.League; p.Group = o.Group; p.Mins = o.Mins; p.NoData = o.NoData; }
            if (!p.Now.Known) p.Now = o.Now;
            if (!p.Could.Known) p.Could = o.Could;
            if (p.Mask == 0) { p.Mask = o.Mask; p.Words = o.Words; }
            if (p.Grade == "") { p.Grade = o.Grade; p.Days = o.Days; }
            return;
        }
    }
}

// What was answered, and where each offer stands while the page is open. FM takes an answer at once: an accepted offer goes on to the contract, a
// rejected or withdrawn one leaves its lists (log and pictures of 0.48.1, 28 Dec 2026, no Continue between). But the asks that are open for the offer
// never hear of it; only one made afterwards does. So on 0.47.2 four offers still said "Made you an offer" after three of them were accepted (04:20
// "Accepting offers here is clunky"), and on 0.48.1 an answered one said so again 1.5 s later, as if the answer had been lost.
//  * An answer counts from the press on, whatever a reading begun before it says. The offers are read again until FM shows what came of it (Look).
//  * It goes when a reading has the offer further on, or on a new day.
//  * That the same answer can still be given proves little while the page is open. FM works a value out once for as long as anybody asks for it, and its
//    own page under ours asks too: a new reading can be the old one again. FM's own thing for the offer (Ref) is another then in a new one, but that alone
//    doesn't date it. So FM is only taken to have missed an answer by a reading of another Ref once the page was left and opened again a good while after the
//    press (each of those was right in the log), or where the press never came into FM's line at all.
//  * With the page open nothing changes places: not for an answer, nor when a rejected offer goes from FM's lists.
internal sealed class Replies
{
    internal static readonly float[] Looks = { 0.15f, 1.3f, 3.8f, 9.8f };   // seconds after an answer the offers are read again; no more once FM shows it
    internal const float Rest = 0.2f;                                    // the old reading is let go this long before the new one is begun: that takes some frames
    internal const float Sure = 3.5f;                                    // FM has had its time to take one
    private sealed class One { public Reply What; public int Code, Looked; public float At; public bool Shown, Sent; public string Ref = "", Told = ""; public object Tag; }      // Tag: held, so that nothing new gets its address, which is its Ref
    private readonly Dictionary<string, One> _given = new();
    private readonly HashSet<string> _here = new();                      // those that waited for an answer and got it while the page is open
    private readonly List<string> _places = new();
    private bool _anew = true;                                           // the page is opened, or it is another day: no offer has a place yet
    private float _dayAt = -100f, _leftAt = -100f;
    internal readonly List<(string Id, string How)> Came = new();        // what came of the answers, for the log: whoever writes it empties this

    // sent: it is known to have come into FM's line
    internal void Press(Dealing d, Reply what, float now, bool sent = true)
    {
        _given[d.Id] = new One { What = what, Code = d.Code, At = now, Ref = d.Ref, Tag = d.Tag, Sent = sent };
        if (what != Reply.Ended) _here.Add(d.Id);
    }
    internal void Undo(string id) { _given.Remove(id); _here.Remove(id); }      // it wasn't given after all
    internal void Leave(float now) { _leftAt = now; _anew = true; }
    internal void Day(float now) { _dayAt = now; _anew = true; }
    internal void Clear() { _given.Clear(); _here.Clear(); Came.Clear(); _anew = true; }

    // Each frame that no reading is under way: whether the offers are to be read again for an answer FM hasn't shown yet
    internal bool Look(float now)
    {
        bool due = false;
        foreach (var o in _given.Values) for (; !o.Shown && o.Looked < Looks.Length && now - o.At >= Looks[o.Looked]; o.Looked++) due = true;
        return due;
    }

    // FM's offers as the page has them. was: the ones shown until now; from: when the reading they are of was begun; open: the page is up
    internal List<Dealing> Settle(List<Dealing> l, List<Dealing> was, float from, bool open)
    {
        var all = new List<Dealing>(l);
        if (_anew) _here.Clear();
        foreach (var d in all) { d.Reply = Of(d, from); d.Left = false; d.Place = 0; d.Kept = _here.Contains(d.Id); }
        foreach (var (id, o) in _given)
            if (from > o.At && !o.Shown && !l.Exists(d => d.Id == id)) { o.Shown = true; Came.Add((id, $"{o.What}: gone from FM's lists, read {from - o.At:0.0} s after it")); }
        if (!open) { _anew = true; return all; }
        if (_anew) _places.Clear();
        else foreach (var d in was ?? new()) if (d.Reply is Reply.Rejected or Reply.Ended && !all.Exists(x => x.Id == d.Id)) { d.Left = true; d.Place = 0; all.Add(d); }
        _anew = false;
        foreach (var d in RecruitRule.Ordered(all)) if (!_places.Contains(d.Id)) _places.Add(d.Id);
        foreach (var d in all) d.Place = _places.IndexOf(d.Id) + 1;
        return all;
    }

    private Reply Of(Dealing d, float from)
    {
        if (!_given.TryGetValue(d.Id, out var o)) return Reply.None;
        bool after = from > o.At, late = from - o.At >= Sure, moved = d.Code > 0 && o.Code > 0 && d.Code != o.Code, another = d.Ref != "" && d.Ref != o.Ref;
        bool? again = o.What switch { Reply.Accepted => d.CanAccept, Reply.Stalled => d.CanStall, _ => d.CanEnd };
        // (whether FM lets one ask for time twice isn't known: that says nothing)
        bool never = late && another && again == true && o.What != Reply.Stalled && (!o.Sent || _leftAt - o.At >= Sure && from >= _leftAt);
        if (moved || never || from >= _dayAt && o.At < _dayAt)
        {
            _given.Remove(d.Id);
            if (moved || never) Came.Add((d.Id, $"{o.What}: {(moved ? $"FM has it at state {d.Code} now" : "FM never got it, it can still be given")}, read {from - o.At:0.0} s after it"));
            return Reply.None;
        }
        if (after && again == false && o.What == Reply.Stalled) o.Shown = true;      // it only waits longer: nothing else is to come of it
        string says = !late ? "" : another ? "FM shows nothing of it yet" : "the same old reading";
        if (says != "" && says != o.Told) { o.Told = says; Came.Add((d.Id, $"{o.What}: {says}, read {from - o.At:0.0} s after it")); }
        return o.What;
    }
}

// When FM's answers to an offer (Accept, Negotiate, Stall, Reject) can't be pressed though they are there. A second press of a double click
// must not send a second answer, nor land on the offer that has moved up into the place of the one just answered. For the rest of the time
// it is FM that says what can be pressed. The other offers' buttons wait for nothing but a change of places (until 0.47.2 none could be
// pressed for 0.7 s after an answer: four offers answered one after the other lost presses).
// An answer that ends an offer (Reject, Withdraw, Call Off) is asked for twice: the first press turns the button into "Confirm", and only a
// press on that goes to FM. Accept was too until 0.47.2 (28 Dec 2026: "If I press the button, it should be accepted").
// Ours is the only question here: FM takes each of these answers at once and without a window of its own. A rejected or withdrawn offer is gone then, and an
// accepted one goes on to the contract, where FM's own Call Off was grey (0.48.1). (Withdrawing an offer to one of the staff is another thing: there FM asks, FmQuestion)
internal sealed class AnswerLock
{
    internal const float AfterPress = 0.7f, AfterMove = 0.5f;            // seconds; Windows takes two presses within 0.5 for a double click
    internal const float Twice = 0.35f, Waits = 4f;                      // a double click must not confirm itself; then it waits this long
    private float _moved = -100f, _sent = -100f, _down = -100f, _askedAt = -100f;
    private string _sentTo, _downOn, _asked;                             // the offers; the button that says "Confirm": one at a time

    // who: the button, by a name it has again when it is made again
    internal void Ask(string who, float now) { if (Asked(who, now)) return; _asked = who; _askedAt = now; }
    internal bool Asked(string who, float now) => who != null && _asked == who && now - _askedAt < Waits;
    internal bool Confirms(string who, float now) => Asked(who, now) && now - _askedAt >= Twice;
    internal void Forget(string who) { if (_asked == who) _asked = null; }
    // The mouse goes down on an answer. False: it is the second press of a double click, or the offers have just changed places. (An answer
    // isn't shut before it is let go: that would undo the press)
    internal bool Down(string offer, string cell, float now)
    {
        string on = offer + " " + cell;
        if (Settling(now) || on == _downOn && now - _down < AfterPress) return false;
        _downOn = on; _down = now;
        return true;
    }
    internal void Pressed(string offer, float now) { _asked = null; _sentTo = offer; _sent = now; }
    internal void Moved(float now) { _asked = null; _moved = now; }      // the offers have changed places on the page
    // What was under the mouse a moment ago is another offer now: no answer is taken, and the buttons say so
    internal bool Settling(float now) => now - _moved < AfterMove;
    internal bool Shut(string offer, float now, bool unsure) => unsure || Settling(now) || offer == _sentTo && now - _sent < AfterPress;
}

// A press on an answer at a moment when it can't go to FM: the offers are being read again (a quarter of a second, 2 after a Continue: until
// then it isn't certain that each button still has its offer), or FM's own button isn't there yet. The button says at once that it was
// pressed. It goes to FM as soon as it can: to the same offer, by FM's number for it, if that still says all that it said, and once. Else it is
// let go and the button is as it was. (In the first form of this, 28 Dec 2026, such a press was lost while the button looked able.)
internal sealed class HeldPress
{
    internal const float Most = 5f;                                      // seconds: then it is let go
    private sealed record One(string Cell, string Says, float At);
    private readonly Dictionary<string, One> _for = new();               // by the offer: its last word counts
    private string _down;                                                // the button the mouse is down on

    internal bool Any => _for.Count > 0;
    internal List<string> Offers => new(_for.Keys);
    internal void Down(string offer, string cell) => _down = offer + " " + cell;
    internal void Off() => _down = null;                                 // the mouse has left it: as with FM's, that is no press
    // Let go on the same button: it counts. says: what the offer said then
    internal bool Up(string offer, string cell, string says, float now)
    {
        bool on = _down == offer + " " + cell;
        _down = null;
        if (on) _for[offer] = new One(cell, says, now);
        return on;
    }
    internal bool Is(string offer, string cell, float now) => _for.TryGetValue(offer, out var o) && o.Cell == cell && now - o.At < Most;
    internal string Cell(string offer) => _for.TryGetValue(offer, out var o) ? o.Cell : "";
    // Once a frame. says: what the offer says now, null: there is none; can: whether FM allows the answer; sure: the offers aren't being read.
    // Why it is let go, else ""
    internal string Check(string offer, string says, bool? can, bool sure, float now)
    {
        if (!_for.TryGetValue(offer, out var o)) return "";
        string why = now - o.At >= Most ? "too long" : !sure ? "" : says == null ? "gone" : says != o.Says ? "changed" : can == false ? "FM doesn't allow it" : "";
        if (why != "") _for.Remove(offer);
        return why;
    }
    // It goes to FM now: how many milliseconds it was held. -1: there is none
    internal int Go(string offer, string cell, float now)
    {
        if (!Is(offer, cell, now)) return -1;
        int ms = (int)Math.Round((now - _for[offer].At) * 1000);
        _for.Remove(offer);
        return ms;
    }
    internal void Forget(string offer, string cell) { if (Cell(offer) == cell) _for.Remove(offer); }
    internal void Clear() { _for.Clear(); _down = null; }
}

// FM asks a question of its own before it does what a button says ("Withdraw offer?", Yes and No; 0.48.1: ours asked as well, and said "Withdrawn" while FM's
// question stood there, and after No). The button is pressed, FM's window comes up, and once it is gone only a Yes that was heard is a Yes: No, Esc and
// any other way out leave all as it was. FM can be told not to ask again: then no window comes, and only what FM says of the offer counts.
internal sealed class FmQuestion
{
    internal const float Comes = 3f, Late = 1f;                          // seconds for FM's window to come up; and for it to be seen once it was announced
    internal enum End { None, Yes, No }
    private float _at, _openAt;
    private bool _open, _seen, _yes;
    internal string Offer { get; private set; }                          // what was pressed for; null: nothing is waited for

    internal void Press(string offer, float now) { Offer = offer; _at = now; _open = _seen = _yes = false; }
    // A window with a question is announced. True: it is the one that belongs to the press
    internal bool Opened(float now)
    {
        if (Offer == null || _open || now - _at >= Comes) return false;
        _open = true; _openAt = now;
        return true;
    }
    internal void Yes() { if (_open) _yes = true; }
    // Each frame. up: the window stands there. What it came to, once
    internal End Look(bool up, float now)
    {
        if (Offer == null) return End.None;
        if (!_open) { if (now - _at >= Comes) Offer = null; return End.None; }
        if (up) { _seen = true; return End.None; }
        if (!_seen && now - _openAt < Late) return End.None;
        return _yes ? End.Yes : End.No;
    }
    internal void Clear() => Offer = null;
}

// What a page knows of the offers its answers are for (FmButton): the presses, and what was read. Each page has its own: one that is away lets go of what it held
internal abstract class AnswerDesk
{
    internal readonly AnswerLock Lock = new(); internal readonly HeldPress Held = new();
    internal abstract bool Unsure { get; }                          // they are being read again: a press waits
    internal abstract string Says(FmAct act);                       // all that the offer says; null: there is none
    internal abstract bool Current(FmAct act);                      // the button is for the offer as it was read last
    internal abstract void Heard(FmAct act);                        // a press is held
    internal abstract bool Pressed(float now, FmAct act, bool can, bool going, int held);      // it went to FM. True: the page says so from now on
}

// When the reading behind Targets and Scouting is made again. Until 0.13 it was made again once a page was opened and the one there was
// old: The owner 23 Dec 04:45 "targets is slow to load" was 42 players from before more leagues were ticked, and 69 in their place 3.4 s
// later. Now it is made again when what it comes from has changed, before a page is opened.
internal sealed class RecruitWhen
{
    internal const float Quiet = 1.5f, Most = 12f, Between = 5f, Old = 120f;
    private int _store = int.MinValue, _read = int.MinValue;       // the data list's version: seen last, and in the reading
    private float _movedAt = -1f, _firstAt = -1f;                  // it changed last, and first since the reading

    // Each frame. store, busy: the data list's version, and whether it is still being read
    internal void See(float now, int store, bool busy)
    {
        if (_read == int.MinValue) _read = store;
        if (store != _store) { _store = store; _movedAt = now; }
        if (busy && _store != _read) _movedAt = now;
        if (_store == _read) _firstAt = -1f; else if (_firstAt < 0) _firstAt = now;
    }

    // What is on the pages is from before the data list changed
    internal bool Behind => _store != _read;

    // The data list has changed and is at rest, or has been changing for long enough
    internal bool Due(float now, float readAt) => Behind && now - readAt >= Between && (now - _movedAt >= Quiet || now - _firstAt >= Most);

    // After a Continue all is read again: with a page open at once, else once the data list, which is read again too, is at rest
    internal bool AfterDay(float now, float dayAt, bool open, bool busy) => open || now - dayAt >= Most || now - dayAt >= Quiet && !busy && now - _movedAt >= Quiet;

    // A page comes into view
    internal static bool Aged(float now, float readAt) => now - readAt > Old;

    internal void Read() { _read = _store; _firstAt = -1f; }
    internal void Clear() { _store = _read = int.MinValue; _movedAt = _firstAt = -1f; }
}
