using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.RecruitRule;
using static Outlier.Sheet;

namespace Outlier;

// Transfers > Deals: every deal under way, in and out, with how far it is and who has to move; the clubs that look for players like
// ours, ours that others follow; and what all of it does to both budgets and to the squad. Boxes only.
internal static class DealsPlan
{
    private const float RightW = 440, Title = 48, Labels = 24, RowH = 54;

    internal static Bx Build(Recruiting f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        Money(page, f, w, "FM\u2019s Transfer Activity");
        float y = Top + StripH + Space, body = h - y - Top, lw = w - Left * 2 - RightW - Space;
        var into = Sorted(f, true); var outs = Sorted(f, false);
        // each list as high as its deals; the two below keep a third of the page
        float free = body - Math.Max(250, body * 0.34f) - Space * 2, a = High(into.Count), b = High(outs.Count);
        if (a + b > free) { a = Math.Clamp(a, Math.Min(a, free / 2), Math.Max(free / 2, free - b)); b = free - a; }
        List(page, f, "in", "Players In", into, true, Left, y, lw, a);
        List(page, f, "out", "Players Out", outs, false, Left, y + a + Space, lw, b);
        float ly = y + a + b + Space * 2, lh = body - a - b - Space * 2, half = (float)Math.Floor((lw - Space) / 2);
        Looking(page, f, Left, ly, half, lh);
        Followed(page, f, Left + half + Space, ly, lw - half - Space, lh);
        Effect_(page, f, Left + lw + Space, y, RightW, body);
        return page;
    }

    private static float High(int n) => Title + (n > 0 ? Labels + n * RowH + 10 : 48);
    private static List<Dealing> Sorted(Recruiting f, bool into) => f.Deals.Where(d => d.In == into).OrderByDescending(d => d.Answer).ThenByDescending(d => Stage(d.Status, d.Talks != "")).ToList();

    private static readonly (string Name, sbyte Align)[] Heads = { ("Player", -1), ("", -1), ("Club", -1), ("Fee", 1), ("Value", 1), ("Wage", 1), ("Stage", -1), ("What\u2019s next", -1), ("", 1) };

