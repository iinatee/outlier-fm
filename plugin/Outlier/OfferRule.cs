using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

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
                d.Terms.Add((what, much == "" ? "Yes" : much));
            }
    }

    // With one offer alive, what FM says the wages come to is what this one does to them (the owner's picture: £127K left, £111K after,
    // for a player paid £8K where he is now: FM counts what he is likely to ask for)
    private static void Wages(List<Dealing> l, Purse p)
    {
        var alive = l.Where(d => !RecruitRule.Where(d).Over).ToList();
        if (alive.Count != 1 || double.IsNaN(p.Wages) || double.IsNaN(p.WagesAfter)) return;
        double by = alive[0].In ? p.Wages - p.WagesAfter : p.WagesAfter - p.Wages;
        if (by > 0) alive[0].Wage = by;
    }

    // All that is drawn of them, as one text: read again and the same, nothing is drawn again
    internal static string Says(IEnumerable<Dealing> l, Purse p)
    {
        var s = new StringBuilder();
        void A(object x) => s.Append(x).Append('|');
        foreach (var d in l)
        {
            A(d.Id); A(d.Ref); A(d.In); A(d.Answer); A(d.Code); A(d.Fee); A(d.FeeMore); A(d.Kind); A(d.Status); A(d.Length); A(d.Loan); A(d.Sum); A(d.Wage); A(d.Club.Name);
            A(d.CanAccept); A(d.CanStall); A(d.CanEnd); A(d.CanTalk);
            foreach (var q in d.Terms) { A(q.What); A(q.Much); }
            var w = d.P;
            A(w.P.Name); A(w.Mask); A(w.Words); A(w.Age); A(w.WageText); A(w.ValueText); A(w.End); A(w.Suitors); A(w.Club.Name); A(w.Grade); A(w.Days); A(w.Now.Value); A(w.Could.Value); A(w.Injured); A(w.Listed); A(w.Scouted);
            foreach (var c in w.Clubs) A(c.Name);
            s.Append('\n');
        }
        A(p.Transfer); A(p.Wages); A(p.After); A(p.WagesAfter); A(p.Sign); A(p.Per); A(p.KeepsPercent);
        return s.ToString();
    }

    // The money, from one reading to the pages'
    internal static void Money(Purse from, Purse to)
    {
        if (!double.IsNaN(from.Transfer)) to.Transfer = from.Transfer;
        if (!double.IsNaN(from.Wages)) to.Wages = from.Wages;
        if (!double.IsNaN(from.KeepsPercent)) to.KeepsPercent = from.KeepsPercent;
        if (to.Sign == "") to.Sign = from.Sign;
        if (to.Per == "") to.Per = from.Per;
        to.After = from.After; to.WagesAfter = from.WagesAfter;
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

// When FM's answers to an offer (Accept, Negotiate, Stall, Reject) can't be pressed though they are there. A second press of a double click
// must not send a second answer, nor land on the offer that has moved up into the place of the one just answered. For the rest of the time
// it is FM that says what can be pressed.
// An answer that can't be taken back (Accept, Reject, Withdraw, Call Off) is asked for twice: the first press turns the button into
// "Confirm", and only a press on that goes to FM. Whether FM asks for itself can't be read from its code (23 Dec 2026).
internal sealed class AnswerLock
{
    internal const float AfterPress = 0.7f, AfterMove = 0.5f;            // seconds; Windows takes two presses within 0.5 for a double click
    internal const float Twice = 0.6f, Waits = 4f;                       // a double click must not confirm itself; then it waits this long
    private float _until = -1f, _down = -100f, _askedAt = -100f;
    private object _asked;                                               // the button that says "Confirm": one at a time

    internal void Ask(object who, float now) { if (Asked(who, now)) return; _asked = who; _askedAt = now; }
    internal bool Asked(object who, float now) => who != null && ReferenceEquals(_asked, who) && now - _askedAt < Waits;
    internal bool Confirms(object who, float now) => Asked(who, now) && now - _askedAt >= Twice;
    internal void Forget(object who) { if (ReferenceEquals(_asked, who)) _asked = null; }
    // The mouse goes down on an answer. False: not to be passed on. (An answer isn't shut before it is let go: that would undo the press)
    internal bool Down(float now, bool unsure)
    {
        if (Shut(now, unsure) || now - _down < AfterPress) return false;
        _down = now;
        return true;
    }
    internal void Pressed(float now) { _asked = null; _until = Math.Max(_until, now + AfterPress); }
    internal void Moved(float now) { _asked = null; _until = Math.Max(_until, now + AfterMove); }        // the offers have changed places on the page
    internal bool Shut(float now, bool unsure) => unsure || now < _until;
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
