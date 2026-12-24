using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.DealRule;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Recruitment > Targets (Nathan 22 Dec 2026 22:44 "Build it as drawn"): the positions that need someone, most urgent first; everyone
// found for the chosen one, whoever found them, under your own players there; and what one of them would be to you. Boxes only.
internal static class TargetsPlan
{
    private const float LeftW = 366, RightW = 478, HeadLine = 52, Labels = 26, OwnH = 31, RowH = 35, PlotH = 266;
    private const int MostOwn = 5;

    // The choice as it can be shown: a position the tactic has, a source with someone in it, a player who is there
    internal static (Need At, Prospect Who, List<Prospect> List) Chosen(Recruiting f, RecruitView v)
    {
        if (f.Needs.Count == 0) return (null, null, new());
        var n = f.Of(v.Pos) ?? f.Needs[0];
        v.Pos = n.At.Key;
        if (v.From != By.None && !n.Targets.Any(t => (t.By & v.From) != 0)) v.From = By.None;
        var list = v.From == By.None ? n.Targets : n.Targets.Where(t => (t.By & v.From) != 0).ToList();
        var p = list.Find(t => t.Id == v.Sel) ?? list.FirstOrDefault();
        v.Sel = p?.Id ?? "";
        return (n, p, list);
    }

    internal static Bx Build(Recruiting f, RecruitView v, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        Money(page, f, w, "FM\u2019s Overview");
        var (n, p, list) = Chosen(f, v);
        page.Pick = $"pos:{n?.At.Key}\nsel:{p?.Id}";
        float y = Top + StripH + Space, body = h - y - Top, mid = w - Left * 2 - LeftW - RightW - Space * 2, x = Left + LeftW + Space;
        Needs(page, f, Left, y, LeftW, body);
        if (n == null)
        {
            var t = Panel(page, "list", x, y, mid + Space + RightW, body, null);
            Nothing(t, f.OwnIn ? "No players to go by yet" : Wait(f, "Reading your squad\u2026"), f.OwnIn ? "The positions come from your tactic and your players. They show here once FM has them." : "It takes a moment after a save has loaded.");
            return page;
        }
        // the plot takes what a short list leaves
        bool plot = Scale_(n, v.ByStars) != null;
        float ph = Math.Clamp(body - Space - Needed(f, n, list), PlotH, 420);
        List(page, f, v, n, list, x, y, mid, body - (plot ? ph + Space : 0));
        if (plot) Plot(page, f, v, n, p, x, y + body - ph, mid, ph);
        Judge(page, f, v, n, p, x + mid + Space, y, RightW, body);
        return page;
    }

    private static void Nothing(Bx t, string title, string why)
    {
        T(t, 20, t.H / 2 - 32, t.W - 42, title, 16, White, true, 0);
        t.Add(new Bx { X = 60, Y = t.H / 2, W = t.W - 122, H = 44, Text = why, Size = 13.5f, Ink = Soft, Wrap = true, Align = 0 });
    }

    // ---- where we need players --------------------------------------------------------------------------------------------------------