    private static void List(Bx page, Recruiting f, string key, string title, List<Dealing> l, bool into, float x, float y, float w, float h)
    {
        var t = Panel(page, key, x, y, w, h, title, null, f.DealsIn ? l.Count : -1);
        const float px = 12; float iw = w - 2 - px * 2, top = Title + Labels;
        if (l.Count == 0) { T(t, Pad, Title + 6, iw, !f.DealsIn ? Wait(f, "Reading your deals\u2026") : into ? "No offer is out. Make one from Targets, and it shows here." : "No offer for one of your players.", 13.5f, !f.DealsIn ? Mute : Soft); return; }
        var c = Columns(iw - 16, 12, 262, 58, -1, 122, 142, 66, 128, -1.25f, 92);
        for (int i = 0; i < c.Length; i++) Label(t, px + 8 + c[i].X, Title - 1, c[i].W, i == 2 ? into ? "From" : "To" : Heads[i].Name, Heads[i].Align);
        t.Add(new Bx { X = px, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });
        float room = h - 2 - top - 6, at = top, ax = px; var to = t;
        if (l.Count * RowH > room) { to = t.Add(new Bx { X = px, Y = top, W = iw + 8, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var d in l)
        {
            var r = to.Add(new Bx { X = ax, Y = at, W = iw, H = RowH, Fill = d.Answer ? Amber : null, FillA = 0.08f });
            const float m = (RowH - 1) / 2; var p = d.P;
            Who(r, 8 + c[0].X, m, c[0].W, p.P, 30, 14, true, facts: Facts(p, f.Purse.Sign));
            Pos(r, 8 + c[1].X, m, Posn.Of(p.Mask));
            ClubAt(r, 8 + c[2].X, m, c[2].W, d.Club);
            bool two = d.FeeMore != "";
            T(r, 8 + c[3].X, two ? m - 19 : m - 10, c[3].W, Or(d.Fee), 14, White, true, 1);
            if (two) T(r, 8 + c[3].X, m + 1, c[3].W, d.FeeMore, 12.5f, Soft, false, 1);
            T(r, 8 + c[4].X, m - 9.5f, c[4].W, Or(p.ValueText), 13, Soft, false, 1);
            T(r, 8 + c[5].X, m - 9.5f, c[5].W, double.IsNaN(p.Wage) ? "-" : OfferFigures.Short(p.Wage, f.Purse.Sign), 13, Txt, false, 1);
            int on = Stage(d.Status, d.Talks != "");
            for (int i = 0; i < 4; i++) r.Add(new Bx { X = 8 + c[6].X + i * 30, Y = m - 10, W = 27, H = 5, Fill = i < on ? Accented : i == on ? d.Answer ? Amber : White : 0x3A4757, Round = 2.5f });
            T(r, 8 + c[6].X, m, c[6].W, Stages[on], 13, Soft);
            T(r, 8 + c[7].X, m - 9.5f, c[7].W, d.Answer ? "Needs your answer" : Upper(Or(d.Status)), 13.5f, d.Answer ? Amber : Txt, d.Answer);
            // FM's own page of the offer, or of the talks with the player
            if (p.Tag != null) Fm(r, 8 + c[8].X, m - 16, c[8].W, Do.Deals, p.Tag, d.Answer ? "Answer" : "Open", d.Answer, 32);
            if (d.Kind != "") { r.TipTitle = p.P.Name; r.Tip = new() { ("Kind", d.Kind), ("FM says", Or(d.Status)) }; }
            r.Add(new Bx { Y = RowH - 1, W = iw, H = 1, Fill = Thin });
            at += RowH;
        }
    }

    // ---- who looks for players like ours ----------------------------------------------------------------------------------------------------

    private static void Looking(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "looking", x, y, w, h, "Clubs Looking for Players Like Yours", null, f.WantedIn && f.WantedAll >= 0 ? f.WantedAll : -1);
        const float px = 14, top = 74, rh = 30; float iw = w - 2 - px * 2;
        if (f.Wanted.Count == 0) { T(t, px, 56, iw, f.WantedIn ? "None at the moment" : Wait(f, "Asking TransferRoom\u2026"), 13.5f, f.WantedIn ? Soft : Mute); return; }
        var c = Columns(iw, 10, -1, 60, 130, 128);
        Label(t, px + c[0].X, 50, c[0].W, "Club"); Label(t, px + c[1].X, 50, c[1].W, "Wants"); Label(t, px + c[2].X, 50, c[2].W, "To be a"); Label(t, px + c[3].X, 50, c[3].W, "Yours that fit", 1);
        t.Add(new Bx { X = px, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });
        Rows_(t, f.Wanted, px, top, iw, h - 2 - top - 8, rh, (r, q) =>
        {
            ClubAt(r, c[0].X, 14.5f, c[0].W, q.Club, Txt);
            if (Posn.Of(q.Mask) is { } s) Pos(r, c[1].X, 14.5f, s); else T(r, c[1].X, 5, c[1].W, q.Words, 13, Soft);
            T(r, c[2].X, 5, c[2].W, q.As, 13, Soft);
            T(r, c[3].X, 5, c[3].W, q.Fits != "" ? q.Fits : q.Count < 0 ? "" : q.Count == 0 ? "None" : q.Count == 1 ? "1 player" : $"{q.Count} players", 13, Txt, false, 1);
        });
    }

    private static void Rows_<Q>(Bx t, List<Q> l, float px, float top, float iw, float room, float rh, Action<Bx, Q> row)
    {
        var to = t; float at = top, ax = px;
        if (l.Count * rh > room) { to = t.Add(new Bx { X = px, Y = top, W = iw + 10, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var q in l) { var r = to.Add(new Bx { X = ax, Y = at, W = iw, H = rh }); row(r, q); r.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin }); at += rh; }
    }

    private static void Followed(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var l = f.Own.Where(p => p.Suitors > 0).OrderByDescending(p => p.Suitors).ThenByDescending(p => double.IsNaN(p.Value) ? 0 : p.Value).ToList();
        bool known = f.Own.Any(p => p.Suitors >= 0);
        var t = Panel(page, "followed", x, y, w, h, "Your Players Other Clubs Want", null, known ? l.Count : -1);
        const float px = 14, top = 74, rh = 30; float iw = w - 2 - px * 2;
        if (l.Count == 0) { T(t, px, 56, iw, known ? "No club is after one of your players" : Wait(f, "Reading your squad\u2026"), 13.5f, known ? Soft : Mute); return; }
        var c = Columns(iw, 10, -1, 60, 148, 66, 74);
        string[] heads = { "Player", "", "Value", "Ends", "Clubs" };
        for (int i = 0; i < 5; i++) Label(t, px + c[i].X, 50, c[i].W, heads[i], (sbyte)(i < 2 ? -1 : 1));
        t.Add(new Bx { X = px, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });
        Rows_(t, l, px, top, iw, h - 2 - top - 8, rh, (r, p) =>
        {
            Who(r, c[0].X, 14.5f, c[0].W, p.P, 22, 13.5f, true, facts: Facts(p, f.Purse.Sign));
            Pos(r, c[1].X, 14.5f, Posn.Of(p.Mask));
            T(r, c[2].X, 5, c[2].W, Or(p.ValueText), 13, Txt, false, 1);
            T(r, c[3].X, 5, c[3].W, p.End.Year > 0 ? p.End.Year.ToString(Inv) : "-", 13, Soft, false, 1);
            T(r, c[4].X, 5, c[4].W, p.Suitors.ToString(Inv), 13.5f, White, true, 1);
        });
    }

    // ---- what it all comes to ------------------------------------------------------------------------------------------------------------------

    private static void Effect_(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var p = f.Purse; int n = f.Deals.Count;
        var t = Panel(page, "effect", x, y, w, h, Title_(AllThrough(n)));
        float iw = w - 2 - Pad * 2, at = 50;
        string M(double v) => RecruitRule.Money(v, p.Sign);
        void Part(string head, double now, double into, double outs, double after, string per, string inSays, string outSays)
        {
            if (double.IsNaN(now)) return;
            bool any = n > 0 && !double.IsNaN(after);
            float ph = any ? 132 : 62;
            var b = t.Add(new Bx { X = Pad, Y = at, W = iw, H = ph, Fill = 0x1F2935, Edge = 0x313E4D, Round = 6 });
            float bw = iw - 2 - 28;
            Head3(b, 14, 9, bw * 0.6f, head);
            uint ink = (any ? after : now) < 0 ? Ink(DealRule.Tone.Bad) : White;
            T(b, 14 + bw * 0.4f, 6, bw * 0.6f, (M(any ? after : now) + " " + per).Trim(), 17, ink, true, 1);
            if (any)
            {
                // from what there is now to what there will be
                double most = Math.Max(Math.Max(Math.Abs(now), Math.Abs(after)), 1);
                Meter(b, 14, 42, bw, Math.Max(now, after) / most, after >= now ? Ink(DealRule.Tone.Good) : 0x5B6B7Eu);
                double low = Math.Max(0, Math.Min(now, after)) / most;
                if (low > 0) b.Add(new Bx { X = 14, Y = 38, W = (float)Math.Max(6, low * bw), H = 8, Fill = Accented, Round = 4 });
                Pair(b, 14, 54, bw, "Now", M(now), Txt, 24);
                if (!double.IsNaN(into)) Pair(b, 14, 78, bw, inSays, into > 0 ? "\u2212" + M(into) : M(0), Txt, 24, 0.6f);
                if (!double.IsNaN(outs)) Pair(b, 14, 102, bw, outSays, outs > 0 ? "+" + M(outs) : M(0), outs > 0 ? Ink(DealRule.Tone.Good) : Txt, 24, 0.6f);
            }
            else T(b, 14, 34, bw, "No deal changes it", 13, Soft);
            at += ph + 10;
        }
        Part("Transfer budget", p.Transfer, p.InCost, p.OutGain, p.After, "", "Players in", double.IsNaN(p.KeepsPercent) || p.KeepsPercent <= 0 ? "Players out" : $"Players out, you keep {p.KeepsPercent:0}%");
        Part("Wages left", p.Wages, p.InWages, p.OutWages, p.WagesAfter, p.Per, "Players in", "Players out");
        at += 8;
        if (Effect(f) is { } e)
        {
            Head3(t, Pad, at, iw, "What it does to the squad"); at += 26;
            T(t, Pad, at, iw, $"{Upper(e.At.At.Many)}: {e.Now} now, {e.After} after", 14, White, true); at += 24;
            if (!double.IsNaN(e.AgeNow) && !double.IsNaN(e.AgeAfter))
            {
                T(t, Pad, at, iw, $"Average age {e.AgeNow:0.0} now, {e.AgeAfter:0.0} after", 13.5f, Soft); at += 24;
            }
            bool still = e.At.State >= 2 && f.Deals.Any(d => d.In) && !f.Deals.Any(d => d.In && d.P.Now.Known && e.At.Own.Any(o => o.Now.Known) && d.P.Now.Value > e.At.Own[0].Now.Value);
            if (still) { t.Add(new Bx { X = Pad, Y = at, W = iw, H = 40, Text = $"None of them is better than {e.At.Own.FirstOrDefault()?.Last ?? "yours"} today, so the position stays on your list.", Size = 13.5f, Ink = Amber, Wrap = true }); at += 44; }
            at += 12;
        }
        if (f.LeagueDeals >= 0 && at + 90 < h)
        {
            Head3(t, Pad, at, iw, "This window in your league"); at += 24;
            Pair(t, Pad, at, iw, "Transfers", N(f.LeagueDeals)); at += 30;
            if (!double.IsNaN(f.LeagueSpent)) { Pair(t, Pad, at, iw, "Spent", M(f.LeagueSpent)); at += 30; }
        }
        Button(t, Pad, h - 2 - 12 - 34, iw, "Transfer History", "go:History");
    }
    private static string Title_(string s) => string.Join(" ", s.Split(' ').Select(q => q is "to" or "of" ? q : Upper(q)));
}