    private static void Needs(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "needs", x, y, w, h, "Where You Need Players");
        T(t, Pad, 36, w - Pad * 2, f.Formation != "" ? $"Your {f.Formation}, most urgent first" : "By your own players, most urgent first", 13, Soft);
        if (f.Needs.Count == 0) { T(t, Pad, 72, w - Pad * 2, f.OwnIn ? "No players yet" : Wait(f, "Reading your squad\u2026"), 13, Mute); return; }
        const float top = 66;
        float room = h - 2 - top - 6, rh = Math.Clamp((float)Math.Floor(room / f.Needs.Count), 58, 96), at = top;
        var into = t;
        if (rh * f.Needs.Count > room) { into = t.Add(new Bx { X = 0, Y = top, W = w - 2, H = room, Scrolls = true }); at = 0; }
        foreach (var n in f.Needs)
        {
            float rw = w - 2 - 12;
            var r = into.Add(new Bx { X = 6, Y = at, W = rw, H = rh - 4, Round = 5, Do = "pos:" + n.At.Key, Pick = "pos:" + n.At.Key, Lit = true });
            float a = rh * 0.22f, b = rh * 0.5f, c = rh * 0.76f;
            Pos(r, 8, a, n.At);
            Stars(r, rw - 8 - 72, a, DealRule.Stars.Halves(n.Stars * 2, n.Stars * 2), default, "", 72);
            T(r, 74, a - 10.5f, rw - 74 - 88, n.At.Title, 15, White, true);
            T(r, 8, b - 9.5f, rw - 16, Brief(n.Why, rw - 16, 13), 13, n.State >= 2 ? 0xF0C674u : Soft);
            int own = RecruitRule.Here(n).Count, dots = Math.Min(own, 8);
            for (int i = 0; i < dots; i++) r.Add(new Bx { X = 8 + i * 11, Y = c - 4, W = 8, H = 8, Fill = 0x6E88A6, Round = 4 });
            T(r, 8 + dots * 11 + (dots > 0 ? 4 : 0), c - 9.5f, 90, own == 1 ? "1 player" : own == 0 ? "No players" : $"{own} players", 13, Soft);
            string g = n.Targets.Count == 0 ? f.FoundIn ? "No targets" : "" : n.Targets.Count == 1 ? "1 target" : $"{n.Targets.Count} targets";
            T(r, rw - 8 - 110, c - 9.5f, 110, g, 13, n.Targets.Count == 0 ? Amber : Txt, true, 1);
            if (n.Title != "" || n.Body != "") { r.TipTitle = n.At.Title; r.Tip = new() { (n.Title, ""), (n.Body, "") }; r.Tip.RemoveAll(q => q.Item1 == ""); }
            if (!ReferenceEquals(n, f.Needs[^1])) into.Add(new Bx { X = 14, Y = at + rh - 3, W = rw - 16, H = 1, Fill = Thin });
            at += rh;
        }
    }

    // ---- everyone found for the position -----------------------------------------------------------------------------------------------

    // Player, Found by, Age, Club, Ability, Score, Scouts, Among yours, Value, Wage, Ends
    private static (float X, float W)[] Cols(float w) => Columns(w - 8, 8, 222, 92, 30, -1, 88, 40, 46, 142, 108, 56, 41);
    private static readonly (string Name, sbyte Align)[] Heads = { ("Player", -1), ("Found by", -1), ("Age", 1), ("Club", -1), ("Ability", -1), ("Score", 1), ("Scouts", 0), ("Among your players", -1), ("Value", 1), ("Wage", 1), ("Ends", 1) };

    // how high the list would be with everyone in it
    private static float Needed(Recruiting f, Need n, List<Prospect> list)
    {
        int here = RecruitRule.Here(n).Count, own = Math.Min(here, MostOwn);
        return HeadLine + Labels + Math.Max(1, own) * OwnH + (own > 0 && n.Own.Count > own ? 20 : 0) + 12 + list.Count * RowH + (n.Targets.Count < 4 && f.FoundIn ? 78 : 0);
    }

    private static void List(Bx page, Recruiting f, RecruitView v, Need n, List<Prospect> list, float x, float y, float w, float h)
    {
        var t = Panel(page, "list", x, y, w, h, null);
        float at = Pad + Head2(t, Pad, 13, n.At.Title) + 14;
        at = Choice(t, at, 11, $"All  {n.Targets.Count}", v.From == By.None, "from:0", n.Targets.Count > 0);
        foreach (var (by, name, _) in RecruitRule.Sources)
        {
            int k = n.Targets.Count(p => (p.By & by) != 0);
            at = Choice(t, at, 11, $"{name}  {k}", v.From == by, "from:" + (int)by, k > 0);
        }
        Button(t, w - 2 - 12 - 244, 9, 244, "Find More in Player Database", "go:Players", h: 32);

        const float px = 12;
        float iw = w - 2 - px * 2;
        var c = Cols(iw);
        for (int i = 0; i < c.Length; i++) Label(t, px + c[i].X, HeadLine + 3, c[i].W, Heads[i].Name, Heads[i].Align);
        float top = HeadLine + Labels;
        t.Add(new Bx { X = px, Y = top - 1, W = iw, H = 1, Fill = 0x3A4757 });

        // ours, best first, always in sight
        var here = RecruitRule.Here(n); int own = Math.Min(here.Count, h < 420 ? 3 : MostOwn), rest = here.Count - own, lent = n.Own.Count - here.Count;
        for (int i = 0; i < own; i++) Ours_(t, f, here[i], px, top + i * OwnH, c, iw);
        float under = top + own * OwnH;
        if (own == 0) { T(t, px + 8, top + 6, iw - 16, "None of your players has this as the best position", 13, Mute); under = top + OwnH; }
        else if (rest + lent > 0)
        {
            string s = rest > 0 && lent > 0 ? $"{rest} more of yours here, and {lent} on loan" : rest > 0 ? $"{rest} more of yours" : $"{lent} more of yours on loan";
            t.Add(new Bx { X = px, Y = under, W = iw, H = 20, Fill = RecruitDraw.Ours, FillA = 0.055f });
            T(t, px + 39, under + 1, iw - 60, s, 12, Mute); under += 20;
        }
        t.Add(new Bx { X = px, Y = under, W = iw, H = 2, Fill = 0x55501F }); under += 2;

        float room = h - 2 - under - 8;
        if (list.Count == 0)
        {
            if (!f.FoundIn) { T(t, px, under + room / 2 - 10, iw, Wait(f, "Reading what your scouts and the data have found\u2026"), 14, Soft, false, 0); return; }
            float my = under + Math.Max(10, room / 2 - 66);
            T(t, px, my, iw, "Nobody is on your radar for this position", 16, White, true, 0);
            t.Add(new Bx { X = px + iw / 2 - 260, Y = my + 30, W = 520, H = 40, Text = n.State >= 2 ? "It needs someone. Set a focus and the scouts\u2019 finds land here." : "It can wait. Set a focus and the scouts\u2019 finds land here.", Size = 13.5f, Ink = Soft, Wrap = true, Align = 0 });
            Fm(t, px + iw / 2 - 110, my + 74, 220, Do.Focus, f.TeamRef, "Create a Focus", true);
            return;
        }
        bool few = n.Targets.Count < 4 && f.FoundIn && room > list.Count * RowH + 70;
        var into = t; float ry = under, rx = px;
        if (list.Count * RowH > room) { into = t.Add(new Bx { X = px, Y = under, W = iw + 8, H = room, Scrolls = true }); ry = 0; rx = 0; }
        foreach (var p in list) { Row_(into, f, n, p, rx, ry, c, iw); ry += RowH; }
        if (!few) return;
        var b = t.Add(new Bx { X = px, Y = under + list.Count * RowH + 12, W = iw, H = 54, Fill = 0x1F2935, Round = 6 });
        T(b, 16, 8, iw - 270, n.Targets.Count == 1 ? "Only one target here" : $"Only {RecruitRule.Count(n.Targets.Count).ToLowerInvariant()} targets here", 14, Txt, true);
        T(b, 16, 28, iw - 270, "Set a focus for this position and the scouts\u2019 finds land in this list.", 13, Soft);
        Fm(b, iw - 14 - 200, 10, 200, Do.Focus, f.TeamRef, "Create a Focus");
    }

    private static void Ours_(Bx t, Recruiting f, Prospect p, float x, float y, (float X, float W)[] c, float w)
    {
        var r = t.Add(new Bx { X = x, Y = y, W = w, H = OwnH, Fill = RecruitDraw.Ours, FillA = 0.055f });
        const float m = OwnH / 2;
        Who(r, c[0].X + 8, m, c[0].W - 8, p.P, 24, 13.5f, true, facts: Facts(p, f.Purse.Sign));
        T(r, c[1].X, m - 9.5f, c[1].W, p.Injured ? "Injured" : p.Leaving ? "Leaving" : p.LoanIn ? "On loan" : p.Listed ? "For sale" : "Yours", 13, p.Injured || p.Leaving ? Ink(Tone.Bad) : p.Listed ? Amber : Mute);
        T(r, c[2].X, m - 9.5f, c[2].W, double.IsNaN(p.Age) ? "-" : N(p.Age), 13, Txt, false, 1);
        ClubAt(r, c[3].X, m, c[3].W, p.Club, Soft);
        Stars(r, c[4].X, m, p.Now, p.Could, "-", c[4].W);
        Score(r, c[5], m, p.Score);
        if (p.Suitors > 0) T(r, c[7].X, m - 9.5f, c[7].W, p.Suitors == 1 ? "1 club interested" : $"{p.Suitors} clubs interested", 13, Soft);
        T(r, c[8].X, m - 9.5f, c[8].W, p.ValueText, 12.5f, Mute, false, 1);
        T(r, c[9].X, m - 9.5f, c[9].W, Pay(p, f), 13, Txt, false, 1);
        T(r, c[10].X, m - 9.5f, c[10].W, p.End.Year > 0 ? p.End.Year.ToString(Inv) : "-", 13, Soft, false, 1);
    }

    private static string Pay(Prospect p, Recruiting f) => double.IsNaN(p.Wage) ? "-" : OfferFigures.Short(p.Wage, f.Purse.Sign);
    private static void Score(Bx r, (float X, float W) c, float m, int score) => T(r, c.X, m - 10, c.W, score < 0 ? "\u2013" : score.ToString(Inv), 14, score < 0 ? Mute : Scale.Band(score), true, 1);

    private static void Row_(Bx t, Recruiting f, Need n, Prospect p, float x, float y, (float X, float W)[] c, float w)
    {
        var r = t.Add(new Bx { X = x, Y = y, W = w, H = RowH, Do = "sel:" + p.Id, Pick = "sel:" + p.Id, Lit = true });
        const float m = RowH / 2;
        r.Add(new Bx { Y = RowH - 1, W = w, H = 1, Fill = Thin });
        Who(r, c[0].X + 8, m, c[0].W - 8, p.P, 24, 13.5f, true, facts: Facts(p, f.Purse.Sign));
        var (by, ink) = RecruitRule.Source(p.By);
        r.Add(new Bx { X = c[1].X, Y = m - 3.5f, W = 7, H = 7, Fill = ink, Round = 3.5f });
        T(r, c[1].X + 12, m - 9.5f, c[1].W - 12, by, 13, Soft);
        T(r, c[2].X, m - 9.5f, c[2].W, double.IsNaN(p.Age) ? "-" : N(p.Age), 13, Txt, false, 1);
        ClubAt(r, c[3].X, m, c[3].W, p.Club);
        Stars(r, c[4].X, m, p.Now, p.Could, "Not scouted", c[4].W + 6);
        Score(r, c[5], m, p.Score);
        Grade(r, c[6].X + (c[6].W - 27) / 2, m, p.Grade);
        var a = RecruitRule.Among(n, p);
        if (a != null) { Strip(r, c[7].X, m, 74, a); T(r, c[7].X + 80, m - 9.5f, c[7].W - 80, Place(a), 12.5f, Txt); }
        else T(r, c[7].X, m - 9.5f, c[7].W, "Unknown", 13, Mute);
        bool can = !double.IsNaN(p.Value) && !double.IsNaN(f.Purse.Transfer) && (double.IsNaN(p.Lo) ? p.Hi : p.Lo) <= f.Purse.Transfer;
        T(r, c[8].X, m - 9.5f, c[8].W, Or(p.ValueText), 12.5f, p.ValueText == "" ? Mute : can ? Ink(Tone.Good) : Txt, false, 1);
        T(r, c[9].X, m - 9.5f, c[9].W, Pay(p, f), 13, Txt, false, 1);
        T(r, c[10].X, m - 9.5f, c[10].W, p.End.Year > 0 ? p.End.Year.ToString(Inv) : "-", 13, Soft, false, 1);
    }

    // ---- quality for the price ------------------------------------------------------------------------------------------------------------

    private static double Of(Prospect p, bool stars) => stars ? p.Now.Value : p.HasData ? p.Score : double.NaN;
    private static bool Has(Need n, bool stars) => n.Targets.Any(t => !double.IsNaN(Of(t, stars)) && t.Value > 0) && n.Own.Any(o => !double.IsNaN(Of(o, stars)));
    // by stars, by the score, or not at all
    internal static bool? Scale_(Need n, bool stars) => Has(n, stars) ? stars : Has(n, !stars) ? !stars : null;

    private static void Plot(Bx page, Recruiting f, RecruitView v, Need n, Prospect sel, float x, float y, float w, float h)
    {
        bool stars = Scale_(n, v.ByStars).Value;
        var t = Panel(page, "plot", x, y, w, h, null);
        float at = Pad + Head2(t, Pad, 8, "Quality for the Price") + 12;
        at = Choice(t, at, 7, "Data score", !stars, "by:score", Has(n, false), 26);
        at = Choice(t, at, 7, "Scouts\u2019 stars", stars, "by:stars", Has(n, true), 26) + 10;
        var on = n.Targets.Where(p => !double.IsNaN(Of(p, stars)) && p.Value > 0).ToList();
        string say = $"{on.Count} of {n.Targets.Count} {(on.Count == 1 ? "has" : "have")} one. " + (double.IsNaN(f.Purse.Transfer) || f.Purse.Transfer <= 0 ? "Higher is better." : "Higher is better. The green corner beats your best and is in budget.");
        T(t, at, 11, w - at - 16, say, 13, Soft);

        const float x0 = 56, y1 = 48;
        float x1 = w - 2 - 24, y0 = h - 2 - 30, iw = w - 2, ih = h - 2;
        double budget = f.Purse.Transfer;
        var prices = on.Select(p => p.Value).ToList(); if (budget > 0) prices.Add(budget);
        double lo = prices.Min() * 0.65, hi = prices.Max() * 1.5;
        if (hi / lo < 8) { double k = Math.Sqrt(8 / (hi / lo)); lo /= k; hi *= k; }
        float X(double p) => (float)(x0 + (x1 - x0) * Math.Log(Math.Clamp(p, lo, hi) / lo) / Math.Log(hi / lo));
        var ours = n.Own.Where(o => !o.LoanOut).Select(o => Of(o, stars)).Where(q => !double.IsNaN(q)).ToList();
        if (ours.Count == 0) ours = n.Own.Select(o => Of(o, stars)).Where(q => !double.IsNaN(q)).ToList();
        double best = ours.Max(), pad = stars ? 0.5 : 6, bottom = Math.Min(on.Min(p => Of(p, stars)), best) - pad * 1.6, top = Math.Min(stars ? 5.4 : 106, Math.Max(on.Max(p => Of(p, stars)), best) + pad);
        float Y(double q) => (float)(y0 - (y0 - y1) * (q - bottom) / (top - bottom));
        float bx = X(Math.Max(budget, lo)), by = Y(best);
        bool line = budget > 0;
        var dots = on.OrderBy(p => ReferenceEquals(p, sel) ? 1 : 0).Select(p => (P: p, X: X(p.Value), Y: Y(Of(p, stars)), Me: ReferenceEquals(p, sel))).ToList();
        t.Add(new Bx
        {
            W = iw, H = ih, Sig = $"{line}{bx}{by}" + string.Join(";", dots.Select(d => $"{d.X},{d.Y},{d.Me}")) + Scale.Band(80),
            Draw = d =>
            {
                if (line) d.Rect(x0, y1 - 8, bx - x0, Math.Max(0, by - y1 + 8), 0x43B649, 0.10f);
                d.Line(x0, y0, x1, y0, 0x3A4757, 1, 1);
                if (line) d.Line(bx, y1 - 8, bx, y0, Accented, 0.9f, 1.2f, true);
                d.Line(x0, by, x1, by, RecruitDraw.Ours, 0.6f, 1.2f);
                foreach (var q in dots)
                {
                    d.Disc(q.X, q.Y, q.Me ? 8.5f : 7, Tile, 1);
                    d.Disc(q.X, q.Y, q.Me ? 7 : 5.5f, q.Me ? Pink : Accented, 1);
                }
            },
        });
        // the scales
        for (double q = stars ? 1 : 10; q <= (stars ? 5 : 100); q += stars ? 1 : 10) if (q > bottom && q < top) T(t, 8, Y(q) - 9, x0 - 18, q.ToString("0", Inv), 12.5f, Mute, false, 1);
        float last = -99;
        for (double e = Math.Pow(10, Math.Floor(Math.Log10(lo))); e < hi * 10; e *= 10)
            foreach (int k in new[] { 1, 2, 5 })
            {
                double q = e * k; if (q < lo || q > hi) continue;
                float px = X(q); if (px - last < 58 || px < x0 + 14 || px > x1 - 10) continue;
                T(t, px - 32, y0 + 6, 64, OfferFigures.Short(q, f.Purse.Sign), 12.5f, Mute, false, 0); last = px;
            }
        // words clear of each other, of the dots and the lines
        var taken = dots.Select(d => (L: d.X - 9, T: d.Y - 9, R: d.X + 9, B: d.Y + 9)).ToList();
        string yb = $"Your best, {(stars ? best.ToString("0.#", Inv) : best.ToString("0", Inv))}", bb = line ? $"Budget {RecruitRule.Money(budget, f.Purse.Sign)}" : "";
        float yw = Wide(yb, 12.5f) + 6, bw = Wide(bb, 12.5f) + 6, bLeft = bx + 7 + bw < x1 ? bx + 7 : bx - 7 - bw;
        float yTop = by - 19 < y1 - 10 ? by + 2 : by - 19;
        T(t, x1 - yw, yTop, yw, yb, 12.5f, RecruitDraw.Ours, false, 1); taken.Add((x1 - yw, yTop, x1, yTop + 18));
        if (line) { T(t, bLeft, y0 - 21, bw, bb, 12.5f, Accented); taken.Add((bLeft, y0 - 21, bLeft + bw, y0 - 3)); }
        foreach (var d in Enumerable.Reverse(dots))
        {
            string s = d.P.Last; float nw = Wide(s, 12.5f, d.Me) + 2;
            var spots = new[] { (13f, -9f), (-13 - nw, -9f), (-nw / 2, -28f), (-nw / 2, 11f), (11f, -24f), (11f, 6f), (-11 - nw, 6f), (-11 - nw, -24f) };
            bool Free((float X, float Y) o)
            {
                float l = d.X + o.X, u = d.Y + o.Y, r = l + nw, b = u + 18;
                if (l < x0 + 2 || r > iw - 6 || u < 34 || b > y0) return false;
                if (u < by + 1 && b > by - 1 || line && l < bx + 2 && r > bx - 2) return false;
                return !taken.Any(q => l < q.R && r > q.L && u < q.B && b > q.T);
            }
            int hit = Array.FindIndex(spots, Free);
            if (hit < 0) { if (!d.Me) continue; hit = d.X + 13 + nw < iw - 6 ? 0 : 1; }      // no room: the row says who it is
            float tx = d.X + spots[hit].Item1, ty = d.Y + spots[hit].Item2;
            T(t, tx, ty, nw, s, 12.5f, d.Me ? White : Soft, d.Me); taken.Add((tx, ty, tx + nw, ty + 18));
        }
        // each dot can be chosen, and says who it is
        foreach (var d in dots) t.Add(new Bx { X = d.X - 10, Y = d.Y - 10, W = 20, H = 20, Do = "sel:" + d.P.Id, TipTitle = d.P.P.Name, Tip = new() { ("Value", Or(d.P.ValueText)), (stars ? "Ability" : "Data score", stars ? RecruitRule.StarText(d.P.Now.Value) : d.P.Score.ToString(Inv)) } });
    }

    // ---- one of them ------------------------------------------------------------------------------------------------------------------------

    private static void Judge(Bx page, Recruiting f, RecruitView v, Need n, Prospect p, float x, float y, float w, float h)
    {
        var t = Panel(page, "judge", x, y, w, h, null);
        const float px = Pad; float iw = w - 2 - px * 2, foot = h - 2 - 12 - 34;
        if (p == null) { Wanting(t, f, n, px, iw, foot); return; }

        t.Add(new Bx { X = px, Y = 14, W = 58, H = 58, Face = p.P });
        string big = p.HasData ? p.Score.ToString(Inv) : p.Grade;
        float right = big == "" ? 0 : 84, nx = px + 58 + 12, nw = iw - 70 - right;
        t.Add(new Bx { X = nx, Y = 13, W = FaceIcon, H = 22, Icon = p.P, Tip = Facts(p, f.Purse.Sign) });
        string name = Fit(p.P.Name, nw - 21, 17, true);
        T(t, nx + 21, 12, nw - 21, name, 17, White, true, -1, As(p.P, name));
        T(t, nx, 37, nw, string.Join(" \u00b7 ", new[] { p.Words, double.IsNaN(p.Age) ? "" : $"{N(p.Age)} years old" }.Where(s => s != "")), 13, Soft);
        if (p.Club.Is)
        {
            t.Add(new Bx { X = nx, Y = 57, W = 19, H = 19, Badge = p.Club });
            string end = p.End.Year > 0 ? $"to {p.End.Year}" : ""; float ew = end == "" ? 0 : Wide(end, 13) + 4, cw = Math.Min(nw - 26 - ew - 6, Wide(p.Club.Name, 13) + 2);
            T(t, nx + 26, 57, cw, p.Club.Name, 13, 0xC9D3DE, false, -1, p.Club);
            if (end != "") T(t, nx + 26 + cw + 6, 57, ew, end, 13, Soft);
        }
        if (big != "")
        {
            T(t, px + iw - right, 12, right, big, 30, p.HasData ? Scale.Band(p.Score) : GradeInk(p.Grade), true, 1);
            T(t, px + iw - right, 54, right, p.HasData ? "Data score" : "Scouts", 12.5f, Soft, false, 1);
        }

        Head3(t, px, 90, iw, "Is It Worth It?");
        var rows = RecruitRule.Worth(n, p, f.Purse, f.Today);
        const float top = 114; float rh = Math.Clamp((foot - top - 330) / rows.Count, 28, 35), at = top;
        foreach (var r in rows)
        {
            var b = t.Add(new Bx { X = px, Y = at, W = iw, H = rh });
            if (r.Tip.Count > 0) { b.Tip = r.Tip; b.TipTitle = r.Label; }
            float m = (rh - 1) / 2, ww = Math.Min(118, Wide(r.Word, 13.5f, true) + 4);
            T(b, 0, m - 9.5f, 88, r.Label, 13.5f, Soft);
            float fx = 92, fw = iw - fx - (r.Word == "" ? 0 : ww + 10);
            if (r.Strip != null) { const float sw = 84; Strip(b, iw - 92 - sw, m, sw, r.Strip); fw = iw - fx - 92 - sw - 10; }
            T(b, fx, m - 9.5f, fw, r.Fact, 13.5f, r.Tone == Tone.None && r.Word == "" ? Soft : Txt);
            if (r.Word != "") T(b, iw - ww, m - 9.5f, ww, r.Word, 13.5f, Ink(r.Tone), true, 1);
            b.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin });
            at += rh;
        }
        at += 14;

        // beside one of ours
        var with = n.Own.Where(o => o.HasData && !o.LoanOut).ToList();
        if (p.HasData && with.Count > 0) { v.Against = ((v.Against % with.Count) + with.Count) % with.Count; }
        var o = p.HasData && with.Count > 0 ? with[v.Against] : null;
        Head3(t, px, at, iw - 120, o != null ? $"Against {o.Last}" : p.HasData ? "On the data" : "Beside your players");
        if (o != null && with.Count > 1) Words(t, px + iw, at, "Next of yours", "next");
        at += 26;
        float room = foot - 12 - at;
        if (p.HasData)
        {
            float ph = Math.Min(290, room - 44);
            if (ph >= 170)
            {
                Pizza(t, px, at, iw, ph, f.Measures, p, o);
                string key = (o != null ? $"White line: {o.Last}. " : "None of yours here has enough minutes for a line. ") + "Percentiles in each player\u2019s own league.";
                t.Add(new Bx { X = px, Y = at + ph + 4, W = iw, H = 38, Text = key, Size = 12.5f, Ink = Mute, Wrap = true });
            }
        }
        else if (p.Now.Known)
        {
            T(t, px, at, iw, "No match figures there, so by the scouts\u2019 stars", 13, Soft); at += 26;
            var all = RecruitRule.Here(n).Where(q => q.Now.Known).Take(5).Prepend(p).OrderByDescending(q => q.Now.Value).ThenByDescending(q => q.Could.Value).ToList();
            foreach (var q in all.Take((int)Math.Max(0, (foot - 40 - at) / 31)))
            {
                bool me = ReferenceEquals(q, p);
                var b = t.Add(new Bx { X = px, Y = at, W = iw, H = 30, Fill = me ? Picked : null });
                Who(b, 6, 15, iw - 6 - 210, q.P, 0, 13.5f, true, me ? White : Txt, facts: Facts(q, f.Purse.Sign));
                Stars(b, iw - 200, 15, q.Now, q.Could);
                T(b, iw - 112, 5, 106, double.IsNaN(q.Age) ? "" : $"{N(q.Age)} years old", 13, Soft, false, 1);
                b.Add(new Bx { Y = 29, W = iw, H = 1, Fill = Thin });
                at += 31;
            }
            T(t, px, at + 6, iw, "Gold: now. Pale: what the scouts think is possible.", 12.5f, Mute);
            at += 40;
            if (at + 60 < foot - 40 && p.Days >= 0) { Pair(t, px, at, iw, "Last report", RecruitRule.Ago(p.Days)); at += 30; }
            if (at + 30 < foot - 40 && p.Suitors >= 0) Pair(t, px, at, iw, "Other clubs", p.Suitors == 0 ? "None interested" : p.Suitors == 1 ? "1 interested" : $"{p.Suitors} interested");
        }
        else
        {
            T(t, px, at + 20, iw, "Nothing to go on yet", 15, White, true, 0);
            T(t, px, at + 44, iw, "Not scouted, and no match figures. A report would settle it.", 13, Soft, false, 0);
        }

        float bw = (float)Math.Floor((iw - 24) / 4), bat = px;
        if (p.Tag != null)
        {
            Fm(t, bat, foot, bw, Do.Offer, p.Tag, "Make Offer", true); bat += bw + 8;
            Fm(t, bat, foot, bw, p.Scouted ? Do.StopScout : Do.Scout, p.Tag, p.Scouted ? "Stop Scouting" : "Scout"); bat += bw + 8;
        }
        if (p.Tag == null) return;
        Fm(t, bat, foot, bw, Do.Plan, p.Tag, "Add to Plan"); bat += bw + 8;                      // FM's own Squad Planner
        Fm(t, bat, foot, px + iw - bat, 0, p.Tag, "Actions");
    }

    private static void Wanting(Bx t, Recruiting f, Need n, float px, float iw, float foot)
    {
        Head2(t, px, 12, "What Would Improve You Here");
        T(t, px, 38, iw, "From your own players and what you can spend", 13, Soft);
        float at = 70;
        foreach (var (label, fact, why) in RecruitRule.Wanting(n, f.Purse))
        {
            var b = t.Add(new Bx { X = px, Y = at, W = iw, H = 48 });
            T(b, 0, 5, 90, label, 13.5f, Soft);
            T(b, 96, 4, iw - 96, fact, 14, Txt, true);
            T(b, 96, 25, iw - 96, why, 13, Soft);
            b.Add(new Bx { Y = 47, W = iw, H = 1, Fill = Thin });
            at += 48;
        }
        at += 18;
        Head3(t, px, at, iw, "Yours now"); at += 24;
        foreach (var o in RecruitRule.Here(n))
        {
            if (at + 31 > foot - 10) break;
            var b = t.Add(new Bx { X = px, Y = at, W = iw, H = 30 });
            Who(b, 0, 15, iw - 180, o.P, 0, 13.5f, true, facts: Facts(o, f.Purse.Sign));
            Stars(b, iw - 170, 15, o.Now, o.Could, "-");
            T(b, iw - 84, 5, 84, o.End.Year > 0 ? $"to {o.End.Year}" : "", 13, Soft, false, 1);
            b.Add(new Bx { Y = 29, W = iw, H = 1, Fill = Thin });
            at += 31;
        }
        Button(t, px, foot, iw, "Search the Player Database", "go:Players", true);
    }
}
